# SimHub profiles

Checked in SimHub 9.13.13.

| Tool | Source you edit | Build script | File users import |
|---|---|---|---|
| Ambient lights | `profiles/ambient-lights/src/*.js` | `build_light_profile.py` | `.ledsprofile` |
| Light strips | `profiles/light-strip/src/*.js` | `build_light_profile.py` | `.ledsprofile`, the same shape |
| Light matrices, 8x8 | `profiles/light-matrix/src/*.js`, plus the shared drawing tools | `build_light_profile.py` | `.ledsprofile`, but its effects have another type |
| ShakeIt Bass Shakers | `EFFECTS` in the script | `build_profiles.py` | `.siprofile` |
| ShakeIt speaker preview | nothing: made from `EFFECTS`, `SPEAKER_PITCH` times higher | `build_profiles.py` | `.siprofile` |
| ShakeIt Motors (motor shakers) | `MOTORS` in the script | `build_profiles.py` | `.siprofile`, the same shape |
| Dash Studio | the script | `build_dashboard.py` | `.simhubdash` (a zip) |

Ids are fixed (uuid5, or the template), so a rebuild updates the same profile instead of making a new one.

## Ambient light scripts

- Return an **array** of colours, even for one: `['#FF2EC4B6']`. A bare string throws `ToColorArray`.
- Format is `#AARRGGBB`, alpha **first**.
- Idle returns `['#00000000']` (transparent). Opaque black would switch off the user's own ambient light.
- Read a value with `$prop('SCTelemetry...')`.
- No memory between calls that we have verified. Time effects use `Date.now()`.
- Warnings are waves with a 15% floor, not hard blinks. This was the author's choice after seeing both.
  A warning that carries a sign or a word must stay readable at its dimmest, like an unlit lamp on a real warning panel.
- One effect per warning, so each gets its own switch. Quantum is **one** effect for all its phases.
- SimHub titles every row "Scripted content". The **first line of the script is the only name the user sees** when the
  row is open, so it must be a comment that names the effect. Keep the order: hit, missile, quantum, explosion, G-force, low air.
- In screenshots, show the rows open, so the names are visible.

## Light strip scripts

The rules above hold here too. What is different:

- **A script cannot know how many lights the player has.** So the number is the first line to change, `var lights`, and must equal **LED count** beside the script.
- Return one colour for each light, in the order of the strip.
- Dim the light at the tip by what is left of the value. The bar then glides, and does not flicker between two lights.
- A strip is a gauge. The G-force one is the HUD's curve, from the middle: the first drawing lit from both ends, and nobody could read it.

## Light matrix scripts

The rules for lights hold here too. What is different, read from SimHub 9.13.15 itself:

- **A matrix effect is another type**, `ScriptedContentContainer`, with `Rows`, `Columns`, a start position, a name (`Description`) and a switch (`IsEnabled`). The profile says `DeviceKind` 2, for 8x8. A strip's effect does not fit in it.
- **SimHub draws the list from first to last, so the last effect wins.** The file names go from the least urgent to the most urgent. If the player switches one off, the next shows through.
- So an active warning paints its unlit lights **opaque black**, to hide what is under it, and an idle one is transparent.
- **In navigation mode the ship switches its shields off itself:** they read 0 for a whole quantum jump (recorded on 2026-12-29). Zero is not always a fault: check why a value is low before you warn.
- Return 64 colours, row by row. Draw as eight rows of letters: they can be read and changed in SimHub's editor. A small letter is the same colour, dimmed.
- `shared.js` and `shared-hit.js` are added at the end of each script by the build, so each effect still works alone.
- `speed` is the first number a player can change, kept between 0.25 and 2 by the script. At 2 no light flashes more than three times a second, the usual safety limit for flashing lights. Keep that limit.
- The pictures and their rules are in the study, [device effects](../docs/design/DEVICE_EFFECTS.md#led-matrix-a-flag-is-a-warning).
- SimHub's effect classes load outside SimHub, to check that it knows every field. They do not run the scripts there: use Node for that.

## Ambient lights page

- With no game running the page is greyed out until **Force enable** is clicked. The demo needs this.
- Import is on the **Color effects** tab, not on Capture layout.
- The trash icon of an effect appears only when you hover its header. "Delete selection" in the right-click
  menu can remove more rows than the one under the pointer.

## Dashboard

`tools/build_dashboard.py` builds it.
The web view and SimHub's own window draw gauges differently: check both. The window fills a gauge's background as a full circle, so `arc` has none and `unlit` draws the track.
`src/preview.png` is the picture in SimHub's dashboard list.
The look is an in-game HUD: rings, arcs, bars and a graph, with the approved tunnel behind the quantum
jump (`tools/render_tunnel.py`).

Learned by testing:

- A Javascript formula reads a value with `$prop('SCTelemetry...')`. The `[SCTelemetry...]` form is for NCalc only
  and logs "SCTelemetry is not defined" in Javascript.
- In the web view, a layer's show/hide trigger was ignored, on nested and top-level layers. Put the rule on each item's `Visible`
  or `Opacity`.
- NCalc formulas on the quantum values stayed blank. Use Javascript for those.
- SimHub counts as idle until it recognises a running game, and then offers only the idle screens. Mark **every** tab
  as an idle screen, or the user is stuck on the first one.
- An item at zero opacity still takes the touch. Keep the key buttons last in the list.
- Text wraps with `TextWrapping: 2`. 1 means no wrapping.
- "Roboto Condensed" falls back to a serif in the web view. "Roboto" works in both.
- The web view does not draw a gauge's own background. The unlit track is part of the drawing under the dark gaps.
- A gauge only runs clockwise. For the boost arc the start angle moves instead of the value.
- `Jump` (0 to 1 in one second) is the white flash when travel starts. The teal of the HUD turns red as the hull goes from 40% to 0%: `Damage` in `plugin/Feed.cs`, `Colour` in `plugin/Themes.cs`.
- `Hit` (0 to 1 in 1.2 seconds, for each impact), `HitHull` and `HitSide` drive the impact on the dashboard. Steady fire
  restarts it twice a second at most. Warnings that stay on use one soft wave a second, never a hard blink.
- The plugin sends 0 for a number the game left out. To know if there is a ship, test `vehicle.state.name`.
- The web view keeps the old dashboard when only the part after `#` changes: open another page first.
- `Explosion` (0 to 1 in four seconds) drives the explosion on the dashboard and the lights. One flash, never a strobe.
- `plugin/Timeline.cs` repeats when each effect plays, for the Recorded flight page, and finds each effect's switch by its name: `<name>, <place>` for a shaker, the script's first line for a light. A formula, a light script or a limit changed here changes there too. Then run `tools/gen_old_profiles.py`.
- `GStrain` (-1 to 1) drives the G-force light: an estimate, limits in `plugin/Effects.cs`. It takes a second at least to come and two
  to go, never a flash.
- `Stance` (`seated`, `foot`, `eva`, or empty) says where the player is, and `StanceChange` (0 to 1 in 1.5 seconds) plays when it changes.
  Out of the ship the game sends no `vehicle.*` at all: a tab for the ship has nothing to show, `actor.*` goes on.
- The HUD has two pages, FULL and LARGE, for two sizes of screen. Both follow the same rules; `big_views()` takes its formulas from the
  Full page, so fix a formula there. The size key goes to the other page with `GotoScreenBehavior`.
- `View` (`ship`, `landing`, `quantum`, `combat`, `systems`, or empty) picks the columns: `panel()` in
  `tools/build_dashboard.py`, rules in `Effects.Moment`. The rings and the ship never move. `ViewFrom` and `ViewChange` drive the
  change; an item listed for both views stays still. The keys press plugin actions (`HudKeys` in `SCTelemetry.cs`).
- `suit_screen` is the HUD's default; the ship replaces it while `ABOARD` holds (a ship is reported, and the player is not on foot or on a spacewalk): `only()` adds the rule to each item's `Visible`. `boarding` fades the
  new view in, driven by `StanceChange`; `corners` frames every view and shows the alarm level (its rules are in that function). A plugin without `Stance` shows the ship whenever one is reported.
- The spaceman is `profiles/dashboard/src/suit.json`: one generic suit, drawn by hand. The spacewalk pose is the same drawing, its limbs turned at the joints (`GLIDING` in `tools/build_dashboard.py`). The same rule as the ships: never trace a game armour.
- `Heartbeat` (0 to 1 through each beat) drives the visor and the heartbeat line. The plugin keeps the place in the beat, because
  a formula working it out from the clock would jump each time the heart rate changes.
- The limits of the body (amber under 50%, red under 25%, water and food amber under 25% and red under 10%, heartbeat amber from 100 to 130 a minute) are ours: the game sends no warning for it.
- The low air alarm has the oxygen limits in three places: `6-low-air.js`, `low_air` in the builder, and `LowAir` in `plugin/Demo.cs`.
- Out of the ship the player is on mouse and keyboard: screen and lights only, no shaker or motion effect (the author's choice).
- Themes: the plugin publishes `SCTelemetry.Theme` (an id, or `default`). `SCTelemetry.Accent` and `AccentBright` are its colour
  now, damage included, worked out once in the plugin because hundreds of items use them. The builder turns every teal into a
  formula that reads them, so write plain teal and let `apply_theme` do the rest. Amber, red and the quantum tunnel never change.
- An effect that plays for a moment (a hit, an explosion, a view change) starts its formulas with a test that stops them while
  nothing plays: `at_rest` and `panel` in the builder. After such a change, compare every formula with the old ones over the demo.
- SimHub recolours a drawing with `UseFillColor` and `FillColor` and keeps its transparency. That needs a one-colour
  drawing, so each ship is two: the body (theme) and the outline (hull state).
- Ships are in `profiles/dashboard/src/ships.json`, and the same makers in `plugin/Themes.cs`. The builder checks they match. Each recalls the maker's best known ship (`recalls`), drawn by hand and simplified: never trace a game ship, extract one or use a logo.
- One drawing per ship model is in `profiles/dashboard/src/models.json` (88 of them). The HUD looks for its `match` words in `vehicle.state.class_name`, the longest word wins. A ship that is not listed shows its maker's drawing, then the neutral one. To add a ship, add an entry and run the builder: the plugin does not change.
- The ship is one slot per layer whose `SVGFile` is a formula. Do not go back to one hidden item per ship. It works in the web view and in SimHub's own window.
- **Equal gaps inside the hull ring:** above the ship, between ship and number, below the number (the author's choice). So `fit_ship` in the builder brings every ship to one height, idle
  flames included, or to one width when it is wider than long. Draw a new ship at any size. Keep each flame
  narrower than its engine, about 80%, and centred on it.
- The words come from known class names and are not all confirmed against the live game.
- Check `Logs/SimHub.txt` after loading a dashboard: formula errors appear only there.

## Colours

Teal `#2EC4B6` is information, amber `#E3A23B` is warning, red `#E5484D` is critical. The dashboard uses the same three.
Each has at least 4.5:1 contrast on the dark background, the grey of "no data" included, and a warning always has a word or a shape too.

- **One sign means warning:** `sign()` in the dashboard builder draws it next to the words. `▲` and `▼` only mean up and down. Once `▲` meant both.
  It is a drawing, because the HUD's font has no such letter and a phone would show its own picture. It is placed by the widths of the font's letters.
- **Test the colours as a colour-blind player sees them.** The green of Drake and our amber are almost the same for red-green colour blindness: a value that only
  turned amber said nothing. The other themes stay apart.
- **Not a sign on everything.** A weak shield side shows its number on the ring only when it is under a quarter: being there is the sign. A sign on all four was too much (the author's choice).
- **On the LARGE page no text is under 22,** about 11 points on a small phone. The builder stops if one is. Only the legal line is smaller.
- **What stands on the shield ring follows its size:** `SHIELD_R` and `SHIELD_THICK` also place the missile marks and the light of a hit.

## ShakeIt

What deserves an effect, and on which device: [haptics](haptics.md).

- **Feedback, not noise.** An effect earns its place when it tells the player one thing they can name: how close to ready, gone,
  slowing down, locked. The rest stays silent: G-load says nothing at 1 G, starts at 1.5 and is full at 8. Silence is a signal too: a full quantum charge goes quiet to say "ready".
- **The quantum cooldown fades over the whole of the real one** (the author's choice). In the game the drive says
  IDLE for 0.3 s between the travel and the cooldown, and `spool_ratio` goes from 0 to 1 while it cools down (recorded on 2026-12-29): the effects show 1 - spool.
  The demo once did the opposite, and hid that nothing played in the game. The demo must copy a recording, never an idea of the game.
- **The ids of the ShakeIt profiles come from their first names,** which ended with "(all effects off)": `ID_SUFFIX` keeps them, so SimHub offers to replace the old copy.
- **Short, but never cut in two.** The landing gear kicks, rumbles, and kicks as it locks. The rumble once stopped after 2.5 seconds to leave room for
  the other effects: a tester took the silence for the end, and the last kick for something else (2026-12-29). It now lasts until that kick.
  The last kick follows the game's state the first time; then the plugin knows the ship's gear time, and kicks before it: 0.4 s going up, 1.4 s
  going down. Both come from one tester, on a Zeus Mk II.
- **No pitch under 40 Hz for what must be felt:** a tester's shakers stop there. Still lower: the start of the charge and the end of a hull hit (25).
- **Hardware differs, so ask the player and move everything by the same step.** Every bass shaker effect has a pitch formula that ends with
  `+ [SCTelemetry.ShakerLowestPitch] - 25`. 25 is our lowest pitch, and the value until the player chooses: then nothing moves. A shift keeps the differences in hertz.
  Whether the effects stay easy to tell apart when they all move up is not known yet: it needs a real rig. The speaker preview and the motors do not follow it.
- **The test of the lowest pitch is an effect of the profile** (group Setup), because only SimHub knows the output of the shakers. `plugin/PitchTest.cs` has the timing.
  SimHub plays nothing unless a game runs, so `GameFeed` says that one does during the test.
- **What SimHub does with a pitch formula** (seen in 9.13.15 on 2026-12-31, by reading the pitch it worked out): `33` gives 33, and `40 + [value] * 7` follows the value at once.
  Empty, `null` or an unknown property gives -1; what it then plays is not known, so never count on the slider there. A formula plays only with **Forced Frequencies** ticked, and SimHub
  says that this bypasses the frequency below it. Unticked, the player's own number counts again: the tutorial says so.
- **A profile whose strengths did not change is not seen as old:** only those formulas are compared. `Switches.LookForPitch` finds the shaker profile from before the pitch, by its id.
- **SimHub's `changed(ms, value)` remembers only what it has seen,** so it must run all the time: inside an `if` that is seldom true, the first change is missed
  (seen in SimHub, 2026-12-30). Multiply by `if(test, 1, 0)` instead, as the landing gear formula of the tutorial does.
- **A kick needs a moment, not a level.** The boost's own value climbs for half a second (recorded 2026-12-26), so an effect that follows it swells. `BoostKick` starts
  from the game's yes or no instead. Look for such a flag before shaping a level.
- **The strengths a player sends are for their amplifier.** Keep what they say about each other, not the numbers: launch and arrival ship at 30, the rest at 20, where the tester
  has 50, 40, and 15 to 25.
- **System jumps:** the game's schema (`QuantumTravelState`) has no state of their own, so nothing tells such a jump apart. Read on 2026-12-31.
- Timing lives in `plugin/Effects.cs`, where tests reach it. The formula in the profile stays one line.
- Formulas are NCalc: `[SCTelemetry.path] * 100`. The result is a percentage.
- Motors and shakers share the file format. `OutputMode` is 0 for motors and 1 for shakers; a motor's output is `VibrationOutput`, with
  strength and no pitch. Which motor an effect drives is in the player's own output settings, not in the profile.
- On motor shakers, only slow signals: the drive and the G-force. A motor needs time to spin up. The effects name no place: see [haptics](haptics.md).
- Effects play only while SimHub's selected game runs: choose Star Citizen on SimHub's Home page (see `agents/architecture.md`).
- To measure an effect without hardware: tick **Export output value as a property** and give it a name, then read
  `http://localhost:8888/api/getproperty/ShakeITBSV3Plugin.Export.<name>.All`. It works while the demo's page is open.
- Players install the profile with the button on Start here ([plugin](simhub-plugin.md#install-the-profiles)), or with Profiles manager > Import profile and the `.siprofile`.

### Effects shared by players

Players send theirs with the [Share your effects](../.github/ISSUE_TEMPLATE/share-your-effects.yml) form. Bass shakers and motor shakers only for now: an exported
light profile can carry the player's own light names. It grows into a library with a page of its own when enough people have shared something, not before.

1. **Read the file before anyone imports it.** A `.siprofile` is JSON, made by a stranger, and its formulas can be Javascript. Read every formula, and stop at
   anything that does more than work out a number.
2. **Check what sets it off.** A value the game sends, or a key? A key works only for that player's bindings.
3. **Judge it by [the rules](haptics.md#rules):** one thing the player can name, room at the top, rhythm before strength.
4. **Lower the gain before the first try.** It was set for another amplifier. The author tries it, and decides what is kept.
5. **Never import it into the shipped files.** Write the effect again in `EFFECTS` or `MOTORS`, or its timing in `plugin/Effects.cs`, so that it is built and tested like the others.
6. **Credit** the player in the changelog and the README, under the name they gave. No name given: no credit.
7. **Answer in the issue:** what was kept, what was changed, and why the rest was not.

We take an effect only with the licence box ticked: the project's extra permission can be given only by the person who made it
([why](release-and-licences.md#do-not-copy-gpl-code-into-this-repo)).
