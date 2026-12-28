// "What's new" on the Start here tab: what each major release (0.6.0, 0.7.0) added, newest first. No fix releases (0.3.1). The latest one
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
        public const string For = "0.7.0";

        public static string PatchNotes(string version) { return "https://github.com/L0ngh0st/sc-telemetry-for-simhub/releases/tag/v" + version; }

        /// What an update asks of the player.
        public static string ToDo()
        {
            return T("If you updated from 0.6.0: import the dashboard again, from the new zip. The bridge, the lights and the shakers are the same. From an older version, take everything from the new zip.");
        }

        /// What works differently in the latest major release: testers look at these too.
        public static string[] Changed()
        {
            return new[]
            {
                T("The HUD asks less of your computer. It looks and moves the same."),
                T("The landing gear is a little quicker on the bass shakers."),
                T("The quantum cooldown on the motor shakers lasts as long as the real one, and fades to nothing."),
            };
        }

        public static string[] Fixed()
        {
            return new[]
            {
                T("In Build your own, the length of ViewChange is right: 1.2 s."),
            };
        }

        public static (string Version, string[] Added)[] Releases()
        {
            return new[]
            {
                (For, new[]
                {
                    T("In Build your own, Tested features: what is proven with the demo, with real data and by a person, and what still needs a tester."),
                    T("Two properties for your own dashboards: Accent and AccentBright, the HUD's colour now. They follow your ship's maker and turn red as the hull fails."),
                }),
                ("0.6.0", new[]
                {
                    T("Quantum travel on the bass shakers: a hum that grows with the charge, silence when ready, a kick at launch and a push at arrival."),
                    T("Landing gear on the bass shakers: a kick as it starts to move, a low rumble, and a kick when it locks."),
                    T("A profile for motor shakers, the small vibration motors you fix to your rig or controls: quantum charge, quantum cooldown and G-force. Not yet tried on real motors."),
                    T("A speaker preview: hear the bass shaker effects on ordinary speakers or headphones."),
                }),
                ("0.5.0", new[]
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
