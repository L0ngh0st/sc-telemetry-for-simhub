# Release and licences

## Make a release

Which number: [versions-and-schema.md](versions-and-schema.md).

Before anything else, **read the game's SDK again**. The daily check compares the schema only: the rest needs a person.

- `python tools/check_sdk.py`: is the schema still ours? If not, [take it in](versions-and-schema.md#take-in-a-new-schema) first, or say why not.
- The [release notes](https://github.com/cig-oss/starcitizen-sdk/releases) since the last read: a fix in their client can be one our bridge needs.
- Their `LICENSE` against `bridge/RSI-LICENSE.txt`.
- The [issues](https://github.com/cig-oss/starcitizen-sdk/issues) about values we show: what the game sends wrongly, or not at all, goes in
  [the game's gaps](versions-and-schema.md#gaps-in-what-the-game-sends).
- Write the date and the SDK version there.

1. Set the version in `plugin/SCTelemetry.cs` (`Version`) and `plugin/SCTelemetry.csproj`. They must match. Also put
   it in the banner of `README.md` and in the version list of `.github/ISSUE_TEMPLATE/tester-report.yml`:
   `package.ps1` stops if either lacks it.
   For a major release (0.5.0, not 0.5.1), in `plugin/News.cs`, add what is new, changed and fixed, in short lines a tester can check, and what to import again. Set
   `For` to the version. Then `python tools/check_words.py` lists, per language, the texts still in English.
   Translate them, or say in the release notes that they are not.
2. Run every command in `AGENTS.md`. `git status` must show no unexpected change in generated files.
3. `pwsh tools/package.ps1 -Python <python.exe>` builds `dist/SC-Telemetry-<version>.zip`. That Python is a fresh
   venv with `pip install --require-hashes -r bridge/requirements-build.txt`: exact versions and hashes of every
   package that goes into `SC-Telemetry-Bridge.exe`, PyInstaller included. It builds the `.exe` and its
   `THIRD-PARTY-NOTICES.txt`. To change a package, edit `bridge/requirements.txt` or `bridge/requirements-build.in`,
   then regenerate with the `pip-compile` line at the top of `requirements-build.in`.
   Windows Defender may slow the build; it retries by itself.
   After publishing, run `git fetch --tags` and `python tools/gen_old_profiles.py`: it learns what this release shipped, so the next one can say what is old.
4. Update `agents/status.md`.
5. In `CHANGELOG.md`, give the version its date, and check it says which profiles to import again and what
   testers should try again. The release notes start from that section, and end with the line
   `SHA-256 of SC-Telemetry-<version>.zip: <hash>`, the hash `package.ps1` printed. After uploading, check that
   GitHub shows the same SHA-256 for the file.
6. Publishing a GitHub release is the owner's decision. Ask first.

Keep the zip out of git. It belongs on the Releases page.

## Two licences, kept apart

| Part | Licence | Why |
|---|---|---|
| Everything except the line below | GPL-3.0 with an extra permission, see `README.md` | The author's choice: forks stay open. The permission (GPL section 7) lets it be shipped with the RSI files and SimHub's libraries |
| `bridge/proto`, `bridge/gen` | RSI Developer Terms, `bridge/RSI-LICENSE.txt` | Schema files from the Star Citizen SDK 5.0.4, and code generated from them |
| What `SC-Telemetry-Bridge.exe` carries inside it | Python, grpcio, protobuf, PyInstaller's bootloader, each its own | `tools/bridge_notices.py` writes their texts to `THIRD-PARTY-NOTICES.txt`, shipped next to the `.exe` |

What the RSI terms ask of this repo (read the file itself before relying on this):

- Free only: no fees, adverts, sponsorship or paid bundles.
- Ship the licence and notice with every copy, and identify changes.
- Say clearly that the project is independent and not endorsed.
- No game artwork or logos. This includes images in the README. The ship drawings are our own, made by hand.
- Telemetry stays on the player's own computer, or its connected devices, "unless the documentation expressly permits a specific transfer" (section 5).
  **So we do not ask players for recordings,** in any text, issue or message (the author, 2026-12-29). Developers asked CIG about sharing by choice
  ([issue 12](https://github.com/cig-oss/starcitizen-sdk/issues/12)), without an answer yet: read it again before each release. Until then, ask a tester
  what they saw and felt, and test with our own flights.

## Do not copy GPL code into this repo

Only the copyright owner can give the extra permission above. Code copied from another GPL project would cancel it.

## Screenshots

Take them in English. When the HUD, the page or the bridge window changes, retake its pictures: the tutorial inside
SimHub shows them too, in every language. A button named in the tutorial must read as in SimHub (its `Languages` folder).

Check every image before committing. The Ambient lights page shows the user's light names and Hue bridge id.
