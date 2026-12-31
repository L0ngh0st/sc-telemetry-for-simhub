// "What's new" on the Start here tab: what each major release (0.8.0, 0.9.0) added, newest first. No fix releases (0.3.1). The latest one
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
        public const string For = "0.9.0";

        public static string PatchNotes(string version) { return "https://github.com/L0ngh0st/sc-telemetry-for-simhub/releases/tag/v" + version; }

        /// What an update asks of the player.
        public static string ToDo()
        {
            return T("Replace the bridge as well as the plugin. Then import again, from the new zip: the dashboard, the ambient lights and your shaker profile. Turn your amplifier down first: the boost now starts on.");
        }

        /// What works differently in the latest major release: testers look at these too.
        public static string[] Changed()
        {
            return new[]
            {
                T("On the bass shakers: the boost is a kick, the quantum launch is shorter and sharper, and the G-load is softer while the ship is slow."),
                T("The HUD has one warning sign, a triangle with an exclamation mark. Its arrows now only mean up and down."),
                T("The HUD is easier to read: a wider shield ring, bigger small texts on LARGE, and a lighter grey where there is no data."),
            };
        }

        public static string[] Fixed()
        {
            return new[]
            {
                T("The quantum charge plays in the game, on the shakers and the ambient lights. Before, it only worked in the demo."),
                T("The landing gear rumbles until its last kick, without a silence. Going down, that kick comes earlier, from the second time on."),
                T("Live status says when SimHub is set to another game."),
                T("The tabs of this page work with the keyboard."),
            };
        }

        public static (string Version, string[] Added)[] Releases()
        {
            return new[]
            {
                (For, new[]
                {
                    T("The HUD shows how much is left on a weak shield side, on the shield ring itself."),
                    T("Quantum cruise on the bass shakers: a steady rumble during the travel. It starts off."),
                    T("In the tutorial, Make an effect your own: change an effect that is too strong or too late, or build one."),
                    T("A test flight on GitHub, step by step, to help prove the effects in the real game."),
                    T("A property for your own effects: BoostKick runs once when the boost starts."),
                }),
                ("0.8.0", new[]
                {
                    T("Replay a recorded flight, on the Demo tab: the HUD, the lights and the shakers react as they did in the game. Loop one effect while you tune it."),
                    T("Live status says what is wrong and what to do, for example when the game is not running or the passphrase was refused."),
                    T("A first effect for light strips: the G-force gauge. Not yet tried on a real strip."),
                    T("Warnings for a light matrix of 8 by 8 lights, such as a flag box. Not yet tried on a real matrix."),
                    T("Start here says which profiles to import again."),
                }),
                ("0.7.0", new[]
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
                    T("Record: saves a flight on your computer."),
                }),
                ("0.1.0", new[] { T("First version: the plugin with its demo and tutorial, the HUD with 88 ships, the light warnings and fourteen shaker effects.") }),
            };
        }
    }
}
