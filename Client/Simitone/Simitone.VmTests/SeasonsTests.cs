using System.IO;
using System.Linq;
using FSO.SimAntics;
using Simitone.Mods;
using Simitone.Mods.Seasons;
using Xunit;

namespace Simitone.VmTests
{
    /// <summary>Each household keeps its own calendar, which follows the game's days (.specs/features/seasons).</summary>
    [Collection("vm")]
    public class SeasonsVmTests
    {
        private readonly VmFixture _fixture;
        public SeasonsVmTests(VmFixture fixture) => _fixture = fixture;

        private static void RunTo(VM vm, System.Func<bool> done, int limit = 120000)
        {
            for (var i = 0; i < limit && !done(); i++)
            {
                vm.Tick();
                if (vm.SpeedMultiplier <= 0 && vm.GlobalBlockingDialog == null) vm.SpeedMultiplier = 1;
            }
        }

        private (ModHost host, SeasonsModule module) Start(ModSettings settings, string folder)
        {
            var host = new ModHost(new ModsConfig(), _ => { });
            var module = new SeasonsModule(settings, folder);
            host.Register(module);
            host.Start();
            return (host, module);
        }

        [SkippableFact, Trait("Req", "SEAS-01"), Trait("Req", "SEAS-03"), Trait("Req", "SEAS-07")]
        public void ACalendarFollowsTheDaysIsKeptAndIsPerHouse()
        {
            Skip.IfNot(_fixture.SkipReason == null, _fixture.SkipReason);
            var folder = Directory.CreateTempSubdirectory("simitone-seasons-").FullName;
            try
            {
                var settings = new ModSettings();
                var (host, module) = Start(settings, folder);
                int day0, house;
                try
                {
                    var vm = _fixture.LoadHouse(5);
                    var sim = vm.Entities.OfType<VMAvatar>().First(a => !a.IsPet);
                    vm.OnDialog += info => vm.SendCommand(new FSO.SimAntics.NetPlay.Model.Commands.VMNetDialogResponseCmd { ActorUID = sim.PersistID, ResponseCode = 0, ResponseText = "" });
                    vm.Tick();
                    Assert.NotNull(module.Today);
                    Assert.Equal("Monday, Spring day 1", module.Today.ToString());
                    day0 = module.Today.Value.DayNumber;
                    house = module.House;

                    var clock = vm.Context.Clock;
                    var startDay = clock.DayOfMonth;
                    RunTo(vm, () => clock.DayOfMonth != startDay);
                    vm.Tick(); vm.Tick(); RunTo(vm, () => module.Today.Value.DayNumber != day0, 40);
                    Assert.True(clock.DayOfMonth != startDay, $"the day never passed: {clock.DayOfMonth}/{clock.Month} {clock.Hours}h speed {vm.SpeedMultiplier}");
                    Assert.Equal("Tuesday, Spring day 2", module.Today.ToString());
                    Assert.NotNull(module.Now);
                }
                finally { host.Stop(); }

                // a new run reads the same calendar, and the forecast it gives is the same
                var reread = Start(settings, folder);
                try
                {
                    var calendar = reread.module.CalendarOf(house);
                    Assert.NotNull(calendar);
                    Assert.Equal(day0, calendar.Anchor);
                    Assert.Equal(7, calendar.SeasonLength);
                    var vm = _fixture.LoadHouse(5);
                    vm.Tick();
                    Assert.Equal(calendar.WeatherSeed, reread.module.CalendarOf(house).WeatherSeed);
                    Assert.NotNull(reread.module.Today);

                    // another house starts its own
                    vm = _fixture.LoadHouse(7);
                    for (var i = 0; i < 40; i++) vm.Tick(); // it looks every 30 ticks
                    Assert.NotEqual(house, reread.module.House);
                    Assert.NotNull(reread.module.CalendarOf(reread.module.House));
                    Assert.NotSame(reread.module.CalendarOf(house), reread.module.CalendarOf(reread.module.House));
                }
                finally { reread.host.Stop(); }
            }
            finally { Directory.Delete(folder, true); }
        }

        [SkippableFact, Trait("Req", "SEAS-06")]
        public void SwitchedOffItDoesNothingAndWritesNothing()
        {
            Skip.IfNot(_fixture.SkipReason == null, _fixture.SkipReason);
            var folder = Directory.CreateTempSubdirectory("simitone-seasons-").FullName;
            try
            {
                var (host, module) = Start(new ModSettings { Seasons = false }, folder);
                try
                {
                    var vm = _fixture.LoadHouse(5);
                    for (var i = 0; i < 100; i++) vm.Tick();
                    Assert.Null(module.Today);
                    Assert.Empty(Directory.GetFiles(folder));
                }
                finally { host.Stop(); }
            }
            finally { Directory.Delete(folder, true); }
        }

        // from 7:00 on day 16 of the month to 9:00 the same morning: when the carpool and the school bus come
        private (bool carpool, bool bus, short performance) Morning(int weekdayOfToday, bool weekendsOff)
        {
            var folder = Directory.CreateTempSubdirectory("simitone-seasons-").FullName;
            var (host, module) = Start(new ModSettings { WeekendsOff = weekendsOff }, folder);
            try
            {
                var vm = _fixture.LoadHouse(5);
                var sim = vm.Entities.OfType<VMAvatar>().First(a => !a.IsPet);
                vm.OnDialog += info => vm.SendCommand(new FSO.SimAntics.NetPlay.Model.Commands.VMNetDialogResponseCmd { ActorUID = sim.PersistID, ResponseCode = 0, ResponseText = "" });
                for (var i = 0; i < 40; i++) vm.Tick();
                module.CalendarOf(module.House).AnchorWeekday = weekdayOfToday - (module.Today.Value.DayNumber - module.CalendarOf(module.House).Anchor);
                var worker = vm.Entities.OfType<VMAvatar>().First(a => a.GetPersonData(FSO.SimAntics.Model.VMPersonDataVariable.JobType) > 0 && !a.IsPet);
                var before = worker.GetPersonData(FSO.SimAntics.Model.VMPersonDataVariable.JobPerformance);
                var existing = vm.Entities.Select(e => e.ObjectID).ToHashSet();
                var carpool = false; var bus = false;
                var clock = vm.Context.Clock;
                RunTo(vm, () =>
                {
                    foreach (var e in vm.Entities.Where(e => !existing.Contains(e.ObjectID)))
                    {
                        carpool |= e.Object.OBJ.ChunkLabel.StartsWith("Car - Junky");
                        bus |= e.Object.OBJ.ChunkLabel.StartsWith("Car - School Bus");
                    }
                    return clock.Hours >= 10;
                });
                Assert.Equal(weekdayOfToday >= 5 && weekendsOff, module.Today.Value.Weekend && weekendsOff);
                return (carpool, bus, (short)(worker.GetPersonData(FSO.SimAntics.Model.VMPersonDataVariable.JobPerformance) - before));
            }
            finally { host.Stop(); Directory.Delete(folder, true); }
        }

        [SkippableFact, Trait("Req", "SEAS-08")]
        public void OnAWeekdayTheCarpoolAndTheBusCome()
        {
            Skip.IfNot(_fixture.SkipReason == null, _fixture.SkipReason);
            var (carpool, bus, _) = Morning(weekdayOfToday: 2, weekendsOff: true);
            Assert.True(carpool, "no carpool on a Wednesday");
            Assert.True(bus, "no school bus on a Wednesday");
        }

        [SkippableFact, Trait("Req", "SEAS-08")]
        public void OnASaturdayNeitherComesAndNobodyIsMarkedAbsent()
        {
            Skip.IfNot(_fixture.SkipReason == null, _fixture.SkipReason);
            var (carpool, bus, performance) = Morning(weekdayOfToday: 5, weekendsOff: true);
            Assert.False(carpool, "a carpool came on a Saturday");
            Assert.False(bus, "a school bus came on a Saturday");
            Assert.True(performance >= 0, $"job performance fell by {-performance} for a day off");
        }

        [SkippableFact, Trait("Req", "SEAS-08")]
        public void WithWeekendsOffSwitchedOffASaturdayIsAnyOtherDay()
        {
            Skip.IfNot(_fixture.SkipReason == null, _fixture.SkipReason);
            var (carpool, bus, _) = Morning(weekdayOfToday: 5, weekendsOff: false);
            Assert.True(carpool && bus);
        }
    }
}
