// What the frames mean: the latest values for the property getters, and whether frames still arrive.
// Where the frames come from is not its business: Receiver.cs hands it the bridge's packets, and the demo
// reaches it the same way. Uses nothing from SimHub, so plugin.Tests compiles this file on its own.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;

namespace StarCitizenTelemetry
{
    /// Keeps the latest frame for the property getters. The effects that outlast a single frame are timed by Effects.
    sealed class Feed
    {
        const double ConnectedWindow = 0.5;   // seconds without a frame -> not connected

        /// Seconds since the feed began. Tests give their own clock.
        readonly Func<double> clock;

        /// Frames arrive on the receiver's thread and SimHub reads from its own: every field below needs this lock.
        readonly object gate = new object();
        readonly Queue<double> arrivals = new Queue<double>();    // when each packet of the last second came in
        Dictionary<string, object> snapshot = new Dictionary<string, object>();
        long packets, unreadable;
        double lastFrame = double.NegativeInfinity;   // last readable frame: what Connected means
        readonly Effects effects = new Effects();

        public Feed() : this(SinceNow()) { }

        public Feed(Func<double> clock)
        {
            this.clock = clock;
        }

        static Func<double> SinceNow()
        {
            Stopwatch watch = Stopwatch.StartNew();
            return () => watch.Elapsed.TotalSeconds;
        }

        double Now => clock();

        /// Takes one packet as it came off the network.
        public void Accept(byte[] packet)
        {
            Dictionary<string, object> frame = Frame.Read(packet);
            lock (gate)
            {
                double now = Now;
                packets++;
                arrivals.Enqueue(now);
                ForgetOldArrivals(now);
                if (frame == null)
                {
                    unreadable++;
                    return;
                }
                lastFrame = now;
                snapshot = frame;
                effects.Update(frame, now);
            }
        }

        void ForgetOldArrivals(double now)
        {
            while (arrivals.Count > 0 && now - arrivals.Peek() > 1.0) arrivals.Dequeue();
        }

        /// Readable frames are arriving now. Unreadable packets do not count.
        public bool Connected
        {
            get { lock (gate) return Now - lastFrame < ConnectedWindow; }
        }

        /// Packets that came in during the last second.
        public double PacketsPerSec
        {
            get
            {
                lock (gate)
                {
                    ForgetOldArrivals(Now);
                    return arrivals.Count;
                }
            }
        }

        public long PacketsTotal { get { lock (gate) return packets; } }

        /// Packets that were not a telemetry frame.
        public long ParseErrors { get { lock (gate) return unreadable; } }

        /// 0 to 1 over four seconds, once per explosion. 0 when there is none.
        public double Explosion { get { lock (gate) return effects.Explosion(Now); } }
        /// 0 to 1 over one second when a quantum jump starts. 0 the rest of the time.
        public double Jump { get { lock (gate) return effects.Jump(Now); } }
        /// 0 to 1 over 1.2 seconds for each impact. 0 when there is none.
        public double Hit { get { lock (gate) return effects.Hit(Now); } }
        /// The last impact reached the hull, not only the shield.
        public bool HitHull { get { lock (gate) return effects.HitHull; } }
        /// front, back, left, right, or empty when the ship does not tell.
        public string HitSide { get { lock (gate) return effects.HitSide; } }

        /// Warnings, hits, force feedback and quantum travel are cleared when the feed is not connected,
        /// so a stopped feed cannot leave a light, a shaker or the jump running (SimHub keeps the last
        /// value it received). Levels such as hull, shields and the ship's name keep their last value.
        static bool ClearedWhenLost(string path)
        {
            return path.StartsWith("vehicle.state.quantum_travel.", StringComparison.Ordinal)
                || path.StartsWith("vehicle.state.annunciators.", StringComparison.Ordinal)
                || path.StartsWith("force_feedback.", StringComparison.Ordinal)
                || (path.StartsWith("derived.", StringComparison.Ordinal) && !KeptWhenLost.Contains(path));
        }

        /// The derived values that are levels, not warnings.
        static readonly HashSet<string> KeptWhenLost = new HashSet<string> { "derived.hull_ratio", "derived.shield_level" };

        /// A number field. Booleans read 1 or 0; int64 values (sent as JSON strings) are parsed.
        public double Number(string path)
        {
            if (ClearedWhenLost(path) && !Connected) return 0.0;
            object v;
            lock (gate)
            {
                if (!snapshot.TryGetValue(path, out v)) return 0.0;
            }
            if (v is double)
            {
                double d = (double)v;
                return double.IsNaN(d) || double.IsInfinity(d) ? 0.0 : d;
            }
            if (v is bool) return (bool)v ? 1.0 : 0.0;
            string s = v as string;
            double parsed;
            // Text such as "NaN" or "Infinity" parses too: it reads as 0, like a non-finite number.
            if (s != null && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed))
                return double.IsNaN(parsed) || double.IsInfinity(parsed) ? 0.0 : parsed;
            return 0.0;
        }

        /// A text field (enum names are sent as text).
        public string Text(string path)
        {
            if (ClearedWhenLost(path) && !Connected)
            {
                // A cleared text reads as switched off, never as a missing value.
                if (path.StartsWith("vehicle.state.annunciators.", StringComparison.Ordinal)) return "ANNUNCIATOR_STATE_OFF";
                return path.EndsWith(".state", StringComparison.Ordinal) ? "QUANTUM_TRAVEL_STATE_OFF" : "";
            }
            object v;
            lock (gate)
            {
                if (!snapshot.TryGetValue(path, out v)) return "";
            }
            return v as string ?? "";
        }
    }
}
