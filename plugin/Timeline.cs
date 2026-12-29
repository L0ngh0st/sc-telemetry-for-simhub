// What a recorded flight plays, and when: one line per effect of the ready-made profiles, for the Recorded flight page.
// It runs the flight's frames through the plugin's own Feed, at their own time, before the replay starts, so the page knows what
// comes and never misses an effect shorter than its refresh.
// The rules below say when a profile's effect is felt or seen. They repeat tools/build_profiles.py and profiles/ambient-lights/src:
// change both. TimelineTests checks that no shaker or motor effect is missing.
// Uses nothing from SimHub, so plugin.Tests compiles this file on its own.
using System;
using System.Collections.Generic;
using System.Linq;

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
        /// shakers, motors or lights.
        public string Output;
        /// As in the profile, so the player finds its switch in SimHub.
        public string Name;
        public Stretch[] Stretches;

        /// The first words of a light script, before the name of its effect.
        const string Script = "// SC Telemetry - ";

        /// 'text' is how a profile names an effect: "Landing gear, centre" or "Landing gear, speakers" for a shaker,
        /// "// SC Telemetry - hit warning (one effect...)" for a light.
        public bool IsNamed(string text)
        {
            if (Output == Timeline.Lights) return text.StartsWith(Script + Name, StringComparison.OrdinalIgnoreCase);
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
        public const string Shakers = "shakers", Motors = "motors", Lights = "lights";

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
            public readonly List<Stretch> Stretches = new List<Stretch>();
            public bool On;
        }

        static double If(bool on) { return on ? 1.0 : 0.0; }

        static double GLoad(Feed f)
        {
            double g = f.Number(Instruments + "g_meter.current");
            return g > 2.0 ? (g - 2.0) / 6.0 : g < -0.5 ? (-0.5 - g) / 3.5 : 0.0;
        }

        static bool Hit(Feed f) { return f.Number("derived.hit_annunciator_active") > 0; }
        static bool Missile(Feed f) { return f.Number("derived.missile_warning_active") > 0; }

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
            return (state.EndsWith("_ALIGNING", StringComparison.Ordinal) || state.EndsWith("_COOLDOWN", StringComparison.Ordinal))
                && f.Number("vehicle.state.quantum_travel.spool_ratio") > Felt;
        }

        static Rule Shaker(string name, Func<Feed, double> strength) { return new Rule { Output = Shakers, Name = name, Strength = strength }; }
        static Rule Motor(string name, Func<Feed, double> strength) { return new Rule { Output = Motors, Name = name, Strength = strength }; }
        /// Every light but the explosion's own steps aside while the explosion plays.
        static Rule Light(string name, Func<Feed, bool> on) { return new Rule { Output = Lights, Name = name, Strength = f => If(f.Explosion <= 0 && on(f)) }; }

        readonly Rule[] rules =
        {
            Shaker("Speed rumble", f => f.Number(Instruments + "speed") / 300.0),
            Shaker("G-load", GLoad),
            Shaker("Boost push", f => f.Number(Instruments + "boost.output")),
            Shaker("Manoeuvre resistance", f => f.Number("force_feedback.angular.x.resistance")),
            Shaker("Landing gear", f => If(f.GearKick > 0 || f.GearMoving)),
            Shaker("Gunfire", f => f.Number("force_feedback.gunfire")),
            Shaker("Stick shaker", f => f.Number("force_feedback.stick_shaker")),
            Shaker("Hull hit", f => If(f.Hit > 0 && f.Hit < 0.83 && f.HitHull)),
            Shaker("Shield hit", f => If(f.Hit > 0 && f.Hit < 0.2 && !f.HitHull)),
            Shaker("Hull low pulse", f => f.Number("derived.hull_low")),
            Shaker("Shield drop", f => f.Number("derived.has_shields") * (1.0 - f.Number("derived.shield_level"))),
            Shaker("Hit warning", f => If(Hit(f))),
            Shaker("Missile warning", f => If(Missile(f))),
            Shaker("Downed", f => f.Number("derived.downed")),
            Shaker("Dead", f => If(f.Explosion > 0)),
            Shaker("Quantum charging", f => f.JumpCharge),
            Shaker("Quantum launch", f => If(f.Jump > 0)),
            Shaker("Quantum arrival", f => If(f.JumpArrival > 0)),
            Motor("G-load", GLoad),
            Motor("Quantum charging", f => f.JumpCharge),
            Motor("Quantum cooldown", f => f.JumpCooldown),
            Light("Hit", Hit),
            Light("Missile", Missile),
            Light("Quantum", Quantum),
            new Rule { Output = Lights, Name = "Explosion", Strength = f => If(f.Explosion > 0) },
            Light("G-force", f => !Hit(f) && !Missile(f) && f.GStrain != 0),
            Light("Low air", LowAir),
        };

        readonly Feed feed;
        double now, before;

        public Timeline()
        {
            feed = new Feed(() => now);
        }

        /// The next frame of the flight, as the bridge sent it, and when it plays.
        public void Add(byte[] frame, double at)
        {
            // Nothing arrived for a while: what still played went silent on the way.
            if (at - before > Quiet) StopAll(before + Quiet);
            now = before = at;
            feed.Accept(frame);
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
            return rules.Select(rule => new Track { Output = rule.Output, Name = rule.Name, Stretches = rule.Stretches.ToArray() }).ToArray();
        }
    }
}
