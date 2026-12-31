// The demo: a sample flight in ten stages, sent to the plugin's own UDP port in the bridge's JSON shape.
//   DemoStages  the scenario: one record per stage, with its name, what should react, what is sent and its frames
//   DemoFrame   the values of one frame, and the bridge-shaped JSON they make
//   DemoSender  the clock and the stage it is in, 20 frames a second (LoopbackSender sends them)
// Uses nothing from SimHub, so plugin.Tests compiles this file on its own.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using static StarCitizenTelemetry.Words;

namespace StarCitizenTelemetry
{
    /// The values of one demo frame. The page reads the latest one to move its meters.
    sealed class DemoFrame
    {
        public const string Nominal = "ANNUNCIATOR_STATE_NOMINAL", Minor = "ANNUNCIATOR_STATE_MINOR_ON", Major = "ANNUNCIATOR_STATE_MAJOR_ON",
            Flashing = "ANNUNCIATOR_STATE_MAJOR_FLASHING";
        /// The player name every demo frame carries, ship or not, so the page can tell that the demo's frames arrive.
        public const string PlayerName = "DEMO";
        /// The stage that made the frame, so the page tags only that stage's card.
        public int Stage;
        public double U, W;   // seconds into the stage; wall time, for oscillations and bursts
        public double Speed, GForce = 1.0, BoostOut, Spool, ResX, Gunfire, Shaker;
        /// The highest G so far, as the ship's G meter keeps it.
        public double PeakG = 4.0;
        /// Charges left in the countermeasure pods.
        public int Decoys = 48, Noise = 5;
        public double Hull = 1.0, Shield = 1.0, ActorHealth = 100;
        public bool BoostOn, Missile, Hit, Dead, Downed;
        public double HitShield, HitHull;
        public string Annunciator = Nominal;
        public string QState = "IDLE";
        /// The landing gear, in the game's words, and the height above the ground: null with none below.
        public string Gear = "RETRACTED";
        public double? Height;
        public double Calib, Eta, Remain;
        /// The part of a stage that has several, for its card: "Align", "On foot"... Empty in the others.
        public string Phase = "";
        /// The front and left shield faces, when a hit sets them apart from the shield level. Null follows the level.
        public double? Front, Left;
        /// The warning panel's power and shield lights. The hit and missile lights follow Annunciator and Missile.
        public string PowerLight = Nominal, ShieldLight = Nominal;
        /// Every system lost: power off, and every panel light at major.
        public bool Lost;
        /// Navigation mode, for quantum travel, instead of SCM.
        public bool Navigation;

        /// The bridge's rule (sc_official_bridge.ACTIVE_ANNUNCIATOR_STATES): a minor or major hit light is an active warning.
        public bool HitActive { get { return Annunciator.Contains("_MINOR_") || Annunciator.Contains("_MAJOR_"); } }
        /// Where the player is, in the game's words: SEATED, ON_FOOT or EVA.
        public string Locomotion = "SEATED";
        /// The game sends the ship only while the player controls one.
        public bool Aboard { get { return Locomotion == "SEATED"; } }
        public double Oxygen = 100, HeartRate = 72, Gravity = 1.0, Pressure = 1.0, Outside = 20, Water = 64, Food = 82;
        /// Out of the ship, no air to breathe, and under half the oxygen: the rule of the lights and the HUD (6-low-air.js).
        public bool LowAir { get { return !Aboard && Pressure <= 0.5 && Oxygen < 50; } }
        /// This frame alone turns the ready-made lights on. The explosion and the G-force fade last longer: the page adds them.
        public bool LightsOn { get { return HitActive || Missile || TooMuchG || LowAir || QState == "ALIGNING" || QState == "TRAVELING" || QState == "COOLDOWN"; } }
        /// This frame alone puts a warning on the light matrix. A hit lasts longer than its frame: the page adds it.
        public bool MatrixOn { get { return Missile || LowAir || (Aboard && (HullLow || ShieldDown)); } }
        /// No shield left, but not because navigation mode switched it off: the rule of the light matrix (1-shield-down.js).
        public bool ShieldDown { get { return Shield <= 0.01 && !Navigation; } }
        /// Enough G, either way, to dim or redden the pilot's sight.
        public bool TooMuchG { get { return GForce > Effects.DarkFrom || GForce < Effects.RedFrom; } }
        public bool HullLow { get { return Hull < DemoStages.HullLow; } }

        /// The frame as the bridge sends it: schema names, and the derived block.
        public string ToJson(long sequence)
        {
            string json = "{"
                + "\"header\":{\"sequence\":\"" + sequence + "\",\"game_time_unix_ms\":\"0\"},"
                + "\"game\":{\"state\":\"GAME_STATE_IN_GAME\",\"menu_open\":false},"
                + (Aboard ? "\"vehicle\":{\"state\":{\"name\":\"DEMO\",\"health\":" + N(Hull)
                + ",\"shields\":{\"level\":" + N(Shield) + ",\"faces\":[" + N(Front ?? Shield) + "," + N(Shield)
                + "," + N(Left ?? Shield) + "," + N(Shield) + "]}"
                + ",\"annunciators\":{\"hit\":\"" + Annunciator + "\"" + Panel() + "}"
                + ",\"power\":" + Power(!Lost)
                + ",\"master_mode\":{\"mode\":\"VEHICLE_MASTER_MODE_" + (Navigation ? "NAVIGATION" : "SCM") + "\"}"
                + ",\"flight\":{\"instruments\":{\"speed\":" + N(Speed)
                + ",\"heading\":" + N(W * 6 % 360) + ",\"hydrogen_fuel\":0.82,\"quantum_fuel\":0.64"
                + ",\"g_meter\":{\"current\":" + N(GForce) + ",\"max\":" + N(PeakG) + "}"
                + ",\"boost\":{\"engaged\":" + B(BoostOn) + ",\"output\":" + N(BoostOut)
                + ",\"reserves\":" + N(1 - 0.5 * BoostOut) + "}"
                + (Height.HasValue ? ",\"radar_altitude\":" + N(Height.Value) : "") + "}"
                + ",\"state\":{\"gear\":\"VEHICLE_COMPONENT_DEPLOYMENT_STATE_" + Gear + "\"}}"
                + ",\"quantum_travel\":{\"state\":\"QUANTUM_TRAVEL_STATE_" + QState + "\""
                + ",\"spool_ratio\":" + N(Spool) + ",\"calibration_ratio\":" + N(Calib)
                + (Navigation ? ",\"destination\":{\"display_name\":\"Demo station\"}" : "")
                + (QState == "TRAVELING" ? ",\"eta_seconds\":" + N(Eta) + ",\"remaining_distance_m\":" + N(Remain) : "")
                + "}"
                + "}},\"weapons\":" + Weapons() + "," : "")
                + "\"actor\":{\"vitals\":{\"health\":{\"current\":" + N(ActorHealth) + ",\"max\":100}"
                + ",\"oxygen\":{\"current\":" + N(Oxygen) + ",\"max\":100}"
                + ",\"thirst\":{\"current\":" + N(Water) + ",\"max\":100},\"hunger\":{\"current\":" + N(Food) + ",\"max\":100}"
                + ",\"heart_rate\":" + N(HeartRate)
                + ",\"gravity\":" + N(Gravity) + ",\"pressure\":" + N(Pressure) + "}"
                + ",\"state\":{\"locomotion\":\"ACTOR_LOCOMOTION_STATE_" + Locomotion + "\",\"player_name\":\"" + PlayerName + "\""
                + ",\"tracked_contract\":{\"details\":{\"title\":\"Demo contract\",\"current_objective\":{\"text\":\"Chase the pirates away\"}"
                + ",\"objectives_total\":3,\"objectives_completed\":1}}}"
                + ",\"environment\":{\"external_temperature\":" + N(Outside) + ",\"breathable_atmosphere\":" + B(Pressure > 0.5) + "}},"
                + "\"force_feedback\":{\"angular\":{\"x\":{\"resistance\":" + N(ResX) + "}},"
                + "\"gunfire\":" + N(Gunfire) + ",\"stick_shaker\":" + N(Shaker) + "},"
                + "\"derived\":{\"hull_ratio\":" + (Aboard ? N(Hull) : "null")   // no ship: no level, as from the bridge
                + ",\"hull_low\":" + B(Aboard && HullLow)
                + ",\"shield_level\":" + (Aboard ? N(Shield) : "null") + ",\"has_shields\":" + B(Aboard)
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

        /// The ship's warning panel, apart from the hit light.
        string Panel()
        {
            var sb = new StringBuilder();
            foreach (string code in new[] { "pwr", "wpn", "thr", "cool", "qdrv", "radr", "prox" })
                sb.Append(",\"" + code + "\":\"" + (Lost ? Major : code == "pwr" ? PowerLight : Nominal) + "\"");
            sb.Append(",\"shld\":\"" + (Lost ? Major : ShieldLight) + "\"");
            sb.Append(",\"misl\":\"" + (Missile ? Flashing : Nominal) + "\"");
            return sb.ToString();
        }

        /// Four guns in one group, ready while the ship has power, and two kinds of countermeasures.
        string Weapons()
        {
            string gun = ",\"is_powered\":" + B(!Lost) + ",\"ready_to_fire\":" + B(!Lost) + ",\"contained_in_preset\":true}";
            return "{\"preset_index\":0,\"preset_name\":\"All weapons\",\"weapons\":["
                + string.Join(",", Enumerable.Range(1, 4).Select(i => "{\"name\":\"Demo gun " + i + "\"" + gun))
                + "],\"countermeasures\":[{\"type\":\"COUNTERMEASURE_TYPE_DECOY\",\"amount\":" + Decoys
                + "},{\"type\":\"COUNTERMEASURE_TYPE_NOISE\",\"amount\":" + Noise + "}]}";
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

    /// One stage of the demo, read in one place: its name, what should react, the values it sends, and the frames it makes.
    sealed class DemoStage
    {
        public string Name;
        /// What should react with the ready-made profiles, one line per output. Null: nothing does in this stage.
        public string Hud, Lights;
        /// The same for a light strip and a light matrix. Few players have them: no line on the card when nothing is worth watching.
        public string Strip, Matrix;
        /// The shaker effects to feel, named exactly as in the ShakeIt profile (DemoTests checks it). Some start off there: a note says so where nothing else plays.
        public string[] ShakerEffects = new string[0];
        /// How those effects behave, or null when the names say enough.
        public string ShakerNote;
        /// When the stage drives those effects, by the seconds into it. The explosion's own effect comes on top.
        public Func<double, bool> ShakersOn = u => true;
        /// The values sent, for the Show the values sent link.
        public string Expected;
        public double Seconds = DemoStages.StageSeconds;
        /// The shaker line: the names, then how they behave.
        public string Shakers
        {
            get
            {
                if (ShakerEffects.Length == 0) return null;
                return (ShakerNote == null ? string.Join(", ", ShakerEffects) : T("{0}:", string.Join(", ", ShakerEffects)) + " " + T(ShakerNote)) + ".";
            }
        }

        /// Fills a frame whose stage time (U) and wall time (W) are set. 'before' is U of the previous frame in the
        /// same stage, or -1 when the stage just began or looped.
        public Action<DemoFrame, double> Fill;
    }

    /// The scenario: ten stages. Flying comes before fighting: a fight holds the Combat view for 15 s, which has no G-force curve. Each stage is one record in Stages.
    static class DemoStages
    {
        public const double StageSeconds = 5.0;
        /// The bridge's default hull-low limit (sc_official_bridge.HULL_LOW). check_paths.py compares the two.
        public const double HullLow = 0.40;
        /// How long the hull only fails, before the last hits. Then, from there, when the ship explodes, and the pilot with it:
        /// one event, as in the game, so one explosion.
        const double LowHullSeconds = 8.0, ExplodesAt = 4.0;
        /// The charges left once the Enemy alert is over.
        const int DecoysLeft = 38, NoiseLeft = 3;
        const int AlertStage = 4;   // Enemy alert, in Stages
        const double FootSeconds = 8.0, EvaSeconds = 8.0, BackSeconds = 4.0;
        const double AlignSeconds = 6.0, TravelSeconds = 8.0, CoolSeconds = 6.0, ReadySeconds = 0.3;

        static readonly DemoStage[] Stages =
        {
            new DemoStage
            {
                Name = "Take-off",
                Hud = "the landing view: the gear goes up, the height and the speed climb.",
                ShakerEffects = new[] { "Landing gear", "Speed rumble" },
                ShakerNote = "the gear kicks, rumbles and kicks again, the speed rumble grows",
                Expected = "speed 0 to 200, height 1 to 500 m, gear moving from 1 to 3 s, G-load 1.0 to 1.3, stick resistance 0.2",
                Fill = (f, before) =>
                {
                    f.QState = "OFF";   // the quantum drive is off on take-off, idle in every other stage
                    f.Speed = 200 * f.U / StageSeconds;
                    f.GForce = 1.0 + 0.3 * f.U / StageSeconds;
                    f.ResX = 0.2;
                    f.Gear = f.U < 1.0 ? "DEPLOYED" : f.U < 3.0 ? "RETRACTING" : "RETRACTED";
                    f.Height = 1 + 20 * f.U * f.U;
                }
            },
            new DemoStage
            {
                Name = "Flight moves",
                Hud = "the G-force curve rises above the zero line, then falls below it.",
                Strip = "a teal bar grows from the middle, one way, then the other.",
                ShakerEffects = new[] { "Manoeuvre resistance", "G-load", "Boost push" },
                ShakerNote = "both swing back and forth. At 4 s the boost starts with a kick, then pushes softly",
                Expected = "stick resistance 0.1 to 0.9, G-load -1.7 to 3.7, boost on from 4 to 6 s",
                Seconds = 8.0,
                Fill = (f, before) =>
                {
                    // Two slow, even swings: a pull, then a push.
                    double swing = Math.Sin(f.U * 2 * Math.PI / 4.0);
                    f.Speed = 250 - 40 * swing;
                    f.ResX = 0.5 + 0.4 * swing;
                    f.GForce = 1.0 + 2.7 * swing;
                    // As recorded in the game: on at once, and the push grows in half a second.
                    f.BoostOn = f.U >= 4.0 && f.U < 6.0;
                    f.BoostOut = f.BoostOn ? Math.Min(1.0, (f.U - 4.0) * 1.8) : 0.0;
                }
            },
            new DemoStage
            {
                // A hard pull, then a hard push, with time for the lights to come back after each.
                Name = "High G",
                Hud = "the edges darken and a banner says BLACKOUT RISK, then they turn red and it says REDOUT RISK.",
                Lights = "they darken in the hard pull, then a deep red comes up in the hard push.",
                Strip = "the bar runs from teal to amber to red, to one end in the pull, to the other in the push.",
                ShakerEffects = new[] { "G-load" },
                ShakerNote = "silent in level flight, at full in the pull and in the push",
                ShakersOn = u => (u > 0.2 && u < 7.4) || (u > 9.6 && u < 14.3),
                Expected = "G-load 1.0 up to 8.5 in 3 s, held 3 s, back to 1.0. From 9 s down to -4.5, held to 14 s, and back to 1.0",
                Seconds = 17.0,
                Fill = (f, before) =>
                {
                    f.Speed = 250;
                    f.PeakG = 8.5;
                    f.Phase = f.U < 3.0 ? "Hard pull" : f.U < 6.0 ? "Blackout risk" : f.U < 9.0 ? "Level flight"
                        : f.U < 11.0 ? "Hard push" : f.U < 14.0 ? "Redout risk" : "Level flight";
                    f.GForce = f.U < 3.0 ? Between(1.0, 8.5, f.U / 3.0)
                        : f.U < 6.0 ? 8.5
                        : f.U < 9.0 ? Between(8.5, 1.0, (f.U - 6.0) / 1.5)
                        : f.U < 11.0 ? Between(1.0, -4.5, (f.U - 9.0) / 2.0)
                        : f.U < 14.0 ? -4.5
                        : Between(-4.5, 1.0, (f.U - 14.0) / 0.6);
                }
            },
            new DemoStage
            {
                // The quantum jump has three phases to watch, so it lasts longer than the other stages.
                Name = "Quantum jump",
                Hud = "the ring fills (Align, 6 s), one white flash, then the centre counts down (Travel, 8 s).",
                Lights = "teal fades in, a slow teal wave while travelling, then teal fades out (Cool down, 6 s).",
                ShakerEffects = new[] { "Quantum charging", "Quantum launch", "Quantum cruise", "Quantum arrival", "Stick shaker" },
                ShakerNote = "the charge grows, half a second of silence, a kick at the launch, a kick at the arrival",
                Expected = "Align 0 to 6 s: spool 0 to 1. Travel 6 to 14 s: eta counting down from 8. Cool down 14 to 20 s: spool 0 to 1.",
                Seconds = AlignSeconds + TravelSeconds + CoolSeconds,
                Fill = (f, before) =>
                {
                    f.Speed = 300;
                    f.Navigation = true;
                    if (f.U < AlignSeconds)
                    {
                        f.QState = "ALIGNING"; f.Phase = "Align";
                        // Full half a second before the jump: the charge falls silent, then the launch.
                        f.Spool = Math.Min(1.0, f.U / (AlignSeconds - 0.5)); f.Calib = f.Spool;
                    }
                    else if (f.U < AlignSeconds + TravelSeconds)
                    {
                        f.QState = "TRAVELING"; f.Phase = "Travel";
                        f.Spool = 1.0; f.Calib = 1.0;
                        f.Eta = AlignSeconds + TravelSeconds - f.U; f.Remain = f.Eta * 20000.0;
                    }
                    else if (f.U < AlignSeconds + TravelSeconds + ReadySeconds)
                    {
                        // The game does this: ready for a moment, and only then cooling down.
                        f.QState = "IDLE"; f.Phase = "Cool down";
                        f.Spool = 1.0; f.Calib = 1.0;
                    }
                    else
                    {
                        f.QState = "COOLDOWN"; f.Phase = "Cool down";
                        f.Spool = Math.Min(1.0, (f.U - AlignSeconds - TravelSeconds - ReadySeconds) / (CoolSeconds - ReadySeconds));
                    }
                    f.Shaker = f.Spool > 0.8 ? 0.3 : 0;
                }
            },
            new DemoStage
            {
                Name = "Enemy alert",
                Hud = "amber brackets pulse, the decoys go down and the G-load swings.",
                Lights = "an amber wave, one per second.",
                Matrix = "amber arrowheads close in on a white point, your ship.",
                ShakerEffects = new[] { "Missile warning", "G-load" },
                Expected = "missile warning on, speed 250, decoys 48 to 38, noise 5 to 3, G-load -0.9 to 3.9",
                Seconds = 8.0,
                Fill = (f, before) =>
                {
                    f.Speed = 250; f.GForce = Dodge(f.W);
                    f.Missile = true;
                    f.Decoys = 48 - 2 * (int)Math.Min(5, f.U / 1.3); f.Noise = f.U < 2.5 ? 5 : f.U < 5.0 ? 4 : NoiseLeft;
                    f.ResX = 0.3;
                }
            },
            new DemoStage
            {
                // Twice: from the front through to the hull, then on the left shield 3.5 s later. The side is known by the shield that drops,
                // so the stage opens with whole shields: without them, a stage repeated alone would show a hit from nowhere.
                Name = "Hit taken",
                Hud = "the front lights up, then the left.",
                Lights = "solid red while the hit warning lasts, 7 s.",
                Matrix = "a red spike comes in from the front, then a blue arc lights up on the left.",
                ShakerEffects = new[] { "Hull hit", "Shield hit", "Hit warning" },
                ShakerNote = "the hull: a knock dying into a low rumble; the shield, 3.5 s later: one dry knock",
                ShakersOn = u => u >= 0.2 && u < 7.2,
                Expected = "two one-frame hits: front and hull at 0.2 s (shield 0.5, hull 0.8), left shield at 3.7 s (shield 0.4). Hit warning on for 7 s",
                Seconds = 8.0,
                Fill = (f, before) =>
                {
                    f.Speed = 250; f.GForce = 1.2;
                    if (f.U < 0.2) return;
                    f.Shield = f.U < 3.7 ? 0.5 : 0.4; f.Hull = 0.8;
                    // Each hit lasts one frame, as from the bridge; the plugin makes it last.
                    bool first = Reached(f.U, before, 0.2), second = Reached(f.U, before, 3.7);
                    f.Hit = first || second;
                    f.HitShield = first ? 0.5 : second ? 0.1 : 0;
                    f.HitHull = first ? 0.2 : 0;
                    if (f.U < 7.2) f.Annunciator = DemoFrame.Flashing;
                    f.Front = f.Shield * 0.4;
                    if (f.U >= 3.7) f.Left = 0.1;
                    f.ShieldLight = DemoFrame.Minor;
                }
            },
            new DemoStage
            {
                Name = "Hit given",
                Hud = "the G-load swings.",
                ShakerEffects = new[] { "Gunfire", "G-load" },
                ShakerNote = "the gunfire comes in short bursts",
                Expected = "gunfire bursts at 0.6, G-load -0.9 to 3.9",
                Seconds = 8.0,
                Fill = (f, before) =>
                {
                    f.Speed = 250; f.Shield = 0.5; f.Hull = 0.8;
                    f.GForce = Dodge(f.W);
                    f.Gunfire = (f.W * 2.0) % 1.0 < 0.3 ? 0.6 : 0;
                }
            },
            new DemoStage
            {
                Name = "Low shield",
                Hud = "the shield falls to zero.",
                Matrix = "switch Shield down on first, it starts off. Once the shield is gone, lightning tears a blue shield in two.",
                ShakerEffects = new[] { "Shield drop" },
                ShakerNote = "switch it on first, it starts off. It grows as the shield falls",
                Expected = "shield 0.5 down to 0 in 4 s, then gone for 4 s",
                Seconds = 8.0,   // with Hit given, long enough for the Combat view to let go before the hull fails
                Fill = (f, before) =>
                {
                    f.Speed = 250; f.Hull = 0.8;
                    f.Shield = 0.5 * Math.Max(0.0, 1.0 - f.U / 4.0);
                    f.ShieldLight = f.ShieldDown ? DemoFrame.Major : DemoFrame.Minor;
                }
            },
            new DemoStage
            {
                // One story: the hull is failing, then the ship is lost. The shield is gone since the stage before, so no hit has a side.
                Name = "Ship destruction",
                Hud = "at 30 percent of hull, the whole HUD turns red and two warning lights come on. Then the hit warning flashes, the hull runs to 0, and the ship explodes at 12 s.",
                Lights = "nothing at first. Then red for the hit warning, one white flash, a fireball, then dark.",
                Matrix = "a white H on red is torn in two. Then red spikes reach the ship from all sides, and all goes dark as it explodes.",
                ShakerEffects = new[] { "Hull low pulse", "Stick shaker", "Hull hit", "Hit warning", "Downed", "Dead" },
                ShakerNote = "Hull low pulse is steady, Downed is a short jolt at 12 s, Dead fades with the explosion",
                ShakersOn = u => u < LowHullSeconds + ExplodesAt + 0.5,   // the page adds Dead from the explosion itself
                Expected = "Low hull 0 to 8 s: hull 0.3, hull-low on, warning lights on power and shields. Destruction 8 to 12 s: hull 0.3 down to 0, hull hit on every frame of it, hit warning on, stick shaker 1.0. Downed and dead at 12 s, one frame each: one explosion, 0 to 1 in 4 s",
                Seconds = LowHullSeconds + ExplodesAt + 4.0,   // it ends with the explosion: past it, the warnings would come back over a lost ship
                Fill = (f, before) =>
                {
                    f.Shield = 0;
                    f.Hull = 0.3;
                    if (f.U <= LowHullSeconds)   // the first of the last hits must cost some hull, or it reads as a shield hit
                    {
                        f.Phase = "Low hull";
                        f.Speed = 200;
                        f.PowerLight = DemoFrame.Minor; f.ShieldLight = DemoFrame.Major;
                        return;
                    }
                    f.Phase = "Destruction";
                    double u = f.U - LowHullSeconds, last = Math.Max(0, before - LowHullSeconds);
                    bool gone = u >= ExplodesAt;
                    f.Speed = Math.Max(0, 200 * (1 - u / StageSeconds));
                    f.GForce = gone ? 0 : Dodge(f.W);
                    f.Hull = Math.Max(0, 0.3 * (1 - u / ExplodesAt));   // at zero the explosion starts
                    // The hull lost since the frame before, as the bridge works it out: a hull hit, not a shield hit.
                    f.HitHull = Math.Max(0, 0.3 * (1 - last / ExplodesAt)) - f.Hull;
                    if (!gone) { f.Shaker = 1.0; f.Annunciator = DemoFrame.Flashing; }
                    // One frame each, as from the bridge.
                    f.Downed = f.Dead = Reached(f.U, before, LowHullSeconds + ExplodesAt);
                    if (gone) f.ActorHealth = 0;
                    f.Lost = true;
                }
            },
            new DemoStage
            {
                // Out of the seat, out of the airlock, and back: what the game sends about the player, with no ship in it.
                Name = "Out of the ship",
                Hud = "a spaceman takes the ship's place, with rings for oxygen and health, and your heartbeat. Then a low air warning.",
                Lights = "a slow amber wave when the oxygen runs low on the spacewalk, then red.",
                Matrix = "O2 drains in a white tank, amber, then red.",
                ShakersOn = u => false,
                Expected = "On foot 0 to 8 s: heart rate 75 to 110. Spacewalk 8 to 16 s: no gravity, no air, -120 degrees outside, oxygen 100 to 10, heart rate to 140. Then back in the seat",
                Seconds = FootSeconds + EvaSeconds + BackSeconds,
                Fill = (f, before) =>
                {
                    if (f.U < FootSeconds)
                    {
                        f.Locomotion = "ON_FOOT"; f.Phase = "On foot";
                        f.HeartRate = Between(75, 110, f.U / FootSeconds);
                    }
                    else if (f.U < FootSeconds + EvaSeconds)
                    {
                        double k = (f.U - FootSeconds) / EvaSeconds;
                        f.Locomotion = "EVA"; f.Phase = "Spacewalk";
                        f.Gravity = 0; f.Pressure = 0; f.Outside = -120;
                        f.Oxygen = Between(100, 10, k);
                        f.HeartRate = Between(110, 140, k);
                    }
                    else
                    {
                        double k = (f.U - FootSeconds - EvaSeconds) / BackSeconds;
                        f.Phase = "Back in the seat";
                        f.Oxygen = Between(10, 100, k);
                        f.HeartRate = Between(140, 80, k);
                    }
                }
            },
        };

        public static int StageCount { get { return Stages.Length; } }

        /// The whole sequence, every stage once.
        public static int SequenceSeconds { get { return (int)Stages.Sum(s => s.Seconds); } }

        public static double Length(int stage) { return Stages[stage].Seconds; }

        public static string StageName(int i) { return i >= 0 && i < StageCount ? Stages[i].Name : "Starting"; }
        public static DemoStage Stage(int i) { return Stages[i]; }

        /// What stage 'stage' sends at u seconds into it, with w the wall time. 'before' is u of the previous frame
        /// in the same stage, or -1 when the stage just began or looped: a one-frame event fires on the frame that
        /// reaches its time, exactly once, as from the bridge. Defaults: a healthy ship, at rest, no warnings.
        public static DemoFrame At(int stage, double u, double w, double before)
        {
            // Never a dead flat line: a ship in flight always feels a little.
            var f = new DemoFrame { Stage = stage, U = u, W = w, GForce = 1.0 + 0.2 * Math.Sin(w * 1.7) + 0.1 * Math.Sin(w * 4.1) };
            if (stage > AlertStage) { f.Decoys = DecoysLeft; f.Noise = NoiseLeft; }
            Stages[stage].Fill(f, before);
            return f;
        }

        /// The whole sequence as a recording: one line per frame, in the bridge's file format. The Recorded flight page plays it as
        /// a flight that is always there. Each line is made when it is read, so nothing is kept in memory.
        public static IEnumerable<string> Lines()
        {
            const int Rate = 20;   // frames a second, as from the bridge
            int sent = 0;
            for (int stage = 0; stage < StageCount; stage++)
            {
                int frames = (int)Math.Round(Length(stage) * Rate);
                for (int i = 0; i < frames; i++, sent++)
                {
                    double now = sent / (double)Rate;
                    string frame = At(stage, i / (double)Rate, now, i == 0 ? -1.0 : (i - 1) / (double)Rate).ToJson(sent + 1);
                    yield return "{\"t\":" + now.ToString("0.00", CultureInfo.InvariantCulture) + ",\"frame\":" + frame + "}";
                }
            }
        }

        /// The G-load of a ship that dodges: pulls and small pushes, never enough to dim the lights.
        static double Dodge(double w) { return 1.5 + 2.4 * Math.Sin(w * 2 * Math.PI / 5.0); }

        /// From a to b as k goes from 0 to 1, then b.
        static double Between(double a, double b, double k) { return a + (b - a) * Math.Min(1.0, k); }

        /// True on the one frame that reaches 'at' seconds into the stage.
        static bool Reached(double u, double before, double at) { return before < at && u >= at; }
    }

    /// Sends the demo at 20 Hz to our own UDP port: the whole sequence in a loop, or one stage held on repeat.
    /// It keeps sending while the player tunes effects on other SimHub pages, and stops by itself when live game
    /// data arrives or after MaxMinutes, so a forgotten demo cannot mix with a flight or play on for hours.
    sealed class DemoSender : IDisposable
    {
        const int PeriodMs = 50;
        /// The demo sends 20 frames a second. More on the port means the game's live data arrives too.
        public const double LiveRate = 30;
        public const int MaxMinutes = 10;
        readonly Stopwatch clock = Stopwatch.StartNew();
        /// Since the start: the clock above restarts when the player picks a stage.
        readonly Stopwatch running = Stopwatch.StartNew();
        readonly Func<double> framesPerSec;
        readonly LoopbackSender sender;
        long sequence;
        int lastHold = -1;
        // Where the previous frame was, so a one-frame event is sent exactly once.
        int prevStage = -1;
        double prevU;

        public volatile int Stage;
        /// -1 = run the whole sequence; 0 to 9 = hold one stage on repeat.
        public volatile int Hold = -1;
        /// The last frame sent, so the page can show the meters move. Null before the first.
        public volatile DemoFrame Last;
        /// Null while it sends. Once it stopped by itself, the sentence that says why; it sends nothing more.
        public volatile string StoppedBecause;

        /// Starts sending at once. 'hold' as in Hold, set before the first frame. 'framesPerSec' reads how many
        /// frames reach the plugin's port each second, the demo's included.
        public DemoSender(int port, int hold, Func<double> framesPerSec)
        {
            Hold = hold;
            this.framesPerSec = framesPerSec;
            sender = new LoopbackSender(port, PeriodMs, Next);
        }

        public void Dispose()
        {
            sender.Dispose();
        }

        /// Seconds since the demo started.
        public double SecondsRunning { get { return running.Elapsed.TotalSeconds; } }

        /// Why the demo should stop by itself now, or null to go on.
        internal static string StopReason(double framesPerSec, double minutesRunning)
        {
            if (framesPerSec > LiveRate) return T("Demo stopped: live game data arrived, and the two would mix.");
            if (minutesRunning >= MaxMinutes) return T("Demo stopped after {0} minutes. Start it again to go on.", MaxMinutes);
            return null;
        }

        /// The next frame, as bytes, or null once the demo stopped by itself.
        byte[] Next()
        {
            if (StoppedBecause != null) return null;
            StoppedBecause = StopReason(framesPerSec(), running.Elapsed.TotalMinutes);
            if (StoppedBecause != null) return null;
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
            return Encoding.UTF8.GetBytes(frame.ToJson(++sequence));
        }
    }
}
