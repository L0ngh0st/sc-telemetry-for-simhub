"""gen_fields.py - writes plugin/Fields.g.cs: one SimHub property per official telemetry field.

Walks the generated protobuf descriptors (bridge/gen, from the SDK 5.0.4 schema), so the
property list always matches the schema the bridge sends. Rerun after a new SDK release.

Path rules (must match sc_official_bridge.frame_to_dict):
  singular message     -> recurse, path joined with '.'
  scalar / enum        -> one property: number (int, float, bool as 1/0), string (enum name, string)
  repeated scalar      -> path.count plus path.0 .. path.(MAX_ITEMS-1)
  repeated message     -> path.count only
  reserved fields      -> skipped (the schema reserves them; they are never sent)
  plus the bridge's 'derived' block and the plugin's sums (fixed lists below)

Run:  python tools/gen_fields.py
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, ".."))
sys.path.insert(0, os.path.join(ROOT, "bridge", "gen"))

from google.protobuf.descriptor import FieldDescriptor as FD  # noqa: E402
from sc.game.telemetry.v1 import api_pb2  # noqa: E402

MAX_ITEMS = 8
OUT = os.path.join(HERE, "..", "plugin", "Fields.g.cs")

DERIVED = [
    ("derived.hull_ratio", "number"),
    ("derived.hull_low", "number"),
    ("derived.shield_level", "number"),
    ("derived.has_shields", "number"),
    ("derived.hit_shield", "number"),
    ("derived.hit_hull", "number"),
    ("derived.hit_damage_shield", "number"),
    ("derived.hit_damage_hull", "number"),
    ("derived.hit_annunciator_active", "number"),
    ("derived.missile_warning_active", "number"),
    ("derived.dead", "number"),
    ("derived.downed", "number"),
]

# Added up by the plugin (Frame.cs) from a list of messages, which itself gives only its count.
PLUGIN = [
    ("weapons.countermeasures.decoys", "number"),
    ("weapons.countermeasures.noise", "number"),
]

# The plugin's own properties (plugin/SCTelemetry.cs, Init): they are not in the schema, so they are listed by hand. The page lists
# them too, in the player's language (PropertyPage.Own): check_paths.py compares the names and the types.
OWN = [
    ("Connected", "number", "1 while frames arrive, 0 after half a second without one"),
    ("Status", "text", "What the receiver is doing, in one line"),
    ("PacketsPerSec", "number", "Frames received during the last second"),
    ("PacketsTotal", "number", "Frames received since SimHub started"),
    ("ParseErrors", "number", "Packets that were not a telemetry frame"),
    ("Version", "text", "The plugin's version"),
    ("Explosion", "number", "0 to 1 over four seconds, once, when the pilot dies or the hull reaches zero; 0 otherwise"),
    ("Hit", "number", "0 to 1 over 1.2 seconds for each impact; 0 otherwise"),
    ("HitHull", "number", "1 when the last impact reached the hull, not only the shield"),
    ("HitSide", "text", "`front`, `back`, `left`, `right`, or empty when the ship does not tell"),
    ("GStrain", "number", "An estimate from the G-force: 0 to 1 as too much G darkens the pilot's sight, 0 to -1 as negative G reddens it; 0 in normal flight"),
    ("Jump", "number", "0 to 1 over one second when a quantum jump starts; 0 otherwise"),
    ("JumpCharge", "number", "0 to 1 while the quantum drive spools up, then while it aligns (the mean of spool and calibration); 0 once full, and otherwise"),
    ("JumpArrival", "number", "0 to 1 over 1.2 seconds when a quantum travel ends; 0 otherwise"),
    ("JumpCooldown", "number", "1 falling to 0 over the whole cooldown of the quantum drive after a travel; 0 otherwise"),
    ("GearKick", "number", "0 to 1 over 0.18 seconds when the landing gear starts to move, and again when it locks; 0 otherwise"),
    ("GearMoving", "number", "1 while the landing gear moves, until the last kick; 0 otherwise"),
    ("BoostKick", "number", "0 to 1 over 0.25 seconds when the boost starts; 0 otherwise"),
    ("ShakerLowestPitch", "number", "The lowest pitch the player can feel, in hertz, as chosen on Start here: 25 to 60. For the pitch formula of your own effects: `44 + [SCTelemetry.ShakerLowestPitch] - 25`"),
    ("ShakerTest", "number", "1 during each buzz of the test of the lowest pitch, 0 otherwise"),
    ("ShakerTestPitch", "number", "The pitch of that test now, in hertz"),
    ("Stance", "text", "Where the player is: `seated`, `foot`, `eva` (a spacewalk), or empty when the game does not say"),
    ("StanceChange", "number", "0 to 1 over 1.5 seconds when the player goes from one to another; 0 otherwise"),
    ("View", "text", "what the HUD shows beside the ship: `ship`, `landing`, `quantum`, `combat`, `systems`, or empty out of a ship"),
    ("ViewChange", "number", "0 to 1 over 1.2 seconds when the view changes; 0 otherwise"),
    ("ViewFrom", "text", "the view that is leaving while `ViewChange` runs"),
    ("ViewChoice", "text", "the view held with a key of the HUD: `ship`, `quantum`, `combat`, `systems`, or `auto`"),
    ("Heartbeat", "number", "0 to 1 through each heartbeat, repeating at the player's heart rate; the beat is at 0. Stays 0 without a heart rate"),
    ("Theme", "text", "The dashboard theme: `origin`, `rsi`, `aegis`, `anvil`, `drake`, `crusader`, `misc` or `default`"),
    ("Accent", "text", "The HUD's main colour now, as `RRGGBB`: the theme's, turning red as the hull fails"),
    ("AccentBright", "text", "The light tone of `Accent`, as `RRGGBB`"),
]

# What a number means, from the comments of the schema. A path ending in a dot covers all that starts with it, the first line
# that matches wins. A bool is yes or no and an enum lists its names, both from the schema itself. plugin/PropertyPage.cs
# (Meaning) turns the codes into words; "unit m" reads "in m".
VALUES = [
    ("header.game_time_unix_ms", "unixms"),
    ("header.sequence", "whole"),
    ("vehicle.state.flight.instruments.speed", "unit m/s"),
    ("vehicle.state.flight.instruments.vertical_speed_indicator", "unit m/s"),
    ("vehicle.state.flight.instruments.altitude", "unit m"),
    ("vehicle.state.flight.instruments.radar_altitude", "unit m"),
    ("vehicle.state.flight.instruments.atmospheric_density", "unit kg/m³"),
    ("vehicle.state.flight.instruments.heading", "heading"),
    ("vehicle.state.flight.instruments.g_meter.", "unit G"),
    ("vehicle.state.flight.instruments.", "ratio"),
    ("vehicle.state.shields.", "ratio"),
    ("vehicle.state.health", "ratio"),
    ("vehicle.state.quantum_travel.eta_seconds", "unit s"),
    ("vehicle.state.quantum_travel.remaining_distance_m", "unit m"),
    ("vehicle.state.quantum_travel.", "ratio"),
    ("weapons.", "whole"),
    ("actor.vitals.body_temperature.", "unit °C"),
    ("actor.vitals.heart_rate", "beats"),
    ("actor.vitals.gravity", "unit G"),
    ("actor.vitals.pressure", "unit atm"),
    ("actor.vitals.intoxication_level", "drug"),
    ("actor.vitals.", "number"),
    ("actor.environment.external_temperature", "unit °C"),
    ("actor.environment.ambient_radiation_rate", "number"),
    ("actor.state.uec_balance", "unit UEC"),
    ("actor.state.tracked_contract.details.ends_at_unix_ms", "unixms"),
    ("actor.state.", "whole"),
    ("force_feedback.", "ratio"),
    ("game.debug.fps", "fps"),
    ("game.debug.server.fps", "fps"),
    ("game.debug.server.hitch_count", "whole"),
    ("game.debug.vram.", "unit MB"),
    ("game.debug.network.packet_loss_percent", "percent"),
    ("game.debug.network.bits_per_second_", "bits"),
    ("game.debug.universe_time_unix_ms", "unixms"),
    ("game.debug.", "unit ms"),
    ("derived.hull_ratio", "ratio"),
    ("derived.shield_level", "ratio"),
    ("derived.hit_damage_", "ratio"),
    ("derived.", "yesno"),
]
IN_WORDS = {"yesno": "0 or 1", "ratio": "0 to 1", "whole": "whole number, from 0", "number": "any number", "text": "any text",
            "heading": "0 to 360 degrees", "percent": "0 to 100, in percent", "beats": "beats a minute",
            "drug": "0 sober, 1 mildly intoxicated, 2 intoxicated, 3 overdosed", "unixms": "milliseconds since 1970, UTC",
            "bits": "bits a second", "fps": "frames a second"}
# path: the code of its values, or the names of an enum. Filled by walk().
meanings = {}


def meaning(path, field=None):
    if path.endswith(".count"):
        return "whole"
    if field is not None and field.type == FD.TYPE_BOOL:
        return "yesno"
    if field is not None and field.type == FD.TYPE_STRING:
        return "text"
    if field is not None and field.type == FD.TYPE_ENUM:
        names = [v.name for v in field.enum_type.values]
        start = names[0][:-len("UNSPECIFIED")]   # every enum of the schema starts with <NAME>_UNSPECIFIED
        assert all(name.startswith(start) for name in names), names
        return start + " + " + ", ".join(name[len(start):] for name in names)
    for start, code in VALUES:
        if path == start or (start[-1] in "._" and path.startswith(start)):
            return code
    raise SystemExit("gen_fields.VALUES says nothing about " + path)


def in_words(code):
    return "in " + code[len("unit "):] if code.startswith("unit ") else IN_WORDS.get(code, code)


NUMERIC = {FD.TYPE_DOUBLE, FD.TYPE_FLOAT, FD.TYPE_INT32, FD.TYPE_INT64, FD.TYPE_UINT32,
           FD.TYPE_UINT64, FD.TYPE_SINT32, FD.TYPE_SINT64, FD.TYPE_FIXED32, FD.TYPE_FIXED64,
           FD.TYPE_SFIXED32, FD.TYPE_SFIXED64}


def walk(msg_desc, prefix, out):
    for f in msg_desc.fields:
        path = prefix + f.name
        repeated = f.is_repeated
        if f.type == FD.TYPE_MESSAGE:
            if repeated:
                out.append((path + ".count", "number"))
                meanings[path + ".count"] = "whole"
            else:
                walk(f.message_type, path + ".", out)
        elif repeated:
            out.append((path + ".count", "number"))
            meanings[path + ".count"] = "whole"
            kind = "number" if f.type in NUMERIC or f.type == FD.TYPE_BOOL else "string"
            for i in range(MAX_ITEMS):
                out.append((path + "." + str(i), kind))
                meanings[path + "." + str(i)] = meaning(path + "." + str(i), f)
        elif f.type == FD.TYPE_STRING or f.type == FD.TYPE_ENUM:
            out.append((path, "string"))
            meanings[path] = meaning(path, f)
        else:
            out.append((path, "number"))
            meanings[path] = meaning(path, f)


def main():
    fields = []
    walk(api_pb2.TelemetryStreamResponse.DESCRIPTOR, "", fields)
    fields.extend(DERIVED + PLUGIN)
    for path, _ in DERIVED + PLUGIN:
        meanings[path] = meaning(path)
    # The bridge's 'header' and 'game' etc. are already included by the walk.
    numbers = [p for p, k in fields if k == "number"]
    strings = [p for p, k in fields if k == "string"]

    def cs_list(items):
        return ",\n".join('        "%s"' % p for p in items)

    text = """// <auto-generated> by tools/gen_fields.py from the SDK 5.0.4 schema.
// Do not edit by hand: rerun the generator. </auto-generated>
namespace StarCitizenTelemetry
{
    public static class Fields
    {
        /// Fields sent as numbers. Booleans are 1 or 0.
        public static readonly string[] Numbers = new string[]
        {
%s
        };

        /// Fields sent as strings (enum names and text).
        public static readonly string[] Strings = new string[]
        {
%s
        };

        /// Every field in the order of the schema, with the code of its values (PropertyPage.Meaning) or the names it takes.
        public static readonly string[,] Values = new string[,]
        {
%s
        };
    }
}
""" % (cs_list(numbers), cs_list(strings), ",\n".join('        { "%s", "%s" }' % (p, meanings[p]) for p, _ in fields))
    with open(OUT, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
    print("wrote %s: %d number fields, %d string fields" % (os.path.normpath(OUT), len(numbers), len(strings)))
    write_property_doc(fields)


def write_property_doc(fields):
    """docs/PROPERTIES.md: every property, its type, the schema path it comes from."""
    derived = {p for p, _ in DERIVED}
    lines = [
        "# SC Telemetry properties",
        "",
        "Generated by `tools/gen_fields.py` from the SDK 5.0.4 schema. Do not edit by hand.",
        "",
        "- **Input**: the game field, as the bridge reads it from the telemetry service (the schema path).",
        "- **Output**: the SimHub property the plugin publishes, named `SCTelemetry.<path>`.",
        "- **Type**: `number` (booleans are 1 or 0) or `text` (enum names and strings).",
        "- **Values**: what it can read. Names that start alike are written once: `DOOR_OPEN_STATE_ + OPENED` is `DOOR_OPEN_STATE_OPENED`.",
        "- **Origin**: `schema` for a game field; `bridge` for a value the bridge computes (`derived`); `plugin` for one the plugin adds up.",
        "",
        "The same list, in groups and with the value SimHub reads now, is in the plugin: **Build your own**, **All the properties**.",
        "",
        "| Output (SimHub property) | Type | Values | Input (schema path) | Origin |",
        "|---|---|---|---|---|",
    ]
    for path, kind in fields:
        origin = "bridge" if path in derived else "plugin" if (path, kind) in PLUGIN else "schema"
        kind_text = "number" if kind == "number" else "text"
        lines.append("| `SCTelemetry.%s` | %s | %s | `%s` | %s |" % (path, kind_text, in_words(meanings[path]), path, origin))
    lines.append("")
    lines.append("Repeated values: `.count` is the number of items; `.0` to `.%d` are the first items (scalar lists)." % (MAX_ITEMS - 1))
    lines.append("")
    lines += [
        "## The plugin's own properties",
        "",
        "Computed by the plugin itself, for effects that last longer than one frame.",
        "",
        "| Output (SimHub property) | Type | What it gives |",
        "|---|---|---|",
        *("| `SCTelemetry.%s` | %s | %s |" % row for row in OWN),
        "",
    ]
    doc = os.path.normpath(os.path.join(HERE, "..", "docs", "PROPERTIES.md"))
    with open(doc, "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines))
    print("wrote %s: %d properties" % (doc, len(fields)))


if __name__ == "__main__":
    main()
