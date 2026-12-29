using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using StarCitizenTelemetry;
using Xunit;

namespace StarCitizenTelemetry.Tests
{
    public class OldProfilesTests
    {
        /// The Shield drop of 0.7.0, to the letter.
        const string Shipped = "[SCTelemetry.derived.has_shields] * (1 - [SCTelemetry.derived.shield_level]) * 100";

        [Fact]
        public void An_effect_of_an_earlier_release_is_old()
        {
            Assert.True(OldProfiles.IsOldEffect(Shipped));
            Assert.True(OldProfiles.IsOldEffect(Shipped.Replace(" * ", "\r\n * ")));
        }

        [Theory]
        [InlineData("[SCTelemetry.derived.has_shields] * (1 - [SCTelemetry.derived.shield_level]) * 60")]
        [InlineData("[DataCorePlugin.GameData.SpeedKmh]")]
        [InlineData("")]
        [InlineData(null)]
        public void What_the_player_wrote_is_never_old(string code)
        {
            Assert.False(OldProfiles.IsOldEffect(code));
            Assert.False(OldProfiles.IsOldDashboard(code));
        }

        [Fact]
        public void Without_a_dashboard_nothing_is_old()
        {
            Assert.False(OldProfiles.HasOldDashboard(Path.Combine(Path.GetTempPath(), Path.GetRandomFileName())));
        }

        [Fact]
        public void The_dashboard_of_this_version_is_not_old()
        {
            using (var pack = new System.IO.Compression.ZipArchive(typeof(OldProfilesTests).Assembly.GetManifestResourceStream("dashboard.simhubdash")))
            using (var reader = new StreamReader(pack.Entries.Single(e => e.Name.EndsWith(".djson")).Open()))
                Assert.False(OldProfiles.IsOldDashboard(reader.ReadToEnd()));
        }

        static IEnumerable<string> Codes(string resource)
        {
            using (var stream = typeof(OldProfilesTests).Assembly.GetManifestResourceStream(resource))
            using (var reader = new StreamReader(stream))
                return JObject.Parse(reader.ReadToEnd()).DescendantsAndSelf().OfType<JProperty>()
                    .Where(p => p.Name == "FrontLeftFormula" || p.Name == "ContentFormula")
                    .Select(p => (string)p.Value["Expression"]).Where(code => !string.IsNullOrEmpty(code)).ToArray();
        }

        /// Fails when an effect was changed back to an earlier one without running tools/gen_old_profiles.py.
        [Theory]
        [InlineData("shakeit.siprofile", 18)]
        [InlineData("speakers.siprofile", 18)]
        [InlineData("motors.siprofile", 3)]
        [InlineData("lights.ledsprofile", 6)]
        [InlineData("strip.ledsprofile", 1)]
        [InlineData("matrix.ledsprofile", 6)]
        public void The_profiles_of_this_version_are_not_old(string resource, int effects)
        {
            string[] codes = Codes(resource).ToArray();
            Assert.Equal(effects, codes.Length);
            Assert.DoesNotContain(codes, OldProfiles.IsOldEffect);
        }

        /// The author's choice: one good feedback for each case, the rest off, all at low gain. The ids are those of 0.7.0, so SimHub replaces the old copy.
        [Theory]
        [InlineData("shakeit.siprofile", "03962990-e806-5cd1-9cec-2d56c761a3cb", 20)]
        [InlineData("speakers.siprofile", "04e6f9f3-7b23-59f9-9a40-8cc4cc2dff39", 20)]
        [InlineData("motors.siprofile", "97e0d89e-a4ac-512c-a525-255e92e96044", 40)]
        public void The_best_effects_ship_on_at_low_gain(string resource, string id, double gain)
        {
            string[] best = resource == "motors.siprofile" ? new[] { "G-load", "Quantum charging", "Quantum cooldown" } : new[]
            {
                "Dead", "G-load", "Hull hit", "Landing gear", "Missile warning", "Quantum arrival", "Quantum charging", "Quantum launch", "Shield hit"
            };
            using (var stream = typeof(OldProfilesTests).Assembly.GetManifestResourceStream(resource))
            using (var reader = new StreamReader(stream))
            {
                JObject profile = JObject.Parse(reader.ReadToEnd());
                JToken[] effects = profile["EffectsContainers"].SelectMany(group => group["EffectsContainers"]).ToArray();
                Assert.Equal(best, effects.Where(e => (bool)e["IsEnabled"]).Select(e => ((string)e["Description"]).Split(',')[0]).OrderBy(n => n, System.StringComparer.Ordinal));
                Assert.All(effects, e => Assert.Equal(gain, (double)e["Gain"]));
                Assert.Equal(id, (string)profile["ProfileId"]);
            }
        }
    }
}
