// What the bridge says about itself, once a second: is there a passphrase, does the game answer.
// It comes through the same port as the frames, with a mark in front that no frame has. An older plugin counts it as a
// packet it cannot read; it never takes it for flight data. The passphrase itself is never in it.
// Uses nothing from SimHub, so plugin.Tests compiles this file on its own.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace StarCitizenTelemetry
{
    sealed class BridgeReport
    {
        /// The same text as MARK in bridge/bridge_session.py.
        const string Mark = "SCTELEMETRY-BRIDGE ";

        /// none, saved, given, accepted or refused.
        public string Passphrase = "";
        /// stopped, waiting or connected.
        public string Game = "";
        /// False: nothing answers where the game sends its telemetry.
        public bool Answers;
        /// The game was connected since the bridge started, and is not any more.
        public bool Lost;

        /// Reads a report, or gives null when the packet is not one. 'marked' tells a broken report from a frame.
        public static BridgeReport Read(byte[] packet, out bool marked)
        {
            marked = packet.Length > Mark.Length && Encoding.ASCII.GetString(packet, 0, Mark.Length) == Mark;
            if (!marked) return null;
            Dictionary<string, object> values = Frame.Read(new ArraySegment<byte>(packet, Mark.Length, packet.Length - Mark.Length).ToArray());
            if (values == null) return null;
            return new BridgeReport
            {
                Passphrase = Frame.Text(values, "passphrase"),
                Game = Frame.Text(values, "game"),
                Answers = Frame.Flag(values, "answers"),
                Lost = Frame.Flag(values, "lost")
            };
        }
    }

    /// Keeps the bridge's last report. Reports arrive on the receiver's thread, the page reads from its own.
    sealed class BridgeNews
    {
        /// The bridge reports every second: after three without one, the last one says nothing about now.
        const double Fresh = 3.0;

        readonly Func<double> clock;
        readonly object gate = new object();
        BridgeReport last;
        double at;

        public BridgeNews(Func<double> clock) { this.clock = clock; }

        /// Takes the packet when it is a report. False: it is for the feed.
        public bool Take(byte[] packet)
        {
            bool marked;
            BridgeReport report = BridgeReport.Read(packet, out marked);
            if (report != null)
                lock (gate) { last = report; at = clock(); }
            return marked;
        }

        /// The last report, or null when the bridge says nothing now.
        public BridgeReport Latest { get { lock (gate) return last != null && clock() - at < Fresh ? last : null; } }
    }
}
