"""Build the SimHub ambient light profile from its effect scripts.

Reads  profiles/ambient-lights/src/*.js (one file per effect, in file-name order)
       profiles/ambient-lights/src/profile-template.json (the fields SimHub expects around them)
Writes profiles/ambient-lights/SC-Telemetry-ambient-warnings.ledsprofile

The template was taken from a profile SimHub 9.13.13 saved itself (2026-12-20).
Run:  python tools/build_light_profile.py
"""
import json
import pathlib

FOLDER = pathlib.Path(__file__).resolve().parent.parent / "profiles" / "ambient-lights"
OUT = FOLDER / "SC-Telemetry-ambient-warnings.ledsprofile"
LED_COUNT = 8  # SimHub lets the user change this per effect


def effect(script):
    """One Scripted content effect. Interpreter 1 is Javascript, JSExt 0 means no extensions needed.

    SimHub stores CRLF line ends.
    """
    code = script.read_text(encoding="utf-8").rstrip("\n").replace("\n", "\r\n")
    return {
        "ContentFormula": {"JSExt": 0, "Interpreter": 1, "Expression": code},
        "LedCount": LED_COUNT,
        "ContainerType": "ScriptedContent",
    }


def main():
    profile = json.loads((FOLDER / "src" / "profile-template.json").read_text(encoding="utf-8"))
    scripts = sorted((FOLDER / "src").glob("*.js"))
    profile["LedContainers"] = [effect(s) for s in scripts]
    OUT.write_text(json.dumps(profile, indent=2) + "\n", encoding="utf-8", newline="\n")
    print("wrote %s with %d effects: %s" % (OUT.name, len(scripts), ", ".join(s.stem for s in scripts)))


if __name__ == "__main__":
    main()
