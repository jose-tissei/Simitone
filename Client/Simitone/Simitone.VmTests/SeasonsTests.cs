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
    }
}
