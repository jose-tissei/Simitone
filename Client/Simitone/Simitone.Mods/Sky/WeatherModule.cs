using System;
using Simitone.Client.UI.Screens;
using Simitone.Mods.Seasons;

namespace Simitone.Mods.Sky
{
    /// <summary>
    /// Draws the forecast's weather over the lot (.specs/features/seasons, phase 2): rain, hail, snow, fog, darkness and
    /// lightning. It reads the weather from the Seasons module and changes nothing in the game.
    /// </summary>
    public class WeatherModule : IModule
    {
        private readonly ModSettings _settings;
        private readonly SeasonsModule _seasons;
        private WeatherLayer _layer;
        private TS1GameScreen _screen;

        public WeatherModule(ModSettings settings, SeasonsModule seasons)
        {
            _settings = settings;
            _seasons = seasons;
        }

        public string Id => "weather";

        public bool Running { get; private set; }

        /// <summary>Test aid: this weather whatever the forecast says (also with Seasons off).</summary>
        public Weather? Force
        {
            get => _force;
            set
            {
                _force = value;
                if (value == Weather.Snow || value == Weather.Blizzard) Snow.Preset(1); // already lying, so a screenshot can show it
            }
        }
        private Weather? _force;

        /// <summary>Weather a spell has called up (Seasons/WeatherStone), or null; it wins over the forced weather of a test run.</summary>
        public Weather? Spell { get; private set; }
        private int _spellTicks;
        /// <summary>Three Sim hours, in ticks (30 a Sim minute).</summary>
        public const int SpellTicks = 3 * 60 * 30;

        /// <summary>Calls up this weather over the lot for three Sim hours; the forecast comes back after.</summary>
        public void Cast(Weather weather) { Spell = weather; _spellTicks = SpellTicks; }

        /// <summary>What is being drawn now, or null for a clear sky.</summary>
        public Weather? Showing => Spell ?? Force ?? (_settings.ShowWeather && _seasons?.Today != null ? _seasons.Now?.Weather : null);

        /// <summary>Lightning has flashed over the lot.</summary>
        public event Action Struck;

        /// <summary>The snow on the lawn, 0..1 (also handed to the world's terrain).</summary>
        public SnowCover Snow { get; } = new SnowCover();

        /// <summary>The weather and temperature now, with or without drawing it: the forced one in tests, else the forecast's.</summary>
        public Conditions? Current => (Spell ?? Force) is Weather forced
            ? new Conditions(forced, forced == Weather.Snow || forced == Weather.Blizzard ? -3 : 10)
            : _seasons?.Today != null ? _seasons.Now : null;

        public void Start(ModContext context)
        {
            Running = true;
            context.Hooks.Tick((vm, _) => OnTick());
            context.Hooks.LotEntered(screen =>
            {
                Detach();
                _screen = screen;
                _layer = new WeatherLayer(() => Showing, () => Spell != null);
                _layer.Sim.Struck += () => Struck?.Invoke();
                screen.AddBefore(_layer, screen.Frontend); // above the world, below the panels
                context.Log("weather layer on the lot");
            });
            context.Hooks.LotLeft(_ => Detach());
        }

        private int _house = -1, _ticks;

        private void OnTick()
        {
            if (Spell != null && --_spellTicks <= 0) Spell = null;
            if (_seasons != null && _seasons.Today != null && Force == null)
            {
                if (_seasons.House != _house)
                {
                    _house = _seasons.House;
                    Snow.Preset(_seasons.SnowOf(_house)); // the lot as it was left
                }
                else if (++_ticks % 300 == 0) _seasons.RememberSnow(_house, Snow.Amount);
            }
            var now = Force != null || _settings.ShowWeather ? Current : null;
            Snow.Update(1f / 30f, now?.Weather ?? Weather.Clear, now?.Celsius ?? 10);
            FSO.LotView.Components.TerrainComponent.SnowCover = Snow.Amount;
        }

        public void Stop()
        {
            FSO.LotView.Components.TerrainComponent.SnowCover = 0;
            Detach();
            Spell = null;
            Running = false;
        }

        private void Detach()
        {
            if (_layer != null) _screen?.Remove(_layer);
            _layer = null;
            _screen = null;
        }
    }
}
