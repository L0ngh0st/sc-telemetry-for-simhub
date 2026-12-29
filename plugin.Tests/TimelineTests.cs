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
                return JObject.Parse(reader.ReadToEnd())["EffectsContainers"].SelectMany(group => group["EffectsContainers"])
                    .Select(effect => ((string)effect["Description"]).Split(',')[0]).OrderBy(name => name).ToArray();
        }

        static byte[] Frame(string drive = "IDLE", string gear = "RETRACTED", double g = 1, double speed = 0)
        {
            var frame = new JObject
            {
                ["vehicle"] = new JObject
                {
                    ["state"] = new JObject
                    {
                        ["name"] = "Ship",
                        ["quantum_travel"] = new JObject { ["state"] = "QUANTUM_TRAVEL_STATE_" + drive, ["spool_ratio"] = 0.5 },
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
            Assert.InRange(launch.To, 2.9, 3.1);
            Assert.Equal(10.0, arrival.From, 2);
            Assert.InRange(arrival.To, 11.1, 11.3);
            Stretch light = Of(tracks, Timeline.Lights, "Quantum").Stretches.Single();
            Assert.Equal(2.0, light.From, 2);
            Assert.Equal(10.0, light.To, 2);
        }

        [Fact]
        public void Drifting_has_no_speed_rumble_and_level_flight_no_G()
        {
            var timeline = new Timeline();
            for (int i = 0; i < 40; i++) timeline.Add(Frame(speed: 1), i * 0.05);
            Assert.All(timeline.Finish(), track => Assert.Empty(track.Stretches));
        }

        [Fact]
        public void G_that_hovers_at_the_limit_is_one_play()
        {
            var timeline = new Timeline();
            for (int i = 0; i < 100; i++) timeline.Add(Frame(g: i % 3 == 0 ? 1.9 : 4), i * 0.05);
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

        /// The page finds each effect's switch in SimHub by these names, in the speaker preview too.
        [Theory]
        [InlineData("shakeit.siprofile", Timeline.Shakers, "Description\": \"")]
        [InlineData("speakers.siprofile", Timeline.Shakers, "Description\": \"")]
        [InlineData("motors.siprofile", Timeline.Motors, "Description\": \"")]
        [InlineData("lights.ledsprofile", Timeline.Lights, "Expression\": \"")]
        public void Each_effect_is_found_once_in_its_profile(string resource, string output, string before)
        {
            string text;
            using (var stream = typeof(TimelineTests).Assembly.GetManifestResourceStream(resource))
            using (var reader = new System.IO.StreamReader(stream)) text = reader.ReadToEnd().Replace("\":\"", "\": \"");
            string[] named = text.Split(new[] { before }, System.StringSplitOptions.None).Skip(1).Select(part => part.Split('"', '\\')[0]).ToArray();
            foreach (Track track in new Timeline().Finish().Where(t => t.Output == output))
                Assert.True(named.Count(track.IsNamed) == 1, track.Name + " in " + resource);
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
