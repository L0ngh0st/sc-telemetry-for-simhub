"""check_paths.py - checks that every path the bridge sends has a SimHub property in Fields.g.cs.

Flattens the bridge's JSON exactly as the plugin does (Frame in Frame.cs) and reports any path
with no matching property, and any generated property the sample frames never fill. Also checks that every
key in the demo's hand-written JSON (DemoFrame in Demo.cs) is a segment of a real property path, that
derive() makes exactly the values in gen_fields.DERIVED, that the plugin's own properties are the same in the plugin, on its page
and in gen_fields.OWN (docs/PROPERTIES.md), that the tutorial counts them right, and that the plugin's MaxItems (Frame.cs) equals gen_fields.MAX_ITEMS.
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
from gen_fields import DERIVED, MAX_ITEMS, OWN  # noqa: E402

FRAME_CS = os.path.join(HERE, "..", "plugin", "Frame.cs")
FIELDS_CS = os.path.join(HERE, "..", "plugin", "Fields.g.cs")
DEMO_CS = os.path.join(HERE, "..", "plugin", "Demo.cs")
TUTORIAL = os.path.join(HERE, "..", "docs", "TUTORIAL.md")


def demo_keys():
    """The keys of the demo's JSON: written as \\"name\\": between 'string json =' and 'return json;' in Demo.cs."""
    text = open(DEMO_CS, encoding="utf-8").read()
    block = text.split("string json =")[1].split("return json;")[0]
    return set(re.findall(r'\\"([A-Za-z_][A-Za-z0-9_]*)\\":', block))


def load_fields():
    text = open(FIELDS_CS, encoding="utf-8").read()
    numbers_block = text.split("Numbers = new string[]")[1].split("};")[0]
    strings_block = text.split("Strings = new string[]")[1].split("};")[0]
    numbers = re.findall(r'"([^"]+)"', numbers_block)
    strings = re.findall(r'"([^"]+)"', strings_block)
    return set(numbers), set(strings)


def flatten(prefix, value, into):
    """Same rules as Frame in plugin/Frame.cs."""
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
    # The derived block: the keys derive() makes must be the generator's DERIVED list, both ways.
    made = set(bridge.derive(bridge.frame_to_dict(scripted_frames()[0]), None, 0.40)["derived"])
    listed = {name[len("derived."):] for name, _ in DERIVED}
    if made != listed:
        print("derive() and gen_fields.DERIVED differ: only in derive(): %s; only in DERIVED: %s"
              % (sorted(made - listed) or "none", sorted(listed - made) or "none"))
        return 1
    print("derive() makes exactly the DERIVED values: OK")
    # The page lists by hand the properties the plugin makes itself.
    plugin = lambda name: open(os.path.join(HERE, "..", "plugin", name), encoding="utf-8").read()
    attached = set(re.findall(r'AttachDelegate\("(\w+)"', plugin("SCTelemetry.cs")))
    shown = set(re.findall(r'(?:Number|Text)\("(\w+)", T\(', plugin("PropertyPage.cs")))
    if attached != shown:
        print("SCTelemetry.Init and PropertyPage.Own differ: only made: %s; only listed: %s"
              % (sorted(attached - shown) or "none", sorted(shown - attached) or "none"))
        return 1
    print("the page lists the plugin's %d own properties: OK" % len(shown))
    # docs/PROPERTIES.md takes them from gen_fields.OWN: same names, same types.
    page = {name: "text" if kind == "Text" else "number"
            for kind, name in re.findall(r'(Number|Text)\("(\w+)", T\(', plugin("PropertyPage.cs"))}
    documented = {name: kind for name, kind, _ in OWN}
    if page != documented:
        print("PropertyPage.Own and gen_fields.OWN differ: %s" % sorted({n for n, _ in page.items() ^ documented.items()}))
        return 1
    print("docs/PROPERTIES.md lists the same: OK")
    counts = tuple(map(int, re.findall(r"publishes (\d+) properties: (\d+) from the game and the bridge "
                                       r"\((\d+) numbers, (\d+) text\), and (\d+) of its own", open(TUTORIAL, encoding="utf-8").read())[0]))
    right = (len(generated) + len(OWN), len(generated), len(numbers), len(strings), len(OWN))
    if counts != right:
        print("docs/TUTORIAL.md counts the properties as %s, they are %s" % (counts, right))
        return 1
    print("docs/TUTORIAL.md counts %d properties: OK" % right[0])
    # The plugin keeps as many list items as the generator lists properties for.
    found = re.search(r"MaxItems = (\d+)", open(FRAME_CS, encoding="utf-8").read())
    if not found or int(found.group(1)) != MAX_ITEMS:
        print("Frame.cs MaxItems is %s, gen_fields.MAX_ITEMS is %d" % (found and found.group(1), MAX_ITEMS))
        return 1
    print("Frame.cs MaxItems = gen_fields.MAX_ITEMS = %d: OK" % MAX_ITEMS)
    # The demo's hull-low limit is the bridge's default.
    found = re.search(r"const double HullLow = ([0-9.]+);", open(DEMO_CS, encoding="utf-8").read())
    if not found or float(found.group(1)) != bridge.HULL_LOW:
        print("Demo.cs HullLow is %s, sc_official_bridge.HULL_LOW is %s" % (found and found.group(1), bridge.HULL_LOW))
        return 1
    print("demo HullLow = bridge HULL_LOW = %s: OK" % bridge.HULL_LOW)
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
