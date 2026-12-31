"""bridge_session.py - what the bridge window decides, without the window.

BridgeSession starts and stops the bridge thread, chooses which passphrase to use, keeps where it came from,
and works out what to do when the bridge ends. Status turns the bridge's reports into the window's four lines.
No tkinter here, so both are tested without a screen (bridge/test_bridge.py). bridge_app.py draws them.
"""
import json
import os
import queue
import socket
import threading
import time

import passphrase_store
import sc_official_bridge as bridge
from bridge_words import T

# The logo's colours (plugin/Logo.cs), for the status lines. Amber is the project's warning colour.
TEAL, MUTED, DIM = "#2EC4B6", "#9AA8B0", "#5B6A73"
AMBER, RED = "#E3A23B", "#E5484D"
# In front of the bridge's own report, on the port of the frames. The same text as Mark in plugin/BridgeReport.cs. It makes the
# packet unreadable as a frame, so an older plugin never takes a report for flight data.
MARK = b"SCTELEMETRY-BRIDGE "
REPORT_EVERY = 1.0  # seconds between two reports when nothing changes
# Longer than the longest wait between two tries (10 s) and the try itself.
UNANSWERED_FOR = 15.0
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
        self.lost = False             # was connected since the bridge started, and is not any more
        self.last_unanswered = None   # when nothing listened on the game's port

    def for_plugin(self, now):
        """What the plugin's Live status tab needs to say what is wrong. Never the passphrase itself."""
        answers = self.last_unanswered is None or now - self.last_unanswered > UNANSWERED_FOR
        return {"passphrase": self.passphrase, "game": self.game, "answers": answers, "lost": self.lost}

    def report(self, name, value, now):
        if name == "passphrase":
            self.passphrase = value
        elif name == "game":
            self.lost = value != "connected" and (self.lost or self.game == "connected")
            self.game = value
            if value != "connected":
                self.frame_times = []
            else:
                self.last_unanswered = None
        elif name == "unanswered":
            self.last_unanswered = now
        elif name == "simhub":
            self.simhub = value
        elif name == "frame":
            self.ship = value
            self.last_frame = now
            self.frame_times.append(now)
            self.frame_times = [t for t in self.frame_times if now - t <= 1.0]

    def lines(self, now):
        """[(label, text, colour)] for passphrase, game, telemetry and SimHub."""
        p = {
            "none": (T("Not set: paste it below"), AMBER),
            "saved": (T("Saved, waiting for the game"), MUTED),
            "given": (T("Set for this run"), MUTED),
            "accepted": (T("Accepted by the game"), TEAL),
            "refused": (T("Refused by the game: paste the current one"), RED),
        }[self.passphrase]
        g = {
            "stopped": (T("Stopped"), DIM),
            "waiting": (T("Waiting for the game"), AMBER),
            "connected": (T("Connected"), TEAL),
        }[self.game]
        fresh = self.last_frame is not None and now - self.last_frame <= NO_DATA_AFTER
        if self.game != "connected":
            t = (T("No data"), DIM)
        elif not fresh:
            t = (T("No data: in a menu or loading?"), AMBER)
        else:
            rate = len([x for x in self.frame_times if now - x <= 1.0])
            t = (T("{0} per second", rate) + (" · " + self.ship if self.ship else ""), TEAL)
        if self.game != "connected" or self.simhub is None:
            s = (T("Port {0}", self.udp_port), DIM)
        elif self.simhub:
            s = (T("Sending to port {0}", self.udp_port), TEAL)
        else:
            s = (T("Not listening: is SimHub running?"), AMBER)
        return [(T("Passphrase"),) + p, (T("Game"),) + g, (T("Telemetry"),) + t, ("SimHub",) + s]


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
        self.report_socket = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
        self.last_report = None       # (when, what) was last told to the plugin

    def tell_plugin(self, now):
        """Tells the plugin how the bridge is doing: at once when it changes, else once a second."""
        what = self.status.for_plugin(now)
        if self.last_report and self.last_report[1] == what and now - self.last_report[0] < REPORT_EVERY:
            return
        self.last_report = (now, what)
        try:
            self.report_socket.sendto(MARK + json.dumps(what).encode("ascii"), ("127.0.0.1", self.udp_port))
        except OSError:
            pass  # SimHub is not there: nobody to tell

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
        except (OSError, ValueError):
            # Not readable, or changed by another program into something that is no text: ask for it again.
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
            return T("Paste the passphrase first.")
        if not bridge.usable(passphrase):
            return T("This has an accent or a line break. Copy the passphrase from the game again.")
        self.stop()
        try:
            self.store.write(passphrase)
            saved = True
            self.events.put(("log", "bridge: passphrase saved in Windows Credential Manager."))
        except OSError:
            # An older passphrase may still be saved: a refusal of this one must not delete it.
            saved = False
            self.events.put(("log", "bridge: could not save the passphrase; it is used for this run only."))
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
            return T("The game refused the passphrase. Copy the current one from the game.")
        # Most likely Regenerate was clicked in the game: the saved one is useless now.
        try:
            self.store.delete()
        except OSError:
            pass
        return T("The game refused the saved passphrase. Copy the current one from the game.")

    def _start(self, passphrase, saved=True):
        self.passphrase_saved = saved
        self.status.lost = False
        # Said here, not only by the thread: the plugin must not hear "stopped" from a bridge that is starting.
        self.status.game = "waiting"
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
                self.events.put(("log", "bridge: stopped by an unexpected error (%s)." % type(problem).__name__))
            finally:
                # Always said, so the window never shows a bridge that is no longer running.
                self.events.put(("ended", (control, code)))

        self.worker = threading.Thread(target=work, daemon=True)
        self.worker.start()
