// SC Telemetry - which manufacturer theme the dashboard shows.
// The theme's colour and ship drawing live in profiles/dashboard/src/ships.json. The ids here must match it:
// tools/build_dashboard.py stops if they do not.
using System;

namespace StarCitizenTelemetry
{
    /// Saved by SimHub between sessions.
    public class ThemeSettings
    {
        /// "auto" follows the ship, "default" is the neutral teal, anything else locks one manufacturer.
        public string Theme = Themes.Auto;
    }

    static class Themes
    {
        public const string Auto = "auto", Default = "default";

        // id, name shown on the page, start of the ship's class_name
        static readonly string[][] Makers =
        {
            new[] { "origin", "Origin", "ORIG_" },
            new[] { "rsi", "RSI", "RSI_" },
            new[] { "aegis", "Aegis", "AEGS_" },
            new[] { "anvil", "Anvil", "ANVL_" },
            new[] { "drake", "Drake", "DRAK_" },
            new[] { "crusader", "Crusader", "CRUS_" },
            new[] { "misc", "MISC", "MISC_" },
        };

        /// The choices of the selector, in order: id and text.
        public static string[][] Choices()
        {
            var all = new string[Makers.Length + 2][];
            // Only the text is translated. The ids, the maker names and the class-name prefixes stay as they are:
            // saved settings and the dashboard's ships.json use the ids, the game uses the prefixes.
            all[0] = new[] { Auto, Loc.T("theme.auto") };
            all[1] = new[] { Default, Loc.T("theme.always_teal") };
            for (int i = 0; i < Makers.Length; i++) all[i + 2] = new[] { Makers[i][0], Loc.T("theme.always", Makers[i][1]) };
            return all;
        }

        /// The theme to show. A ship from any other maker, or no ship at all, gives the default.
        public static string Pick(string setting, string className)
        {
            if (setting != Auto)
            {
                foreach (string[] m in Makers) if (m[0] == setting) return setting;
                return Default;
            }
            foreach (string[] m in Makers)
                if (className != null && className.StartsWith(m[2], StringComparison.OrdinalIgnoreCase)) return m[0];
            return Default;
        }
    }
}
