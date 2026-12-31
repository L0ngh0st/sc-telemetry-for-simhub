# Architecture

```
Star Citizen                 bridge/                      plugin/                 profiles/
telemetry service  --gRPC-->  sc_official_bridge.py  --UDP JSON-->  SimHub plugin  --properties-->  lights, shakers, dashboard
127.0.0.1:2942                adds the "derived" block   127.0.0.1:61710   SCTelemetry.<path>
                                                              ^
                                             Demo tab (DemoSender) sends the same JSON shape

SimHub plugin (GameFeed)  --UDP, SimHub's external-game format, 127.0.0.1:61711-->  SimHub: "the game is running"
```

- **Bridge**: one JSON datagram per game frame (about 20 a second). Field names are the schema's own names.
  Reads the passphrase from Windows Credential Manager, asks once if there is none, and asks again when the game
  refuses it (`UNAUTHENTICATED`). `SC_TELEMETRY_PASSPHRASE` overrides it for one run. Retries on any other error.
  `run()` reports status (`passphrase`, `game`, `frame`, `simhub`) and stops on `Control.cancel()`.
  Known limit: the passphrase goes to whatever listens on 127.0.0.1:2942. The game's plain local gRPC gives no server
  identity, so a program that takes the port before the game receives it. Checking the listener's executable was
  judged too fragile (a game update could rename it).
  The game sends the tracked contract's details once per change: `TrackedContract` puts them back in every frame.
- **Bridge window** (`bridge/bridge_app.py`, Tk): four status lines, the passphrase box, a log on demand, the
  close choice (stop or tray, `pystray`), one copy at a time (a named mutex). Settings hold only the close choice and the language.
  Its texts go through `T()` in `bridge/bridge_words.py`, with one file per language in `lang/bridge/`, built into the `.exe`. The plugin
  gives the language of its page with `--lang` at each start; opened by hand, the window keeps the last one, else takes Windows's.
  A change of language shows at the next start of the bridge. The log stays in English, for reports.
  What it decides is `bridge/bridge_session.py`, which never imports Tk and is tested without a screen.
  Released as `SC-Telemetry-Bridge.exe` (`tools/build_bridge.ps1`, PyInstaller, one file, no console): two
  processes at run time, so whatever stops it must stop the whole process tree.
  SimHub listening is read from Windows: after a send, a read on the connected UDP socket fails when nobody listens.
  Two named events reach the running bridge: `...Show` opens its window (a second launch hands over to the first),
  `...Quit` stops it cleanly. `--tray` starts it hidden unless it needs the passphrase. `SC_BRIDGE_NAME` gives a
  test copy its own mutex and events.
- **Recording** (`bridge/recording.py`): the window's **Record** button hands `Control.recorder` every frame sent,
  written as gzip JSON Lines, `{"t": seconds, "frame": ...}`. `recording.LEFT_OUT` drops the player's name, server,
  aUEC balance, crime stat, location, quantum destination, tracked contract and `header.game_time_unix_ms`, in case the file leaves the computer (we do not [ask for it](release-and-licences.md#two-licences-kept-apart));
  a replay shows no contract and no destination on the HUD. `SC_RECORDINGS_DIR` moves the folder (tests). The plugin plays the file back (`plugin/Replay.cs`).
- **Replay** (`plugin/Replay.cs`): sends each frame of a recording to the plugin's own port, byte for byte and at its own time, so everything after
  the port behaves as in the flight. The `derived` block is the one of the day: a value the bridge learned later reads 0. A pause over
  3 s is cut to 3 s. It waits 1.2 s for a quiet port before the first frame, then stops when more frames arrive than it sent.
  The file is first read to its end, for its length and for the effects it plays (`plugin/Timeline.cs`, through a `Feed` of its own).
  From a chosen moment (`PlayFrom`), it is silent for 0.6 s, longer than `Effects.SeenGap`, so the jump makes no effect of its own, and starts 0.5 s early.
  An effect of a moment, such as an explosion, that began before that does not play, though its bar is lit. A shared file is not trusted: it is read one line at a time, a line longer than a packet is dropped, and a cut or broken file never throws.
- **Bridge report**: once a second, and at once on a change, the bridge sends the plugin what its window knows: passphrase state, game state,
  whether anything answers on the game's port, whether the connection was lost. Never the passphrase. It uses the frames' port, with
  `SCTELEMETRY-BRIDGE ` in front (`MARK` in `bridge_session.py`, `Mark` in `BridgeReport.cs`): the feed never sees it, and an older plugin
  counts it as unreadable, not as flight data. `plugin/Diagnosis.cs` turns it into one message. Whether the game runs is read from Windows' list of
  programs (`StarCitizen`), nothing of the game is opened.
- **Bridge launcher** (`plugin/BridgeLauncher.cs`): the plugin starts `SC-Telemetry-Bridge.exe --tray` on `Init`
  (next to SimHub, or the path chosen on the Live status tab) and, on `End`, stops only a bridge it started: the
  Quit event first, the whole process tree after three seconds. Setting `Bridge` holds the switch and the path,
  never the passphrase.
- **Plugin**: one UDP socket, latest frame only, flattened to dotted paths. One SimHub property per path.
- **SimHub's game** (`plugin/GameFeed.cs`, `GamePacket.cs`, `StarCitizen.simdef`): SimHub plays bass shaker effects only
  while its selected game runs (`AlwaysExecute` is honoured for motors only). `GameDefinition` writes the definition,
  built into the DLL, to `%LOCALAPPDATA%\SimHub\ExternalSims\Definitions\StarCitizen`; SimHub lists it without a restart.
  Another plugin may add its own Star Citizen entry. SimHub keeps the entry that is selected; coming from another game, it takes the one used last. Profiles belong
  to one entry, so our shaker and light profiles do not load with the other (tested with a stand-in entry and program on 2026-12-29, SimHub 9.13.15, no telemetry).
  `GameFeed` sends about 64 packets a second while `Connected`, and during the test of the lowest pitch, whoever feeds the plugin (bridge or demo), then one
  "stopped" packet. SimHub still reports the game as running for about 10 s after that. The definition holds speed only:
  the game sends no attitude or turn rates, so nothing is invented for motion.
- **Profiles**: plain SimHub files. They only read properties, so they work the same from demo or game.

## Why a separate bridge

The plugin runs inside SimHub (.NET Framework 4.8). The game speaks gRPC. Keeping gRPC outside means no extra
DLLs in SimHub's folder. It also keeps the code under RSI's licence apart from the GPL plugin.

## The three places that must agree

A path rule changed in one must change in all three. `tools/check_paths.py` checks it.

| Rule | Bridge | Plugin | Generator |
|---|---|---|---|
| Nested message | dict | joined with `.` | `gen_fields.py` |
| List of values | list | `.count`, `.0` to `.7` | `MAX_ITEMS = 8` |
| List of messages | list | `.count` only | same |
| `derived` block | `derive()` | nothing special | `DERIVED` list |

To add a derived value: `derive()`, then `DERIVED`, then rerun `gen_fields.py`, then add it to `DemoFrame.ToJson()` in `plugin/Demo.cs`.

## Values worth knowing

- Missing fields read as 0 or empty text, so "no data" looks like "zero". Check `SCTelemetry.Connected`.
- `Connected` is 1 when a frame arrived in the last 0.5 s.
- `hit_hull`, `hit_shield`, `dead` and `downed` last one frame (about 50 ms), too short for a shaker. The plugin's
  `Hit` (1.2 s, with `HitHull`) and `Explosion` (4 s) make them last: the ShakeIt profile uses those.
  `hit_annunciator_active` is the ship's own warning and stays on longer: use it for a light.
- Quantum states: `QUANTUM_TRAVEL_STATE_` + `OFF`, `IDLE`, `ALIGNING`, `TRAVELING`, `COOLDOWN` are the ones the demo sends.
  In the game the drive spools up while it still says `IDLE`: only `spool_ratio` goes from 0 to 1 (a tester, 2026-12-29). `JumpCharge` covers it; the demo does not show it yet.
  The full list is in `bridge/proto`.
- The plugin holds UDP port 61710 only for its own receiver. The demo, a replay and the bridge must not run together.
