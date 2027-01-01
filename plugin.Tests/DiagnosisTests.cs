// The one sentence Live status shows for each thing that can go wrong, and the bridge's report it is worked out from.
using System.Text;
using Xunit;

namespace StarCitizenTelemetry.Tests
{
    public class DiagnosisTests
    {
        static Situation Quiet(BridgeReport report = null, bool gameRuns = false)
        {
            return new Situation { Port = 61710, BridgeRuns = () => true, BridgeFound = () => true, GameRuns = () => gameRuns, Report = report };
        }

        static BridgeReport Waiting(string passphrase = "saved", bool answers = false, bool lost = false, string game = "waiting")
        {
            return new BridgeReport { Passphrase = passphrase, Game = game, Answers = answers, Lost = lost };
        }

        static void Says(string title, Level level, Situation now)
        {
            Diagnosis found = Diagnosis.Of(now);
            Assert.Equal(title, found.Title);
            Assert.Equal(level, found.Level);
            Assert.NotEqual("", found.Advice);
        }

        [Fact]
        public void A_problem_to_act_on_opens_its_section_of_the_tutorial()
        {
            Assert.Equal(Sections.Connect, Diagnosis.Of(Quiet(Waiting("refused", game: "stopped"), true)).Section);
            Situation taken = Quiet(Waiting());
            taken.PortBlocked = true;
            Assert.Equal(Sections.Troubleshooting, Diagnosis.Of(taken).Section);
            Assert.Null(Diagnosis.Of(Quiet(Waiting())).Section);
        }

        [Fact]
        public void The_four_problems_of_issue_8_have_their_own_message()
        {
            Says("Star Citizen is not running", Level.Waits, Quiet(Waiting()));
            Says("The game refused the passphrase", Level.Act, Quiet(Waiting("refused", game: "stopped"), true));
            Situation taken = Quiet(Waiting());
            taken.PortBlocked = true;
            Says("Port 61710 is taken", Level.Act, taken);
            Says("Reconnecting to the game", Level.Waits, Quiet(Waiting("accepted", lost: true), true));
        }

        [Fact]
        public void The_bridge_program_comes_before_the_game()
        {
            Situation now = Quiet();
            Says("The bridge is starting", Level.Waits, now);
            now.BridgeRuns = () => false;
            Says("The bridge is not running", Level.Act, now);
            now.BridgeFound = () => false;
            Says("The bridge is missing", Level.Act, now);
            now.Stopped = true;
            Says("The plugin is stopped", Level.Act, now);
        }

        [Fact]
        public void What_the_bridge_reports_decides_the_rest()
        {
            Says("The bridge needs your passphrase", Level.Act, Quiet(Waiting("none", game: "stopped")));
            Says("The bridge has stopped working", Level.Act, Quiet(Waiting(game: "stopped"), true));
            Says("The game has closed", Level.Waits, Quiet(Waiting("accepted", lost: true)));
            Says("The game does not send telemetry", Level.Act, Quiet(Waiting(), true));
            Says("Waiting for the game's data", Level.Waits, Quiet(Waiting(answers: true), true));
            Says("Connected, no flight data yet", Level.Waits, Quiet(Waiting("accepted", true, game: "connected"), true));
        }

        [Fact]
        public void Arriving_data_wins_over_an_older_report_and_samples_say_so()
        {
            Situation now = Quiet(Waiting("refused"), true);
            now.Connected = true;
            now.PacketsPerSec = 20;
            Says("Everything works", Level.Works, now);
            now.Sample = "demo";
            Says("The demo is running", Level.Waits, now);
            now.Sample = "replay";
            Says("A recorded flight is playing", Level.Waits, now);
        }

        [Fact]
        public void Arriving_data_does_not_hide_that_SimHub_is_set_to_another_game()
        {
            Situation now = Quiet(Waiting("accepted"), true);
            now.GameChosen = false;
            // Nothing arrives yet: what stops the data comes first.
            Says("The game does not send telemetry", Level.Act, now);
            now.Connected = true;
            Says("SimHub is set to another game", Level.Act, now);
            Assert.Contains(GamePacket.GameTitle, Diagnosis.Of(now).Advice);
            now.Sample = "demo";
            Says("The demo is running", Level.Waits, now);
        }

        // As bridge_session.py writes it; test_bridge.py checks the same line.
        const string Line = "SCTELEMETRY-BRIDGE {\"passphrase\": \"accepted\", \"game\": \"waiting\", \"answers\": false, \"lost\": true}";

        [Fact]
        public void A_report_is_read_and_forgotten_after_three_seconds()
        {
            double now = 0;
            var news = new BridgeNews(() => now);
            Assert.Null(news.Latest);
            Assert.True(news.Take(Encoding.ASCII.GetBytes(Line)));
            Assert.Equal("accepted", news.Latest.Passphrase);
            Assert.Equal("waiting", news.Latest.Game);
            Assert.False(news.Latest.Answers);
            Assert.True(news.Latest.Lost);
            now = 3.1;
            Assert.Null(news.Latest);
        }

        [Fact]
        public void Frames_are_left_for_the_feed_and_a_broken_report_is_dropped()
        {
            var news = new BridgeNews(() => 0);
            Assert.False(news.Take(Encoding.ASCII.GetBytes("{\"derived\":{\"hull_ratio\":1.0}}")));
            Assert.False(news.Take(new byte[0]));
            Assert.True(news.Take(Encoding.ASCII.GetBytes("SCTELEMETRY-BRIDGE {\"cut\":")));
            Assert.Null(news.Latest);
        }

        [Fact]
        public void An_older_plugin_cannot_take_a_report_for_a_frame()
        {
            Assert.Null(Frame.Read(Encoding.ASCII.GetBytes(Line)));
        }
    }
}
