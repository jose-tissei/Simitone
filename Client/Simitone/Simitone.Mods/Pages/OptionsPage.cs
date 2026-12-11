using System;
using System.Linq;
using FSO.Client.UI.Framework;
using Simitone.Client.UI.Screens;
using Simitone.Conversations;
using Simitone.Mods.Conversations;
using Simitone.Mods.Devices;
using Simitone.Mods.Seasons;

namespace Simitone.Mods.Pages
{
    /// <summary>
    /// The Options window (ui/sims_options.html). The game stands still under it and gets no clicks; the close button,
    /// Esc, a click outside and the Options button all close it (OPT-01).
    /// </summary>
    public class OptionsPage : HtmlPage
    {
        private const string Page = "sims_options.html";

        public static string TemplatePath => Template(Page);

        private readonly ModSettings _settings;

        private readonly ConversationsModule _conversations;

        private readonly SwitchOffModule _switchOff;
        private readonly SeasonsModule _seasons;

        public override bool PausesGame => true;

        public OptionsPage(ModContext context, ModSettings settings, ConversationsModule conversations, SwitchOffModule switchOff, SeasonsModule seasons = null) : base(context, Page)
        {
            _settings = settings;
            _conversations = conversations;
            _switchOff = switchOff;
            _seasons = seasons;
        }

        public override void Attach()
        {
            Refresh();
            base.Attach();
        }

        // switches nothing listens to stay off the page: with the conversations module not running, so do its two
        private void Refresh()
        {
            var ai = _conversations?.Running == true;
            var convo = ai && _conversations.Enabled;
            var gossip = ai && _conversations.GossipEnabled;
            var laya = ai ? _conversations.LayaState : "off";
            var data = AiSettingsPageData.Build(convo, gossip, !_settings.FullMenu, _settings.DayTheme, laya, hasAi: ai,
                switchOff: _switchOff?.Running == true ? _settings.SwitchOff : (bool?)null,
                seasons: _seasons?.Running == true ? _settings.Seasons : (bool?)null, seasonDays: _settings.SeasonDays, seasonText: SeasonText(), weekendsOff: _settings.WeekendsOff, showWeather: _settings.ShowWeather, weatherEffects: _settings.WeatherEffects, forecastToday: ForecastText(0), forecastTomorrow: ForecastText(1));
            Surface.Theme = _settings.DayTheme ? "day" : "night";
            Surface.SetData(data, Surface.Theme + _settings.FullMenu + convo + gossip + laya + ai + _settings.SwitchOff + _settings.Seasons + _settings.SeasonDays + _settings.WeekendsOff + _settings.ShowWeather + _settings.WeatherEffects + SeasonText() + ForecastText(0) + ForecastText(1));
            Surface.Invalidate();
        }

        protected override void Act(string action)
        {
            if (action == "close")
            {
                Close();
                return;
            }
            switch (AiSettingsPageData.SettingOf(action))
            {
                case "convo": _conversations.Enabled = !_conversations.Enabled; Refresh(); break;
                case "gossip": _conversations.GossipEnabled = !_conversations.GossipEnabled; Refresh(); break;
                case "menu": _settings.FullMenu = !_settings.FullMenu; Refresh(); break;
                case "switchoff": _settings.SwitchOff = !_settings.SwitchOff; Refresh(); break;
                case "seasons": _settings.Seasons = !_settings.Seasons; Refresh(); break;
                case "weather": _settings.ShowWeather = !_settings.ShowWeather; Refresh(); break;
                case "effects": _settings.WeatherEffects = !_settings.WeatherEffects; Refresh(); break;
                case "weekends": _settings.WeekendsOff = !_settings.WeekendsOff; Refresh(); break;
                case "seasondays": _settings.SeasonDays = _settings.SeasonDays == 7 ? 14 : _settings.SeasonDays == 14 ? 28 : 7; Refresh(); break;
                case "theme": _settings.DayTheme = !_settings.DayTheme; Refresh(); break;
                // these hand over to the game, which asks "save first?" itself, so the page closes first
                case "save": HandOver(screen => screen.Save()); break;
                case "hood": HandOver(screen => screen.ReturnToNeighbourhood()); break;
                case "quit": HandOver(screen => screen.CloseAttempt()); break;
            }
        }

        // e.g. "Today: night Fog 8°, morning Rain 12°, afternoon Cloudy 15°, evening Clear 11°"
        private string ForecastText(int daysAhead)
        {
            if (_seasons?.Today == null || !_settings.Seasons) return "";
            var parts = new[] { DayPart.Night, DayPart.Morning, DayPart.Afternoon, DayPart.Evening };
            return (daysAhead == 0 ? "Today: " : "Tomorrow: ") + string.Join(", ", parts.Select(p =>
                _seasons.Forecast(daysAhead, p) is Conditions c ? $"{p.ToString().ToLowerInvariant()} {c.Weather} {c.Celsius}°" : ""));
        }

        // e.g. "Monday, Spring day 3: Rain, 12 °C"
        private string SeasonText() => _seasons?.Today is CalendarDay day && _settings.Seasons
            ? $"{day}: {_seasons.Now}" : "A calendar with seasons and a weather forecast for each home.";

        private void HandOver(Action<TS1GameScreen> action)
        {
            Close();
            if (UIScreen.Current is TS1GameScreen screen) action(screen);
        }
    }
}
