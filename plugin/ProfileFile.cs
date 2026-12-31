// Our ready-made profiles, as they are built into the plugin. Uses nothing from SimHub, so plugin.Tests compiles this file on its own.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace StarCitizenTelemetry
{
    static class ProfileFile
    {
        static readonly Dictionary<string, Guid> ids = new Dictionary<string, Guid>();

        public static Stream Open(string file)
        {
            return typeof(ProfileFile).Assembly.GetManifestResourceStream(file) ?? throw new FileNotFoundException(file);
        }

        public static string Text(string file)
        {
            using (var reader = new StreamReader(Open(file))) return reader.ReadToEnd();
        }

        /// The id SimHub knows the profile by: the same in every release. Read once, on the page's thread.
        public static Guid Id(string file)
        {
            Guid id;
            if (!ids.TryGetValue(file, out id)) ids[file] = id = Guid.Parse((string)JObject.Parse(Text(file))["ProfileId"]);
            return id;
        }

        /// The name of the player's earlier copy: "<name> (earlier)", with a number when that one is taken.
        public static string KeptName(string name, IEnumerable<string> taken)
        {
            var names = new HashSet<string>(taken, StringComparer.OrdinalIgnoreCase);
            string kept = name + " (earlier)";
            for (int i = 2; names.Contains(kept); i++) kept = name + " (earlier " + i + ")";
            return kept;
        }
    }
}
