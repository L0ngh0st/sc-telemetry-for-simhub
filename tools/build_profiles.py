"""Build the three ShakeIt profiles for SC Telemetry (unofficial): bass shakers, a speaker preview of them, and motor
shakers (small vibration motors).

Writes ShakeIt-SC-Telemetry-default.siprofile (bass shakers) and ShakeIt-SC-Telemetry-motor-shakers.siprofile (motors) in
profiles/shakeit: each one ShakeIt profile in the shape of SimHub's own "Export profile" file, for Profiles manager > Import
profile. Both kinds share that shape: OutputMode and each effect's Output tell them apart.

Feedback, not noise: an effect is here because it tells the player one thing they can name. See agents/simhub-profiles.md.

The best effects ship on, the others off (ON below), all at a low gain (rule 3 of AGENTS.md). Effects are centre effects (AggregationMode Mono). The group is written
into the Description, because ShakeIt has no group object in the saved file.

Run:  python tools/build_profiles.py
Deterministic: ids are uuid5 from the names, so a re-run gives the same file.
"""
import json
import pathlib
import uuid

ROOT = pathlib.Path(__file__).resolve().parent.parent
IMPORT_OUT = ROOT / "profiles" / "shakeit" / "ShakeIt-SC-Telemetry-default.siprofile"
SPEAKERS_OUT = ROOT / "profiles" / "shakeit" / "ShakeIt-SC-Telemetry-speakers.siprofile"
MOTORS_OUT = ROOT / "profiles" / "shakeit" / "ShakeIt-SC-Telemetry-motor-shakers.siprofile"
NS = uuid.UUID("6f1c2a52-7d3e-4b8a-9c41-0a5e2d7b9e10")
LOW_GAIN = 20.0  # low preset; the spec says every effect starts at low gain
# The two big moments of a travel stand out a little (the author, 2026-12-31). A tester set 50 and 40 on their own rig: too much for an unknown amplifier.
GAIN = {"Quantum launch": 30.0, "Quantum arrival": 30.0}
MOTOR_GAIN = 40.0  # still low, but a motor given too little does not turn at all. A guess until felt

# (group, name, NCalc expression over SCTelemetry.* properties, spec row)
# The flight instruments keep their last value when the feed stops, so the movement effects
# that read them are multiplied by SCTelemetry.Connected (1 while frames arrive, else 0).
# The ship's G-force. Silent in normal flight, 1 G and the small moves around it. It starts at 1.5 G and is full at 8, where sight
# is gone; in a push it starts at -0.5 and is full at -4: the limits of plugin/Effects.cs (DarkFull, RedFull). Full any sooner, it goes
# flat and hides the rest: half the ships can push harder than 8 G, see agents/haptics.md.
G = "[SCTelemetry.vehicle.state.flight.instruments.g_meter.current]"
G_FULL = f"if({G} > 8 || {G} < -4, 100, if({G} > 1.5, ({G} - 1.5) / 6.5 * 100, if({G} < -0.5, (-0.5 - {G}) / 3.5 * 100, 0)))"

# From a standstill, a little throttle already shows a G as strong as a hard turn: a short, far too strong rumble (a tester, 2026-12-29). So
# the slow ship is felt less: 30% at a standstill, all of it from 150 m/s, where the real turns are. Both numbers are guesses, until felt.
SPEED = "[SCTelemetry.vehicle.state.flight.instruments.speed]"
G_FELT = f"({G_FULL}) * if({SPEED} < 150, 0.3 + 0.7 * {SPEED} / 150, 1)"

# Speed, quicker at the start: 16% at 20 m/s and 40% at 50, then slowly up to full at 300. In a straight line, 20 m/s was too weak to feel.
SPEED_FELT = f"if({SPEED} < 50, {SPEED} * 0.8, if({SPEED} < 300, 40 + ({SPEED} - 50) * 0.24, 100))"

# An impact, from the plugin's Hit (0 to 1 in 1.2 s). The shield holds: one dry knock, a quarter of a second. The hull is torn: the
# same knock, dying into a low rumble that is gone within one second, as scrap leaves the ship.
KNOCK = "[SCTelemetry.Hit] < 0.2"
SHIELD_HIT = f"if([SCTelemetry.Hit] > 0 && [SCTelemetry.HitHull] == 0 && {KNOCK}, 100, 0)"
# The rumble goes from half strength to nothing at 1 s (0.83 of Hit).
HULL_HIT = (f"if([SCTelemetry.Hit] > 0 && [SCTelemetry.HitHull] > 0, if({KNOCK}, 100, "
            f"if([SCTelemetry.Hit] < 0.83, (0.83 - [SCTelemetry.Hit]) / 0.63 * 50, 0)), 0)")

EFFECTS = [
    ("Movements", "Speed rumble", SPEED_FELT + " * [SCTelemetry.Connected]"),
    ("Movements", "G-load", G_FELT + " * [SCTelemetry.Connected]"),
    # A kick as the boost starts, then a soft push while it lasts. The game's own value takes half a second to rise: alone, it said nothing sharp.
    ("Movements", "Boost push", "if([SCTelemetry.BoostKick] > 0, 100, [SCTelemetry.vehicle.state.flight.instruments.boost.output] * 35) * [SCTelemetry.Connected]"),
    ("Movements", "Manoeuvre resistance", "[SCTelemetry.force_feedback.angular.x.resistance] * 100"),
    ("Fights feedback", "Gunfire", "[SCTelemetry.force_feedback.gunfire] * 100"),
    ("Fights feedback", "Stick shaker", "[SCTelemetry.force_feedback.stick_shaker] * 100"),
    # Impacts and death last one frame (50 ms) in the bridge: too short to feel. The plugin's own Hit (1.2 s)
    # and Explosion (4 s) run 0 to 1 from each start, so these effects take their shape from them.
    ("Fights feedback", "Hull hit", HULL_HIT),
    ("Fights feedback", "Shield hit", SHIELD_HIT),
    ("Ship alerts", "Hull low pulse", "[SCTelemetry.derived.hull_low] * 100"),
    # In navigation mode, for quantum travel, the ship switches its shields off itself: without the first test, this shook for the whole jump.
    ("Ship alerts", "Shield drop", "if([SCTelemetry.vehicle.state.master_mode.mode] = 'VEHICLE_MASTER_MODE_NAVIGATION', 0, "
                                   "[SCTelemetry.derived.has_shields] * (1 - [SCTelemetry.derived.shield_level]) * 100)"),
    ("Ship alerts", "Hit warning", "[SCTelemetry.derived.hit_annunciator_active] * 100"),
    ("Ship alerts", "Missile warning", "[SCTelemetry.derived.missile_warning_active] * 100"),
    ("Ship alerts", "Downed", "[SCTelemetry.derived.downed] * 100"),
    ("Ship alerts", "Dead", "if([SCTelemetry.Explosion] > 0, (1 - [SCTelemetry.Explosion]) * 100, 0)"),
    # Unlocked, moving, locked: a kick, a low rumble, a kick.
    ("Movements", "Landing gear", "if([SCTelemetry.GearKick] > 0, 100, [SCTelemetry.GearMoving] * 38)"),
    # How close to ready, gone, slowing down. The silence between charging and launch says "ready".
    ("Quantum travel", "Quantum charging", "[SCTelemetry.JumpCharge] * 100"),
    ("Quantum travel", "Quantum launch", "if([SCTelemetry.Jump] > 0 && [SCTelemetry.Jump] < 0.7, if([SCTelemetry.Jump] < 0.2, 100, (0.7 - [SCTelemetry.Jump]) / 0.5 * 100), 0)"),
    # Between the launch and the arrival: steady, whatever the ship's speed, which stays at what it was at the launch.
    ("Quantum travel", "Quantum cruise", "if([SCTelemetry.vehicle.state.quantum_travel.state] = 'QUANTUM_TRAVEL_STATE_TRAVELING' && [SCTelemetry.Jump] == 0, 40, 0) * [SCTelemetry.Connected]"),
    # The launch again, one second, at a higher pitch: the travel ends abruptly, so a slow push came after it (a tester, 2026-12-29).
    ("Quantum travel", "Quantum arrival", "if([SCTelemetry.JumpArrival] > 0 && [SCTelemetry.JumpArrival] < 0.83, (1 - [SCTelemetry.JumpArrival] / 0.83) * 100, 0)"),
]

# The effects that ship on, chosen by the author on 2026-12-29: one good feedback for each case. Nothing plays before the player has set up
# an output. The others are off: they shake without a break (Speed rumble, Quantum cruise, Hull low pulse, Shield drop), repeat one that is on
# (Hit warning), last too long (Downed), or need data that the game does not send yet (Gunfire, Stick shaker, Manoeuvre resistance).
# The three motor effects are all on. Changed here: change the tutorial's list too.
ON = {"Boost push", "Hull hit", "Shield hit", "Missile warning", "G-load", "Landing gear", "Quantum charging", "Quantum launch", "Quantum arrival", "Dead",
      "Quantum cooldown", "Lowest pitch test"}

GROUPS = ["Movements", "Fights feedback", "Ship alerts", "Quantum travel"]

# The pitch of an effect in hertz: a number, or a formula when it moves. The others keep SimHub's 44.
PITCH = {"Quantum charging": "25 + 30 * [SCTelemetry.JumpCharge]", "Quantum launch": 40, "Quantum cruise": 40,
         "Landing gear": 40,   # some shakers stay silent below 40 Hz
         "Hull hit": f"if({KNOCK}, 45, 25)", "Shield hit": 50}

# The speaker preview plays the same effects this many times higher: 25 to 55 Hz becomes 125 to 275, which small speakers can play.
SPEAKER_PITCH = 5

# Some shakers give nothing under a certain pitch. The player says which on Start here (plugin/PitchTest.cs), 25 when they said nothing, and every
# shaker effect moves up by the same number of hertz. 25 is the lowest pitch above: it must stay the same as PitchTest.Lowest.
LOWEST = " + [SCTelemetry.ShakerLowestPitch] - 25"
# The effect that plays the test. Silent but for the test. No speaker or motor has it.
PITCH_TEST = "Lowest pitch test"

# Motors: (group, name, formula). No place in the names: a flight rig has no fixed spot for a motor, and the player picks the motor in
# SimHub. A motor is slow, so it gets only what rises and falls: the drive and the G-force. Short knocks are left to the shakers.
MOTORS = [
    ("Movements", "G-load", G_FELT + " * [SCTelemetry.Connected]"),
    ("Quantum travel", "Quantum charging", "[SCTelemetry.JumpCharge] * 100"),
    ("Quantum travel", "Quantum cooldown", "[SCTelemetry.JumpCooldown] * 60"),
]
MOTOR_GROUPS = ["Movements", "Quantum travel"]

PROFILE_NAME = "SC Telemetry - default"
SPEAKERS_NAME = "SC Telemetry - speaker preview"
MOTORS_NAME = "SC Telemetry - motor shakers"


# The ids of these three profiles were made from these names, before some effects shipped on. The ids stay, so that SimHub offers to replace the
# player's older copy instead of adding a second one.
ID_SUFFIX = " (all effects off)"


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


def tone(name, times=1):
    """A tone, at the effect's own pitch, or so many times higher."""
    pitch = PITCH.get(name, 44)
    return {
        "UseHighFrequency": False,
        "HighFrequency": 50,
        "WhiteNoise": 10,
        "UseWhiteNoise": False,
        "FrequencyBasedOnPreFilter": False,
        "UsePrehemptiveMode": False,
        "Frequency": (pitch if isinstance(pitch, int) else 44) * times,
        "OutputType": "ToneOutput",
    }


def container(group, name, expr):
    """An effect of the bass shaker profile."""
    pitch = "[SCTelemetry.ShakerTestPitch]" if name == PITCH_TEST else f"{PITCH.get(name, 44)}{LOWEST}"
    return effect(f"container:{group}:{name}", f"{name}, centre", expr, GAIN.get(name, LOW_GAIN), tone(name), pitch)


def speaker(group, name, expr):
    """The same effect for ordinary speakers: same strength over time, higher pitch."""
    pitch = PITCH.get(name, "")
    return effect(f"speaker:{group}:{name}", f"{name}, speakers", expr, GAIN.get(name, LOW_GAIN), tone(name, SPEAKER_PITCH),
                  f"({pitch}) * {SPEAKER_PITCH}" if pitch and isinstance(pitch, str) else "")


def motor(group, name, expr):
    """An effect of the motor profile. A motor has strength only, no pitch."""
    return effect(f"motor:{group}:{name}", f"{name}, motor", expr, MOTOR_GAIN, {"OutputType": "VibrationOutput"})


def effect(key, title, expr, gain, output, pitch=""):
    return {
        "ContainerType": "CustomEffectContainer",
        "IsEnabled": title.split(",")[0] in ON,
        "Gain": gain,
        "Description": title,
        "FrontLeftFormula": formula(expr),
        "FrontRightFormula": formula(""),
        "RearLeftFormula": formula(""),
        "RearRightFormula": formula(""),
        "ForceFrequencies": pitch != "",
        "FrontLeftFrequencyFormula": formula(pitch),
        "FrontRightFrequencyFormula": formula(""),
        "RearLeftFrequencyFormula": formula(""),
        "RearRightFrequencyFormula": formula(""),
        "AlwaysExecute": False,
        "ContainerId": str(uuid.uuid5(NS, key)),
        "AggregationMode": "Mono",
        "Filter": {
            "GammaValue": 1.0,
            "InputGain": 100.0,
            "MinimumForce": 0,
            "Threshold": 0,
            "FilterType": "GammaFilter",
        },
        "Output": output,
    }


def build(name, output_mode, groups):
    """One profile. output_mode: 1 for bass shakers, 0 for motors."""
    return {
        "CarChoices": [],
        "IncludeOutputSettingsInProfile": False,
        "UnmuteEffectsAfterSimhubRestart": True,
        "AutoCalibrationRatio2": 100,
        "OutputMode": output_mode,
        "GlobalGain": 50.0,
        "UseProfileGain": False,
        "LastLoaded": "0001-01-01T00:00:00",
        "Name": name,
        "ProfileId": str(uuid.uuid5(NS, "profile:" + name + ID_SUFFIX)),
        # Star Citizen, as SimHub names our game definition (GamePacket.GameId): the profile shows its logo.
        "GameCode": "External_5c7e1e5a-9d3b-4f2a-8c61-3a7d2b5e9f10",
        "CarChoice": None,
        "EffectsContainers": groups,
    }


def main():
    shakers = [group_container(group, [container(*entry) for entry in EFFECTS if entry[0] == group]) for group in GROUPS]
    shakers.append(group_container("Setup", [container("Setup", PITCH_TEST, "[SCTelemetry.ShakerTest] * 100")]))
    # The other two profiles' groups have ids of their own, apart from the shakers' groups of the same name.
    speakers = [{**group_container(group, [speaker(*entry) for entry in EFFECTS if entry[0] == group]),
                 "ContainerId": str(uuid.uuid5(NS, f"speaker-group:{group}"))} for group in GROUPS]
    motors = [{**group_container(group, [motor(*entry) for entry in MOTORS if entry[0] == group]),
               "ContainerId": str(uuid.uuid5(NS, f"motor-group:{group}"))} for group in MOTOR_GROUPS]
    # SimHub's "Import profile" takes a .siprofile, which is one profile object at the root
    # (the shape of SimHub's own "Export profile" file, checked 2026-12-19).
    IMPORT_OUT.parent.mkdir(parents=True, exist_ok=True)
    for out, profile, count in ((IMPORT_OUT, build(PROFILE_NAME, 1, shakers), len(EFFECTS) + 1),
                                (SPEAKERS_OUT, build(SPEAKERS_NAME, 1, speakers), len(EFFECTS)),
                                (MOTORS_OUT, build(MOTORS_NAME, 0, motors), len(MOTORS))):
        out.write_text(json.dumps(profile, indent=2, ensure_ascii=False) + "\n", encoding="utf-8", newline="\n")
        print(f"wrote {out} with {count} effects, for Profiles manager > Import profile")


if __name__ == "__main__":
    main()
