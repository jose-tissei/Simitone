using Simitone.Mods.Seasons;
using Simitone.Mods.Sky;
using Xunit;

namespace Simitone.Mods.Tests
{
    /// <summary>Snow lies on the lawn after it snows and melts when it warms (SEAS-11).</summary>
    [Trait("Req", "SEAS-11")]
    public class SnowCoverTests
    {
        private static void Run(SnowCover s, float seconds, Weather w, int celsius)
        {
            for (var t = 0f; t < seconds; t += 0.1f) s.Update(0.1f, w, celsius);
        }

        [Fact]
        public void SnowBuildsUpAndStaysWhileItFreezes()
        {
            var s = new SnowCover();
            Run(s, 30, Weather.Snow, -3);
            Assert.InRange(s.Amount, 0.4f, 0.6f);
            Run(s, 200, Weather.Clear, -2);
            Assert.InRange(s.Amount, 0.4f, 0.6f);
            Run(s, 60, Weather.Blizzard, -5);
            Assert.Equal(1f, s.Amount);
        }

        [Fact]
        public void ItMeltsWhenWarmAndFasterInRain()
        {
            var dry = new SnowCover(); var wet = new SnowCover();
            Run(dry, 120, Weather.Blizzard, -3); Run(wet, 120, Weather.Blizzard, -3);
            Run(dry, 100, Weather.Clear, 1); Run(wet, 100, Weather.Rain, 1);
            Assert.True(dry.Amount < 1f && dry.Amount > 0f);
            Assert.True(wet.Amount < dry.Amount);
            Run(dry, 3000, Weather.Clear, 20);
            Assert.Equal(0f, dry.Amount);
        }

        [Fact]
        public void TheSnowIsKeptWithTheCalendarAndOldFilesHaveNone()
        {
            var calendar = HouseholdCalendar.Begin(100, 7);
            calendar.Snow = 0.6f;
            var back = System.Text.Json.JsonSerializer.Deserialize<HouseholdCalendar>(System.Text.Json.JsonSerializer.Serialize(calendar));
            Assert.Equal(0.6f, back.Snow);
            var old = System.Text.Json.JsonSerializer.Deserialize<HouseholdCalendar>("{\"SeasonLength\":7,\"Anchor\":1,\"AnchorWeekday\":0,\"WeatherSeed\":3}");
            Assert.Equal(0f, old.Snow);
        }

        [Fact]
        public void SummerRainNeverLeavesSnow()
        {
            var s = new SnowCover();
            Run(s, 100, Weather.Snow, 15); // can't happen in a forecast, but it must not stick
            Assert.Equal(0f, s.Amount);
        }
    }
}
