// SC Telemetry - which manufacturer theme the dashboard shows.
// The theme's colour and ship drawing live in profiles/dashboard/src/ships.json. The ids here must match it:
// tools/build_dashboard.py stops if they do not.
using System;
using static StarCitizenTelemetry.Words;

namespace StarCitizenTelemetry
{
    /// Saved by SimHub between sessions.
    public class ThemeSettings
    {
        /// "auto" follows the ship, "default" is the neutral teal, anything else locks one manufacturer.
        public string Theme = Themes.Auto;
    }

    /// What SimHub saves for the dashboard's views.
    public class HudSettings
    {
        /// True: the HUD's columns follow the flight by themselves. False: they stay on plain flight until a key is pressed.
        public bool AutoViews = true;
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
            all[0] = new[] { Auto, T("Automatic: follow the ship I fly") };
            all[1] = new[] { Default, T("Always teal") };
            for (int i = 0; i < Makers.Length; i++) all[i + 2] = new[] { Makers[i][0], T("Always {0}", Makers[i][1]) };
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
