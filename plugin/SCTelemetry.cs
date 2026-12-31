// SC Telemetry - SimHub plugin for Star Citizen's official telemetry.
// Receiver.cs takes in the frames from the bridge (bridge/sc_official_bridge.py) on UDP 127.0.0.1:61710,
// and Feed.cs keeps the latest values.
// Each datagram is one telemetry frame as JSON, with every schema field under its name.
// Every field becomes a SimHub property: SCTelemetry.<schema path>, for example
//   SCTelemetry.vehicle.state.health        hull ratio (0..1), set only while in a vehicle
//   SCTelemetry.vehicle.state.shields.level shield level (0..1)
//   SCTelemetry.derived.hull_low            1 while hull is below the bridge's threshold
//   SCTelemetry.derived.hit_hull            1 on a frame where hull dropped
// The property list is generated from the schema (Fields.g.cs). A value the game did not
// send in a frame reads as 0 (numbers) or empty (text).
//
// GameFeed.cs tells SimHub that Star Citizen runs while frames arrive: without it SimHub mutes the bass shakers.
//
// This plugin only publishes properties. It does not drive any motion output: a SimHub profile
// decides what uses them. Motion effects are a separate step with their own gate.
using GameReaderCommon;
using SimHub.Plugins;

namespace StarCitizenTelemetry
{
    [PluginDescription("UNOFFICIAL community plugin, not made or endorsed by RSI or Cloud Imperium Games. Publishes every field of the game's telemetry service as a SimHub property (SCTelemetry.*)")]
    [PluginAuthor("Longhost")]
    [PluginName("SC Telemetry (unofficial)")]
    public class SCTelemetry : IPlugin, IDataPlugin, IWPFSettingsV2
    {
        public const string Version = "0.9.0";
        public const int FeedPort = 61710;

        public PluginManager PluginManager { get; set; }

        Feed feed;
        Receiver receiver;
        BridgeNews bridgeNews;

        ThemeSettings themeSettings = new ThemeSettings();
        HudSettings hudSettings = new HudSettings();
        LanguageSettings languageSettings = new LanguageSettings();
        NewsSettings newsSettings = new NewsSettings();
        BridgeSettings bridgeSettings = new BridgeSettings();
        ShakerSettings shakerSettings = new ShakerSettings();
        BridgeLauncher bridge;
        GameFeed gameFeed;
        DemoSender demo;
        ReplaySender replay;

        /// Starts and stops SC-Telemetry-Bridge.exe with SimHub. Read by the left-menu page.
        internal BridgeLauncher Bridge { get { return bridge; } }
        internal BridgeSettings BridgeChoice { get { return bridgeSettings; } }

        /// Whether the player put the news away. Saved. A fix release (0.5.1) does not bring it back.
        internal bool NewsHidden
        {
            get { return newsSettings.Hidden == News.For; }
            set { newsSettings.Hidden = value ? News.For : ""; this.SaveCommonSettings("News", newsSettings); }
        }

        /// Saves the bridge settings after the page changed them.
        internal void SaveBridgeChoice() { this.SaveCommonSettings("Bridge", bridgeSettings); }

        /// The dashboard theme chosen on the left-menu page. Setting it saves it.
        internal string ThemeChoice
        {
            get { return themeSettings.Theme; }
            set { themeSettings.Theme = value; this.SaveCommonSettings("Theme", themeSettings); }
        }

        /// Whether the HUD follows the flight by itself. Setting it saves it.
        internal bool AutoViews
        {
            get { return hudSettings.AutoViews; }
            set { hudSettings.AutoViews = value; if (feed != null) feed.AutoViews = value; this.SaveCommonSettings("Hud", hudSettings); }
        }

        /// The lowest pitch the player can feel, in hertz. The bass shaker profile follows it. Setting it saves it.
        internal int LowestPitch
        {
            get { return PitchTest.Within(shakerSettings.LowestPitch); }
            set { shakerSettings.LowestPitch = PitchTest.Within(value); this.SaveCommonSettings("Shakers", shakerSettings); }
        }

        /// The test that finds it. It ends by itself.
        internal PitchTest Pitch { get; } = NewPitchTest();

        static PitchTest NewPitchTest()
        {
            System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
            return new PitchTest(() => watch.Elapsed.TotalSeconds);
        }

        /// Feed of the current Init/End cycle (null between End and Init). Read by the left-menu page.
        internal Feed CurrentFeed { get { return feed; } }

        /// The running demo, or null. The plugin holds it, not the page, so it keeps running while the player
        /// tunes effects on other SimHub pages; it stops by itself (DemoSender).
        internal DemoSender Demo { get { return demo; } }

        /// Starts the demo, holding stage 'hold' or, at -1, playing the whole sequence.
        internal void StartDemo(int hold)
        {
            StopDemo();
            StopReplay();
            demo = new DemoSender(FeedPort, hold, FramesPerSec);
        }

        double FramesPerSec()
        {
            Feed f = feed;
            return f == null ? 0 : f.PacketsPerSec;
        }

        internal void StopDemo()
        {
            demo?.Dispose();
            demo = null;
        }

        /// The recorded flight being played, or null. Held here for the same reason as the demo.
        internal ReplaySender Replay { get { return replay; } }

        /// The last flight chosen since SimHub started, to play it again. Null before the first.
        internal string Flight { get; private set; }

        /// Plays a recorded flight from its start. The demo uses the same port, so it stops.
        internal void StartReplay(string path, double from = 0.0)
        {
            StopDemo();
            StopReplay();
            Flight = path;
            replay = new ReplaySender(FeedPort, path, FramesPerSec, from);
        }

        internal void StopReplay()
        {
            replay?.Dispose();
            replay = null;
        }

        /// What the receiver is doing, in one line. Read by the left-menu page.
        internal string ReceiverStatus { get { return receiver == null ? "Stopped" : receiver.State; } }

        /// The same line in the page's language.
        internal string ReceiverStatusShown { get { return receiver == null ? Words.T("Stopped") : receiver.Shown(); } }

        /// What stands between the player and the game's data now. sample: "demo" or "replay" while its values arrive, else empty.
        internal Diagnosis Diagnose(string sample)
        {
            Feed f = feed;
            return Diagnosis.Of(new Situation
            {
                Stopped = f == null || receiver == null,
                PortBlocked = receiver != null && receiver.Blocked,
                Port = FeedPort,
                Sample = sample,
                Connected = f != null && f.Connected,
                PacketsPerSec = FramesPerSec(),
                BridgeRuns = BridgeLauncher.Running,
                BridgeFound = () => bridge != null && bridge.Find() != null,
                Report = bridgeNews?.Latest,
                GameRuns = GameDefinition.Running,
                GameChosen = GameDefinition.IsSelected(PluginManager?.GameName)
            });
        }

        /// The language of the page. Setting it saves it.
        internal string LanguageChoice
        {
            get { return languageSettings.Language; }
            set { languageSettings.Language = value; this.SaveCommonSettings("Language", languageSettings); }
        }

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
            hudSettings = this.ReadCommonSettings("Hud", () => new HudSettings()) ?? new HudSettings();
            languageSettings = this.ReadCommonSettings("Language", () => new LanguageSettings()) ?? new LanguageSettings();
            bridgeSettings = this.ReadCommonSettings("Bridge", () => new BridgeSettings()) ?? new BridgeSettings();
            shakerSettings = this.ReadCommonSettings("Shakers", () => new ShakerSettings()) ?? new ShakerSettings();
            feed = new Feed();
            System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
            BridgeNews news = bridgeNews = new BridgeNews(() => watch.Elapsed.TotalSeconds);
            Feed frames = feed;
            // The bridge's reports about itself are not flight data: the feed never sees them.
            receiver = new Receiver(FeedPort, packet => { if (!news.Take(packet)) frames.Accept(packet); });
            GameDefinition.Install();
            gameFeed = new GameFeed(feed, Pitch);
            bool firstRun = false;
            BridgeMark mark = this.ReadCommonSettings("BridgeMark", () => { firstRun = true; return new BridgeMark(); }) ?? new BridgeMark();
            newsSettings = this.ReadCommonSettings("News", () => new NewsSettings()) ?? new NewsSettings();
            // Nothing is new to somebody who never had the plugin: they start with Get started.
            if (firstRun) NewsHidden = true;
            bridge = new BridgeLauncher(bridgeSettings, mark, m => this.SaveCommonSettings("BridgeMark", m),
                () => Words.Pick(LanguageChoice, System.Globalization.CultureInfo.CurrentUICulture));
            bridge.StartIfWanted();
            Feed f = feed;

            this.AttachDelegate("Version", () => Version);
            this.AttachDelegate("Status", () => ReceiverStatus);
            this.AttachDelegate("Connected", () => f.Connected ? 1 : 0);
            this.AttachDelegate("PacketsPerSec", () => f.PacketsPerSec);
            this.AttachDelegate("PacketsTotal", () => f.PacketsTotal);
            this.AttachDelegate("ParseErrors", () => f.ParseErrors);

            this.AttachDelegate("Explosion", () => f.Explosion);
            this.AttachDelegate("Jump", () => f.Jump);
            this.AttachDelegate("JumpCharge", () => f.JumpCharge);
            this.AttachDelegate("JumpArrival", () => f.JumpArrival);
            this.AttachDelegate("JumpCooldown", () => f.JumpCooldown);
            this.AttachDelegate("GearKick", () => f.GearKick);
            this.AttachDelegate("GearMoving", () => f.GearMoving ? 1 : 0);
            this.AttachDelegate("BoostKick", () => f.BoostKick);
            this.AttachDelegate("ShakerLowestPitch", () => LowestPitch);
            this.AttachDelegate("ShakerTest", () => Pitch.Level);
            this.AttachDelegate("ShakerTestPitch", () => Pitch.Pitch);
            this.AttachDelegate("Hit", () => f.Hit);
            this.AttachDelegate("HitHull", () => f.HitHull ? 1 : 0);
            this.AttachDelegate("HitSide", () => f.HitSide);
            this.AttachDelegate("GStrain", () => f.GStrain);
            this.AttachDelegate("Stance", () => f.Stance);
            this.AttachDelegate("StanceChange", () => f.StanceChange);
            f.AutoViews = hudSettings.AutoViews;
            this.AttachDelegate("View", () => f.View);
            this.AttachDelegate("ViewFrom", () => f.ViewFrom);
            this.AttachDelegate("ViewChange", () => f.ViewChange);
            this.AttachDelegate("ViewChoice", () => f.ViewChoice);
            // The keys of the HUD. A button of the stick or the wheel can be mapped to them too, in SimHub's Controls and events.
            foreach (string[] key in HudKeys)
            {
                string view = key[1];
                this.AddAction(key[0], (manager, input) => f.ChooseView(view));
            }
            this.AddAction("HudNext", (manager, input) => f.ChooseView(NextView(f.ViewChoice)));
            this.AttachDelegate("Heartbeat", () => f.Heartbeat);
            System.Func<string> theme = () => Themes.Pick(themeSettings.Theme, f.Text("vehicle.state.class_name"));
            this.AttachDelegate("Theme", () => theme());
            // Worked out here once: hundreds of items of the HUD read them.
            this.AttachDelegate("Accent", () => Themes.Colour(theme(), false, f.Damage));
            this.AttachDelegate("AccentBright", () => Themes.Colour(theme(), true, f.Damage));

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

        // Action, view. tools/build_dashboard.py presses them by these names.
        static readonly string[][] HudKeys =
        {
            new[] { "HudAuto", "" }, new[] { "HudFlight", "ship" }, new[] { "HudQuantum", "quantum" },
            new[] { "HudCombat", "combat" }, new[] { "HudSystems", "systems" }
        };

        static string NextView(string choice)
        {
            int at = System.Array.FindIndex(HudKeys, k => k[1] == (choice == "auto" ? "" : choice));
            return HudKeys[(at + 1) % HudKeys.Length][1];
        }

        public void DataUpdate(PluginManager pluginManager, ref GameData data)
        {
            // Nothing per frame: the feed runs on its own thread.
        }

        public void End(PluginManager pluginManager)
        {
            StopDemo();
            StopReplay();
            Pitch.Stop();
            bridge?.StopIfOurs();
            gameFeed?.Dispose();
            gameFeed = null;
            receiver?.Dispose();
            receiver = null;
            feed = null;
            SimHub.Logging.Current.Info("SC Telemetry: stopped");
        }
    }
}
