using System.Linq;
using Simitone.Mods.Seasons;
using Xunit;

namespace Simitone.Mods.Tests
{
    /// <summary>The seasons calendar and forecast (.specs/features/seasons).</summary>
    public class SeasonsTests
    {
        private static HouseholdCalendar Calendar(int length = 7) => HouseholdCalendar.Begin(HouseholdCalendar.DayNumber(1997, 6, 1), 4242, length);

        [Fact, Trait("Req", "SEAS-01")]
        public void ItStartsOnAMondayInSpringAndFollowsTheGamesDays()
        {
            var calendar = Calendar();
            var start = calendar.Anchor;
            Assert.Equal("Monday, Spring day 1", calendar.At(start).ToString());
            Assert.Equal("Sunday, Spring day 7", calendar.At(start + 6).ToString());
            Assert.Equal("Monday, Summer day 1", calendar.At(start + 7).ToString());
            Assert.True(calendar.At(start + 5).Weekend);
            Assert.False(calendar.At(start + 4).Weekend);
            Assert.Equal(Season.Spring, calendar.At(start + 28).Season); // a year is four seasons
            Assert.Equal(Season.Winter, calendar.At(start - 1).Season);  // and it runs backwards too
            Assert.Equal(6, calendar.At(start - 1).Weekday);
            // the game's months have 30 days, then the next month
            Assert.Equal(calendar.Anchor + 30, HouseholdCalendar.DayNumber(1997, 7, 1));
        }

        [Theory, Trait("Req", "SEAS-02")]
        [InlineData(7), InlineData(14), InlineData(28)]
        public void ChangingTheSeasonLengthKeepsTheSeasonAndTheWeekday(int length)
        {
            var calendar = Calendar(7);
            var today = calendar.Anchor + 7 * 2 + 4; // autumn day 5, a Friday
            var before = calendar.At(today);
            calendar.ChangeSeasonLength(today, length);
            var after = calendar.At(today);
            Assert.Equal(before.Season, after.Season);
            Assert.Equal(before.Weekday, after.Weekday);
            Assert.Equal(length, after.DaysInSeason);
            Assert.Equal(5, after.DayOfSeason);
            Assert.Equal(Season.Winter, calendar.At(today + length - 4).Season);
        }

        [Fact, Trait("Req", "SEAS-02")]
        public void ALongerDayOfSeasonIsClampedToAShorterSeason()
        {
            var calendar = Calendar(28);
            var today = calendar.Anchor + 28 + 20; // summer day 21
            calendar.ChangeSeasonLength(today, 7);
            var after = calendar.At(today);
            Assert.Equal(Season.Summer, after.Season);
            Assert.Equal(7, after.DayOfSeason);
        }

        [Fact, Trait("Req", "SEAS-04")]
        public void TheForecastIsTheSameEveryTimeAndTomorrowDoesNotChange()
        {
            var a = Calendar();
            var b = Calendar();
            var start = a.Anchor;
            foreach (var day in Enumerable.Range(start, 60))
                foreach (var part in new[] { DayPart.Night, DayPart.Morning, DayPart.Afternoon, DayPart.Evening })
                    Assert.Equal(Forecast.For(a, day, part).ToString(), Forecast.For(b, day, part).ToString());
            // another seed gives other weather
            var other = Calendar();
            other.WeatherSeed = 1;
            Assert.NotEqual(
                string.Join(",", Enumerable.Range(start, 60).Select(d => Forecast.For(a, d, DayPart.Morning))),
                string.Join(",", Enumerable.Range(start, 60).Select(d => Forecast.For(other, d, DayPart.Morning))));
        }

        [Fact, Trait("Req", "SEAS-05")]
        public void SnowNeedsFrostAndEachSeasonHasItsOwnWeather()
        {
            var calendar = Calendar(28);
            var start = calendar.Anchor;
            var bySeason = new System.Collections.Generic.Dictionary<Season, System.Collections.Generic.List<Conditions>>();
            for (var day = start; day < start + 28 * 4 * 6; day++)
                foreach (DayPart part in System.Enum.GetValues(typeof(DayPart)))
                {
                    var c = Forecast.For(calendar, day, part);
                    if (c.Weather == Weather.Snow || c.Weather == Weather.Blizzard) Assert.True(c.Celsius <= 1, c.ToString());
                    var season = calendar.At(day).Season;
                    if (!bySeason.ContainsKey(season)) bySeason[season] = new System.Collections.Generic.List<Conditions>();
                    bySeason[season].Add(c);
                }
            Assert.DoesNotContain(bySeason[Season.Summer], c => c.Weather == Weather.Snow || c.Weather == Weather.Blizzard);
            Assert.DoesNotContain(bySeason[Season.Spring], c => c.Weather == Weather.Snow || c.Weather == Weather.Blizzard);
            Assert.Contains(bySeason[Season.Winter], c => c.Weather == Weather.Snow);
            Assert.Contains(bySeason[Season.Summer], c => c.Weather == Weather.Thunderstorm);
            Assert.True(bySeason[Season.Summer].Average(c => c.Celsius) > bySeason[Season.Winter].Average(c => c.Celsius) + 15);
            Assert.True(bySeason[Season.Autumn].Count(c => c.Weather == Weather.Fog) > bySeason[Season.Summer].Count(c => c.Weather == Weather.Fog));
        }
    }
}
