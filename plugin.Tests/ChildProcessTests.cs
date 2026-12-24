using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using Xunit;

namespace StarCitizenTelemetry.Tests
{
    public class ChildProcessTests
    {
        // A program that stays alive about 5 s and touches nothing: ping waits a second between its 6 tries.
        static readonly string Ping = Path.Combine(Environment.SystemDirectory, "PING.EXE");
        const string PingFiveSeconds = "-n 6 127.0.0.1";

        // Binds a UDP port, starts a child while holding it, closes our socket, then binds the same port again.
        // True when the port is free again, so the child holds no copy of our socket.
        static bool PortFreeAfterChildStarts(Func<int> startChild)
        {
            int port, child;
            using (var ours = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0)))
            {
                port = ((IPEndPoint)ours.Client.LocalEndPoint).Port;
                child = startChild();
            }
            try
            {
                using (new UdpClient(new IPEndPoint(IPAddress.Loopback, port))) return true;
            }
            catch (SocketException e) when (e.SocketErrorCode == SocketError.AddressAlreadyInUse)
            {
                return false;
            }
            finally
            {
                // The child would end on its own within 5 s; end it now so no test waits on it.
                try { using (Process p = Process.GetProcessById(child)) p.Kill(); }
                catch (ArgumentException) { }
                catch (InvalidOperationException) { }
                catch (Win32Exception) { }
            }
        }

        [Fact]
        public void Process_Start_hands_our_UDP_port_to_the_child()
        {
            // The bug, kept as a test: without it, the next test could pass only because this machine passes no socket.
            Assert.False(PortFreeAfterChildStarts(() =>
            {
                var info = new ProcessStartInfo(Ping, PingFiveSeconds) { UseShellExecute = false, CreateNoWindow = true };
                using (Process p = Process.Start(info)) return p.Id;
            }));
        }

        [Fact]
        public void ChildProcess_hands_the_child_none_of_our_ports()
        {
            Assert.True(PortFreeAfterChildStarts(() =>
            {
                using (ChildProcess p = ChildProcess.Start(Ping, PingFiveSeconds, null))
                {
                    // Still running: the port was free while the child lived, not because it had already ended.
                    Assert.False(p.HasExited);
                    return p.Id;
                }
            }));
        }

        [Fact]
        public void The_child_runs_in_the_folder_with_the_arguments_and_its_end_is_seen()
        {
            string folder = Path.Combine(Path.GetTempPath(), "ChildProcessTests " + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");
                // cmd writes the folder it runs in to here.txt, in that folder.
                using (ChildProcess p = ChildProcess.Start(cmd, "/c cd > here.txt", folder))
                {
                    Assert.True(p.Id > 0);
                    Assert.True(p.WaitForExit(10000));
                    Assert.True(p.HasExited);
                }
                Assert.Equal(folder, File.ReadAllText(Path.Combine(folder, "here.txt")).Trim());
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [Fact]
        public void A_running_program_is_known_again_only_by_its_number_and_start_time()
        {
            using (ChildProcess first = ChildProcess.Start(Ping, PingFiveSeconds, null))
            {
                try
                {
                    // Another start time: Windows gave the number to another program.
                    Assert.Null(ChildProcess.Open(first.Id, first.StartedAt + 1));
                    // Nothing noted yet.
                    Assert.Null(ChildProcess.Open(0, 0));
                    using (ChildProcess again = ChildProcess.Open(first.Id, first.StartedAt))
                    {
                        Assert.NotNull(again);
                        Assert.False(again.HasExited);
                        using (Process p = Process.GetProcessById(first.Id)) p.Kill();
                        // Its end is seen through the second hold too.
                        Assert.True(again.WaitForExit(10000));
                    }
                    // Ended: not taken over, though 'first' still keeps its number from being reused.
                    Assert.Null(ChildProcess.Open(first.Id, first.StartedAt));
                }
                finally
                {
                    // Only when a check above failed before the kill.
                    if (!first.HasExited) using (Process p = Process.GetProcessById(first.Id)) p.Kill();
                }
            }
        }

        [Fact]
        public void No_folder_runs_the_child_in_ours_as_Process_Start_does()
        {
            // Path.GetDirectoryName gives "" for a bare file name: Windows itself would refuse "".
            string cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");
            foreach (string none in new[] { null, "" })
                using (ChildProcess p = ChildProcess.Start(cmd, "/c exit 0", none))
                    Assert.True(p.WaitForExit(10000));
        }

        [Fact]
        public void A_missing_program_throws_as_Process_Start_does()
        {
            string missing = Path.Combine(Path.GetTempPath(), "no-such-program-" + Guid.NewGuid().ToString("N") + ".exe");
            Assert.Throws<Win32Exception>(() => ChildProcess.Start(missing, "", null));
        }
    }
}
