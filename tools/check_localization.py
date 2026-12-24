"""check_localization.py - checks the locale catalogs against English and against the code.

Checks:
  - every locales/*.ini has the same keys as locales/en.ini, no empty value, and the same {n} placeholders;
  - no key is defined twice in one catalog;
  - every key used in plugin/*.cs and bridge/*.py (literal Loc.T / i18n.t calls, plus the dynamic families
    listed in DYNAMIC_KEYS) exists in English;
  - reports keys no code uses, and how many values each other catalog changes from English (its coverage).
Uses the bridge's own parser (bridge/i18n.py), so the check and the window read the files the same way.

Run:  python tools/check_localization.py
"""
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, ".."))
sys.path.insert(0, os.path.join(ROOT, "bridge"))

import i18n  # noqa: E402

LOCALES = os.path.join(ROOT, "locales")
PLACEHOLDER = re.compile(r"\{(\d+)(?::[^}]*)?\}")
CS_CALL = re.compile(r'Loc\.T\("([A-Za-z0-9_.]+)"')
PY_CALL = re.compile(r'i18n\.t\("([A-Za-z0-9_.]+)"')

# Keys the code builds at run time instead of writing them out.
DYNAMIC_KEYS = (
    # Demo.cs: StageName, StageHint, StageExpected and the phase tag in TelemetryPage.
    ["demo.stage.%d.%s" % (n, part) for n in range(1, 11) for part in ("name", "hint", "expected")]
    + ["demo.phase." + phase for phase in ("align", "travel", "cooldown")]
    # TelemetryPage.cs: the quantum drive state shown on Live status.
    + ["page.quantum.state." + state for state in ("off", "idle", "aligning", "traveling", "cooldown")]
    # Loc.LanguageName and i18n.language_name: the selector's names, "auto" included.
    + ["language." + code for code in ("en", "ru", "auto")]
    # bridge_app.py: CLOSE_LABEL_KEYS maps the saved choice (ask/tray/stop) to these three.
    + ["bridge.close_label.ask", "bridge.close_label.tray", "bridge.close_label.stop"]
)


def read_catalog(path):
    """The key=value pairs and any duplicate keys of one .ini file, with the bridge's parser rules."""
    with open(path, encoding="utf-8-sig") as handle:
        text = handle.read()
    catalog = i18n.parse(text)
    seen, duplicates = set(), []
    for raw in text.splitlines():
        line = raw.strip()
        # The same rules as i18n.parse: blank lines and '#'/';' comments carry no key.
        if not line or line[0] in "#;" or "=" not in line:
            continue
        key = line.split("=", 1)[0].strip()
        if not key:
            continue
        if key in seen:
            duplicates.append(key)
        seen.add(key)
    return catalog, duplicates


def placeholders(value):
    """The numbered placeholders of a template, as strings: ['0', '2'] for '{0} ... {2:.1f}'."""
    return sorted(set(PLACEHOLDER.findall(value)))


def used_keys():
    """Every key the code refers to: literal Loc.T/i18n.t calls plus the dynamic families above."""
    keys = set(DYNAMIC_KEYS)
    plugin = os.path.join(ROOT, "plugin")
    for name in sorted(os.listdir(plugin)):
        if not name.endswith(".cs") or name == "Fields.g.cs":
            continue
        with open(os.path.join(plugin, name), encoding="utf-8") as handle:
            # "demo.stage." and the like are prefixes of keys built at run time (DYNAMIC_KEYS covers those).
            keys.update(key for key in CS_CALL.findall(handle.read()) if not key.endswith("."))
    bridge = os.path.join(ROOT, "bridge")
    for name in sorted(os.listdir(bridge)):
        # Tests talk about their own sample catalogs; i18n.py composes "language." + code itself.
        if not name.endswith(".py") or name.startswith("test_") or name == "i18n.py":
            continue
        with open(os.path.join(bridge, name), encoding="utf-8") as handle:
            keys.update(key for key in PY_CALL.findall(handle.read()) if not key.endswith("."))
    return keys


def main():
    problems = []
    catalogs = {}
    for name in sorted(os.listdir(LOCALES)):
        if not name.endswith(".ini"):
            continue
        code = name[:-4]
        catalog, duplicates = read_catalog(os.path.join(LOCALES, name))
        catalogs[code] = catalog
        for key in duplicates:
            problems.append("%s: duplicate key %s" % (name, key))
        for key, value in catalog.items():
            if not value.strip():
                problems.append("%s: empty value for %s" % (name, key))
    if "en" not in catalogs:
        print("locales/en.ini is missing")
        return 1
    english = catalogs["en"]
    # Every catalog must offer the same keys and the same placeholders as English.
    for code, catalog in sorted(catalogs.items()):
        if code == "en":
            continue
        for key in sorted(set(english) - set(catalog)):
            problems.append("%s: missing key %s (the UI would fall back to English)" % (code, key))
        for key in sorted(set(catalog) - set(english)):
            problems.append("%s: key %s is not in English" % (code, key))
        for key in sorted(set(catalog) & set(english)):
            if placeholders(catalog[key]) != placeholders(english[key]):
                problems.append("%s: placeholders differ for %s: %s vs %s"
                                % (code, key, placeholders(catalog[key]), placeholders(english[key])))
    used = used_keys()
    for key in sorted(used - set(english)):
        problems.append("used in code but missing from English: " + key)
    unused = sorted(set(english) - used)

    print("catalogs: " + ", ".join("%s=%d keys" % (code, len(catalog)) for code, catalog in sorted(catalogs.items())))
    print("keys used by the code (literal calls plus %d dynamic entries): %d" % (len(DYNAMIC_KEYS), len(used)))
    for code, catalog in sorted(catalogs.items()):
        if code == "en":
            continue
        translated = sum(1 for key in catalog if key in english and catalog[key] != english[key])
        print("%s: %d of %d values differ from English (%.1f%%); the rest are names kept as they are"
              % (code, translated, len(english), 100.0 * translated / len(english) if english else 0.0))
    if unused:
        print("keys defined but not used by the code: " + ", ".join(unused))
    if problems:
        print("\nPROBLEMS:")
        for problem in problems:
            print("  - " + problem)
        return 1
    print("every catalog matches English: keys, placeholders and no empty values: OK")
    print("every key used by the code exists in English: OK")
    return 0


if __name__ == "__main__":
    sys.exit(main())
