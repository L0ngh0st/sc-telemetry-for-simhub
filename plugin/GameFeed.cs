// Makes SimHub see Star Citizen as a running game. SimHub plays bass shaker effects only while a game runs.
//   GameDefinition  adds Star Citizen to SimHub's list of games, with SimHub's own definition file
//   GameFeed        while frames arrive, tells SimHub that the game runs
// The frames may come from the bridge or from the demo: this file does not tell them apart.
// Everything stays on this computer and goes to SimHub only. Nothing is sent to Star Citizen.
using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace StarCitizenTelemetry
{
    static class GameDefinition
    {
        const string FileName = "StarCitizen.simdef";

        /// Writes the definition where SimHub looks for games, if it is missing or from another version.
        public static void Install()
        {
            string file = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SimHub", "ExternalSims", "Definitions", "StarCitizen", FileName);
            try
            {
                string wanted;
                using (var text = new StreamReader(typeof(GameDefinition).Assembly.GetManifestResourceStream(FileName)))
                    wanted = text.ReadToEnd();
                if (File.Exists(file) && File.ReadAllText(file) == wanted) return;
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(file, wanted);
                SimHub.Logging.Current.Info("SC Telemetry: added Star Citizen to SimHub's games, " + file);
            }
            catch (Exception problem)
            {
                // Without it only the shakers stay silent: the rest of the plugin works.
                SimHub.Logging.Current.Warn("SC Telemetry: could not add Star Citizen to SimHub's games: " + problem.Message);
            }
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
        readonly UdpClient client = new UdpClient();
        readonly IPEndPoint simHub = new IPEndPoint(IPAddress.Loopback, GamePacket.Port);
        readonly Stopwatch session = new Stopwatch();
        readonly ulong emitter = NewId();
        readonly Timer timer;
        readonly object gate = new object();
        ulong sessionId, counter;
        bool disposed;

        public GameFeed(Feed feed)
        {
            this.feed = feed;
            timer = new Timer(_ => Tick(), null, 0, PeriodMs);
        }

        static ulong NewId() { return BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(), 0); }

        void Tick()
        {
            // A late tick is skipped, never queued.
            if (!Monitor.TryEnter(gate)) return;
            try
            {
                if (disposed) return;
                if (!feed.Connected)
                {
                    if (session.IsRunning) SendStopped();
                    return;
                }
                if (!session.IsRunning)
                {
                    sessionId = NewId();
                    session.Start();
                }
                // The game reports metres per second.
                Send(true, feed.Number("vehicle.state.flight.instruments.speed") * 3.6);
            }
            catch (SocketException)
            {
                // Nobody listens while another game is selected in SimHub: try again on the next tick.
            }
            finally
            {
                Monitor.Exit(gate);
            }
        }

        void Send(bool running, double kmh)
        {
            byte[] packet = GamePacket.Build(emitter, sessionId, ++counter, session.Elapsed.TotalSeconds, running, kmh);
            client.Send(packet, packet.Length, simHub);
        }

        /// Without this, SimHub keeps the last speed for ten seconds after the data stops. It still counts the game as
        /// running for that long, whatever it is sent, but the speed is 0 and the effects read SCTelemetry values.
        void SendStopped()
        {
            session.Stop();
            Send(false, 0);
            session.Reset();
        }

        public void Dispose()
        {
            timer.Dispose();
            lock (gate)
            {
                disposed = true;
                client.Close();
            }
        }
    }
}
