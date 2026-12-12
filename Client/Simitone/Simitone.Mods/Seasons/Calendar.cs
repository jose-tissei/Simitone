using System;

namespace Simitone.Mods.Seasons
{
    public enum Season { Spring, Summer, Autumn, Winter }

    /// <summary>One day of a household's calendar.</summary>
    public readonly struct CalendarDay
    {
        public CalendarDay(int dayNumber, int weekday, Season season, int dayOfSeason, int daysInSeason)
        {
            DayNumber = dayNumber; Weekday = weekday; Season = season; DayOfSeason = dayOfSeason; DaysInSeason = daysInSeason;
        }

        /// <summary>Days since year 0 of the game's clock (12 months of 30 days).</summary>
        public int DayNumber { get; }
        /// <summary>0 Monday .. 6 Sunday.</summary>
        public int Weekday { get; }
        public Season Season { get; }
        /// <summary>1-based.</summary>
        public int DayOfSeason { get; }
        public int DaysInSeason { get; }
        public bool Weekend => Weekday >= 5;
        public string WeekdayName => Names[Weekday];
        public override string ToString() => $"{WeekdayName}, {Season} day {DayOfSeason}";

        private static readonly string[] Names = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };
    }

    /// <summary>
    /// One household's calendar: which game day was spring day 1 and a Monday, how long a season lasts, and the seed its
    /// weather is drawn from. Everything else follows from the game's own clock.
    /// </summary>
    public class HouseholdCalendar
    {
        public static readonly int[] SeasonLengths = { 7, 14, 28 };

        public int SeasonLength { get; set; } = 7;
        /// <summary>The day number that is spring day 1.</summary>
        public int Anchor { get; set; }
        /// <summary>The weekday (0 = Monday) of the anchor day.</summary>
        public int AnchorWeekday { get; set; }
        public int WeatherSeed { get; set; }
        /// <summary>How much snow lay on the lawn when last seen, 0..1.</summary>
        public float Snow { get; set; }

        /// <summary>The game's date as a running day number.</summary>
        public static int DayNumber(int year, int month, int dayOfMonth) => (year * 12 + (month - 1)) * 30 + (dayOfMonth - 1);

        public static HouseholdCalendar Begin(int today, int seed, int seasonLength = 7) =>
            new HouseholdCalendar { Anchor = today, AnchorWeekday = 0, WeatherSeed = seed, SeasonLength = seasonLength };

        public CalendarDay At(int dayNumber)
        {
            var since = dayNumber - Anchor;
            var inYear = Mod(since, SeasonLength * 4);
            return new CalendarDay(dayNumber, Mod(since + AnchorWeekday, 7), (Season)(inYear / SeasonLength), inYear % SeasonLength + 1, SeasonLength);
        }

        /// <summary>A new season length that keeps today in the same season, on the same day or the last one of it.</summary>
        public void ChangeSeasonLength(int today, int length)
        {
            if (length == SeasonLength) return;
            var now = At(today);
            SeasonLength = length;
            Anchor = today - ((int)now.Season * length + Math.Min(now.DayOfSeason - 1, length - 1));
            // the weekday of the anchor follows from today's weekday, which must not change
            AnchorWeekday = Mod(now.Weekday - (today - Anchor), 7);
        }

        private static int Mod(int value, int by) => ((value % by) + by) % by;
    }
}
