using System.Linq;

namespace Simitone.Mods.Seasons
{
    /// <summary>The forecast of a day in words, for the Options page and the weather station.</summary>
    public static class ForecastText
    {
        private static readonly DayPart[] Parts = { DayPart.Night, DayPart.Morning, DayPart.Afternoon, DayPart.Evening };

        // e.g. "Today: night Fog 8°, morning Rain 12°, afternoon Cloudy 15°, evening Clear 11°"; "" with no calendar
        public static string Describe(SeasonsModule seasons, int daysAhead)
        {
            if (seasons?.Today == null) return "";
            return (daysAhead == 0 ? "Today: " : "Tomorrow: ") + string.Join(", ", Parts.Select(p =>
                seasons.Forecast(daysAhead, p) is Conditions c ? $"{p.ToString().ToLowerInvariant()} {c.Weather} {c.Celsius}°" : ""));
        }
    }
}
