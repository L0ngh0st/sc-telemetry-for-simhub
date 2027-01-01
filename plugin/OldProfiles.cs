// Which profiles come from an earlier release and changed since: a plugin update does not update them, and nothing in SimHub says so.
// The marks of the old ones are in OldProfiles.g.cs. Uses nothing from SimHub, so plugin.Tests compiles this file on its own.
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace StarCitizenTelemetry
{
    static partial class OldProfiles
    {
        /// This formula or script is, to the letter, one of an earlier release. One that the player changed is not: it is theirs.
        public static bool IsOldEffect(string code) { return Effects.Contains(Mark(code)); }

        /// The same for the file of the dashboard, as SimHub unpacked it.
        public static bool IsOldDashboard(string file) { return Dashboards.Contains(Mark(file)); }

        /// The dashboard in SimHub's folder is an old one. False when there is none, or when it cannot be read.
        public static bool HasOldDashboard(string simHubFolder)
        {
            try
            {
                FileInfo file = DashboardFile(simHubFolder);
                if (!file.Exists) return false;
                // Two megabytes: read again only when it changed.
                if (file.LastWriteTimeUtc != seen)
                {
                    seenOld = IsOldDashboard(File.ReadAllText(file.FullName));
                    seen = file.LastWriteTimeUtc;
                }
                return seenOld;
            }
            catch (Exception) { return false; }
        }

        /// SimHub's folder holds our dashboard, of any version.
        public static bool HasDashboard(string simHubFolder)
        {
            try { return DashboardFile(simHubFolder).Exists; }
            catch (Exception) { return false; }
        }

        static FileInfo DashboardFile(string simHubFolder)
        {
            return new FileInfo(Path.Combine(simHubFolder, "DashTemplates", "SC Telemetry", "SC Telemetry.djson"));
        }

        static DateTime seen;
        static bool seenOld;

        /// Must match mark() in tools/gen_old_profiles.py.
        internal static string Mark(string code)
        {
            string plain = new string((code ?? "").Where(c => c != ' ' && c != '\t' && c != '\r' && c != '\n').ToArray());
            using (SHA256 sha = SHA256.Create())
                return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(plain)).Take(8).Select(b => b.ToString("x2")));
        }
    }
}
