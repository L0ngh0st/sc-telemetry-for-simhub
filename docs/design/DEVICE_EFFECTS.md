# Device effects: what sim racing hardware can say about a ship

A study, 2026-12-28. The question: SimHub players own flag boxes, light strips, wheels and button boxes made for racing. Which effects can we
hand them, ready to bind, **whatever the device**? We design no panel and no hardware.

Read from SimHub 9.13.15 as installed: its device files, its effect types and its list of game fields. **Built so far: the G-force gauge
(`profiles/light-strip`) and the matrix warnings (`profiles/light-matrix`). None was tried on a device.** Rows marked *not checked* are guesses from names.

## The answer in short

**Every effect is on the shelf, and the player chooses. The device ranks them.** Racing has already taught players what each device is for: we keep that meaning.

| Device | In racing | Here |
|---|---|---|
| **LED matrix** | Flag | **Warning**: act now |
| **Light strip** | Engine speed | **Gauge**: how far along, how close to the limit |
| **Button light** | Pit limiter, DRS, ignition | **State**: on, off, ready |
| **Screen, Stream Deck** | Lap, fuel, tyres | **Detail**: which one, how much |

1. **Ship a shelf of effects, not a panel.** Two files to import, one for lights in a row and one for 8x8 matrices. Both hold the same named effects.
   The player loads the whole file, or copies single effects into the profile of their own device.
2. **Try to speak SimHub's own racing language too.** SimHub lets a game say "yellow flag", "DRS open" or "pit limiter on". We send it speed only. If we fill
   a few more, the profiles that players already have may react to Star Citizen **with nothing to import**.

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
| Green flag | 34 | Go | Quantum drive ready, though that is information, not an order |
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
- **An effect that is one colour fits any number of lights.** Only a bar needs to know how many. So most of the shelf is single colours; G-force, shield, boost, fuel and quantum charge are bars.
- SimHub's matrix sizes are 8x8, 5x7, 5x4 and 4x4. Flag boxes are 8x8 as a rule: start there. Pictures do not shrink to 4x4; plain colours do.
- **Bigger than 8x8 is not a matrix for SimHub.** Its matrix effects stop at 8x8, and up to four separate 8x8 contents can go to four boards. Larger panels are another device, the *pixel display*, whose maker declares the rows and columns
  (the only one shipped is 25x6), with its own file, `.pixelprofile`. Our file does not load there. Its blocks can hold a drawing and a show rule, so the pictures could be redrawn for it: *not checked*. We found no source saying that SimHub drives a common
  32x32 or 64x64 panel (HUB75) by itself. The drawings would grow cleanly: one light becomes 4x4 on a 32x32 panel, 8x8 on a 64x64.
- Each effect is a group with our condition on it, and a name the player reads. Same names, same order as on the ambient lights and the shakers.

### B. What SimHub's own fields could carry

SimHub's game definition offers about 190 fields. These fit without lying:

| SimHub field | From the game | Fit |
|---|---|---|
| `FlagRed` | Hull low, or air at critical | Good: no time left |
| `FlagYellow` | Missile warning, low air, or a lamp of the ship at MINOR or MAJOR | Good: danger ahead, as on a track |
| `DrsAvailable`, `DrsEnabled` | Boost in reserve, boost engaged | Good |
| `Fuel`, `MaxFuel` | Hydrogen fuel, out of 1 | Exact |
| `HeadlightsActive` | `lights_enabled` | Exact |
| `EngineStarted` | `power.engines` | Exact. 66 device files show some effects only while the car is started |
| `VehicleName`, `VehicleId` | The ship's name and class | Exact. May give players one profile per ship |
| `FlightIsOnGround` | `is_landed` | Exact. SimHub has a touchdown effect for shakers |
| `PitLimiterOn` | Landing gear down | A stretch, but the same idea: slow and careful |
| `EngineRpm`, `EngineMaxRpm` | G-force up to 8 G | The same idea, so stock engine speed bars would show G. But the word is wrong everywhere it is written |

**Leave out:**
- **The ship's own speed limiter as the pit limiter.** The name fits, but it was on in all 1159 frames of our recorded flight: the animation would never stop.
- **Blue flag.** A racing driver reads "let them pass". No moment in a ship means that.
- **Car on the left or right.** SimHub's definition has no such field, so a hit from the side needs way A.

**The risk of B:** these fields also feed the racing shaker effects. Engine speed is the worst: it can start an engine vibration the player never asked for. So no engine speed at first,
and one switch in the plugin to turn the whole of B off. Whether SimHub passes each field on to its light effects is not checked: that is the first thing to try.

## The shelf

One list of effects. The number is the place of the effect on that device: 1 comes first, and a dash means it says little there. The order is advice, not a limit.
*Seen* says how far the game's own data is proven: **flight** in our recordings, **author** seen on the HUD in the live game, **demo** only sample data so far.

| Effect | What the player does | Matrix | Strip | Button light | Seen |
|---|---|---|---|---|---|
| Missile warning | Evade | **1** | 6 | - | demo |
| Low air | Get to air | **2** | **3** | - | demo |
| Hit, and its side | Turn, or get away from that side | **3** | 7 | - | demo |
| Hull low | Leave the fight | **4** | 8 | - | demo |
| G-force | Ease off | 6 | **1** | - | flight, up to 6 G |
| Shield | Watch it | 5 | 4 | - | flight, always full |
| Boost | Use it, or save it | - | 5 | **2** | flight |
| Quantum charge, travel, cooldown | Wait, then go | - | **2** | **3** | author, on the HUD |
| Fuel, hydrogen and quantum | Plan ahead | - | 9 | - | flight, never low |
| Landing gear | Check it | - | - | **1** | author, on the HUD |
| Mode, NAV or SCM | Check it | - | - | **4** | flight, SCM only |
| Ship lamps, ten of them | Look at that system | 7 | 10 | **5** | flight, only NOMINAL and OFF |

**How the ranking was made.** For the matrix, two questions: does it cost something to ignore it for a few seconds, and could it come while the player is not looking? Missile, air, hit and hull
answer yes to both. Quantum and the landing gear answer no: they are passive information, the player started them, and the HUD shows them. So they are not on the matrix at all. For the strip: is it an amount that moves, with a start and an end? For a button: is it something the player switches?

**With our HUD**, the strip and the buttons mostly repeat it: they are for players without the HUD, or who want more. The matrix is worth having anyway. In a fight the eyes are on the enemy:
the matrix says that something is wrong, the HUD says what and how much.

## LED matrix: a flag is a warning

![Sketches of the matrix signals](device-effects-sketches.svg)

SimHub's own flags are strong because they fill the matrix, use one colour and one simple shape, and move. A drawing of a missile does none of that: it has to be read. So:

- **Fill the matrix, one idea at a time, and let the movement tell the meaning.** Arrowheads close in, a spike goes in, the hull is torn in two. For the air, O2 drains in its tank. Two red signals must never share the same movement.
- **A second colour must say something more, and two is the most.** White is the thing, the alarm colour is what happens to it: a white point (you) and amber arrowheads, a white tank and its air.
  White is often the brightest on real lights, so keep it dimmer than the alarm.
- **Blue is the shield**, as in most games: a blue shield with an amber lightning, whole then torn in two, and a hit in blue when the shield takes it, in red when it reaches the hull (`HitHull`). So the colour says what was struck: blue is holding, red is damage.
  It is a deep blue (`#2F6BFF`), so that nobody takes it for our teal.
- **Hull low is a white H on a full red field**: whole, then torn in two, with ragged edges. A thin crack opens between the two without a stop, only to make the change soft; shield down does the same.
  A longer tear, with stops and sliding halves, was too complex to read at a glance.
- **A sign to name it, a movement to say what happens.** The H names the hull, the lightning names the shield, O2 names the air. Then the thing tears, or drains. A draft without the lightning lost the name: only the tearing was left.
- **A white point of 2x2 lights is the ship**, for the missile and for the hits. What happens is drawn around it, at its scale.
- **A hit has the shape of what stops it, or not.** On the shield, its arc lights up on the struck side and pushes outwards, like the ring of the HUD. On the hull there is no arc any more: a red spike, its tip as wide as the ship, goes in and reaches it.
  Each takes three steps, and the missile too: with two, one sees a start and an end, not the way between them.
  One curve goes out, one point comes in, so they can be told apart without the colours. A first draft only lit the struck edge: it had a colour and a side, but no shape.
- **The missile is the HUD's own warning:** four amber arrowheads come from the corners and close in on the ship, because the game does not say where the missile is. Rings came first: another language, and too close to a hit with no known side.
- **Amber is danger coming, red is damage or no time left, teal informs.** An amber missile can still be avoided; the red spike says that it hit. The HUD and the ambient lights already show it in amber. Aviation law is stricter: it would make
  a missile red, since the pilot must act at once. We chose one language across our devices. The law also asks that amber and red stay rare elsewhere, and puts the more urgent first
  ([14 CFR 25.1322](https://www.law.cornell.edu/cfr/text/14/25.1322)).
- **The most urgent wins:** missile, low air, hit on the hull, hull low, hit on the shield, shield down. Low air never meets the ship's own warnings: it is for a player out of the ship. So each keeps one place, whatever its level. A hit lasts about a second, then gives the place back.
- **Dark when all is well.** A light that is always on is not a warning.
- **A blinking warning stays readable when its light is off**, as on the warning panel of an aircraft, where the word can be read on an unlit lamp. So a sign goes from bright to dim, never to nothing.
  An animated sign can be read at every step too.
- **Slow waves, never a hard blink.** Racing lights mostly switch every quarter of a second, some twenty times a second; we do not copy that.
- **It works out of the ship too.** Low air matters most on foot and on a spacewalk.

**The side of a hit** comes from the shield face that lost the most. A ship with four faces gives front, back, left or right; with two, front or back. With one, or with the shield already down, there is no side, so
the arc or the spike comes from all four sides at once. Above and below cannot be told apart. On a strip, left and right use the two ends; front and back light the whole row.

**The ten ship lamps** can fill a matrix, each at its own place, but then it has to be read and learned: last here, better on buttons. OFF is not a fault: in our recording the cooler lamp reads OFF for the whole
flight while the coolers are powered. Only MINOR and MAJOR may light it.

## Light strip: a gauge

![Sketches of the light bar](device-effects-bar.svg)

The matrix shouts, the strip shows how close and how far along. Two uses fit it best, and they share one bar.

**G-force is the engine speed of a ship.** In a car the bar tracks what the driver pushes up to a limit, and warns just before it. A pilot does the same with G: pull harder, get closer to the blackout.
Engine speed is the most common bar in SimHub's device files, so players already know how to read this one.

**Stand the bar up, and it is the G curve of our HUD**, at one moment: zero in the middle, up for G+, down for G-.

- It lights from the middle towards the top in a pull, towards the bottom in a push.
- **A little G, either way, is fine:** teal, and only a few lights. Normal flight never alarms.
- Each half is full at its own limit, because a pilot stands less of G-: 8 G up, 4 G down. Teal for the first half of the way, then amber, then red.
  Amber starts above 4 G up and 2 G down, about where the plugin starts to change the pilot's sight.
- On a strip lying flat it works the same: right is up, left is down.
- An even number of lights splits in two; with an odd number, the middle one stays off. Six lights or fewer are too short for a red one.

These limits are guesses. Our recorded flight went up to 6 G and never below zero: **whether the game sends G- at all is not known**. If it does not, the lower half stays dark.

An earlier drawing lit the bar from both ends, like some shift lights. The author could not read it: it said how much, but not which way, and it did not match the HUD.

**The whole quantum jump on the same bar**, without a word to read:

| Moment | The bar | Value |
|---|---|---|
| Spooling | Fills, teal | `JumpCharge`, 0 to 1. Exists |
| Travel | Empties until arrival, white | **New value needed.** The game sends `eta_seconds`, the seconds left, and a bar needs a share of the trip: time travelled / (time travelled + `eta_seconds`) |
| Cooldown | Fills again, dim teal. Full means ready | 1 - `JumpCooldown`. Exists; the length of the first cooldown is a guess |

Fill, empty, fill: the direction tells the phase, the colour confirms it. The jump fills from one end and G from the middle, so they
cannot be taken for each other. During a jump the jump has the bar, until G reaches amber: then G takes it.

## Low air: a tank that drains

The same steps as G-force, but a tank empties, so the picture empties too. Plenty of air shows nothing.

| Air left | Matrix | Strip |
|---|---|---|
| More than half | Dark | Dark |
| Half to a quarter | A white U-shaped tank, and the letters **O2** inside it in amber. They are the air: they go dim from the top down | What is left, in amber |
| Under a quarter | The same tank in red | What is left, in red |
| Under an eighth | The tank stays, and the whole **O2** blinks in red. Between two blinks only its last line is bright; the rest is dim, never gone | What is left blinks, in red |

The first two limits are those of our ambient lights and HUD, and they fall where G turns amber and red: half way, and three quarters of the way to the limit. The eighth is new: the first level that leaves room for the letters.
All are guesses. The blink is a soft wave of 0.8 seconds, a little faster than our other warnings: at one second, the matrix felt slow to the author.
Taste differs, so each matrix effect has its own `speed`.

Two drafts were wrong. One lit the whole matrix as the air went: more light for less air, so it said the opposite of what happened. The other kept emptying the tank again and again, which hid how much was left.

The white U is the tank and O2 is the air in it, and both are there from the first warning. A draft showed O2 only at the end: until then, the tank could have been fuel.
The level is told by bright against dim, so the dim part must be checked on real lights.

The tank is white so that only the air carries the alarm colour. White is no alarm level, so it can hold the picture.

On the strip there is no G to show out of the ship, so the two never meet. Dark in the seat, in air one can breathe, and when the game sends no oxygen.

## Other gauges

Shield, boost and fuel are gauges as well, for a player with more lights: each needs its own part of the strip, or its own strip.

## Other SimHub categories

| Category | Worth it? | Why |
|---|---|---|
| Stream Deck buttons | Later | SimHub ships 25 or so for cars (`.shsdb` files). Boost, gear, mode and quantum would suit. The buttons show; they cannot press anything in the game for us |
| Wind | Later | Speed works today, since we send it. In space there is no wind: tie it to `atmospheric_density`, in one `.shwindprofile` |
| Belt tensioner | No, for now | It pulls on a person. Same gate as motion platforms ([#10](../../../../issues/10)) |
| Shakers and motors | Done | Already shipped |
| Small screens | Partly | SimHub has a separate file type for wide light panels (`.pixelprofile`) |

## What to do, in order

1. **Test SimHub's own fields with three of them**: `FlagRed`, `FlagYellow`, `DrsEnabled`. With the demo running, see whether a stock flag profile reacts in SimHub's own preview, with no device plugged in.
   Changing the definition changes its signatures (`tools/simdef_signatures.ps1`), and may add the game a second time in SimHub's list: look for that.
2. **The matrix file is built.** Next, import it in SimHub and look at it there.
3. **Finish the strip file**: G-force is built. Then the quantum jump, after adding the travel value to the plugin.
4. **Ask players with a flag box or a light strip** to try them, before adding the rest. Colours and brightness can only be judged on real lights.
5. Record a missile, a hit and a short spacewalk ([#1](../../../../issues/1)): the first four of the matrix rest on data we have only simulated, and the limits for low air and hull low are guesses.

## To decide

- SimHub's own fields: on by default, or a switch the player turns on?

## How this was read

The counts come from the 193 device files in SimHub's `DevicesDefaults` folder: a file counts once for each effect type it holds, active or not. The effect types and field names come from
the names inside `SimHub.Plugins.dll`; no code of SimHub was copied. The guide of one maker of flag box profiles
([DNR](https://www.trackthirtytwo.com/downloads/instructions/DNR_Matrix_Flag_Box_LED_Instructions.pdf)) shows the player's side: import one file, load it, turn the picture the right way up,
and give the left and right box their own number. SimHub's wiki explains the [light editor](https://github.com/SHWotever/SimHub/wiki/LED-Editor-guide) and the
[matrices](https://github.com/SHWotever/SimHub/wiki/Arduino-RGB-Matrix). A search found no SimHub light profile for a spaceship or a cockpit warning panel.
