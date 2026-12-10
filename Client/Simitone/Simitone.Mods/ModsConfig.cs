using System;
using System.Collections.Generic;
using System.IO;

namespace Simitone.Mods
{
    /// <summary>
    /// Which modules are on. mods.ini:
    ///   [modules]
    ///   pie=off
    /// A module that is not listed is on. A missing file means everything is on.
    /// </summary>
    public class ModsConfig
    {
        private static readonly string[] Off = { "off", "false", "no", "0" };
        private readonly HashSet<string> _disabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public bool IsEnabled(string id) => !_disabled.Contains(id);

        public static ModsConfig Parse(IEnumerable<string> lines)
        {
            var config = new ModsConfig();
            var section = "";
            foreach (var raw in lines)
            {
                var line = raw.Trim();
                if (line.Length == 0 || line[0] == ';' || line[0] == '#') continue;
                if (line[0] == '[') { section = line.Trim('[', ']').Trim(); continue; }
                var eq = line.IndexOf('=');
                if (eq < 0 || !section.Equals("modules", StringComparison.OrdinalIgnoreCase)) continue;
                var id = line.Substring(0, eq).Trim();
                var value = line.Substring(eq + 1).Trim().ToLowerInvariant();
                if (Array.IndexOf(Off, value) >= 0) config._disabled.Add(id);
                else config._disabled.Remove(id);
            }
            return config;
        }

        public static ModsConfig Load(string path) => Parse(File.Exists(path) ? File.ReadAllLines(path) : Array.Empty<string>());
    }
}
