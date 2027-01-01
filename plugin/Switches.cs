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
using SimHub.Plugins.DataPlugins.RGBMatrixDriver.MatrixContainers.Base;
using SimHub.Plugins.DataPlugins.ShakeItV3;
using SimHub.Plugins.DataPlugins.ShakeItV3.EffectsContainers;
using SimHub.Plugins.OutputPlugins.Dash;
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
        /// One effect as its profile names it (see Track.IsNamed), whether it is on, and its strength from 0 to 100: its own gain with
        /// its groups' and the profile's. Null for a light, which has none.
        sealed class Effect
        {
            public string Name;
            /// Its formula, or its script.
            public string Code;
            public bool On;
            public double? Gain;
        }

        readonly List<Effect> effects = new List<Effect>();

        /// On, off, or null when the loaded profile does not hold this effect.
        public bool? IsOn(Track track)
        {
            Effect[] found = effects.Where(effect => track.IsNamed(effect.Name)).ToArray();
            return found.Length == 0 ? (bool?)null : found.Any(effect => effect.On);
        }

        /// The loaded profile holds an effect of an earlier release that changed since: it should be imported again.
        public bool Old { get { return beforePitch || effects.Any(effect => OldProfiles.IsOldEffect(effect.Code)); } }

        /// Our bass shaker profile, from before its effects followed the player's lowest pitch. Their strength did not change, so their formulas do not tell.
        bool beforePitch;

        /// The loaded profile can play the test of the lowest pitch: it holds that effect, switched on.
        public bool CanTestPitch { get { return effects.Any(effect => effect.On && IsPitchTest(effect)); } }

        static bool IsPitchTest(Effect effect) { return (effect.Code ?? "").Contains("SCTelemetry.ShakerTest]"); }

        /// The same for a profile that is not loaded, by itself.
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool IsOld(SimHub.Plugins.DataPlugins.ShakeItV3.Settings.ShakeItProfile profile)
        {
            var read = new Switches();
            read.AddShakers(profile.EffectsContainers, true, 100);
            read.LookForPitch(profile);
            return read.Old;
        }

        /// By the profile's id: a copy that the player made has another, and is theirs.
        [MethodImpl(MethodImplOptions.NoInlining)]
        void LookForPitch(SimHub.Plugins.DataPlugins.ShakeItV3.Settings.ShakeItProfile profile)
        {
            beforePitch = profile.ProfileId == ProfileFile.Id("shakeit.siprofile") && !effects.Any(IsPitchTest);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        public static bool IsOld(SimHub.Plugins.DataPlugins.RGBDriver.Settings.Profile profile)
        {
            var read = new Switches();
            read.AddLights(profile.LedContainers, true);
            return read.Old;
        }

        /// Its strength from 0 to 100, the highest when the profile holds it more than once. Null when it is not on, or has none.
        public double? Gain(Track track)
        {
            return effects.Where(effect => effect.On && track.IsNamed(effect.Name)).Max(effect => effect.Gain);
        }

        /// The switches of one output of the timeline, or null when this SimHub does not let them be read.
        public static Switches Read(PluginManager pm, string output)
        {
            if (pm == null) return null;
            // A class or a property that this SimHub does not have throws as the method that names it starts: here, not in the page.
            try
            {
                switch (output)
                {
                    case Timeline.Shakers: return ReadShakers(pm);
                    case Timeline.Motors: return ReadMotors(pm);
                    case Timeline.Strip: return ReadStrip(pm);
                    case Timeline.Matrix: return ReadMatrix(pm);
                    default: return ReadLights(pm);
                }
            }
            catch (Exception) { return null; }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static Switches ReadShakers(PluginManager pm)
        {
            var settings = pm.GetPlugin<ShakeITBSV3Plugin>()?.Settings;
            if (settings?.CurrentProfile == null) return null;
            var read = new Switches { Profile = settings.CurrentProfile.Name, Muted = settings.IsMuted };
            read.AddShakers(settings.CurrentProfile.EffectsContainers, true, settings.CurrentProfile.EffectiveGlobalGain);
            read.LookForPitch(settings.CurrentProfile);
            return read;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static Switches ReadMotors(PluginManager pm)
        {
            var settings = pm.GetPlugin<ShakeITMotorsV3Plugin>()?.Settings;
            if (settings?.CurrentProfile == null) return null;
            var read = new Switches { Profile = settings.CurrentProfile.Name, Muted = settings.IsMuted };
            read.AddShakers(settings.CurrentProfile.EffectsContainers, true, settings.CurrentProfile.EffectiveGlobalGain);
            return read;
        }

        /// An effect plays only when its group is on too.
        [MethodImpl(MethodImplOptions.NoInlining)]
        void AddShakers(IEnumerable<EffectsContainerBase> containers, bool groupOn, double groupGain)
        {
            foreach (EffectsContainerBase container in containers)
            {
                bool on = groupOn && container.IsEnabled && !container.IsMuted;
                double gain = groupGain * container.Gain / 100;
                if (container is SimHub.Plugins.DataPlugins.ShakeItV3.EffectsContainers.GroupContainer group) AddShakers(group.EffectsContainers, on, gain);
                else effects.Add(new Effect { Name = container.Description ?? "", Code = (container as CustomEffectContainer)?.FrontLeftFormula?.Expression, On = on, Gain = gain });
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

        /// A strip or a matrix can hang on an Arduino, or on many other devices, each with settings of its own. Only the Arduino's are read:
        /// when they hold none of our effects, the answer is null, because they may well be on another device.
        [MethodImpl(MethodImplOptions.NoInlining)]
        static Switches ReadStrip(PluginManager pm)
        {
            var profile = pm.GetPlugin<SerialDashPlugin>()?.Settings?.RGBLedsDriver?.Settings?.CurrentProfile;
            if (profile == null) return null;
            var read = new Switches { Profile = profile.Name };
            read.AddLights(profile.LedContainers, true);
            return read.HoldsOurs ? read : null;
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static Switches ReadMatrix(PluginManager pm)
        {
            var profile = pm.GetPlugin<SerialDashPlugin>()?.Settings?.RGBMatrixDriver?.Settings?.CurrentProfile;
            if (profile == null) return null;
            var read = new Switches { Profile = profile.Name };
            read.AddMatrix(profile.LedContainers, true);
            return read.HoldsOurs ? read : null;
        }

        /// SimHub saves no name for a light's script: its first line says which effect it is.
        void AddScript(string code, bool on)
        {
            effects.Add(new Effect { Name = (code ?? "").Split('\n')[0].Trim(), Code = code, On = on });
        }

        bool HoldsOurs { get { return effects.Any(effect => effect.Name.StartsWith(Track.Script, StringComparison.OrdinalIgnoreCase)); } }

        /// The same as AddLights, for the other classes SimHub has for a matrix.
        [MethodImpl(MethodImplOptions.NoInlining)]
        void AddMatrix(IEnumerable<MatrixContainerBase> containers, bool groupOn)
        {
            foreach (MatrixContainerBase container in containers)
            {
                bool on = groupOn && container.IsEnabled;
                if (container is SimHub.Plugins.DataPlugins.RGBMatrixDriver.MatrixContainers.Base.GroupContainerBase group) AddMatrix(group.LedContainers, on);
                else if (container is SimHub.Plugins.DataPlugins.RGBMatrixDriver.MatrixContainers.ScriptedContentContainer script)
                    AddScript(script.ContentFormula?.Expression, on);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        void AddLights(IEnumerable<LedsContainerBase> containers, bool groupOn)
        {
            foreach (LedsContainerBase container in containers)
            {
                bool on = groupOn && container.IsEnabled;
                if (container is SimHub.Plugins.DataPlugins.RGBDriver.LedsContainers.Base.GroupContainerBase group) AddLights(group.LedContainers, on);
                else if (container is ScriptedContentContainer script)
                    AddScript(script.ContentFormula?.Expression, on);
            }
        }
    }
}
