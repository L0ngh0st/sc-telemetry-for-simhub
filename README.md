<img src="docs/images/logo.svg" alt="SC Telemetry for SimHub logo" width="140" align="right">

# SC Telemetry for SimHub

See and feel your Star Citizen ship on your own hardware: a HUD on a second screen or phone, LED strips and bass shakers, through [SimHub](https://www.simhubdash.com/).

> **Unofficial community project.** Independent, and not made, endorsed or supported by RSI or Cloud Imperium Games.
>
> **Version 0.9.0, for testers.** Everything below works with the built-in demo, and SimHub runs the bridge for live data.
> Live-game testing is under way: [status](agents/status.md). Found something? [Report it](../../issues/new/choose).

![The HUD during a quantum jump](docs/images/hud-quantum.jpg)

## How it fits together

```
Star Citizen  →  bridge  →  SimHub + this plugin  →  profiles  →  your screen, lights, shakers
```

- **SimHub** is a free Windows program that drives sim-racing and flight hardware: dashboards, lights, bass shakers. [Download it](https://www.simhubdash.com/) first if you do not have it.
- **Telemetry** is the live data the game sends about your ship: hull, shields, quantum drive, hits and more.
- **The bridge**, `SC-Telemetry-Bridge.exe`, reads that data from the game and passes it to SimHub. SimHub starts it for you.
- **The plugin**, `SCTelemetryUnofficial.dll`, turns the data into SimHub values.
- **A profile** is a file you import in SimHub. It decides what your hardware does with those values.
- **The tray** is the row of small icons next to the Windows clock. SimHub and the bridge keep running there when their window is closed.

## What do you own?

You need none of this hardware to start: the HUD runs in a window on your own screen.

| You have | Use | Profile |
|---|---|---|
| A second screen, a tablet or a phone | The HUD: hull, shields, quantum, warnings, the ship you fly | [HUD](profiles/dashboard/SC-Telemetry-dashboard.simhubdash) |
| Philips Hue, Govee or other lights SimHub supports | Ambient lights: red on a hit, amber on a missile, teal through a jump | [Ambient lights](profiles/ambient-lights/SC-Telemetry-ambient-warnings.ledsprofile) |
| An LED strip or a light matrix, such as a flag box, that SimHub drives | A G-force gauge on the strip; missile, hit, hull, air and shield warnings on the matrix. New: nobody has tried them on real hardware yet | [Light strip](profiles/light-strip/SC-Telemetry-light-strip.ledsprofile), [light matrix 8x8](profiles/light-matrix/SC-Telemetry-light-matrix-8x8.ledsprofile) |
| Bass shakers on your seat or desk, with an amplifier | 19 effects: movement, combat, ship alerts and quantum travel. [Choose Star Citizen as SimHub's game](docs/TUTORIAL.md#bass-shakers) to feel them | [Bass shakers](profiles/shakeit/ShakeIt-SC-Telemetry-default.siprofile) |
| No shakers, but speakers or headphones | A preview: the same 19 effects at a pitch you can hear | [Speaker preview](profiles/shakeit/ShakeIt-SC-Telemetry-speakers.siprofile) |
| Motor shakers, the small vibration motors you fix to your rig or controls | Three slow effects: G-force, quantum charging, quantum cooldown | [Motor shakers](profiles/shakeit/ShakeIt-SC-Telemetry-motor-shakers.siprofile) |
| A motion platform | Not supported yet | |

## Your first 5 minutes

No game, no passphrase and no extra hardware needed.

1. [Install the plugin](#1-install-the-plugin).
2. [Start the demo](#2-try-the-demo): ten situations in under two minutes, in the ship and out of it.
3. [Import the HUD](#3-pick-a-profile) and open it on your phone or a second window. Watch it react to the demo.

Then connect the game when you are ready.

## 1. Install the plugin

1. Download `SC-Telemetry-<version>.zip` from [Releases](../../releases) and unpack it.
   Download it only from this project's Releases page. To check it is the genuine file, open PowerShell, run
   `Get-FileHash` followed by the zip's path, and compare it with the `sha256` GitHub shows beside the zip (capitals do not matter).
   If they differ, do not run anything from it.
2. Exit SimHub: right-click its icon in the tray, then **Exit**. Its window's close button only hides it, and Windows
   cannot replace a plugin SimHub is using.
3. Copy `SCTelemetryUnofficial.dll` and `SC-Telemetry-Bridge.exe` into the SimHub folder, usually `C:\Program Files (x86)\SimHub`.
   Windows asks for administrator permission for this folder: click **Continue**.
4. Start SimHub. If it asks about a new plugin, enable it.
5. Open **Additional plugins** (the last item of the list on the left), then the tab **SC Telemetry (unofficial)**.

![The Start here tab](docs/images/page-start-here.jpg)

The plugin's page has five tabs: **Start here** lists the steps and profiles, **Tutorial** is the [full guide](docs/TUTORIAL.md)
with pictures, **Demo** plays sample data, **Live status** checks the connection, **Build your own** lists the values for your own profiles.

The tutorial also opens in a small window that stays in front of SimHub, so you can follow it while you click.

![The Tutorial tab, at the bass shakers](docs/images/page-tutorial.jpg)

## 2. Try the demo

On the plugin's **Demo** tab, click **Start demo**, or **Try this stage** to repeat one situation. Each card says what the HUD, the lights and
the bass shakers should do. The running card is outlined and marked **NOW**. The demo keeps running on other SimHub pages, so you can tune an effect while it plays,
and stops by itself after 10 minutes or when live game data arrives.

![The Demo tab, holding the quantum jump](docs/images/page-demo.jpg)

## 3. Pick a profile

Open a profile's file below, then click **Download raw file** (the arrow at the top right of the file). Import it in SimHub:

| Profile | Import it in SimHub | Step by step |
|---|---|---|
| **[HUD](profiles/dashboard/SC-Telemetry-dashboard.simhubdash)** | Dash Studio › Dashboards › **Import dashboard** | [HUD on a screen](docs/TUTORIAL.md#hud-on-a-screen) |
| **[Ambient lights](profiles/ambient-lights/SC-Telemetry-ambient-warnings.ledsprofile)** | Ambient lights › Color effects › **Import profile** | [Ambient lights](docs/TUTORIAL.md#ambient-lights) |
| **[Light strip](profiles/light-strip/SC-Telemetry-light-strip.ledsprofile)**, new, not tried on a real strip yet | Where SimHub edits the effects of your strip › **Import profile** | Set your number of lights in the effect's first lines |
| **[Light matrix, 8x8](profiles/light-matrix/SC-Telemetry-light-matrix-8x8.ledsprofile)**, new, not tried on a real matrix yet | Arduino › RGB Matrix › Profiles manager › **Import profile** | One switch for each warning. **Shield down** starts off. Speed and brightness are in each effect's first lines |
| **[Bass shakers](profiles/shakeit/ShakeIt-SC-Telemetry-default.siprofile)** | ShakeIt Bass Shakers › Profiles manager › **Import profile** | [Bass shakers](docs/TUTORIAL.md#bass-shakers) |
| **[Speaker preview](profiles/shakeit/ShakeIt-SC-Telemetry-speakers.siprofile)** | ShakeIt Bass Shakers › Profiles manager › **Import profile** | [Bass shakers](docs/TUTORIAL.md#bass-shakers) |
| **[Motor shakers](profiles/shakeit/ShakeIt-SC-Telemetry-motor-shakers.siprofile)** | ShakeIt Motors › Profiles manager › **Import profile** | [Motor shakers](docs/TUTORIAL.md#motor-shakers) |

The same files are in the zip, under `profiles`. The best shaker effects and the three motor effects start **on**, at low gain: turn your amplifier down first.
For the bass shakers and the motors, also choose **Star Citizen (SC Telemetry, unofficial)** on SimHub's Home page, with **Change active game**:
SimHub plays them only for the game it is set to. The plugin adds that game to the list.
Lights stay off without a game until you click **Force enable** on SimHub's Ambient lights page.

![Missile warning, hit, hull failing and ship destroyed](docs/images/hud-warnings.jpg)

Leave the seat, and a spaceman takes the ship's place (demo stage 10; confirmed in the live game, the low air warning is not yet):

![On foot, on a spacewalk, low air, air very low](docs/images/hud-on-foot.jpg)

## 4. Connect the game

1. In Star Citizen, open **Options › Comms, FOIP, VR & Head Tracking**, set **Game Telemetry** to **Yes**, and copy the
   **Game Telemetry Passphrase**.
2. Stop the demo, if it runs.
3. Start SimHub. The first time, the bridge opens its window: paste the passphrase and click **Save and connect**.
   After that it starts by itself, in the tray.
4. The bridge window lists four checks. It works when they read **Accepted**, **Connected**, your ship's data and
   **Sending to port 61710**. The plugin's **Live status** tab then reads **Connected**.

![The bridge window](docs/images/bridge-window.png)

The first time, Windows may say **Windows protected your PC**, because the bridge is new and not signed by a company.
Click **More info**, then **Run anyway**.

The [tutorial](docs/TUTORIAL.md#connect-the-game) explains the bridge window, the tray, **Record** and
what to do when something stays amber, and ends with a [troubleshooting table](docs/TUTORIAL.md#troubleshooting).

## Build your own

The plugin publishes 227 values, named `SCTelemetry.<path>`: 196 from the game and the bridge, and 31 of its own,
to use in your own dashboards and effects. The
[property list](docs/PROPERTIES.md) has them all, and the plugin's **Build your own** tab explains
the main families, then lists every property in groups, with its type, its values and what SimHub reads now.

![The Build your own tab, with all the properties and their values](docs/images/page-features.jpg)

## What will not break after 1.0

We are not at 1.0 yet, so a new version can still change things, and the changelog says so. From 1.0, and until a version 2.0:

- **Your own dashboards and effects keep working.** No `SCTelemetry.*` name disappears or changes its meaning. If one must go in 2.0, a version before it warns you.
- **Your recorded flights keep playing,** when they were recorded with 1.0 or later. Older ones will probably play too, but we do not promise it.
- **The profiles you imported keep working** when you update the plugin. You import a newer one only if you want what is new in it, and the changelog says when there is something.

One limit: the values come from the game. If the game stops sending one, its name stays, but it reads 0 or empty.

## Privacy

Telemetry stays on your computer, between the game, the bridge and SimHub. Nothing is sent back to the game. A recording is saved in your Documents folder, for you to [replay in SimHub](docs/TUTORIAL.md#record-and-replay), on the **Recorded flight** page of the **Demo** tab. It leaves out your in-game name, server, aUEC balance, crime stat, location, quantum destination, tracked contract and the game's clock. The passphrase is never logged. The bridge presents it to whatever program listens on the game's telemetry port (127.0.0.1:2942), as the game's own service expects; it cannot check that this program is the game. It is saved only in Windows Credential Manager, encrypted for your Windows account; **Change passphrase** replaces it, and `SC-Telemetry-Bridge.exe --forget` removes it. The window's own settings file, `%APPDATA%\SC Telemetry for SimHub\bridge-settings.json`, holds only the close choice and the language. Questions about privacy: [Issues](../../issues).

## What is in this repo

| Folder | Content |
|---|---|
| [`plugin/`](plugin) | The SimHub plugin (C#) |
| [`bridge/`](bridge) | The link between the game and the plugin (Python), built into `SC-Telemetry-Bridge.exe` for releases. Developers can run it from source: see its README. |
| [`profiles/`](profiles) | Files to import in SimHub, and their sources |
| [`docs/`](docs) | Tutorial, property list, design notes |
| [`tools/`](tools) | Scripts that build the profiles and the release |
| [`agents/`](agents) | Project knowledge for AI coding agents, starting at the Project Key, [`AGENTS.md`](AGENTS.md) |

What changed in each version: [CHANGELOG.md](CHANGELOG.md).

## Licence and credits

- The project is under [GPL-3.0](LICENSE): use it, change it, fork it and share your own version, as long as that version stays open under GPL-3.0 too.
- **Extra permission (GPL-3.0, section 7):** if you change this program, or combine it with the Star Citizen SDK files or SimHub's libraries, you may share the result. Those files keep their own licences.
- The telemetry schema in `bridge/proto` and `bridge/gen` comes from the [Star Citizen SDK](https://github.com/cig-oss/starcitizen-sdk), under [RSI's own licence](bridge/RSI-LICENSE.txt). It allows free, non-commercial Star Citizen projects only.
- The ship drawings are this project's own, simplified and drawn by hand. They contain no game files. Star Citizen, its ships and their makers' names belong to Cloud Imperium Games and RSI.
- Thanks to [SC-Motion-Haptic-Bridge](https://github.com/DMUSER15/SC-Motion-Haptic-Bridge), an open Star Citizen project that helped this one start.
- Bugs and questions: [Issues](../../issues).
- Made your own shaker effects? [Share your effects](../../issues/new?template=share-your-effects.yml): the ones we keep can join the plugin, with your name.
