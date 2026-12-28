"""Build the SimHub light profiles from their effect scripts: ambient lights, and light strips.

Reads  profiles/<folder>/src/*.js (one file per effect, in file-name order)
       profiles/ambient-lights/src/profile-template.json (the fields SimHub expects around them, the same for both)
Writes profiles/ambient-lights/SC-Telemetry-ambient-warnings.ledsprofile
       profiles/light-strip/SC-Telemetry-light-strip.ledsprofile

The template was taken from a profile SimHub 9.13.13 saved itself (2026-12-20).
Run:  python tools/build_light_profile.py
"""
import json
import pathlib

PROFILES = pathlib.Path(__file__).resolve().parent.parent / "profiles"
# Folder, file, lights per effect (SimHub lets the user change it), and what differs from the template.
# A ProfileId never changes: with it, SimHub knows an update from a new profile.
BUILDS = [
    ("ambient-lights", "SC-Telemetry-ambient-warnings", 8, {}),
    ("light-strip", "SC-Telemetry-light-strip", 16,
     {"Name": "SC Telemetry - light strip", "ProfileId": "6b0f3a52-7d1e-4c8a-9e35-2f4a81c7d690"}),
]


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


def main():
    template = (PROFILES / "ambient-lights" / "src" / "profile-template.json").read_text(encoding="utf-8")
    for folder, name, lights, changes in BUILDS:
        profile = {**json.loads(template), **changes}
        scripts = sorted((PROFILES / folder / "src").glob("*.js"))
        profile["LedContainers"] = [effect(s, lights) for s in scripts]
        out = PROFILES / folder / (name + ".ledsprofile")
        out.write_text(json.dumps(profile, indent=2) + "\n", encoding="utf-8", newline="\n")
        print("wrote %s with %d effects: %s" % (out.name, len(scripts), ", ".join(s.stem for s in scripts)))


if __name__ == "__main__":
    main()
