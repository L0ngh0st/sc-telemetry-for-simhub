// What a recorded flight plays, and when: the effects are those of the profiles, and their times are the flight's.
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using Xunit;

namespace StarCitizenTelemetry.Tests
{
    public sealed class TimelineTests
    {
        static string[] InProfile(string resource)
        {
            using (var stream = typeof(TimelineTests).Assembly.GetManifestResourceStream(resource))
            using (var reader = new StreamReader(stream))
                return JObject.Parse(reader.ReadToEnd())["EffectsContainers"]
                    .Where(group => (string)group["Description"] != "Setup")   // the test of the lowest pitch: no flight plays it
                    .SelectMany(group => group["EffectsContainers"])
                    .Select(effect => ((string)effect["Description"]).Split(',')[0]).OrderBy(name => name).ToArray();
        }

        static byte[] Frame(string drive = "IDLE", string gear = "RETRACTED", double g = 1, double speed = 0, double spool = 0.5)
        {
            var frame = new JObject
            {
                ["vehicle"] = new JObject
                {
                    ["state"] = new JObject
                    {
                        ["name"] = "Ship",
                        ["quantum_travel"] = new JObject { ["state"] = "QUANTUM_TRAVEL_STATE_" + drive, ["spool_ratio"] = spool },
                        ["flight"] = new JObject
                        {
                            ["state"] = new JObject { ["gear"] = "VEHICLE_COMPONENT_DEPLOYMENT_STATE_" + gear },
                            ["instruments"] = new JObject { ["speed"] = speed, ["g_meter"] = new JObject { ["current"] = g } }
                        }
                    }
                }
            };
            return Encoding.UTF8.GetBytes(frame.ToString());
        }

        static Track Of(Track[] tracks, string output, string name) { return tracks.Single(t => t.Output == output && t.Name == name); }

        [Fact]
        public void It_knows_every_shaker_and_motor_effect_and_no_other()
        {
            Track[] tracks = new Timeline().Finish();
            Assert.Equal(InProfile("shakeit.siprofile"), tracks.Where(t => t.Output == Timeline.Shakers).Select(t => t.Name).OrderBy(n => n));
            Assert.Equal(InProfile("motors.siprofile"), tracks.Where(t => t.Output == Timeline.Motors).Select(t => t.Name).OrderBy(n => n));
        }

        [Fact]
        public void A_jump_plays_at_its_launch_and_at_its_arrival()
        {
            var timeline = new Timeline();
            for (int i = 0; i <= 400; i++)
                timeline.Add(Frame(i < 40 ? "IDLE" : i < 200 ? "TRAVELING" : "IDLE"), i * 0.05);
            Track[] tracks = timeline.Finish();
            Stretch launch = Of(tracks, Timeline.Shakers, "Quantum launch").Stretches.Single(), arrival = Of(tracks, Timeline.Shakers, "Quantum arrival").Stretches.Single();
            Assert.Equal(2.0, launch.From, 2);
            Assert.InRange(launch.To, 2.65, 2.8);
            Stretch cruise = Of(tracks, Timeline.Shakers, "Quantum cruise").Stretches.Single();   // between the two, whatever the speed
            Assert.InRange(cruise.From, 2.95, 3.1);
            Assert.Equal(10.0, cruise.To, 1);
            Assert.Equal(10.0, arrival.From, 2);
            Assert.InRange(arrival.To, 10.9, 11.1);
            Stretch light = Of(tracks, Timeline.Lights, "Quantum").Stretches.Single();
            Assert.Equal(2.0, light.From, 2);
            Assert.Equal(10.0, light.To, 2);
        }

        /// As the game does it: ready for a moment after the travel, then the spool fills from 0 to 1 while the drive cools down.
        [Fact]
        public void The_cooldown_plays_from_its_start_until_the_drive_is_ready()
        {
            var timeline = new Timeline();
            for (int i = 0; i <= 400; i++)
            {
                double at = i * 0.05;
                timeline.Add(at < 5 ? Frame("TRAVELING", spool: 1) : at < 5.3 ? Frame("IDLE", spool: 1)
                    : at < 15.3 ? Frame("COOLDOWN", spool: System.Math.Min(1, (at - 5.3) / 9)) : Frame("IDLE", spool: 1), at);
            }
            Track[] tracks = timeline.Finish();
            Stretch motor = Of(tracks, Timeline.Motors, "Quantum cooldown").Stretches.Single();
            Assert.InRange(motor.From, 5.29, 5.36);
            Assert.InRange(motor.To, 15.29, 15.36);
            Assert.InRange(Of(tracks, Timeline.Lights, "Quantum").Stretches.Last().To, 13.9, 14.2);
        }

        static byte[] Hurt(double hull, double shield, bool onHull, bool hit)
        {
            var frame = JObject.Parse(Encoding.UTF8.GetString(Frame()));
            frame["derived"] = new JObject { ["hull_ratio"] = hull, ["hull_low"] = hull < 0.4, ["shield_level"] = shield, ["has_shields"] = true, ["hit_shield"] = hit, ["hit_hull"] = hit && onHull };
            return Encoding.UTF8.GetBytes(frame.ToString());
        }

        [Fact]
        public void The_matrix_tells_a_hit_on_the_hull_from_one_on_the_shield()
        {
            foreach (bool onHull in new[] { true, false })
            {
                var timeline = new Timeline();
                for (int i = 0; i < 100; i++) timeline.Add(Hurt(1, 0.8, onHull, i == 40), i * 0.05);
                Track[] tracks = timeline.Finish();
                Stretch play = Of(tracks, Timeline.Matrix, onHull ? "Hit on the hull" : "Hit on the shield").Stretches.Single();
                Assert.InRange(play.To - play.From, 1.0, 1.3);
                Assert.Empty(Of(tracks, Timeline.Matrix, onHull ? "Hit on the shield" : "Hit on the hull").Stretches);
            }
        }

        /// The ship switches its shields off for the travel: that is no damage, and it shook for the whole jump.
        [Theory]
        [InlineData("VEHICLE_MASTER_MODE_NAVIGATION", 0)]
        [InlineData("VEHICLE_MASTER_MODE_SCM", 1)]
        public void Shield_drop_is_silent_in_navigation_mode(string mode, int stretches)
        {
            var frame = JObject.Parse(Encoding.UTF8.GetString(Hurt(1, 0, false, false)));
            frame["vehicle"]["state"]["master_mode"] = new JObject { ["mode"] = mode };
            byte[] sent = Encoding.UTF8.GetBytes(frame.ToString());
            var timeline = new Timeline();
            for (int i = 0; i < 100; i++) timeline.Add(sent, i * 0.05);
            Track drop = Of(timeline.Finish(), Timeline.Shakers, "Shield drop");
            Assert.Equal(stretches, drop.Stretches.Length);
            // Silent at 0 %: the page must not say that the limit was never reached.
            Assert.False(drop.StaysInLimits);
        }

        [Fact]
        public void The_matrix_warns_of_a_low_hull_and_of_a_shield_that_is_gone()
        {
            var timeline = new Timeline();
            for (int i = 0; i < 40; i++) timeline.Add(Hurt(i < 20 ? 0.5 : 0.3, i < 10 ? 0.1 : 0, false, false), i * 0.05);
            Track[] tracks = timeline.Finish();
            Assert.Equal(1.0, Of(tracks, Timeline.Matrix, "Hull low").Stretches.Single().From, 2);
            Assert.Equal(0.5, Of(tracks, Timeline.Matrix, "Shield down").Stretches.Single().From, 2);
        }

        /// Recorded on 2026-12-29: the shields read 0 for the whole jump, and nothing is wrong.
        [Fact]
        public void The_matrix_does_not_warn_of_shields_that_navigation_mode_switches_off()
        {
            var frame = JObject.Parse(Encoding.UTF8.GetString(Hurt(1, 0, false, false)));
            frame["vehicle"]["state"]["master_mode"] = new JObject { ["mode"] = "VEHICLE_MASTER_MODE_NAVIGATION" };
            var timeline = new Timeline();
            for (int i = 0; i < 40; i++) timeline.Add(Encoding.UTF8.GetBytes(frame.ToString()), i * 0.05);
            Assert.Empty(Of(timeline.Finish(), Timeline.Matrix, "Shield down").Stretches);
        }

        [Fact]
        public void The_strip_shows_the_G_force_in_level_flight_too()
        {
            var timeline = new Timeline();
            for (int i = 0; i < 40; i++) timeline.Add(Frame(), i * 0.05);
            Assert.Single(Of(timeline.Finish(), Timeline.Strip, "G-force gauge").Stretches);
        }

        [Fact]
        public void Drifting_has_no_speed_rumble_and_level_flight_no_G()
        {
            var timeline = new Timeline();
            for (int i = 0; i < 40; i++) timeline.Add(Frame(speed: 1), i * 0.05);
            // The strip is a gauge: it always shows the G of the moment.
            Assert.All(timeline.Finish().Where(track => track.Output != Timeline.Strip), track => Assert.Empty(track.Stretches));
        }

        [Fact]
        public void G_that_hovers_at_the_limit_is_one_play()
        {
            var timeline = new Timeline();
            for (int i = 0; i < 100; i++) timeline.Add(Frame(g: i % 3 == 0 ? 1.4 : 4), i * 0.05);
            Assert.Single(Of(timeline.Finish(), Timeline.Shakers, "G-load").Stretches);
        }

        [Fact]
        public void An_effect_stops_when_the_frames_do()
        {
            var timeline = new Timeline();
            timeline.Add(Frame(speed: 200), 0);
            timeline.Add(Frame(speed: 200), 3);
            Stretch[] stretches = Of(timeline.Finish(), Timeline.Shakers, "Speed rumble").Stretches;
            Assert.Equal(new[] { 0.0, 3.0 }, stretches.Select(s => s.From));
            Assert.Equal(new[] { 0.5, 3.0 }, stretches.Select(s => s.To));
        }

        [Fact]
        public void Each_effect_says_when_it_plays_and_what_sets_it_off()
        {
            Assert.All(new Timeline().Finish(), track =>
            {
                Assert.NotEmpty(track.When);
                Assert.NotEmpty(track.Value);
                Assert.False(track.Curve.Sent);
            });
        }

        [Fact]
        public void A_value_the_game_leaves_out_is_not_one_that_stays_at_zero()
        {
            var timeline = new Timeline();
            for (int i = 0; i < 40; i++) timeline.Add(Frame(speed: 0), i * 0.05);
            Track[] tracks = timeline.Finish();
            Assert.False(Of(tracks, Timeline.Shakers, "Gunfire").Curve.Sent);
            Curve speed = Of(tracks, Timeline.Shakers, "Speed rumble").Curve;
            Assert.True(speed.Sent);
            Assert.Equal(0.0, speed.Highest);
            Assert.True(Of(tracks, Timeline.Shakers, "Speed rumble").StaysInLimits);
        }

        /// The limit on the page is where the bar starts: a little under it, nothing; a little over it, a play.
        [Theory]
        [InlineData("Speed rumble")]
        [InlineData("G-load")]
        public void The_limit_shown_is_the_one_that_counts(string name)
        {
            foreach (bool above in new[] { true, false })
                foreach (double past in new[] { 0.05, -0.05 })
                {
                    double? limit = above ? Of(new Timeline().Finish(), Timeline.Shakers, name).Above : Of(new Timeline().Finish(), Timeline.Shakers, name).Below;
                    if (limit == null) continue;
                    double value = limit.Value + (above ? past : -past);
                    var timeline = new Timeline();
                    for (int i = 0; i < 20; i++) timeline.Add(name == "G-load" ? Frame(g: value) : Frame(speed: value), i * 0.05);
                    Assert.Equal(past > 0 ? 1 : 0, Of(timeline.Finish(), Timeline.Shakers, name).Stretches.Length);
                }
        }

        [Fact]
        public void A_curve_keeps_every_spike_however_long_the_flight()
        {
            var curve = new Curve();
            for (int i = 0; i < 72000; i++) curve.Add(i * 0.05, i == 50001 ? 9 : 1);
            Assert.True(curve.Count <= 1000);
            Assert.Equal(9.0, curve.Highest);
            Assert.True(curve.At(50001 * 0.05, out double low, out double high));
            Assert.Equal(1.0, low);
            Assert.Equal(9.0, high);
            Assert.True(curve.At(100, out low, out high));
            Assert.Equal(1.0, high);
        }

        [Fact]
        public void A_curve_has_no_value_where_nothing_came()
        {
            var curve = new Curve();
            curve.Add(0, 5);
            curve.Add(10, 7);
            Assert.True(curve.At(0.4, out double low, out double high));
            Assert.False(curve.At(5, out low, out high));
            Assert.True(curve.At(10, out low, out high));
            Assert.Equal(7.0, high);
        }

        /// The page finds each effect's switch in SimHub by these names, in the speaker preview too.
        [Theory]
        [InlineData("shakeit.siprofile", Timeline.Shakers, "Description\": \"")]
        [InlineData("speakers.siprofile", Timeline.Shakers, "Description\": \"")]
        [InlineData("motors.siprofile", Timeline.Motors, "Description\": \"")]
        [InlineData("lights.ledsprofile", Timeline.Lights, "Expression\": \"")]
        [InlineData("strip.ledsprofile", Timeline.Strip, "Expression\": \"")]
        [InlineData("matrix.ledsprofile", Timeline.Matrix, "Expression\": \"")]
        public void Each_effect_is_found_once_in_its_profile(string resource, string output, string before)
        {
            string text;
            using (var stream = typeof(TimelineTests).Assembly.GetManifestResourceStream(resource))
            using (var reader = new System.IO.StreamReader(stream)) text = reader.ReadToEnd().Replace("\":\"", "\": \"");
            string[] named = text.Split(new[] { before }, System.StringSplitOptions.None).Skip(1).Select(part => part.Split('"', '\\')[0]).ToArray();
            foreach (Track track in new Timeline().Finish().Where(t => t.Output == output))
                Assert.True(named.Count(track.IsNamed) == 1, track.Name + " in " + resource);
            // And no effect of a light, a strip or a matrix is missing from the page.
            if (output != Timeline.Shakers && output != Timeline.Motors) Assert.Equal(named.Length, new Timeline().Finish().Count(t => t.Output == output));
        }

        [Fact]
        public void A_short_kick_is_found_even_between_two_looks()
        {
            var track = new Track { Stretches = new[] { new Stretch { From = 5.0, To = 5.2 } } };
            Assert.True(track.Plays(4.9, 5.4));
            Assert.True(track.Plays(5.1, 5.1));
            Assert.False(track.Plays(5.3, 5.8));
        }
    }
}
