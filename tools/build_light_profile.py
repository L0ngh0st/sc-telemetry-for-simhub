"""Build the SimHub light profiles from their effect scripts: ambient lights, light strips and light matrices.

Reads  profiles/<folder>/src/*.js (one file per effect, in file-name order; a matrix effect also gets the shared drawing tools)
       profiles/ambient-lights/src/profile-template.json (the fields SimHub expects around them, the same for all)
Writes profiles/ambient-lights/SC-Telemetry-ambient-warnings.ledsprofile
       profiles/light-strip/SC-Telemetry-light-strip.ledsprofile
       profiles/light-matrix/SC-Telemetry-light-matrix-8x8.ledsprofile

The template was taken from a profile SimHub 9.13.13 saved itself (2026-12-20).
Run:  python tools/build_light_profile.py
"""
import json
import pathlib
import uuid

PROFILES = pathlib.Path(__file__).resolve().parent.parent / "profiles"
# Folder, file, lights per effect (SimHub lets the user change it), and what differs from the template.
# A ProfileId never changes: with it, SimHub knows an update from a new profile.
BUILDS = [
    ("ambient-lights", "SC-Telemetry-ambient-warnings", 8, {}),
    ("light-strip", "SC-Telemetry-light-strip", 16,
     {"Name": "SC Telemetry - light strip", "ProfileId": "6b0f3a52-7d1e-4c8a-9e35-2f4a81c7d690"}),
    # DeviceKind 2 is SimHub's name for a matrix of 8 by 8 lights.
    ("light-matrix", "SC-Telemetry-light-matrix-8x8", None,
     {"Name": "SC Telemetry - light matrix 8x8", "ProfileId": "c2d94e17-5b3a-4f60-8a7e-91d3b6e0f452", "DeviceKind": 2}),
]
# SimHub draws a list from first to last, so the last matrix effect wins: the file names go from the least urgent to the most.
OFF_AT_FIRST = {"1-shield-down"}


def effect(script, lights):
    """One Scripted content effect. Interpreter 1 is Javascript, JSExt 0 means no extensions needed.

    SimHub stores CRLF line ends.
    """
    code = script.read_text(encoding="utf-8").rstrip("\n").replace("\n", "\r\n")
    return {
        "ContentFormula": {"JSExt": 0, "Interpreter": 1, "Expression": code},
        "LedCount": lights,
        "ContainerType": "ScriptedContent",
    }


def matrix_effect(script):
    """One effect for a matrix. SimHub has another type for these, with its own size, place, name and switch."""
    code = script.read_text(encoding="utf-8")
    tools = ["shared.js"] + (["shared-hit.js"] if "towards(" in code else [])
    code = "".join([code] + [(script.parent / t).read_text(encoding="utf-8") for t in tools])
    title = code.split("\n", 1)[0].removeprefix("// SC Telemetry - ").split(" (")[0]
    return {
        "ContentFormula": {"JSExt": 0, "Interpreter": 1, "Expression": code.rstrip("\n").replace("\n", "\r\n")},
        "Rows": 8, "Columns": 8, "StartPositionMatrix": 1, "StartPositionX": 1, "StartPositionY": 1,
        "ContainerId": str(uuid.uuid5(uuid.NAMESPACE_URL, "sc-telemetry/light-matrix/" + script.stem)),
        "ContainerType": "ScriptedContentContainer",
        "Description": title[0].upper() + title[1:],
        "IsEnabled": script.stem not in OFF_AT_FIRST,
        "DeviceKind": 2,
    }


def main():
    template = (PROFILES / "ambient-lights" / "src" / "profile-template.json").read_text(encoding="utf-8")
    for folder, name, lights, changes in BUILDS:
        profile = {**json.loads(template), **changes}
        scripts = sorted((PROFILES / folder / "src").glob("[0-9]*.js"))
        profile["LedContainers"] = [effect(s, lights) if lights else matrix_effect(s) for s in scripts]
        out = PROFILES / folder / (name + ".ledsprofile")
        out.write_text(json.dumps(profile, indent=2) + "\n", encoding="utf-8", newline="\n")
        print("wrote %s with %d effects: %s" % (out.name, len(scripts), ", ".join(s.stem for s in scripts)))


if __name__ == "__main__":
    main()
