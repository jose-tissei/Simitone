using System;
using System.Collections.Generic;
using System.IO;
using FSO.Client.UI.Framework;
using Microsoft.Xna.Framework;
using Simitone.Client.UI.Panels;
using Simitone.Conversations;
using Simitone.HtmlUi;

namespace Simitone.Mods.Pages
{
    /// <summary>
    /// The count of news not read yet on the Memory tab of the Live panel's rail, or on the rail's own button while it is
    /// closed. It is part of the panel, so it lives and dies with it.
    /// </summary>
    public class TabBadge : UIElement
    {
        private readonly ModContext _context;
        private readonly UIMainPanel _panel;
        private readonly Func<int> _unread;
        private readonly Action _sampleSheet, _openMemory;
        private readonly HtmlSurface _painter;
        private Dictionary<string, string> _tokens;
        private int _count, _wait;

        /// <summary>What was drawn last; for the tests.</summary>
        public string State { get; private set; } = "idle";

        public TabBadge(ModContext context, UIMainPanel panel, Func<int> unread, Action openMemory, Action sampleSheet)
        {
            _openMemory = openMemory;
            _sampleSheet = sampleSheet;
            _context = context;
            _panel = panel;
            _unread = unread;
            _painter = new HtmlSurface(this, "badge.none");
        }

        public override void Draw(UISpriteBatch batch)
        {
            if (Visible) _context.Run(() => Paint(batch));
        }

        private void Paint(UISpriteBatch batch)
        {
            if (--_wait <= 0)
            {
                _wait = 30;
                _count = _unread();
            }
            State = "no unread";
            if (_count <= 0) return;
            State = "not in live mode";
            if (_panel.Mode != UIMainPanelMode.LIVE) return;

            var rail = _panel.Switcher;
            var on = MemoryButton() ?? (UIElement)rail.MainButton;
            State = "hidden";
            if (!Shown(on)) return;
            var at = rail.Position + on.Position + new Vector2(44, -2);

            _painter.BeginDraw(batch);
            _tokens ??= ThemeTokens.Build(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Content", "ui", "design-tokens.json")), "night");
            var label = TabBadgeLogic.Label(_count);
            _painter.MeasureText(label, 16, true, out var textW, out var textH);
            var width = Math.Max(26, textW + 14);
            const float height = 26;
            _painter.FillRect(at.X - 2, at.Y - 2, width + 4, height + 4, Token("panel", new Rgba(10, 20, 24)), (height + 4) / 2); // a ring, so it reads on any icon
            _painter.FillRect(at.X, at.Y, width, height, Token("bad", new Rgba(255, 90, 90)), height / 2);
            _painter.DrawText(label, at.X + (width - textW) / 2, at.Y + (height - textH) / 2, 16, true, new Rgba(255, 255, 255));
            State = on == rail.MainButton ? "on the rail button" : "on the Memory tab";
        }

        // the Memory tab's button while the rail is open, otherwise null
        private UIElement MemoryButton()
        {
            var rail = _panel.Switcher;
            if (rail.CategoryExpand <= 0.9f) return null;
            // the rail leaves out the button of the tab showing when the screen is short
            for (int i = 0, button = 0; i < rail.Categories.Count; i++)
            {
                if (rail.Categories[i].ID == _panel.MemoryTab) return button < rail.CatSwitchButtons.Count ? rail.CatSwitchButtons[button] : null;
                if (rail.Categories[i].ID != rail.ActiveCategory || UIScreen.Current.ScreenHeight >= 720) button++;
            }
            return null;
        }

        // on screen only when it and everything above it is visible (a closed panel hides the whole rail)
        private static bool Shown(UIElement e)
        {
            for (var c = e; c != null && c is not UIScreen; c = c.Parent)
                if (!c.Visible || c.Opacity <= 0) return false; // faded out while the Sim picker shows
            return true;
        }

        private Rgba Token(string name, Rgba fallback) =>
            _tokens != null && _tokens.TryGetValue(name, out var value) ? HtmlView.ParseColor(value) : fallback;

        /// <summary>The rail's buttons as "name@x,y" in window pixels, and what the badge drew; for the e2e tests.</summary>
        public string TestDescribe()
        {
            static string At(string name, UIElement e)
            {
                var p = e.LocalPoint(new Vector2(32, 32)) * FSO.Common.FSOEnvironment.DPIScaleFactor;
                return name + "@" + (int)p.X + "," + (int)p.Y;
            }
            var found = new List<string> { At("rail", _panel.Switcher.MainButton) };
            if (MemoryButton() is { } memory) found.Add(At("memory", memory));
            found.Add("badge:" + State.Replace(' ', '_') + "@0,0");
            return string.Join(";", found);
        }

        /// <summary>Opens Sim Memory without going through the rail; for the e2e tests.</summary>
        public void TestMemory() => _context.Run(_openMemory);

        /// <summary>Opens the Talk sheet with made-up topics, waited on like a real one; for the e2e tests.</summary>
        public void TestTalkSheet() => _context.Run(_sampleSheet);
    }
}
