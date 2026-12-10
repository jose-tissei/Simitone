using System;
using System.Collections.Generic;
using System.IO;
using FSO.Client.UI.Framework;
using FSO.Common;
using FSO.Common.Rendering.Framework.Model;
using FSO.Common.Utils;
using FSO.SimAntics;
using Microsoft.Xna.Framework;
using Simitone.Conversations;
using Simitone.HtmlUi;

namespace Simitone.Mods.Conversations
{
    /// <summary>
    /// The two lines of a conversation as speech balloons over the Sims' heads, the answer a moment after the question. A
    /// Sim that cannot be placed gets a strip at the bottom of the screen.
    /// </summary>
    public class Balloons : PageElement
    {
        private class Entry
        {
            public string Who, Text;
            public VMEntity Entity;
            public VM Vm;
            public double Born;
        }

        private const double Seconds = 6.5;
        private const float MaxTextWidth = 250, TextSize = 20, NameSize = 16, Radius = 14;
        private const int MaxLines = 4;

        private readonly ModContext _context;
        private readonly List<Entry> _lines = new List<Entry>();
        private readonly HtmlSurface _painter;
        private Dictionary<string, string> _tokens;
        private double _clock;

        public override bool PausesGame => false;

        public Balloons(ModContext context)
        {
            _context = context;
            _painter = new HtmlSurface(this, "balloon.none");
        }

        public void Say(VM vm, VMEntity speaker, string speakerName, string line, VMEntity listener, string listenerName, string reply)
        {
            _lines.RemoveAll(e => e.Entity == speaker || e.Entity == listener || _clock - e.Born > Seconds);
            while (_lines.Count > MaxLines - 2) _lines.RemoveAt(0);
            if (!string.IsNullOrWhiteSpace(line))
                _lines.Add(new Entry { Who = speakerName, Text = "“" + line + "”", Entity = speaker, Vm = vm, Born = _clock });
            if (!string.IsNullOrWhiteSpace(reply))
                _lines.Add(new Entry { Who = listenerName, Text = "“" + reply + "”", Entity = listener, Vm = vm, Born = _clock + 1.5 });
        }

        public override void Update(UpdateState state)
        {
            base.Update(state);
            if (!Visible) return;
            _clock += 1.0 / Math.Max(30, FSOEnvironment.RefreshRate);
            _lines.RemoveAll(e => _clock - e.Born > Seconds);
            if (_lines.Count == 0) _context.Pages.Close(this);
        }

        public override void Draw(UISpriteBatch batch)
        {
            if (Visible && _lines.Count > 0) _context.Run(() => Paint(batch));
        }

        // the point just above a Sim's head in UI coordinates, as the game's own chat balloons map it; null when unknown
        private static Vector2? Anchor(Entry e)
        {
            var world = e.Vm.Context.World;
            var ui = e.Entity?.WorldUI;
            if (world == null || ui == null) return null;
            var state = world.State;
            var scale = FSOEnvironment.DPIScaleFactor;
            var middle = new Vector2((int)(UIScreen.Current.ScreenWidth / (2 / scale)), (int)(UIScreen.Current.ScreenHeight / (2 / scale)));
            var zoomed = (ui.GetScreenPos(state) - middle) * world.BackbufferScale + middle;
            var offset = new Vector2(state.WorldSpace.WorldPxWidth, state.WorldSpace.WorldPxHeight);
            offset = (offset / state.PreciseZoom - offset) / 2;
            var point = (zoomed + new Vector2(0, -60) / (1 << (3 - (int)state.Zoom)) + offset) * state.PreciseZoom / scale;
            return float.IsNaN(point.X) || float.IsNaN(point.Y) ? (Vector2?)null : point;
        }

        // the design's balloon: dark glass in both themes, a top bar and the name in the Sim's own colour, white text
        private void Paint(UISpriteBatch batch)
        {
            _painter.BeginDraw(batch);
            _tokens ??= ThemeTokens.Build(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Content", "ui", "design-tokens.json")), "night");
            var glass = Token("balloon-bg", new Rgba(10, 20, 24, 242));
            var ink = Token("balloon-text", new Rgba(255, 255, 255));

            var scale = Math.Max(0.5f, FSOEnvironment.DPIScaleFactor);
            var screenW = batch.GraphicsDevice.Viewport.Width / scale;
            var screenH = batch.GraphicsDevice.Viewport.Height / scale;
            var placed = new List<BalloonLayout.Box>();
            var stripY = screenH - 24;
            var maxText = Math.Min(MaxTextWidth, Math.Max(140f, screenW - 64f));

            foreach (var line in _lines)
            {
                if (_clock < line.Born) continue;
                var wrapped = BalloonLayout.Wrap(line.Text, maxText, s => Width(s, TextSize));
                var textWidth = Width(line.Who, NameSize);
                foreach (var w in wrapped) textWidth = Math.Max(textWidth, Width(w, TextSize));
                float rowHeight = 20, width = textWidth + 28, height = 40 + wrapped.Count * rowHeight;

                var anchor = Anchor(line);
                BalloonLayout.Box box;
                if (anchor.HasValue)
                {
                    box = BalloonLayout.PlaceAbove(anchor.Value.X, anchor.Value.Y, width, height, screenW, screenH);
                    foreach (var other in placed) box = BalloonLayout.AvoidOverlap(other, box);
                }
                else
                {
                    stripY -= height + 6;
                    box = new BalloonLayout.Box { X = Math.Max(12f, Math.Min(screenW - width - 12f, (screenW - width) * 0.5f + 120f)), Y = stripY, W = width, H = height };
                }
                placed.Add(box);

                var own = Token("sim-" + SimMemoryPageData.SimColor(line.Who), new Rgba(255, 217, 90));
                _painter.FillRect(box.X, box.Y, box.W, box.H, glass, Radius);
                _painter.FillRect(box.X + 6, box.Y, box.W - 12, 4, own, 2); // inset so the corners stay round
                if (anchor.HasValue)
                {
                    var tail = Math.Max(box.X + 14, Math.Min(anchor.Value.X, box.X + box.W - 14));
                    _painter.FillTail(tail, box.Y + box.H - 1, 9, 9, glass);
                }
                _painter.DrawText(line.Who, box.X + 14, box.Y + 10, NameSize, true, own);
                var y = box.Y + 32;
                foreach (var w in wrapped)
                {
                    _painter.DrawText(w, box.X + 14, y, TextSize, false, ink);
                    y += rowHeight;
                }
            }
        }

        private float Width(string text, float size)
        {
            _painter.MeasureText(text, size, false, out var width, out _);
            return width;
        }

        private Rgba Token(string name, Rgba fallback) =>
            _tokens != null && _tokens.TryGetValue(name, out var value) ? HtmlView.ParseColor(value) : fallback;
    }
}
