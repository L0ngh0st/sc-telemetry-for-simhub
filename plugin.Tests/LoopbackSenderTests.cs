using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using Xunit;

namespace StarCitizenTelemetry.Tests
{
    public class LoopbackSenderTests
    {
        // A listener on a free port of this computer, giving up after one second without a packet.
        static UdpClient Listener()
        {
            var listener = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
            listener.Client.ReceiveTimeout = 1000;
            return listener;
        }

        static int PortOf(UdpClient listener) { return ((IPEndPoint)listener.Client.LocalEndPoint).Port; }

        // The next packet, or null when none comes within the timeout.
        static byte[] Receive(UdpClient listener)
        {
            var from = new IPEndPoint(IPAddress.Any, 0);
            try { return listener.Receive(ref from); }
            catch (SocketException) { return null; }
        }

        [Fact]
        public void Each_packet_reaches_the_port()
        {
            using (UdpClient listener = Listener())
            using (new LoopbackSender(PortOf(listener), 10, () => Encoding.UTF8.GetBytes("frame")))
                Assert.Equal("frame", Encoding.UTF8.GetString(Receive(listener)));
        }

        [Fact]
        public void Null_sends_nothing()
        {
            using (UdpClient listener = Listener())
            using (new LoopbackSender(PortOf(listener), 10, () => null))
                Assert.Null(Receive(listener));
        }

        [Fact]
        public void Nothing_is_asked_for_once_disposed()
        {
            int asked = 0;
            using (UdpClient listener = Listener())
            {
                var sender = new LoopbackSender(PortOf(listener), 5, () => { Interlocked.Increment(ref asked); return null; });
                Thread.Sleep(100);
                sender.Dispose();
                int atDispose = Volatile.Read(ref asked);
                Thread.Sleep(100);
                Assert.True(atDispose > 0);
                Assert.Equal(atDispose, Volatile.Read(ref asked));
            }
        }

        [Fact]
        public void A_late_tick_is_skipped_never_run_alongside()
        {
            // Each tick takes 60 ms on a 5 ms timer: without the guard, ticks would pile up side by side.
            int running = 0, most = 0;
            var gate = new object();
            using (UdpClient listener = Listener())
            using (new LoopbackSender(PortOf(listener), 5, () =>
            {
                int now = Interlocked.Increment(ref running);
                lock (gate) most = Math.Max(most, now);
                Thread.Sleep(60);
                Interlocked.Decrement(ref running);
                return null;
            }))
                Thread.Sleep(400);
            Assert.Equal(1, most);
        }

        [Fact]
        public void The_demo_sends_frames_in_order_that_the_plugin_can_read()
        {
            using (UdpClient listener = Listener())
            {
                var sequences = new List<string>();
                using (new DemoSender(PortOf(listener), -1, () => 20))
                    for (int i = 0; i < 5; i++)
                    {
                        byte[] packet = Receive(listener);
                        Assert.NotNull(packet);
                        sequences.Add(Frame.Text(Frame.Read(packet), "header.sequence"));
                    }
                Assert.Equal(new[] { "1", "2", "3", "4", "5" }, sequences);
            }
        }

        [Fact]
        public void The_demo_sends_nothing_once_live_game_data_arrives()
        {
            using (UdpClient listener = Listener())
            using (var demo = new DemoSender(PortOf(listener), -1, () => 40))
            {
                Assert.Null(Receive(listener));
                Assert.StartsWith("Demo stopped: live game data", demo.StoppedBecause);
            }
        }

        [Theory]
        [InlineData(20, 0, null)]                   // the demo alone, just started
        [InlineData(30, 9.9, null)]                 // at the limit, not above it
        [InlineData(31, 0, "Demo stopped: live")]   // the game's data on the port too
        [InlineData(20, 10, "Demo stopped after")]  // forgotten for ten minutes
        public void The_demo_stops_by_itself_for_live_data_or_after_ten_minutes(double framesPerSec, double minutes, string start)
        {
            string why = DemoSender.StopReason(framesPerSec, minutes);
            if (start == null) Assert.Null(why);
            else Assert.StartsWith(start, why);
        }
    }
}
