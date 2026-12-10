using System;
using System.IO;
using FSO.Client.UI.Framework;
using Simitone.Conversations;
using Simitone.HtmlUi;

namespace Simitone.Mods.Pie
{
    /// <summary>The design's pie (docs/ui-redesign): dashed orbit, ring round the head, pill slots and a tooltip.</summary>
    internal class PiePainter
    {
        public const float TextSize = 18, IconSize = 20;
        private const float HeadRing = 42, HeadRingDy = -10; // the head render sits a little above the pie origin

        private readonly HtmlSurface _surface;
        private System.Collections.Generic.Dictionary<string, string> _tokens;

        public PiePainter(UIElement owner) => _surface = new HtmlSurface(owner, "pie.none");

        public float SlotWidth(string label, bool submenu)
        {
            _surface.MeasureText(label, TextSize, false, out var width, out _);
            return PieStyle.SlotWidth(width, IconSize, 0, submenu);
        }

        public void Begin(UISpriteBatch batch)
        {
            _surface.BeginDraw(batch);
            _tokens ??= ThemeTokens.Build(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Content", "ui", "design-tokens.json")), "night");
        }

        public void Orbit(float radiusY)
        {
            float ry = radiusY, rx = ry * 235f / 128f;
            var dash = new Rgba(255, 255, 255, 150);
            // dashes of round dots, 4 px apart along the curve: three on, two off
            double previousX = rx, previousY = 0, travelled = 0;
            var dot = 0;
            for (var i = 1; i <= 1440; i++)
            {
                double a = i * Math.PI / 720, x = Math.Cos(a) * rx, y = Math.Sin(a) * ry;
                travelled += Math.Sqrt((x - previousX) * (x - previousX) + (y - previousY) * (y - previousY));
                previousX = x;
                previousY = y;
                if (travelled < 4) continue;
                travelled -= 4;
                if (++dot % 5 < 3) _surface.FillRect((float)x - 2, (float)y - 2, 4, 4, dash, 2);
            }
        }

        public void HeadRings()
        {
            _surface.StrokeRect(-HeadRing - 3, HeadRingDy - HeadRing - 3, 2 * (HeadRing + 3), 2 * (HeadRing + 3), new Rgba(46, 242, 176), 3, HeadRing + 3);
            _surface.StrokeRect(-HeadRing, HeadRingDy - HeadRing, 2 * HeadRing, 2 * HeadRing, new Rgba(255, 255, 255), 3, HeadRing);
        }

        /// <summary>Paints exactly <paramref name="shape"/>, which is also what takes the click.</summary>
        public void Slot(PieShape shape, string label, string icon, bool hover, bool submenu, bool highlight)
        {
            float x = shape.X, y = shape.Y, w = shape.W, h = shape.H, round = shape.H / 2;
            var rim = Token("pie-rim", new Rgba(255, 255, 255));
            var from = Token("pie-a", new Rgba(38, 88, 200));
            var to = Token("pie-b", new Rgba(18, 58, 143));
            var ink = highlight ? new Rgba(255, 230, 90) : rim;
            if (hover)
            {
                from = new Rgba(180, 255, 230);
                to = Token("accent-2", new Rgba(0, 217, 139));
                ink = Token("on-accent", new Rgba(3, 48, 42));
            }
            _surface.FillRect(x + 2, y + shape.Lip + 3, w - 4, h, new Rgba(0, 0, 0, 40), round); // soft shadow, outside the click area
            _surface.FillRect(x, y + shape.Lip, w, h, Token("pie-edge", new Rgba(10, 37, 97)), round);
            _surface.FillRect(x, y, w, h, rim, round);
            _surface.FillGradient(x + 3, y + 3, w - 6, h - 6, from, to, false, round - 3);
            _surface.MeasureText(label, TextSize, false, out _, out var textHeight);
            var left = x + 14 * (hover ? PieLayout.HoverGrow : 1);
            _surface.DrawIcon(Icons.Find(icon), left, y + (h - IconSize) / 2, IconSize, ink);
            _surface.DrawText(label, left + IconSize + 10, y + (h - textHeight) / 2, TextSize, false, ink);
            if (submenu) _surface.DrawIcon(Icons.Find("right"), x + w - 28, y + (h - 14) / 2, 14, ink);
        }

        /// <summary>Above a slot in the top half, below the others, so it stays out of the ring. All in pie units.</summary>
        public void Tooltip(string text, PieShape slot)
        {
            _surface.MeasureText(text, 16, false, out var textWidth, out var textHeight);
            float w = textWidth + 28, h = textHeight + 16;
            var x = slot.X + slot.W / 2 - w / 2;
            var y = slot.Y + slot.H / 2 < 0 ? slot.Y - h - 14 : slot.Y + slot.H + 14;
            _surface.FillRect(x - 2, y - 2, w + 4, h + 4, new Rgba(255, 255, 255, 36), 14);
            _surface.FillRect(x, y, w, h, Token("balloon-bg", new Rgba(10, 20, 24, 242)), 12);
            _surface.DrawText(text, x + 14, y + 8, 16, false, Token("text", new Rgba(234, 248, 246)));
        }

        private Rgba Token(string name, Rgba fallback) =>
            _tokens != null && _tokens.TryGetValue(name, out var value) ? HtmlView.ParseColor(value) : fallback;
    }
}
