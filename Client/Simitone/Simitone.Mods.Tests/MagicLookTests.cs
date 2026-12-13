using Simitone.Mods.Sky;
using Xunit;

namespace Simitone.Mods.Tests
{
    /// <summary>The look of magical weather (.specs/features/objects, OBJ-07).</summary>
    [Trait("Req", "OBJ-07")]
    public class MagicLookTests
    {
        [Fact]
        public void NoMagicLeavesTheMistAndTheRainAsTheyWere()
        {
            Assert.Equal(((byte)205, (byte)215, (byte)220), MagicLook.Mist(0));
            Assert.Equal((byte)175, MagicLook.Blend(175, 255, 0));
        }

        [Fact]
        public void FullMagicTurnsTheMistRosyAndTheDropsTheirOwnColour()
        {
            var (r, g, b) = MagicLook.Mist(1);
            Assert.True(g < r && g < b, "rosy violet: green is the lowest");
            Assert.Equal((byte)255, MagicLook.Blend(175, 255, 1));
        }

        [Fact]
        public void DropsAreOfSeveralColours()
        {
            var seen = new System.Collections.Generic.HashSet<(byte, byte, byte)>();
            for (var x = 0; x < 1920; x += 7) seen.Add(MagicLook.Drop(x));
            Assert.True(seen.Count >= 5);
        }

        [Fact]
        public void TheMagicComesAndGoesGradually()
        {
            var a = MagicLook.Ease(0, true, 1);
            Assert.InRange(a, 0.3f, 0.5f);
            Assert.Equal(0, MagicLook.Ease(0.1f, false, 1));
            Assert.Equal(1, MagicLook.Ease(0.9f, true, 5));
        }
    }
}
