# Haptics: what to say, and on which device

How to decide on an effect the player feels. How to build one is in [SimHub profiles](simhub-profiles.md#shakeit). Studied 2026-12-28,
from how sim racing wheels and pedals give feedback.

## One device, one job

SimHub gives each device its own profile, and so do we: players import what they own. Do not send the same effect everywhere. Ask
which device says it best.

| Device | Best at | Ours to say there |
|---|---|---|
| HUD | Exact figures, words | How much, how far, what is wrong |
| Ambient lights | A state, seen without looking | Danger, quantum, G |
| Bass shakers, seat or desk | The body of the ship | Launch, landing gear, impacts, heavy G |
| Pedal motors | The control under that foot | Throttle: engine and drive. Brake: slowing down, limits |

A wheel or a stick with real force feedback pushes in a direction. Shakers and motors cannot: they have strength and rhythm, and
shakers have pitch. Take the idea from the wheel, not the force.

## One language, the player's choice

A signal means the same on every device: "ready", "gone", "locked" and "danger" come at the same moment, from the same property, on the
HUD, the lights, the shakers and the pedals. So the timing lives in the plugin, never in one profile alone.

The player decides the rest: which profiles to import, which effects to switch on, how strong, and on which output. Everything ships off
and low, one switch per effect, and no profile needs another one to make sense.

Some players have shakers, some have motors, some have both. So the two profiles carry the same main effects, and each works alone.
Both are ways to make vibration: a shaker from sound, so pitch and strength move apart; a motor from a spinning weight, so they rise
together, and later. The signal is the same in both profiles, only its shape is adapted.
Who has both switches off the doubles; the tutorial suggests a split, it does not impose one.

## Rules

1. **Feedback, not noise.** One effect tells one thing the player can name. Nothing to tell: silent.
2. **Tell of the limit before it comes.** A steering wheel grows heavier, then stops growing and goes light while the tyres still have
   some grip left ([Moza](https://mozaracing.com/blogs/blog/self-aligning-torque-explained-how-force-feedback-tells-you-the-grip-limit)).
   The change is the message. A constant level says nothing.
3. **Keep room at the top.** A signal that reaches full too early goes flat, and hides what comes after: racers call it clipping
   (same source). Full strength belongs to the real maximum.
4. **Three effects on one shaker or motor at most,** short ones like a gear change not counted. This is
   [SimHub's own advice](https://github.com/SHWotever/SimHub/wiki/ShakeIt-V3-Effects-configuration).
5. **Tell effects apart by rhythm first.** With three rhythms people recognised over 90%; with strength, about three levels hold
   ([Brown, Brewster and Purchase](https://core.ac.uk/download/1393758.pdf), [a later study](https://core.ac.uk/download/1393792.pdf);
   both read through a search summary only, the papers would not open, and measured on the skin with small devices, not on pedals).
6. **A motor is slow, and has one knob.** Its strength and its pitch rise together
   ([Precision Microdrives, AB-004](https://www.precisionmicrodrives.com/?p=319)), and its weight takes time to start
   and to stop ([the same maker](https://www.precisionmicrodrives.com/ab-013)). Prefer pulses and full kicks to fine levels.

## What this says about our effects

| Effect | Against the rules | State |
|---|---|---|
| Launch, arrival, landing gear | Follow them: short, each with its own shape | Not felt on real hardware yet |
| Landing gear kick on a motor, 0.25 s | May be too short for a motor to spin up (rule 6) | Try it on real pedals |
| Quantum charging on a motor | Grows by strength alone, of which about three levels are felt (rules 5, 6). Taps coming closer together would say it better | Open |
| G-load, full at 5 G | Flat from 5 G up, though a recorded flight reached 6 and sight goes at about 8 by our estimate (rule 3) | Open: full at 8 G instead |
| Hull hit and Shield hit | Same shape, so hard to tell apart (rule 5) | Open: one knock for the shield, two for the hull |
