"""bridge_session.py - what the bridge window decides, without the window.

BridgeSession starts and stops the bridge thread, chooses which passphrase to use, keeps where it came from,
and works out what to do when the bridge ends. Status turns the bridge's reports into the window's four lines.
No tkinter here, so both are tested without a screen (bridge/test_bridge.py). bridge_app.py draws them.
"""
import os
import queue
import threading
import time

import i18n
import passphrase_store
import sc_official_bridge as bridge

# The logo's colours (plugin/Logo.cs), for the status lines. Amber is the project's warning colour.
TEAL, MUTED, DIM = "#2EC4B6", "#9AA8B0", "#5B6A73"
AMBER, RED = "#E3A23B", "#E5484D"
NO_DATA_AFTER = 2.0  # seconds without a frame before telemetry reads "No data"


class Status:
    """What the four lines say, worked out from the bridge's reports."""

    def __init__(self, udp_port):
        self.udp_port = udp_port
        self.passphrase = "none"      # none | saved | given | accepted | refused
        self.game = "stopped"         # stopped | waiting | connected
        self.simhub = None            # None (unknown) | True | False
        self.ship = ""
        self.frame_times = []
        self.last_frame = None

    def report(self, name, value, now):
        if name == "passphrase":
            self.passphrase = value
        elif name == "game":
            self.game = value
            if value != "connected":
                self.frame_times = []
        elif name == "simhub":
            self.simhub = value
        elif name == "frame":
            self.ship = value
            self.last_frame = now
            self.frame_times.append(now)
            self.frame_times = [t for t in self.frame_times if now - t <= 1.0]

    def lines(self, now):
        """[(label, text, colour)] for passphrase, game, telemetry and SimHub, in the chosen language."""
        p = {
            "none": (i18n.t("status.passphrase.none"), AMBER),
            "saved": (i18n.t("status.passphrase.saved"), MUTED),
            "given": (i18n.t("status.passphrase.given"), MUTED),
            "accepted": (i18n.t("status.passphrase.accepted"), TEAL),
            "refused": (i18n.t("status.passphrase.refused"), RED),
        }[self.passphrase]
        g = {
            "stopped": (i18n.t("status.game.stopped"), DIM),
            "waiting": (i18n.t("status.game.waiting"), AMBER),
            "connected": (i18n.t("status.game.connected"), TEAL),
        }[self.game]
        fresh = self.last_frame is not None and now - self.last_frame <= NO_DATA_AFTER
        if self.game != "connected":
            t = (i18n.t("status.telemetry.nodata"), DIM)
        elif not fresh:
            t = (i18n.t("status.telemetry.stale"), AMBER)
        else:
            rate = len([x for x in self.frame_times if now - x <= 1.0])
            # One complete sentence per case: a translator never has to guess where the ship name goes.
            text = i18n.t("status.telemetry.rate_with_ship", rate, self.ship) if self.ship else i18n.t("status.telemetry.rate", rate)
            t = (text, TEAL)
        if self.game != "connected" or self.simhub is None:
            s = (i18n.t("status.simhub.port", self.udp_port), DIM)
        elif self.simhub:
            s = (i18n.t("status.simhub.sending", self.udp_port), TEAL)
        else:
            s = (i18n.t("status.simhub.not_listening"), AMBER)
        return [(i18n.t("status.passphrase.label"),) + p, (i18n.t("status.game.label"),) + g,
                (i18n.t("status.telemetry.label"),) + t, (i18n.t("status.simhub.label"),) + s]


class BridgeSession:
    """The bridge behind the window: one thread at a time, and the passphrase rules.

    The thread reports through 'events' (a queue): ("log", line), ("status", (name, value)) and
    ("ended", (control, code)). The window takes them off the queue and hands status and ended to handle().
    """

    def __init__(self, store=passphrase_store, env=None, runner=None, recorder=None):
        self.store = store
        self.env = os.environ if env is None else env
        self.runner = runner or bridge.run
        # Something with write(frame), given every frame sent: the window's flight recorder.
        self.recorder = recorder
        self.grpc_port = int(self.env.get("SC_TELEMETRY_PORT", "2942"))
        self.udp_port = int(self.env.get("SC_BRIDGE_UDP_PORT", "61710"))
        self.hull_low = float(self.env.get("SC_HULL_LOW", bridge.HULL_LOW))
        self.status = Status(self.udp_port)
        self.events = queue.Queue()
        self.control = None
        self.worker = None
        # True when the running passphrase is the one in Credential Manager, so a refusal deletes it.
        self.passphrase_saved = False

    def begin(self):
        """Starts with the passphrase from the environment, or the saved one. Returns True when there is
        none and the window must ask."""
        given = self.env.get("SC_TELEMETRY_PASSPHRASE", "").strip()
        if given:
            self.status.passphrase = "given"
            # Valid for this run only: a refusal must not touch the saved one.
            self._start(given, saved=False)
            return False
        try:
            saved = self.store.read()
        except OSError:
            saved = None
        if not saved:
            return True
        self.status.passphrase = "saved"
        self._start(saved)
        return False

    def use_passphrase(self, text):
        """The passphrase typed in the window: saved, then used. Returns a message to show when it
        cannot be one; the running bridge and the saved passphrase are then left alone."""
        passphrase = text.strip()
        if not passphrase:
            return i18n.t("status.session.paste_first")
        if not bridge.usable(passphrase):
            return i18n.t("status.session.accent")
        self.stop()
        try:
            self.store.write(passphrase)
            saved = True
            self.events.put(("log", i18n.t("status.session.log.saved")))
        except OSError:
            # An older passphrase may still be saved: a refusal of this one must not delete it.
            saved = False
            self.events.put(("log", i18n.t("status.session.log.not_saved")))
        self.status.passphrase = "saved" if saved else "given"
        self._start(passphrase, saved=saved)
        return None

    def stop(self, wait=3.0):
        if self.control is not None:
            self.control.cancel()
        if self.worker is not None:
            self.worker.join(wait)
        self.control = self.worker = None
        self.status.report("game", "stopped", time.monotonic())

    def handle(self, kind, value, now):
        """A status or ended event from the queue. Returns a message when the window must show itself and ask
        for the passphrase, else None."""
        if kind == "status":
            self.status.report(value[0], value[1], now)
            return None
        if kind != "ended":
            return None
        control, code = value
        if control is not self.control:
            return None  # a late end from an older bridge
        self.control = self.worker = None
        self.status.report("game", "stopped", now)
        if code != 2:
            return None
        self.status.passphrase = "refused"
        if not self.passphrase_saved:
            return i18n.t("status.session.refused")
        # Most likely Regenerate was clicked in the game: the saved one is useless now.
        try:
            self.store.delete()
        except OSError:
            pass
        return i18n.t("status.session.refused_saved")

    def _start(self, passphrase, saved=True):
        self.passphrase_saved = saved
        self.control = bridge.Control()
        self.control.recorder = self.recorder  # writes only while recording
        control = self.control

        def work():
            code = 1
            try:
                code = self.runner(passphrase, self.grpc_port, self.udp_port, self.hull_low,
                                   log=lambda line: self.events.put(("log", line)),
                                   status=lambda name, value: self.events.put(("status", (name, value))),
                                   control=control)
            except Exception as problem:
                # Only the kind of error: its message could carry the passphrase.
                self.events.put(("log", i18n.t("status.session.log.unexpected", type(problem).__name__)))
            finally:
                # Always said, so the window never shows a bridge that is no longer running.
                self.events.put(("ended", (control, code)))

        self.worker = threading.Thread(target=work, daemon=True)
        self.worker.start()
