// "What's new" on the Start here tab: what each release added, newest first. Additions only: the changes and the fixes are
// in the release's notes on GitHub, one click away.
// Add a release for every version: tools/check_words.py fails while 'For' is not the plugin's version.
using static StarCitizenTelemetry.Words;

namespace StarCitizenTelemetry
{
    /// Saved: the last version whose news the player put away.
    public class NewsSettings
    {
        public string Hidden = "";
    }

    static class News
    {
        public const string For = "0.5.0";

        public static string PatchNotes(string version) { return "https://github.com/L0ngh0st/sc-telemetry-for-simhub/releases/tag/v" + version; }

        /// What an update asks of the player.
        public static string ToDo()
        {
            return T("If you updated: copy the new {0} too, and import the dashboard, light and shaker profiles again, from the new zip.", BridgeLauncher.ExeName);
        }

        public static (string Version, string[] Added)[] Releases()
        {
            return new[]
            {
                (For, new[]
                {
                    T("One HUD that follows you: flight, landing, quantum jump, combat, and on foot. It replaces the five tabs."),
                    T("LARGE, for a phone or a small screen: fewer values, shown bigger."),
                    T("On the HUD: blackout and redout warnings, water and food, and the decoys and noise you have left."),
                    T("The keys of the HUD on a button of your stick or wheel, in SimHub's Controls and events."),
                    T("This page and its tutorial in German, Spanish, French and Italian. Pick yours at the top right."),
                }),
                ("0.4.0", new[]
                {
                    T("A spaceman on the HUD when you leave the seat, on foot or on a spacewalk, with your oxygen, health and heartbeat."),
                    T("Two light effects: G-force and low air."),
                    T("Two demo stages: High G and Out of the ship."),
                }),
                ("0.3.1", new[] { T("The Demo tab says what to switch on before you watch.") }),
                ("0.3.0", new[] { T("Star Citizen in SimHub's list of games, so the bass shakers can play.") }),
                ("0.2.1", new[] { T("Nothing added: a clearer page, and fixes.") }),
                ("0.2.0", new[]
                {
                    T("The bridge as one program with its own window, started and stopped by SimHub. No more Python."),
                    T("The passphrase is asked once, and kept in Windows Credential Manager."),
                    T("Record: saves a flight, to attach to a report."),
                }),
                ("0.1.0", new[] { T("First version: the plugin with its demo and tutorial, the HUD with 88 ships, the light warnings and fourteen shaker effects.") }),
            };
        }
    }
}
