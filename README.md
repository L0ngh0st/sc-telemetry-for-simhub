<img src="docs/images/logo.svg" alt="SC Telemetry for SimHub logo" width="140" align="right">

# SC Telemetry for SimHub

See and feel your Star Citizen ship on your own hardware: a HUD on a second screen or phone, LED strips and bass shakers, through [SimHub](https://www.simhubdash.com/).

> **Unofficial community project.** Independent, and not made, endorsed or supported by RSI or Cloud Imperium Games.
>
> **Version 0.2.0, for testers.** Everything below works with the built-in demo, and SimHub runs the bridge for live data.
> Live-game testing is under way: [status](agents/status.md). Found something? [Report it](../../issues/new/choose), with a [recorded flight](#connect-the-game) if you can.

![The HUD during a quantum jump](docs/images/hud-quantum.jpg)

## Pick a profile

Open a file, then click **Download raw file** (the arrow at the top right of the file).

| Profile | What it does | Import it in SimHub |
|---|---|---|
| **[HUD](profiles/dashboard/SC-Telemetry-dashboard.simhubdash)** | Five tabs for a second screen, tablet or phone. Draws the ship you fly, from 88 models, in its maker's colour. | Dash Studio › Dashboards › **Import dashboard** |
| **[Ambient lights](profiles/ambient-lights/SC-Telemetry-ambient-warnings.ledsprofile)** | Red on a hit, amber wave on a missile, teal through a quantum jump, an explosion when you die. Each has its own switch. | Ambient lights › Color effects › **Import profile** |
| **[Bass shakers](profiles/shakeit/ShakeIt-SC-Telemetry-default.siprofile)** | 14 effects: movement, combat and ship alerts. All start **off**; switch on one at a time. | ShakeIt Bass Shakers › Profiles manager › **Import profile** |

The profiles need the plugin, so install that first. The [tutorial](docs/TUTORIAL.md) shows each import step with pictures.

## Install the plugin

1. Download the latest zip from [Releases](../../releases) and unpack it.
2. Close SimHub.
3. Copy `SCTelemetryUnofficial.dll` and `SC-Telemetry-Bridge.exe` into the SimHub folder, usually `C:\Program Files (x86)\SimHub`.
   With the bridge next to SimHub, SimHub starts it in the tray and stops it when SimHub closes.
4. Start SimHub. If it asks about a new plugin, enable it.
5. Open **Additional plugins**, then the tab **SC Telemetry (unofficial)**.

## Find your way around

### Start here: what is included

![The Start here tab](docs/images/page-start-here.jpg)

The first tab lists the setup steps and the ready-made profiles. It also lets you lock the HUD to one maker's colour.

### Tutorial: the full guide, inside SimHub

The same [tutorial](docs/TUTORIAL.md) as in this repo, with its pictures, one section at a time.

![The Tutorial tab](docs/images/page-tutorial.jpg)

### Demo: try it without the game

Click **Start demo** to play ten ship situations in 65 seconds, or **Try this stage** to repeat one. The running card is outlined and marked **NOW**. Use it to check your profiles before you fly, and keep this page open: the demo stops when you leave it.

![The Demo tab, holding the quantum jump](docs/images/page-demo.jpg)

For lights, first click **Force enable** on SimHub's Ambient lights page. SimHub keeps them off when no game is running.

### Live status: check the connection

![The Live status tab with sample data arriving](docs/images/page-live-status.jpg)

**Connected** and about 20 packets a second means data is arriving. If a profile does nothing, look here first.

### Features: what you can use in your own profiles

![The Features tab](docs/images/page-features.jpg)

The plugin publishes 194 values, named `SCTelemetry.<path>`. The [property list](docs/PROPERTIES.md) has them all. Good ones to start with:

| Value | Meaning |
|---|---|
| `SCTelemetry.derived.hull_ratio` | Hull, from 0 to 1 |
| `SCTelemetry.derived.shield_level` | Shields, from 0 to 1 |
| `SCTelemetry.derived.missile_warning_active` | 1 while a missile warning is on |
| `SCTelemetry.vehicle.state.quantum_travel.spool_ratio` | Quantum spool, from 0 to 1 |

### HUD: warnings you cannot miss

![Missile warning, hit, hull failing and ship destroyed](docs/images/hud-warnings.jpg)

A hit lights the side it came from. Below 40% hull, the whole HUD turns red as the ship fails.

### Light effects: switch each warning on or off

![The four light effects, opened to show the name of each one](docs/images/lights-editor.jpg)

On the Ambient lights page, click **Edit profile**. SimHub titles every effect *Scripted content*, so click the arrow on the left to open one: the first line of its script is its name. From top to bottom: **hit warning**, **missile warning**, **quantum drive**, **explosion**. The green switch turns it on or off.

## Connect the game

Live data goes through a small program, the bridge. It reads the game's own telemetry service and runs only on your computer.
It is one file, `SC-Telemetry-Bridge.exe`. Copied next to SimHub (step 3 above), it starts and stops with SimHub.

1. In Star Citizen, open **Options › Comms, FOIP, VR & Head Tracking** and set **Game Telemetry** to **Yes**.
2. Copy the **Game Telemetry Passphrase** from the same screen.
3. Start SimHub. The bridge starts with it: its window opens the first time, its tray icon after that.
   Not next to SimHub? Double-click **`SC-Telemetry-Bridge.exe`** wherever it is.
4. The first time, paste the passphrase in the window and click **Save and connect**. It stays hidden.
   The bridge keeps it in Windows Credential Manager, so next time it connects by itself.
5. When all four lights are teal, telemetry reaches SimHub. **Show log** shows what the bridge is doing.

![The bridge window](docs/images/bridge-window.png)

Closing the window asks whether to stop the bridge or keep it running in the tray, next to the clock.
Tick **Remember my choice**, or change it later under **Closing the window**. To open the window again, click the
tray icon, double-click the `.exe`, or use **Open the bridge window** on the plugin's **Live status** tab.

The first time, Windows may say **Windows protected your PC**, because the program is new and not signed by a
company. Click **More info**, then **Run anyway**.

Developers can run the bridge from source instead: see [the bridge's folder](bridge).

**Record** saves a flight to `Documents\SC Telemetry recordings`, without your in-game name, to attach to a tester report.

Stop the demo before you start the bridge. The [tutorial](docs/TUTORIAL.md) has every step and a troubleshooting table.

## Privacy

Telemetry stays on your computer, between the game, the bridge and SimHub. Nothing is sent back to the game. A recording stays in your Documents folder until you share it, and leaves out your in-game name and server. The passphrase is never logged. It is saved only in Windows Credential Manager, encrypted for your Windows account; **Change passphrase** replaces it, and `SC-Telemetry-Bridge.exe --forget` removes it. The window's own settings file, `%APPDATA%\SC Telemetry for SimHub\bridge-settings.json`, holds only the close choice. Questions about privacy: [Issues](../../issues).

## What is in this repo

| Folder | Content |
|---|---|
| [`plugin/`](plugin) | The SimHub plugin (C#) |
| [`bridge/`](bridge) | The link between the game and the plugin (Python), built into `SC-Telemetry-Bridge.exe` for releases |
| [`profiles/`](profiles) | Files to import in SimHub, and their sources |
| [`docs/`](docs) | Tutorial, property list, design notes |
| [`tools/`](tools) | Scripts that build the profiles and the release |
| [`agents/`](agents) | Project knowledge for AI coding agents, starting at [`AGENTS.md`](AGENTS.md) |

What changed in each version: [CHANGELOG.md](CHANGELOG.md).

## Licence and credits

- The project is under [GPL-3.0](LICENSE): use it, change it, fork it and share your own version, as long as that version stays open under GPL-3.0 too.
- **Extra permission (GPL-3.0, section 7):** if you change this program, or combine it with the Star Citizen SDK files or SimHub's libraries, you may share the result. Those files keep their own licences.
- The telemetry schema in `bridge/proto` and `bridge/gen` comes from the [Star Citizen SDK](https://github.com/cig-oss/starcitizen-sdk), under [RSI's own licence](bridge/RSI-LICENSE.txt). It allows free, non-commercial Star Citizen projects only.
- The ship drawings are this project's own, simplified and drawn by hand. They contain no game files. Star Citizen, its ships and their makers' names belong to Cloud Imperium Games and RSI.
- Thanks to [SC-Motion-Haptic-Bridge](https://github.com/DMUSER15/SC-Motion-Haptic-Bridge), an open Star Citizen project that helped this one start.
- Bugs and questions: [Issues](../../issues).
