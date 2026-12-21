"""Tests for sc_official_bridge against a fake game server on localhost.

Run:  python bridge/test_bridge.py
No game, no SimHub, no motion hardware: a scripted gRPC server stands in for the game.
"""
import json
import os
import socket
import sys
import threading
import unittest
from concurrent import futures

import grpc

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(HERE, "gen"))

import sc_official_bridge as bridge  # noqa: E402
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


if __name__ == "__main__":
    unittest.main(verbosity=2)
