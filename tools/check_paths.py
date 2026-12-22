"""check_paths.py - checks that every path the bridge sends has a SimHub property in Fields.g.cs.

Flattens the bridge's JSON exactly as the plugin does (Frame in Receiver.cs) and reports any path
with no matching property, and any generated property the sample frames never fill. Also checks that every
key in the demo's hand-written JSON (DemoSender in TelemetryPage.cs) is a segment of a real property path.
Uses the scripted frames from bridge/test_bridge.py, so no game is needed.

Run:  python tools/check_paths.py
"""
import json
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, ".."))
sys.path.insert(0, os.path.join(ROOT, "bridge"))
sys.path.insert(0, os.path.join(ROOT, "bridge", "gen"))

import sc_official_bridge as bridge  # noqa: E402
from test_bridge import scripted_frames  # noqa: E402

MAX_ITEMS = 8
FIELDS_CS = os.path.join(HERE, "..", "plugin", "Fields.g.cs")
PAGE_CS = os.path.join(HERE, "..", "plugin", "TelemetryPage.cs")


def demo_keys():
    """The keys of the demo's JSON: written as \\"name\\": between 'string json' and 'byte[] data'."""
    text = open(PAGE_CS, encoding="utf-8").read()
    block = text.split("string json =")[1].split("byte[] data")[0]
    return set(re.findall(r'\\"([A-Za-z_][A-Za-z0-9_]*)\\":', block))


def load_fields():
    text = open(FIELDS_CS, encoding="utf-8").read()
    numbers_block = text.split("Numbers = new string[]")[1].split("};")[0]
    strings_block = text.split("Strings = new string[]")[1].split("};")[0]
    numbers = re.findall(r'"([^"]+)"', numbers_block)
    strings = re.findall(r'"([^"]+)"', strings_block)
    return set(numbers), set(strings)


def flatten(prefix, value, into):
    """Same rules as Frame in plugin/Receiver.cs."""
    if isinstance(value, dict):
        for k, v in value.items():
            flatten(k if prefix == "" else prefix + "." + k, v, into)
        return
    if isinstance(value, list):
        into[prefix + ".count"] = float(len(value))
        scalars = len(value) == 0 or not isinstance(value[0], dict)
        if scalars:
            for i, item in enumerate(value[:MAX_ITEMS]):
                into["%s.%d" % (prefix, i)] = item
        return
    if prefix:
        into[prefix] = value


def main():
    numbers, strings = load_fields()
    generated = numbers | strings
    seen = set()
    problems = []
    for frame in scripted_frames():
        flat = {}
        flatten("", bridge.frame_to_dict(frame), flat)
        for path in flat:
            seen.add(path)
            if path not in generated:
                problems.append(path)
    # Derived block is added by the bridge, not by the proto; it is in the generator too.
    print("generated properties: %d (numbers %d, strings %d)" % (len(generated), len(numbers), len(strings)))
    print("paths sent by the bridge in the sample frames: %d" % len(seen))
    if problems:
        print("MISSING properties for: " + ", ".join(sorted(set(problems))))
        return 1
    segments = {part for path in generated for part in path.split(".")}
    unknown = sorted(demo_keys() - segments)
    if unknown:
        print("the demo sends keys no property has: " + ", ".join(unknown))
        return 1
    print("every key the demo sends is part of a property path: OK")
    print("every path the bridge sent has a property: OK")
    unfilled = sorted(generated - seen)
    print("generated but not filled by the sample frames: %d (mostly sub-frames the samples do not carry)" % len(unfilled))
    return 0


if __name__ == "__main__":
    sys.exit(main())
