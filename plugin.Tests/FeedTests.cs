// The feed's rules, with a clock chosen by the test: what counts as a connection, and what each value reads
// once the frames stop. These pin fixes players asked for, so a cleanup cannot undo them in silence.
using System.Linq;
using System.Text;
using Xunit;

namespace StarCitizenTelemetry.Tests
{
    public class FeedTests
    {
        double now;
        readonly Feed feed;

        public FeedTests()
        {
            feed = new Feed(() => now);
        }

        void Send(string json)
        {
            feed.Accept(Encoding.UTF8.GetBytes(json));
        }

        // A ship under fire, as the bridge sends it: warnings on, quantum drive travelling, force feedback running.
        const string UnderFire = "{\"vehicle\":{\"state\":{\"health\":0.5,\"name\":\"DEMO\","
            + "\"annunciators\":{\"hit\":\"ANNUNCIATOR_STATE_MAJOR_ON\"},"
            + "\"quantum_travel\":{\"state\":\"QUANTUM_TRAVEL_STATE_TRAVELING\",\"spool_ratio\":1.0,"
            + "\"destination\":{\"display_name\":\"Hurston\"}}}},"
            + "\"force_feedback\":{\"gunfire\":0.6},"
            + "\"derived\":{\"hull_ratio\":0.5,\"shield_level\":0.25,\"hit_hull\":true,\"missile_warning_active\":true}}";

        [Fact]
        public void Unreadable_packets_are_not_a_connection()
        {
            Send("not a frame");
            Send("{\"cut\":");
            Assert.False(feed.Connected);
            Assert.Equal(2, feed.PacketsTotal);
            Assert.Equal(2, feed.ParseErrors);

            Send("{\"derived\":{\"hull_ratio\":1.0}}");
            Assert.True(feed.Connected);
            Assert.Equal(2, feed.ParseErrors);
        }

        [Fact]
        public void A_feed_has_no_frame_until_a_readable_one_arrives()
        {
            Assert.False(feed.HasFrame);
            Send("not a frame");
            Assert.False(feed.HasFrame);
            Send(UnderFire);
            now = 5;
            Assert.True(feed.HasFrame);    // still true once the frames stop: the levels keep their last value
        }

        [Fact]
        public void Garbage_after_the_game_stops_does_not_keep_the_connection()
        {
            Send(UnderFire);
            now = 0.4;
            Send("garbage");
            now = 0.6;
            Send("garbage");
            Assert.False(feed.Connected);
            Assert.Equal(0.0, feed.Number("derived.missile_warning_active"));
        }

        [Fact]
        public void The_connection_drops_half_a_second_after_the_last_frame()
        {
            Send(UnderFire);
            now = 0.45;
            Assert.True(feed.Connected);
            now = 0.55;
            Assert.False(feed.Connected);
        }

        [Fact]
        public void Warnings_hits_feedback_and_quantum_travel_switch_off_when_the_feed_stops()
        {
            Send(UnderFire);
            Assert.Equal("ANNUNCIATOR_STATE_MAJOR_ON", feed.Text("vehicle.state.annunciators.hit"));
            Assert.Equal("QUANTUM_TRAVEL_STATE_TRAVELING", feed.Text("vehicle.state.quantum_travel.state"));
            Assert.Equal(0.6, feed.Number("force_feedback.gunfire"));
            Assert.Equal(1.0, feed.Number("derived.hit_hull"));

            now = 1.0;
            Assert.Equal("ANNUNCIATOR_STATE_OFF", feed.Text("vehicle.state.annunciators.hit"));
            Assert.Equal("QUANTUM_TRAVEL_STATE_OFF", feed.Text("vehicle.state.quantum_travel.state"));
            Assert.Equal("", feed.Text("vehicle.state.quantum_travel.destination.display_name"));
            Assert.Equal(0.0, feed.Number("vehicle.state.quantum_travel.spool_ratio"));
            Assert.Equal(0.0, feed.Number("force_feedback.gunfire"));
            Assert.Equal(0.0, feed.Number("derived.hit_hull"));
            Assert.Equal(0.0, feed.Number("derived.missile_warning_active"));
        }

        [Fact]
        public void Levels_keep_their_last_value_when_the_feed_stops()
        {
            Send(UnderFire);
            now = 1.0;
            Assert.Equal(0.5, feed.Number("vehicle.state.health"));
            Assert.Equal(0.5, feed.Number("derived.hull_ratio"));
            Assert.Equal(0.25, feed.Number("derived.shield_level"));
            Assert.Equal("DEMO", feed.Text("vehicle.state.name"));
        }

        [Fact]
        public void Numbers_that_are_not_finite_read_0_and_yes_no_reads_1_or_0()
        {
            Send("{\"a\":NaN,\"b\":Infinity,\"c\":\"-Infinity\",\"d\":\"NaN\",\"e\":\"1234567890123\",\"f\":true,\"g\":false,\"h\":\"text\"}");
            Assert.Equal(0.0, feed.Number("a"));
            Assert.Equal(0.0, feed.Number("b"));
            Assert.Equal(0.0, feed.Number("c"));
            Assert.Equal(0.0, feed.Number("d"));
            Assert.Equal(1234567890123.0, feed.Number("e"));   // int64 values arrive as text
            Assert.Equal(1.0, feed.Number("f"));
            Assert.Equal(0.0, feed.Number("g"));
            Assert.Equal(0.0, feed.Number("h"));
        }

        [Fact]
        public void A_value_the_game_did_not_send_reads_0_or_empty()
        {
            Send("{\"derived\":{\"hull_ratio\":1.0}}");
            Assert.Equal(0.0, feed.Number("vehicle.state.health"));
            Assert.Equal("", feed.Text("vehicle.state.name"));
            Assert.Equal("", feed.Text("derived.hull_ratio"));   // a number is not a text
        }

        [Fact]
        public void A_one_frame_hit_outlasts_its_frame()
        {
            Send("{\"derived\":{\"hit_hull\":true}}");
            now = 0.05;
            Send("{\"derived\":{\"hit_hull\":false}}");
            now = 0.6;
            Assert.InRange(feed.Hit, 0.49, 0.51);   // halfway through its 1.2 s
            Assert.True(feed.HitHull);
        }

        [Fact]
        public void The_stance_is_unknown_once_the_feed_stops()
        {
            Send("{\"actor\":{\"state\":{\"locomotion\":\"ACTOR_LOCOMOTION_STATE_ON_FOOT\"}}}");
            Assert.Equal("foot", feed.Stance);
            now = 1.0;
            Assert.Equal("", feed.Stance);
        }

        [Fact]
        public void Every_line_of_the_feed_stop_rule_still_names_a_property()
        {
            // A path renamed in the game's schema would otherwise keep its last value in silence.
            var all = Fields.Numbers.Concat(Fields.Strings).ToList();
            foreach (string[] line in Feed.WhenLost)
                Assert.True(all.Any(path => Feed.Covers(line[0], path)), line[0] + " names no property");
        }

        [Fact]
        public void Packets_per_second_counts_the_last_second_only()
        {
            for (int i = 0; i < 20; i++)
            {
                now = i * 0.05;
                Send("{}");
            }
            Assert.Equal(20.0, feed.PacketsPerSec);
            now = 1.52;
            Assert.Equal(9.0, feed.PacketsPerSec);   // the packets of 0.55 s to 0.95 s
        }
    }
}
