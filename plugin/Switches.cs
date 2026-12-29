// Which effects are switched on in SimHub, for the Recorded flight page: read from the profiles that SimHub has loaded, never changed.
// These are SimHub's own classes, not a promise to plugins: another SimHub version may move them. So each output is read on its own,
// and one that cannot be read gives null; the page then says nothing about its switches.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using SimHub.Plugins;
using SimHub.Plugins.DataPlugins.RGBDriver;
using SimHub.Plugins.DataPlugins.RGBDriver.LedsContainers;
using SimHub.Plugins.DataPlugins.RGBDriver.LedsContainers.Base;
using SimHub.Plugins.DataPlugins.ShakeItV3;
using SimHub.Plugins.DataPlugins.ShakeItV3.EffectsContainers;
using SimHub.Plugins.SimuLight;

namespace StarCitizenTelemetry
{
    /// The profile loaded for one output, and the switch of each of its effects.
    sealed class Switches
    {
        /// The profile's name in SimHub.
        public string Profile;
        /// The whole output is muted.
        public bool Muted;
        /// Each effect as its profile names it (see Track.IsNamed), and whether it is on.
        public readonly List<KeyValuePair<string, bool>> Effects = new List<KeyValuePair<string, bool>>();

        /// On, off, or null when the loaded profile does not hold this effect.
        public bool? IsOn(Track track)
        {
            bool[] found = Effects.Where(effect => track.IsNamed(effect.Key)).Select(effect => effect.Value).ToArray();
            return found.Length == 0 ? (bool?)null : found.Any(on => on);
        }

        /// The switches of one output of the timeline, or null when this SimHub does not let them be read.
        public static Switches Read(PluginManager pm, string output)
        {
            if (pm == null) return null;
            // A class or a property that this SimHub does not have throws as the method that names it starts: here, not in the page.
            try { return output == Timeline.Shakers ? ReadShakers(pm) : output == Timeline.Motors ? ReadMotors(pm) : ReadLights(pm); }
            catch (Exception) { return null; }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static Switches ReadShakers(PluginManager pm)
        {
            var settings = pm.GetPlugin<ShakeITBSV3Plugin>()?.Settings;
            if (settings?.CurrentProfile == null) return null;
            var read = new Switches { Profile = settings.CurrentProfile.Name, Muted = settings.IsMuted };
            read.AddShakers(settings.CurrentProfile.EffectsContainers, true);
            return read;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static Switches ReadMotors(PluginManager pm)
        {
            var settings = pm.GetPlugin<ShakeITMotorsV3Plugin>()?.Settings;
            if (settings?.CurrentProfile == null) return null;
            var read = new Switches { Profile = settings.CurrentProfile.Name, Muted = settings.IsMuted };
            read.AddShakers(settings.CurrentProfile.EffectsContainers, true);
            return read;
        }

        /// An effect plays only when its group is on too.
        [MethodImpl(MethodImplOptions.NoInlining)]
        void AddShakers(IEnumerable<EffectsContainerBase> containers, bool groupOn)
        {
            foreach (EffectsContainerBase container in containers)
            {
                bool on = groupOn && container.IsEnabled && !container.IsMuted;
                if (container is SimHub.Plugins.DataPlugins.ShakeItV3.EffectsContainers.GroupContainer group) AddShakers(group.EffectsContainers, on);
                else Effects.Add(new KeyValuePair<string, bool>(container.Description ?? "", on));
            }
        }

        /// SimHub has two kinds of ambient lights, each with a profile of its own: the lamps, and a strip on the Adalight protocol.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static Switches ReadLights(PluginManager pm)
        {
            var settings = pm.GetPlugin<SimuLightPlugin>()?.Settings;
            if (settings == null) return null;
            var drivers = new List<RGBLedsDriver>();
            if (settings.BluetoothSettings.IsEnabled) drivers.Add(settings.BluetoothSettings.EffectsDriver);
            if (settings.OutputSettings.IsEnabled) drivers.Add(settings.OutputSettings.EffectsDriver);
            var read = new Switches();
            foreach (var profile in drivers.Select(driver => driver?.Settings?.CurrentProfile).Where(profile => profile != null))
            {
                read.Profile = read.Profile == null || read.Profile == profile.Name ? profile.Name : read.Profile + ", " + profile.Name;
                read.AddLights(profile.LedContainers, true);
            }
            return read.Profile == null ? null : read;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        void AddLights(IEnumerable<LedsContainerBase> containers, bool groupOn)
        {
            foreach (LedsContainerBase container in containers)
            {
                bool on = groupOn && container.IsEnabled;
                if (container is GroupContainerBase group) AddLights(group.LedContainers, on);
                // SimHub saves no name for a script: the first line of the script says which effect it is.
                else if (container is ScriptedContentContainer script)
                    Effects.Add(new KeyValuePair<string, bool>((script.ContentFormula?.Expression ?? "").Split('\n')[0].Trim(), on));
            }
        }
    }
}
