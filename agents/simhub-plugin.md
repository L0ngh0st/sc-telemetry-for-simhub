# The SimHub plugin

| File | Holds |
|---|---|
| `SCTelemetry.cs` | Plugin entry and property getters; wires the receiver to the feed |
| `Feed.cs` | Latest values (`Feed`): what counts as connected, and what each value reads when the frames stop. No SimHub: tested in `plugin.Tests` |
| `Effects.cs` | Effect timing: explosion, impact, jump. No lock, no clock, no SimHub: tested in `plugin.Tests` |
| `Receiver.cs` | UDP receiver (`Receiver`) |
| `BridgeReport.cs` | What the bridge says about itself (`BridgeReport`), and the last one kept for three seconds (`BridgeNews`). No SimHub: tested in `plugin.Tests` |
| `Diagnosis.cs` | The one title and advice of Live status: the first cause that fails, from our port back to the game. A new problem is one more line here and one more test. No SimHub: tested in `plugin.Tests` |
| `GameFeed.cs` | Adds Star Citizen to SimHub's games (`GameDefinition`), and tells SimHub it runs while frames arrive (`GameFeed`) |
| `GamePacket.cs` | One packet in SimHub's external-game format. No SimHub: tested in `plugin.Tests` |
| `LoopbackSender.cs` | Sends a packet to a port on this computer on a timer, skipping a late tick. Used by `GameFeed`, `DemoSender` and `ReplaySender`. No SimHub: tested in `plugin.Tests` |
| `BridgeLauncher.cs` | Finds, starts and stops `SC-Telemetry-Bridge.exe` with SimHub; takes over the one a crashed SimHub left (`BridgeMark`); leaves alone a bridge started by hand |
| `ChildProcess.cs` | Starts a program, or takes hold of one by number and start time. It gets none of SimHub's handles, so the bridge never holds SimHub's UDP ports. Not `Process.Start`: the file's header says why. No SimHub: tested in `plugin.Tests` |
| `StarCitizen.simdef` | SimHub's definition of the game. Any change can change its signatures: run `powershell -File tools/simdef_signatures.ps1`, then update `GamePacket.cs` |
| `Frame.cs` | Frame reader (`Frame`). Reads JSON with the Newtonsoft.Json that SimHub ships. Tested in `plugin.Tests` |
| `PageStyle.cs` | The two pages' shared greys (`Soft`, `Muted`, `Panel`), frozen brushes, and `OpenInBrowser`, which never lets an error close SimHub |
| `TutorialPage.cs` | The Tutorial tab: shows `docs/TUTORIAL.md`, built into the DLL with its pictures. Edit the Markdown, then rebuild. The header of the file lists the Markdown it understands, and what comes to life in it ([the tutorial](#the-tutorial)) |
| `Sections.cs` | The sections of the tutorial the pages link to. A test checks that each exists |
| `Words.cs`, `../lang/*.json` | The page's languages. Every text on the page goes through `T("English sentence")`, and the file of a language gives the translation of that sentence. Missing or changed English shows in English. A new file is a new language, and Start here says that no native speaker has checked it, until its code is in `ReadByNative`. Run `python tools/check_words.py fr` for what is left to do. The tutorial's texts are in `../lang/tutorial/*.json`, one per title, paragraph, list item, caption or table cell of `docs/TUTORIAL.md`: change the English and that one text shows in English until it is translated again. The bridge window has its own files, `../lang/bridge/*.json`; the tutorial must name its buttons in the same words, and `check_words.py` fails when it does not. SimHub properties and the HUD stay in English |
| `News.cs` | What's new on Start here: the latest major release with its additions, changes and fixes, the earlier ones with their additions only, no fix release (0.3.1). Add an entry for a new major release: `tools/check_words.py` fails until it is about the plugin's major release |
| `PropertyPage.cs` | All the properties, on Build your own: groups that fold, type, values, and SimHub's own reading. The game's values come from `Fields.g.cs` (`tools/gen_fields.py`, `VALUES`); a property of the plugin itself is added by hand in `Own` and in `OWN` (`tools/gen_fields.py`, for `docs/PROPERTIES.md`), and `tools/check_paths.py` fails until it is |
| `Tested.cs`, `TestedPage.cs` | Tested features, on Build your own: the rows, and how they are drawn. `agents/status.md` holds the same table, `tools/check_agents.py` compares them |
| `StarCitizen.png` | The picture of the game and its profiles. Drawn by `python tools/make_game_picture.py`: change it there |
| `Flags.cs` | The small flags of the language list. A language without one shows its name only |
| `Logo.cs` | The logo, same shapes as `docs/images/logo.svg` |
| `TelemetryPage.cs` | The page in SimHub: one builder per tab, in the order players see them (`StartTab`, `DemoTab`, `LiveTab`, `BuildYourOwnTab`), then the refresh |
| `Demo.cs` | The demo: the scenario (`DemoStages`, one record per stage), one frame and its JSON (`DemoFrame`), the 20 Hz clock and stage (`DemoSender`). No SimHub: tested in `plugin.Tests` |
| `Replay.cs` | A recorded flight: the file, one frame at a time (`Recording`), and its clock (`ReplaySender`). No SimHub: tested in `plugin.Tests` |
| `Timeline.cs` | What a recorded flight plays, and when: one `Track` per effect of the shaker, motor, light, strip and matrix profiles, worked out before the replay starts. Its rules repeat the profiles' formulas: change both. No SimHub: tested in `plugin.Tests` |
| `Switches.cs` | Reads, never writes, the profile SimHub has loaded for the shakers, the motors and the lights, and which effects are on. SimHub's own classes, not a promise to plugins: what cannot be read gives null and the page says nothing. A light effect is known by the first line of its script: keep `// SC Telemetry - <name>` |
| `Installer.cs` | Puts our profiles into SimHub on a click, through SimHub's own classes: see [Install the profiles](#install-the-profiles) |
| `InstallRow.cs` | The button under a ready-made profile on Start here, and what it says before and after the click |
| `PitchTest.cs` | The lowest pitch a player can feel: the choices, and the timing of the test. No SimHub: tested in `plugin.Tests` |
| `PitchRow.cs` | The list and the test under the bass shaker profile. It names what would keep the test silent (game, profile, mute, data) and offers no button until then |
| `ProfileFile.cs` | The profiles built into the plugin: their text, their id, the name of the player's earlier copy. No SimHub: tested in `plugin.Tests` |
| `OldProfiles.cs`, `OldProfiles.g.cs` | Which loaded profiles come from an earlier release. An effect is old only when it is, to the letter, one that a release shipped and that changed since: so a player's own change is never called old, and no version mark is needed in the files. The first motor profile ("pedal motors") is found too, by its G-load, which had the bass shakers' formula. The list is written by `tools/gen_old_profiles.py` from the git tags. No SimHub: tested in `plugin.Tests` |
| `TrackBar.cs` | The bar of one effect on the Recorded flight page, and the cursor; `CurveBar`, the value behind an effect with its limits |
| `Curve.cs` | One value over a whole flight, in 1000 slices at most: the lowest and the highest of each. No SimHub: tested |
| `FlightView.cs` | The Recorded flight page once a flight is read: the time and loop for the player strip, the effects, one tab per output, and under them the panel that says why the chosen one is silent. The panel stays under the list, and in sight: choose first, then read the result. A list of all outputs pushed it off the screen |
| `Fields.g.cs` | Generated property list |

## Install the profiles

General rule: change the player's settings only on a click, say it before, lose nothing, and keep the way by hand open.

- The files are embedded in the DLL, which grows from 3 to 15 MB, nearly all of it the HUD. Nothing is downloaded.
- Shakers, motors and lights: every one of SimHub's settings is an `IProfileSettings<TProfile>`, with `FindProfile`, `AddProfile` and `CurrentProfile`. The file is read
  before anything changes. An earlier copy with our id gets a new id and the name `<name> (earlier)`, and stays.
- SimHub remembers by itself which profile was used last for each game, by its id. Leave its `LastLoaded` alone. Load ours at once only when Star Citizen is the chosen game or when it replaces the loaded one:
  otherwise the profile of another game would change. So the page offers no first install while another game is chosen: SimHub would not load ours for
  Star Citizen afterwards (seen on 2026-12-31).
- SimHub keeps a replaced HUD as a zip in its `DashTemplates` folder.
- The HUD: SimHub's own `ImportDashWindow`, with our file. SimHub asks what to do with an older one.
- The strip and the matrix have no button: they can hang on many devices, each with settings of its own.
- A `ShakeItProfile` cannot be made outside a running SimHub (its constructor needs the plugin manager), so no unit test covers `Installer.cs`: try it in SimHub.

## Build

- .NET SDK, target `net48`, C# 7.3. The project is SDK-style: use `dotnet build`, not the old `MSBuild.exe`.
- SimHub's DLLs are referenced from its install folder and never copied. Elsewhere: `-p:SimHubDir="D:\SimHub"`.
- `DebugType` is `none` on purpose: a debug path would put the builder's user name in the DLL.

## Install a build

1. Ask the user. 2. SimHub closed (it locks the DLL). 3. Back up the DLL. 4. Copy to `C:\Program Files (x86)\SimHub`.
5. Compare hashes. 6. Start SimHub and look for `SC Telemetry <version>: starting` in `Logs\SimHub.txt`.

## The page

- WPF built in code. No XAML, no SimHub theme library, so a SimHub update cannot break it.
- Found under **Additional plugins**, tab **SC Telemetry (unofficial)**. Refreshes 4 times a second.
- The plugin holds the demo, not the page, so it keeps running on other SimHub pages while effects are tuned. It stops
  by itself when more than 30 frames a second reach the port (live data too) or after 10 minutes (`DemoSender.StopReason`).
- Live status shows a value only while data arrives (`Connected`). The feed keeps the last one, which is right for the properties, but on the page it
  read as the ship of now: 100 % hull under "Star Citizen is not running".
- What a mouse can press, the keyboard can too: tab titles and pills go through `OnPress` (`TelemetryPage.cs`), never a mouse event alone.
- Status text above the cards stays on **one line**. Detail goes on the stage card, after `NOW:`.

## The tutorial

One file, `docs/TUTORIAL.md`, for GitHub and for SimHub. What is live in SimHub is plain bold text on GitHub, so neither needs a copy.

- **One page, one job.** A sentence that says what you get, the steps, a paragraph that starts with **Check it.** (it names the stage to play, or the page to open), then the details in folds
  (`<details><summary>`). A reader who follows the steps never has to read past a limit or an exception. What belongs to another page's job moves there: replaying a flight left the demo's page.
- **Follow your own check in SimHub before it ships.** "Open All the properties: the values move" read well and showed nothing: its groups start closed.
- **A problem is a fold whose title is what the player sees,** the frequent ones first. A fold's title is plain text: no bold, no code. Several values with an explanation each make a table, not a paragraph.
- **Groups and sections.** `##` is a group of the menu, `###` a section. `<!-- Not shown in SimHub -->` under a group keeps it for GitHub: how to install the plugin helps nobody who
  reads it in the plugin.
- **Names are links.** In bold, a page of ours, a page of SimHub or a stage (`**3. High G**`) opens or plays. The translation must use the name as it is in `lang/*.json`: `TutorialTests` checks it.
- **The menu of SimHub** opens with `PluginManager.ShowPluginUI<T>()`, public in SimHub 9.13 but in no documentation. It takes the plugin behind the page, found by its type's name, so we need none of
  their DLLs; a page whose plugin is missing stays plain text. **Home** is not a plugin: nothing opens it.
- **SimHub's styles reach every control we add.** A plain `Expander` becomes a teal bar in capitals that cuts a long title: a fold has its own template (`FoldLook`). Only a try in SimHub
  shows this.
- **The small window** is owned by SimHub's, so it stays in front of it, and hides and comes back with it.
- **Titles move, links stay.** When a title changes, leave `<a id="old-anchor"></a>` above it: GitHub posts and releases link to it.
- `tools/check_words.py` cuts the file as `TutorialPage.cs` does. Change both together.
- **To look at it without SimHub,** draw it with stand-in actions. Click only the bold links: a web link opens the browser, and **Copy** replaces the clipboard.

## The demo

Ten stages, 118 s in all, sent at 20 Hz. The flying stages come before the fight: a hit or a missile holds the Combat view for 15 s, and that view has no G curve and no warning panel (a test checks both). Each stage is one record in `DemoStages.Stages`: its name, what should
react (HUD, lights, shaker effects by their profile names), the values sent, its length and the frames it makes, warning panel and shield faces included. In code, adding or changing a stage touches that record only; then update the table below and the stage names in `docs/TUTORIAL.md`.

The demo is also a flight of the Recorded flight page, for tuning (`Recording.Sample`, made by `DemoStages.Lines`). A test checks that every effect of the five profiles plays in it: **a new effect needs a moment in the demo.** The page and Live status call it a sample, never a recorded flight.

| Stage | Drives |
|---|---|
| 2 Flight moves | G-load from -1.7 to 3.7, twice. Boost from 4 to 6 s, growing in half a second as recorded in the game: `BoostKick` runs once |
| 4 Quantum jump | Align 0 to 6 s, Travel 6 to 14 s, Cool down 14 to 20 s |
| 5 Enemy alert | `missile_warning_active` on |
| 3 High G | G-load to 8.5 for 3 s, then to -4.5 for 3 s: `GStrain` runs to 1, then to -1, and is back at 0 |
| 6 Hit taken | whole shields for 0.2 s, or a stage repeated alone names no side. Then hit flags for one frame each (0.2 s and 3.7 s), `hit_annunciator_active` for 7 s |
| 8 Low shield | shield to 0 in 4 s, then gone for 4 s |
| 9 Ship destruction | Low hull 0 to 8 s: hull at 0.3. Destruction from 8 s: hull to 0 in 4 s, then `downed` and `dead` on one frame: one explosion. A test checks that the whole demo explodes once |
| 10 Out of the ship | on foot 0 to 8 s, spacewalk 8 to 16 s, back in the seat: `Stance` and `StanceChange`. No `vehicle` block while out, as the schema says |
