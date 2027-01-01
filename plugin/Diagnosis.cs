// What stands between the player and the game's data, and what to do about it: one short title and one line of advice.
// The Live status tab shows both, the header of the page shows the title. The causes are looked at in the order the data
// travels backwards: our port, the bridge program, the passphrase, the game. The first that fails is the one to fix.
// Uses nothing from SimHub, so plugin.Tests compiles this file on its own.
using System;
using static StarCitizenTelemetry.Words;

namespace StarCitizenTelemetry
{
    /// Works: data arrives. Waits: nothing to repair. Act: the player has to do something.
    enum Level { Works, Waits, Act }

    /// Everything the diagnosis looks at. The three questions are asked only when they matter: each lists Windows' programs or files.
    sealed class Situation
    {
        public bool Stopped, PortBlocked, Connected;
        public int Port;
        public double PacketsPerSec;
        /// "demo" or "replay" while its values arrive, else empty.
        public string Sample = "";
        public Func<bool> BridgeRuns, BridgeFound, GameRuns;
        /// Our Star Citizen is the game SimHub is set to. Its shaker and light profiles belong to one entry of its list of games.
        public bool GameChosen = true;
        /// The bridge's last report, or null when it says nothing now.
        public BridgeReport Report;
    }

    sealed class Diagnosis
    {
        public readonly Level Level;
        public readonly string Title, Advice;
        /// The section of the tutorial that shows it step by step (Sections.cs), or null when there is nothing to do.
        public readonly string Section;

        Diagnosis(Level level, string title, string advice, string section = null)
        {
            Section = section;
            Level = level;
            Title = title;
            Advice = advice;
        }

        public static Diagnosis Of(Situation now)
        {
            if (now.Stopped)
                return new Diagnosis(Level.Act, T("The plugin is stopped"), T("Restart SimHub."));
            if (now.PortBlocked)
                return new Diagnosis(Level.Act, T("Port {0} is taken", now.Port),
                    T("Another program uses the port that SC Telemetry listens on. Close it, or restart your computer. The plugin keeps trying."), Sections.Troubleshooting);
            if (now.Sample == "demo")
                return new Diagnosis(Level.Waits, T("The demo is running"), T("The values below are samples, not your game."));
            if (now.Sample == "replay")
                return new Diagnosis(Level.Waits, T("A recorded flight is playing"), T("The values below come from the recording, not from your game."));
            if (now.Connected && !now.GameChosen)
                return new Diagnosis(Level.Act, T("SimHub is set to another game"),
                    T("Your game's data arrives. SimHub loads the shaker and light profiles of the game it is set to: for ours, choose {0} on its Home page.", GamePacket.GameTitle), Sections.Shakers);
            if (now.Connected)
                return new Diagnosis(Level.Works, T("Everything works"), T("Your game's data arrives, {0} times a second.", (int)Math.Round(now.PacketsPerSec)));
            // A report proves that a bridge runs, whatever its program is called.
            if (now.Report != null) return OfBridge(now.Report, now.GameRuns);
            if (now.BridgeRuns())
                return new Diagnosis(Level.Waits, T("The bridge is starting"),
                    T("Wait a few seconds. If this message stays, your bridge is older than the plugin: replace it with the one from the same download."));
            if (!now.BridgeFound())
                return new Diagnosis(Level.Act, T("The bridge is missing"),
                    T("Copy {0} into the SimHub folder, or click Choose where it is\u2026 below.", "SC-Telemetry-Bridge.exe"), Sections.Connect);
            return new Diagnosis(Level.Act, T("The bridge is not running"), T("Click Open the bridge window, below, to start it."), Sections.Connect);
        }

        /// The bridge runs and no frame arrives: what it says about the passphrase and the game.
        static Diagnosis OfBridge(BridgeReport bridge, Func<bool> gameRuns)
        {
            if (bridge.Passphrase == "none")
                return new Diagnosis(Level.Act, T("The bridge needs your passphrase"),
                    T("In the game, open Options > Comms, FOIP, VR & Head Tracking and copy the Game Telemetry Passphrase. Then click Open the bridge window, below, and paste it."), Sections.Connect);
            if (bridge.Passphrase == "refused")
                return new Diagnosis(Level.Act, T("The game refused the passphrase"),
                    T("It was not copied whole, or the game has a new one. Copy it again from the game's options, then click Open the bridge window, below, and paste it."), Sections.Connect);
            if (bridge.Game == "stopped")
                return new Diagnosis(Level.Act, T("The bridge has stopped working"),
                    T("Right-click its icon next to the clock and choose Stop the bridge. Then click Open the bridge window, below, to start it again."), Sections.Connect);
            if (bridge.Game == "connected")
                return new Diagnosis(Level.Waits, T("Connected, no flight data yet"),
                    T("Normal in the menus and while the game loads. The data comes once you are in the game."));
            if (!gameRuns())
                return bridge.Lost
                    ? new Diagnosis(Level.Waits, T("The game has closed"), T("Start it again when you like: the bridge reconnects by itself."))
                    : new Diagnosis(Level.Waits, T("Star Citizen is not running"), T("Start the game: the bridge connects by itself."));
            if (bridge.Lost)
                return new Diagnosis(Level.Waits, T("Reconnecting to the game"),
                    T("The game restarted or stopped sending. The bridge tries again by itself, at least every 10 seconds or so."));
            if (bridge.Answers)
                return new Diagnosis(Level.Waits, T("Waiting for the game's data"),
                    T("Normal in the menus and while the game loads. The data comes once you are in the game."));
            return new Diagnosis(Level.Act, T("The game does not send telemetry"),
                T("Still loading? Wait a moment. If not, set Game Telemetry to Yes in the game: Options > Comms, FOIP, VR & Head Tracking."), Sections.Connect);
        }
    }
}
