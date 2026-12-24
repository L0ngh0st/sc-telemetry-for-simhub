"""i18n.py - the bridge's language files (locales/*.ini) and the language it speaks.

Plain UTF-8 key=value in the spirit of Star Citizen's Data\\Localization\\<lang>\\global.ini: '# ' or ';'
start a comment line, the first '=' splits key and value, and keys are never translated. English is the
fallback for every missing key; a missing key never throws and simply reads as the key itself.

No third-party packages: the parser and the catalog lookup live here. The same files are read by the
SimHub plugin (plugin/Localization.cs), so both halves of the project share one translation.
See docs/LOCALIZATION.md for the format, how to add a language, and where the language is chosen.

Language choice, in order:
  SC_BRIDGE_LANG environment variable ("en", "ru" or "auto"), when set;
  the window's settings file ("language": "en" | "ru" | "auto"), default English;
  "auto" follows the Windows interface language and falls back to English when there is no catalog.
"""
import locale as _locale
import os
import sys

ENGLISH = "en"
AUTO = "auto"
DEFAULT_CHOICE = ENGLISH
_FOLDER = "locales"


def _bridge_folder():
    return os.path.dirname(os.path.abspath(__file__))


def locales_dir():
    """Where the .ini catalogs are. Tests can point SC_BRIDGE_LOCALES_DIR somewhere else."""
    override = os.environ.get("SC_BRIDGE_LOCALES_DIR")
    if override:
        return override
    # PyInstaller one-file build: tools/build_bridge.ps1 packs locales/ into the .exe; it unpacks in _MEIPASS.
    bundle = getattr(sys, "_MEIPASS", None)
    if bundle:
        return os.path.join(bundle, _FOLDER)
    # Source checkout, or the bridge source copied into the release zip: <root>/bridge/i18n.py -> <root>/locales.
    return os.path.join(os.path.dirname(_bridge_folder()), _FOLDER)


def normalize(code):
    """'ru-RU', 'RU_ru' -> 'ru'; 'auto' stays 'auto'; empty stays empty. Unknown codes stay as they are
    and are treated as English by the caller, which has no catalog for them."""
    if not code:
        return ""
    text = str(code).strip().lower()
    for mark in ("-", "_"):
        cut = text.find(mark)
        if cut > 0:
            text = text[:cut]
    return text


def parse(text):
    """key=value lines -> dict. The first '=' splits; both sides are trimmed; blank lines and lines
    starting with '#' or ';' are skipped; a line without '=' is ignored; a later duplicate key wins.
    Values may hold '=', '#', ';' and any non-ASCII text as written. No escapes, no sections."""
    result = {}
    if not text:
        return result
    if text.startswith("\ufeff"):
        text = text[1:]
    for raw in text.splitlines():
        line = raw.strip()
        if not line or line[0] in "#;":
            continue
        if "=" not in line:
            continue
        key, value = line.split("=", 1)
        key = key.strip()
        if key:
            result[key] = value.strip()
    return result


def auto_language():
    """The language of the Windows interface (or the POSIX locale), as a primary code, or ''."""
    if sys.platform == "win32":
        try:
            import ctypes
            langid = ctypes.windll.kernel32.GetUserDefaultUILanguage() & 0x3FF
            # Primary language ids: English (LANG_ENGLISH) and Russian (LANG_RUSSIAN).
            code = {0x09: "en", 0x19: "ru"}.get(langid, "")
            if code:
                return code
        except (AttributeError, OSError, ValueError):
            pass
    for name in ("LC_ALL", "LC_MESSAGES", "LANG"):
        value = os.environ.get(name)
        if value:
            code = normalize(value.split(".")[0])
            if code and code not in ("c", "posix"):
                return code
    try:
        code = normalize(_locale.getlocale()[0] or "")
    except (ValueError, TypeError):
        code = ""
    return code


class Translator:
    """One catalog in use and English beside it as the fallback."""

    def __init__(self, directory=None, choice=DEFAULT_CHOICE):
        self.directory = directory or locales_dir()
        self._catalogs = {}
        self.english = self._load(ENGLISH)
        self.languages = self._discover()
        self.current = self.english
        self.choice = DEFAULT_CHOICE
        self.language = ENGLISH
        self.set_choice(choice)

    def _load(self, code):
        if code in self._catalogs:
            return self._catalogs[code]
        path = os.path.join(self.directory, code + ".ini")
        try:
            with open(path, encoding="utf-8-sig") as handle:
                catalog = parse(handle.read())
        except OSError:
            catalog = {}
        self._catalogs[code] = catalog
        return catalog

    def _discover(self):
        """The codes that have a catalog in the folder, English first. Missing folder: English only."""
        found = []
        try:
            names = os.listdir(self.directory)
        except OSError:
            names = []
        for name in names:
            if not name.lower().endswith(".ini"):
                continue
            code = normalize(name[:-4])
            if code and code != AUTO and code not in found:
                found.append(code)
        found.sort()
        if ENGLISH in found:
            found.remove(ENGLISH)
        found.insert(0, ENGLISH)
        return found

    def choices(self):
        """The selector's values: every catalog's code, then 'auto'."""
        return list(self.languages) + [AUTO]

    def resolve(self, choice):
        """The catalog code for a choice: 'auto' asks the system; anything unknown is English."""
        code = normalize(choice)
        if code == AUTO:
            code = auto_language()
        return code if code in self.languages else ENGLISH

    def set_choice(self, choice):
        """Use this choice from now on. Returns the catalog in use ('en' or 'ru')."""
        code = normalize(choice) or DEFAULT_CHOICE
        self.choice = code
        self.language = self.resolve(code)
        self.current = self._load(self.language)
        return self.language

    def t(self, key, *args, **kwargs):
        """The text for a key: this language first, then English, then the key itself. {0}, {1}...
        are filled with str.format; a broken placeholder returns the template as written instead of raising."""
        template = self.current.get(key)
        if template is None:
            template = self.english.get(key, key)
        if not args and not kwargs:
            return template
        try:
            return template.format(*args, **kwargs)
        except (IndexError, KeyError, ValueError):
            return template

    def language_name(self, code):
        """A language's own name for the selector ('English', 'Русский'), else the code."""
        key = "language." + normalize(code)
        name = self.t(key)
        return normalize(code) if name == key else name


_translator = None


def translator():
    """The process-wide translator, created on first use with the default folder and English."""
    global _translator
    if _translator is None:
        _translator = Translator()
    return _translator


def configure(choice):
    """Switch the language for this process (the window calls this when the selector changes)."""
    return translator().set_choice(choice)


def reset(directory=None, choice=DEFAULT_CHOICE):
    """Start again from defaults (tests, and a window built more than once in one process)."""
    global _translator
    _translator = Translator(directory, choice)
    return _translator


def t(key, *args, **kwargs):
    return translator().t(key, *args, **kwargs)


def choices():
    return translator().choices()


def languages():
    return list(translator().languages)


def language_name(code):
    return translator().language_name(code)


def current_language():
    return translator().language


def current_choice():
    return translator().choice
