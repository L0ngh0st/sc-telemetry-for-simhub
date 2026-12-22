// The demo: a sample flight in ten stages, sent to the plugin's own UDP port in the bridge's JSON shape.
//   DemoStages  the scenario: what each stage sends at a given moment, its name, what to watch, what is sent
//   DemoFrame   the values of one frame, and the bridge-shaped JSON they make
//   DemoSender  the clock, the 20 Hz timer and the UDP socket
// Uses nothing from SimHub, so plugin.Tests compiles this file on its own.
using System;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace StarCitizenTelemetry
{
    /// The values of one demo frame. The page reads the latest one to move its meters.
    sealed class DemoFrame
    {
        public int Stage;
        public double U, W;   // seconds into the stage; wall time, for oscillations and bursts
        public double Speed, GForce = 1.0, BoostOut, Spool, ResX, Gunfire, Shaker;
        public double Hull = 1.0, Shield = 1.0, ActorHealth = 100;
        public bool BoostOn, Missile, Hit, Dead, Downed;
        public double HitShield, HitHull;
        public string Annunciator = "ANNUNCIATOR_STATE_NOMINAL";
        public string QState = "IDLE";
        public double Calib, Eta, Remain;
        /// Sub-phase of the quantum jump (stage 2): "Align", "Travel", "Cool down", or "" outside it.
        public string Phase = "";

        /// The bridge's rule (sc_official_bridge.ACTIVE_ANNUNCIATOR_STATES): a minor or major hit light is an active warning.
        public bool HitActive { get { return Annunciator.Contains("_MINOR_") || Annunciator.Contains("_MAJOR_"); } }
        public bool HullLow { get { return Hull < DemoStages.HullLow; } }

        /// The frame as the bridge sends it: schema names, and the derived block.
        public string ToJson(long sequence)
        {
            int st = Stage;
            string json = "{"
                + "\"header\":{\"sequence\":\"" + sequence + "\",\"game_time_unix_ms\":\"0\"},"
                + "\"game\":{\"state\":\"GAME_STATE_IN_GAME\",\"menu_open\":false},"
                + "\"vehicle\":{\"state\":{\"name\":\"DEMO\",\"health\":" + N(Hull)
                + ",\"shields\":{\"level\":" + N(Shield) + ",\"faces\":[" + N(st == 4 ? Shield * 0.4 : Shield) + "," + N(Shield)
                + "," + N(st == 4 && U >= 2.0 ? 0.1 : Shield) + "," + N(Shield) + "]}"
                + ",\"annunciators\":{\"hit\":\"" + Annunciator + "\"" + Panel(st, Missile) + "}"
                + ",\"power\":" + Power(st != 8 && st != 9)
                + ",\"master_mode\":{\"mode\":\"VEHICLE_MASTER_MODE_" + (st == 1 ? "NAVIGATION" : "SCM") + "\"}"
                + ",\"flight\":{\"instruments\":{\"speed\":" + N(Speed)
                + ",\"heading\":" + N(W * 6 % 360) + ",\"hydrogen_fuel\":0.82,\"quantum_fuel\":0.64"
                + ",\"g_meter\":{\"current\":" + N(GForce) + ",\"max\":2.5}"
                + ",\"boost\":{\"engaged\":" + B(BoostOn) + ",\"output\":" + N(BoostOut)
                + ",\"reserves\":" + N(1 - 0.5 * BoostOut) + "}}}"
                + ",\"quantum_travel\":{\"state\":\"QUANTUM_TRAVEL_STATE_" + QState + "\""
                + ",\"spool_ratio\":" + N(Spool) + ",\"calibration_ratio\":" + N(Calib)
                + (QState == "TRAVELING" ? ",\"eta_seconds\":" + N(Eta) + ",\"remaining_distance_m\":" + N(Remain) : "")
                + "}"
                + "}},"
                + "\"actor\":{\"vitals\":{\"health\":{\"current\":" + N(ActorHealth) + ",\"max\":100}}},"
                + "\"force_feedback\":{\"angular\":{\"x\":{\"resistance\":" + N(ResX) + "}},"
                + "\"gunfire\":" + N(Gunfire) + ",\"stick_shaker\":" + N(Shaker) + "},"
                + "\"derived\":{\"hull_ratio\":" + N(Hull)
                + ",\"hull_low\":" + B(HullLow)
                + ",\"shield_level\":" + N(Shield) + ",\"has_shields\":true"
                + ",\"hit_shield\":" + B(Hit)
                + ",\"hit_hull\":" + B(HitHull > 0)
                + ",\"hit_damage_shield\":" + N(HitShield)
                + ",\"hit_damage_hull\":" + N(HitHull)
                + ",\"hit_annunciator_active\":" + B(HitActive)
                + ",\"missile_warning_active\":" + B(Missile)
                + ",\"dead\":" + B(Dead) + ",\"downed\":" + B(Downed) + "}"
                + "}";
            return json;
        }

        /// The ship's warning panel, apart from the hit light: calm, with the lights that fit the stage.
        static string Panel(int st, bool missile)
        {
            const string ok = "ANNUNCIATOR_STATE_NOMINAL", minor = "ANNUNCIATOR_STATE_MINOR_ON", major = "ANNUNCIATOR_STATE_MAJOR_ON";
            bool lost = st == 8 || st == 9;
            var sb = new StringBuilder();
            foreach (string code in new[] { "pwr", "wpn", "thr", "cool", "qdrv", "radr", "prox" })
                sb.Append(",\"" + code + "\":\"" + (lost ? major : st == 7 && code == "pwr" ? minor : ok) + "\"");
            sb.Append(",\"shld\":\"" + (lost || st == 7 ? major : st == 4 || st == 6 ? minor : ok) + "\"");
            sb.Append(",\"misl\":\"" + (missile ? "ANNUNCIATOR_STATE_MAJOR_FLASHING" : ok) + "\"");
            return sb.ToString();
        }

        /// Every power group on, or every one off.
        static string Power(bool on)
        {
            string[] groups = { "powerplants", "engines", "weapons", "coolers", "life_support", "gravity_generators",
                                "sensors", "shield_generators", "shield_emitters" };
            return "{\"" + string.Join("\":" + B(on) + ",\"", groups) + "\":" + B(on) + "}";
        }

        static string N(double v) { return v.ToString("0.####", CultureInfo.InvariantCulture); }
        static string B(bool v) { return v ? "true" : "false"; }
    }

    /// The scenario: ten stages of five seconds, twenty for the quantum jump.
    /// Adding or changing a stage means updating Names, Hints, Expected and the switch in At() together.
    static class DemoStages
    {
        public const int StageCount = 10;
        public const double StageSeconds = 5.0;
        /// The bridge's default hull-low limit (sc_official_bridge.HULL_LOW). check_paths.py compares the two.
        public const double HullLow = 0.40;
        /// When the pilot dies in the Death stage. Later than the end of the Ship destruction explosion (4 s from 4 s
        /// into the stage before), or the plugin would fold the death into that explosion and play none.
        const double DeadAt = 3.5;
        const double AlignSeconds = 6.0, TravelSeconds = 8.0, CoolSeconds = 6.0;
        const double JumpSeconds = AlignSeconds + TravelSeconds + CoolSeconds;
        public const int SequenceSeconds = (int)((StageCount - 1) * StageSeconds + JumpSeconds);

        /// The quantum jump has three phases to watch, so it lasts longer than the other stages.
        public static double Length(int stage) { return stage == 1 ? JumpSeconds : StageSeconds; }

        static readonly string[] Names =
        {
            "Take-off", "Quantum jump", "Enemy alert", "Flight moves", "Hit taken", "Hit given",
            "Low shield", "Low hull", "Ship destruction", "Death"
        };

        // What to watch with the ready-made profiles. Shaker effects are named as in the ShakeIt profile; all start off.
        static readonly string[] Hints =
        {
            "HUD: the speed climbs from rest. Shakers: Speed rumble and G-load grow. The lights keep your ambient colour.",
            "Align (6 s): the HUD ring fills, the strip fades in teal. Travel (8 s): one white flash on the HUD, the centre counts " +
                "down, a slow teal wave on the strip, Boost push on the shakers. Cool down (6 s): the teal fades out.",
            "HUD: amber brackets pulse. Strip: an amber wave, one per second. Shakers: Missile warning.",
            "Shakers: Manoeuvre resistance and G-load swing back and forth. The HUD's G-load moves with them.",
            "HUD: the front lights up, then the left. Strip: solid red while the hit warning lasts, 4 s. " +
                "Shakers: Hull hit, then Shield hit, and Hit warning.",
            "Shakers: Gunfire, in short bursts.",
            "HUD: the shield falls to 15 percent. Shakers: Shield drop grows as the shield falls.",
            "HUD: hull at 30 percent, and the whole HUD turns red. Shakers: Hull low pulse, steady.",
            "HUD: the hit warning flashes and the hull runs to 0, then the ship explodes. Strip: red for the hit warning, then one " +
                "white flash, a fireball, then dark. Shakers: Stick shaker at full, Hull hit twice a second, and Hit warning.",
            "Downed, then dead at 3.5 s: the explosion plays again. Shakers: Downed, a short jolt, then Dead, fading over 4 s."
        };

        // The values sent, for the Show the values sent link.
        static readonly string[] Expected =
        {
            "speed 0 to 200, G-load 1.0 to 1.3, stick resistance 0.2",
            "Align 0 to 6 s: spool 0 to 1, boost 0.5. Travel 6 to 14 s: boost 1.0, eta counting down from 8. Cool down 14 to 20 s: spool 1 to 0.",
            "missile warning on, speed 250",
            "stick resistance 0.1 to 0.9, G-load 1.0 to 2.5",
            "two one-frame hits: front and hull at 0 s (shield 0.5, hull 0.8), left shield at 2 s (shield 0.4). Hit warning on for 4 s",
            "gunfire bursts at 0.6",
            "shield 0.5 down to 0.15",
            "hull 0.3, hull-low on",
            "hull 0.3 down to 0 in 4 s, hull hit on every frame of it, hit warning on, stick shaker 1.0, then the explosion",
            "downed at 0 s, dead at 3.5 s, one frame each: the explosion runs 0 to 1 in 4 s"
        };

        public static string StageName(int i) { return i >= 0 && i < StageCount ? Names[i] : "Starting"; }
        public static string StageHint(int i) { return i >= 0 && i < StageCount ? Hints[i] : ""; }
        public static string StageExpected(int i) { return i >= 0 && i < StageCount ? Expected[i] : ""; }

        /// What stage 'stage' sends at u seconds into it, with w the wall time. 'before' is u of the previous frame
        /// in the same stage, or -1 when the stage just began or looped: a one-frame event fires on the frame that
        /// reaches its time, exactly once, as from the bridge.
        public static DemoFrame At(int stage, double u, double w, double before)
        {
            // Defaults: a healthy ship, at rest, no warnings. Quantum drive OFF on take-off, IDLE otherwise.
            var f = new DemoFrame { Stage = stage, U = u, W = w, QState = stage == 0 ? "OFF" : "IDLE" };
            // True on the one frame that reaches 'at' seconds into the stage.
            Func<double, bool> reached = at => before < at && u >= at;

            switch (stage)
            {
                case 0: // Take-off: speed rises from rest, G-load builds
                    f.Speed = 200 * u / StageSeconds;
                    f.GForce = 1.0 + 0.3 * u / StageSeconds;
                    f.ResX = 0.2;
                    break;
                case 1: // Quantum jump, all phases: align, travel, cool down
                    f.Speed = 300;
                    f.BoostOn = true;
                    if (u < AlignSeconds)
                    {
                        f.QState = "ALIGNING"; f.Phase = "Align";
                        f.Spool = u / AlignSeconds; f.Calib = f.Spool; f.BoostOut = 0.5;
                    }
                    else if (u < AlignSeconds + TravelSeconds)
                    {
                        f.QState = "TRAVELING"; f.Phase = "Travel";
                        f.Spool = 1.0; f.Calib = 1.0; f.BoostOut = 1.0;
                        f.Eta = AlignSeconds + TravelSeconds - u; f.Remain = f.Eta * 20000.0;
                    }
                    else
                    {
                        f.QState = "COOLDOWN"; f.Phase = "Cool down";
                        f.Spool = Math.Max(0.0, 1.0 - (u - AlignSeconds - TravelSeconds) / CoolSeconds); f.BoostOut = 0.2;
                    }
                    f.Shaker = f.Spool > 0.8 ? 0.3 : 0;
                    break;
                case 2: // Enemy alert: missile warning on
                    f.Speed = 250; f.GForce = 1.1;
                    f.Missile = true;
                    f.ResX = 0.3;
                    break;
                case 3: // Flight moves: stick resistance and G-load swing
                    f.Speed = 250;
                    f.ResX = 0.5 + 0.4 * Math.Sin(w * 2 * Math.PI / 2.5);
                    f.GForce = 1.0 + 1.5 * (0.5 + 0.5 * Math.Sin(w * 2 * Math.PI / 2.5));
                    break;
                case 4: // Hit taken, twice: from the front through to the hull, then on the left shield at 2 s
                    f.Speed = 250; f.GForce = 1.2;
                    f.Shield = u < 2.0 ? 0.5 : 0.4; f.Hull = 0.8;
                    // Each hit lasts one frame, as from the bridge; the plugin makes it last.
                    bool first = reached(0.0), second = reached(2.0);
                    f.Hit = first || second;
                    f.HitShield = first ? 0.5 : second ? 0.1 : 0;
                    f.HitHull = first ? 0.2 : 0;
                    if (u < 4.0) f.Annunciator = "ANNUNCIATOR_STATE_MAJOR_FLASHING";
                    break;
                case 5: // Hit given: gunfire bursts
                    f.Speed = 250; f.Shield = 0.5; f.Hull = 0.8;
                    f.Gunfire = (w * 2.0) % 1.0 < 0.3 ? 0.6 : 0;
                    break;
                case 6: // Low shield: shields fall from 50 to 15 percent
                    f.Speed = 250; f.Hull = 0.8;
                    f.Shield = 0.5 - 0.35 * (u / StageSeconds);
                    break;
                case 7: // Low hull: hull at 30 percent
                    f.Speed = 200; f.Shield = 0.15;
                    f.Hull = 0.3;
                    break;
                case 8: // Ship destruction: hull runs to zero, stick shaker full
                    f.Speed = 200 * (1 - u / StageSeconds);
                    f.Shield = 0;
                    f.Hull = Math.Max(0, 0.3 * (1 - u / 4.0));   // zero at 4 s: the explosion starts
                    // The hull lost since the frame before, as the bridge works it out: a hull hit, not a shield hit.
                    f.HitHull = Math.Max(0, 0.3 * (1 - Math.Max(0, before) / 4.0)) - f.Hull;
                    f.Shaker = 1.0;
                    f.Annunciator = "ANNUNCIATOR_STATE_MAJOR_FLASHING";
                    break;
                case 9: // Death: downed, then dead
                    f.Speed = 0; f.Shield = 0; f.Hull = 0;
                    f.ActorHealth = 0;
                    // One frame each, as from the bridge.
                    f.Downed = reached(0.0);
                    f.Dead = reached(DeadAt);
                    break;
            }
            return f;
        }
    }

    /// Sends the demo at 20 Hz to our own UDP port: the whole sequence in a loop, or one stage held on repeat.
    sealed class DemoSender
    {
        readonly int port;
        readonly Stopwatch clock = Stopwatch.StartNew();
        System.Threading.Timer timer;
        UdpClient client;
        long sequence;
        int lastHold = -1;
        // Where the previous frame was, so a one-frame event is sent exactly once.
        int prevStage = -1;
        double prevU;

        public volatile int Stage;
        /// -1 = run the whole sequence; 0..9 = hold one stage on repeat (test only).
        public volatile int Hold = -1;
        /// The last frame sent, so the page can show the meters move. Null before the first.
        public volatile DemoFrame Last;

        public DemoSender(int port)
        {
            this.port = port;
        }

        public void Start()
        {
            client = new UdpClient();
            timer = new System.Threading.Timer(_ => Send(), null, 0, 50);
        }

        public void Stop()
        {
            try { if (timer != null) timer.Dispose(); } catch (Exception) { }
            try { if (client != null) client.Close(); } catch (Exception) { }
            timer = null;
            client = null;
        }

        void Send()
        {
            UdpClient c = client;
            if (c == null) return;
            int hold = Hold;
            // A stage picked by hand starts from its beginning.
            if (hold != lastHold) { lastHold = hold; clock.Restart(); }
            int st = Math.Max(0, hold);
            double u = clock.Elapsed.TotalSeconds % (hold >= 0 ? DemoStages.Length(hold) : DemoStages.SequenceSeconds);    // seconds into the stage
            if (hold < 0)
                while (st < DemoStages.StageCount - 1 && u >= DemoStages.Length(st)) u -= DemoStages.Length(st++);
            double w = clock.Elapsed.TotalSeconds;     // wall time, for oscillations and bursts
            Stage = st;
            // The time of the previous frame in this stage; before the start when the stage just began or looped.
            double before = st == prevStage && u >= prevU ? prevU : -1.0;
            prevStage = st; prevU = u;

            DemoFrame frame = DemoStages.At(st, u, w, before);
            Last = frame;
            byte[] data = Encoding.UTF8.GetBytes(frame.ToJson(++sequence));
            try { c.Send(data, data.Length, new IPEndPoint(IPAddress.Loopback, port)); }
            catch (Exception) { }
        }
    }
}
