"""sc_official_bridge.py - Star Citizen official telemetry -> UDP JSON for SimHub.

Reads the game's own local gRPC telemetry service (GameTelemetryService, schema
sc.game.telemetry.v1, see proto/) and sends one JSON datagram per frame to
UDP 127.0.0.1:61710. Every field of every frame is sent under its schema name,
so nothing is dropped. A "derived" block adds the values the effects use.

A SimHub plugin (not in this file) reads that JSON and exposes the values as
SimHub properties. The motion platform is not touched here.

Settings (environment):
  SC_TELEMETRY_PASSPHRASE  the passphrase from the game's Comms options (required).
                           Never written to logs or files.
  SC_TELEMETRY_PORT        gRPC port of the game service (default 2942).
  SC_BRIDGE_UDP_PORT       UDP port for SimHub (default 61710).
  SC_HULL_LOW              hull ratio below which hull_low is true (default 0.40,
                           a placeholder to tune in game, not a validated value).
"""
import json
import os
import socket
import sys
import time

import grpc
from google.protobuf import json_format

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "gen"))

from sc.game.telemetry.v1 import api_pb2, api_pb2_grpc  # noqa: E402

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


def derive(cur, prev, hull_low_threshold):
    """Add the effect-facing values under 'derived'. prev is the previous frame dict or None."""
    hull = _get(cur, "vehicle", "state", "health")
    shield = _get(cur, "vehicle", "state", "shields", "level")
    hit_state = _get(cur, "vehicle", "state", "annunciators", "hit")
    misl_state = _get(cur, "vehicle", "state", "annunciators", "misl")
    events = [e.get("type") for e in _get(cur, "events", "events") or []]

    hull_drop = 0.0
    shield_drop = 0.0
    if prev is not None:
        p_hull = _get(prev, "vehicle", "state", "health")
        p_shield = _get(prev, "vehicle", "state", "shields", "level")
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


def run(passphrase, grpc_port, udp_port, hull_low_threshold, log=print, max_frames=None):
    """Stream frames and forward them. max_frames stops after that many frames (for tests)."""
    target = "127.0.0.1:%d" % grpc_port
    udp = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    udp_target = ("127.0.0.1", udp_port)
    metadata = [("authorization", "Bearer " + passphrase)]
    prev = None
    sent = 0
    backoff = 1.0
    log("bridge: telemetry %s -> UDP %s:%d (hull low < %.2f)" % (target, udp_target[0], udp_target[1], hull_low_threshold))
    while True:
        channel = grpc.insecure_channel(target)
        stub = api_pb2_grpc.GameTelemetryServiceStub(channel)
        try:
            stream = stub.TelemetryStream(api_pb2.TelemetryStreamRequest(), metadata=metadata)
            log("bridge: stream open")
            backoff = 1.0
            for response in stream:
                cur = derive(frame_to_dict(response), prev, hull_low_threshold)
                udp.sendto(json.dumps(cur).encode("utf-8"), udp_target)
                prev = cur
                sent += 1
                if max_frames is not None and sent >= max_frames:
                    udp.close()
                    return 0
        except grpc.RpcError as e:
            code = e.code()
            if code == grpc.StatusCode.UNAUTHENTICATED:
                # Wrong or regenerated passphrase: retrying cannot help. Say so and stop.
                log("bridge: UNAUTHENTICATED. Check SC_TELEMETRY_PASSPHRASE against the game's Comms settings.")
                return 2
            log("bridge: stream ended (%s), retrying in %.0f s" % (code.name, backoff))
        finally:
            channel.close()
        prev = None
        time.sleep(backoff)
        backoff = min(backoff * 2, 10.0)


def main():
    passphrase = os.environ.get("SC_TELEMETRY_PASSPHRASE", "").strip()
    if not passphrase:
        print("Set SC_TELEMETRY_PASSPHRASE to the passphrase from the game's Comms options.", file=sys.stderr)
        return 1
    grpc_port = int(os.environ.get("SC_TELEMETRY_PORT", "2942"))
    udp_port = int(os.environ.get("SC_BRIDGE_UDP_PORT", "61710"))
    hull_low = float(os.environ.get("SC_HULL_LOW", "0.40"))
    return run(passphrase, grpc_port, udp_port, hull_low, log=lambda s: print(s, flush=True))


if __name__ == "__main__":
    sys.exit(main())
