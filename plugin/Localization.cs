// Localization.cs - the plugin's language files (locales/*.ini, built into the DLL) and the current language.
// Plain UTF-8 key=value in the spirit of Star Citizen's Data\Localization\<lang>\global.ini.
// English is the fallback for every missing key, and a missing key never throws: it reads as the key itself.
// No SimHub and no WPF here, so plugin.Tests exercises the parser, the fallback and the language choice.
// See docs/LOCALIZATION.md for the format and how to add a language.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace StarCitizenTelemetry
{
    /// Saved with SimHub's plugin settings: the language chosen in the page header. English unless changed.
    public class LanguageSettings
    {
        public string Language = Loc.English;
    }

    /// The plugin's own texts. One catalog per language (locales\<code>.ini, embedded in this DLL).
    public static class Loc
    {
        public const string English = "en";
        public const string Russian = "ru";
        /// Follow Windows' UI language. Not a catalog of its own.
        public const string Auto = "auto";
        public const string DefaultChoice = English;

        const string Prefix = "locales/";
        const string Suffix = ".ini";

        static readonly object gate = new object();
        static readonly Dictionary<string, Dictionary<string, string>> catalogs =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        static Dictionary<string, string> current = new Dictionary<string, string>(StringComparer.Ordinal);
        static readonly Dictionary<string, string> english = ParseResource(English);
        static string[] languages;
        static string choice = DefaultChoice;
        static string language = English;

        /// The saved choice: "en", "ru", "auto" (or another catalog's code). Unknown codes read as English.
        public static string Choice { get { lock (gate) return choice; } }

        /// The catalog in use now: "en" or "ru". Never "auto".
        public static string Language { get { lock (gate) return language; } }

        /// The codes that ship a catalog, English first. "auto" is not included.
        public static string[] Languages
        {
            get { lock (gate) { EnsureLanguages(); return (string[])languages.Clone(); } }
        }

        /// The choices of the language selector: every catalog's code, then "auto".
        public static string[] Choices
        {
            get
            {
                string[] known = Languages;
                var all = new string[known.Length + 1];
                Array.Copy(known, all, known.Length);
                all[known.Length] = Auto;
                return all;
            }
        }

        /// Picks the catalog from a saved choice. "auto" follows Windows' UI language; a language without a
        /// catalog falls back to English. Returns the catalog now in use.
        public static string Use(string wanted)
        {
            string code = Normalize(wanted);
            if (code.Length == 0) code = DefaultChoice;
            lock (gate)
            {
                EnsureLanguages();
                string resolved = code == Auto ? FromCulture(CultureInfo.CurrentUICulture) : code;
                if (!HasLanguage(resolved)) resolved = English;
                current = Catalog(resolved);
                choice = code;
                language = resolved;
                return resolved;
            }
        }

        /// The text for a key in the language in use: its catalog first, then English, then the key itself.
        public static string T(string key)
        {
            lock (gate) return Lookup(current, english, key);
        }

        /// Same as T(key), with {0}, {1}... filled from args. A broken template never throws at the user:
        /// it is returned as written. Formatting uses the current culture (decimal separators and the like).
        public static string T(string key, params object[] args)
        {
            string template;
            lock (gate) template = Lookup(current, english, key);
            return Format(template, args);
        }

        /// Fills {0}, {1}... in a template. No arguments, or a broken template, returns the template as written:
        /// a typo in a translation must never throw on SimHub's window thread.
        public static string Format(string template, params object[] args)
        {
            if (template == null) return "";
            if (args == null || args.Length == 0) return template;
            try { return string.Format(CultureInfo.CurrentCulture, template, args); }
            catch (FormatException) { return template; }
        }

        /// The keys of a language's catalog, sorted (for translations, checks and tests). Unknown code: English.
        public static string[] Keys(string code)
        {
            lock (gate)
            {
                EnsureLanguages();
                string normalized = Normalize(code);
                if (!HasLanguage(normalized)) normalized = English;
                var keys = new List<string>(Catalog(normalized).Keys);
                keys.Sort(StringComparer.Ordinal);
                return keys.ToArray();
            }
        }

        /// The rule T uses: the key's text in the catalog, else in the fallback, else the key itself.
        /// A null catalog or key is harmless. Public so plugin.Tests can check the fallback directly.
        public static string Lookup(Dictionary<string, string> catalog, Dictionary<string, string> fallback, string key)
        {
            if (key == null) return "";
            string value;
            if (catalog != null && catalog.TryGetValue(key, out value)) return value;
            if (fallback != null && fallback.TryGetValue(key, out value)) return value;
            return key;
        }

        /// The name of a language as written in the locale files, for the selector. Falls back to the code.
        public static string LanguageName(string code)
        {
            string normalized = Normalize(code);
            string key = "language." + normalized;
            string name = T(key);
            return name == key ? normalized : name;
        }

        /// Reads key=value lines: UTF-8 text already decoded. '#' or ';' start a comment line, blank lines are
        /// ignored, the first '=' splits key and value, both are trimmed. A line without '=' is ignored, and a
        /// later duplicate key replaces an earlier one. No escapes, no sections, no inline comments: values may
        /// hold '=', '#', ';' and non-ASCII text as written.
        public static Dictionary<string, string> Parse(TextReader reader)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            if (reader == null) return map;
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                int start = 0;
                // A byte order mark, if it survived decoding, sits before the first key.
                if (line.Length > 0 && line[0] == '\uFEFF') start = 1;
                while (start < line.Length && char.IsWhiteSpace(line[start])) start++;
                if (start >= line.Length) continue;
                char first = line[start];
                if (first == '#' || first == ';') continue;
                int equals = line.IndexOf('=', start);
                if (equals < 0) continue;
                string key = line.Substring(start, equals - start).Trim();
                if (key.Length == 0) continue;
                map[key] = line.Substring(equals + 1).Trim();
            }
            return map;
        }

        /// Reads key=value lines from a string (tests and tools).
        public static Dictionary<string, string> Parse(string text)
        {
            if (text == null) return new Dictionary<string, string>(StringComparer.Ordinal);
            using (var reader = new StringReader(text)) return Parse(reader);
        }

        static string Normalize(string code)
        {
            if (string.IsNullOrEmpty(code)) return "";
            string text = code.Trim().ToLowerInvariant();
            int cut = text.IndexOfAny(new[] { '-', '_' });
            if (cut > 0) text = text.Substring(0, cut);
            return text;
        }

        static string FromCulture(CultureInfo culture)
        {
            string code = culture == null ? "" : Normalize(culture.TwoLetterISOLanguageName);
            return HasLanguage(code) ? code : English;
        }

        /// The codes of the embedded catalogs. Called under gate.
        static void EnsureLanguages()
        {
            if (languages != null) return;
            var found = new List<string>();
            try
            {
                foreach (string name in typeof(Loc).Assembly.GetManifestResourceNames())
                {
                    if (name == null || !name.StartsWith(Prefix, StringComparison.Ordinal)) continue;
                    if (!name.EndsWith(Suffix, StringComparison.OrdinalIgnoreCase)) continue;
                    string code = Normalize(name.Substring(Prefix.Length, name.Length - Prefix.Length - Suffix.Length));
                    if (code.Length > 0 && code != Auto && !found.Contains(code)) found.Add(code);
                }
            }
            catch (Exception)
            {
                // Without readable resources English still works: its catalog is already loaded (or empty).
            }
            found.Sort(StringComparer.Ordinal);
            // English is the fallback, so it is listed first even if its resource were missing.
            found.Remove(English);
            found.Insert(0, English);
            languages = found.ToArray();
        }

        /// True when the code has a catalog. Called under gate.
        static bool HasLanguage(string code)
        {
            return Array.IndexOf(languages, code) >= 0;
        }

        /// The catalog for a code, loaded once. Called under gate.
        static Dictionary<string, string> Catalog(string code)
        {
            Dictionary<string, string> catalog;
            if (catalogs.TryGetValue(code, out catalog)) return catalog;
            catalog = ParseResource(code);
            catalogs[code] = catalog;
            return catalog;
        }

        static Dictionary<string, string> ParseResource(string code)
        {
            using (Stream stream = typeof(Loc).Assembly.GetManifestResourceStream(Prefix + code + Suffix))
            {
                if (stream == null) return new Dictionary<string, string>(StringComparer.Ordinal);
                using (var reader = new StreamReader(stream, Encoding.UTF8, true)) return Parse(reader);
            }
        }
    }
}
