// What a recorded flight plays, and when: one line per effect of the ready-made profiles, for the Recorded flight page.
// It runs the flight's frames through the plugin's own Feed, at their own time, before the replay starts, so the page knows what
// comes and never misses an effect shorter than its refresh.
// The rules below say when a profile's effect is felt or seen. They repeat tools/build_profiles.py and the scripts in
// profiles/ambient-lights, light-strip and light-matrix: change both. TimelineTests checks that no effect of a profile is missing.
// Uses nothing from SimHub, so plugin.Tests compiles this file on its own.
using System;
using System.Collections.Generic;
using System.Linq;
using static StarCitizenTelemetry.Words;

namespace StarCitizenTelemetry
{
    /// One stretch of the flight, in seconds from its first frame.
    struct Stretch
    {
        public double From, To;
    }

    /// One effect of a profile, and when it plays in this flight.
    sealed class Track
    {
        /// shakers, motors, lights, strip or matrix.
        public string Output;
        /// As in the profile, so the player finds its switch in SimHub.
        public string Name;
        public Stretch[] Stretches;

        /// The value that sets it off: its name, its unit (m/s, G, % or empty for on and off), and its course over the flight.
        public string Value, Unit;
        public Curve Curve;
        /// It plays past these limits, in that unit. Null when it has none: an event sets it off.
        public double? Above, Below;
        /// It has a limit, and its value never passed it in this flight. When this is false and the effect is still silent, something else
        /// holds it back: the shields that navigation mode switches off, or an air that can be breathed.
        public bool StaysInLimits
        {
            get { return (Above != null || Below != null) && !(Above != null && Curve.Highest > Above) && !(Below != null && Curve.Lowest < Below); }
        }
        /// When it plays, in a sentence.
        public string When;

        /// A value in its unit: 303 m/s, 2.2 G, 40 %.
        public string Show(double value)
        {
            return value.ToString(Unit == "G" ? "0.0" : "0", System.Globalization.CultureInfo.InvariantCulture) + " " + Unit;
        }

        /// The first words of a light script, before the name of its effect.
        public const string Script = "// SC Telemetry - ";

        /// 'text' is how a profile names an effect: "Landing gear, centre" or "Landing gear, speakers" for a shaker,
        /// "// SC Telemetry - hit warning (one effect...)" for a light.
        public bool IsNamed(string text)
        {
            if (Output != Timeline.Shakers && Output != Timeline.Motors) return text.StartsWith(Script + Name, StringComparison.OrdinalIgnoreCase);
            int comma = text.LastIndexOf(", ", StringComparison.Ordinal);
            return string.Equals(comma < 0 ? text : text.Substring(0, comma), Name, StringComparison.OrdinalIgnoreCase);
        }

        /// It plays at some moment between the two. Both in seconds.
        public bool Plays(double from, double to)
        {
            foreach (Stretch stretch in Stretches)
                if (stretch.From <= to && stretch.To >= from) return true;
            return false;
        }
    }

    /// Follows a flight frame by frame and notes when each effect starts and stops.
    sealed class Timeline
    {
        public const string Shakers = "shakers", Motors = "motors", Lights = "lights", Strip = "strip", Matrix = "matrix";
        /// All of them, in the order of the page.
        public static readonly string[] Outputs = { Shakers, Motors, Lights, Strip, Matrix };

        /// Weaker than this, from 0 to 1, nobody feels it: a ship that drifts at 1 m/s has no speed rumble.
        const double Felt = 0.03;
        /// Two plays closer than this, in seconds, are one: G that hovers at a limit is not a row of dots.
        const double Joined = 0.3;
        /// Without a frame for this long, in seconds, the effects have stopped (Feed counts it as not connected).
        const double Quiet = 0.5;

        const string Instruments = "vehicle.state.flight.instruments.";

        sealed class Rule
        {
            public string Output, Name;
            /// How strong the effect is now, from 0 to 1.
            public Func<Feed, double> Strength;
            public Signal Signal;
            public double? Over, Under;
            public Func<string> Sentence;
            public readonly List<Stretch> Stretches = new List<Stretch>();
            public bool On;

            public Rule Above(double limit) { Over = limit; return this; }
            public Rule Below(double limit) { Under = limit; return this; }
            public Rule When(Func<string> sentence) { Sentence = sentence; return this; }

            public Track Track()
            {
                var track = new Track { Output = Output, Name = Name, Stretches = Stretches.ToArray(), Value = Signal.Name(), Unit = Signal.Unit, Curve = Signal.Curve, Above = Over, Below = Under };
                track.When = Sentence != null ? Sentence()
                    : Over != null && Under != null ? T("Plays above {0}, or under {1}.", track.Show(Over.Value), track.Show(Under.Value))
                    : Over != null ? T("Plays above {0}.", track.Show(Over.Value)) : T("Plays under {0}.", track.Show(Under.Value));
                return track;
            }
        }

        static double If(bool on) { return on ? 1.0 : 0.0; }

        static double GLoad(Feed f)
        {
            double g = f.Number(Instruments + "g_meter.current");
            // The profile plays it softer in a slow ship: when it plays is the same.
            return g > 1.5 ? (g - 1.5) / 6.5 : g < -0.5 ? (-0.5 - g) / 3.5 : 0.0;
        }

        static bool Hit(Feed f) { return f.Number("derived.hit_annunciator_active") > 0; }
        static bool Missile(Feed f) { return f.Number("derived.missile_warning_active") > 0; }

        /// In navigation mode the ship switches its shields off itself.
        static bool Navigates(Feed f) { return f.Text("vehicle.state.master_mode.mode").EndsWith("_NAVIGATION", StringComparison.Ordinal); }

        static bool LowAir(Feed f)
        {
            if ((f.Stance != "foot" && f.Stance != "eva") || f.Number("actor.environment.breathable_atmosphere") > 0) return false;
            double full = f.Number("actor.vitals.oxygen.max");
            return full > 0 && f.Number("actor.vitals.oxygen.current") / full < 0.5;
        }

        static bool Quantum(Feed f)
        {
            string state = f.Text("vehicle.state.quantum_travel.state");
            if (state.EndsWith("_TRAVELING", StringComparison.Ordinal)) return true;
            // The spool goes from 0 to 1 in both: the light grows with the charge, and fades with the cooldown.
            double spool = f.Number("vehicle.state.quantum_travel.spool_ratio");
            return (state.EndsWith("_ALIGNING", StringComparison.Ordinal) && spool > Felt)
                || (state.EndsWith("_IDLE", StringComparison.Ordinal) && f.JumpCharge > Felt)
                || (state.EndsWith("_COOLDOWN", StringComparison.Ordinal) && 1.0 - spool > Felt);
        }

        /// The value that sets an effect off, as the player knows it. Several effects can follow the same one.
        sealed class Signal
        {
            public Func<string> Name;
            /// m/s, G, %, or empty for a value that is only on or off.
            public string Unit, Path;
            public Func<Feed, double> Value;
            public readonly Curve Curve = new Curve();
        }

        static Signal Measure(Func<string> name, string unit, string path, double scale = 1.0)
        {
            return new Signal { Name = name, Unit = unit, Path = path, Value = f => f.Number(path) * scale };
        }

        static Signal State(Func<string> name, string path, params string[] ends)
        {
            return new Signal { Name = name, Unit = "", Path = path, Value = f => If(ends.Any(end => f.Text(path).EndsWith(end, StringComparison.Ordinal))) };
        }

        static readonly Func<string> InTravel = () => T("Quantum travel");

        readonly Signal speed = Measure(() => T("Speed"), "m/s", Instruments + "speed"),
            g = Measure(() => T("G-load"), "G", Instruments + "g_meter.current"),
            boost = Measure(() => T("Boost"), "%", Instruments + "boost.output", 100),
            resistance = Measure(() => T("Resistance"), "%", "force_feedback.angular.x.resistance", 100),
            gunfire = Measure(() => T("Gunfire"), "%", "force_feedback.gunfire", 100),
            stick = Measure(() => T("Stick shaker"), "%", "force_feedback.stick_shaker", 100),
            hull = Measure(() => T("Hull"), "%", "derived.hull_ratio", 100),
            shield = Measure(() => T("Shield"), "%", "derived.shield_level", 100),
            hitLight = Measure(() => T("Hit warning"), "", "derived.hit_annunciator_active"),
            missileLight = Measure(() => T("Missile warning"), "", "derived.missile_warning_active"),
            downed = Measure(() => T("Downed"), "", "derived.downed"),
            gear = State(() => T("Landing gear moving"), "vehicle.state.flight.state.gear", "_DEPLOYING", "_RETRACTING"),
            travel = State(InTravel, "vehicle.state.quantum_travel.state", "_TRAVELING"),
            spool = Measure(() => T("Quantum drive charge"), "%", "vehicle.state.quantum_travel.spool_ratio", 100),
            oxygen = new Signal
            {
                Name = () => T("Oxygen"), Unit = "%", Path = "actor.vitals.oxygen.current",
                Value = f => f.Number("actor.vitals.oxygen.max") > 0 ? f.Number("actor.vitals.oxygen.current") / f.Number("actor.vitals.oxygen.max") * 100 : double.NaN
            };

        static Rule Shaker(string name, Signal signal, Func<Feed, double> strength) { return new Rule { Output = Shakers, Name = name, Signal = signal, Strength = strength }; }
        static Rule Motor(string name, Signal signal, Func<Feed, double> strength) { return new Rule { Output = Motors, Name = name, Signal = signal, Strength = strength }; }
        /// Every light but the explosion's own steps aside while the explosion plays.
        static Rule Light(string name, Signal signal, Func<Feed, bool> on) { return new Rule { Output = Lights, Name = name, Signal = signal, Strength = f => If(f.Explosion <= 0 && on(f)) }; }

        /// A warning of the matrix. It shows the most urgent one, so all but the first can be covered.
        static Rule Warning(string name, Signal signal, Func<Feed, bool> on, Func<string> when)
        {
            return new Rule { Output = Matrix, Name = name, Signal = signal, Strength = f => If(f.Explosion <= 0 && on(f)) }.When(when);
        }

        Rule[] Rules()
        {
            Func<string> dies = () => T("Plays when you die, or when the hull falls to zero."),
                charges = () => T("Plays while the quantum drive charges, and stops when it is ready.");
            Func<string, string> coverable = text => text + " " + T("A more urgent warning covers it.");
            // The limits are where the effect is first felt (Felt), so a little past the profile's own.
            const double pull = 1.5 + Felt * 6.5, push = -0.5 - Felt * 3.5;
            return new[]
            {
                // Under 50 m/s, the profile gives 0.8% for each m/s: that is where it is first felt.
                Shaker("Speed rumble", speed, f => f.Number(Instruments + "speed") / 125.0).Above(Felt * 125),
                Shaker("G-load", g, GLoad).Above(pull).Below(push),
                Shaker("Boost push", boost, f => f.BoostKick > 0 ? 1.0 : f.Number(Instruments + "boost.output") * 0.35).When(() => T("Plays as the boost starts, and softly while it lasts.")),
                Shaker("Manoeuvre resistance", resistance, f => f.Number("force_feedback.angular.x.resistance")).Above(Felt * 100),
                Shaker("Landing gear", gear, f => If(f.GearKick > 0 || f.GearMoving)).When(() => T("Plays when the landing gear starts to move, while it moves, and when it locks.")),
                Shaker("Gunfire", gunfire, f => f.Number("force_feedback.gunfire")).Above(Felt * 100),
                Shaker("Stick shaker", stick, f => f.Number("force_feedback.stick_shaker")).Above(Felt * 100),
                Shaker("Hull hit", hull, f => If(f.Hit > 0 && f.Hit < 0.83 && f.HitHull)).When(() => T("Plays when the hull is hit.")),
                Shaker("Shield hit", shield, f => If(f.Hit > 0 && f.Hit < 0.2 && !f.HitHull)).When(() => T("Plays when a hit is held by the shield.")),
                Shaker("Hull low pulse", hull, f => f.Number("derived.hull_low")).Below(DemoStages.HullLow * 100),
                Shaker("Shield drop", shield, f => Navigates(f) ? 0.0 : f.Number("derived.has_shields") * (1.0 - f.Number("derived.shield_level"))).When(() => T("Plays as the shield goes down, but not in navigation mode, where the ship switches it off.")).Below(100 - Felt * 100),
                Shaker("Hit warning", hitLight, f => If(Hit(f))).When(() => T("Plays while the ship's hit warning is on.")),
                Shaker("Missile warning", missileLight, f => If(Missile(f))).When(() => T("Plays while the ship's missile warning is on.")),
                Shaker("Downed", downed, f => f.Number("derived.downed")).When(() => T("Plays when you are downed.")),
                Shaker("Dead", hull, f => If(f.Explosion > 0)).When(dies),
                Shaker("Quantum charging", spool, f => f.JumpCharge).When(charges),
                Shaker("Quantum launch", travel, f => If(f.Jump > 0 && f.Jump < 0.7)).When(() => T("Plays as the quantum travel starts.")),
                Shaker("Quantum cruise", travel, f => If(f.Jump == 0 && f.Text("vehicle.state.quantum_travel.state").EndsWith("_TRAVELING", StringComparison.Ordinal))).When(() => T("Plays during the quantum travel, after the launch.")),
                Shaker("Quantum arrival", travel, f => If(f.JumpArrival > 0 && f.JumpArrival < 0.83)).When(() => T("Plays as the quantum travel ends.")),
                Motor("G-load", g, GLoad).Above(pull).Below(push),
                Motor("Quantum charging", spool, f => f.JumpCharge).When(charges),
                Motor("Quantum cooldown", spool, f => f.JumpCooldown).When(() => T("Plays while the quantum drive cools down, right after a travel.")),
                Light("Hit", hitLight, Hit).When(() => T("Plays while the ship's hit warning is on.")),
                Light("Missile", missileLight, Missile).When(() => T("Plays while the ship's missile warning is on.")),
                Light("Quantum", spool, Quantum).When(() => T("Plays while the quantum drive charges, travels or cools down.")),
                new Rule { Output = Lights, Name = "Explosion", Signal = hull, Strength = f => If(f.Explosion > 0) }.When(dies),
                Light("G-force", g, f => !Hit(f) && !Missile(f) && f.GStrain != 0).Above(Effects.DarkFrom).Below(Effects.RedFrom),
                Light("Low air", oxygen, LowAir).Below(50).When(() => T("Plays out of the ship, without air to breathe, when the oxygen is under 50 %.")),
                new Rule { Output = Strip, Name = "G-force gauge", Signal = g, Strength = f => If(Math.Abs(f.Number(Instruments + "g_meter.current")) > 0.05) }
                    .When(() => T("Shows the G-force at any time: amber from 4 G or -2 G, red from 6 G or -3 G.")),
                // From the most urgent to the least, as they cover each other.
                Warning("Missile warning", missileLight, Missile, () => T("Plays while the ship's missile warning is on.")),
                Warning("Low air", oxygen, LowAir, () => coverable(T("Plays out of the ship, without air to breathe, when the oxygen is under 50 %."))).Below(50),
                Warning("Hit on the hull", hull, f => f.Hit > 0 && f.HitHull, () => coverable(T("Plays when the hull is hit."))),
                Warning("Hull low", hull, f => f.Number("derived.hull_low") > 0, () => coverable(T("Plays under {0}.", DemoStages.HullLow * 100 + " %"))).Below(DemoStages.HullLow * 100),
                Warning("Hit on the shield", shield, f => f.Hit > 0 && !f.HitHull, () => coverable(T("Plays when a hit is held by the shield."))),
                Warning("Shield down", shield, f => f.Number("derived.has_shields") > 0 && f.Number("derived.shield_level") <= 0.01 && !Navigates(f), () => coverable(T("Plays when the shield is gone, but not in navigation mode, where the ship switches it off."))).Below(1),
            };
        }

        readonly Rule[] rules;
        readonly Signal[] signals;
        readonly Feed feed;
        double now, before;

        public Timeline()
        {
            feed = new Feed(() => now);
            rules = Rules();
            signals = rules.Select(rule => rule.Signal).Distinct().ToArray();
        }

        /// The next frame of the flight, as the bridge sent it, and when it plays.
        public void Add(byte[] frame, double at)
        {
            // Nothing arrived for a while: what still played went silent on the way.
            if (at - before > Quiet) StopAll(before + Quiet);
            now = before = at;
            feed.Accept(frame);
            foreach (Signal signal in signals)
                if (feed.Has(signal.Path)) signal.Curve.Add(at, signal.Value(feed));
            foreach (Rule rule in rules)
            {
                bool on = rule.Strength(feed) > Felt;
                if (on && !rule.On) Start(rule, at);
                else if (!on && rule.On) Stop(rule, at);
                rule.On = on;
            }
        }

        static void Start(Rule rule, double at)
        {
            int last = rule.Stretches.Count - 1;
            double from = at;
            if (last >= 0 && at - rule.Stretches[last].To < Joined)
            {
                from = rule.Stretches[last].From;
                rule.Stretches.RemoveAt(last);
            }
            rule.Stretches.Add(new Stretch { From = from, To = at });
        }

        static void Stop(Rule rule, double at)
        {
            int last = rule.Stretches.Count - 1;
            rule.Stretches[last] = new Stretch { From = rule.Stretches[last].From, To = at };
        }

        void StopAll(double at)
        {
            foreach (Rule rule in rules)
            {
                if (rule.On) Stop(rule, at);
                rule.On = false;
            }
        }

        /// The flight is over: every effect, in the order of the profiles. One that never plays has no stretch.
        public Track[] Finish()
        {
            StopAll(before);
            return rules.Select(rule => rule.Track()).ToArray();
        }
    }
}
