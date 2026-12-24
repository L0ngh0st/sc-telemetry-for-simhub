# Localization

The SimHub plugin and the Python bridge can speak more than one language. This document describes the
language files, how the language is chosen, what is translated, and how to add a language.
По-русски: [LOCALIZATION.ru.md](LOCALIZATION.ru.md).

**English is the default and the fallback.** An existing installation that never touches the language
selector looks exactly as it did before: the English catalog repeats the previous hard-coded texts.

## At a glance

| Path | What it is |
|---|---|
| [`locales/en.ini`](../locales/en.ini) | English catalog: the reference list of keys (254 keys) |
| [`locales/ru.ini`](../locales/ru.ini) | Russian catalog: the same 254 keys |
| [`locales/README.md`](../locales/README.md) | Short guide for translators |
| [`docs/TUTORIAL.md`](TUTORIAL.md) / [`docs/TUTORIAL.ru.md`](TUTORIAL.ru.md) | The Tutorial tab: English and Russian guides |
| [`docs/GAME_GLOSSARY.ru.md`](GAME_GLOSSARY.ru.md) | Russian glossary: game terms checked against the English `global.ini` and the VERSiKit Russian translation (reference only, not read at runtime) |
| [`plugin/Localization.cs`](../plugin/Localization.cs) | C# loader (`Loc`), parser, English fallback; no SimHub, no WPF |
| [`bridge/i18n.py`](../bridge/i18n.py) | Python loader, parser, English fallback; only the standard library |
| [`tools/check_localization.py`](../tools/check_localization.py) | Checks catalog parity, placeholders, empty values and that every key used in code exists |

There is **one shared set of language files** for both halves of the project. No new Python or NuGet
package, no network access, no generated binary.

## File format: plain `key=value`, like Star Citizen's `global.ini`

The format follows the spirit of the game's `Data\Localization\<lang>\global.ini`: a UTF-8 text file
of `key=value` pairs that anyone can edit in Notepad, Notepad++, VS Code or a translation tool.

```ini
# Panel headings and demo texts
; Lines starting with '#' or ';' are comments.
page.demo.start=Start demo
page.demo.running_now=Demo running: sample data is reaching SimHub. Now stage {0} of {1}. {2}.
page.build.footer=Test without the game: the Demo tab moves all of these values. Every name, with its type, is in docs\PROPERTIES.md of the download.
```

Rules, implemented identically by `Loc.Parse` (C#) and `i18n.parse` (Python):

- **UTF-8**, one entry per line. A byte-order mark is allowed and ignored. CRLF and LF both work.
- `key=value`: the **first** `=` splits the line. Both sides are trimmed of surrounding whitespace.
  The value may contain `=`, `#`, `;`, `\`, quotes and any non-ASCII text exactly as written.
- Blank lines are ignored. A line whose first non-space character is `#` or `;` is a comment.
  There are no inline comments: `a=b # c` has the value `b # c`.
- A line without `=` is ignored. A key is `[A-Za-z0-9_.]` by convention (dots group keys by screen).
  **Never translate, rename or re-case a key**: the code looks it up.
- A later duplicate key replaces an earlier one. `tools/check_localization.py` treats duplicates as errors.
- No sections (`[section]` is not special), no quoting, no escape sequences and no multi-line values.
  An empty value is allowed by the parser but the checker rejects it as a likely mistake.
- **Placeholders** are `{0}`, `{1}`, … in the same order as the English value; a few log lines also use
  Python format specs such as `{1:02d}` or `{2:.2f}`. Copy them verbatim. The checker compares the set
  of placeholder numbers in every language with English. If a placeholder is broken or missing, the
  program shows the template as written instead of throwing.

This is the game's *style* of language file, not a drop-in parser for the game's own `global.ini`:
different keys, and game-only syntax is not supported. The project never reads or modifies the game's
files at runtime, and does not distribute them. The Russian game terms were checked by hand against
the game's `global.ini`; the short table and sources are in
[GAME_GLOSSARY.ru.md](GAME_GLOSSARY.ru.md), while the game files themselves are not part of the
repository or the download.

## How the files reach the program

- **Plugin (C#)**: `SCTelemetry.csproj` embeds `locales/*.ini` into the DLL as manifest resources
  `locales/<code>.ini`. Nothing has to be copied next to `SCTelemetryUnofficial.dll`. `Loc` reads the
  embedded resources once, caches each catalog and keeps English as the fallback. The list of languages
  in the selector is discovered from those embedded resources, so a new `locales/<code>.ini` appears
  automatically after a rebuild.
- **Tutorial**: `docs/TUTORIAL*.md` is embedded by wildcard; a translation is `docs/TUTORIAL.<code>.md`
  (for example `docs/TUTORIAL.ru.md`). `TutorialPage` looks for `TUTORIAL.<current language>.md` and
  uses `TUTORIAL.md` when there is no translation. Pictures are shared and still embedded as `images/…`.
  The Start-here tab's tutorial links use the English guide's anchors (for example `4-ambient-lights`);
  `OpenAnchor` falls back to the English heading's anchor and opens the section at the same position, so
  a translated guide must keep the same sections in the same order. The English guide is the reference.
- **Bridge (Python)**: `bridge/i18n.py` reads the same repo-root `locales/*.ini` when run from source.
  `tools/build_bridge.ps1` packs `locales/` into the one-file `.exe` (`--add-data`), where
  `sys._MEIPASS/locales` is used; `tools/package.ps1` copies `locales/` into the release zip, so the
  Python sources in `bridge/` also work from the unpacked zip. `SC_BRIDGE_LOCALES_DIR` overrides the
  folder (tests and developers). No third-party module is used.

## Choosing a language

### SimHub plugin page

The selector is in the **header of the SC Telemetry page**, visible on every tab; the project has no
separate SimHub settings dialog (the theme and bridge options live on this page too). Its entries are
the native names of the shipped catalogs followed by **Auto (Windows)**:

- `English` — the default;
- `Русский`;
- `Auto (Windows)` / `Авто (язык Windows)` — follows the Windows interface language
  (`CultureInfo.CurrentUICulture`); if that language has no catalog, English is used.

The choice is saved with SimHub's common plugin settings under the key `Language`
(`LanguageSettings` in `plugin/Localization.cs`, read in `SCTelemetry.Init`). It survives a SimHub
restart and a plugin update. Changing it builds the page again immediately, including the Tutorial
tab; a running demo keeps running, because the plugin owns it. The Demo stages, table labels, tooltips, bridge/receiver status
lines and the tutorial follow the new language. The language names in the selector come from the
catalogs (`language.<code>`), so a new language needs `language.<code>=…` in `en.ini` to have a
readable name in an English UI.

### Bridge window

The bridge window header has its own selector with the same entries. The choice is stored as
`"language": "en" | "ru" | "auto"` in `%APPDATA%\SC Telemetry for SimHub\bridge-settings.json`,
next to the existing close choice. Older settings files without the field load as English. The window
updates every text at once; the tray menu, the "What to do when closing" dialog, the `--forget`
message and the status lines use the current language as well. Log lines already printed stay in the
language they were written in.

For one run, the environment variable `SC_BRIDGE_LANG` (`en`, `ru` or `auto`) overrides the saved
choice. `SC_BRIDGE_LOCALES_DIR` points the bridge at another folder of `.ini` files (mainly for tests).
Regional codes such as `ru-RU` are reduced to their primary language.

### What "Auto (Windows)" means here

- C#: `CultureInfo.CurrentUICulture.TwoLetterISOLanguageName`, with `-`/`_` region codes reduced to
  the primary language. No catalog for that language → English.
- Python: on Windows, `kernel32.GetUserDefaultUILanguage()` (mapped primary ids: `0x09` → `en`,
  `0x19` → `ru`); otherwise `LC_ALL`/`LC_MESSAGES`/`LANG` or `locale.getlocale()`. No catalog → English.

Auto is only a resolver: if it picks a language, the selector still lists the concrete catalogs and
the default remains English.

### What is *not* a language selector

- `profiles/dashboard/src/tunnel.html` is a text-free canvas animation (the quantum tunnel); it has no
  UI text to translate.
- The HUD and the ShakeIt / ambient-light profiles are SimHub files with their own embedded English
  labels; see the limitations below.

## Fallback and failure behaviour

Order for every lookup: **selected catalog → English catalog → the key itself**.

- A missing key never throws and never leaves a blank label: the key is shown (for example
  `page.demo.start`), which makes the gap obvious in a screenshot or a bug report. The background
  receiver thread and the bridge thread are safe: the current catalog is an immutable dictionary
  swapped under a lock, and `i18n` keeps a whole dictionary per language.
- A missing language file or unknown code (`de`, `klingon`, `ru-RU` before a `ru` catalog existed)
  resolves to English; the selector stays usable.
- A broken placeholder returns the template as written (`Page error: {1}`), never an exception on
  SimHub's window thread.
- Empty values are the only "valid but wrong" case the parser accepts; `tools/check_localization.py`
  fails on them, on duplicate keys, on missing/extra keys against English, on placeholder differences
  and on a key used in code but absent from English.

## Coverage

Catalogs: **254 keys in `en.ini`, 254 keys in `ru.ini`**. In Russian, **249 of 254 values differ from
English**; the five identical values are the native names `language.en=English`, `language.ru=Русский`,
the label `page.demo.before.hud.label=HUD`, the numeric format `page.demo.stage_title={0}. {1}` and the
product name `status.simhub.label=SimHub`.

| Surface | Keys in catalog | Russian |
|---|---|---|
| Plugin page: Start here, Demo (Before you watch included), Live status, Build your own, all demo stages, themes, tutorial chrome | 175 | translated; `{0}. {1}` is format only, `HUD` kept |
| Plugin shell: receiver state and bridge launcher status | 12 | translated |
| Language selector names | 4 | native names kept (`English`, `Русский`); label and "Auto" translated |
| Bridge window, tray, close dialog, status lines, messages and log lines | 63 | translated; `SimHub` kept |

- **Tutorial**: `docs/TUTORIAL.ru.md` translates the whole guide (all 14 sections of the English file:
  introduction, installation, pages 1–8, property reference, documentation, troubleshooting), with
  the same Markdown subset that `TutorialPage` renders. The 16 screenshots are shared and still show
  the English SimHub interface from version 0.3.1; their captions are translated.
- **Plugin (C#)**: `TelemetryPage.cs` (all tabs, cards, buttons, demo stage names/hints/expected
  values, tables, warnings), `TutorialPage.cs` (menu, next button, links, copy feedback), `Themes.cs`
  (selector texts; maker names stay), `Demo.cs` (stage texts now come from the catalog; phase codes
  are translated by the page), `Receiver.cs` and `BridgeLauncher.cs` (status lines), `SCTelemetry.cs`
  (language setting and its persistence). The texts 0.3.1 added are in the same catalogs: Before you
  watch and its three lines, the demo's self-stop sentences, the unreached-value dash text and the
  reordered Start here steps. `Effects.cs`, `Frame.cs`, `GamePacket.cs`, `Logo.cs`,
  `PageStyle.cs`, `GameFeed.cs` contain no player-facing UI text: they hold effect timing, parsing,
  binary packet fields, drawing and technical logs.
- **Bridge (Python)**: `bridge_app.py` (window, buttons, tray, close dialog, recording line, forget
  message), `bridge_session.py` (four status lines and all their states, passphrase messages),
  `sc_official_bridge.py` (log lines shown by Show log), `recording.py` (recording error lines).
- **Tests added**: `plugin.Tests/LocalizationTests.cs` (parser, fallback, placeholders, language
  switching, catalog parity, auto) and `LocalizationTests` in `bridge/test_bridge.py` (parser,
  fallback, catalog parity, status lines, session and log messages, saved choice). The existing
  bridge tests still expect English and reset the language in `tearDown`.

### On purpose: not translated

- **SimHub plugin log lines** (`SimHub.Logging.Current.Info/Warn`, for example
  `SC Telemetry 0.3.1: starting, UDP 127.0.0.1:61710` and `could not add Star Citizen`) stay in English:
  the README and tutorial quote them for troubleshooting and they are what bug reports attach.
- **The generated profiles**: `profiles/dashboard/SC-Telemetry-dashboard.simhubdash`,
  `profiles/dashboard/SC-Telemetry-dashboard.djson`, the ShakeIt `.siprofile` and the ambient-light
  `.ledsprofile` are generated / import-ready SimHub files. Their own labels (HUD `Main`, `Systems`,
  `Quantum`, `Flight`, `Combat`, `NO SIGNAL`, `CONTACT LOST`; ShakeIt effect names such as
  `Speed rumble`, `Hull hit`; the profile display names) are embedded in those files and stay English.
  The plugin's Start-here texts translate the descriptive parts while keeping the profile names and
  effect names so they still match what SimHub shows. `tools/build_dashboard.py` would have to grow a
  per-language build producing a second `.simhubdash`; that was not done here because the generated
  files must not be edited by hand and verifying a new 12 MB dashboard against SimHub was not
  possible without SimHub installed. The same goes for the ShakeIt and lights profiles.
- **Technical values**: property names (`SCTelemetry.*`), JSON keys, enum values and hit sides
  (`front`, `back`, `left`, `right` are read by profiles), the SimHub game id/title
  `Star Citizen (SC Telemetry, unofficial)`, the plugin's own SimHub name and menu title
  `SC Telemetry (unofficial)` / `SC Telemetry` (compile-time attributes and the brand), `StarCitizen.simdef`, bridge/credential names
  (`SC Telemetry for SimHub/game telemetry passphrase`), process and window class names, file and
  folder names, units (`%`, `km`), ship and manufacturer names.
- **Screenshots**: the embedded tutorial images are the existing English ones.
- **Developer tooling**: console output of `tools/*.py`, `tools/*.ps1` and Python exception messages
  that are never shown in the window (`passphrase_store.py`'s non-Windows error, for example).
  `passphrase_store.py`'s Credential Manager comment stays English (it is metadata, not UI).
- **Tests and comments** stay English.

## Adding or improving a language

1. Copy `locales/en.ini` to `locales/<code>.ini` (ISO 639-1 primary code: `de`, `fr`, `es`, `pt`, …).
   Translate the **values** only. Add `language.<code>=<native name>` to `en.ini` (and to the other
   catalogs) so the selector shows e.g. `Deutsch` instead of `de` in every UI. Keep `language.en=English`
   and `language.ru=Русский` as they are. Keep every key and every `{n}` placeholder.
2. Optional, for the Tutorial tab: copy `docs/TUTORIAL.md` to `docs/TUTORIAL.<code>.md`, translate it,
   keep the same `##` sections in the same order and the same Markdown subset. No code or `.csproj`
   change is needed (the wildcard picks it up). A missing tutorial translation simply stays English.
3. Rebuild. Both programs discover the catalog by file name; the selector lists it from then on.
   (Python from source needs no build; `tools/build_bridge.ps1` packs `locales/` into the `.exe`.)
4. Run the checks: `python tools/check_localization.py`, `python bridge/test_bridge.py`,
   `dotnet test plugin.Tests`; then `dotnet build plugin/SCTelemetry.csproj -c Release` (needs SimHub)
   and `pwsh tools/package.ps1 -Python <python.exe>` for a release. The localization tests assume the
   shipped catalogs have identical key sets; a half-finished catalog can still be tested locally, but
   the checker will report the gaps.
5. New user-facing strings added later go into `locales/en.ini` first, then into every other catalog.
   `tools/check_localization.py` fails the PR check until the keys match.

A translation is a normal contribution under the project's licence. Do not rename keys, do not touch
code you do not need to, keep the licence and credit notices, and do not add a dependency for
localization: none is needed.

## Request to the maintainers

This localization was prepared in a branch as a PR proposal for `L0ngh0st/sc-telemetry-for-simhub`.
It keeps the GPL-3.0 licence and every existing notice (the RSI licence/notice of the schema stays
apart, as described in `README.md`); it adds no packages, sends nothing anywhere and changes no
behavior in English. The proposal is:

- shared, game-style `locales/<code>.ini` files with English as the fallback and a Python/C# parser
  that both read the same text — no third-party localization library;
- a language selector with default English saved in SimHub's plugin settings and in the bridge's
  `bridge-settings.json`, plus `Auto (Windows)` and `SC_BRIDGE_LANG` for the bridge;
- Russian translations of the plugin page, the tutorial, the bridge window and its log, tests, a
  checker and these documents.

Please merge it under GPL-3.0; translators can then add their language by adding one `.ini` file (and
optionally one `TUTORIAL.<code>.md`). If you prefer a different selector location or directory name,
the loader is small: `plugin/Localization.cs` and `bridge/i18n.py` are the only places that know the
folder and the resource names. The generated HUD/ShakeIt/lights profile texts are deliberately out of
scope for this change (see above) and remain open for a separate, SimHub-tested change.

## Running the checks and tests

```powershell
python tools/check_localization.py      # keys, placeholders, empty values, unused/missing keys, coverage
python bridge/test_bridge.py            # bridge tests incl. LocalizationTests (39 tests)
python tools/check_paths.py             # unchanged property/path checks
dotnet test plugin.Tests -c Release      # plugin.Tests incl. LocalizationTests (52 tests), no SimHub needed
dotnet build plugin/SCTelemetry.csproj -c Release   # full plugin: needs SimHub's DLLs (not available here)
```

`tools/check_localization.py` is part of `.github/workflows/checks.yml`. The full plugin build still
needs SimHub installed; `plugin.Tests` compiles the language-independent files plus
`Localization.cs` and the catalogs without it.
