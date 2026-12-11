using System.IO;

namespace Simitone.Mods
{
    /// <summary>
    /// What the player set on the Options page, one small file each in the user folder (the same files the patched build
    /// wrote, so choices carry over). With no folder the settings live only as long as the game.
    /// </summary>
    public class ModSettings
    {
        private readonly string _folder;
        private bool _fullMenu;
        private bool _dayTheme;
        private bool _switchOff;

        public ModSettings(string folder = null)
        {
            _folder = folder;
            _fullMenu = Read("conversations.menu") == "full";
            _dayTheme = Read("conversations.theme") == "day";
            _switchOff = Read("switchoff") != "off";
        }

        /// <summary>The pie shows the game's list as it is, instead of the grouped one (PIE-04).</summary>
        public bool FullMenu
        {
            get => _fullMenu;
            set { _fullMenu = value; Write("conversations.menu", value ? "full" : "simple"); }
        }

        public bool DayTheme
        {
            get => _dayTheme;
            set { _dayTheme = value; Write("conversations.theme", value ? "day" : "night"); }
        }

        /// <summary>Sims switch off the TV or the radio when they are done with it.</summary>
        public bool SwitchOff
        {
            get => _switchOff;
            set { _switchOff = value; Write("switchoff", value ? "on" : "off"); }
        }

        private string Read(string file)
        {
            if (_folder == null) return "";
            var path = Path.Combine(_folder, file);
            return File.Exists(path) ? File.ReadAllText(path).Trim().ToLowerInvariant() : "";
        }

        private void Write(string file, string value)
        {
            if (_folder != null) File.WriteAllText(Path.Combine(_folder, file), value);
        }
    }
}
