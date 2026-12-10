using System;
using FSO.Client.UI.Framework;
using Simitone.Client.UI.Screens;
using Simitone.Conversations;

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

        public override bool PausesGame => true;

        public OptionsPage(ModContext context, ModSettings settings) : base(context, Page) => _settings = settings;

        public override void Attach()
        {
            Refresh();
            base.Attach();
        }

        // the conversation switches stay off the page until free-will conversations are in the source build
        private void Refresh()
        {
            var data = AiSettingsPageData.Build(false, false, !_settings.FullMenu, _settings.DayTheme, "off", hasAi: false);
            Surface.Theme = _settings.DayTheme ? "day" : "night";
            Surface.SetData(data, Surface.Theme + _settings.FullMenu);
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
                case "menu": _settings.FullMenu = !_settings.FullMenu; Refresh(); break;
                case "theme": _settings.DayTheme = !_settings.DayTheme; Refresh(); break;
                // these hand over to the game, which asks "save first?" itself, so the page closes first
                case "save": HandOver(screen => screen.Save()); break;
                case "hood": HandOver(screen => screen.ReturnToNeighbourhood()); break;
                case "quit": HandOver(screen => screen.CloseAttempt()); break;
            }
        }

        private void HandOver(Action<TS1GameScreen> action)
        {
            Close();
            if (UIScreen.Current is TS1GameScreen screen) action(screen);
        }
    }
}
