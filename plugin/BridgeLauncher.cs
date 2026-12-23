// Starts SC-Telemetry-Bridge.exe with SimHub, in its tray, and stops it when SimHub closes.
// The bridge is a separate program (bridge/bridge_app.py): this file only finds it, starts it and stops it.
// A bridge the player started by hand is left alone: it is not ours to stop.
// It starts with none of SimHub's handles (ChildProcess.cs), so a bridge that outlives SimHub holds none of its ports.
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace StarCitizenTelemetry
{
    /// Saved with SimHub's plugin settings. No passphrase here: the bridge keeps that in Windows Credential Manager.
    public class BridgeSettings
    {
        /// Start the bridge when SimHub starts, and stop it when SimHub closes.
        public bool StartWithSimHub = true;
        /// Where SC-Telemetry-Bridge.exe is. Empty: look next to SimHub.
        public string Path = "";
    }

    sealed class BridgeLauncher
    {
        public const string ExeName = "SC-Telemetry-Bridge.exe";
        const string ProcessName = "SC-Telemetry-Bridge";
        // The bridge listens for these (bridge_app.py, Signals): quit stops it cleanly, show opens its window.
        const string QuitSignal = @"Local\SCTelemetryForSimHubBridge.Quit";

        readonly BridgeSettings settings;
        ChildProcess started;

        public BridgeLauncher(BridgeSettings settings)
        {
            this.settings = settings;
        }

        /// The bridge program to use: the chosen path, or the one next to SimHub. Null when there is none.
        public string Find()
        {
            if (!string.IsNullOrWhiteSpace(settings.Path) && File.Exists(settings.Path))
                return settings.Path;
            string nextToSimHub = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ExeName);
            return File.Exists(nextToSimHub) ? nextToSimHub : null;
        }

        public static bool Running()
        {
            Process[] all = Process.GetProcessesByName(ProcessName);
            foreach (Process p in all) p.Dispose();
            return all.Length > 0;
        }

        bool StartedByUs()
        {
            // Read once: the page asks 4 times a second while SimHub may be closing it.
            ChildProcess bridge = started;
            try { return bridge != null && !bridge.HasExited; }
            // Already let go of by StopIfOurs.
            catch (ObjectDisposedException) { return false; }
        }

        /// One line for the plugin's page.
        public string Status()
        {
            if (StartedByUs()) return "Running, started by SimHub";
            if (Running()) return "Running, started outside SimHub";
            if (Find() == null) return "Not found: put " + ExeName + " next to SimHub, or choose where it is";
            return settings.StartWithSimHub ? "Not running" : "Not running (starting with SimHub is off)";
        }

        /// Called when SimHub starts the plugin.
        public void StartIfWanted()
        {
            if (settings.StartWithSimHub) Start(true);
        }

        /// Starts the bridge, in its tray when quiet is true. When it already runs, opens its window instead
        /// (a second copy hands over to the first one).
        public string Start(bool quiet)
        {
            string exe = Find();
            if (exe == null) return "The bridge was not found.";
            bool wasRunning = Running();
            if (quiet && wasRunning) return "The bridge already runs.";
            try
            {
                // Not Process.Start: it would hand the bridge SimHub's UDP ports (ChildProcess.cs says why).
                ChildProcess p = ChildProcess.Start(exe, quiet ? "--tray" : "", System.IO.Path.GetDirectoryName(exe));
                // A copy started while one runs only opens that one's window, then exits: not ours to track.
                if (wasRunning) p.Dispose();
                else started = p;
                SimHub.Logging.Current.Info("SC Telemetry: started the bridge, " + exe);
                return null;
            }
            catch (Exception e)
            {
                SimHub.Logging.Current.Warn("SC Telemetry: could not start the bridge: " + e.Message);
                return "Could not start the bridge: " + e.Message;
            }
        }

        /// Called when SimHub closes: stops the bridge only if SimHub started it. Asks it to quit first, so it
        /// removes its tray icon; after three seconds, ends it and its second process.
        public void StopIfOurs()
        {
            if (!StartedByUs()) return;
            try
            {
                EventWaitHandle quit;
                if (EventWaitHandle.TryOpenExisting(QuitSignal, out quit))
                {
                    using (quit) quit.Set();
                    if (started.WaitForExit(3000))
                    {
                        SimHub.Logging.Current.Info("SC Telemetry: the bridge stopped");
                        return;
                    }
                }
                // A one-file .exe runs as two processes: end the whole tree.
                // Full path: a bare name is looked for in SimHub's folder and the current folder before System32.
                string taskkill = System.IO.Path.Combine(Environment.SystemDirectory, "taskkill.exe");
                var kill = new ProcessStartInfo(taskkill, "/PID " + started.Id + " /T /F")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using (Process k = Process.Start(kill)) k.WaitForExit(5000);
                SimHub.Logging.Current.Info("SC Telemetry: the bridge was ended");
            }
            catch (Exception e)
            {
                SimHub.Logging.Current.Warn("SC Telemetry: could not stop the bridge: " + e.Message);
            }
            finally
            {
                started.Dispose();
                started = null;
            }
        }
    }
}
