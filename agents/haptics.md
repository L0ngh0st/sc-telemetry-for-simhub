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
| Motor shakers, small vibration motors on the rig or the controls | Slow signals that rise and fall | Quantum charging and cooldown, G-force |

**Every effect stays available, and the device ranks them.** Keep the meaning racing gave a device: a light matrix is a flag, so it warns; a light strip is a gauge; a button light
shows a state. The first drafts put information on the matrix, and the author corrected it. The G-force gauge and the matrix warnings are built, the rest is not: see the study, [device effects](../docs/design/DEVICE_EFFECTS.md).

## The why shapes the how

For any new device, in this order. Each answer decides the next one; a drawing or a script made first is redone.

1. **Why does this device exist?** What racing taught players to expect from it, and when they look at it or feel it.
2. **What must the player do?** Act now, watch a limit, know a state, or read a detail. Information that asks for nothing, and that the HUD already shows, does not go on a warning device.
3. **Which effects belong here?** The right effect in the right place: strong on one device, last or absent on another.
4. **Do we already say it somewhere?** Look at the HUD and the other profiles first, and take their shape, colour and moment. The matrix missile was drawn twice before it took the arrowheads the HUD already had.
5. **Then the shape:** a sign says what it is, a movement says what happens to it, a colour says how bad or what was struck. Amber is danger coming, red is damage or no time left, blue is the shield, white is the ship or its equipment.
6. **Then the time:** enough steps to follow the way, soft changes, readable at its dimmest. Judge it moving, never from a still picture.

If one of them cannot be answered, the effect is not ready to be built. The matrix shows the whole path, with its wrong turns: [device effects](../docs/design/DEVICE_EFFECTS.md#led-matrix-a-flag-is-a-warning).

A wheel or a stick with real force feedback pushes in a direction. Shakers and motors cannot: they have strength and rhythm, and
shakers have pitch. Take the idea from the wheel, not the force.

## One language, the player's choice

A signal means the same on every device: "ready", "gone", "locked" and "danger" come at the same moment, from the same property, on the
HUD, the lights, the bass shakers and the motor shakers. So the timing lives in the plugin, never in one profile alone.

The player decides the rest: which profiles to import, which effects to switch on, how strong, and on which output. The best effects ship on, one good feedback
for each case, all at low gain: nothing plays until the player sets up an output, so "all off" only made a new player hunt for switches (the author, 2026-12-29).
Off: what shakes without a break, repeats another effect, or needs data the game does not send. One switch per effect, and no profile needs another one to make sense.

Some players have shakers, some have motors, some have both. So each profile works alone, and holds what suits its
device best: that choice is our advice. They overlap on quantum charging and G-load.
Both are ways to make vibration: a shaker from sound, so pitch and strength move apart; a motor from a spinning weight, so they rise
together, and later. The signal is the same in both profiles, only its shape is adapted.
Who has both switches off the doubles; the tutorial suggests a split, it does not impose one.

**Speak of the flight rig, and leave the place to the player.** Sim racing puts its motors on the brake and the throttle pedals. A flight player
has a stick, a throttle and a seat, and no fixed spot for a motor. So a profile or an effect is named after what it says, never after where it
sits; the tutorial suggests a place. The motor profile was first called "pedal motors", its effects "brake" and "throttle": the author corrected it.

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
   and to stop ([the same maker](https://www.precisionmicrodrives.com/ab-013)). Give it what rises and falls slowly, and leave
   short knocks to the shakers.

## What this says about our effects

| Effect | Against the rules | State |
|---|---|---|
| Boost push | Followed the game's value, which takes half a second to rise: the G-load again, and nothing sharp (rules 1 and 5) | A kick from the plugin, then a soft push. It says "boost is on", so it ships on. Not felt yet |
| Quantum cruise | Constant, so it says little (rule 2) | Asked for by a tester, against the silence between launch and arrival. Ships off |
| Launch, arrival, landing gear | Follow them: short, each with its own shape | Felt by a tester on bass shakers (2026-12-29): the launch is good. The arrival was a slow push, now a kick; the gear rumble was too low to feel, now 40 Hz. The new settings are not felt yet |
| Motor shakers | Had the launch, the arrival, the landing gear and the hits: short knocks, a poor fit for a motor (rule 6) | Done: only G-load, quantum charging and cooldown |
| G-load | Was full at 5 G, flat above, though a recorded flight reached 6 (rule 3) | Done: from 1.5 to 8 G. It began at 2 until a tester found the ship less alive. From a standstill, 20% throttle showed about 8 G on their Zeus Mk II, a rumble far too strong: under 150 m/s it is now softer, down to 30% at a standstill. Not felt yet |
| Hull hit and Shield hit | Had the same shape, so hard to tell apart (rule 5) | Done: one dry knock for the shield; for the hull, a knock dying into a low rumble within a second, scrap leaving the ship |

## How much G to expect

Looked up 2026-12-28. No official figure says when the pilot blacks out, and a [guide from October
2026](https://theimpound.com/blogs/guides/star-citizen-flight-suits-and-g-force-what-to-wear-in-the-cockpit) says it changes with what
the pilot wears. So 8 G stays our estimate.

What the ships can do is known: the [Star Citizen Wiki's data](https://api.star-citizen.wiki/api/v3/vehicles) for game version 5.0.0 gives
the forward push of the main engines for 241 ships. The strongest is the L-21 Wolf, 23.3 G. The middle ship has 8.6 G, 98 ships have more than 10.
Backwards, the most is 7.7 G (Gladiator). These are the engines' figures, not readings of the G meter. In our recordings, the C8 Pisces has 8.6 G on paper and
showed 6.0 at most; the Hull B has 6.2 and showed 3.0.
