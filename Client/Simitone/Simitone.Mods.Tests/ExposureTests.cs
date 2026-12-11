using Simitone.Mods.Seasons;
using Simitone.Mods.Sky;
using Xunit;

namespace Simitone.Mods.Tests
{
    /// <summary>What the weather does to a Sim (.specs/features/seasons, SEAS-10).</summary>
    [Trait("Req", "SEAS-10")]
    public class ExposureTests
    {
        private static Exposure Run(Exposure e, bool outdoors, Conditions c, int ticks)
        {
            for (var i = 0; i < ticks; i++) e.Step(outdoors, c);
            return e;
        }

        [Fact]
        public void ClearWeatherNeverWetsAnyone()
        {
            var e = Run(default, true, new Conditions(Weather.Clear, 20), 5000);
            Assert.Equal(0, e.Wet);
            Assert.Equal(0, e.ComfortLoss(true, new Conditions(Weather.Clear, 20)));
        }

        [Fact]
        public void RainSoaksAndIndoorsDries()
        {
            var rain = new Conditions(Weather.Rain, 15);
            var e = Run(default, true, rain, 300);
            Assert.True(e.IsSoaked);
            Assert.Equal(1, e.ComfortLoss(false, rain));
            e = Run(e, false, rain, 300);
            Assert.Equal(0, e.Wet);
        }

        [Fact]
        public void ALongSoakingInTheColdMakesYouIllButInSummerItDoesNot()
        {
            var cold = Run(default, true, new Conditions(Weather.Rain, 5), 600);
            Assert.True(cold.Ill > 0);
            var warm = Run(default, true, new Conditions(Weather.Rain, 25), 600);
            Assert.Equal(0, warm.Ill);
        }

        [Fact]
        public void IllnessPassesAndFrostChillsEvenWhenDry()
        {
            var e = Run(default, true, new Conditions(Weather.Blizzard, -5), 600);
            Assert.True(e.Ill > 0);
            e = Run(e, false, new Conditions(Weather.Clear, 20), Exposure.IllTicks + 5);
            Assert.Equal(0, e.Ill);
            Assert.Equal(1, default(Exposure).ComfortLoss(true, new Conditions(Weather.Clear, -3)));
        }
    }
}
