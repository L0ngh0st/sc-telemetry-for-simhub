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

Then **[go through the questions and answers](#questions-and-answers)**: an answer can change what the release says, or what it ships.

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
7. Once it is out, tell the people it answers: [questions and answers](#questions-and-answers), the last part.

Keep the zip out of git. It belongs on the Releases page.

## Questions and answers

Part of every release, before it and after it. A question left open costs a tester's trust, and an answer nobody read can make a release say something wrong.

**Before: read both directions, in every place.**

| Place | Who waits for us | Whom we wait for |
|---|---|---|
| Our GitHub: issues and pull requests, open and recently closed | Testers, translators | The same people: what we asked them |
| [Our Spectrum thread](https://robertsspaceindustries.com/spectrum/community/SC/forum/50172/thread/wip-sc-telemetry-unofficial-plugin-for-simhub), the replies under each reply too | Players | Players |
| [The game's SDK](https://github.com/cig-oss/starcitizen-sdk/issues) on GitHub, and Ask The Devs on Spectrum | | CIG: our own questions, and those of others on the same subject |
| [SimHub's GitHub](https://github.com/SHWotever/SimHub/issues?q=star+citizen) | Players who look for Star Citizen there | SimHub's author |

- Look for a CIG answer beyond the thread where we asked: it often comes under someone else's question, in a chat room, or for all questions at once.
  Spectrum's search has a filter by author.
- For each person, note one of three: **answered**, **we owe an answer**, **we wait for theirs**. A promise counts as an answer we owe ("I'll tell you when it is out"),
  and so does a cause found later: the first answer may have been only a request to test.
- Correct what an answer changes: the known limits, the tested table, [the game's gaps](versions-and-schema.md#gaps-in-what-the-game-sends), the licence section below.
- Read our older posts again. A sentence that was true for the last version can be wrong for this one.

**After: tell them.** Answer where each person asked, under their own message, so that they are notified. Say what changed from their report, how to update, and what
to try. Say plainly what is still not solved, and keep that issue open. The owner reads each text and decides to post it.

*The case that taught it (0.8.0, 2026-12-29):* the check came after the release. A tester still waited for the promised "it is out", and a player still believed that
their own ship was why gunfire stayed silent, four days after we had asked them for a test. Our first post still said that every effect starts off, and asked for recordings.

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
  ([issue 12](https://github.com/cig-oss/starcitizen-sdk/issues/12)), without an answer yet (read on 2027-01-01): read it again before each release. Until then, ask a tester
  what they saw and felt, and test with our own flights.

## Do not copy GPL code into this repo

Only the copyright owner can give the extra permission above. Code copied from another GPL project would cancel it.

## Screenshots

Take them in English. When the HUD, the page or the bridge window changes, retake its pictures: the tutorial inside
SimHub shows them too, in every language. A button named in the tutorial must read as in SimHub (its `Languages` folder).

Capture SimHub's own window (`PrintWindow`), never a part of the screen: another program's window can lie on top without a
screenshot tool showing it. It happened on 2026-12-31, and looking at the pictures before the commit caught it.
An open list and the tutorial's small window are windows of their own: print each one, and lay it at its place on SimHub's.

Pictures taken before a release show the number in the title. Take them with a build made outside the repo whose only change is the number of the
release they are for, and say so in the pull request. Retake a picture if its page changes again before that release.

Check every image before committing. The Ambient lights page shows the user's light names and Hue bridge id.
