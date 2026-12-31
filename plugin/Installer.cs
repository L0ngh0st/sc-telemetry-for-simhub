// Puts our ready-made profiles into SimHub, from the files built into the plugin: the buttons on Start here (InstallRow.cs).
// Only on a click, and only through SimHub's own functions, never by writing in its files. Nothing is downloaded.
// These are SimHub's own classes, not a promise to plugins: another SimHub version may move them. Then Read says Unknown, the page
// shows no button, and the player imports the file by hand, as the tutorial shows.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Newtonsoft.Json;
using SimHub.Plugins;
using SimHub.Plugins.DataPlugins.RGBDriver;
using SimHub.Plugins.DataPlugins.ShakeItV3;
using SimHub.Plugins.OutputPlugins.GraphicalDash;
using SimHub.Plugins.ProfilesCommon;
using SimHub.Plugins.SimuLight;

namespace StarCitizenTelemetry
{
    /// The profiles that have a button. The light strip and the light matrix have none: they can hang on many devices, each with settings of its own.
    enum Ready { Hud, Lights, Shakers, Speakers, Motors }

    static class Installer
    {
        public enum State { Unknown, Missing, Old, Installed }

        static string FileOf(Ready what)
        {
            switch (what)
            {
                case Ready.Hud: return "dashboard.simhubdash";
                case Ready.Lights: return "lights.ledsprofile";
                case Ready.Shakers: return "shakeit.siprofile";
                case Ready.Speakers: return "speakers.siprofile";
                default: return "motors.siprofile";
            }
        }

        /// What SimHub has of one profile. Unknown also when there is nowhere to put it, such as lights that are not set up.
        public static State Read(PluginManager pm, Ready what)
        {
            if (pm == null) return State.Unknown;
            // A class or a property that this SimHub does not have throws as the method that names it starts: here, not in the page.
            try
            {
                switch (what)
                {
                    case Ready.Hud: return ReadHud();
                    case Ready.Lights: return ReadLights(pm);
                    case Ready.Motors: return ReadMotors(pm);
                    default: return ReadShakers(pm, FileOf(what));
                }
            }
            catch (Exception) { return State.Unknown; }
        }

        /// Installs one profile (not the HUD), or puts the new one in place of an older one. The earlier copy stays in SimHub under another
        /// name. Gives that name, or null when there was none. Throws when SimHub refuses.
        public static string Install(PluginManager pm, Ready what)
        {
            switch (what)
            {
                case Ready.Lights: return PutLights(pm);
                case Ready.Motors: return PutMotors(pm);
                default: return PutShakers(pm, FileOf(what));
            }
        }

        static State ReadHud()
        {
            string folder = AppDomain.CurrentDomain.BaseDirectory;
            if (OldProfiles.HasOldDashboard(folder)) return State.Old;
            return OldProfiles.HasDashboard(folder) ? State.Installed : State.Missing;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static State ReadShakers(PluginManager pm, string file) { return StateOf(pm.GetPlugin<ShakeITBSV3Plugin>()?.Settings, file, Switches.IsOld); }
        [MethodImpl(MethodImplOptions.NoInlining)]
        static string PutShakers(PluginManager pm, string file) { return Put(pm, pm.GetPlugin<ShakeITBSV3Plugin>().Settings, file); }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static State ReadMotors(PluginManager pm) { return StateOf(pm.GetPlugin<ShakeITMotorsV3Plugin>()?.Settings, FileOf(Ready.Motors), Switches.IsOld); }
        [MethodImpl(MethodImplOptions.NoInlining)]
        static string PutMotors(PluginManager pm) { return Put(pm, pm.GetPlugin<ShakeITMotorsV3Plugin>().Settings, FileOf(Ready.Motors)); }

        /// The two kinds of ambient lights, each with profiles of its own (see Switches.ReadLights): only those that are set up.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static IEnumerable<RGBLedsDriver> Lights(PluginManager pm)
        {
            var settings = pm.GetPlugin<SimuLightPlugin>()?.Settings;
            var drivers = new List<RGBLedsDriver>();
            if (settings != null && settings.BluetoothSettings.IsEnabled) drivers.Add(settings.BluetoothSettings.EffectsDriver);
            if (settings != null && settings.OutputSettings.IsEnabled) drivers.Add(settings.OutputSettings.EffectsDriver);
            return drivers.Where(driver => driver?.Settings != null);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static State LightState(RGBLedsDriver driver) { return StateOf(driver.Settings, FileOf(Ready.Lights), Switches.IsOld); }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static State ReadLights(PluginManager pm)
        {
            State[] states = Lights(pm).Select(LightState).ToArray();
            if (states.Contains(State.Old)) return State.Old;
            if (states.Contains(State.Missing)) return State.Missing;
            return states.Length == 0 ? State.Unknown : State.Installed;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static string PutLights(PluginManager pm)
        {
            string kept = null;
            foreach (RGBLedsDriver driver in Lights(pm).Where(one => LightState(one) != State.Installed).ToArray())
                kept = Put(pm, driver.Settings, FileOf(Ready.Lights)) ?? kept;
            return kept;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static State StateOf<TProfile>(IProfileSettings<TProfile> settings, string file, Func<TProfile, bool> isOld) where TProfile : class, IProfile
        {
            if (settings == null) return State.Unknown;
            TProfile mine = settings.FindProfile(ProfileFile.Id(file), false);
            return mine == null ? State.Missing : isOld(mine) ? State.Old : State.Installed;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static string Put<TProfile>(PluginManager pm, IProfileSettings<TProfile> settings, string file) where TProfile : class, IProfile
        {
            // Read first: when the file does not load, nothing in SimHub has changed.
            var fresh = JsonConvert.DeserializeObject<TProfile>(ProfileFile.Text(file));
            if (fresh == null) throw new InvalidDataException(file);
            Guid id = fresh.ProfileId;
            TProfile earlier = settings.FindProfile(id, false);
            string name = earlier?.Name, kept = null;
            bool loaded = earlier != null && ReferenceEquals(settings.CurrentProfile, earlier);
            if (earlier != null)
            {
                // Its own id, or SimHub would hold two profiles with the same one.
                kept = ProfileFile.KeptName(name, settings.Profiles.Select(profile => profile.Name));
                earlier.ProfileId = Guid.NewGuid();
                earlier.Name = kept;
            }
            try
            {
                // SimHub loads the profile used last for a game: the new one takes the place of the earlier one, not of a third.
                fresh.LastLoaded = earlier == null ? DateTime.Now : earlier.LastLoaded.AddSeconds(1);
                settings.AddProfile(fresh, false);
                TProfile added = settings.FindProfile(id, false);
                if (added == null) throw new InvalidOperationException("SimHub did not take " + file);
                // With another game chosen, loading ours would change the profile of that game.
                if (loaded || (earlier == null && GameDefinition.IsSelected(pm.GameName))) settings.CurrentProfile = added;
            }
            catch (Exception)
            {
                if (earlier != null && settings.FindProfile(id, false) == null) { earlier.ProfileId = id; earlier.Name = name; }
                throw;
            }
            settings.RefreshSortedProfiles();
            return kept;
        }

        /// SimHub's own import window, with our file in it: SimHub asks what to do with an earlier copy.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static void InstallHud(PluginManager pm, System.Windows.Window owner)
        {
            string folder = Path.Combine(Path.GetTempPath(), "SC-Telemetry-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                string file = Path.Combine(folder, "SC-Telemetry-dashboard.simhubdash");
                using (Stream from = ProfileFile.Open(FileOf(Ready.Hud)))
                using (FileStream to = File.Create(file)) from.CopyTo(to);
                new ImportDashWindow(file) { Owner = owner }.ShowDialog();
            }
            finally
            {
                // Our own folder, made above. When SimHub still holds the file, Windows clears the temporary folder later.
                try { Directory.Delete(folder, true); } catch (Exception) { }
            }
            // A HUD that is already open would keep the old drawing.
            if (ReadHud() == State.Installed) pm.ReloadDashboardFromName("SC Telemetry");
        }
    }
}
