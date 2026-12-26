"""bridge_words.py - the languages of the bridge window.

The same idea as the plugin's page (plugin/Words.cs): the English sentence in the code is what a translation is looked up by,
in lang/bridge/<code>.json. A text without a translation shows in English. The log stays in English: it goes into reports.
tools/check_words.py compares the files with the code: give T() the whole sentence, not a variable.
"""
import json
import os
import sys

ENGLISH = "en"
_current = {}


def folder():
    """The language files: inside the .exe (tools/build_bridge.ps1 puts them there), or in the repo."""
    inside = getattr(sys, "_MEIPASS", None)
    root = inside or os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    return os.path.join(root, "lang", "bridge")


def codes():
    """The languages there are, English first."""
    try:
        files = sorted(os.listdir(folder()))
    except OSError:
        files = []
    return [ENGLISH] + [name[:-5] for name in files if name.endswith(".json")]


def of_windows():
    """The two letters of the language Windows is shown in."""
    if sys.platform != "win32":
        return ENGLISH
    import ctypes
    import locale
    return locale.windows_locale.get(ctypes.windll.kernel32.GetUserDefaultUILanguage(), ENGLISH)[:2]


def pick(*wanted):
    """The first of these languages that we have, or English."""
    have = codes()
    return next((code for code in wanted if code in have), ENGLISH)


def use(code):
    """Changes the language of every text asked for from now on. A file that cannot be read leaves English."""
    global _current
    _current = {}
    if code == ENGLISH:
        return
    try:
        with open(os.path.join(folder(), code + ".json"), encoding="utf-8") as f:
            _current = json.load(f)
    except (OSError, ValueError):
        pass


def T(english, *values):
    """The text in the chosen language, with {0}, {1}... filled in."""
    text = _current.get(english, english)
    return text.format(*values) if values else text
