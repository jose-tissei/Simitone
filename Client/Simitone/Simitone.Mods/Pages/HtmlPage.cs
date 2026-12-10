using System;
using System.Collections.Generic;
using System.IO;
using FSO.Client.UI.Framework;
using FSO.Common;
using FSO.Common.Rendering.Framework.Model;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Simitone.Conversations;
using Simitone.HtmlUi;

namespace Simitone.Mods.Pages
{
    /// <summary>
    /// A window drawn from a page in Content/ui. It takes every click while open; Esc and (by default) a click outside
    /// its first box dismiss it.
    /// </summary>
    public abstract class HtmlPage : PageElement
    {
        protected readonly ModContext Context;
        protected readonly HtmlSurface Surface;
        private readonly string _page;
        private bool _escWasDown, _leftWasDown;

        public static string Template(string page) => Path.Combine(AppContext.BaseDirectory, "Content", "ui", page);

        protected HtmlPage(ModContext context, string page)
        {
            Context = context;
            _page = page;
            ListenForMouse(new Rectangle(0, 0, 10000, 10000), (type, state) => { }); // the lot must not get these clicks
            Surface = new HtmlSurface(this, page);
            Surface.Action += action => Context.Run(() => Act(action));
        }

        /// <summary>Whether the page file is there; without it the page would block the game and show nothing.</summary>
        public bool CanShow => File.Exists(Template(_page));

        /// <summary>A control with a data-action was clicked.</summary>
        protected abstract void Act(string action);

        /// <summary>Fills the page before it is drawn; cheap when nothing changed.</summary>
        protected virtual void Prepare() { }

        /// <summary>The page's own keys; return false to leave this frame's input alone.</summary>
        protected virtual bool Input(UpdateState state) => true;

        protected virtual void Escape() => Close();
        protected virtual void ClickOutside() => Close();

        protected void Close() => Context.Pages.Close(this);

        public override void Attach()
        {
            // the click or key that opened the page is still down
            Surface.IgnoreCurrentClick();
            _escWasDown = _leftWasDown = true;
            base.Attach();
        }

        public override void Update(UpdateState state)
        {
            base.Update(state);
            if (Visible) Context.Run(() => Step(state));
        }

        private void Step(UpdateState state)
        {
            var esc = state.KeyboardState.IsKeyDown(Keys.Escape);
            var left = state.MouseState.LeftButton == ButtonState.Pressed;
            var escaped = esc && !_escWasDown;
            var outside = left && !_leftWasDown && !PointInside(state);
            _escWasDown = esc;
            _leftWasDown = left;
            if (!Input(state)) return;
            if (escaped) Escape();
            else if (outside) ClickOutside();
            if (Visible && !escaped) Surface.Update(state);
        }

        protected bool PointInside(UpdateState state)
        {
            var at = state.MouseState.Position.ToVector2() / Math.Max(0.5f, FSOEnvironment.DPIScaleFactor);
            return Surface.PointInFirstBox(at.X, at.Y);
        }

        public override void Draw(UISpriteBatch batch)
        {
            if (!Visible) return;
            Context.Run(() =>
            {
                Prepare();
                Surface.Draw(batch);
                // a page that cannot be built would block every click while showing nothing
                if (Surface.Error != null) throw new InvalidOperationException(_page + ": " + Surface.Error);
            });
        }

        /// <summary>The page's controls as "action@x,y" in window pixels; for the e2e tests.</summary>
        public string TestDescribe()
        {
            var found = new List<string>();
            Collect(Surface.View?.Root, found);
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
