# Motion sources: every telemetry field that could drive motion

Source: the SDK 5.0.4 schema (`sc/game/telemetry/v1/types.proto`) and `docs/PROPERTIES.md`. Every field below is already published by the plugin as `SCTelemetry.<path>`, so none needs new code, except the one row marked **not published**. Status is what is known **today**: nothing is verified against live flight data yet.

Kinds:
- **Continuous**: a level that changes smoothly (for example speed). Good for "more = stronger".
- **Event**: a moment (for example a hit). Good for a short pulse.
- **State**: on or off, sustained (for example a warning). Good for a steady pulse.

## 1. Force feedback (closest to real motion)

| Property | Kind | Motion idea | Note |
|---|---|---|---|
| `force_feedback.angular.x/y/z.resistance` | Continuous | Stick resistance mirrored on the shaker, per axis | Three axes, so pitch, roll and yaw can each drive a side |
| `force_feedback.angular.x/y/z.damping` | Continuous | Damping feel | Pair with resistance |
| `force_feedback.linear.x/y/z.resistance` | Continuous | Linear push (translation) | Possible "shove" effect |
| `force_feedback.linear.x/y/z.damping` | Continuous | Linear damping | Pair with linear resistance |
| `force_feedback.gunfire` | Event | Recoil or gunfire buzz | Short pulse per shot |
| `force_feedback.stick_shaker` | State | Stall or warning shake of the stick | Sustained while active |

## 2. Flight and movement

| Property | Kind | Motion idea |
|---|---|---|
| `vehicle.state.flight.instruments.speed` | Continuous | Speed rumble, stronger with speed |
| `vehicle.state.flight.instruments.g_meter.current` | Continuous | G-load, sustained push |
| `vehicle.state.flight.instruments.g_meter.max` | Continuous | Peak G, to scale the G-load effect |
| `vehicle.state.flight.instruments.boost.output` | Continuous | Boost push |
| `vehicle.state.flight.instruments.boost.engaged` | State | Boost on/off cue |
| `vehicle.state.flight.instruments.boost.critical` | State | Boost overheat warning |
| `vehicle.state.flight.instruments.altitude` | Continuous | Low-altitude or landing cue |
| `vehicle.state.flight.instruments.radar_altitude` | Continuous | Near-ground cue, landing |
| `vehicle.state.flight.instruments.vertical_speed_indicator` | Continuous | Climb or dive cue |
| `vehicle.state.flight.instruments.atmospheric_density` | Continuous | Atmosphere entry or buffeting |
| `vehicle.state.flight.instruments.heading` | Continuous | Not a motion source by itself (no effect proposed) |
| `vehicle.state.flight.state.is_landed` | State | Touchdown cue |
| `vehicle.state.flight.state.gear` | Text | Gear deploy, as a text state |
| `vehicle.state.flight.settings.*` | State | Flight-control state (coupled, speed limiter, etc.), cues only |

## 3. Combat and ship damage

| Property | Kind | Motion idea |
|---|---|---|
| `derived.hit_damage_hull` | Event | Hull hit jolt (already in the profile) |
| `derived.hit_damage_shield` | Event | Shield hit jolt (already in the profile) |
| `derived.hit_hull` / `derived.hit_shield` | Event | Hit flags, for timing |
| `derived.hit_annunciator_active` | State | Hit warning, sustained |
| `derived.missile_warning_active` | State | Missile warning pulse |
| `derived.hull_low` | State | Hull low pulse |
| `derived.hull_ratio` | Continuous | Hull level, scales the hull effects |
| `derived.shield_level` | Continuous | Shield level, scales the shield effects |
| `vehicle.state.health` | Continuous | Hull health (ship) |
| `vehicle.state.shields.level` | Continuous | Shield level (ship) |
| `vehicle.state.shields.faces.0` to `.7` | Continuous | Per-face shield levels. **The only side-specific damage source** |
| `vehicle.state.annunciators.hit` / `misl` | Text | Hit and missile warnings as text states |
| `vehicle.state.annunciators.shld` / `cool` / `pwr` / `qdrv` | Text | System warnings (shields, coolers, power, quantum drive) |
| `vehicle.state.power.*` | Continuous / state | Power output and reserves, cues for overload |

## 4. Weapons and turrets

| Property | Kind | Motion idea |
|---|---|---|
| `weapons.*` (ready to fire, powered) | State | Ready cue, not a motion source by itself |
| `weapons.countermeasures.amount` | Continuous | Countermeasure use, cue only. **Not published**: countermeasures is a list of messages, so only `weapons.countermeasures.count` (how many kinds, not how many left) reaches SimHub |
| `turret.*` | State | Gunner or turret cue, to test |

## 5. The player character (on foot or in an EVA suit)

| Property | Kind | Motion idea |
|---|---|---|
| `actor.vitals.health.current` | Continuous | Character health pulse |
| `actor.vitals.oxygen.current` | Continuous | Low-oxygen warning |
| `actor.vitals.gravity` | Continuous | Gravity cue |
| `actor.state.locomotion` | Text | On foot, EVA or seated: switches the effect set |

## 6. Events (one-off moments)

| Event | Motion idea |
|---|---|
| `ACTOR_DEAD` | Death jolt |
| `ACTOR_DOWNED` | Downed pulse (already in the profile as `derived.downed`) |
| `ACTOR_SPAWN` / `ACTOR_RESPAWN` | Spawn cue |
| `ACTOR_ENTER_SEAT` / `ACTOR_LEAVE_SEAT` | Seat cue |

Events arrive as frames, so they are read as short pulses, not levels.

## What is missing from the schema

- **No throttle, pitch, roll or yaw values** as plain numbers. The only rotation-like data is in force feedback (section 1).
- **No raw acceleration vector.** G-load is the closest.
- **No ground-vehicle wheel data** (no slip, lock, or road texture). Those are the sim-racing effects, and they do not exist for space sims.

## What to test before any threshold is set

1. Record one flight with the bridge running, and note which fields move. Only those are real.
2. Check that force feedback values change when the stick is moved. If they do not, that section is out.
3. Check that `shields.faces.*` changes with the side of a hit. If it does, side-specific effects become possible in a later version.

## What the ShakeIt profile already uses

Already in the ShakeIt profile: speed, G-load, boost, manoeuvre resistance, gunfire, stick shaker, hull hit, shield hit, hull low, shield drop, hit warning, missile warning, downed, dead.

Candidates not yet in it: **stick resistance per axis** (strong candidate, it is what a joystick does), **linear push**, **atmospheric buffeting**, **touchdown**, **boost critical**, **oxygen warning** (on foot), **face-based hit** (side-specific, later).
