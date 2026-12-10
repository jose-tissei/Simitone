using System;
using System.Collections.Generic;
using System.IO;
using FSO.Client.UI.Framework;
using FSO.Common;
using FSO.Common.Rendering.Framework.Model;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Simitone.Client.UI.Screens;
using Simitone.Conversations;
using Simitone.HtmlUi;

namespace Simitone.Mods.Pages
{
    /// <summary>
    /// The Options window (ui/sims_options.html). The game stands still under it and gets no clicks; the close button,
    /// Esc, a click outside and the Options button all close it (OPT-01).
    /// </summary>
    public class OptionsPage : PageElement
    {
        private const string Page = "sims_options.html";

        public static string TemplatePath => Path.Combine(AppContext.BaseDirectory, "Content", "ui", Page);

        private readonly ModContext _context;
        private readonly ModSettings _settings;
        private readonly HtmlSurface _surface;
        private bool _escWasDown, _leftWasDown;

        public override bool PausesGame => true;

        public OptionsPage(ModContext context, ModSettings settings)
        {
            _context = context;
            _settings = settings;
            ListenForMouse(new Rectangle(0, 0, 10000, 10000), (type, state) => { }); // the lot must not get these clicks
            _surface = new HtmlSurface(this, Page);
            _surface.Action += action => _context.Run(() => Act(action));
        }

        public override void Attach()
        {
            // the click or key that opened the page is still down
            _surface.IgnoreCurrentClick();
            _escWasDown = _leftWasDown = true;
            Refresh();
            base.Attach();
        }

        // the conversation switches stay off the page until the conversations module exists
        private void Refresh()
        {
            var data = AiSettingsPageData.Build(false, false, !_settings.FullMenu, _settings.DayTheme, "off", hasAi: false);
            _surface.Theme = _settings.DayTheme ? "day" : "night";
            _surface.SetData(data, _surface.Theme + _settings.FullMenu);
            _surface.Invalidate();
        }

        private void Act(string action)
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

        private void Close() => _context.Pages.Close(this);

        public override void Update(UpdateState state)
        {
            base.Update(state);
            if (Visible) _context.Run(() => Step(state));
        }

        private void Step(UpdateState state)
        {
            var esc = state.KeyboardState.IsKeyDown(Keys.Escape);
            var left = state.MouseState.LeftButton == ButtonState.Pressed;
            var at = state.MouseState.Position.ToVector2() / Math.Max(0.5f, FSOEnvironment.DPIScaleFactor);
            var dismissed = (esc && !_escWasDown) || (left && !_leftWasDown && !_surface.PointInFirstBox(at.X, at.Y));
            _escWasDown = esc;
            _leftWasDown = left;
            if (dismissed) Close();
            else _surface.Update(state);
        }

        public override void Draw(UISpriteBatch batch)
        {
            if (!Visible) return;
            _context.Run(() =>
            {
                _surface.Draw(batch);
                // a page that cannot be built would block every click while showing nothing
                if (_surface.Error != null) throw new InvalidOperationException(Page + ": " + _surface.Error);
            });
        }

        /// <summary>The page's controls as "action@x,y" in window pixels; for the e2e tests.</summary>
        public string TestDescribe()
        {
            var found = new List<string>();
            Collect(_surface.View?.Root, found);
            return string.Join(";", found);
        }

        private static void Collect(Box box, List<string> found)
        {
            if (box == null) return;
            var scale = FSOEnvironment.DPIScaleFactor;
            if (box.Action != null) found.Add(box.Action + "@" + (int)((box.X + box.W / 2) * scale) + "," + (int)((box.Y + box.H / 2) * scale));
            foreach (var child in box.Children) Collect(child, found);
        }
    }
}
