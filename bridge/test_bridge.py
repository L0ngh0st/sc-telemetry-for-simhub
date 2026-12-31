"""Tests for sc_official_bridge against a fake game server on localhost.

Run:  python bridge/test_bridge.py
No game, no SimHub, no motion hardware: a scripted gRPC server stands in for the game.
"""
import json
import os
import socket
import sys
import tempfile
import threading
import time
import unittest
from concurrent import futures
from unittest import mock

import grpc

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "gen"))

import sc_official_bridge as bridge  # noqa: E402
import passphrase_store  # noqa: E402
import bridge_app  # noqa: E402
import bridge_words  # noqa: E402
import bridge_session  # noqa: E402
import recording  # noqa: E402
from sc.game.telemetry.v1 import api_pb2, api_pb2_grpc, types_pb2  # noqa: E402

PASS = "test-passphrase"


def scripted_frames():
    """Three frames: calm, then a hull hit below the low threshold with a shield hit, then downed."""
    f1 = api_pb2.TelemetryStreamResponse()
    f1.header.sequence = 1
    f1.game.state = types_pb2.GameState.GAME_STATE_IN_GAME
    f1.vehicle.state.name = "RSI Aurora Mk I MR"
    f1.vehicle.state.health = 1.0
    f1.vehicle.state.shields.level = 1.0
    f1.vehicle.state.shields.faces.extend([1.0, 1.0, 1.0, 1.0])

    f2 = api_pb2.TelemetryStreamResponse()
    f2.header.sequence = 2
    f2.game.state = types_pb2.GameState.GAME_STATE_IN_GAME
    f2.vehicle.state.name = "RSI Aurora Mk I MR"
    f2.vehicle.state.health = 0.3
    f2.vehicle.state.shields.level = 0.5
    f2.vehicle.state.annunciators.hit = types_pb2.VehicleAnnunciator.ANNUNCIATOR_STATE_MAJOR_FLASHING

    f3 = api_pb2.TelemetryStreamResponse()
    f3.header.sequence = 3
    f3.game.state = types_pb2.GameState.GAME_STATE_IN_GAME
    f3.vehicle.state.name = "RSI Aurora Mk I MR"
    f3.vehicle.state.health = 0.3
    f3.vehicle.state.shields.level = 0.5
    f3.events.events.add().type = types_pb2.GameEvent.GAME_EVENT_TYPE_ACTOR_DOWNED
    return [f1, f2, f3]


class FakeGame(api_pb2_grpc.GameTelemetryServiceServicer):
    def TelemetryStream(self, request, context):
        metadata = dict(context.invocation_metadata())
        if metadata.get("authorization") != "Bearer " + PASS:
            context.abort(grpc.StatusCode.UNAUTHENTICATED, "wrong passphrase")
        for frame in scripted_frames():
            yield frame


def start_fake_game():
    server = grpc.server(futures.ThreadPoolExecutor(max_workers=4))
    api_pb2_grpc.add_GameTelemetryServiceServicer_to_server(FakeGame(), server)
    port = server.add_insecure_port("127.0.0.1:0")
    server.start()
    return server, port


def free_udp_socket():
    s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    s.bind(("127.0.0.1", 0))
    s.settimeout(5)
    return s, s.getsockname()[1]


class BridgeTests(unittest.TestCase):
    def setUp(self):
        self.server, self.grpc_port = start_fake_game()

    def tearDown(self):
        self.server.stop(0)

    def run_bridge(self, passphrase, frames_wanted):
        rx, udp_port = free_udp_socket()
        got = []
        result = {}

        def target():
            result["code"] = bridge.run(passphrase, self.grpc_port, udp_port, 0.40,
                                        log=lambda s: None, max_frames=frames_wanted)

        t = threading.Thread(target=target, daemon=True)
        t.start()
        for _ in range(frames_wanted):
            data, _ = rx.recvfrom(65535)
            got.append(json.loads(data.decode("utf-8")))
        t.join(timeout=10)
        rx.close()
        return got, result.get("code")

    def test_all_fields_and_derived_values(self):
        frames, code = self.run_bridge(PASS, 3)
        self.assertEqual(code, 0)
        self.assertEqual([f["header"]["sequence"] for f in frames], ["1", "2", "3"])

        # Every schema field is present, not only the ones effects use.
        vehicle_state = frames[0]["vehicle"]["state"]
        for key in ("name", "class_name", "manufacturer", "lights_enabled", "health", "shields"):
            self.assertIn(key, vehicle_state)
        self.assertIn("game", frames[0])

        # Calm frame: nothing triggers.
        d1 = frames[0]["derived"]
        self.assertFalse(d1["hull_low"])
        self.assertFalse(d1["hit_hull"])
        self.assertFalse(d1["hit_shield"])
        self.assertTrue(d1["has_shields"])

        # Hull hit below the low threshold, with a shield hit and an active hit annunciator.
        d2 = frames[1]["derived"]
        self.assertAlmostEqual(d2["hull_ratio"], 0.3, places=4)
        self.assertTrue(d2["hull_low"])
        self.assertTrue(d2["hit_hull"])
        self.assertTrue(d2["hit_shield"])
        self.assertAlmostEqual(d2["hit_damage_hull"], 0.7, places=3)
        self.assertTrue(d2["hit_annunciator_active"])

        # Downed event reaches the derived block.
        self.assertTrue(frames[2]["derived"]["downed"])
        self.assertFalse(frames[2]["derived"]["hit_hull"])

    def test_no_shields_is_not_an_empty_shield(self):
        # A ship without shields, then one whose shields are down: only the second has shields.
        f = api_pb2.TelemetryStreamResponse()
        f.vehicle.state.name = "Greycat ROC"
        f.vehicle.state.health = 1.0
        bare = bridge.derive(bridge.frame_to_dict(f), None, 0.40)["derived"]
        self.assertFalse(bare["has_shields"])
        self.assertIsNone(bare["shield_level"])
        f.vehicle.state.shields.level = 0.0
        empty = bridge.derive(bridge.frame_to_dict(f), None, 0.40)["derived"]
        self.assertTrue(empty["has_shields"])
        self.assertEqual(empty["shield_level"], 0.0)

    def test_wrong_passphrase_stops_with_code_2(self):
        rx, udp_port = free_udp_socket()
        result = {}
        t = threading.Thread(
            target=lambda: result.update(code=bridge.run("wrong", self.grpc_port, udp_port, 0.40,
                                                         log=lambda s: None, max_frames=3)),
            daemon=True)
        t.start()
        t.join(timeout=10)
        rx.close()
        self.assertFalse(t.is_alive(), "bridge should stop on UNAUTHENTICATED, not retry")
        self.assertEqual(result.get("code"), 2)


class FakeStore:
    """Stands in for Windows Credential Manager (the window's refusal tests use it)."""
    def __init__(self, saved=None):
        self.saved = saved
        self.writes = 0

    def read(self):
        return self.saved

    def write(self, value):
        self.saved = value
        self.writes += 1

    def delete(self):
        had = self.saved is not None
        self.saved = None
        return had


class StatusTests(unittest.TestCase):
    """What the bridge reports while it runs, for the window."""

    def setUp(self):
        self.server, self.grpc_port = start_fake_game()

    def tearDown(self):
        self.server.stop(0)

    def test_reports_passphrase_game_frames_and_simhub(self):
        rx, udp_port = free_udp_socket()
        seen = []
        code = bridge.run(PASS, self.grpc_port, udp_port, 0.40, log=lambda s: None, max_frames=3,
                          status=lambda name, value: seen.append((name, value)))
        rx.close()
        self.assertEqual(code, 0)
        self.assertIn(("passphrase", "accepted"), seen)
        self.assertIn(("game", "connected"), seen)
        self.assertIn(("frame", "RSI Aurora Mk I MR"), seen)
        self.assertIn(("simhub", True), seen)

    def test_simhub_not_listening(self):
        rx, udp_port = free_udp_socket()
        rx.close()  # nobody on the port
        seen = []
        bridge.run(PASS, self.grpc_port, udp_port, 0.40, log=lambda s: None, max_frames=3,
                   status=lambda name, value: seen.append((name, value)))
        self.assertIn(("simhub", False), seen)

    def test_refused_is_reported(self):
        rx, udp_port = free_udp_socket()
        seen = []
        code = bridge.run("wrong", self.grpc_port, udp_port, 0.40, log=lambda s: None, max_frames=3,
                          status=lambda name, value: seen.append((name, value)))
        rx.close()
        self.assertEqual(code, 2)
        self.assertIn(("passphrase", "refused"), seen)

    def test_cancel_stops_a_waiting_bridge(self):
        # No game on this port: the bridge waits and retries until it is told to stop.
        rx, udp_port = free_udp_socket()
        with socket.socket() as s:
            s.bind(("127.0.0.1", 0))
            dead_port = s.getsockname()[1]
        control = bridge.Control()
        result = {}
        t = threading.Thread(target=lambda: result.update(code=bridge.run(
            PASS, dead_port, udp_port, 0.40, log=lambda s: None, control=control)), daemon=True)
        t.start()
        time.sleep(0.5)
        control.cancel()
        t.join(5)
        rx.close()
        self.assertFalse(t.is_alive(), "the bridge should stop when cancelled")
        self.assertEqual(result.get("code"), 0)


class CountedStop:
    """Stands in for Control.stop: records each wait, and says stop after a number of them."""
    def __init__(self, waits_before_stop):
        self.limit = waits_before_stop
        self.waits = []

    def is_set(self):
        return len(self.waits) >= self.limit

    def set(self):
        self.limit = 0

    def wait(self, seconds):
        self.waits.append(seconds)


class ScriptedGame(api_pb2_grpc.GameTelemetryServiceServicer):
    """A game that sends the frames it is given, then ends the stream."""
    def __init__(self, frames):
        self.frames = frames

    def TelemetryStream(self, request, context):
        for frame in self.frames:
            yield frame


class OddValueTests(unittest.TestCase):
    """Values the schema allows but the effects cannot use."""

    def test_a_nan_hull_does_not_stop_the_bridge(self):
        odd, calm = api_pb2.TelemetryStreamResponse(), api_pb2.TelemetryStreamResponse()
        odd.vehicle.state.health = float("nan")
        odd.vehicle.state.shields.level = float("inf")
        calm.vehicle.state.health = 0.5
        calm.vehicle.state.shields.level = 1.0
        server = grpc.server(futures.ThreadPoolExecutor(max_workers=2))
        api_pb2_grpc.add_GameTelemetryServiceServicer_to_server(ScriptedGame([odd, calm]), server)
        port = server.add_insecure_port("127.0.0.1:0")
        server.start()
        rx, udp_port = free_udp_socket()
        try:
            code = bridge.run(PASS, port, udp_port, 0.40, log=lambda s: None, max_frames=2)
            frames = [json.loads(rx.recvfrom(65535)[0]) for _ in range(2)]
        finally:
            rx.close()
            server.stop(0)
        self.assertEqual(code, 0)
        self.assertIsNone(frames[0]["derived"]["hull_ratio"])
        self.assertEqual(frames[1]["derived"]["hull_ratio"], 0.5)
        self.assertFalse(frames[1]["derived"]["hit_hull"])


class TrackedContractTests(unittest.TestCase):
    """The game sends a contract's details once, then only its revision."""

    def test_the_contract_stays_between_two_revisions(self):
        def frame(revision=None, title=None):
            f = api_pb2.TelemetryStreamResponse()
            f.actor.state.uec_balance = 1
            if revision is not None:
                f.actor.state.tracked_contract.revision = revision
            if title is not None:
                f.actor.state.tracked_contract.details.title = title
            return bridge.frame_to_dict(f)

        def title(contract, cur):
            return bridge._get(contract.fill(cur), "actor", "state", "tracked_contract", "details", "title")

        contract = bridge.TrackedContract()
        # Nothing to show before the first details.
        self.assertIsNone(title(contract, frame(1)))
        # The game sends them once, then only the revision.
        self.assertEqual(title(contract, frame(1, "Deliver")), "Deliver")
        self.assertEqual(title(contract, frame(1)), "Deliver")
        # A new revision whose details come one frame later.
        self.assertEqual(title(contract, frame(2)), "Deliver")
        self.assertEqual(title(contract, frame(2, "Deliver, step 2")), "Deliver, step 2")
        # No longer tracked: gone at once. Tracked again, the same revision comes back.
        self.assertIsNone(title(contract, frame()))
        self.assertEqual(title(contract, frame(2)), "Deliver, step 2")
        # Another contract must not show the last one's text.
        self.assertIsNone(title(contract, frame()))
        self.assertIsNone(title(contract, frame(3)))
        # Loading, no player: no error.
        self.assertIsNone(title(contract, bridge.frame_to_dict(api_pb2.TelemetryStreamResponse())))

    def test_every_frame_the_bridge_sends_holds_the_contract(self):
        first, later = api_pb2.TelemetryStreamResponse(), api_pb2.TelemetryStreamResponse()
        first.actor.state.tracked_contract.revision = later.actor.state.tracked_contract.revision = 7
        first.actor.state.tracked_contract.details.title = "Deliver"
        server = grpc.server(futures.ThreadPoolExecutor(max_workers=2))
        api_pb2_grpc.add_GameTelemetryServiceServicer_to_server(ScriptedGame([first, later, later]), server)
        port = server.add_insecure_port("127.0.0.1:0")
        server.start()
        rx, udp_port = free_udp_socket()
        try:
            bridge.run(PASS, port, udp_port, 0.40, log=lambda s: None, max_frames=3)
            frames = [json.loads(rx.recvfrom(65535)[0]) for _ in range(3)]
        finally:
            rx.close()
            server.stop(0)
        self.assertEqual([f["actor"]["state"]["tracked_contract"]["details"]["title"] for f in frames], ["Deliver"] * 3)


class UnusablePassphraseTests(unittest.TestCase):
    def test_non_ascii_or_control_character_is_refused_quietly(self):
        for value in ("p\u00e9", "line\nbreak"):
            lines, seen = [], []
            code = bridge.run(value, 1, 1, 0.40, log=lines.append, status=lambda n, v: seen.append((n, v)))
            self.assertEqual(code, 2)
            self.assertIn(("passphrase", "refused"), seen)
            self.assertFalse([line for line in lines if value in line], "the value is never logged")


class CancelledError(grpc.RpcError):
    def code(self):
        return grpc.StatusCode.CANCELLED


class OpeningStream:
    """A stream that is still opening: it ends with CANCELLED only if cancelled, else it gives nothing."""
    def __init__(self):
        self.cancelled = False

    def cancel(self):
        self.cancelled = True

    def __iter__(self):
        if self.cancelled:
            raise CancelledError()
        return iter([])


class CancelRaceTests(unittest.TestCase):
    def test_cancel_while_the_stream_opens_still_cancels_it(self):
        control = bridge.Control()
        stream = OpeningStream()

        class Stub:
            def __init__(self, channel):
                pass

            def TelemetryStream(self, request, metadata=None):
                control.cancel()  # the window stops the bridge right now, before control.stream is set
                return stream

        real = bridge.api_pb2_grpc.GameTelemetryServiceStub
        bridge.api_pb2_grpc.GameTelemetryServiceStub = Stub
        rx, udp_port = free_udp_socket()
        try:
            code = bridge.run(PASS, 1, udp_port, 0.40, log=lambda s: None, control=control)
        finally:
            bridge.api_pb2_grpc.GameTelemetryServiceStub = real
            rx.close()
        self.assertTrue(stream.cancelled)
        self.assertEqual(code, 0)


class RetryTests(unittest.TestCase):
    """How long the bridge waits between two tries."""

    def run_with(self, grpc_port, waits):
        rx, udp_port = free_udp_socket()
        control = bridge.Control()
        control.stop = CountedStop(waits)
        bridge.run(PASS, grpc_port, udp_port, 0.40, log=lambda s: None, control=control)
        rx.close()
        return control.stop.waits

    def test_waits_grow_while_the_game_is_away(self):
        with socket.socket() as s:
            s.bind(("127.0.0.1", 0))
            dead_port = s.getsockname()[1]
        self.assertEqual(self.run_with(dead_port, 5), [1.0, 2.0, 4.0, 8.0, 10.0])

    def test_a_stream_that_delivers_frames_waits_one_second(self):
        server, port = start_fake_game()
        try:
            self.assertEqual(self.run_with(port, 3), [1.0, 1.0, 1.0])
        finally:
            server.stop(0)


class ReportTests(unittest.TestCase):
    """What the bridge tells the plugin about itself, for the Live status tab."""

    def test_the_game_goes_away_and_comes_back(self):
        s = bridge_session.Status(61710)
        s.passphrase = "saved"
        s.report("game", "waiting", 0)
        self.assertEqual(s.for_plugin(0), {"passphrase": "saved", "game": "waiting", "answers": True, "lost": False})
        s.report("unanswered", None, 1)
        self.assertFalse(s.for_plugin(12)["answers"], "between two tries the last answer still counts")
        self.assertTrue(s.for_plugin(17)["answers"])
        s.report("game", "connected", 20)
        s.report("game", "waiting", 30)
        s.report("game", "waiting", 31)
        self.assertTrue(s.for_plugin(31)["lost"])
        s.report("game", "connected", 40)
        self.assertFalse(s.for_plugin(40)["lost"])

    def test_nobody_on_the_games_port_is_reported(self):
        with socket.socket() as s:
            s.bind(("127.0.0.1", 0))
            dead_port = s.getsockname()[1]
        rx, udp_port = free_udp_socket()
        control, seen = bridge.Control(), []
        control.stop = CountedStop(1)
        bridge.run(PASS, dead_port, udp_port, 0.40, log=lambda s: None, control=control,
                   status=lambda name, value: seen.append(name))
        rx.close()
        self.assertIn("unanswered", seen)

    def test_the_plugin_is_told_at_once_then_every_second_and_never_the_passphrase(self):
        rx, udp_port = free_udp_socket()
        rx.settimeout(0.3)
        session = bridge_session.BridgeSession(FakeStore(PASS), {"SC_BRIDGE_UDP_PORT": str(udp_port)}, lambda *a, **k: 0)
        session.status.passphrase = "accepted"
        session.status.report("game", "connected", 0)
        session.status.report("game", "waiting", 0)
        session.status.report("unanswered", None, 0)
        got = []
        for now in (0, 0.5, 1.1):
            session.tell_plugin(now)
        session.status.report("game", "connected", 1.2)
        session.tell_plugin(1.2)
        try:
            while True:
                got.append(rx.recv(1000))
        except socket.timeout:
            pass
        rx.close()
        self.assertEqual(len(got), 3)
        # The same line as in plugin.Tests/DiagnosisTests.cs.
        self.assertEqual(got[0], b'SCTELEMETRY-BRIDGE {"passphrase": "accepted", "game": "waiting", "answers": false, "lost": true}')
        self.assertNotIn(PASS.encode(), b"".join(got))

    def test_a_starting_bridge_never_says_stopped(self):
        session = bridge_session.BridgeSession(FakeStore(PASS), {}, lambda *a, **k: 0)
        session.begin()
        self.assertEqual(session.status.for_plugin(0)["game"], "waiting")

    def test_it_reconnects_by_itself_when_the_game_restarts(self):
        server, port = start_fake_game()
        rx, udp_port = free_udp_socket()
        control = bridge.Control()
        t = threading.Thread(target=bridge.run, args=(PASS, port, udp_port, 0.40),
                             kwargs={"log": lambda s: None, "control": control}, daemon=True)
        t.start()
        try:
            rx.recv(65535)
            server.stop(0).wait()
            rx.settimeout(0.5)
            try:
                while True:
                    rx.recv(65535)   # what was still on its way
            except socket.timeout:
                pass
            server = grpc.server(futures.ThreadPoolExecutor(max_workers=4))
            api_pb2_grpc.add_GameTelemetryServiceServicer_to_server(FakeGame(), server)
            self.assertEqual(server.add_insecure_port("127.0.0.1:%d" % port), port)
            server.start()
            rx.settimeout(15)
            self.assertIn("derived", json.loads(rx.recv(65535)))
        finally:
            control.cancel()
            t.join(5)
            server.stop(0)
            rx.close()


class WindowLogicTests(unittest.TestCase):
    """The window's four lines and its settings file, without opening a window."""

    def test_lines_follow_the_reports(self):
        s = bridge_session.Status(61710)
        self.assertEqual(s.lines(0)[0][1], "Not set: paste it below")
        s.passphrase = "saved"
        s.report("game", "connected", 0)
        s.report("passphrase", "accepted", 0)
        for i in range(20):
            s.report("frame", "Drake Cutlass Black", 1 + i * 0.05)
        s.report("simhub", False, 2)
        lines = dict((label, text) for label, text, _ in s.lines(2))
        self.assertEqual(lines["Passphrase"], "Accepted by the game")
        self.assertEqual(lines["Game"], "Connected")
        self.assertEqual(lines["Telemetry"], "20 per second · Drake Cutlass Black")
        self.assertEqual(lines["SimHub"], "Not listening: is SimHub running?")
        self.assertEqual(dict((l, t) for l, t, _ in s.lines(10))["Telemetry"], "No data: in a menu or loading?")

    def test_settings_keep_only_the_close_choice_and_the_language(self):
        path = os.path.join(tempfile.mkdtemp(), "sub", "bridge-settings.json")
        self.assertEqual(bridge_app.load_settings(path)["close"], "ask")
        bridge_app.save_settings({"close": "tray", "passphrase": "never"}, path)
        with open(path, encoding="utf-8") as f:
            self.assertEqual(json.load(f), {"close": "tray"})
        self.assertEqual(bridge_app.load_settings(path)["close"], "tray")

    def test_a_damaged_settings_file_gives_the_defaults(self):
        path = os.path.join(tempfile.mkdtemp(), "bridge-settings.json")
        for text in ("", "{", "[]", "null", '"tray"', "3"):
            with open(path, "w", encoding="utf-8") as f:
                f.write(text)
            self.assertEqual(bridge_app.load_settings(path), {"close": "ask"}, text)


class LanguageTests(unittest.TestCase):
    """The window's language: which one, and its texts."""

    def setUp(self):
        self.addCleanup(bridge_words.use, "en")
        self.path = os.path.join(tempfile.mkdtemp(), "bridge-settings.json")
        windows = bridge_words.of_windows
        self.addCleanup(setattr, bridge_words, "of_windows", windows)
        bridge_words.of_windows = lambda: "it"

    def test_the_plugin_gives_it_and_it_is_kept(self):
        self.assertEqual(bridge_app.choose_language(["--tray", "--lang", "fr"], self.path), "fr")
        self.assertEqual(bridge_app.choose_language([], self.path), "fr", "opened by hand later")
        self.assertEqual(bridge_app.choose_language(["--lang", "en"], self.path), "en", "English on an Italian Windows")
        self.assertEqual(bridge_app.load_settings(self.path)["close"], "ask", "the close choice is still there")

    def test_else_windows_else_english(self):
        self.assertEqual(bridge_app.choose_language([], self.path), "it")
        bridge_words.of_windows = lambda: "ja"
        self.assertEqual(bridge_app.choose_language([], self.path), "en")
        self.assertEqual(bridge_app.choose_language(["--lang"], self.path), "en", "nothing after --lang")
        self.assertEqual(bridge_app.choose_language(["--lang", "../x"], self.path), "en", "not one of ours")

    def test_the_four_lines_in_every_language(self):
        for code in bridge_words.codes():
            bridge_words.use(code)
            s = bridge_session.Status(61710)
            s.report("game", "connected", 0)
            s.report("simhub", True, 0)
            s.report("frame", "Drake Cutlass Black", 0)
            texts = " ".join(text for _, text, _ in s.lines(0))
            self.assertIn("61710", texts)
            self.assertIn("Drake Cutlass Black", texts)
            self.assertNotIn("{", texts)
            self.assertEqual("Connected" in texts, code == "en")


class RecordingTests(unittest.TestCase):
    """A flight saved to a file the demo can replay, without what names the player."""

    def setUp(self):
        self.server, self.grpc_port = start_fake_game()
        self.folder = tempfile.mkdtemp()

    def tearDown(self):
        self.server.stop(0)

    def test_scrub_leaves_out_the_player_and_server(self):
        frame = {"actor": {"state": {"player_name": "Someone", "seat_name": "Pilot", "uec_balance": "123456",
                                     "crime_stat": 2, "location": {"jurisdiction": {"display_name": "Stanton"}},
                                     "tracked_contract": {"details": {"title": "Deliver"}}}},
                 "vehicle": {"state": {"quantum_travel": {"state": "QUANTUM_TRAVEL_STATE_TRAVELING", "destination": {
                     "id": "x", "display_name": "Orison"}}}},
                 "game": {"debug": {"shard_id": "x"}, "version": "4"},
                 "header": {"sequence": "7", "game_time_unix_ms": "1766000000000"}}
        before = json.dumps(frame, sort_keys=True)
        clean = recording.scrub(frame)
        self.assertEqual(clean, {"actor": {"state": {"seat_name": "Pilot"}}, "game": {"version": "4"},
                                 "vehicle": {"state": {"quantum_travel": {"state": "QUANTUM_TRAVEL_STATE_TRAVELING"}}},
                                 "header": {"sequence": "7"}})
        self.assertEqual(json.dumps(frame, sort_keys=True), before, "the frame sent to SimHub is untouched")

    def test_bridge_frames_are_recorded_and_read_back(self):
        rx, udp_port = free_udp_socket()
        recorder = recording.Recorder(self.folder)
        control = bridge.Control()
        control.recorder = recorder
        bridge.run(PASS, self.grpc_port, udp_port, 0.40, log=lambda s: None, max_frames=2, control=control)
        path = recorder.start()
        bridge.run(PASS, self.grpc_port, udp_port, 0.40, log=lambda s: None, max_frames=3, control=control)
        saved, frames = recorder.stop()
        rx.close()
        self.assertEqual(saved, path)
        self.assertTrue(path.endswith(".jsonl.gz"))
        self.assertEqual(frames, 3, "only frames sent while recording")
        replay = list(recording.read(path))
        self.assertEqual(len(replay), 3)
        times = [t for t, _ in replay]
        self.assertEqual(times, sorted(times))
        self.assertEqual(replay[0][1]["vehicle"]["state"]["name"], "RSI Aurora Mk I MR")
        self.assertNotIn("player_name", replay[0][1].get("actor", {}).get("state", {}))

    def test_recordings_follow_a_moved_documents_folder(self):
        def moved(window, folder, token, flags, buffer):
            buffer.value = r"E:\Moved\Documents"
            return 0

        with mock.patch.object(recording.ctypes, "windll", create=True) as windll:
            windll.shell32.SHGetFolderPathW.side_effect = moved
            self.assertEqual(recording.default_folder(), os.path.join(r"E:\Moved\Documents", "SC Telemetry recordings"))

    def test_the_usual_documents_folder_when_windows_does_not_answer(self):
        usual = os.path.join(os.path.expanduser("~"), "Documents", "SC Telemetry recordings")
        with mock.patch.object(recording.ctypes, "windll", create=True) as windll:
            windll.shell32.SHGetFolderPathW.return_value = -1
            self.assertEqual(recording.default_folder(), usual)

    def test_stop_without_recording(self):
        self.assertEqual(recording.Recorder(self.folder).stop(), (None, 0))


class BrokenFile:
    """A recording file on a disk that fails: every write and close raises."""
    def write(self, text):
        raise OSError(28, "No space left on device")

    def close(self):
        raise OSError(5, "Input/output error")


class FailureTests(unittest.TestCase):
    """An error outside gRPC must not silently stop the bridge or the window."""

    def setUp(self):
        self.server, self.grpc_port = start_fake_game()
        self.folder = tempfile.mkdtemp()

    def tearDown(self):
        self.server.stop(0)

    def test_a_failing_recording_does_not_stop_the_frames(self):
        rx, udp_port = free_udp_socket()
        recorder = recording.Recorder(self.folder)
        recorder.start()
        recorder.file.close()
        recorder.file = BrokenFile()
        control = bridge.Control()
        control.recorder = recorder
        code = bridge.run(PASS, self.grpc_port, udp_port, 0.40, log=lambda s: None, max_frames=3, control=control)
        received = [rx.recvfrom(65535) for _ in range(3)]
        rx.close()
        self.assertEqual((code, len(received)), (0, 3))
        self.assertFalse(recorder.recording)
        self.assertIn("Recording stopped", recorder.take_error())
        self.assertIsNone(recorder.take_error(), "the error is told once")

    def test_stop_never_raises_when_close_fails(self):
        recorder = recording.Recorder(self.folder)
        recorder.start()
        recorder.file.close()
        recorder.file = BrokenFile()
        path, frames = recorder.stop()
        self.assertFalse(recorder.recording)
        self.assertIsNotNone(recorder.take_error())

    def test_a_runner_that_raises_still_ends(self):
        def runner(*args, **kwargs):
            raise ValueError("Bearer " + PASS)

        session = bridge_session.BridgeSession(FakeStore(PASS), {}, runner)
        session.begin()
        session.worker.join(5)
        events = drain(session)
        self.assertEqual(events[-1], ("ended", (session.control, 1)))
        self.assertNotIn(PASS, repr(events), "the error message is never logged")


def drain(session):
    """Everything the bridge thread reported, in order."""
    events = []
    while not session.events.empty():
        events.append(session.events.get())
    return events


class BridgeSessionTests(unittest.TestCase):
    """What the window decides, without a window: which passphrase, and what a refusal forgets."""

    def refuse(self, store, env):
        """Runs a bridge the game refuses; returns what the window is asked to show."""
        session = bridge_session.BridgeSession(store, env, lambda *a, **k: 2)
        self.assertFalse(session.begin())
        session.worker.join(5)
        messages = [session.handle(kind, value, 0) for kind, value in drain(session)]
        return [m for m in messages if m]

    def test_refused_environment_passphrase_keeps_the_saved_one(self):
        store = FakeStore("good")
        asked = self.refuse(store, {"SC_TELEMETRY_PASSPHRASE": "bad"})
        self.assertEqual(store.saved, "good")
        self.assertNotIn("saved", asked[0])

    def test_refused_saved_passphrase_is_forgotten(self):
        store = FakeStore("good")
        asked = self.refuse(store, {})
        self.assertIsNone(store.saved)
        self.assertIn("saved", asked[0])

    def test_no_passphrase_asks(self):
        session = bridge_session.BridgeSession(FakeStore(None), {}, lambda *a, **k: 0)
        self.assertTrue(session.begin())
        self.assertIsNone(session.worker)

    def test_a_saved_passphrase_that_cannot_be_read_asks(self):
        for problem in (OSError("refused"), UnicodeDecodeError("utf-8", b"\xff", 0, 1, "invalid start byte")):
            def broken(problem=problem):
                raise problem
            store = FakeStore("good")
            store.read = broken
            session = bridge_session.BridgeSession(store, {}, lambda *a, **k: 0)
            self.assertTrue(session.begin())
            self.assertIsNone(session.worker)

    def test_a_typed_passphrase_is_saved_then_used(self):
        used = []
        store = FakeStore(None)
        session = bridge_session.BridgeSession(store, {}, lambda passphrase, *a, **k: used.append(passphrase) or 0)
        self.assertEqual(session.use_passphrase("  "), "Paste the passphrase first.")
        self.assertIsNone(session.use_passphrase(" typed "))
        session.worker.join(5)
        self.assertEqual((store.saved, used, session.status.passphrase), ("typed", ["typed"], "saved"))

    def test_a_typed_passphrase_that_could_not_be_saved_keeps_the_older_one(self):
        store = FakeStore("good")

        def full(value):
            raise OSError("no room")
        store.write = full
        session = bridge_session.BridgeSession(store, {}, lambda *a, **k: 2)
        session.use_passphrase("typed")
        self.assertEqual(session.status.passphrase, "given")
        session.worker.join(5)
        messages = [m for m in (session.handle(kind, value, 0) for kind, value in drain(session)) if m]
        self.assertEqual(store.saved, "good")
        self.assertNotIn("saved", messages[0])

    def test_an_unusable_paste_replaces_nothing(self):
        store = FakeStore("good")
        session = bridge_session.BridgeSession(store, {}, lambda *a, **k: 0)
        for value in ("p\u00e9", "line\nbreak"):
            message = session.use_passphrase(value)
            self.assertIn("accent", message)
            self.assertNotIn(value, message)
        self.assertEqual((store.saved, session.worker), ("good", None))

    def test_a_late_end_from_an_older_bridge_is_ignored(self):
        session = bridge_session.BridgeSession(FakeStore("good"), {}, lambda *a, **k: 2)
        session.begin()
        session.worker.join(5)
        old = drain(session)[-1][1][0]
        session.control = object()   # a newer bridge
        self.assertIsNone(session.handle("ended", (old, 2), 0))
        self.assertEqual(session.status.passphrase, "saved")

    def test_the_session_needs_no_window(self):
        # A fresh Python: importing the session must not load tkinter.
        import subprocess
        check = "import sys; sys.path.insert(0, %r); import bridge_session; print('tkinter' in sys.modules)" % HERE
        self.assertEqual(subprocess.run([sys.executable, "-c", check], capture_output=True, text=True).stdout.strip(),
                         "False")


@unittest.skipUnless(passphrase_store.available(), "Windows Credential Manager is Windows only")
class CredentialManagerTests(unittest.TestCase):
    """The real Windows store, under a test name so a saved passphrase is never touched."""
    TARGET = "SC Telemetry for SimHub/test entry, safe to delete"

    def tearDown(self):
        passphrase_store.delete(self.TARGET)

    def test_save_read_replace_delete(self):
        self.assertIsNone(passphrase_store.read(self.TARGET))
        passphrase_store.write("first-value", self.TARGET)
        self.assertEqual(passphrase_store.read(self.TARGET), "first-value")
        passphrase_store.write("second-value-é", self.TARGET)
        self.assertEqual(passphrase_store.read(self.TARGET), "second-value-é")
        self.assertTrue(passphrase_store.delete(self.TARGET))
        self.assertIsNone(passphrase_store.read(self.TARGET))
        self.assertFalse(passphrase_store.delete(self.TARGET))


if __name__ == "__main__":
    unittest.main(verbosity=2)
