using System;
using System.Collections.Generic;
using System.Linq;
using Simitone.Conversations;

namespace Simitone.Mods.Pie
{
    /// <summary>
    /// One pill-shaped slot: a face of W x H with round ends, and a "lip" of the same shape Lip pixels below it. This is
    /// both what is painted and what takes the click (PIE-02).
    /// </summary>
    public readonly struct PieShape
    {
        public readonly float X, Y, W, H, Lip;
        public PieShape(float x, float y, float w, float h, float lip) { X = x; Y = y; W = w; H = h; Lip = lip; }

        public bool Contains(float px, float py)
        {
            var r = H / 2;
            // distance to the straight core of the pill, which the lip stretches downwards
            var dx = Math.Max(Math.Max(X + r - px, px - (X + W - r)), 0);
            var dy = Math.Max(Math.Max(Y + r - py, py - (Y + H - r + Lip)), 0);
            return dx * dx + dy * dy <= r * r;
        }
    }

    /// <summary>Where the slots of one pie level are, relative to the clicked point. No game types: unit-testable.</summary>
    public class PieLayout
    {
        /// <summary>The slot index of the back button in the middle of a submenu.</summary>
        public const int Back = -1;
        public const float SlotHeight = 48, MinWidth = 96, Lip = 4;
        public const float HoverGrow = 1.08f, HoverLift = 3, HoverLip = 7;
        private const float RadiusX = 235, RadiusY = 128, Margin = 10;

        private readonly (float X, float Y, float W)[] _slots;
        private readonly float? _backWidth;

        public int Count => _slots.Length;
        public bool HasBack => _backWidth != null;
        /// <summary>Vertical radius of the ellipse the slots sit on, for drawing it.</summary>
        public float RingRadiusY { get; }

        /// <param name="widths">Width of each slot, clockwise from the top.</param>
        /// <param name="backWidth">Width of the back button, or null at the top level.</param>
        public PieLayout(IReadOnlyList<float> widths, float? backWidth)
        {
            var wide = widths.Select(w => Math.Max(w, MinWidth)).ToArray();
            _backWidth = backWidth == null ? null : Math.Max(backWidth.Value, MinWidth);
            PieStyle.Orbit(wide, SlotHeight, _backWidth != null, _backWidth ?? 0, RadiusX, RadiusY, Margin, out var cx, out var cy);
            _slots = wide.Select((w, i) => (cx[i], cy[i], w)).ToArray();
            RingRadiusY = wide.Length > 0 ? -cy[0] : RadiusY;
        }

        /// <summary>The shape of a slot (or <see cref="Back"/>) as painted, grown and lifted when it is the hovered one.</summary>
        public PieShape Shape(int slot, bool hovered)
        {
            var (x, y, width) = slot == Back ? (0f, 0f, _backWidth.Value) : _slots[slot];
            var grow = hovered ? HoverGrow : 1f;
            float w = width * grow, h = SlotHeight * grow;
            return new PieShape(x - w / 2, y - h / 2 - (hovered ? HoverLift : 0), w, h, hovered ? HoverLip : Lip);
        }

        /// <summary>
        /// The slot under a point, or null. The hovered slot is painted grown and on top of the others, so it is asked
        /// first; a hovered shape always covers its resting one, so hovering cannot flicker at the edge.
        /// </summary>
        public int? HitTest(float px, float py, int? hovered)
        {
            if (hovered != null && Exists(hovered.Value) && Shape(hovered.Value, true).Contains(px, py)) return hovered;
            if (HasBack && Shape(Back, false).Contains(px, py)) return Back;
            for (var i = 0; i < Count; i++)
                if (Shape(i, false).Contains(px, py)) return i;
            return null;
        }

        private bool Exists(int slot) => slot == Back ? HasBack : slot >= 0 && slot < Count;
    }
}
