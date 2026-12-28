# Device effects: what sim racing hardware can say about a ship

A study, 2026-12-28. The question: SimHub players own flag boxes, light strips, wheels and button boxes made for racing. Which effects can we
hand them, ready to bind, **whatever the device**? We design no panel and no hardware.

Read from SimHub 9.13.15 as installed: its device files, its effect types and its list of game fields. **No effect below is built, and none was
tried on a device.** Rows marked *not checked* are guesses from names.

## The answer in short

1. **Ship a shelf of effects, not a panel.** Two files to import, one for lights in a row and one for 8x8 matrices. Each holds the same named effects,
   in groups. The player loads the whole file, or copies single effects into the profile of their own device.
2. **Try to speak SimHub's own racing language too.** SimHub lets a game say "yellow flag", "DRS open" or "pit limiter on". We send it speed only. If we fill
   a few more, the profiles that players already have may react to Star Citizen **with nothing to import**.
3. **The race flag becomes the alert level.** Red: act now. Yellow: look soon. That is the aviation rule for warning lights as well.

## What the racing devices already do

161 device files in SimHub hold light effects. How many of them use each effect:

| Racing effect | Files | What it says to a driver | Its twin in a ship |
|---|---|---|---|
| Yellow flag | 109 | Danger ahead, be careful | Caution |
| Car on the left, car on the right | 105 | Something is close on that side | Hit from that side (`HitSide`) |
| Pit limiter animation | 104 | You are in slow, careful mode | Landing gear down |
| Engine speed, as a bar | 87 and 72 (two kinds) | How close to the limit | G-force before a blackout |
| Blue flag | 62 | Somebody faster arrives | None that is honest |
| ABS active | 47 | A system is helping you now | None found in our recordings |
| DRS available, DRS open | 42 | Extra speed is ready, is in use | Boost ready, boost in use |
| Green flag | 34 | Go | Quantum drive ready |
| Low fuel | 24 | Plan your stop | Low fuel, hydrogen or quantum |
| Black flag | 20 | You are out | Ship destroyed |

The lesson is not the colours. It is that each effect answers one question the driver has without looking: *am I safe, how close to the limit, what
is ready, from which side*. A pilot has the same four.

## Three ways to reach a device

| Way | What the player does | Reaches | Limit |
|---|---|---|---|
| **A. The shelf** | Imports one file, or copies one effect | Any device whose lights SimHub can edit | They set the position and the number of lights |
| **B. SimHub's own fields** | Nothing | Every profile already made for racing | We can only say what racing has a word for |
| **C. A profile for each device** | Picks their model | That model only | Too many models. This is the custom panel we do not want |

**A and B, never C.** They do not depend on each other.

### A. How one effect fits a device of unknown size

- **Lights in a row, matrices and ambient lights use the same file type**, `.ledsprofile`. The effects inside are not the same: a matrix effect has a width and a
  height. So the shelf is two files.
- Both editors have **Copy effect** and **Paste**: one effect can go from our file into the player's own profile. Copying between two *devices* is not checked.
- **An effect that is one colour fits any number of lights.** Only a bar needs to know how many. So most of the shelf is single colours, and only four effects are bars.
- SimHub's matrix sizes are 8x8, 5x7, 5x4 and 4x4. Flag boxes are 8x8 as a rule: start there. Pictures do not shrink to 4x4; plain colours do.
- Each effect is a group with our condition on it, and a name the player reads. Same names, same order as on the ambient lights and the shakers.

### B. What SimHub's own fields could carry

SimHub's game definition offers about 190 fields. These fit without lying:

| SimHub field | From the game | Fit |
|---|---|---|
| `FlagRed` | Missile warning, or hull low | Good: act now |
| `FlagYellow` | A lamp of the ship at MINOR or MAJOR, or low air | Good: look soon |
| `DrsAvailable`, `DrsEnabled` | Boost in reserve, boost engaged | Good |
| `Fuel`, `MaxFuel` | Hydrogen fuel, out of 1 | Exact |
| `HeadlightsActive` | `lights_enabled` | Exact |
| `EngineStarted` | `power.engines` | Exact. 66 device files show some effects only while the car is started |
| `VehicleName`, `VehicleId` | The ship's name and class | Exact. May give players one profile per ship |
| `FlightIsOnGround` | `is_landed` | Exact. SimHub has a touchdown effect for shakers |
| `PitLimiterOn` | Landing gear down | A stretch, but the same idea: slow and careful |
| `EngineRpm`, `EngineMaxRpm` | G-force up to 8 G | A stretch: the bar fits, the word is wrong everywhere it is written |

**Leave out:**
- **The ship's own speed limiter as the pit limiter.** The name fits, but it was on in all 1159 frames of our recorded flight: the animation would never stop.
- **Blue flag.** A racing driver reads "let them pass". No moment in a ship means that.
- **Car on the left or right.** SimHub's definition has no such field, so a hit from the side needs way A.

**The risk of B:** these fields also feed the racing shaker effects. Engine speed is the worst: it can start an engine vibration the player never asked for. So no engine speed at first,
and one switch in the plugin to turn the whole of B off. Whether SimHub passes each field on to its light effects is not checked: that is the first thing to try.

## The shelf

Rank is the order to build in. *Seen* says how far the game's own data is proven: **flight** in our recordings, **author** seen on the HUD in the live game, **demo** only sample data so far.

| Rank | Effect | Question it answers | Lights in a row | Matrix | Seen |
|---|---|---|---|---|---|
| 1 | Alert level | Am I safe? | All red, or all amber | The picture of the cause | demo |
| 2 | Missile warning | Am I safe? | Red, soft wave | Red frame, missile inside | demo |
| 3 | Hit, and its side | From where? | Red on that end | Red edge | demo |
| 4 | Quantum charge, travel, cooldown | What is ready? | Bar, then flow, then fade | Chevrons, then rays | author, on the HUD |
| 5 | G-force | How close to the limit? | Bar from 2 to 8 G, teal to red | Bar | flight, up to 6 G |
| 6 | Boost | What is ready? | Bar of the reserve, bright while engaged | Bar | flight |
| 7 | Landing gear | Am I set up? | Amber while it moves, teal when down | Gear | author, landing on the HUD |
| 8 | Shield | How much is left? | Bar | Shield, crossed out at zero | demo |
| 9 | Hull low | Am I safe? | Red, steady | Red frame, broken ship inside | demo |
| 10 | Low air | Am I safe? | Amber, then red | O2, with the red frame once red | demo |
| 11 | Ship lamps, ten of them | Which system? | One light each | The lamp panel (sketch B) | flight: only NOMINAL and OFF |
| 12 | Fuel, hydrogen and quantum | Plan ahead | Bar, amber under a limit | Bar | flight, never low |
| 13 | Mode, NAV or SCM | What am I in? | A colour at one light | N or S | flight: SCM only |
| 14 | Ship destroyed | It is over | One red flash, then dark | The same | demo |

Buttons of a wheel or a box can take ranks 6, 7 and 13 as one light under the button that does it: boost, gear, mode.

## The warning panel, on an 8x8 matrix

![Eight warning pictures and one lamp panel](device-effects-sketches.svg)

Two ways to use the same 64 lights. Both can ship, as two groups with their own switch.

- **A, one picture at a time.** The most urgent wins: missile, hull low, low air, hit, shield down, then quantum and gear. Read at a glance, in the corner of the eye. It hides the second problem.
- **B, all ten lamps.** The game sends ten lamps, each with a level: normal, off, minor, major. Each keeps its place, so the place becomes the word. It shows everything, and has to be learned.

**We suggest A as the one switched on**, because that is what a flag box is: one message, far from the eyes.

**A picture of a missile is not a warning yet.** So the frame carries the alarm and the picture only says why: a red frame round the edge means act now, whatever is inside.
Amber and teal pictures have no frame. The frame is also what is left to see from the corner of the eye.

Rules we already have, and that hold here:
- **Red, amber, teal**, and a shape with it. Aviation law says the same: red for a warning, amber or yellow for a caution, never red for anything else, and the more urgent first
  ([14 CFR 25.1322](https://www.law.cornell.edu/cfr/text/14/25.1322)).
- **Soft waves, never a hard blink.** Racing lights mostly switch every quarter of a second, some twenty times a second; we do not copy that.
- **Dark when all is well.** A light that is always on is not a warning.
- **OFF is not a fault.** In our recording the cooler lamp reads OFF for the whole flight while the coolers are powered. Only MINOR and MAJOR may light the panel.

## Other SimHub categories

| Category | Worth it? | Why |
|---|---|---|
| Stream Deck buttons | Later | SimHub ships 25 or so for cars (`.shsdb` files). Boost, gear, mode and quantum would suit. The buttons show; they cannot press anything in the game for us |
| Wind | Later | Speed works today, since we send it. In space there is no wind: tie it to `atmospheric_density`, in one `.shwindprofile` |
| Belt tensioner | No, for now | It pulls on a person. Same gate as motion platforms ([#10](../../../../issues/10)) |
| Shakers and motors | Done | Already shipped |
| Small screens | Partly | SimHub has a separate file type for wide light panels (`.pixelprofile`) |

## What to do, in order

1. **Test way B with three fields**: `FlagRed`, `FlagYellow`, `DrsEnabled`. With the demo running, see whether a stock flag profile reacts in SimHub's own preview, with no device plugged in.
   Changing the definition changes its signatures (`tools/simdef_signatures.ps1`), and may add the game a second time in SimHub's list: look for that.
2. **Build the shelf with ranks 1 to 4**, for a row of lights and for 8x8, and look at both in the preview.
3. **Ask players with a flag box or a light strip** to try it before adding ranks 5 to 14.
4. Record a missile, a hit and a quantum jump ([#1](../../../../issues/1)): ranks 1, 2 and 3 rest on data we have only simulated.

## To decide

- Matrix: one picture, ten lamps, or both?
- Way B: on by default, or a switch the player turns on?
- G-force as the engine speed bar: clever, or misleading?

## How this was read

The counts come from the 193 device files in SimHub's `DevicesDefaults` folder: a file counts once for each effect type it holds, active or not. The effect types and field names come from
the names inside `SimHub.Plugins.dll`; no code of SimHub was copied. The guide of one maker of flag box profiles
([DNR](https://www.trackthirtytwo.com/downloads/instructions/DNR_Matrix_Flag_Box_LED_Instructions.pdf)) shows the player's side: import one file, load it, turn the picture the right way up,
and give the left and right box their own number. SimHub's wiki explains the [light editor](https://github.com/SHWotever/SimHub/wiki/LED-Editor-guide) and the
[matrices](https://github.com/SHWotever/SimHub/wiki/Arduino-RGB-Matrix). A search found no SimHub light profile for a spaceship or a cockpit warning panel.
