# The bridge

Reads Star Citizen's telemetry service and sends each frame to the SimHub plugin on 127.0.0.1 (port 61710 by default,
see Settings).
Players use the released `SC-Telemetry-Bridge.exe`, which SimHub starts and stops. This folder is its source.

## Run it from source

**Run the bridge with Python** — context: Windows PowerShell, in the repo folder.

1. `python -m pip install -r bridge/requirements.txt`
2. `python bridge/bridge_app.py` opens the window. Add `--tray` to start in the tray, as SimHub does.
3. `python bridge/bridge_app.py --forget` removes the saved passphrase.

Only one bridge runs at a time: a second start opens the window of the one running.

## Files

| File | What it does |
|---|---|
| `bridge_app.py` | The window: status lines, passphrase box, log, Record, tray |
| `bridge_session.py` | What the window decides, without Tk: which passphrase, the bridge thread, the four lines |
| `sc_official_bridge.py` | Connects to the game, derives hull and shield values, sends frames: `run()`, started by the window |
| `passphrase_store.py` | Keeps the passphrase in Windows Credential Manager |
| `recording.py` | Saves a flight to a file, without the player's name or server |
| `i18n.py` | Reads the shared `locales/*.ini` language files; the window calls it for every text and log line |
| `test_bridge.py` | Tests against a stand-in game: `python bridge/test_bridge.py` |
| `proto/`, `gen/` | The game's telemetry schema, and the code generated from it |

## Settings

| Variable | Default | Use |
|---|---|---|
| `SC_TELEMETRY_PASSPHRASE` | none | Passphrase for one run, saved nowhere |
| `SC_TELEMETRY_PORT` | 2942 | The game's telemetry port |
| `SC_BRIDGE_UDP_PORT` | 61710 | Where frames go |
| `SC_HULL_LOW` | 0.40 | Hull ratio below which `derived.hull_low` is 1 |
| `SC_RECORDINGS_DIR` | Documents\SC Telemetry recordings | Where recordings go |
| `SC_BRIDGE_NAME` | none | Gives a test copy its own name, so it never meets the player's bridge |
| `SC_BRIDGE_LANG` | the saved choice, else `en` | Window language for this run: `en`, `ru` or `auto` (Windows' UI language) |
| `SC_BRIDGE_LOCALES_DIR` | the repo / bundle `locales` folder | Another folder of `.ini` catalogs (tests, translators) |

Building the `.exe`: `pwsh tools/build_bridge.ps1 -Python <python.exe>`. How it fits: [`agents/architecture.md`](../agents/architecture.md).

The window's language selector (top right: English, Русский, Auto) saves `"language"` in
`%APPDATA%\SC Telemetry for SimHub\bridge-settings.json` next to `"close"`. The texts are the repo-root
`locales/*.ini` files, the same ones the plugin embeds; `tools/build_bridge.ps1` packs them into the
`.exe`. See [`docs/LOCALIZATION.md`](../docs/LOCALIZATION.md).
