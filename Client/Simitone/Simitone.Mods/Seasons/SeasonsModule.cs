using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using FSO.SimAntics;

namespace Simitone.Mods.Seasons
{
    /// <summary>
    /// A calendar and a forecast for each household (.specs/features/seasons): weekday, season and the weather to come, kept
    /// in seasons.json beside the other settings. It only knows the day; what the weather does to the world is for the
    /// modules that read it.
    /// </summary>
    public class SeasonsModule : IModule
    {
        private const int LookEveryTicks = 30;

        private readonly ModSettings _settings;
        private readonly string _folder;
        private Dictionary<int, HouseholdCalendar> _houses;
        private ModContext _context;
        private int _ticks;
        private int _lastDay = -1;
        private int _lastHouse = -1;
        private bool _weekend;

        // the street portal object that sends the carpool and the school bus, and its routines that do it
        internal const uint PortalCarGuid = 0x865A6812;
        // warn/fire people who miss work, warnings for car pools, school bus schedule, lower grades, set car type, create car
        internal static readonly ushort[] WeekdayOnly = { 4126, 4125, 4115, 4117, 4107, 4106 };

        /// <param name="folder">Where seasons.json lives; null keeps nothing between runs.</param>
        public SeasonsModule(ModSettings settings, string folder = null)
        {
            _settings = settings;
            _folder = folder;
        }

        public string Id => "seasons";

        public bool Running => _context != null;

        /// <summary>The day on the loaded lot, or null with no lot or the switch off.</summary>
        public CalendarDay? Today { get; private set; }

        /// <summary>The weather for the part of the day it is now.</summary>
        public Conditions? Now { get; private set; }

        /// <summary>The household whose calendar this is (the lot's house number).</summary>
        public int House => _lastHouse;

        /// <summary>The day changed (also when a lot was loaded).</summary>
        public event Action<CalendarDay> DayChanged;

        public void Start(ModContext context)
        {
            _context = context;
            _houses = Load();
            context.Hooks.Tick((vm, _) => OnTick(vm));
            context.Hooks.SkipRoutines(PortalCarGuid, WeekdayOnly, () => _weekend);
        }

        public void Stop()
        {
            _context = null;
            Today = null;
            Now = null;
            _weekend = false;
            _lastDay = _lastHouse = -1;
        }

        /// <summary>The calendar of a house, as kept now; null before it was first seen.</summary>
        public HouseholdCalendar CalendarOf(int house) => _houses != null && _houses.TryGetValue(house, out var c) ? c : null;

        /// <summary>Tomorrow's, or any day's, weather for a part of its day.</summary>
        public Conditions? Forecast(int daysAhead, DayPart part)
        {
            var calendar = CalendarOf(_lastHouse);
            return Today == null || calendar == null ? null : Seasons.Forecast.For(calendar, Today.Value.DayNumber + daysAhead, part);
        }

        public static DayPart PartOf(int hour) => hour < 6 ? DayPart.Night : hour < 12 ? DayPart.Morning : hour < 18 ? DayPart.Afternoon : hour < 22 ? DayPart.Evening : DayPart.Night;

        private void OnTick(VM vm)
        {
            if (vm == null || !vm.Ready) return;
            if (!_settings.Seasons)
            {
                Today = null;
                Now = null;
                _weekend = false;
                _lastDay = -1;
                return;
            }
            if (_ticks++ % LookEveryTicks != 0 && Today != null) return;

            var clock = vm.Context.Clock;
            var house = vm.TS1State?.CurrentFamily?.HouseNumber ?? 0;
            var day = HouseholdCalendar.DayNumber(clock.Year, clock.Month, clock.DayOfMonth);

            if (!_houses.TryGetValue(house, out var calendar))
            {
                calendar = HouseholdCalendar.Begin(day, new Random().Next(), _settings.SeasonDays);
                _houses[house] = calendar;
                Save();
                _context.Log($"house {house}: calendar begins, {calendar.SeasonLength}-day seasons");
            }
            else if (calendar.SeasonLength != _settings.SeasonDays)
            {
                calendar.ChangeSeasonLength(day, _settings.SeasonDays);
                Save();
            }

            Today = calendar.At(day);
            Now = Seasons.Forecast.For(calendar, day, PartOf(clock.Hours));
            _weekend = Today.Value.Weekend && _settings.WeekendsOff;
            if (day != _lastDay || house != _lastHouse)
            {
                _lastDay = day;
                _lastHouse = house;
                _context.Log($"house {house}: {Today.Value}, {Now.Value}");
                DayChanged?.Invoke(Today.Value);
            }
        }

        /// <summary>The snow kept for a house (0 when none was).</summary>
        public float SnowOf(int house) => CalendarOf(house)?.Snow ?? 0f;

        /// <summary>Keep how much snow lies at a house; written only when it changed noticeably.</summary>
        public void RememberSnow(int house, float amount)
        {
            var calendar = CalendarOf(house);
            if (calendar == null || System.Math.Abs(calendar.Snow - amount) < 0.02f) return;
            calendar.Snow = amount;
            Save();
        }

        private string Path_ => _folder == null ? null : Path.Combine(_folder, "seasons.json");

        private Dictionary<int, HouseholdCalendar> Load()
        {
            var houses = new Dictionary<int, HouseholdCalendar>();
            if (Path_ == null || !File.Exists(Path_)) return houses;
            var saved = JsonSerializer.Deserialize<Dictionary<string, HouseholdCalendar>>(File.ReadAllText(Path_));
            foreach (var pair in saved ?? new Dictionary<string, HouseholdCalendar>()) houses[int.Parse(pair.Key)] = pair.Value;
            return houses;
        }

        private void Save()
        {
            if (Path_ == null) return;
            var all = new Dictionary<string, HouseholdCalendar>();
            foreach (var pair in _houses) all[pair.Key.ToString()] = pair.Value;
            File.WriteAllText(Path_, JsonSerializer.Serialize(all, new JsonSerializerOptions { WriteIndented = true }));
        }
    }
}
