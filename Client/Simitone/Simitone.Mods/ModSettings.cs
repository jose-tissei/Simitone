using System;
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
        private bool _seasons;
        private bool _weekendsOff;
        private bool _showWeather;
        private bool _weatherEffects;
        private bool _weatherSound;
        private int _seasonDays;

        public ModSettings(string folder = null)
        {
            _folder = folder;
            _fullMenu = Read("conversations.menu") == "full";
            _dayTheme = Read("conversations.theme") == "day";
            _switchOff = Read("switchoff") != "off";
            _seasons = Read("seasons") != "off";
            _weekendsOff = Read("seasons.weekends") != "off";
            _showWeather = Read("seasons.weather") != "off";
            _weatherEffects = Read("seasons.effects") != "off";
            _weatherSound = Read("seasons.sound") != "off";
            _seasonDays = int.TryParse(Read("seasons.days"), out var days) && Array.IndexOf(new[] { 7, 14, 28 }, days) >= 0 ? days : 7;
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

        /// <summary>The calendar and the weather forecast are kept.</summary>
        public bool Seasons
        {
            get => _seasons;
            set { _seasons = value; Write("seasons", value ? "on" : "off"); }
        }

        /// <summary>Saturdays and Sundays: no carpool, no school bus, nobody marked absent.</summary>
        public bool WeekendsOff
        {
            get => _weekendsOff;
            set { _weekendsOff = value; Write("seasons.weekends", value ? "on" : "off"); }
        }

        /// <summary>Rain, snow, fog and lightning are drawn over the lot.</summary>
        public bool ShowWeather
        {
            get => _showWeather;
            set { _showWeather = value; Write("seasons.weather", value ? "on" : "off"); }
        }

        /// <summary>Sims get wet, cold and ill outdoors in bad weather.</summary>
        public bool WeatherEffects
        {
            get => _weatherEffects;
            set { _weatherEffects = value; Write("seasons.effects", value ? "on" : "off"); }
        }

        /// <summary>Rain, wind and storms are heard.</summary>
        public bool WeatherSound
        {
            get => _weatherSound;
            set { _weatherSound = value; Write("seasons.sound", value ? "on" : "off"); }
        }

        /// <summary>Game days in a season: 7, 14 or 28.</summary>
        public int SeasonDays
        {
            get => _seasonDays;
            set
            {
                if (Array.IndexOf(new[] { 7, 14, 28 }, value) < 0) throw new ArgumentOutOfRangeException(nameof(value), "a season is 7, 14 or 28 days");
                _seasonDays = value;
                Write("seasons.days", value.ToString());
            }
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
