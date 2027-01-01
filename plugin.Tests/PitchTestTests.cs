using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using StarCitizenTelemetry;
using Xunit;

namespace StarCitizenTelemetry.Tests
{
    public class PitchTestTests
    {
        double now = 100;
        readonly PitchTest test;
        public PitchTestTests() { test = new PitchTest(() => now); }

        void Go(double seconds) { now = 100 + seconds; }

        [Fact]
        public void Without_a_test_nothing_plays()
        {
            Assert.False(test.Running || test.Over);
            Assert.Equal(0.0, test.Level);
            Assert.Equal(0, test.StepNow);
            Assert.Null(test.Missed());
        }

        [Fact]
        public void It_waits_then_goes_down_and_ends_by_itself()
        {
            test.Start();
            Go(3.9);
            Assert.True(test.Running);
            Assert.Equal(0.0, test.Level);
            var heard = Enumerable.Range(0, PitchTest.Steps).Select(i => { Go(4.5 + i * 4); Assert.Equal(1.0, test.Level); Assert.Equal(i + 1, test.StepNow); return test.Pitch; }).ToArray();
            Assert.Equal(new[] { 60, 55, 50, 45, 40, 35, 30, 25 }, heard);
            Go(36.1);
            Assert.True(test.Over);
            Assert.False(test.Running);
            Assert.Equal(0.0, test.Level);
        }

        [Fact]
        public void Two_buzzes_in_a_step()
        {
            test.Start();
            foreach (var (at, level) in new[] { (4.1, 1.0), (5.7, 0.0), (6.1, 1.0), (7.7, 0.0) })
            {
                Go(at);
                Assert.Equal(level, test.Level);
            }
        }

        /// The answer is the last pitch that was felt, not the one that was missed.
        [Theory]
        [InlineData(2, null)]   // before the first step
        [InlineData(5, null)]   // 60 Hz: nothing was felt at all
        [InlineData(9, 60)]     // 55 Hz missed
        [InlineData(25, 40)]    // 35 Hz missed
        [InlineData(33, 30)]    // 25 Hz missed
        public void The_lowest_pitch_felt(double at, int? lowest)
        {
            test.Start();
            Go(at);
            Assert.Equal(lowest, test.Missed());
            Assert.False(test.Running);
            Assert.Equal(0.0, test.Level);
        }

        [Fact]
        public void A_saved_value_stays_within_the_choices()
        {
            Assert.Equal(25, PitchTest.Within(-3));
            Assert.Equal(60, PitchTest.Within(500));
            Assert.Equal(25, new ShakerSettings().LowestPitch);
            Assert.Equal(new[] { 25, 30, 35, 40, 45, 50, 55, 60 }, PitchTest.Choices);
        }

        static JToken[] Effects(string file)
        {
            using (var stream = typeof(PitchTestTests).Assembly.GetManifestResourceStream(file))
            using (var reader = new StreamReader(stream))
                return JObject.Parse(reader.ReadToEnd())["EffectsContainers"].SelectMany(group => group["EffectsContainers"]).ToArray();
        }

        /// An effect without the property would stay silent on shakers that need a higher pitch. The speakers and the motors have no such limit.
        [Fact]
        public void Every_shaker_effect_follows_the_lowest_pitch()
        {
            foreach (JToken effect in Effects("shakeit.siprofile"))
            {
                string pitch = (string)effect["FrontLeftFrequencyFormula"]["Expression"];
                Assert.True((bool)effect["ForceFrequencies"]);
                if (((string)effect["Description"]).StartsWith("Lowest pitch test")) Assert.Equal("[SCTelemetry.ShakerTestPitch]", pitch);
                else Assert.EndsWith(" + [SCTelemetry.ShakerLowestPitch] - 25", pitch);
            }
            Assert.DoesNotContain("ShakerLowestPitch", string.Concat(Effects("speakers.siprofile").Concat(Effects("motors.siprofile")).Select(e => e.ToString())));
        }
    }
}
