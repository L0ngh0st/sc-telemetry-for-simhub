// "What's new" on the Start here tab: what each major release (0.4.0, 0.5.0) added, newest first. No fix releases (0.3.1). The latest one
// also says what changed and what is fixed, so players know what to test. Its predecessors keep their additions only: the
// rest is in their notes on GitHub, one click away.
// Add an entry for every major release: tools/check_words.py fails while 'For' is not the one the plugin belongs to.
using static StarCitizenTelemetry.Words;

namespace StarCitizenTelemetry
{
    /// Saved: the last major release whose news the player put away.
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

        /// What works differently in the latest major release: testers look at these too.
        public static string[] Changed()
        {
            return new[]
            {
                T("The HUD opens on the spaceman. The ship takes his place when you sit in one, with a quick fade."),
                T("Marks in the four corners of the HUD give the alarm, in place of the visor: amber for a warning, red when it is critical."),
                T("The hull and shield rings are thicker, with wide gaps between the four sides of the shield."),
                T("The G-force curve runs from -8 to +8 G, with a dashed line at 0 G."),
                T("The demo lasts 119 seconds, in 11 stages: flying first, then the fight, with a single explosion."),
                T("Our logo in SimHub, for Star Citizen and for its light and shaker profiles."),
            };
        }

        public static string[] Fixed()
        {
            return new[]
            {
                T("Without a signal, the HUD shows -- instead of zero, and the spaceman's rings and heartbeat are empty."),
                T("Recordings go to your real Documents folder, also when you moved it."),
            };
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
                    T("This page, its tutorial and the bridge window in German, Spanish, French and Italian. Pick yours at the top right."),
                    T("In the demo: weapons, countermeasures that go down, a contract, and a G-force that moves."),
                    T("In Build your own, a list of every property: its type, its values, and what SimHub reads now."),
                }),
                ("0.4.0", new[]
                {
                    T("A spaceman on the HUD when you leave the seat, on foot or on a spacewalk, with your oxygen, health and heartbeat."),
                    T("Two light effects: G-force and low air."),
                    T("Two demo stages: High G and Out of the ship."),
                }),
                ("0.3.0", new[] { T("Star Citizen in SimHub's list of games, so the bass shakers can play.") }),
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
