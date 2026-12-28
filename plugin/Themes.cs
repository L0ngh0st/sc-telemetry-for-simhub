// SC Telemetry - which manufacturer theme the dashboard shows, and its colour now.
// The ship drawings live in profiles/dashboard/src/ships.json. The ids, prefixes and colours here must match it:
// tools/build_dashboard.py stops if they do not.
// Uses nothing from SimHub, so plugin.Tests compiles this file on its own.
using System;
using System.Collections.Generic;
using System.Linq;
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

        // id, name shown on the page, start of the ship's class_name, colour
        static readonly string[][] Makers =
        {
            new[] { "origin", "Origin", "ORIG_", "DCE6F2" },
            new[] { "rsi", "RSI", "RSI_", "4C9BFF" },
            new[] { "aegis", "Aegis", "AEGS_", "A79BFF" },
            new[] { "anvil", "Anvil", "ANVL_", "9DB8A0" },
            new[] { "drake", "Drake", "DRAK_", "8BD450" },
            new[] { "crusader", "Crusader", "CRUS_", "5CD6F0" },
            new[] { "misc", "MISC", "MISC_", "3FD9A0" },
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

        // The HUD's teal and its light tone, without a theme, and the red both turn to.
        const string Teal = "2EC4B6", BrightTeal = "BFFFF5", Red = "E5484D";
        static readonly string BrightRed = Lighter(Red);
        static readonly Dictionary<string, string> Accents = Makers.ToDictionary(m => m[0], m => m[3]);
        static readonly Dictionary<string, string> BrightAccents = Makers.ToDictionary(m => m[0], m => Lighter(m[3]));

        /// The theme's colour as RRGGBB, or its light tone. damage: 0 as it is, 1 all red (Feed.Damage).
        public static string Colour(string theme, bool bright, double damage)
        {
            string calm;
            if (!(bright ? BrightAccents : Accents).TryGetValue(theme, out calm)) calm = bright ? BrightTeal : Teal;
            if (damage <= 0) return calm;
            string red = bright ? BrightRed : Red;
            // Halfway, the colour passes through a pale tone: a plain mix would be a grey that looks switched off.
            return Each(i => Part(calm, i) + (Part(red, i) - Part(calm, i)) * damage + 220 * damage * (1 - damage) + 0.5);
        }

        /// The same colour mixed with 70% white.
        static string Lighter(string rgb) { return Each(i => Math.Round(Part(rgb, i) * .3 + 255 * .7)); }

        /// Red, green or blue (0, 1, 2) of an RRGGBB text.
        static int Part(string rgb, int i) { return Convert.ToInt32(rgb.Substring(i * 2, 2), 16); }

        static string Each(Func<int, double> part)
        {
            return string.Concat(Enumerable.Range(0, 3).Select(i => ((int)Math.Min(255, part(i))).ToString("X2")));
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
