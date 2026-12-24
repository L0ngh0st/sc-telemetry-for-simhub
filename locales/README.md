# Language files / Языковые файлы

`<code>.ini` holds the plugin's and the bridge's own texts. `en.ini` is the reference; `ru.ini` is the
Russian translation. Both programs read these files: the SimHub plugin embeds them in its DLL, the
Python bridge reads them from this folder (and `tools/build_bridge.ps1` packs them into the `.exe`).

**Format** — plain UTF-8 `key=value`, in the spirit of Star Citizen's `Data\Localization\<lang>\global.ini`:
whole-line comments start with `#` or `;`; the first `=` splits key and value; values may contain `=`,
`#`, `;` and any Unicode text; keys are never translated. `{0}`, `{1}`… must stay, in the same order as in
English. No sections, no escaping, no multi-line values. See [`docs/LOCALIZATION.md`](../docs/LOCALIZATION.md)
for the full format, the fallback, the language selector and what is not translated
(по-русски: [`docs/LOCALIZATION.ru.md`](../docs/LOCALIZATION.ru.md)).

**Before a pull request:**

```powershell
python tools/check_localization.py   # same keys as English, placeholders, no empty values, every used key defined
python bridge/test_bridge.py
dotnet test plugin.Tests -c Release
```

**Add a language (for example German):**

1. Copy `en.ini` to `de.ini` and translate the values only. Add `language.de=Deutsch` to `en.ini` and
   `de.ini` (the selector shows that name; without it the code `de` is shown).
2. Optionally copy `docs/TUTORIAL.md` to `docs/TUTORIAL.de.md` and translate it, keeping the same `##`
   sections in the same order. The build embeds `docs/TUTORIAL*.md` automatically.
3. Rebuild. The selector lists every catalog found by its file name; no code change is needed.
4. Run the checks above. Do not rename keys and keep the GPL-3.0 licence and notices.

**Новый язык:** скопируйте `en.ini` в `<код>.ini`, переведите только значения, добавьте
`language.<код>=<родное название>` в `en.ini` и в новый файл; при желании переведите
`docs/TUTORIAL.md` в `docs/TUTORIAL.<код>.md` с теми же разделами в том же порядке. Пересоберите,
затем `python tools/check_localization.py`. Ключи не переименовывайте, лицензию и уведомления
сохраняйте.
