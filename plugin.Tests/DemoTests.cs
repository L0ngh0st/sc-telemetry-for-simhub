// The demo's frames, without a timer or a socket: every stage reads as a frame, with real property paths only.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using Xunit;

namespace StarCitizenTelemetry.Tests
{
    public class DemoTests
    {
        [Fact]
        public void Every_stage_sends_a_readable_frame_with_known_paths_only()
        {
            var known = new HashSet<string>(Fields.Numbers.Concat(Fields.Strings));
            for (int stage = 0; stage < DemoStages.StageCount; stage++)
            {
                // The start of the stage, its middle and its last frame.
                double length = DemoStages.Length(stage);
                foreach (double u in new[] { 0.0, length / 2, length - 0.05 })
                {
                    var frame = Frame.Read(Encoding.UTF8.GetBytes(DemoStages.At(stage, u, 10.0, -1.0).ToJson(1)));
                    Assert.NotNull(frame);
                    foreach (string path in frame.Keys)
                        Assert.True(known.Contains(path), "stage " + (stage + 1) + " sends " + path + ", which no property has");
                }
            }
        }

        [Fact]
        public void The_cards_name_every_shaker_effect_of_the_profile_and_no_other()
        {
            string json;
            using (var stream = typeof(DemoTests).Assembly.GetManifestResourceStream("shakeit.siprofile"))
            using (var reader = new StreamReader(stream))
                json = reader.ReadToEnd();
            // The groups hold the effects: one level of containers inside another.
            var inProfile = JObject.Parse(json)["EffectsContainers"]
                .Where(group => (string)group["Description"] != "Setup")   // the test of the lowest pitch: no flight plays it
                .SelectMany(group => group["EffectsContainers"])
                .Select(effect => ((string)effect["Description"]).Replace(", centre", ""));   // the shaker's place
            var onCards = Enumerable.Range(0, DemoStages.StageCount).SelectMany(i => DemoStages.Stage(i).ShakerEffects).Distinct();
            Assert.Equal(inProfile.OrderBy(name => name), onCards.OrderBy(name => name));
        }

        [Fact]
        public void A_card_says_the_lights_react_only_where_they_do()
        {
            for (int stage = 0; stage < DemoStages.StageCount; stage++)
            {
                bool lit = false;
                double before = -1.0;
                for (double u = 0.0; u < DemoStages.Length(stage); u += 0.05)
                {
                    var frame = DemoStages.At(stage, u, u, before);
                    lit |= frame.LightsOn || frame.Dead;   // a death lights them through the explosion
                    before = u;
                }
                Assert.True(lit == (DemoStages.Stage(stage).Lights != null), "stage " + (stage + 1));
            }
        }

        [Fact]
        public void A_card_says_the_matrix_reacts_only_where_it_does()
        {
            for (int stage = 0; stage < DemoStages.StageCount; stage++)
            {
                bool lit = false;
                double before = -1.0;
                for (double u = 0.0; u < DemoStages.Length(stage); u += 0.05)
                {
                    var frame = DemoStages.At(stage, u, u, before);
                    lit |= frame.MatrixOn || frame.Hit || frame.HitHull > 0;
                    before = u;
                }
                Assert.True(lit == (DemoStages.Stage(stage).Matrix != null), "stage " + (stage + 1));
            }
        }

        [Fact]
        public void Low_shield_ends_with_the_shield_down_as_the_matrix_reads_it()
        {
            var timeline = new Timeline();
            for (int i = 0; i < 160; i++)
                timeline.Add(Encoding.UTF8.GetBytes(DemoStages.At(7, i * 0.05, i * 0.05, i * 0.05 - 0.05).ToJson(i)), i * 0.05);
            Stretch down = timeline.Finish().Single(t => t.Output == Timeline.Matrix && t.Name == "Shield down").Stretches.Single();
            Assert.InRange(down.From, 3.8, 4.0);
            Assert.InRange(down.To, 7.9, 8.0);
        }

        /// Repeated alone, the stage found the front shield as low as it had left it: the hit came from nowhere, and the light matrix lit all four sides.
        [Fact]
        public void Both_hits_name_their_side_even_when_the_stage_repeats()
        {
            var effects = new Effects();
            double before = -1.0;
            for (int i = 0; i < 3 * 160; i++)
            {
                double now = i * 0.05, u = now % 8.0;
                if (u < before) before = -1.0;
                effects.Update(Frame.Read(Encoding.UTF8.GetBytes(DemoStages.At(5, u, now, before).ToJson(i))), now);
                if (effects.Hit(now) > 0)
                {
                    Assert.Equal(u < 3.6 ? "front" : "left", effects.HitSide);
                    Assert.Equal(u < 3.6, effects.HitHull);
                }
                before = u;
            }
        }

        [Fact]
        public void The_low_air_alarm_plays_on_the_spacewalk_only_amber_then_red()
        {
            int last = DemoStages.StageCount - 1;
            Assert.False(DemoStages.At(last, 7.9, 0, 7.8).LowAir);     // on foot, in good air
            Assert.False(DemoStages.At(last, 10.0, 0, 9.9).LowAir);    // no air outside, plenty in the suit
            var low = DemoStages.At(last, 14.0, 0, 13.9);
            Assert.True(low.LowAir && low.Oxygen >= 25);
            var veryLow = DemoStages.At(last, 15.8, 0, 15.7);
            Assert.True(veryLow.LowAir && veryLow.Oxygen < 25);
            Assert.False(DemoStages.At(last, 16.1, 0, 16.0).LowAir);   // back in the seat, still short of oxygen
        }

        [Fact]
        public void A_hit_is_sent_on_one_frame_only()
        {
            Assert.True(DemoStages.At(5, 0.2, 0, 0.15).Hit);     // the frame that reaches 0.2 s
            Assert.False(DemoStages.At(5, 0.25, 0, 0.2).Hit);     // the next one
            Assert.True(DemoStages.At(5, 3.72, 0, 3.67).Hit);     // the frame that reaches 3.7 s
        }

        [Fact]
        public void High_g_darkens_then_reddens_and_the_lights_are_back_at_its_end()
        {
            var effects = new Effects();
            double most = 0, least = 0, before = -1.0;
            for (double u = 0.0; u < DemoStages.Length(2); u += 0.05)
            {
                effects.Update(Frame.Read(Encoding.UTF8.GetBytes(DemoStages.At(2, u, u, before).ToJson(1))), u);
                most = System.Math.Max(most, effects.GStrain);
                least = System.Math.Min(least, effects.GStrain);
                before = u;
            }
            Assert.InRange(most, 0.99, 1.0);
            Assert.InRange(least, -1.0, -0.99);
            Assert.Equal(0.0, effects.GStrain, 6);
        }

        [Fact]
        public void Out_of_the_ship_walks_floats_and_comes_back_without_a_ship_in_between()
        {
            var effects = new Effects();
            var seen = new List<string>();
            double before = -1.0;
            for (double u = 0.0; u < DemoStages.Length(9); u += 0.05)
            {
                var frame = Frame.Read(Encoding.UTF8.GetBytes(DemoStages.At(9, u, u, before).ToJson(1)));
                effects.Update(frame, u);
                if (seen.Count == 0 || seen[seen.Count - 1] != effects.Stance) seen.Add(effects.Stance);
                Assert.Equal(u >= 16.0, frame.ContainsKey("vehicle.state.name"));
                Assert.False(Frame.Flag(frame, "derived.has_shields") && u < 16.0);
                Assert.Equal(0.0, effects.Explosion(u));   // a ship left behind did not explode
                Assert.Equal(0.0, effects.Hit(u));
                before = u;
            }
            Assert.Equal(new[] { "foot", "eva", "seated" }, seen);
        }

        [Fact]
        public void Ship_destruction_turns_the_hit_warning_on_like_the_bridge()
        {
            Assert.False(DemoStages.At(8, 7.9, 0, 7.85).HitActive);   // the hull is low, nobody shoots yet
            var f = DemoStages.At(8, 9.0, 0, 8.95);
            Assert.Contains("_MAJOR_", f.Annunciator);
            Assert.True(f.HitActive);
        }

        [Fact]
        public void The_whole_demo_explodes_once()
        {
            var effects = new Effects();
            int explosions = 0;
            double now = 0, last = 0;
            for (int stage = 0; stage < DemoStages.StageCount; stage++)
            {
                double before = -1.0;
                for (double u = 0.0; u < DemoStages.Length(stage); u += 0.05, now += 0.05)
                {
                    effects.Update(Frame.Read(Encoding.UTF8.GetBytes(DemoStages.At(stage, u, now, before).ToJson(1))), now);
                    double explosion = effects.Explosion(now);
                    if (explosion > 0 && last == 0) explosions++;
                    last = explosion;
                    before = u;
                }
            }
            Assert.Equal(1, explosions);
        }

        [Fact]
        public void The_G_curve_and_the_warning_panel_are_on_screen_when_the_demo_shows_them()
        {
            var effects = new Effects();
            double now = 0;
            for (int stage = 0; stage < DemoStages.StageCount; stage++)
            {
                double before = -1.0;
                string name = DemoStages.Stage(stage).Name;
                for (double u = 0.0; u < DemoStages.Length(stage); u += 0.05, now += 0.05)
                {
                    effects.Update(Frame.Read(Encoding.UTF8.GetBytes(DemoStages.At(stage, u, now, before).ToJson(1))), now);
                    before = u;
                    // Both are on the flight view only.
                    if (name == "Flight moves" || name == "High G" || (name == "Ship destruction" && u < 8.0))
                        Assert.True(effects.View == "ship", name + " shows " + effects.View + " at " + u + " s");
                }
            }
        }

        [Fact]
        public void The_countermeasures_are_counted_in_charges_not_in_pods()
        {
            var full = Frame.Read(Encoding.UTF8.GetBytes(DemoStages.At(0, 1.0, 0, 0.95).ToJson(1)));
            Assert.Equal(2.0, Frame.Number(full, "weapons.countermeasures.count"));
            Assert.Equal(48.0, Frame.Number(full, "weapons.countermeasures.decoys"));
            Assert.Equal(5.0, Frame.Number(full, "weapons.countermeasures.noise"));
            Assert.Equal(4.0, Frame.Number(full, "weapons.weapons.count"));
            var used = Frame.Read(Encoding.UTF8.GetBytes(DemoStages.At(4, 7.9, 0, 7.85).ToJson(1)));
            Assert.Equal(38.0, Frame.Number(used, "weapons.countermeasures.decoys"));
            Assert.Equal(3.0, Frame.Number(used, "weapons.countermeasures.noise"));
        }

        [Fact]
        public void Ship_destruction_is_a_hull_hit_never_a_shield_hit()
        {
            var effects = new Effects();
            double before = -1.0;
            for (int i = 0; i < DemoStages.Length(8) * 20; i++)
            {
                double u = i / 20.0;
                var frame = DemoStages.At(8, u, u, before);
                effects.Update(Frame.Read(Encoding.UTF8.GetBytes(frame.ToJson(1))), u);
                if (effects.Hit(u) > 0) Assert.True(effects.HitHull, "a shield hit at " + u + " s");
                if (u <= 8.0 || before >= 12.0) Assert.Equal(0.0, frame.HitHull);   // not shot at yet, or nothing left to lose
                Assert.Equal(u <= 8.0 ? "Low hull" : "Destruction", frame.Phase);
                before = u;
            }
        }
    }
}
