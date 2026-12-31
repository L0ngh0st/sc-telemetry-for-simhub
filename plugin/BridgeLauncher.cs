// Starts SC-Telemetry-Bridge.exe with SimHub, in its tray, and stops it when SimHub closes.
// The bridge is a separate program (bridge/bridge_app.py): this file only finds it, starts it and stops it.
// A bridge the player started by hand is left alone: it is not ours to stop.
// It starts with none of SimHub's handles (ChildProcess.cs), so a bridge that outlives SimHub holds none of its ports.
// SimHub notes which bridge it started (BridgeMark). After a crash, the next SimHub knows that bridge by the note, takes it
// over, and stops it when it closes.
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using static StarCitizenTelemetry.Words;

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

    /// The last bridge SimHub started, saved at once so that it survives a crash of SimHub.
    /// Never cleared: once that bridge has ended, no program matches its number and start time.
    public class BridgeMark
    {
        /// Its number in Windows.
        public int Id;
        /// When it started (ChildProcess.StartedAt).
        public long StartedAt;
    }

    sealed class BridgeLauncher
    {
        public const string ExeName = "SC-Telemetry-Bridge.exe";
        const string ProcessName = "SC-Telemetry-Bridge";
        // The bridge listens for these (bridge_app.py, Signals): quit stops it cleanly, show opens its window.
        const string QuitSignal = @"Local\SCTelemetryForSimHubBridge.Quit";

        readonly BridgeSettings settings;
        readonly BridgeMark mark;
        readonly Action<BridgeMark> saveMark;
        readonly Func<string> language;
        ChildProcess started;

        /// mark: the bridge noted by the last SimHub. saveMark: saves the note, called when a bridge is started.
        /// language: the code of the language of the page, asked for at each start. The window takes the same.
        public BridgeLauncher(BridgeSettings settings, BridgeMark mark, Action<BridgeMark> saveMark, Func<string> language)
        {
            this.settings = settings;
            this.mark = mark;
            this.saveMark = saveMark;
            this.language = language;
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
            if (StartedByUs()) return T("Running, started by SimHub");
            if (Running()) return T("Running, started outside SimHub");
            if (Find() == null) return T("Not found: put {0} next to SimHub, or choose where it is", ExeName);
            return settings.StartWithSimHub ? T("Not running") : T("Not running (starting with SimHub is off)");
        }

        /// Called when SimHub starts the plugin.
        public void StartIfWanted()
        {
            if (TakeOver()) return;
            if (settings.StartWithSimHub) Start(true);
        }

        /// Takes over the bridge that a crashed SimHub left running, so it stops with this one. True when there was one.
        /// A bridge the player started by hand never matches the note.
        bool TakeOver()
        {
            started = ChildProcess.Open(mark.Id, mark.StartedAt);
            if (started == null) return false;
            SimHub.Logging.Current.Info("SC Telemetry: took over the bridge that the last SimHub left running");
            return true;
        }

        /// Notes the bridge just started. Failing to save only means that no later SimHub can take it over.
        void Note(ChildProcess bridge)
        {
            mark.Id = bridge.Id;
            mark.StartedAt = bridge.StartedAt;
            try { saveMark(mark); }
            catch (Exception e) { SimHub.Logging.Current.Warn("SC Telemetry: could not note the bridge: " + e.Message); }
        }

        /// Starts the bridge, in its tray when quiet is true. When it already runs, opens its window instead
        /// (a second copy hands over to the first one).
        public string Start(bool quiet)
        {
            string exe = Find();
            if (exe == null) return T("The bridge was not found.");
            bool wasRunning = Running();
            if (quiet && wasRunning) return T("The bridge already runs.");
            try
            {
                // Not Process.Start: it would hand the bridge SimHub's UDP ports (ChildProcess.cs says why).
                ChildProcess p = ChildProcess.Start(exe, (quiet ? "--tray " : "") + "--lang " + language(), System.IO.Path.GetDirectoryName(exe));
                // A copy started while one runs only opens that one's window, then exits: not ours to track.
                if (wasRunning) p.Dispose();
                else
                {
                    started?.Dispose();   // an earlier one, ended since
                    started = p;
                    Note(p);
                }
                SimHub.Logging.Current.Info("SC Telemetry: started the bridge, " + exe);
                return null;
            }
            catch (Exception e)
            {
                SimHub.Logging.Current.Warn("SC Telemetry: could not start the bridge: " + e.Message);
                return T("Could not start the bridge: {0}", e.Message);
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
