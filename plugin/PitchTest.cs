// The lowest pitch that a player's shakers can make them feel, and the test that finds it: a buzz that goes down step by step.
// Only the timing is here. The effect "Lowest pitch test" of the bass shaker profile plays it, from two properties (SCTelemetry.cs),
// and PitchRow.cs shows it. Uses nothing from SimHub, so plugin.Tests compiles this file on its own.
using System;
using System.Linq;

namespace StarCitizenTelemetry
{
    /// Saved with SimHub's settings.
    public class ShakerSettings
    {
        public int LowestPitch { get; set; } = PitchTest.Lowest;
    }

    sealed class PitchTest
    {
        /// In hertz. Lowest is the lowest pitch of our effects (PITCH in tools/build_profiles.py): choosing it changes nothing.
        public const int Lowest = 25, Highest = 60, Step = 5;
        public const int Steps = (Highest - Lowest) / Step + 1;
        /// SimHub needs a moment to see that a game runs, before it plays anything.
        public const double LeadSeconds = 4, StepSeconds = 4;
        /// Two buzzes in each step, with a silence after each.
        const double BuzzSeconds = 1.5, BeatSeconds = 2;

        public static int[] Choices { get { return Enumerable.Range(0, Steps).Select(i => Lowest + i * Step).ToArray(); } }

        /// A saved value may come from a file edited by hand.
        public static int Within(int pitch) { return Math.Max(Lowest, Math.Min(Highest, pitch)); }

        readonly Func<double> clock;
        /// The page starts it, SimHub's threads read it.
        readonly object gate = new object();
        double? start;

        public PitchTest(Func<double> clock) { this.clock = clock; }

        public void Start() { lock (gate) start = clock(); }
        public void Stop() { lock (gate) start = null; }

        /// Seconds since the first step. Below zero before it, null without a test.
        double? At { get { lock (gate) return start == null ? (double?)null : clock() - start.Value - LeadSeconds; } }

        static int StepAt(double at) { return at < 0 ? -1 : (int)(at / StepSeconds); }
        static int PitchOf(int step) { return Highest - Math.Max(0, Math.Min(Steps - 1, step)) * Step; }

        /// From Start to the end of the last step. It ends by itself, even when the page is closed.
        public bool Running { get { double? at = At; return at != null && StepAt(at.Value) < Steps; } }

        /// Every step has played, and nobody said "nothing".
        public bool Over { get { double? at = At; return at != null && StepAt(at.Value) >= Steps; } }

        /// The step now, from 1. 0 before the first one, and without a test.
        public int StepNow { get { double? at = At; return at == null ? 0 : Math.Min(Steps, StepAt(at.Value) + 1); } }

        /// The pitch now, in hertz. Never 0: an effect at 0 Hz makes no sense, even at no strength.
        public int Pitch { get { double? at = At; return at == null ? Highest : PitchOf(StepAt(at.Value)); } }

        /// The strength now: 1 during a buzz, 0 otherwise.
        public double Level
        {
            get
            {
                double? at = At;
                return at != null && at >= 0 && StepAt(at.Value) < Steps && at.Value % BeatSeconds < BuzzSeconds ? 1.0 : 0.0;
            }
        }

        /// The player feels nothing at this step: gives the pitch of the step before, the lowest one they felt. Null when they felt none.
        public int? Missed()
        {
            double? at = At;
            Stop();
            int step = at == null ? -1 : Math.Min(Steps, StepAt(at.Value));
            return step < 1 ? (int?)null : PitchOf(step - 1);
        }
    }
}
