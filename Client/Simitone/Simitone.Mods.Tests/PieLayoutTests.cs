using System;
using System.Collections.Generic;
using System.Linq;
using Simitone.Mods.Pie;
using Xunit;

[Trait("Req", "PIE-02")]
public class PieLayoutTests
{
    public static IEnumerable<object[]> Menus() =>
        from count in Enumerable.Range(1, 10)
        from back in new[] { false, true }
        select new object[] { count, back };

    private static PieLayout Layout(int count, bool back) =>
        new PieLayout(Enumerable.Range(0, count).Select(i => 80f + i * 37 % 220).ToArray(), back ? 120f : (float?)null);

    private static IEnumerable<int> Slots(PieLayout layout) =>
        Enumerable.Range(0, layout.Count).Concat(layout.HasBack ? new[] { PieLayout.Back } : new int[0]);

    // the middle of each side of the painted pill, a hair inside and a hair outside
    private static IEnumerable<(float X, float Y, bool Inside)> Edges(PieShape s)
    {
        float cx = s.X + s.W / 2, cy = s.Y + (s.H + s.Lip) / 2, bottom = s.Y + s.H + s.Lip, right = s.X + s.W;
        const float d = 0.5f;
        yield return (cx, s.Y + d, true);
        yield return (cx, s.Y - d, false);
        yield return (cx, bottom - d, true);
        yield return (cx, bottom + d, false);
        yield return (s.X + d, cy, true);
        yield return (s.X - d, cy, false);
        yield return (right - d, cy, true);
        yield return (right + d, cy, false);
    }

    [Theory]
    [MemberData(nameof(Menus))]
    public void TheClickAreaIsThePaintedShapeAtRest(int count, bool back)
    {
        var layout = Layout(count, back);
        foreach (var slot in Slots(layout))
            foreach (var (x, y, inside) in Edges(layout.Shape(slot, false)))
                Assert.Equal(inside ? slot : (int?)null, layout.HitTest(x, y, null));
    }

    [Theory]
    [MemberData(nameof(Menus))]
    public void TheClickAreaOfTheHoveredSlotIsItsGrownShape(int count, bool back)
    {
        var layout = Layout(count, back);
        foreach (var slot in Slots(layout))
            foreach (var (x, y, inside) in Edges(layout.Shape(slot, true)))
            {
                var hit = layout.HitTest(x, y, slot);
                if (inside) Assert.Equal(slot, hit);
                else Assert.NotEqual(slot, hit);
            }
    }

    [Theory]
    [MemberData(nameof(Menus))]
    public void RestingSlotsNeverOverlapAndHoveringCoversTheRestingShape(int count, bool back)
    {
        var layout = Layout(count, back);
        var slots = Slots(layout).ToList();
        foreach (var slot in slots)
        {
            var rest = layout.Shape(slot, false);
            var grown = layout.Shape(slot, true);
            for (var x = rest.X; x <= rest.X + rest.W; x += 3)
                for (var y = rest.Y; y <= rest.Y + rest.H + rest.Lip; y += 3)
                {
                    if (!rest.Contains(x, y)) continue;
                    Assert.True(grown.Contains(x, y), $"slot {slot} flickers at {x},{y}");
                    Assert.DoesNotContain(slots, other => other != slot && layout.Shape(other, false).Contains(x, y));
                }
        }
    }

    [Fact]
    public void TheCornersOfAPillAreNotClickable()
    {
        var shape = Layout(4, false).Shape(0, false);
        Assert.False(shape.Contains(shape.X + 1, shape.Y + 1));
        Assert.False(shape.Contains(shape.X + shape.W - 1, shape.Y + 1));
    }
}
