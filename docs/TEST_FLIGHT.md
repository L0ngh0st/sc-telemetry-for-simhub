# A test flight

Many effects have only been seen with the demo. This flight goes through the ones that nobody has confirmed in the real game.
Each part stands alone: fly one, or all of them, in any order, on any day.

You do not need every device. A screen with the HUD is enough: lights and shakers only add to what you can tell us.

**Before you start** — context: SimHub, then the game.

1. On SimHub's Home page, choose **Star Citizen (SC Telemetry, unofficial)**.
2. In the game, check that **Game Telemetry** is **Yes** ([how](TUTORIAL.md#6-connect-the-game-live-data)).
3. Shakers: start with your amplifier low.

To replay a part later and tune your effects, click **Record** in the bridge window first ([how](TUTORIAL.md#record-a-flight-and-replay-it)).
The file stays on your computer: there is nothing to send.

## 1. Before the flight: Live status

Context: SC Telemetry page in SimHub, **Live status**, the first card.

1. Look at the card with the game closed, in the game's menu, and while a session loads.
2. Set **Game Telemetry** to **No**, look again, then set it back to **Yes**.

**Look for:** does each message say what is really happening, and what to do?

## 2. Hard turns

Context: in space, far from everything, in a quick ship you know.

1. Take off, and raise the landing gear.
2. Switch **G-safe** off.
3. Pull the nose up hard at high speed, for a few seconds. Fly level again.
4. Push the nose down hard, for a few seconds. Fly level again.
5. Switch **G-safe** on again.

**Look for**

- When your own view darkens, does the HUD's warning come too early, too late, or at the right moment? And the lights?
- In the push, does the G-force on the HUD go below zero? Does the warning turn red?
- On shakers: do you feel the gear, then the turns, without one hiding the other?

## 3. A quantum jump, from its very start

Context: in space, with a destination chosen.

1. Start with the drive cold, not already charged.
2. Charge, jump, arrive, and wait until the drive is ready again.

**Look for:** the charge that grows, a short silence, the launch, one arrival, then the cooldown that fades. Is one of them missing, late, or doubled?

## 4. A spacewalk with little air

Context: out of the ship, in space, close to its door. You can die here: do it where that costs you little.

1. Leave the ship and stay close to the door.
2. Wait until your oxygen is under half, then lower.
3. Go back in and sit down.

**Look for:** the HUD changes to the spaceman, the warning comes in amber, then red, and it stops once you are back in the seat. The lights do the same.

## 5. A fight

Context: a fight where losing the ship costs you little. If you try Arena Commander, tell us whether the HUD moves there: we do not know if it sends telemetry.

1. Let your shield take hits on one side, then on the other.
2. Let it go down, then take hits on the hull.
3. Get a missile fired at you.
4. Go on until the hull is low, and to the end if you can.

**Look for**

- Shield hit and hull hit: can you tell them apart, on the HUD, the lights and the shakers? Is the side right?
- Does the missile warning come in time to act?
- Does the low hull warning come at the right moment? Our limit, 40 %, is a guess.
- When the ship blows up, does everything play once, then stop?

## Tell us

Open a [tester report](https://github.com/L0ngh0st/sc-telemetry-for-simhub/issues/new?template=tester-report.yml) with:

- the part you flew, your ship, and what you used: HUD, lights, shakers;
- what came at the right moment, and what did not;
- "It all worked" is an answer too, and the one we need most.

Never paste your Game Telemetry Passphrase.

---

Unofficial: not made or endorsed by RSI or Cloud Imperium Games. It only reads the game's telemetry; nothing is sent to the game.
