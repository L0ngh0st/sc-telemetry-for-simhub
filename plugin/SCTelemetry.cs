// SC Telemetry - SimHub plugin for Star Citizen's official telemetry.
// Receiver.cs takes in the frames from the bridge (bridge/sc_official_bridge.py) on UDP 127.0.0.1:61710.
// Each datagram is one telemetry frame as JSON, with every schema field under its name.
// Every field becomes a SimHub property: SCTelemetry.<schema path>, for example
//   SCTelemetry.vehicle.state.health        hull ratio (0..1), set only while in a vehicle
//   SCTelemetry.vehicle.state.shields.level shield level (0..1)
//   SCTelemetry.derived.hull_low            1 while hull is below the bridge's threshold
//   SCTelemetry.derived.hit_hull            1 on a frame where hull dropped
// The property list is generated from the schema (Fields.g.cs). A value the game did not
// send in a frame reads as 0 (numbers) or empty (text).
//
// This plugin only publishes properties. It does not drive any motion output: a SimHub profile
// decides what uses them. Motion effects are a separate step with their own gate.
using GameReaderCommon;
using SimHub.Plugins;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;

namespace StarCitizenTelemetry
{
    [PluginDescription("UNOFFICIAL community plugin, not made or endorsed by RSI or Cloud Imperium Games. Publishes every field of the game's telemetry service as a SimHub property (SCTelemetry.*)")]
    [PluginAuthor("JeremieK")]
    [PluginName("SC Telemetry (unofficial)")]
    public class SCTelemetry : IPlugin, IDataPlugin, IWPFSettingsV2
    {
        public const string Version = "0.2.1";
        public const int FeedPort = 61710;

        public PluginManager PluginManager { get; set; }

        Feed feed;

        ThemeSettings themeSettings = new ThemeSettings();
        BridgeSettings bridgeSettings = new BridgeSettings();
        BridgeLauncher bridge;

        /// Starts and stops SC-Telemetry-Bridge.exe with SimHub. Read by the left-menu page.
        internal BridgeLauncher Bridge { get { return bridge; } }
        internal BridgeSettings BridgeChoice { get { return bridgeSettings; } }

        /// Saves the bridge settings after the page changed them.
        internal void SaveBridgeChoice() { this.SaveCommonSettings("Bridge", bridgeSettings); }

        /// The dashboard theme chosen on the left-menu page. Setting it saves it.
        internal string ThemeChoice
        {
            get { return themeSettings.Theme; }
            set { themeSettings.Theme = value; this.SaveCommonSettings("Theme", themeSettings); }
        }

        /// Feed of the current Init/End cycle (null between End and Init). Read by the left-menu page.
        internal Feed CurrentFeed { get { return feed; } }

        /// Icon of the left-menu entry (drawn in code, no resource file).
        public System.Windows.Media.ImageSource PictureIcon { get; } = Logo.MenuIcon();

        /// Title of the left-menu entry: the vertical tab button in SimHub.
        public string LeftMenuTitle { get { return "SC Telemetry"; } }

        /// The page shown when the left-menu entry is opened.
        public System.Windows.Controls.Control GetWPFSettingsControl(PluginManager pluginManager)
        {
            return new TelemetryPage(this, pluginManager);
        }

        public void Init(PluginManager pluginManager)
        {
            SimHub.Logging.Current.Info("SC Telemetry " + Version + ": starting, UDP 127.0.0.1:" + FeedPort);
            themeSettings = this.ReadCommonSettings("Theme", () => new ThemeSettings()) ?? new ThemeSettings();
            bridgeSettings = this.ReadCommonSettings("Bridge", () => new BridgeSettings()) ?? new BridgeSettings();
            feed = new Feed(FeedPort);
            bridge = new BridgeLauncher(bridgeSettings);
            bridge.StartIfWanted();
            Feed f = feed;

            this.AttachDelegate("Version", () => Version);
            this.AttachDelegate("Status", () => f.Status);
            this.AttachDelegate("Connected", () => f.Connected ? 1 : 0);
            this.AttachDelegate("PacketsPerSec", () => f.PacketsPerSec);
            this.AttachDelegate("PacketsTotal", () => f.PacketsTotal);
            this.AttachDelegate("ParseErrors", () => f.ParseErrors);

            this.AttachDelegate("Explosion", () => f.Explosion);
            this.AttachDelegate("Jump", () => f.Jump);
            this.AttachDelegate("Hit", () => f.Hit);
            this.AttachDelegate("HitHull", () => f.HitHull ? 1 : 0);
            this.AttachDelegate("HitSide", () => f.HitSide);
            this.AttachDelegate("Theme", () => Themes.Pick(themeSettings.Theme, f.Text("vehicle.state.class_name")));

            foreach (string p in Fields.Numbers)
            {
                string path = p;
                this.AttachDelegate(path, () => f.Number(path));
            }
            foreach (string p in Fields.Strings)
            {
                string path = p;
                this.AttachDelegate(path, () => f.Text(path));
            }

        }

        public void DataUpdate(PluginManager pluginManager, ref GameData data)
        {
            // Nothing per frame: the feed runs on its own thread.
        }

        public void End(PluginManager pluginManager)
        {
            bridge?.StopIfOurs();
            feed?.Dispose();
            feed = null;
            SimHub.Logging.Current.Info("SC Telemetry: stopped");
        }
    }

    /// Keeps the latest frame for the property getters, and times the effects that outlast a single frame.
    sealed class Feed : IDisposable
    {
        const double ConnectedWindow = 0.5;   // seconds without a frame -> not connected
        const double JumpSeconds = 1.0;       // length of the flash when a quantum jump starts
        double jumpAt = -1.0;
        string lastQuantum = "";
        const double ExplosionSeconds = 4.0;  // length of the explosion effect
        const double HitSeconds = 1.2;        // length of the impact effect
        const double HitGap = 0.5;            // steady fire restarts the effect twice a second at most, never a strobe

        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly Receiver receiver;

        /// Frames arrive on the receiver's thread and SimHub reads from its own: every field below needs this lock.
        readonly object gate = new object();
        readonly Queue<double> arrivals = new Queue<double>();    // when each packet of the last second came in
        Dictionary<string, object> snapshot = new Dictionary<string, object>();
        long packets, unreadable;
        double lastFrame = double.NegativeInfinity;   // last readable frame: what Connected means
        double explodedAt = -1.0;
        bool wasDead;
        double lastHealth;
        double hitAt = -1.0;
        bool hitHull, wasHitLight;
        string hitSide = "";
        double[] lastFaces = new double[0];

        public Feed(int port)
        {
            receiver = new Receiver(port, Accept);
        }

        public void Dispose()
        {
            receiver.Dispose();
        }

        double Now => clock.Elapsed.TotalSeconds;

        void Accept(byte[] packet)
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
                WatchExplosion(frame, now);
                WatchHit(frame, now);
                WatchJump(frame, now);
            }
        }

        void ForgetOldArrivals(double now)
        {
            while (arrivals.Count > 0 && now - arrivals.Peek() > 1.0) arrivals.Dequeue();
        }

        /// Starts the explosion when the pilot dies, or when the hull falls to zero. The death flag lasts a
        /// single frame, so it is remembered here. The hull must be present in the frame: leaving the ship
        /// also makes it disappear, and that is not an explosion. Called under the lock.
        void WatchExplosion(Dictionary<string, object> flat, double now)
        {
            object v;
            bool dead = IsTrue(flat, "derived.dead");
            double health = flat.TryGetValue("vehicle.state.health", out v) && v is double ? (double)v : -1.0;
            bool start = (dead && !wasDead) || (health >= 0 && health <= 0.001 && lastHealth > 0.001);
            wasDead = dead;
            lastHealth = health;
            bool running = explodedAt >= 0 && now - explodedAt < ExplosionSeconds;
            if (start && !running) explodedAt = now;
        }

        /// Starts the jump flash when the drive goes from spooling to travelling. A feed that begins in the
        /// middle of a jump gives no flash. Called under the lock.
        void WatchJump(Dictionary<string, object> flat, double now)
        {
            object v;
            string state = flat.TryGetValue("vehicle.state.quantum_travel.state", out v) ? v as string ?? "" : "";
            bool travelling = state.EndsWith("TRAVELING", StringComparison.Ordinal);
            if (travelling && lastQuantum.Length > 0 && !lastQuantum.EndsWith("TRAVELING", StringComparison.Ordinal)) jumpAt = now;
            lastQuantum = state;
        }

        /// Starts the impact effect when shield or hull drops, or when the ship's hit light comes on.
        /// Damage that follows within the gap completes the same impact instead of starting another. Under the lock.
        void WatchHit(Dictionary<string, object> flat, double now)
        {
            string side = StruckSide(flat);
            bool hull = IsTrue(flat, "derived.hit_hull"), light = IsTrue(flat, "derived.hit_annunciator_active");
            bool damage = hull || IsTrue(flat, "derived.hit_shield");
            bool start = damage || (light && !wasHitLight);
            wasHitLight = light;
            if (!start) return;
            if (hitAt >= 0 && now - hitAt < HitGap)
            {
                hitHull |= hull;
                if (hitSide.Length == 0) hitSide = side;
                return;
            }
            hitAt = now;
            hitHull = hull;
            hitSide = side;
        }

        /// The shield side that lost the most since the last frame. Empty when the ship does not report sides,
        /// or when no side lost anything. Sides are sent as front, back, left, right, or as front, back.
        string StruckSide(Dictionary<string, object> flat)
        {
            object v;
            int count = flat.TryGetValue("vehicle.state.shields.faces.count", out v) && v is double ? (int)(double)v : 0;
            string[] names = { "front", "back", "left", "right" };
            var faces = new double[count == 2 || count == 4 ? count : 0];
            for (int i = 0; i < faces.Length; i++)
                faces[i] = flat.TryGetValue("vehicle.state.shields.faces." + i, out v) && v is double ? (double)v : 0.0;
            string side = "";
            double most = 0.0005;
            for (int i = 0; i < faces.Length && faces.Length == lastFaces.Length; i++)
                if (lastFaces[i] - faces[i] > most) { most = lastFaces[i] - faces[i]; side = names[i]; }
            lastFaces = faces;
            return side;
        }

        static bool IsTrue(Dictionary<string, object> flat, string path)
        {
            object v;
            return flat.TryGetValue(path, out v) && v is bool && (bool)v;
        }

        /// What the receiver is doing, in one line.
        public string Status => receiver.State;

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
        public double Explosion { get { lock (gate) return Progress(explodedAt, ExplosionSeconds); } }
        /// 0 to 1 over one second when a quantum jump starts. 0 the rest of the time.
        public double Jump { get { lock (gate) return Progress(jumpAt, JumpSeconds); } }
        /// 0 to 1 over 1.2 seconds for each impact. 0 when there is none.
        public double Hit { get { lock (gate) return Progress(hitAt, HitSeconds); } }
        /// The last impact reached the hull, not only the shield.
        public bool HitHull { get { lock (gate) return hitHull; } }
        /// front, back, left, right, or empty when the ship does not tell.
        public string HitSide { get { lock (gate) return hitSide; } }

        double Progress(double startedAt, double seconds)
        {
            double p = startedAt < 0 ? 1.0 : (Now - startedAt) / seconds;
            return p >= 1.0 ? 0.0 : Math.Max(0.001, p);
        }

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
