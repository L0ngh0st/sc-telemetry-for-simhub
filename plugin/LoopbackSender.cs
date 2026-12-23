// Sends a packet to a port on this computer on a fixed timer: the demo to the plugin, the game feed to SimHub.
// Uses nothing from SimHub, so plugin.Tests compiles this file on its own.
using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace StarCitizenTelemetry
{
    /// Asks for the next packet on every tick and sends it to 127.0.0.1. A late tick is skipped, never queued, so two
    /// ticks never run at once; once disposed, nothing more is asked for or sent.
    sealed class LoopbackSender : IDisposable
    {
        readonly UdpClient client = new UdpClient();
        readonly IPEndPoint target;
        readonly Func<byte[]> next;
        readonly object gate = new object();
        readonly Timer timer;
        bool disposed;

        /// 'next' gives the packet for this tick, or null to send nothing.
        public LoopbackSender(int port, int periodMs, Func<byte[]> next)
        {
            target = new IPEndPoint(IPAddress.Loopback, port);
            this.next = next;
            timer = new Timer(_ => Tick(), null, 0, periodMs);
        }

        void Tick()
        {
            if (!Monitor.TryEnter(gate)) return;
            try
            {
                if (disposed) return;
                byte[] packet = next();
                if (packet != null) client.Send(packet, packet.Length, target);
            }
            catch (SocketException)
            {
                // Nobody listens on that port right now: try again on the next tick.
            }
            finally
            {
                Monitor.Exit(gate);
            }
        }

        public void Dispose()
        {
            timer.Dispose();
            lock (gate)
            {
                disposed = true;
                client.Close();
            }
        }
    }
}
