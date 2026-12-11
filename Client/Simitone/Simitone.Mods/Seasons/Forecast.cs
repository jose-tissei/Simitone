using System;

namespace Simitone.Mods.Seasons
{
    public enum Weather { Clear, Cloudy, Rain, Thunderstorm, Hail, Snow, Blizzard, Fog }

    public enum DayPart { Night, Morning, Afternoon, Evening }

    public readonly struct Conditions
    {
        public Conditions(Weather weather, int celsius) { Weather = weather; Celsius = celsius; }
        public Weather Weather { get; }
        public int Celsius { get; }
        public override string ToString() => $"{Weather}, {Celsius} °C";
    }

    /// <summary>
    /// What the weather will be: drawn from the household's seed and the day alone, so asking again, or asking about
    /// tomorrow, always gives the same answer.
    /// </summary>
    public static class Forecast
    {
        // percent: clear, cloudy, rain, thunderstorm, hail, snow, blizzard, fog (each row adds up to 100)
        private static readonly int[][] Mix =
        {
            new[] { 30, 25, 30, 5, 2, 0, 0, 8 },    // spring
            new[] { 50, 20, 12, 14, 2, 0, 0, 2 },   // summer
            new[] { 20, 30, 30, 3, 2, 0, 0, 15 },   // autumn
            new[] { 15, 25, 7, 0, 0, 35, 8, 10 },   // winter
        };

        private static readonly int[] BaseCelsius = { 12, 25, 9, -3 };

        public static Conditions For(HouseholdCalendar calendar, int dayNumber, DayPart part)
        {
            var day = calendar.At(dayNumber);
            var season = (int)day.Season;
            var temperature = BaseCelsius[season] + (int)Math.Round((Unit(calendar.WeatherSeed, dayNumber, 1) - 0.5) * 10)
                + (part == DayPart.Night ? -4 : part == DayPart.Afternoon ? 2 : 0);

            // the day has one weather; some parts of it differ
            var weather = Pick(Mix[season], Unit(calendar.WeatherSeed, dayNumber, 2));
            if (Unit(calendar.WeatherSeed, dayNumber, 10 + (int)part) > 0.65)
                weather = Pick(Mix[season], Unit(calendar.WeatherSeed, dayNumber, 20 + (int)part));

            // snow needs frost; rain at that temperature is just rain
            if (temperature > 1 && weather == Weather.Snow) weather = Weather.Rain;
            if (temperature > 1 && weather == Weather.Blizzard) weather = Weather.Rain;
            return new Conditions(weather, temperature);
        }

        private static Weather Pick(int[] mix, double roll)
        {
            var at = roll * 100;
            for (var i = 0; i < mix.Length; i++)
            {
                if (at < mix[i]) return (Weather)i;
                at -= mix[i];
            }
            return Weather.Clear;
        }

        // a stable number in [0, 1) for (seed, day, what)
        private static double Unit(int seed, int day, int what)
        {
            unchecked
            {
                var x = (ulong)(uint)seed * 0x9E3779B97F4A7C15UL + (ulong)(uint)day * 0xBF58476D1CE4E5B9UL + (ulong)what * 0x94D049BB133111EBUL;
                x ^= x >> 30; x *= 0xBF58476D1CE4E5B9UL;
                x ^= x >> 27; x *= 0x94D049BB133111EBUL;
                x ^= x >> 31;
                return (x >> 11) / (double)(1UL << 53);
            }
        }
    }
}
