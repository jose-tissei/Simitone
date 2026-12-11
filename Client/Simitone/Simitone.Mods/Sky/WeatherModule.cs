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
        public Weather? Force { get; set; }

        /// <summary>What is being drawn now, or null for a clear sky.</summary>
        public Weather? Showing => Force ?? (_settings.ShowWeather && _seasons?.Today != null ? _seasons.Now?.Weather : null);

        public void Start(ModContext context)
        {
            Running = true;
            context.Hooks.LotEntered(screen =>
            {
                Detach();
                _screen = screen;
                _layer = new WeatherLayer(() => Showing);
                screen.AddBefore(_layer, screen.Frontend); // above the world, below the panels
                context.Log("weather layer on the lot");
            });
            context.Hooks.LotLeft(_ => Detach());
        }

        public void Stop()
        {
            Detach();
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
