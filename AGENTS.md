# AGENTS.md

Entry point for AI agents working on this repo. `CLAUDE.md` only imports this file.

SC Telemetry is an unofficial SimHub plugin. It turns Star Citizen's telemetry into SimHub properties,
and ships ready-made profiles that use them. It only reads: nothing is ever sent to the game.

## Read before you change

| You are changing | Read |
|---|---|
| Anything, for the first time | [agents/architecture.md](agents/architecture.md) |
| `plugin/` (C#, the page in SimHub) | [agents/simhub-plugin.md](agents/simhub-plugin.md) |
| `profiles/` (lights, shakers, dashboard) | [agents/simhub-profiles.md](agents/simhub-profiles.md) |
| A release, or what may be published | [agents/release-and-licences.md](agents/release-and-licences.md) |
| Any claim that something works | [agents/status.md](agents/status.md) |
| Anything a player will notice | [CHANGELOG.md](CHANGELOG.md): add a line under the next version |

## Commands

Run from the repo root. Python needs `bridge/requirements.txt`.

```powershell
dotnet build plugin/SCTelemetry.csproj -c Release    # needs SimHub installed
python bridge/test_bridge.py                        # bridge against a fake game server
dotnet test plugin.Tests                            # plugin's frame reader, feed, effects and senders, no SimHub needed
python tools/check_paths.py                         # every bridge value has a SimHub property
python tools/check_localization.py                  # language files match English; every key used exists
python tools/build_light_profile.py                 # after editing profiles/ambient-lights/src
python tools/build_profiles.py                      # ShakeIt profile
python tools/build_dashboard.py                     # dashboard
python tools/gen_fields.py                          # after a new game schema
powershell -File tools/simdef_signatures.ps1        # after changing plugin/StarCitizen.simdef
pwsh tools/package.ps1                              # release zip in dist/
```

On every pull request, `.github/workflows/checks.yml` runs `test_bridge.py`, `check_paths.py`,
`check_localization.py` and `plugin.Tests` on Windows.

Player-facing texts live in `locales/*.ini` (read by `plugin/Localization.cs` and `bridge/i18n.py`),
not in code: add a key to `locales/en.ini` and every other catalog first. The Tutorial tab reads
`docs/TUTORIAL.md` or `docs/TUTORIAL.<lang>.md`. See [docs/LOCALIZATION.md](docs/LOCALIZATION.md).

## Rules

1. **Never edit generated files.** `plugin/Fields.g.cs`, `docs/PROPERTIES.md`, `bridge/gen/` and the
   importable profile files come from the scripts above. Edit the source, then rerun.
2. **Never rename a published property** (`SCTelemetry.*`). Users' own dashboards bind to these names.
3. **Every ShakeIt effect ships off, at low gain.** It drives physical hardware.
4. **Never send anything to the game.** The telemetry service has an action call; this project does not use it.
5. **Never log the telemetry passphrase, and keep it only in Windows Credential Manager** (`bridge/passphrase_store.py`).
   Never in a file, a setting, the registry or an environment variable that outlives the window.
6. **The demo is not proof of live data.** Say which one you tested with.
7. **Do not touch the user's SimHub folder** (DLL or settings) without asking. SimHub must be closed, and the
   file backed up first.
8. Comment scripts line by line, above the line. Users read and adapt them.
9. Keep the words "unofficial" and "not made or endorsed by RSI or Cloud Imperium Games" on every user surface.
