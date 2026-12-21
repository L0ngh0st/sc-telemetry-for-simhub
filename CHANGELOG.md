# Changelog

What changed in each version, in plain words. The newest version is at the top.

Profiles do not update when the plugin does. When a version changes a profile, it says so here:
import that profile again from the new zip.

## 0.2.0 (not released yet)

Goal: everything that works with the demo is proven with the live game.
Progress: [milestone 0.2](../../milestone/1).

### Fixed

- **Warnings no longer stay on when the data stops.** Half a second after the last frame, hits, missile
  and hull warnings, the ship's warning lights and every shaker signal switch off. Hull, shields and the
  ship's name keep their last value, so the HUD still shows the ship. ([#11](../../pull/11))
- **"Shield drop" no longer shakes when there are no shields.** A ship without shields, or no data, gave
  the effect at full strength. ([#13](../../pull/13))

### Added

- `SCTelemetry.derived.has_shields`: 1 when the ship has shields, 0 when it has none or there is no ship.
  The plugin now publishes 194 values. ([#13](../../pull/13))

### Import again

- **Bass shakers:** import `ShakeIt-SC-Telemetry-default.siprofile` again to get the fixed "Shield drop".
  The imported profile starts with every effect off.

### Test again

- Stop the bridge or the demo during a warning: the HUD, lights and shakers should all go quiet.
- Fly a ship without shields with "Shield drop" switched on: it should stay still.

### Known issues

- The hull-low limit (40%) is still a guess, to be set from a recorded flight. ([#3](../../issues/3))

## 0.1.0 (2026-12-20, pre-release)

First version, tested with the built-in demo only.

- Plugin: Star Citizen telemetry as 193 SimHub values, a demo of ten ship situations, and the tutorial inside SimHub.
- HUD: five tabs for a second screen, tablet or phone, drawing the ship you fly from 88 models.
- Ambient lights: hit, missile, quantum jump and explosion, each with its own switch.
- Bass shakers: 14 effects, all off until you switch them on.
- Bridge: the Python program that connects the game to the plugin.
