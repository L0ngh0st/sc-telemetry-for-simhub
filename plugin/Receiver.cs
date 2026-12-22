// Receives the bridge's telemetry frames on a local UDP port. Frame.cs reads them.
using System;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace StarCitizenTelemetry
{
    /// Listens on 127.0.0.1 only, so nothing outside this computer can reach it. If the port is taken, or the
    /// connection breaks, it tries again every two seconds until it is disposed.
    sealed class Receiver : IDisposable
    {
        static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(2);

        readonly IPEndPoint address;
        readonly Action<byte[]> onPacket;
        readonly CancellationTokenSource cancel = new CancellationTokenSource();
        readonly Task loop;

        /// One line for the user: what the receiver is doing now.
        public volatile string State = "Starting";

        public Receiver(int port, Action<byte[]> onPacket)
        {
            address = new IPEndPoint(IPAddress.Loopback, port);
            this.onPacket = onPacket;
            loop = Task.Run(ListenUntilCancelled);
        }

        async Task ListenUntilCancelled()
        {
            while (!cancel.IsCancellationRequested)
            {
                try
                {
                    using (var client = new UdpClient(address))
                    using (cancel.Token.Register(client.Close))
                    {
                        State = "Listening on UDP port " + address.Port;
                        SimHub.Logging.Current.Info("SC Telemetry: listening on " + address);
                        while (true)
                            onPacket((await client.ReceiveAsync().ConfigureAwait(false)).Buffer);
                    }
                }
                catch (Exception problem)
                {
                    // Closing the client is also how Dispose ends the wait for a packet.
                    if (cancel.IsCancellationRequested) break;
                    State = "UDP port " + address.Port + " is not available, trying again: " + problem.Message;
                }
                await Task.WhenAny(Task.Delay(RetryDelay, cancel.Token)).ConfigureAwait(false);
            }
            State = "Stopped";
        }

        /// Waits for the loop to end, so the port is free again when SimHub restarts the plugin.
        public void Dispose()
        {
            cancel.Cancel();
            loop.Wait(RetryDelay);
        }
    }
}
