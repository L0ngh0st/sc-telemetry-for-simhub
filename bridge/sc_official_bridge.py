"""sc_official_bridge.py - Star Citizen official telemetry -> UDP JSON for SimHub.

Reads the game's own local gRPC telemetry service (GameTelemetryService, schema
sc.game.telemetry.v1, see proto/) and sends one JSON datagram per frame to
UDP 127.0.0.1:61710. Every field of every frame is sent under its schema name,
so nothing is dropped. A "derived" block adds the values the effects use.

A SimHub plugin (not in this file) reads that JSON and exposes the values as
SimHub properties. The motion platform is not touched here.

The passphrase: the first time, the bridge asks for it (the typing does not show) and keeps it in
Windows Credential Manager, encrypted for this Windows account (see passphrase_store.py). After that it
starts without asking. If the game refuses it, because Regenerate was clicked in the game, the bridge
asks for the new one. It is never written to a file or a log.
  python bridge/sc_official_bridge.py            start, asking for the passphrase only if needed
  python bridge/sc_official_bridge.py --forget   remove the saved passphrase

Settings (environment):
  SC_TELEMETRY_PASSPHRASE  optional: use this passphrase instead of the saved one, and save nothing.
  SC_TELEMETRY_PORT        gRPC port of the game service (default 2942).
  SC_BRIDGE_UDP_PORT       UDP port for SimHub (default 61710).
  SC_HULL_LOW              hull ratio below which hull_low is true (default 0.40,
                           a placeholder to tune in game, not a validated value).
"""
import json
import math
import os
import socket
import sys
import threading
import time

import getpass

import grpc
from google.protobuf import json_format

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "gen"))

from sc.game.telemetry.v1 import api_pb2, api_pb2_grpc  # noqa: E402
import passphrase_store  # noqa: E402

ACTIVE_ANNUNCIATOR_STATES = {
    "ANNUNCIATOR_STATE_MINOR_FLASHING", "ANNUNCIATOR_STATE_MINOR_ON",
    "ANNUNCIATOR_STATE_MAJOR_FLASHING", "ANNUNCIATOR_STATE_MAJOR_ON",
}
DROP_EPS = 0.001  # ignore float noise below this change between frames


def frame_to_dict(frame):
    """Every field of the frame under its schema name. Enums become their names.

    protobuf renamed the option that prints unset scalar fields: newer versions call it
    always_print_fields_with_no_presence, older ones including_default_value_fields.
    Try the new name first, then the old one.
    """
    try:
        return json_format.MessageToDict(
            frame,
            preserving_proto_field_name=True,
            always_print_fields_with_no_presence=True,
        )
    except TypeError:
        return json_format.MessageToDict(
            frame,
            preserving_proto_field_name=True,
            including_default_value_fields=True,
        )


def _get(d, *path):
    """Nested lookup that returns None when any step is missing."""
    cur = d
    for key in path:
        if not isinstance(cur, dict) or key not in cur:
            return None
        cur = cur[key]
    return cur


def _level(d, *path):
    """A number at that path, or None. protobuf's JSON writes NaN and infinities as text: those read as None."""
    value = _get(d, *path)
    if isinstance(value, bool) or not isinstance(value, (int, float)) or not math.isfinite(value):
        return None
    return value


def derive(cur, prev, hull_low_threshold):
    """Add the effect-facing values under 'derived'. prev is the previous frame dict or None."""
    hull = _level(cur, "vehicle", "state", "health")
    shield = _level(cur, "vehicle", "state", "shields", "level")
    hit_state = _get(cur, "vehicle", "state", "annunciators", "hit")
    misl_state = _get(cur, "vehicle", "state", "annunciators", "misl")
    events = [e.get("type") for e in _get(cur, "events", "events") or []]

    hull_drop = 0.0
    shield_drop = 0.0
    if prev is not None:
        p_hull = _level(prev, "vehicle", "state", "health")
        p_shield = _level(prev, "vehicle", "state", "shields", "level")
        if hull is not None and p_hull is not None:
            hull_drop = max(0.0, p_hull - hull)
        if shield is not None and p_shield is not None:
            shield_drop = max(0.0, p_shield - shield)

    cur["derived"] = {
        "hull_ratio": hull,
        "hull_low": hull is not None and hull < hull_low_threshold,
        "shield_level": shield,
        # False when the ship has no shields, or no ship: a missing level is not an empty shield.
        "has_shields": shield is not None,
        "hit_shield": shield_drop > DROP_EPS,
        "hit_hull": hull_drop > DROP_EPS,
        "hit_damage_shield": round(shield_drop, 5),
        "hit_damage_hull": round(hull_drop, 5),
        "hit_annunciator_active": hit_state in ACTIVE_ANNUNCIATOR_STATES,
        "missile_warning_active": misl_state in ACTIVE_ANNUNCIATOR_STATES,
        "dead": "GAME_EVENT_TYPE_ACTOR_DEAD" in events,
        "downed": "GAME_EVENT_TYPE_ACTOR_DOWNED" in events,
    }
    return cur


class Control:
    """Lets another thread stop a running bridge: the window uses it to quit or change passphrase."""

    def __init__(self):
        self.stop = threading.Event()
        self.stream = None
        # Something with write(frame), given every frame sent: the window's flight recorder.
        self.recorder = None

    def cancel(self):
        self.stop.set()
        stream = self.stream
        if stream is not None:
            stream.cancel()


def simhub_listening(udp):
    """After a send, Windows answers a closed local port on the next read. None when unsure."""
    try:
        udp.recv(64)
    except BlockingIOError:
        return True
    except ConnectionResetError:
        return False
    except OSError:
        return None
    return True


def run(passphrase, grpc_port, udp_port, hull_low_threshold, log=print, max_frames=None,
        status=None, control=None):
    """Stream frames and forward them. max_frames stops after that many frames (for tests).

    status(name, value) reports what a window shows: ("game", "waiting" | "connected"),
    ("passphrase", "accepted" | "refused"), ("frame", ship name) on every frame and
    ("simhub", True | False) about once a second. control.cancel() stops it from another thread.
    """
    status = status or (lambda name, value: None)
    control = control or Control()
    if not (passphrase.isascii() and passphrase.isprintable()):
        # gRPC would refuse it with an error that quotes it. Never show the value itself.
        log("bridge: the passphrase has a character the game cannot accept (an accent or a line break?).")
        status("passphrase", "refused")
        return 2
    target = "127.0.0.1:%d" % grpc_port
    udp = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    udp.connect(("127.0.0.1", udp_port))
    udp.setblocking(False)
    metadata = [("authorization", "Bearer " + passphrase)]
    prev = None
    sent = 0
    backoff = 1.0
    last_check = 0.0
    log("bridge: telemetry %s -> UDP 127.0.0.1:%d (hull low < %.2f)" % (target, udp_port, hull_low_threshold))
    try:
        while not control.stop.is_set():
            status("game", "waiting")
            # Local only: never through an http_proxy / https_proxy from the environment.
            channel = grpc.insecure_channel(target, options=[("grpc.enable_http_proxy", 0)])
            stub = api_pb2_grpc.GameTelemetryServiceStub(channel)
            try:
                stream = stub.TelemetryStream(api_pb2.TelemetryStreamRequest(), metadata=metadata)
                control.stream = stream
                # A cancel() that came before the line above saw no stream: either it sees it, or this does.
                if control.stop.is_set():
                    stream.cancel()
                first = True
                for response in stream:
                    if first:
                        log("bridge: stream open")
                        status("passphrase", "accepted")
                        status("game", "connected")
                        first = False
                        # Reset only now: opening the stream succeeds even when nothing listens.
                        backoff = 1.0
                    cur = derive(frame_to_dict(response), prev, hull_low_threshold)
                    try:
                        udp.send(json.dumps(cur).encode("utf-8"))
                    except OSError:
                        pass  # nobody listening yet; the check below says so
                    recorder = control.recorder
                    if recorder is not None:
                        recorder.write(cur)
                    prev = cur
                    sent += 1
                    status("frame", ((cur.get("vehicle") or {}).get("state") or {}).get("name") or "")
                    now = time.monotonic()
                    if now - last_check >= 1.0:
                        last_check = now
                        listening = simhub_listening(udp)
                        if listening is not None:
                            status("simhub", listening)
                    if max_frames is not None and sent >= max_frames:
                        return 0
            except grpc.RpcError as e:
                code = e.code()
                if code == grpc.StatusCode.UNAUTHENTICATED:
                    # Wrong or regenerated passphrase: retrying cannot help. Say so and stop.
                    log("bridge: UNAUTHENTICATED. The game refused the passphrase.")
                    status("passphrase", "refused")
                    return 2
                if control.stop.is_set():
                    break
                log("bridge: stream ended (%s), retrying in %.0f s" % (code.name, backoff))
            finally:
                control.stream = None
                channel.close()
            prev = None
            control.stop.wait(backoff)
            backoff = min(backoff * 2, 10.0)
        log("bridge: stopped.")
        return 0
    finally:
        udp.close()


def has_console():
    """True when a person can type into this window.

    isatty() alone is not enough on Windows: it is also true for the null device, and the bridge
    would then wait for a paste that can never come. A real console answers GetConsoleMode.
    """
    if not sys.stdin or not sys.stdin.isatty():
        return False
    if sys.platform != "win32":
        return True
    import ctypes
    import msvcrt
    try:
        handle = msvcrt.get_osfhandle(sys.stdin.fileno())
    except OSError:
        return False
    mode = ctypes.c_ulong()
    return bool(ctypes.windll.kernel32.GetConsoleMode(handle, ctypes.byref(mode)))


def ask_passphrase():
    """Ask for the passphrase without showing it. Empty when the player gives none."""
    print("Paste the Game Telemetry Passphrase from Star Citizen (Options > Comms, FOIP, VR & Head Tracking).")
    print("It will not show while you paste. Press Enter when done.")
    return getpass.getpass("Passphrase: ").strip()


def main(argv=None, env=None, store=passphrase_store, ask=ask_passphrase, runner=None, interactive=None):
    """Start the bridge. The arguments after argv are for the tests."""
    argv = sys.argv[1:] if argv is None else argv
    env = os.environ if env is None else env
    runner = run if runner is None else runner
    interactive = has_console() if interactive is None else interactive
    out = lambda s: print(s, flush=True)

    if "--forget" in argv:
        out("bridge: saved passphrase removed." if store.delete() else "bridge: no saved passphrase.")
        return 0

    grpc_port = int(env.get("SC_TELEMETRY_PORT", "2942"))
    udp_port = int(env.get("SC_BRIDGE_UDP_PORT", "61710"))
    hull_low = float(env.get("SC_HULL_LOW", "0.40"))

    # A passphrase set in the environment wins, and is used as it is: nothing is saved.
    given = env.get("SC_TELEMETRY_PASSPHRASE", "").strip()
    if given:
        return runner(given, grpc_port, udp_port, hull_low, log=out)

    passphrase = store.read()
    if passphrase:
        out("bridge: using the passphrase saved in Windows Credential Manager.")
    while True:
        if not passphrase:
            if not interactive:
                out("bridge: no saved passphrase. Start the bridge in a window where you can paste it.")
                return 1
            passphrase = ask()
            if not passphrase:
                out("bridge: no passphrase given, stopping.")
                return 1
            try:
                store.write(passphrase)
                out("bridge: passphrase saved in Windows Credential Manager. Next time the bridge starts without asking.")
            except OSError:
                out("bridge: could not save the passphrase, so the bridge will ask again next time.")
        code = runner(passphrase, grpc_port, udp_port, hull_low, log=out)
        if code != 2:
            return code
        # Refused: most likely Regenerate was clicked in the game. The saved one is useless now.
        store.delete()
        passphrase = None
        if not interactive:
            return 2
        out("bridge: the saved passphrase no longer works. Copy the current one from the game.")


def main_from_double_click():
    """Run main() in a console, titled, and stop quietly on Ctrl+C. The .exe uses bridge_app.py instead."""
    if sys.platform == "win32":
        import ctypes
        ctypes.windll.kernel32.SetConsoleTitleW("SC Telemetry bridge")
    try:
        code = main()
    except KeyboardInterrupt:
        print("bridge: stopped.", flush=True)
        code = 0
    return code


if __name__ == "__main__":
    sys.exit(main_from_double_click())
