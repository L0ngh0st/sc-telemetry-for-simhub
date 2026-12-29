// Recorded flights: what the reader takes from a file, and what the replay sends and when it stops.
// The files are made here, one of them as bridge/recording.py writes it.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Xunit;

namespace StarCitizenTelemetry.Tests
{
    public sealed class ReplayTests : IDisposable
    {
        readonly string path = Path.Combine(Path.GetTempPath(), "sc-replay-" + Guid.NewGuid().ToString("N") + ".jsonl.gz");

        public void Dispose() { File.Delete(path); }

        static string Line(string t, int n) { return "{\"t\":" + t + ",\"frame\":{\"header\":{\"sequence\":\"" + n + "\"}}}\n"; }

        static byte[] Packed(string text)
        {
            var bytes = new MemoryStream();
            using (var gzip = new GZipStream(bytes, CompressionMode.Compress))
            {
                byte[] plain = Encoding.UTF8.GetBytes(text);
                gzip.Write(plain, 0, plain.Length);
            }
            return bytes.ToArray();
        }

        void Write(string text) { File.WriteAllBytes(path, Packed(text)); }

        /// Every frame of the file: when it is due, and its sequence number.
        List<KeyValuePair<double, string>> ReadAll()
        {
            var frames = new List<KeyValuePair<double, string>>();
            using (var recording = new Recording(path))
            {
                double due;
                string frame;
                while (recording.Next(out due, out frame))
                    frames.Add(new KeyValuePair<double, string>(Math.Round(due, 3),
                        Frame.Text(Frame.Read(Encoding.UTF8.GetBytes(frame)), "header.sequence")));
            }
            return frames;
        }

        [Fact]
        public void Frames_come_out_whole_and_at_their_own_time()
        {
            Write(Line("0.045", 1) + Line("0.095", 2) + Line("1", 3));
            var frames = ReadAll();
            Assert.Equal(new[] { "1", "2", "3" }, frames.Select(f => f.Value));
            Assert.Equal(new[] { 0.0, 0.05, 0.955 }, frames.Select(f => f.Key));
        }

        [Fact]
        public void A_frame_is_what_the_bridge_sent_to_the_letter()
        {
            const string frame = "{\"a\":3.4028234663852886e+38,\"b\":[1,2],\"c\":{\"d\":\"}{ \\\"x\\\"\"}}";
            Write("{\"t\":0.0,\"frame\":" + frame + "}\r\n");
            using (var recording = new Recording(path))
            {
                Assert.True(recording.Next(out double due, out string read));
                Assert.Equal(frame, read);
            }
        }

        /// What the page promises: the demo as a flight, whole, at its own pace, for tuning.
        [Fact]
        public void The_sample_flight_is_the_whole_demo_at_its_own_pace()
        {
            var timeline = new Timeline();
            int frames = 0;
            double last = 0;
            using (var recording = new Recording(Recording.Sample))
                while (recording.Next(out double due, out string frame))
                {
                    Assert.Equal(frames * 0.05, due, 3);
                    Assert.NotNull(Frame.Read(Encoding.UTF8.GetBytes(frame)));
                    timeline.Add(Encoding.UTF8.GetBytes(frame), due);
                    frames++;
                    last = due;
                }
            Assert.Equal(DemoStages.SequenceSeconds * 20, frames);
            Assert.Equal(DemoStages.SequenceSeconds - 0.05, last, 3);
            Track[] tracks = timeline.Finish();
            // The ship is lost once: no warning comes back after its explosion.
            double end = tracks.Single(t => t.Name == "Explosion").Stretches.Single().From;
            foreach (Track track in tracks.Where(t => t.Output == Timeline.Matrix && t.Name != "Low air"))
                Assert.All(track.Stretches, s => Assert.True(s.To <= end + 0.06, track.Name + " at " + s.To));
            // Every effect of the five profiles can be tuned on it.
            Assert.Equal(new string[0], tracks.Where(t => t.Stretches.Length == 0).Select(t => t.Output + " " + t.Name));
        }

        [Fact]
        public void The_sample_flight_can_start_anywhere_and_go_back()
        {
            var listener = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
            using (listener)
            using (var replay = new ReplaySender(PortOf(listener), Recording.Sample, () => 0, 100.0))
            {
                Assert.True(SpinWait.SpinUntil(() => replay.Playing, 8000));
                Assert.InRange(replay.Position, 99.4, 100.5);
                replay.PlayFrom(20.0);
                Assert.True(SpinWait.SpinUntil(() => replay.Position < 21, 5000));
                Assert.InRange(replay.Position, 19.4, 20.5);
                Assert.Null(replay.StoppedBecause);
            }
        }

        [Fact]
        public void An_unpacked_file_plays_too()
        {
            File.WriteAllText(path, Line("0", 1) + Line("0.05", 2));
            Assert.Equal(2, ReadAll().Count);
        }

        [Fact]
        public void A_long_pause_is_shortened_and_time_never_goes_back()
        {
            Write(Line("10", 1) + Line("610", 2) + Line("5", 3) + Line("5.05", 4));
            Assert.Equal(new[] { 0.0, Recording.LongestPause, Recording.LongestPause, Recording.LongestPause + 0.05 }, ReadAll().Select(f => f.Key));
        }

        [Fact]
        public void What_is_not_a_frame_is_left_out()
        {
            Write("\nhello\n[1]\n{\"t\":\"x\",\"frame\":{}}\n{\"t\":NaN,\"frame\":{}}\n{\"t\":1}\n{\"t\":1,\"frame\":3}\n{\"t\":1,\"frame\":{\n"
                + new string('x', 200000) + "\n" + Line("1", 7) + "{\"t\":2,\"fra");
            Assert.Equal(new[] { "7" }, ReadAll().Select(f => f.Value));
        }

        [Fact]
        public void A_file_cut_short_plays_up_to_the_cut()
        {
            var random = new Random(1);
            byte[] whole = Packed(string.Concat(Enumerable.Range(1, 2000).Select(n => Line((n * .05).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), random.Next()))));
            File.WriteAllBytes(path, whole.Take(whole.Length / 2).ToArray());
            Assert.InRange(ReadAll().Count, 100, 1999);
        }

        static UdpClient Listener()
        {
            var listener = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
            listener.Client.ReceiveTimeout = 2500;
            return listener;
        }

        static int PortOf(UdpClient listener) { return ((IPEndPoint)listener.Client.LocalEndPoint).Port; }

        static string Receive(UdpClient listener)
        {
            var from = new IPEndPoint(IPAddress.Any, 0);
            try { return Frame.Text(Frame.Read(listener.Receive(ref from)), "header.sequence"); }
            catch (SocketException) { return null; }
        }

        static void WaitForStop(ReplaySender replay)
        {
            for (int i = 0; i < 500 && replay.StoppedBecause == null; i++) Thread.Sleep(10);
        }

        [Fact]
        public void Every_frame_is_sent_once_in_order_then_it_says_it_finished()
        {
            Write(string.Concat(Enumerable.Range(1, 20).Select(n => Line("0." + (n * 3).ToString("00"), n))));
            using (UdpClient listener = Listener())
            using (var replay = new ReplaySender(PortOf(listener), path, () => 0))
            {
                for (int n = 1; n <= 20; n++) Assert.Equal(n.ToString(), Receive(listener));
                WaitForStop(replay);
                Assert.StartsWith("Replay finished", replay.StoppedBecause);
                Assert.Equal(0.57, replay.Length, 2);
                Assert.Equal(replay.Length, replay.Position);
            }
        }

        /// A flight of 'seconds', ten frames each. Frame 57 is due at 5.7 s.
        void WriteFlight(int seconds)
        {
            Write(string.Concat(Enumerable.Range(0, seconds * 10).Select(n => Line(n / 10 + "." + n % 10, n))));
        }

        [Fact]
        public void It_starts_half_a_second_before_the_chosen_moment()
        {
            WriteFlight(20);
            using (UdpClient listener = Listener())
            using (var replay = new ReplaySender(PortOf(listener), path, () => 0, 12.0))
            {
                Assert.Equal("115", Receive(listener));
                Assert.Equal("116", Receive(listener));
                Assert.InRange(replay.Position, 11.4, 11.8);
                Assert.Equal(19.9, replay.Length, 2);
            }
        }

        [Fact]
        public void It_goes_forward_and_back_after_a_silence_and_keeps_its_pace()
        {
            WriteFlight(60);
            using (UdpClient listener = Listener())
            using (var replay = new ReplaySender(PortOf(listener), path, () => 0))
            {
                Assert.Equal("0", Receive(listener));
                foreach (int moment in new[] { 40, 5 })
                {
                    replay.PlayFrom(moment);
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    int first = moment * 10 - 5;
                    string got;
                    // A frame may have been on its way as the moment was chosen.
                    do got = Receive(listener); while (got != null && got != first.ToString());
                    Assert.Equal(first.ToString(), got);
                    Assert.True(watch.Elapsed.TotalSeconds > Effects.SeenGap, "a silence of " + watch.Elapsed.TotalSeconds);
                    watch.Restart();
                    for (int n = 1; n <= 5; n++) Assert.Equal((first + n).ToString(), Receive(listener));
                    Assert.InRange(watch.Elapsed.TotalSeconds, 0.35, 0.9);
                }
                Assert.Null(replay.StoppedBecause);
            }
        }

        [Fact]
        public void A_part_repeats_until_it_is_removed_even_at_the_very_end()
        {
            WriteFlight(3);
            using (UdpClient listener = Listener())
            using (var replay = new ReplaySender(PortOf(listener), path, () => 0, 2.4) { Loop = new Loop(1.9, 99) })
            {
                for (int round = 0; round < 2; round++)
                    for (int n = 19; n <= 29; n++) Assert.Equal(n.ToString(), Receive(listener));
                Assert.Null(replay.StoppedBecause);
                replay.Loop = null;
                WaitForStop(replay);
                Assert.StartsWith("Replay finished", replay.StoppedBecause);
            }
        }

        [Fact]
        public void A_part_in_the_middle_starts_and_ends_where_it_was_set()
        {
            WriteFlight(20);
            using (UdpClient listener = Listener())
            using (var replay = new ReplaySender(PortOf(listener), path, () => 0, 5.5) { Loop = new Loop(5, 6) })
                for (int round = 0; round < 2; round++)
                    for (int n = 50; n <= 60; n++) Assert.Equal(n.ToString(), Receive(listener));
        }

        [Fact]
        public void The_very_end_can_be_chosen_and_the_replay_then_finishes()
        {
            WriteFlight(3);
            using (UdpClient listener = Listener())
            using (var replay = new ReplaySender(PortOf(listener), path, () => 0, 99))
            {
                Assert.Equal("24", Receive(listener));
                WaitForStop(replay);
                Assert.StartsWith("Replay finished", replay.StoppedBecause);
            }
        }

        [Fact]
        public void It_sends_nothing_when_live_data_is_already_there()
        {
            Write(Line("0", 1));
            using (UdpClient listener = Listener())
            using (var replay = new ReplaySender(PortOf(listener), path, () => 20))
            {
                Assert.Null(Receive(listener));
                Assert.StartsWith("Replay stopped: live game data", replay.StoppedBecause);
            }
        }

        [Fact]
        public void It_stops_when_live_data_joins_in()
        {
            Write(string.Concat(Enumerable.Range(0, 99).Select(n => Line("0." + n.ToString("00"), n))));
            int others = 0;
            using (UdpClient listener = Listener())
            using (var replay = new ReplaySender(PortOf(listener), path, () => Volatile.Read(ref others)))
            {
                Assert.Equal("0", Receive(listener));
                Volatile.Write(ref others, 200);
                WaitForStop(replay);
                Assert.StartsWith("Replay stopped: live game data", replay.StoppedBecause);
            }
        }

        [Fact]
        public void A_file_it_cannot_play_is_named_never_thrown()
        {
            File.WriteAllText(path, "not a flight");
            using (var replay = new ReplaySender(1, path, () => 0))
            {
                WaitForStop(replay);
                Assert.StartsWith("This file holds no recorded flight", replay.StoppedBecause);
            }
            using (var replay = new ReplaySender(1, path + ".gone", () => 0))
            {
                WaitForStop(replay);
                Assert.StartsWith("Could not open the flight", replay.StoppedBecause);
            }
        }

        [Fact]
        public void Stopping_does_not_wait_for_a_huge_file_to_be_read()
        {
            // 400 MB of nothing, 400 KB on disk: what a file made to do harm looks like.
            using (var gzip = new GZipStream(File.Create(path), CompressionMode.Compress))
            {
                var block = new byte[1 << 20];
                for (int i = 0; i < 400; i++) gzip.Write(block, 0, block.Length);
            }
            var replay = new ReplaySender(1, path, () => 0);
            Thread.Sleep(100);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            replay.Dispose();
            Assert.True(watch.ElapsedMilliseconds < 1000, watch.ElapsedMilliseconds + " ms");
        }
    }
}
