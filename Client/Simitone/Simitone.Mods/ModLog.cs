using System;
using System.IO;

namespace Simitone.Mods
{
    /// <summary>Appends timestamped lines to mods.log. Append-only: the soak runner reads what was added since it started.</summary>
    public class ModLog
    {
        private readonly string _path;

        public ModLog(string path) => _path = path;

        public void Write(string line) =>
            File.AppendAllText(_path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {line}{Environment.NewLine}");
    }
}
