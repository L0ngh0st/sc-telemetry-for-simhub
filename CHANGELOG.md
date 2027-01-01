# Changelog

What changed in each version, in plain words. The newest version is at the top.

Profiles do not update when the plugin does. When a version changes a profile, it says so here:
import that profile again from the new zip.

## 0.10.0 (planned, after 0.9.0, pre-release)

### Added

- **Install and update the profiles from our page.** On Start here, the HUD, the ambient lights, the bass shakers, the speaker preview and the motor shakers each have
  a button: no file to look for. When you update, your earlier profile stays in SimHub under another name. The light strip and the light matrix are still imported by hand.
  ([#91](https://github.com/L0ngh0st/sc-telemetry-for-simhub/issues/91))
- **Find the lowest pitch your shakers can make you feel.** Some give nothing under 40 Hz, so some effects were lost. A short test on Start here finds your limit, and
  every bass shaker effect then stays above it. Update the bass shaker profile first. Nothing changes until you choose. Not tried on a real rig yet.
  ([#90](https://github.com/L0ngh0st/sc-telemetry-for-simhub/issues/90))
- **A tutorial to follow while you click.** It opens in a small window that stays in front of SimHub. Names are links: **Start here** or **Demo** opens that page of ours,
  **Dash Studio**, **Ambient lights**, **ShakeIt Bass Shakers**, **ShakeIt Motors** or **Arduino** opens that page of SimHub, and a stage such as **3. High G** plays.
- **For your own effects:** `SCTelemetry.ShakerLowestPitch`, the pitch you chose, in hertz.

### Changed

- **The tutorial has a new menu,** in four groups, and a page for each kind of hardware. Every page has short steps, a check at the end, and the details in lines that open.
  Silent shakers and motor shakers have their own page, **Update** has all its steps, and **Not yet proven in the game** gathers what still needs a player.
- **Live status links to the steps** of the tutorial when something needs you.

## 0.9.0 (2027-01-01, pre-release)

**The version to prove in the game.** The shakers are retuned from a first real rig, the HUD is easier to read, and a test flight shows what still needs your eyes and hands.

**To update:** exit SimHub from the tray, and replace both `SCTelemetryUnofficial.dll` and `SC-Telemetry-Bridge.exe`. Then import again from the new zip:
the dashboard, the ambient lights, and your shaker profiles (bass shakers or speaker preview, motor shakers). The light strip and the light matrix are the same as in 0.8.0.
SimHub asks whether to overwrite the old ones: click **Yes**.
**Turn your amplifier down first:** the boost now starts on.

**Worth trying again:** the [test flight](docs/TEST_FLIGHT.md), one part or all of it. Most of all a quantum jump from its very start, a landing, a boost and a fight.
"It all worked" is a useful answer too.

### Added

- **The HUD shows how much is left on a weak shield side,** on the shield ring itself, once that side is under 25%. Import the dashboard again.
  ([#9](https://github.com/L0ngh0st/sc-telemetry-for-simhub/issues/9))

- **A steady rumble during the quantum travel,** for the bass shakers. It ships off, because it shakes without a break: switch on **Quantum cruise** if the
  silence between the launch and the arrival bothers you. ([#79](https://github.com/L0ngh0st/sc-telemetry-for-simhub/issues/79))
- **For your own effects:** `SCTelemetry.BoostKick` runs once when the boost starts. ([#79](https://github.com/L0ngh0st/sc-telemetry-for-simhub/issues/79))
- **In German, Spanish and Italian, Start here says that no native speaker has checked the translation yet,** with a link to tell us what reads wrong.
  ([#80](https://github.com/L0ngh0st/sc-telemetry-for-simhub/issues/80))
- **The tutorial helps when your shakers fall silent:** one test tells you if it is an effect, the amplifier or the USB sound card (section 5).

### Fixed

- **Live status says when SimHub is set to another game.** Before, it said "Everything works" although our shaker and light profiles were not loaded.
- **The quantum charge plays in the game,** on the shakers and the ambient lights. The game says "idle" while the drive spools up, and the plugin waited for "aligning".
  For the lights, import the ambient light profile again. ([#79](https://github.com/L0ngh0st/sc-telemetry-for-simhub/issues/79))
- **The landing gear feels like one movement:** the rumble lasts until the last kick, without a silence in between. Going down, that kick comes one second
  earlier, from the second time on. ([#79](https://github.com/L0ngh0st/sc-telemetry-for-simhub/issues/79))
- **The tabs of our page in SimHub work with the keyboard:** Tab reaches them, Enter or Space opens them.
- **Live status shows a dash for hull and shield when you are out of the ship.** The "Hull and shields" panel said 0 %, although the tiles above it were right.
- **A damaged settings file no longer stops the bridge window from opening.** The bridge started from its Python files speaks your language too.

### Changed

- **Better tuned bass shakers,** from the report of a player on a real rig. Import the bass shaker profile again (or the speaker preview), and the motor shaker profile. **Turn
  your amplifier down first.** ([#79](https://github.com/L0ngh0st/sc-telemetry-for-simhub/issues/79))
  - **Boost** is a kick, then a soft push while it lasts. It now starts switched on.
  - **Quantum launch** is a shorter, sharper kick, at a pitch more shakers can play. The launch and the arrival are a little stronger than the rest.
  - **G-load** is softer while the ship is slow: a little throttle from a standstill no longer hits like a hard turn. On the motor shakers too.
  - **Speed rumble** is easier to feel at low speed. It still starts switched off.
- **One warning sign on the HUD:** a triangle with an exclamation mark, for a missile, a low hull, low air, a blackout, a weak shield and your health. The plain
  arrows now only mean up and down. A weak shield no longer counts on its colour alone, which red-green colour-blind players could not see on a Drake.
  ([#9](https://github.com/L0ngh0st/sc-telemetry-for-simhub/issues/9))
- **An easier HUD to read:** a wider shield ring, the ship and the hull's number centred with the same space around them, bigger small texts on the LARGE page, a lighter grey for "no data", and engine flames that fit
  their engines and shake with the ship on a hit.
  ([#9](https://github.com/L0ngh0st/sc-telemetry-for-simhub/issues/9))
- **Simpler words about recordings,** in the README and the tutorial: where the file is saved, what it leaves out, and where to replay it in SimHub.
  ([#74](https://github.com/L0ngh0st/sc-telemetry-for-simhub/issues/74))
- **Another Star Citizen plugin next to this one:** the tutorial's Troubleshooting says which entry to choose in SimHub.
  ([#73](https://github.com/L0ngh0st/sc-telemetry-for-simhub/issues/73))
- **Make an effect your own:** a new part of the tutorial, for whoever has never changed an effect. What to change when an effect is too strong, too weak, too early
  or too late, how to read a formula, how to build your own, and how to set the last kick of the landing gear for your ship.
- **A test flight,** written step by step, for whoever wants to help prove the effects in the real game: [docs/TEST_FLIGHT.md](docs/TEST_FLIGHT.md).
  ([#2](https://github.com/L0ngh0st/sc-telemetry-for-simhub/issues/2))

## 0.8.0 (2026-12-29, pre-release)

**Replay your flights, and feel more of them.** Record a flight, then play it back in SimHub to tune your HUD, lights and shakers without the game.

**To update:** exit SimHub from the tray, and replace both `SCTelemetryUnofficial.dll` and `SC-Telemetry-Bridge.exe`. Then import every profile
again from the new zip: the dashboard, the ambient lights, the bass shakers (or the speaker preview) and the motor shakers. **Turn your amplifier down first:** the
best shaker effects now start on.

**Worth trying again:** in the game, Live status with Game Telemetry off, or before the game starts. A landing and a quantum jump on shakers: the gear, the charge and
the arrival have changed. A fight: hits and missile warnings have only been seen with the demo. **A report from a real light strip, a real light matrix or
real motor shakers** would help most.

### Added

- **Replay a recorded flight, on the Demo tab:** choose a flight you saved with **Record**, and the HUD, the lights
  and the shakers react to it as they did in the game, without the game. It plays once, and stops when live data arrives.
  The Demo tab now has two pages, **Sample flight** and **Recorded flight**. The second one is a small player, with one tab per output and one line per effect
  that plays in the flight; the others are folded. It also says which effects are switched off in SimHub.
  Click on a bar, or drag along it, to play from that moment. Click on an effect to see, under the list, why it plays or stays silent, with the value
  behind it and its limit. **Loop this effect** repeats its moment while you tune it.
  ([#21](https://github.com/L0ngh0st/sc-telemetry-for-simhub/issues/21))
- **Live status says what is wrong, and what to do.** Its first card names the problem in one sentence: the game is not running, the passphrase was
  refused, another program holds the port, the game restarted, the bridge is missing. The top of the page shows the same words instead of
  "No data". **Replace the bridge as well as the plugin:** an older bridge cannot tell. ([#8](https://github.com/L0ngh0st/sc-telemetry-for-simhub/issues/8))
  When nothing arrives any more, hull, shield and quantum drive show no value, instead of the last one of a demo or a flight.
- **A first effect for light strips: the G-force gauge,** `profiles/light-strip/SC-Telemetry-light-strip.ledsprofile`. It is the G curve of the HUD on a row of
  lights: zero in the middle, G+ one way, G- the other. Teal, then amber, then red. Set your number of lights in the effect. **Nobody has tried it on a real strip yet.**
- **Warnings for a light matrix of 8 by 8 lights, such as a flag box,** `profiles/light-matrix/SC-Telemetry-light-matrix-8x8.ledsprofile`. Missile, hit on the hull, hull low, hit on
  the shield, low air, and shield down, which starts off. One switch each; when two come together, the most urgent shows. The first lines of each effect set its speed and its brightness. **Nobody has tried it on a real matrix yet.**
- **The light strip and the light matrix are on the Demo tab too:** the stage cards say what they should show, and a recorded flight has a line for each of their effects.
- **The Hit taken stage of the demo names its side when you repeat it alone.** Before, the first hit seemed to come from nowhere.
- **Tune every effect without a recording:** the Recorded flight page can play the sample flight, which is the demo with one line per effect, the cursor and the loop. A yellow label says that it is a sample.
- **The demo tells the end of the ship as one story, in ten stages:** Low hull and Ship destruction are one stage. Its card names the moment, Low hull or Destruction. Out of the ship is now stage 10.
- **Start here says which profiles to import again.** Updating the plugin does not update them, and nothing in SimHub says so. The page now compares what SimHub has
  loaded with the earlier releases, and links to the steps. An effect whose formula or script you changed yourself is never called old.
- **How to record a flight and replay it,** step by step, in the tutorial and from Build your own: tune an effect, or test a dashboard of your own, on a real flight and without the game.
- **The tutorial has a section for the light strip and the light matrix:** how to import each one, what to set, and what each warning looks like. Start here lists both profiles.
- **The Low shield stage of the demo goes down to zero,** so that the light matrix can show its shield tearing apart. Shield down starts off: switch it on first.
- **Tested features says more, on Build your own:** 22 rows, now with the light strip, the light matrix, replay and Live status, and what a tester felt on real bass shakers in the game.

### Changed

- **Please keep your recordings to yourself for now.** We used to ask testers to attach them. The game's licence asks for telemetry to stay on the player's computer, and CIG has not said yet
  whether a player may share a recording. Recording and replaying your own flights works as before.
- **The shaker profiles are ready to feel: the best effects start on.** They all started off. On the bass shakers and the speaker preview: Hull hit, Shield hit, Missile warning, G-load,
  Landing gear, the three Quantum effects and Dead. On the motor shakers: all three. Still at low gain, and nothing plays before you set up an output.
  **If yours is already set up, turn the amplifier down before you load the profile.** The names no longer say "(all effects off)".
- **The bass shakers follow a first report from a real rig,** with two recorded flights. Thank you, JaensnX!
  - **Landing gear:** the rumble plays at 40 Hz, it was 25, too low for many shakers, and it is half as strong again. The kicks are shorter.
    The plugin learns how long your ship's gear takes: from the second time, the last kick comes 0.4 seconds earlier, as the gear stops.
  - **Quantum arrival:** one kick, like the launch. It was a push that grew for 1.2 seconds, after the ship had stopped.
  - **G-load,** on the motor shakers too: it starts at 1.5 G, it was 2. Still silent in level flight, and full at 8 G.
- **The profile for vibration motors is now called "motor shakers",** `ShakeIt-SC-Telemetry-motor-shakers.siprofile`. It was "pedal motors", with effects named after the
  brake and the throttle: right for sim racing, not for a flight rig. The effects now say only what they tell
  you, and the tutorial suggests where to fix the motors. **If you use the old profile, import this one:** G-load starts earlier, at 1.5 G. It comes as a new
  profile beside the old one: choose your motors in it again, then delete the old one.

### Fixed

- **The quantum cooldown plays in the game.** It only worked in the demo: after a jump the game says "ready" for a moment before it says
  "cooling down", and the plugin missed it. It now follows the drive as the game fills it again, so it no longer guesses the length.
- **The ambient light and the HUD's tunnel fade out during the cooldown.** In the game they grew instead. The demo now does what the game does.

- **"Shield drop" is silent during a quantum jump,** on the bass shakers and the speaker preview. The ship switches its shields off itself for the travel,
  and the effect, once switched on, shook for the whole jump.

## 0.7.0 (2026-12-28, pre-release)

**A lighter HUD**, and two effects that feel better.

**To update from 0.6.0:** exit SimHub from the tray and replace `SCTelemetryUnofficial.dll`. Then **import the dashboard again** from the
new zip: on an older plugin it stays teal, with no ship colours and no red as the hull fails. The bridge, the lights, the bass shakers
and the pedal motors have not changed: keep yours. From an older version, read the notes of 0.6.0 too.

**Worth trying again:** the HUD on a tablet or a phone, where a lighter HUD should show most. In the game, a
fight: hits and missile warnings have only been seen with the demo. And a landing and a quantum jump with shakers: the HUD works
there, the two new effects have not been tried. **A report from real pedal motors** still helps most.

### Added

- **Tested features, on the Build your own tab:** what is proven with the demo, with real data and by a person, and what still needs a
  tester. The HUD is now confirmed in the live game for a landing, a quantum jump and a spacewalk.
- **Two properties for your own dashboards:** `SCTelemetry.Accent` and `AccentBright`, the HUD's colour now and its light tone, as
  `RRGGBB`. They follow your ship's maker and turn red as the hull fails.

### Changed

- **The HUD asks less of your computer.** It looks and moves the same. The plugin works its colour out once instead of hundreds of
  times, and the hit, explosion and view change effects stop calculating while nothing plays.
- **The landing gear is a little quicker on the bass shakers.** The rumble between the two kicks lasts 2.5 seconds at most, it was 3.
  In the demo the gear takes 2 seconds, it was 2.5. In the game, the last kick still follows your ship.
- **The quantum cooldown on the pedal motors lasts as long as the real one,** and fades to nothing. It always lasted 4 seconds. The game
  does not tell how long a cooldown lasts, so the plugin goes by the one before; for the first one after SimHub starts it takes 6 seconds.

### Fixed

- **`ViewChange` is described with its real length,** 1.2 seconds, on the page and in the property list. It said 1 second.
- The tutorial counts all the plugin's own properties again.

## 0.6.0 (2026-12-28, pre-release)

**Effects that tell you something**, on bass shakers and, new, on vibration motors on your pedals. And two fixes on the HUD.

**To update from 0.5.0:** exit SimHub from the tray, then replace `SCTelemetryUnofficial.dll` **and** `SC-Telemetry-Bridge.exe`.
Then **import the dashboard and the bass shakers again** from the new zip. The shaker effects are all off after an import: note yours
first, then switch them on again. The lights have not changed since 0.5.0: keep yours. From an older version, import the lights too.

**Worth trying again:** the demo with the shakers on, or with the speaker preview if you have none. Then, in the game: track a contract
and press **COMBAT** on the HUD, open the landing gear, take a hit, and make a quantum jump. The new effects have only been tried
with the demo, on speakers. **The pedal motor profile has not been tried on a real motor:** a report on it helps most.

### Added

- **A profile for vibration motors on the pedals,** `ShakeIt-SC-Telemetry-pedal-motors.siprofile`, for SimHub's ShakeIt Motors. Three slow
  signals, which suit a motor best: the quantum charge and its cooldown on the throttle, the G-force on the brake.
- **A speaker preview of the bass shakers,** `ShakeIt-SC-Telemetry-speakers.siprofile`: the same effects at a pitch ordinary speakers can
  play. Try them without shakers, or find out whether silent shakers are a wiring fault.
- **Quantum travel on the shakers.** A hum grows with the charge, silence means ready, a kick marks the launch and a push the arrival.
- **Landing gear on the shakers.** A kick as it starts to move, a low rumble, and a kick when it locks.
- **Five properties for your own profiles:** `SCTelemetry.JumpCharge`, `JumpArrival`, `JumpCooldown`, `GearKick` and `GearMoving`.

### Changed

- **You can tell a shield hit from a hull hit.** The shield gives one dry knock. The hull gives a knock that dies into a low rumble, gone
  within a second.
- **The G-load shaker is silent in normal flight.** It hummed all the time at 1 G. It now starts at 2 G and is full at 8 G. A push is felt
  too, from -0.5 to -4 G, if the game sends G-force below zero: we have not seen it do so yet.
- **The demo's Take-off stage has a landing gear and a height,** so the HUD opens it on its landing view.
- **Start here and the tutorial say which shaker effects are silent in the game for now:** Gunfire, Stick shaker and Manoeuvre
  resistance. In our test flights the game did not send the data they need. They still play in the demo. Thanks to JaensnX for the
  report and the recording ([#53](https://github.com/L0ngh0st/sc-telemetry-for-simhub/issues/53)).

### Fixed

- **The contract stays on the HUD.** Its name, objective and progress disappeared almost at once in the live game, which sends them
  only when they change. The bridge now keeps them. The `SCTelemetry.actor.state.tracked_contract.details.*` properties stay filled too.
- **No more absurd height in open space.** With no ground below, the Landing view showed a number with dozens of digits. It says `--`.

## 0.5.0 (2026-12-27, pre-release)

**One HUD that follows your flight**, on a big or a small screen, and the plugin in five languages.

**To update from 0.4.0:** exit SimHub from the tray, then replace `SCTelemetryUnofficial.dll` **and** `SC-Telemetry-Bridge.exe`.
Then **import the three profiles again** from the new zip: the dashboard, the ambient lights and the bass shakers. SimHub asks
whether to overwrite the old ones: say yes. The shaker effects are all off after an import, so switch yours on again.

**Worth trying again:** play the whole demo with the HUD open. Then, in the game: a landing, a quantum jump, a fight, a hard
push, and LARGE on a phone. The HUD has been seen in flight and on foot in the game. The moments when it changes for a landing or
a fight, and the G-force limits, are our estimates: a report on them helps most.

### Added

- **One HUD that follows your flight, in place of five tabs.** The ship, its hull and its shield stay in the centre. The
  columns on both sides change with the moment: flight, landing, quantum, and combat for 15 seconds after a hit or a missile.
  The keys at the bottom right hold one view; press the key again, or **AUTO**, to let go. Choose *Flight only* in the Dashboard
  row of Start here to stop the automatic changes. This needs the plugin and the HUD of the same version.
- **Two sizes in the same HUD, for a big or a small screen.** Press **LARGE** at the bottom left on a phone: only the essentials of
  each moment stay, with bigger labels and numbers. **FULL** brings everything back. Each screen keeps its own size.
- **The keys of the HUD can go on a button** of your stick or wheel: `SCTelemetry.HudNext`, `HudAuto`, `HudFlight`, `HudQuantum`,
  `HudCombat` and `HudSystems`, in SimHub's Controls and events.
  `SCTelemetry.View`, `ViewFrom`, `ViewChange` and `ViewChoice` give your own dashboards the same signal.
- **Decoys and noise left**, on the Combat view and as `SCTelemetry.weapons.countermeasures.decoys` and `.noise`. They count the
  charges; `.count` is only the number of kinds.
- **The plugin's page, its tutorial and the bridge window in German, Spanish, French and Italian.** It follows SimHub's language; the list at the top right of the page
  picks another. The bridge window takes the language of the page when the bridge starts. The HUD, the bridge's log and the pictures are in English. Native readers are welcome to correct the texts.
- **What's new, on the plugin's page.** After an update, Start here opens with what is new, changed and fixed, and what to import again. The
  earlier major releases are there too, each with a link to its notes. Hide it until the next version with one click.
- **Every property in one list**, under Build your own, **All the properties**: name, type, the values it can take, and what SimHub
  reads now. The groups and their sub-groups fold, one by one or all at once. `docs/PROPERTIES.md` has the values too.
- **Blackout and redout on the HUD.** In a hard pull the edges darken and a banner says BLACKOUT RISK; in a hard push they turn red
  and it says REDOUT RISK. The G-force number changes colour with them. An estimate, like the light effect.
- **More to see in the demo**: weapons, countermeasures that go down, a contract, and a G-force that moves.
- **Water and food on the HUD**, under oxygen and health on the spaceman's view. They turn amber under 25% and red under 10%.

### Changed

- **Star Citizen has its own picture in SimHub**, our logo under the stars, with a flight stick, in the list of games. The small gamepad in the corner is SimHub's own mark. It may take a second
  start of SimHub to appear.
- **The light and shaker profiles belong to Star Citizen**, so they show the same logo. Import them again to get it.
- **The bridge carries the full name**, SC Telemetry for SimHub, and says it is unofficial, in its window and next to the clock.
  The file is still `SC-Telemetry-Bridge.exe`.
- The tutorial's table of the four bridge lines shows as a table again.
- **The demo cards fill the width of the page**, and the text of the whole page is larger with more space between the lines.
- **The demo takes its time**: 119 seconds. Flying comes first, then the fight, and each warning stays long enough to read.
- **The demo has one explosion, and eleven stages.** Ship destruction and Death are one stage, as in the game: the pilot dies with
  the ship. Out of the ship is now stage 11.
- **Four corner marks frame every view, and give the alarm.** Thin and teal when all is well; longer, amber and filled for a
  warning; red with a double line when it is critical. They replace the spaceman's visor.
- **The shield and hull rings are thicker**, as on the old Combat tab.
- The G-force curve has a dashed line at 0 G, stays inside its box, and runs from -8 to +8 G.
- The gaps between the shield sides are really empty, so the quantum tunnel shows through them.
- Without a signal the heartbeat and the rings of the spaceman are empty, instead of keeping the last values.
- The spaceman is drawn with fewer outlines, on a plain background. His helmet and chest light still beat with your heart.
- Leaving or taking the seat is now a quick fade. The slow shutter is gone.
- **The spaceman is now the HUD's default view.** The ship takes his place when you sit in one. Before, the HUD showed a
  ship even in a menu or without a signal.
- **The four shield zones are easier to tell apart.** On a ship with four, wide gaps now separate front, right, back and left. A ship with a single shield keeps one ring.
- The "unofficial" notice at the bottom of the HUD is smaller.

### Fixed

- Without a signal, the air, pressure, gravity and temperature read `--` instead of zero.
- **Recordings now go to your real Documents folder.** If you had moved Documents to another drive or to OneDrive, the bridge
  still saved flights in `C:\Users\<you>\Documents\SC Telemetry recordings`. Flights you already recorded stay there: move
  them yourself if you want them all in one place.

## 0.4.0 (2026-12-25, pre-release)

**The HUD and the lights now follow you out of the ship**, on foot and on a spacewalk.

**To update from 0.3.1:** exit SimHub from the tray, then replace `SCTelemetryUnofficial.dll`. Then **import two profiles again**
from the new zip: the ambient lights and the dashboard. The bridge and the bass shaker profile have not changed.

**Worth trying again:** play demo stages 5 (High G) and 12 (Out of the ship). Then, in the game: hard pulls and pushes, a walk
out of your seat, and a spacewalk. None of this has been checked with live game data yet, so a report on it helps most.

### Added

- **A G-force light effect.** Your lights darken in a hard pull, as in a blackout, and turn deep red in a hard push, as in a
  redout. It is an estimate: the game sends the G-force, not the pilot's sight, and the limits are not yet checked against
  a real flight. It fades slowly, has its own switch, and gives way to hits, missiles and explosions.
  **Import the lights profile again to get it.**
- **`SCTelemetry.Stance`: in the ship, on foot or on a spacewalk.** It reads `seated`, `foot` or `eva`, so your own dashboards can
  switch when you leave the seat. `SCTelemetry.StanceChange` runs once from 0 to 1 at each change, for a transition.
  Not yet checked with live game data.
- **A spaceman on the HUD when you leave the seat.** On the Main tab an armoured suit takes the ship's place, inside a helmet
  visor: an outer ring for oxygen, an inner ring for health, each with its number and a still icon, a live heartbeat line that
  turns amber when your heart races, and the air, pressure, gravity and temperature around you. On a spacewalk (**EVA**) the suit
  is smaller and glides among stars; the game sends no direction, so it does not follow your own movement. Its outline turns
  amber, then red, as your health falls. Back in the seat, the ship returns. Not yet checked with live game
  data. **Import the dashboard again to get it, with this version of the plugin.**
- **A low air alarm, on the lights and the HUD.** Out of the ship, where you cannot breathe, a slow amber wave starts under half
  your oxygen and turns red under a quarter, with **LOW AIR** on every HUD tab. The light has its own switch. The limits are ours,
  not yet checked with live game data. **Import the lights profile and the dashboard again to get it.**
- **`SCTelemetry.Heartbeat`** runs from 0 to 1 through each beat of your heart, for your own effects.
- **An Out of the ship stage in the demo**, the last of twelve: a walk, a spacewalk, then back in the seat.
- **A High G stage in the demo**, the fifth, to see that light without the game.
- **`SCTelemetry.GStrain`**, the value behind it, for your own profiles.

### Changed

- **Each demo card says what should react:** one line each for the HUD, the lights and the bass shakers, or *nothing here*
  when an output stays quiet in that stage. A line lights up while the demo drives it.
- **Try this stage is always at the bottom right of its card**, with *Show the values sent* at the bottom left.
- **The stage list says *Repeat one stage*** instead of *Test only*.
- **Live status shows a dash for hull and shields while you are out of the ship**, not 0 %.

## 0.3.1 (2026-12-24, pre-release)

**To update from 0.3.0:** exit SimHub from the tray, then replace `SCTelemetryUnofficial.dll`. The bridge works as before,
and no profile changed: nothing to import again.

**Worth trying again:** start the demo, then tune a light or a shaker effect on its own SimHub page while it plays.

### Added

- **The Demo tab says what each output needs first.** Under **Before you watch**: start the HUD, click **Force enable**
  for the lights, and switch on one shaker effect, with Star Citizen as SimHub's game. Without them, the demo moves
  nothing you can see or feel.

### Changed

- **The page is easier to read.** The selected tab and the main buttons use the brand teal of the HUD and the logo, with
  dark text: white on teal was too faint. Under the mouse, where SimHub turns a button grey, its text turns white. The
  link on Build your own is teal instead of a dark blue.
- **Start here puts the steps that need no game first:** the demo and a profile, then the game's telemetry setting, its
  passphrase and the bridge.
- **The demo keeps running on other SimHub pages**, so you can tune a light or a shaker effect while it plays. It stops
  by itself after 10 minutes, or when live game data arrives, so it cannot mix with a flight.
- **The plugin's code is simpler inside.** Nothing changes for you: same properties, same page, same profiles.

### Fixed

- **Live status no longer shows Hull 0 % and Shield 0 % before any data arrives**, which read as a destroyed ship. It
  shows a dash, and *No data yet* in the hull and quantum panels, until the first frame.
- **After SimHub crashed, the next SimHub could not use its ports.** It warned *Another application is (or was) already
  using UDP port 61711*, and the plugin received nothing. The bridge that SimHub had started kept SimHub's two UDP ports
  when SimHub ended without closing (a crash, or ended from Task Manager). It now gets none of them, and the next SimHub
  takes that bridge over: it stops when SimHub closes. A bridge you started yourself is left alone. Replace the plugin
  DLL. If you see the warning once more, quit the bridge from its tray icon, then start SimHub again.

## 0.3.0 (2026-12-22, pre-release)

**To update from 0.2.1:** exit SimHub from the tray, then replace both `SCTelemetryUnofficial.dll` and
`SC-Telemetry-Bridge.exe`: many fixes below are in the bridge. If the bridge still runs, quit it first. Then import
the HUD (`.simhubdash`) and the ShakeIt profile (`.siprofile`) again. The lights profile did not change.
Importing the ShakeIt profile again sets every effect back to off: note your switches and levels first.

### Added

- **The bass shakers play, with the demo and with the bridge.** SimHub plays them only while it sees a game running, and
  it did not know Star Citizen. The plugin now adds *Star Citizen (SC Telemetry, unofficial)* to SimHub's games, and tells
  SimHub that it runs while data arrives. **One step for you:** on SimHub's Home page, click **Change active game** and
  choose it. The Demo and Live status tabs say when another game is chosen. Not yet felt on real shakers or in the live game.

### Removed

- **The ShakeIt installer script (`Install-ScProfiles.cmd`) is gone.** It could garble accented profile names in
  SimHub's settings. Use SimHub's own Profiles manager > Import profile with the `.siprofile`, as the tutorial shows.

### Changed

- **Each release publishes the zip's SHA-256 fingerprint.** The README and tutorial show how to check your download
  with `Get-FileHash` before Windows asks you to run the bridge anyway.
- **Recordings keep less about you.** Besides your in-game name and server, they now leave out your aUEC balance,
  crime stat, location, quantum destination, tracked contract and the game's clock, so you can attach them to a public report.

- **Hull hit, Shield hit and Dead last long enough to feel.** In the game an impact or a death lasts one frame, too
  short for a shaker. They now fade over 1.2 s (hits) and 4 s (Dead), whatever the damage size. Dead also plays when
  the ship explodes. The demo now sends hits, downed and dead on one frame, like the game. Import the ShakeIt
  profile (`.siprofile`) again.
- **The demo's Ship destruction stage turns on the hit warning, as the game would.** The HIT tiles, the hit light, the
  HUD alert and the Hit warning shaker now agree, and the falling hull plays Hull hit.
  The demo also fills `SCTelemetry.header.game_time_unix_ms`.

- **The HUD turns red exactly when HULL LOW shows.** Both follow the bridge's hull-low limit, `SC_HULL_LOW` included.
  Import the HUD (`.simhubdash`) again.

- **The bridge window's amber is the HUD's amber** (`#E3A23B`), for the same warnings.

### Fixed

- **With no signal, the HUD's Systems tab no longer shows every system OFF.** The labels stay grey, and the power list
  shows `--`, until the game reports. Import the HUD (`.simhubdash`) again.
- **In the full demo, the Death stage plays its explosion.** The death came while the Ship destruction explosion was
  still running, so nothing happened; it now comes at 3.5 s. Replace the plugin DLL.
- **Speed rumble, G-load and Boost push stop when the feed stops.** They could keep shaking at the last value
  after the bridge or the demo stopped. Import the ShakeIt profile (`.siprofile`) again.
- **A full disk during a recording no longer stops the bridge.** The recording ends and the log says why; telemetry
  keeps reaching SimHub. Any other unexpected error now shows in the log and the window stops saying Connected.
- **A wrong `SC_TELEMETRY_PASSPHRASE` no longer deletes your saved passphrase.** The variable is for one run only.
- **A passphrase the bridge could not save no longer deletes the one already saved** when the game refuses it.
- **The bridge waits longer between tries while the game is closed**, up to 10 s, instead of retrying every second.
  Its log keeps what matters instead of filling with retries. It may take up to 10 s to see the game start.
- **A pasted passphrase with an accent or a line break is refused and asked again**, instead of stopping the
  bridge in silence. The saved passphrase stays.
- **Unreadable packets no longer count as a connection.** If another program sends garbage to port 61710,
  `Connected` drops to 0 and warnings switch off, as when the feed stops. Replace the plugin DLL.

## 0.2.1 (2026-12-21, pre-release)

A clearer plugin page and four fixes. **No profile changed: nothing to import again.** To update, exit SimHub from
the tray and replace `SCTelemetryUnofficial.dll`; the bridge is the same as in 0.2.0.

### Changed

- **Clearer for newcomers to SimHub.** The README starts with how the parts fit together, which profile suits
  your hardware, and a first 5 minutes with the demo. The tutorial gets an install section: exit SimHub from the
  tray before copying the files. ([#22](../../pull/22))
- **The dashboard theme sits with the dashboard.** On Start here, the theme list is now inside the Dashboard row of
  Ready-made profiles, instead of alone between two sections.
- **The Features tab is now Build your own.** It was a list of the plugin's internals. It now speaks to people making
  their own profiles: the families of values, from ready-made warnings to every game field, and what each is for.
- **The Demo cards say what to watch.** Each stage names what the HUD, the lights and the shakers do, using the
  ShakeIt effect names. The old advice to bind a motion device is gone: motion is not supported. The exact values
  sent sit behind a small **Show the values sent** link.
- **Live status in plain words.** Hull and shield in percent, yes or no for warnings, the quantum drive state in
  words, and **Demo** in the Connection tile while the demo runs. The SimHub check moves to Build your own.
- **Start here is shorter.** One disclaimer line instead of two paragraphs, a **How to import it** link under each
  profile that opens the right tutorial section, and the SDK link moves to Build your own.
- **The plugin's own properties are listed.** `docs/PROPERTIES.md` and the Build your own tab now name `Explosion`, `Hit`,
  `HitHull`, `HitSide`, `Jump` and `Theme`.

### Fixed

- **The demo warns when live game data mixes with it.** The bridge now starts with SimHub, so with the game running both
  reach the same port. The Demo tab says so, and its old advice to stop the demo before starting the bridge is gone.
- **The page header no longer says "Demo running" when the demo failed.**
- **A link in the Tutorial tab can no longer close SimHub** when Windows cannot open the browser.

All of the plugin page changes and fixes above: [#23](../../pull/23).

## 0.2.0 (2026-12-21, pre-release)

Goal: everything that works with the demo is proven with the live game.
Progress: [milestone 0.2](../../milestone/1).

### Fixed

- **Warnings no longer stay on when the data stops.** Half a second after the last frame, hits, missile
  and hull warnings, the ship's warning lights and every shaker signal switch off. Hull, shields and the
  ship's name keep their last value, so the HUD still shows the ship. ([#11](../../pull/11))
- **"Shield drop" no longer shakes when there are no shields.** A ship without shields, or no data, gave
  the effect at full strength. ([#13](../../pull/13))

### Added

- **No more Python: the bridge is one program, `SC-Telemetry-Bridge.exe`.** ([#17](../../pull/17))
- **SimHub starts the bridge and stops it.** Copy the `.exe` next to SimHub: it starts in the tray with SimHub
  and stops when SimHub exits. The **Live status** tab shows whether it runs, and can open its window.
  ([#19](../../pull/19))
- **The bridge has a window.** Four lines say whether the passphrase is accepted, the game connected,
  telemetry flowing and SimHub listening. A log on demand, and a choice for closing: stop, or keep running
  in the tray. ([#18](../../pull/18))
- **The passphrase is asked once.** The bridge keeps it in Windows Credential Manager, never in a file,
  and asks again only when the game refuses it, for example after **Regenerate**. ([#16](../../pull/16))
- **Record a flight.** The **Record** button saves your flight to `Documents\SC Telemetry recordings`,
  without your in-game name or server, to attach to a tester report. ([#20](../../pull/20))
- A tester report form, under [Issues › New issue](../../issues/new/choose). ([#14](../../pull/14))
- `SCTelemetry.derived.has_shields`: 1 when the ship has shields, 0 when it has none or there is no ship.
  The plugin now publishes 194 values. ([#13](../../pull/13))

### Install again

- Copy **both** `SCTelemetryUnofficial.dll` and `SC-Telemetry-Bridge.exe` into the SimHub folder.
- Python is no longer needed. If you used `sc_official_bridge.py` with `SC_TELEMETRY_PASSPHRASE`, the
  window replaces it: paste the passphrase once.

### Import again

- **Bass shakers:** import `ShakeIt-SC-Telemetry-default.siprofile` again to get the fixed "Shield drop".
  The imported profile starts with every effect off.

### Test again

- Stop the bridge or the demo during a warning: the HUD, lights and shakers should all go quiet.
- Fly a ship without shields with "Shield drop" switched on: it should stay still.
- Start SimHub: the bridge should start in the tray, and stop when you exit SimHub.
- Fly with **Record** on, and attach the file to your [tester report](../../issues/new/choose).

### Known issues

- The hull-low limit (40%) is still a guess, to be set from a recorded flight. ([#3](../../issues/3))
- Windows may say **Windows protected your PC** the first time the bridge starts: it is not signed by a
  company. Click **More info**, then **Run anyway**.
- Replaying a recording in the demo comes in 0.3. ([#21](../../issues/21))

## 0.1.0 (2026-12-20, pre-release)

First version, tested with the built-in demo only.

- Plugin: Star Citizen telemetry as 193 SimHub values, a demo of ten ship situations, and the tutorial inside SimHub.
- HUD: five tabs for a second screen, tablet or phone, drawing the ship you fly from 88 models.
- Ambient lights: hit, missile, quantum jump and explosion, each with its own switch.
- Bass shakers: 14 effects, all off until you switch them on.
- Bridge: the Python program that connects the game to the plugin.
