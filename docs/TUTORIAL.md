<img src="images/logo.svg" alt="SC Telemetry for SimHub logo" width="140" align="right">

# SC Telemetry (unofficial): tutorial

SC Telemetry is an unofficial community plugin for SimHub. It reads Star Citizen's telemetry
service and publishes every field as a SimHub property, named `SCTelemetry.<path>`, for example
`SCTelemetry.vehicle.state.health`. It is not made or endorsed by RSI or Cloud Imperium Games.

The plugin only publishes values. SimHub profiles decide what uses them.

New to SimHub? The README explains [how the parts fit together](https://github.com/L0ngh0st/sc-telemetry-for-simhub#how-it-fits-together) and
[which profile suits your hardware](https://github.com/L0ngh0st/sc-telemetry-for-simhub#what-do-you-own).

**On this page:** [Install](#install-the-plugin) · [1. Open the plugin](#1-open-the-plugins-page) · [2. Demo](#2-try-it-with-the-demo-no-game-needed) ·
[3. HUD](#3-hud-dash-studio) · [4. Ambient lights](#4-ambient-lights) · [Light strip and matrix](#light-strip-and-light-matrix) · [5. Bass shakers](#5-bass-shakers-shakeit) ·
[6. Connect the game](#6-connect-the-game-live-data) · [Record and replay](#record-a-flight-and-replay-it) · [7. Your own dashboard](#7-use-a-value-in-your-own-dashboard) ·
[Troubleshooting](#troubleshooting)

Every picture was taken in SimHub 9.13 with sample data, not in the game.

## What you need

- [SimHub](https://www.simhubdash.com/), installed on Windows. These pages were made with SimHub 9.13.
- The zip `SC-Telemetry-<version>.zip` from the project's [Releases](https://github.com/L0ngh0st/sc-telemetry-for-simhub/releases), unpacked.
- For live data only: Star Citizen, with **Game Telemetry** set to **Yes** (Options > Comms, FOIP, VR & Head Tracking),
  and the passphrase from that screen. SimHub starts the bridge for you; nothing else to install.

## Install the plugin

**Install** — context: Windows, the unpacked zip and the SimHub folder.

Download it only from this project's Releases page. To check it is the genuine file, open PowerShell, run
`Get-FileHash` followed by the zip's path, and compare it with the `sha256` GitHub shows beside the zip (capitals do not matter).
If they differ, do not run anything from it.
Windows will warn you the first time the bridge runs, because it is not signed by a company: this check is what tells
you the file is the one published here.

1. Exit SimHub: right-click its icon in the tray (next to the Windows clock), then **Exit**. Its window's close
   button only hides it, and Windows cannot replace a plugin SimHub is using.
2. Copy `SCTelemetryUnofficial.dll` and `SC-Telemetry-Bridge.exe` from the zip into the SimHub folder, usually
   `C:\Program Files (x86)\SimHub`. Windows asks for administrator permission for this folder: click **Continue**.
3. Start SimHub. If it asks about a new plugin, enable it.

To update to a new version, do the same: exit SimHub from the tray, then copy both files again.

## 1. Open the plugin's page

**Open SC Telemetry in SimHub** — context: SimHub main window, left-hand vertical tab bar.

1. Start SimHub.
2. In the left-hand vertical tab bar, click **Additional plugins** (the last item in the upper list).
3. Across the top of that page, click the tab **SC Telemetry (unofficial)**.
4. The page has five tabs: Start here, Tutorial, Demo, Live status, Build your own. The Tutorial tab shows this same guide.
5. The list at the top right picks the language of the page. **Auto** follows SimHub's language.

![The Start here tab](images/page-start-here.jpg)

If the tab is missing, check that the DLL is in the SimHub folder and that SimHub's log
(`SimHub folder > Logs > SimHub.txt`) has a line `SC Telemetry <version>: starting`, where the version is the one in the name
of the zip you installed.

## 2. Try it with the demo (no game needed)

Each output needs one step before the demo can move it: start the HUD ([section 3](#3-hud-dash-studio)), click
**Force enable** for the lights ([section 4](#4-ambient-lights)), and load the shaker profile, with Star Citizen as
SimHub's game ([section 5](#5-bass-shakers-shakeit)). The Demo tab lists them under **Before you watch**.

**Run the demo** — context: SC Telemetry page, Demo section, **Sample flight**.

1. Click **Start demo**. The button changes to **Stop demo**.
2. Read the line under the button:
   - `Demo running: sample data is reaching SimHub` means the plugin works.
   - `Demo failed: no sample data arrived` means another program may use port 61710. Stop the demo, close that
     program, then start the demo again, or check the SimHub log.
3. Watch the cards. The sequence has ten stages and lasts 118 seconds: flying first, then a fight, then a walk outside. The running stage is outlined and
   marked NOW. Each card says what the HUD, the lights and the bass shakers should do, or *nothing here*. A line lights up
   while the demo drives it. To repeat one stage, click **Try this stage**, at the bottom right of its card.
4. Use the demo with the game closed. Live game data arrives on the same port, so the demo stops by itself when it
   does. Click **Stop demo** to end it.

![The demo, holding the quantum jump](images/page-demo.jpg)

The demo keeps running when you go to another SimHub page, so you can tune a light or a shaker effect while it plays.
It stops by itself after 10 minutes, or when live game data arrives.

**Replay a recorded flight** — context: SC Telemetry page, Demo section, **Recorded flight**.

1. Click **Choose a flight...** and pick a `flight-<date>-<time>.jsonl.gz` file, a flight you saved with **Record** ([section 6](#6-connect-the-game-live-data)). To tune without a recording, click **Sample flight**: the demo, with one line per effect.
2. Watch the HUD, the lights and the shakers: they react as they did in the game.
3. Follow the cursor on the page. Each output has its tab, with a dot while one of its effects plays. Each effect that plays in this flight has its own line, with a bar where it plays. The others are folded under the lines.
   A pale bar, with **off** beside the name, is an effect that is switched off in SimHub.
4. The flight plays once. **Stop** pauses it, and **Play** goes on from the cursor. To play from another moment, click on a bar, or drag along it: the flight goes on from half a second before.
5. To know why an effect plays or stays silent, click on its line, or on its name among the folded ones. The panel under the list says when it plays and what the flight and SimHub each do about it, and draws the value behind it with its limit as a dashed line.
6. To feel a moment again while you tune it, click **Loop this effect**, or set your own part with **Loop start** and **Loop end**. **Stop looping** ends it.

A replay shows no contract and no quantum destination, because a recording leaves them out. A pause longer than three seconds is shortened. Like the demo, a replay stops when live game data arrives.

## 3. HUD (Dash Studio)

A ship HUD for a second screen, a tablet or a phone.

![The HUD in flight, in an RSI Constellation](images/hud-main.jpg)

**Shorter:** on the **Start here** tab, click **Install** under this profile. Then skip the import steps below.

**Import the HUD** — context: SimHub main window, **Dash Studio**, tab **Dashboards**.

1. Click **Import dashboard** and choose `SC-Telemetry-dashboard.simhubdash`.
2. Find **SC Telemetry** in the list, move the mouse over its picture and click **Start**.
3. Pick where to show it: **Windowed**, **On specific monitor**, or **On phone or tablet**.

![Import dashboard, and the Start menu](images/hud-import.jpg)

**Try it** — context: the SC Telemetry page, tab **Demo**.

1. Place the HUD window beside SimHub.
2. Click **Try this stage** on **3. High G**, **4. Quantum jump**, **5. Enemy alert**, **6. Hit taken** and **9. Ship destruction**.

**One HUD, five keys.** Your ship, its hull and its shield always stay in the centre. The two columns beside them follow your
flight by themselves: flight, landing, quantum jump, and combat for 15 seconds after a hit or a missile.

To hold one view, click or touch **FLIGHT**, **QUANTUM**, **COMBAT** or **SYSTEMS** at the bottom right. Press it again, or press
**AUTO**, to follow the flight again. Leaving the ship goes back to AUTO too. You can also put `SCTelemetry.HudNext` on a button of
your stick, in SimHub's **Controls and events**.

**On a phone, press LARGE** at the bottom left. The HUD keeps the essentials and shows them bigger. Its two keys are **AUTO** and the
view on screen, which steps to the next one. **FULL** brings everything back. Each screen keeps its own size.

**Too much G.** In a hard pull the edges darken and a banner says **BLACKOUT RISK**. In a hard push they turn red and it says
**REDOUT RISK**. It is an estimate: the game sends the G-force, not what your pilot sees. Try it with stage **3. High G**. Not yet
confirmed in the live game.

**The spaceman and the ship.** The HUD shows a spaceman, and your ship when you sit in one. The outer ring is your oxygen, the
inner ring your health, with water and food below them and your heartbeat on the right. On a spacewalk the title reads **EVA** and
the spaceman glides among stars: only a picture, since the game sends no direction. Try it with stage **10. Out of the ship**. When the oxygen runs low where you
cannot breathe, a banner says **LOW AIR**. The spaceman is confirmed in the live game, on foot and on a spacewalk; the banner is not yet.

![On foot, on a spacewalk, low air, air very low](images/hud-on-foot.jpg)

**Quantum jump.** The ring fills while the drive aligns. One white flash marks the start of the jump, then the centre
counts down to arrival.

![The quantum jump](images/hud-quantum.jpg)

**Warnings.** A triangle with an exclamation mark means a warning. A missile shows amber brackets that pulse slowly. When a side of your shield is under 25%,
its number appears on that side of the ring. A hit lights the side it came from. Below 40% hull the
whole HUD turns red, a little more with each loss. At 0% the ship explodes.

![Missile, hit, hull failing, destroyed](images/hud-warnings.jpg)

**Your ship and its colour.** The HUD draws the ship you fly, from 88 models, in its maker's colour. A ship it does not
know shows its maker's best known ship. Without a ship name, as in the demo, it stays teal.

![A Drake, an RSI, and the neutral ship](images/hud-ships.jpg)

**Lock one colour** — context: the SC Telemetry page, tab **Start here**, the **Dashboard** row of **Ready-made profiles**.

1. Open the list and pick a maker, or **Always teal**. The HUD then shows that maker's ship too.
2. To go back, pick **Automatic: follow the ship I fly**.

![The theme list](images/page-theme.jpg)

## 4. Ambient lights

The profile adds six effects on top of your ambient light. Between effects it is transparent, so
your normal light shows.

| Row in the editor | Effect | What you see |
|---|---|---|
| 1 | Hit | Solid red while the hit warning is on |
| 2 | Missile | Amber wave, one cycle per second, while a missile warning is on |
| 3 | Quantum | Teal fades in while charging, a slow teal wave while travelling, teal fades out while cooling down |
| 4 | Explosion | One white flash, a fireball that burns down to red, then dark, when you die or the hull reaches zero |
| 5 | G-force | The light darkens in a hard pull, and a deep red comes up in a hard push. Always a slow fade |
| 6 | Low air | A slow amber wave when you are out of the ship, cannot breathe the air, and have under half your oxygen. Red under a quarter |

The G-force effect is an **estimate**. The game sends the G-force, not whether your pilot is blacking out, so the light starts to
darken above 5 G and to redden below -2 G. Those limits are not yet checked against a real flight. A hit, a missile
warning or an explosion always shows over it.

The low air limits are ours too: the game sends the oxygen level, not a warning. Not yet checked with the live game.

Coming from version 0.3.1 or older? Import the profile again to get effects 5 and 6.

**Shorter:** on the **Start here** tab, click **Install** under this profile. Then skip the import steps below.

**Import the profile** — context: SimHub main window, **Ambient lights**, tab **Bluetooth/Hue/Govee lights**.

1. If the page is greyed out, click **Force enable** next to *Game is not running*.
2. Open the **Color effects** tab.
3. Click **Import profile** and choose `SC-Telemetry-ambient-warnings.ledsprofile`.
4. Pick **SC Telemetry - ambient warnings** in the **Light effects** list.
5. Under **Effects position allocation**, turn on **Use effects** for each light and set **Position** to 1.

![Where to import the light profile](images/lights-import.jpg)

**Turn a warning on or off** — context: the same page.

1. Click **Edit profile**.
2. Click the arrow on the left of an effect to open it. SimHub titles them all *Scripted content*; the first line of the script is the real name.
3. Use the green switch on the right.

From top to bottom: hit, missile, quantum, explosion, G-force, low air.

![The effects and their switches](images/lights-editor.jpg)

**Test it without the game** — context: the Ambient lights page, then the SC Telemetry page.

1. On the Ambient lights page, click **Force enable**. Without a game, SimHub keeps the lights off until you do.
2. On the SC Telemetry page, open **Demo** and click **Try this stage** on a card:
   - **4. Quantum jump**: align (6 s), travel (8 s), cool down (6 s). The card names the phase.
   - **5. Enemy alert**: the amber wave.
   - **3. High G**: the light darkens, comes back, then turns deep red.
   - **6. Hit taken**: red for 7 seconds of every 8.
   - **9. Ship destruction**: the explosion.
   - **10. Out of the ship**: the amber wave, then red, near the end of the spacewalk.
3. Click **Stop demo**.

The scripts are in `profiles/ambient-lights/src`, one commented file per effect.

## Light strip and light matrix

Two profiles for lights on an Arduino board, or on a device that SimHub supports. **Nobody has tried them on a real strip or matrix yet:** tell us how they look on yours.

- **Light strip**: the G-force, as a gauge. Zero is in the middle, G+ grows to one end and G- to the other. Teal, then amber, then red.
- **Light matrix**, 8 by 8 lights, such as a flag box: six warnings. When two come together, the most urgent shows.

**Import the light strip profile** — context: SimHub main window, **Arduino**, tab **RGB Leds**. For another device, the page where SimHub edits its lights.

1. Click **Profiles manager**, then **Import profile**.
2. Choose `SC-Telemetry-light-strip.ledsprofile`, select **SC Telemetry - light strip** and click **Load**.
3. Click **Edit profile**, open the effect and set your number of lights in two places: **LED count**, and `var lights` in the first lines of the script.
4. If G+ goes the wrong way on your strip, change `var flip = false` to `true`, on the next lines.

**Import the light matrix profile** — context: SimHub main window, **Arduino**, tab **RGB Matrix**.

1. Click **Profiles manager**, then **Import profile**.
2. Choose `SC-Telemetry-light-matrix-8x8.ledsprofile`, select **SC Telemetry - light matrix 8x8** and click **Load**.
3. Turn each warning on or off with its green switch. **Shield down** starts off.
4. To change the speed or the brightness, open an effect: both are in the first lines of its script.

| Warning | What you see | Demo stage |
|---|---|---|
| Missile warning | Amber arrowheads close in on your ship, the white point in the middle | 5. Enemy alert |
| Low air | O2 drains in its white tank, amber, then red | 10. Out of the ship |
| Hit on the hull | A red spike goes in to your ship, from the side that was hit | 6. Hit taken |
| Hull low | A white H on red, torn in two | 9. Ship destruction |
| Hit on the shield | The shield lights up in blue around your ship, on the side that was hit | 6. Hit taken |
| Shield down | A blue shield with its lightning, torn in two | 8. Low shield |

**Test them without the game** — context: the SC Telemetry page, **Demo**.

1. For the strip, click **Try this stage** on **3. High G**. For the matrix, use the stages of the table.
2. SimHub draws both on the page where you imported them, so you can see them before you own the lights.

## 5. Bass shakers (ShakeIt)

The profile holds nineteen effects in four groups: Movements, Fights feedback, Ship alerts, Quantum travel.
Ten start on, one or more for each moment that matters, all at low gain. The levels are not yet checked against live flight data.

- **On at first:** Hull hit, Shield hit, Missile warning, G-load, Boost push, Landing gear, Quantum charging, Quantum launch, Quantum arrival, Dead.
- **Off at first:** Speed rumble, Quantum cruise, Hull low pulse and Shield drop shake without a break. Hit warning repeats what another effect says. Downed lasts long. Gunfire, Stick shaker and Manoeuvre resistance wait for the game's data.

**Choose the game** — context: SimHub main window, **Home**.

SimHub plays bass shaker effects only while the game it is set to is running. The plugin adds Star Citizen to SimHub's
list of games the first time it starts, and tells SimHub that it runs while data arrives, from the game or from the demo.

1. Click **Change active game**.
2. Select **Star Citizen (SC Telemetry, unofficial)** and click **Ok**.
3. The bottom of the window says *Waiting for data*. It changes to *Running* when you start the demo or fly.

![Star Citizen as SimHub's active game, waiting for data](images/simhub-game.jpg)

SimHub remembers one profile per game: choose the game first, then load the profile.

**Shorter:** on the **Start here** tab, click **Install** under this profile. Then skip the import steps below.

**Import the profile** — context: SimHub main window, **ShakeIt Bass Shakers**, tab **Effects Profile**.

1. Turn your amplifier down: some effects are on as soon as you load the profile.
2. Click **Profiles manager**, then **Import profile**.
3. Choose `ShakeIt-SC-Telemetry-default.siprofile`.
4. Select **SC Telemetry - default** and click **Load**.

![Import profile, then Load](images/shakeit-import.jpg)

**Choose and adjust the effects** — context: the same tab.

1. Click the arrow on the left of a group to see its effects. SimHub titles them all *Custom Effect*; the real name follows.
2. Run the demo on the SC Telemetry page, then adjust the slider of each effect.
3. The green switch turns an effect on or off.

![The effects as they come: the best ones on, the others off](images/shakeit-effects.jpg)

**Find the lowest pitch you can feel** — context: SC Telemetry page, tab **Start here**, under the bass shaker profile.

Some shakers give nothing under a certain pitch: a tester felt nothing below 40 Hz. The effects then play, and you feel only some of them.

1. Turn your amplifier down. Close the game, and stop the demo.
2. Click **Find it with a test**, then **Start the test**. The pitch goes down step by step, with two buzzes at each step.
3. Click **I feel nothing** as soon as a step gives nothing.

Every bass shaker effect then moves up by the same amount, so the deepest one plays at the lowest pitch you felt. You can also choose the pitch from the list. A higher pitch is heard more: go no higher than you need.

**Gunfire**, **Stick shaker** and **Manoeuvre resistance** play in the demo only, for now: in our test flights, the game did
not send the data they need.

When the data stops, the shakers go quiet within half a second; a death or an explosion fades out first, 4 s at most.
SimHub itself still says *Running* for about ten seconds.

**No shakers? Listen on your speakers** — context: SimHub main window, **ShakeIt Bass Shakers**.

A second profile plays the same effects at a higher pitch, for ordinary speakers or headphones. It is a preview of the rhythm and the strength: a real shaker is much deeper.

1. Turn your volume down.
2. In the tab **Sound Output**, choose your speakers or your headphones.
3. Import `ShakeIt-SC-Telemetry-speakers.siprofile` the same way, select **SC Telemetry - speaker preview** and click **Load**.
4. Run the demo on the SC Telemetry page.

It also helps to find a fault: an effect you hear on the speakers but do not feel on the shakers points to the amplifier or the wiring. This profile is not made for shakers: load **SC Telemetry - default** before you go back to them.

**When your shakers fall silent** — context: SimHub main window, **ShakeIt Bass Shakers**, tab **Sound Output**.

Turn your amplifier down, then click **Test now** on the output of your shakers. What you feel tells you where to look:

| What happens | Where to look |
|---|---|
| The test shakes, our effects do not | The cable and the amplifier are fine. Look at the game chosen on SimHub's Home page, at the profile that is loaded, and at the switch and the slider of the effect |
| The test does not shake either | The amplifier is on and turned up a little, its cables hold, and the output is the sound card of your shakers, not your headphones |
| They stop after a quiet moment, and miss the first effect that follows | Some amplifiers go on standby when they hear nothing. Look for an automatic standby in the manual of yours, and switch it off |
| They stop in the middle of a flight, and the test brings them back | The sound output got stuck. Update SimHub first: its version 9.13.3 reworked this part. If it comes back with a USB sound card, follow [SimHub's USB guide](https://github.com/SHWotever/SimHub/wiki/USB-Issues-Troubleshooting): cables, ports, then the power saving of Windows |

**Motor shakers** — context: SimHub main window, **ShakeIt Motors**, tab **Effects Profile**.

Motor shakers are small vibration motors you fix to your rig or controls, driven by an Arduino board or by a device SimHub supports. The profile holds three effects. Each tells you one thing:

- **Quantum charging**: a hum that grows with the charge. Silence means the drive is ready.
- **Quantum cooldown**: a hum that fades out after the travel.
- **G-load**: silent in normal flight, from 1.5 G it grows with the force, up to 8 G.

**Where to fix them?** We suggest the two quantum effects on the throttle, and **G-load** on the stick or the seat. A single motor can play all three, and the motors of racing pedals work too.

**Shorter:** on the **Start here** tab, click **Install** under this profile. Then skip the import steps below.

1. Click **Profiles manager**, then **Import profile**.
2. Choose `ShakeIt-SC-Telemetry-motor-shakers.siprofile`, select **SC Telemetry - motor shakers** and click **Load**.
3. The three effects start on. Choose the motor each one drives: only you know how yours are wired.
4. On the Demo tab, click **Try this stage** on **3. High G** or **4. Quantum jump**, then adjust the slider. A motor that hums but does not turn needs more.

A motor needs time to start and to stop, so it is best at slow signals. The launch, the arrival, the landing gear and the hits are short knocks: they are in the bass shaker profile. These effects are not yet checked in the live game.

**You have both?** Each profile works alone, and both have **Quantum charging** and **G-load**. Feel each one in a single place: switch off its double. We would keep these two on the motors, and the knocks on the bass shakers. The choice is yours.

Keep to about three effects on one shaker or motor: more of them blur together.

## Make an effect your own

Our effects are a starting point. Your shakers, your seat and your ship are not ours, so change what does not feel right. No need to know any code for the first steps.

**Work on a copy** — context: SimHub main window, **ShakeIt Bass Shakers**, tab **Effects Profile**.

1. Click **Clone profile**. Our profile stays as it was, and you can go back to it at any time.
2. Click the arrow on the left of a group, then the arrow of an effect. Its settings open below it.
3. Change one thing at a time, and try it with the demo or a recorded flight.

![The settings of an effect: its formula on the left, its pitch on the right](images/shakeit-effect-settings.jpg)

| What you feel | What to change |
|---|---|
| Too strong, or too weak | The slider of the effect |
| You hear it more than you feel it, or the reverse | Untick **Forced Frequencies**, then change **Base effect frequency (Hz)**: lower is deeper. This effect then no longer follows your lowest pitch |
| Nothing while the value is low | **Gamma Factor**: higher lifts the weak part of the curve |
| It comes too early | **Delay (ms)**: 1000 is one second later |
| It comes too late | Its formula: see the landing gear below |

**Understand a formula.** A formula gives SimHub a strength from 0 (silent) to 100 (full), many times a second. Names in square brackets are values from the game or from this plugin. This one is full above 5 G and silent the rest of the time:

`if([SCTelemetry.vehicle.state.flight.instruments.g_meter.current] > 5, 100, 0)`

Read it as: *if* this value is above 5, *then* 100, *else* 0.

**Build your own effect** — context: the same tab, on your copy of the profile.

1. Move the mouse over the title of an effect close to your idea, and click the **Clone effect** icon.
2. Open the copy, and click **EDIT** next to the formula under **Front left**.
3. Replace the formula by the one above. To use another value, delete the name in brackets and click **Insert property**: ours start with `SCTelemetry`.
4. **Raw result** shows what the formula gives now. Click **Ok**.
5. On the Demo tab of the SC Telemetry page, click **Try this stage** on **3. High G**.

The **Build your own** tab of the SC Telemetry page lists every value, with what it can be. Keep an effect short and about one thing: a shaker that never rests tells you nothing.

**Example: the last kick of the landing gear is out of step with your ship.** The game does not send how long a gear takes, so our timing is an estimate. This formula lets you set it yourself, for lowering and for raising:

`if([SCTelemetry.vehicle.state.flight.state.gear] = 'VEHICLE_COMPONENT_DEPLOYMENT_STATE_DEPLOYING', 1, 0) * (100 * if(changed(3480, [SCTelemetry.vehicle.state.flight.state.gear]), 1, 0) - 62 * if(changed(3300, [SCTelemetry.vehicle.state.flight.state.gear]), 1, 0) + 62 * if(changed(180, [SCTelemetry.vehicle.state.flight.state.gear]), 1, 0)) + if([SCTelemetry.vehicle.state.flight.state.gear] = 'VEHICLE_COMPONENT_DEPLOYMENT_STATE_RETRACTING', 1, 0) * (100 * if(changed(4480, [SCTelemetry.vehicle.state.flight.state.gear]), 1, 0) - 62 * if(changed(4300, [SCTelemetry.vehicle.state.flight.state.gear]), 1, 0) + 62 * if(changed(180, [SCTelemetry.vehicle.state.flight.state.gear]), 1, 0))`

1. In the game, count the seconds from the start of the movement until the gear stops, once down and once up.
2. Open **Landing gear**, click **EDIT** under **Front left**, and replace the formula by this one.
3. Lowering: `3300` is when the last kick starts, in thousandths of a second. Put your own number, and the same number plus 180 in place of `3480`.
4. Raising: do the same with `4300` and `4480`.
5. Still late? Take 200 off both numbers of that direction. Too early? Add 200.

The numbers fit one ship. For another one, clone the effect and switch on the copy you need. This formula was checked in SimHub with made-up data, not yet in the game.

**Go further**, with the official SimHub documentation:

- [The settings of an effect](https://github.com/SHWotever/SimHub/wiki/ShakeIt-V3-Effects-configuration): strength, frequency and response filters.
- [First steps with formulas](https://github.com/SHWotever/SimHub/wiki/NCalc-scripting---Introduction): SimHub calls their language NCalc.
- [SimHub's own functions](https://github.com/SHWotever/SimHub/wiki/NCalc-scripting#additional-ncalc-functions), such as `changed`, used in the landing gear formula.

Proud of the result? [Share your effects](https://github.com/L0ngh0st/sc-telemetry-for-simhub/issues/new?template=share-your-effects.yml): the ones we keep can join the plugin, with your name.

## 6. Connect the game (live data)

**Start the bridge** — context: SimHub, with `SC-Telemetry-Bridge.exe` copied next to it (in the SimHub folder).

1. Open Star Citizen and turn on **Game Telemetry** (see What you need).
2. Copy the passphrase from **Game Telemetry Passphrase** in the game options.
3. Start SimHub. It starts the bridge: the window opens the first time, because it needs the passphrase.
   The bridge somewhere else? Double-click **`SC-Telemetry-Bridge.exe`**, or point the plugin to it (below).
   The first time, Windows may say **Windows protected your PC**: click **More info**, then **Run anyway**.
4. The first time only, paste the passphrase in the window and click **Save and connect**. It stays hidden.
   The bridge saves it in Windows Credential Manager. From then on it starts quietly in the tray with SimHub,
   and stops when SimHub closes.
5. Check the four lines. All teal means it works:

   | Line | Teal | Amber or red |
   |---|---|---|
   | Passphrase | Accepted by the game | Not set, or refused: paste the current one |
   | Game | Connected | Waiting for the game |
   | Telemetry | Frames per second and your ship | No data: in a menu or loading |
   | SimHub | Sending to port 61710 | Not listening: is SimHub running? |

   Amber Game: is the game running, with Game Telemetry on? Amber SimHub: is SimHub running, with the plugin?

6. Open the **Live status** tab. Its first card says **Everything works** once you are in a session. If something is missing,
   it names the problem and what to do.

The **Bridge** card on the **Live status** tab:

- **Start the bridge with SimHub** — on by default. Off, start the bridge yourself.
- **Open the bridge window** — shows the window of the running bridge, or starts it.
- **Choose where it is…** — for a bridge kept outside the SimHub folder.

SimHub stops only a bridge it started. One you started yourself keeps running when SimHub closes.

![The bridge window](images/bridge-window.png)

![The Live status tab](images/page-live-status.jpg)

**Closing the window** asks whether to stop the bridge or keep it running in the tray, next to the clock.
Tick **Remember my choice**, or change it under **Closing the window**. In the tray, click the icon to open the
window, or right-click it and choose **Stop the bridge**. **Show log** opens a live log of what the bridge does;
it never shows the passphrase.

**Record** saves your flight to `Documents\SC Telemetry recordings`, one `flight-<date>-<time>.jsonl.gz` file per
recording, until you click **Stop recording**. Replay it in SimHub, on the **Recorded flight** page of the **Demo** tab, to tune your effects without the game.
A recording leaves out your in-game name, the server you played on, your aUEC balance, crime stat, location, quantum destination,
tracked contract and the game's clock. It keeps your ship, its systems and what happened to it.

If the game refuses the passphrase (`UNAUTHENTICATED`), usually because **Regenerate** was clicked in the
options, the bridge forgets the saved one, opens its window and asks for the new one. **Change passphrase**
replaces it at any time. To remove it, run `SC-Telemetry-Bridge.exe --forget`, or delete **SC Telemetry for SimHub/game telemetry passphrase**
in Windows' **Credential Manager**, under **Windows Credentials**.

Developers can run the bridge from source instead of the `.exe`: see the `bridge` folder of the repo.

## Record a flight and replay it

Fly once, then replay the flight as often as you like, without the game. Every value moves again as it did in the game, so you can tune an effect, or test a dashboard of your own, at your desk.

**Record the flight** — context: the bridge window, while you play. To open it: SC Telemetry page, **Live status**, **Open the bridge window**.

1. Click **Record** a little before the moment you want: for a quantum jump, before the drive charges.
2. Fly, then click **Stop recording**.

**Tune one of our effects** — context: SC Telemetry page, **Demo**, **Recorded flight**, with the game closed.

1. Click **Choose a flight...** and pick your file.
2. Click the line of the effect, then **Loop this effect**.
3. Go to the effect in SimHub, for example in **ShakeIt Bass Shakers**. The flight goes on playing: move the slider, and feel the change the next time round.

**Test something you built** — context: the same page.

1. Your own effect or dashboard has no line on this page. Choose a part of the flight instead: move the cursor and click **Loop start**, then further on **Loop end**.
2. Open your dashboard or your effect in SimHub. Its values repeat with that part while you work on it.

No flight yet? **Sample flight** does the same with the demo. The contract and the quantum destination stay empty in a replay.

## 7. Use a value in your own dashboard

**Show hull ratio on a dashboard** — context: SimHub Dash Studio (menu names differ by version).

1. Open a dashboard, or create one.
2. Add a gauge or text element.
3. Bind it to the property `SCTelemetry.vehicle.state.health` (0.00 to 1.00) or `SCTelemetry.derived.hull_ratio`.
4. Save, then check the value moves while the demo or the game runs.

Use `SCTelemetry.derived.hull_low` (1 when hull is below the bridge's threshold) for a warning light.

## 8. Motion platforms

Not supported yet. The plugin drives no motion output, and no motion platform profile is included.

## Property reference

The plugin publishes 227 properties: 196 from the game and the bridge (157 numbers, 39 text), and 31 of its own.
Twelve of the numbers are values the bridge computes.
The **Build your own** tab lists them under **All the properties**, with the values each can take and what SimHub reads now.
The full list is in [PROPERTIES.md](PROPERTIES.md), one row per property, with:

- the **output** property you bind in SimHub (`SCTelemetry.<path>`),
- its **type** (number, where booleans are 1 or 0, or text),
- the **input** field in the telemetry schema it comes from.

The plugin adds a few of its own: `SCTelemetry.Connected` (1 while data arrives) and `SCTelemetry.Explosion`, which runs
once from 0 to 1 in four seconds when the pilot dies or the hull reaches zero. `SCTelemetry.Hit` runs once
from 0 to 1 in 1.2 seconds for each impact, with `SCTelemetry.HitHull` (1 when it reached the hull) and `SCTelemetry.HitSide`
(`front`, `back`, `left`, `right`, or empty when the ship does not tell). `SCTelemetry.Jump` goes from 0 to 1 in one second when a quantum
jump starts. `SCTelemetry.GStrain` estimates the pilot's sight from the G-force: up to 1 as it goes dark, down to -1 as it goes
red, 0 in normal flight. `SCTelemetry.Stance` says where you are: `seated`, `foot`, `eva` (a spacewalk), or empty when the game does
not say; `SCTelemetry.StanceChange` goes from 0 to 1 in 1.5 seconds when it changes. `SCTelemetry.Heartbeat` goes from 0 to 1 through each beat of your heart. `SCTelemetry.Theme` names the maker of your
ship (`origin`, `rsi`, `aegis`, `anvil`, `drake`, `crusader`, `misc`) or `default`, unless you lock one on the Start here tab.

Two more follow a quantum travel: `SCTelemetry.JumpCharge` goes from 0 to 1 while the drive charges, and back to 0 once it is ready. `SCTelemetry.JumpArrival` runs once from 0 to 1 in 1.2 seconds when the travel ends. After the travel, `SCTelemetry.JumpCooldown` falls from 1 to 0 over the drive's cooldown. It follows the drive as the game fills it again.

The landing gear has two: `SCTelemetry.GearKick` runs from 0 to 1 in 0.18 seconds when the gear starts to move, and again when it locks. The plugin learns how long your ship's gear takes, so from the second time the last kick comes as the gear stops, a little before the game says so. `SCTelemetry.GearMoving` is 1 in between.

The boost has one: `SCTelemetry.BoostKick` runs from 0 to 1 in 0.25 seconds when the boost starts.

Groups, for orientation:

- `SCTelemetry.header.*`: frame counter and game time.
- `SCTelemetry.vehicle.state.*`: the ship you fly (health, shields, annunciators, flight, and so on).
- `SCTelemetry.actor.*`: your character (vitals, location, contract, crime stat, and so on).
- `SCTelemetry.force_feedback.*`: gunfire and stick shaker.
- `SCTelemetry.events.*`: discrete game events in the last frame.
- `SCTelemetry.derived.*`: hull ratio, hull low, shield level, has shields, hit flags, hit damage, dead, downed.

Repeated values appear as `.count` and `.0` to `.7`, for example `SCTelemetry.vehicle.state.shields.faces.0`.

## Documentation

- Star Citizen telemetry service (SDK documentation, the source of the input fields):
  https://github.com/cig-oss/starcitizen-sdk/blob/main/docs/telemetry-service.md
- Property list: [PROPERTIES.md](PROPERTIES.md).

## Troubleshooting

| Symptom | Check |
|---|---|
| Tab missing | DLL in the SimHub folder; SimHub log line `SC Telemetry <version>: starting` |
| `listening` line missing | Port 61710 in use by another program |
| Live status says **Bridge: Not found** | Copy `SC-Telemetry-Bridge.exe` into the SimHub folder, or use **Choose where it is…** |
| The HUD says NO SIGNAL | Start the demo and stay on its page, or start the bridge |
| The HUD shows the wrong ship | Its name is not in the list yet: open an issue with the value of `SCTelemetry.vehicle.state.class_name` |
| Connected stays `no` | The first card of the **Live status** tab names the problem and what to do |
| Bridge says the passphrase was refused | Copied wrongly, or regenerated in the game. Paste the current one in the bridge window |
| Lights stay off in the demo | Click **Force enable** on the Ambient lights page |
| Shakers stay silent | **Live status › Connection › Bass shakers** says **Ready**. If not, choose the game on SimHub's Home page (section 5). Then check the effect is on, and that **Sound Output** has an active output |
| You use another Star Citizen plugin for SimHub too | Choose **Star Citizen (SC Telemetry, unofficial)** once on SimHub's Home page (section 5). SimHub then keeps it, because it goes back to the Star Citizen entry you used last. With the other entry, this plugin's shaker and light profiles do not load |
| Star Citizen is not in SimHub's list of games | Look for `could not add Star Citizen` in the SimHub log. To add it by hand, copy `StarCitizen.simdef` and `StarCitizen.png` from the zip to `%LOCALAPPDATA%\SimHub\ExternalSims\Definitions\StarCitizen` |
| Star Citizen is chosen but SimHub never says *Running* | Another program may use port 61711 |
| Values stay at 0 | You are not in a vehicle (vehicle fields are only sent in a ship) |
