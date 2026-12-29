"""gen_old_profiles.py - writes plugin/OldProfiles.g.cs: the effects and dashboards of earlier releases that changed since.

The Start here page compares them with what SimHub has loaded, to say which profiles to import again. An effect counts as old only
when it is, to the letter, one that a release shipped and that is different now. So a script or a formula that a player changed is
never called old.

Run it after changing a profile, and after each release: it reads the profiles of every release from its git tag.
The first motor profile ("pedal motors") had another file name, so it is not read here. It is still found: its G-load had the same formula
as the one of the bass shakers, which changed, and the page then says to import the motor shakers again.

Run:  python tools/gen_old_profiles.py
"""
import hashlib
import io
import json
import pathlib
import subprocess
import zipfile

ROOT = pathlib.Path(__file__).resolve().parent.parent
OUT = ROOT / "plugin" / "OldProfiles.g.cs"
DASHBOARD = "profiles/dashboard/SC-Telemetry-dashboard.simhubdash"
PROFILES = [
    "profiles/shakeit/ShakeIt-SC-Telemetry-default.siprofile",
    "profiles/shakeit/ShakeIt-SC-Telemetry-speakers.siprofile",
    "profiles/shakeit/ShakeIt-SC-Telemetry-motor-shakers.siprofile",
    "profiles/ambient-lights/SC-Telemetry-ambient-warnings.ledsprofile",
    "profiles/light-strip/SC-Telemetry-light-strip.ledsprofile",
    "profiles/light-matrix/SC-Telemetry-light-matrix-8x8.ledsprofile",
]


def git(*args):
    """What git prints, or None when it fails, as for a file that a release does not have."""
    done = subprocess.run(["git", *args], cwd=ROOT, capture_output=True)
    return done.stdout if done.returncode == 0 else None


def mark(code):
    """Must match OldProfiles.Mark in plugin/OldProfiles.cs: spaces and line ends do not count, SimHub may write others."""
    return hashlib.sha256("".join(c for c in code if c not in " \t\r\n").encode("utf-8")).hexdigest()[:16]


def effects(profile):
    """The formula or the script of each effect."""
    def walk(containers):
        for one in containers:
            inside = one.get("EffectsContainers") or one.get("LedContainers")
            if inside:
                yield from walk(inside)
            else:
                yield (one.get("FrontLeftFormula") or one.get("ContentFormula") or {}).get("Expression") or ""
    data = json.loads(profile.decode("utf-8-sig"))
    return {mark(code) for code in walk(data.get("EffectsContainers") or data["LedContainers"]) if code}


def dashboard(pack):
    """SimHub unpacks the dashboard as it is, so its whole file is compared."""
    with zipfile.ZipFile(io.BytesIO(pack)) as files:
        return {mark(files.read(name).decode("utf-8-sig")) for name in files.namelist() if name.endswith(".djson")}


def changed(paths, read):
    now = set().union(*(read((ROOT / path).read_bytes()) for path in paths))
    before = set()
    for tag in tags:
        for path in paths:
            shipped = git("show", f"{tag}:{path}")
            if shipped is not None:
                before |= read(shipped)
    return sorted(before - now)


tags = (git("tag", "--list", "v*") or b"").decode().split()
if not tags:
    raise SystemExit("no release tags here: run git fetch --tags first")

lines = ["// Written by tools/gen_old_profiles.py from the release tags. Do not edit.",
         "namespace StarCitizenTelemetry",
         "{",
         "    static partial class OldProfiles",
         "    {"]
for name, found in (("Effects", changed(PROFILES, effects)), ("Dashboards", changed([DASHBOARD], dashboard))):
    lines.append(f"        static readonly string[] {name} =")
    lines.append("        {")
    lines += [f'            "{one}",' for one in found]
    lines.append("        };")
    print(f"{name}: {len(found)} from {len(tags)} releases")
lines += ["    }", "}", ""]
OUT.write_text("\n".join(lines), encoding="utf-8", newline="\n")
