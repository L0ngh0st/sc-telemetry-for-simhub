// The page's languages. The English sentence in the code is also what a translation is looked up by, so:
//   a text without a translation shows in English;
//   a text whose English changes shows in English until somebody translates the new sentence.
// Each language is one file, lang/<code>.json: { "English sentence": "translation" }. A new file is a new language,
// with nothing to change in the code. tools/check_words.py compares the files with the code.
// Uses nothing from SimHub, so plugin.Tests compiles this file on its own.
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;

namespace StarCitizenTelemetry
{
    /// Saved by SimHub between sessions.
    public class LanguageSettings
    {
        /// "auto" follows SimHub, "en" is English, anything else is the code of a file in lang.
        public string Language = Words.Auto;
    }

    static class Words
    {
        public const string Auto = "auto", English = "en";
        const string Folder = "lang/", Tutorial = "tutorial/", Ending = ".json";

        /// Replaced as a whole, never changed: the sender and receiver threads read it too.
        static volatile Dictionary<string, string> current = new Dictionary<string, string>();

        /// The codes of the languages in the plugin, English first.
        public static readonly string[] Codes = new[] { English }.Concat(
            Assembly.GetExecutingAssembly().GetManifestResourceNames()
                .Where(name => name.StartsWith(Folder, StringComparison.Ordinal) && name.EndsWith(Ending, StringComparison.Ordinal))
                .Select(name => name.Substring(Folder.Length, name.Length - Folder.Length - Ending.Length))
                .OrderBy(code => code, StringComparer.Ordinal)).ToArray();

        /// The languages a native speaker has read. For any other, a new one too, the page says that nobody has yet.
        static readonly string[] ReadByNative = { English, "fr" };

        /// The code of the language shown now.
        static volatile string shown = English;

        /// Whether to tell the player that no native speaker has checked the language shown now.
        public static bool Unchecked { get { return !ReadByNative.Contains(shown); } }

        /// A language's own name for itself: Deutsch, Español.
        public static string NameOf(string code)
        {
            string name = new CultureInfo(code).NativeName;
            return char.ToUpperInvariant(name[0]) + name.Substring(1);
        }

        /// The language to show for a choice. Auto takes the one SimHub runs in ('simHub'), or English when we do not have it.
        public static string Pick(string choice, CultureInfo simHub)
        {
            string code = choice == Auto ? simHub.TwoLetterISOLanguageName : choice;
            return Codes.Contains(code) ? code : English;
        }

        /// Changes the language of every text asked for from now on.
        public static void Use(string code)
        {
            shown = code;
            current = code == English ? new Dictionary<string, string>() : Read(code);
        }

        /// The texts of the page, and those of the tutorial when that language has them.
        public static Dictionary<string, string> Read(string code)
        {
            Dictionary<string, string> texts = ReadFile(Folder + code + Ending);
            foreach (KeyValuePair<string, string> text in ReadFile(Tutorial + code + Ending)) texts[text.Key] = text.Value;
            return texts;
        }

        static Dictionary<string, string> ReadFile(string name)
        {
            Stream file = Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
            if (file == null) return new Dictionary<string, string>();
            using (var text = new StreamReader(file))
                return JsonConvert.DeserializeObject<Dictionary<string, string>>(text.ReadToEnd());
        }

        /// The text in the chosen language, with {0}, {1}... filled in.
        public static string T(string english, params object[] values)
        {
            string text;
            if (english == null) return null;
            if (!current.TryGetValue(english, out text)) text = english;
            return values.Length == 0 ? text : string.Format(CultureInfo.InvariantCulture, text, values);
        }
    }
}
