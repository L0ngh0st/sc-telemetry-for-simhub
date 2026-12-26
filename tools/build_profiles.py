"""Build the default ShakeIt profile for SC Telemetry (unofficial).

Writes profiles/shakeit/ShakeIt-SC-Telemetry-default.siprofile: one ShakeIt profile in the shape of
SimHub's own "Export profile" file, for Profiles manager > Import profile.

Every effect ships OFF (IsEnabled=false) at a low gain (rule 3 of AGENTS.md). Effects are centre effects (AggregationMode Mono). The group is written
into the Description, because ShakeIt has no group object in the saved file.

Run:  python tools/build_profiles.py
Deterministic: ids are uuid5 from the names, so a re-run gives the same file.
"""
import json
import pathlib
import uuid

ROOT = pathlib.Path(__file__).resolve().parent.parent
IMPORT_OUT = ROOT / "profiles" / "shakeit" / "ShakeIt-SC-Telemetry-default.siprofile"
NS = uuid.UUID("6f1c2a52-7d3e-4b8a-9c41-0a5e2d7b9e10")
LOW_GAIN = 20.0  # low preset; the spec says every effect starts at low gain

# (group, name, NCalc expression over SCTelemetry.* properties, spec row)
# The flight instruments keep their last value when the feed stops, so the movement effects
# that read them are multiplied by SCTelemetry.Connected (1 while frames arrive, else 0).
EFFECTS = [
    ("Movements", "Speed rumble", "[SCTelemetry.vehicle.state.flight.instruments.speed] / 300 * 100 * [SCTelemetry.Connected]"),
    ("Movements", "G-load", "[SCTelemetry.vehicle.state.flight.instruments.g_meter.current] / 2.5 * 100 * [SCTelemetry.Connected]"),
    ("Movements", "Boost push", "[SCTelemetry.vehicle.state.flight.instruments.boost.output] * 100 * [SCTelemetry.Connected]"),
    ("Movements", "Manoeuvre resistance", "[SCTelemetry.force_feedback.angular.x.resistance] * 100"),
    ("Fights feedback", "Gunfire", "[SCTelemetry.force_feedback.gunfire] * 100"),
    ("Fights feedback", "Stick shaker", "[SCTelemetry.force_feedback.stick_shaker] * 100"),
    # Impacts and death last one frame (50 ms) in the bridge: too short to feel. The plugin's own Hit (1.2 s)
    # and Explosion (4 s) run 0 to 1 from each start, so these effects fade from full to nothing over that time.
    ("Fights feedback", "Hull hit", "if([SCTelemetry.Hit] > 0 && [SCTelemetry.HitHull] > 0, (1 - [SCTelemetry.Hit]) * 100, 0)"),
    ("Fights feedback", "Shield hit", "if([SCTelemetry.Hit] > 0 && [SCTelemetry.HitHull] == 0, (1 - [SCTelemetry.Hit]) * 100, 0)"),
    ("Ship alerts", "Hull low pulse", "[SCTelemetry.derived.hull_low] * 100"),
    ("Ship alerts", "Shield drop", "[SCTelemetry.derived.has_shields] * (1 - [SCTelemetry.derived.shield_level]) * 100"),
    ("Ship alerts", "Hit warning", "[SCTelemetry.derived.hit_annunciator_active] * 100"),
    ("Ship alerts", "Missile warning", "[SCTelemetry.derived.missile_warning_active] * 100"),
    ("Ship alerts", "Downed", "[SCTelemetry.derived.downed] * 100"),
    ("Ship alerts", "Dead", "if([SCTelemetry.Explosion] > 0, (1 - [SCTelemetry.Explosion]) * 100, 0)"),
]

GROUPS = ["Movements", "Fights feedback", "Ship alerts"]

PROFILE_NAME = "SC Telemetry - default (all effects off)"


def formula(expr):
    return {"Expression": expr}


def group_container(group, children):
    # Shape checked on 2026-12-19 from a SimHub export: GroupContainer holds the effects in
    # EffectsContainers. Group Filter and Output are null.
    return {
        "ContainerType": "GroupContainer",
        "IsEnabled": True,
        "Gain": 100.0,
        "Description": group,
        "EffectsContainers": children,
        "ContainerId": str(uuid.uuid5(NS, f"group:{group}")),
        "Filter": None,
        "Output": None,
    }


def container(group, name, expr):
    return {
        "ContainerType": "CustomEffectContainer",
        "IsEnabled": False,
        "Gain": LOW_GAIN,
        "Description": f"{name}, centre",
        "FrontLeftFormula": formula(expr),
        "FrontRightFormula": formula(""),
        "RearLeftFormula": formula(""),
        "RearRightFormula": formula(""),
        "ForceFrequencies": False,
        "FrontLeftFrequencyFormula": formula(""),
        "FrontRightFrequencyFormula": formula(""),
        "RearLeftFrequencyFormula": formula(""),
        "RearRightFrequencyFormula": formula(""),
        "AlwaysExecute": False,
        "ContainerId": str(uuid.uuid5(NS, f"container:{group}:{name}")),
        "AggregationMode": "Mono",
        "Filter": {
            "GammaValue": 1.0,
            "InputGain": 100.0,
            "MinimumForce": 0,
            "Threshold": 0,
            "FilterType": "GammaFilter",
        },
        "Output": {
            "UseHighFrequency": False,
            "HighFrequency": 50,
            "WhiteNoise": 10,
            "UseWhiteNoise": False,
            "FrequencyBasedOnPreFilter": False,
            "UsePrehemptiveMode": False,
            "Frequency": 44,
            "OutputType": "ToneOutput",
        },
    }


def build():
    profile = {
        "CarChoices": [],
        "IncludeOutputSettingsInProfile": False,
        "UnmuteEffectsAfterSimhubRestart": True,
        "AutoCalibrationRatio2": 100,
        "OutputMode": 1,
        "GlobalGain": 50.0,
        "UseProfileGain": False,
        "LastLoaded": "0001-01-01T00:00:00",
        "Name": PROFILE_NAME,
        "ProfileId": str(uuid.uuid5(NS, "profile:" + PROFILE_NAME)),
        # Star Citizen, as SimHub names our game definition (GamePacket.GameId): the profile shows its logo.
        "GameCode": "External_5c7e1e5a-9d3b-4f2a-8c61-3a7d2b5e9f10",
        "CarChoice": None,
        "EffectsContainers": [
            group_container(group, [container(g, n, e) for g, n, e in EFFECTS if g == group])
            for group in GROUPS
        ],
    }
    return {"Profiles": [profile]}


def main():
    data = build()
    # SimHub's "Import profile" takes a .siprofile, which is one profile object at the root
    # (the shape of SimHub's own "Export profile" file, checked 2026-12-19).
    IMPORT_OUT.parent.mkdir(parents=True, exist_ok=True)
    IMPORT_OUT.write_text(json.dumps(data["Profiles"][0], indent=2, ensure_ascii=False) + "\n", encoding="utf-8",
                          newline="\n")
    print(f"wrote {IMPORT_OUT} with {len(EFFECTS)} effects, all IsEnabled=false, gain {LOW_GAIN},"
          " for Profiles manager > Import profile")


if __name__ == "__main__":
    main()
