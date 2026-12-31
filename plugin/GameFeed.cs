// Makes SimHub see Star Citizen as a running game. SimHub plays bass shaker effects only while a game runs.
//   GameDefinition  adds Star Citizen to SimHub's list of games, with SimHub's own definition file
//   GameFeed        while frames arrive, or while the test of the lowest pitch plays, tells SimHub that the game runs
// The frames may come from the bridge or from the demo: this file does not tell them apart.
// Everything stays on this computer and goes to SimHub only. Nothing is sent to Star Citizen.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace StarCitizenTelemetry
{
    static class GameDefinition
    {
        /// SimHub shows the picture for the game and for the profiles made for it. The definition names it (IconPath).
        const string FileName = "StarCitizen.simdef", LogoName = "StarCitizen.png";

        /// Writes the definition and its logo where SimHub looks for games, if they are missing or from another version.
        public static void Install()
        {
            string folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SimHub", "ExternalSims", "Definitions", "StarCitizen");
            try
            {
                Directory.CreateDirectory(folder);
                // The logo first: SimHub looks for it once it has read the definition.
                bool changed = Write(folder, LogoName);
                changed |= Write(folder, FileName);
                if (changed) SimHub.Logging.Current.Info("SC Telemetry: added Star Citizen to SimHub's games, " + folder);
            }
            catch (Exception problem)
            {
                // Without it only the shakers stay silent: the rest of the plugin works.
                SimHub.Logging.Current.Warn("SC Telemetry: could not add Star Citizen to SimHub's games: " + problem.Message);
            }
        }

        /// Copies one built-in file to the folder. False when the same file is already there.
        static bool Write(string folder, string name)
        {
            string file = Path.Combine(folder, name);
            using (var source = typeof(GameDefinition).Assembly.GetManifestResourceStream(name))
            using (var copy = new MemoryStream())
            {
                source.CopyTo(copy);
                byte[] wanted = copy.ToArray();
                if (File.Exists(file) && wanted.SequenceEqual(File.ReadAllBytes(file))) return false;
                File.WriteAllBytes(file, wanted);
                return true;
            }
        }

        /// Whether the game's program runs, by its name in Windows' list. Nothing of the game itself is opened or read.
        public static bool Running()
        {
            System.Diagnostics.Process[] all = System.Diagnostics.Process.GetProcessesByName("StarCitizen");
            foreach (System.Diagnostics.Process p in all) p.Dispose();
            return all.Length > 0;
        }

        /// SimHub's own name for this game is "External_" and its id.
        public static bool IsSelected(string simHubGame)
        {
            return string.Equals(simHubGame, "External_" + GamePacket.GameId, StringComparison.OrdinalIgnoreCase);
        }
    }

    sealed class GameFeed : IDisposable
    {
        // SimHub wants about 60 packets a second. Windows' timer steps are 15.6 ms: 15 gives about 64.
        const int PeriodMs = 15;

        readonly Feed feed;
        readonly PitchTest pitch;
        readonly Stopwatch session = new Stopwatch();
        readonly ulong emitter = NewId();
        readonly LoopbackSender sender;
        ulong sessionId, counter;

        public GameFeed(Feed feed, PitchTest pitch)
        {
            this.feed = feed;
            this.pitch = pitch;
            sender = new LoopbackSender(GamePacket.Port, PeriodMs, Next);
        }

        static ulong NewId() { return BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(), 0); }

        /// The packet for this tick: the game runs while frames arrive. Once it has said the game stopped, nothing.
        byte[] Next()
        {
            bool connected = feed.Connected;
            if (!connected && !pitch.Running)
                return session.IsRunning ? Stopped() : null;
            if (!session.IsRunning)
            {
                sessionId = NewId();
                session.Start();
            }
            // The game reports metres per second.
            return Packet(true, connected ? feed.Number("vehicle.state.flight.instruments.speed") * 3.6 : 0);
        }

        byte[] Packet(bool running, double kmh)
        {
            return GamePacket.Build(emitter, sessionId, ++counter, session.Elapsed.TotalSeconds, running, kmh);
        }

        /// Without this, SimHub keeps the last speed for ten seconds after the data stops. It still counts the game as
        /// running for that long, whatever it is sent, but the speed is 0 and the effects read SCTelemetry values.
        byte[] Stopped()
        {
            session.Stop();
            byte[] packet = Packet(false, 0);
            session.Reset();
            return packet;
        }

        public void Dispose()
        {
            sender.Dispose();
        }
    }
}
