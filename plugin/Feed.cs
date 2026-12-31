// What the frames mean: the latest values for the property getters, and whether frames still arrive.
// Where the frames come from is not its business: Receiver.cs hands it the bridge's packets, and the demo
// reaches it the same way. Uses nothing from SimHub, so plugin.Tests compiles this file on its own.
using System;
using System.Collections.Generic;
using System.Diagnostics;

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
        /// A frame is never changed once read, so the one taken under the lock can be read after it.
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

        /// The same as Connected, for a caller that already holds the lock.
        bool Live { get { return Now - lastFrame < ConnectedWindow; } }

        /// Readable frames are arriving now. Unreadable packets do not count.
        public bool Connected
        {
            get { lock (gate) return Live; }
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

        /// A readable frame has arrived at least once. Before that, every value reads 0: a hull at 0 % would be a lie.
        public bool HasFrame { get { lock (gate) return !double.IsNegativeInfinity(lastFrame); } }

        /// Packets that were not a telemetry frame.
        public long ParseErrors { get { lock (gate) return unreadable; } }

        /// 0 to 1 over four seconds, once per explosion. 0 when there is none.
        public double Explosion { get { lock (gate) return effects.Explosion(Now); } }
        /// 0 to 1 over one second when a quantum jump starts. 0 the rest of the time.
        public double Jump { get { lock (gate) return effects.Jump(Now); } }
        /// 0 to 1 while the quantum drive aligns, 0 once it is ready. 0 without data.
        public double JumpCharge { get { lock (gate) return Live ? effects.JumpCharge : 0.0; } }
        /// 0 to 1 over 1.2 seconds when a quantum travel ends. 0 the rest of the time.
        public double JumpArrival { get { lock (gate) return effects.JumpArrival(Now); } }
        /// 1 falling to 0 over the whole cooldown of the quantum drive after a travel. 0 without data.
        public double JumpCooldown { get { lock (gate) return Live ? effects.JumpCooldown : 0.0; } }
        /// 0 to 1 over 0.18 seconds as the landing gear starts to move, and again as it locks.
        public double GearKick { get { lock (gate) return effects.GearKick(Now); } }
        /// The landing gear is moving, until its last kick. False without data.
        public bool GearMoving { get { lock (gate) return Live && effects.GearMoving(Now); } }
        /// 0 to 1 over 0.25 seconds as the boost starts. 0 the rest of the time.
        public double BoostKick { get { lock (gate) return effects.BoostKick(Now); } }
        /// 0 to 1 over 1.2 seconds for each impact. 0 when there is none.
        public double Hit { get { lock (gate) return effects.Hit(Now); } }
        /// 0 to 1 as too much G darkens the pilot's sight, 0 to -1 as negative G reddens it. 0 without data.
        public double GStrain { get { lock (gate) return Live ? effects.GStrain : 0.0; } }
        /// seated, foot, eva (a spacewalk), or empty when the game does not say. Empty without data.
        public string Stance { get { lock (gate) return Live ? effects.Stance : ""; } }
        /// 0 to 1 over 1.5 seconds when the stance changes. 0 the rest of the time.
        public double StanceChange { get { lock (gate) return effects.StanceChange(Now); } }
        /// What the HUD shows beside the ship: ship, landing, quantum, combat, systems, or empty out of a ship. Empty without data.
        public string View { get { lock (gate) return Live ? effects.View : ""; } }
        /// 0 to 1 over 1.2 seconds when the view changes. 0 the rest of the time.
        public double ViewChange { get { lock (gate) return effects.ViewChange(Now); } }
        /// The view that is leaving while ViewChange runs.
        public string ViewFrom { get { lock (gate) return effects.ViewFrom; } }
        /// The view the player holds, or auto.
        public string ViewChoice { get { lock (gate) return effects.Choice.Length > 0 ? effects.Choice : "auto"; } }
        /// The player presses a key of the HUD: "" is auto.
        public void ChooseView(string view) { lock (gate) effects.Choose(view, Now); }
        /// False: the HUD stays on plain flight until the player presses a key.
        public bool AutoViews { set { lock (gate) effects.AutoViews = value; } }
        /// 0 to 1 through each heartbeat, at the player's heart rate. 0 without data.
        public double Heartbeat { get { lock (gate) return Live ? effects.Heartbeat(Now) : 0.0; } }
        /// The last impact reached the hull, not only the shield.
        public bool HitHull { get { lock (gate) return effects.HitHull; } }
        /// front, back, left, right, or empty when the ship does not tell.
        public string HitSide { get { lock (gate) return effects.HitSide; } }

        /// What a value reads while no frame arrives. A line ending in a dot covers every path that starts with it,
        /// any other line one path; the first line that matches wins.
        /// Warnings, hits, force feedback and quantum travel are cleared, so a stopped feed cannot leave a light, a
        /// shaker or the jump running (SimHub keeps the last value it received). A cleared number reads 0, and a cleared
        /// text reads as switched off, never as a missing value. A null text, or no line at all, keeps the last value:
        /// levels such as hull, shields and the ship's name.
        internal static readonly string[][] WhenLost =
        {
            new[] { "derived.hull_ratio", null },
            new[] { "derived.shield_level", null },
            new[] { "derived.", "" },
            new[] { "force_feedback.", "" },
            new[] { "vehicle.state.annunciators.", "ANNUNCIATOR_STATE_OFF" },
            new[] { "vehicle.state.quantum_travel.state", "QUANTUM_TRAVEL_STATE_OFF" },
            new[] { "vehicle.state.quantum_travel.", "" },
        };

        /// The text the value reads once the feed is lost, or null when it keeps its last value.
        internal static string Lost(string path)
        {
            foreach (string[] line in WhenLost)
                if (Covers(line[0], path)) return line[1];
            return null;
        }

        internal static bool Covers(string line, string path)
        {
            return line.EndsWith(".", StringComparison.Ordinal) ? path.StartsWith(line, StringComparison.Ordinal) : path == line;
        }

        /// How red the HUD is: 0 while the hull is fine, 1 at 0% and during the explosion. Never under a visible tint while
        /// hull_low is on, so a limit set above the default (SC_HULL_LOW) turns the HUD red with the banner.
        public double Damage
        {
            get
            {
                if (Explosion > 0) return 1.0;
                if (!Connected || Text("vehicle.state.name").Length == 0 || Number("derived.hull_low") <= 0) return 0.0;
                return Math.Pow(Math.Max(0.05, 1 - Number("derived.hull_ratio") / DemoStages.HullLow), .7);
            }
        }

        Dictionary<string, object> Latest { get { lock (gate) return snapshot; } }

        /// The last frame holds this value. False when the game does not send it, or not now.
        public bool Has(string path) { return Latest.ContainsKey(path); }

        /// A number field, read as Frame.Number reads it.
        public double Number(string path)
        {
            return Lost(path) != null && !Connected ? 0.0 : Frame.Number(Latest, path);
        }

        /// A text field (enum names are sent as text).
        public string Text(string path)
        {
            string lost = Lost(path);
            return lost != null && !Connected ? lost : Frame.Text(Latest, path);
        }
    }
}
