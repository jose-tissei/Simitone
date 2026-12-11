using System;
using System.Linq;
using FSO.LotView.Model;
using FSO.SimAntics;
using FSO.SimAntics.Model;
using Simitone.Mods;
using Simitone.Mods.Seasons;
using Simitone.Mods.Sky;
using Xunit;

namespace Simitone.VmTests
{
    /// <summary>A Sim outdoors in the rain gets wet and loses comfort; with the switch off nothing happens (SEAS-10).</summary>
    [Collection("vm")]
    public class WeatherEffectsVmTests
    {
        private readonly VmFixture _fixture;
        public WeatherEffectsVmTests(VmFixture fixture) => _fixture = fixture;

        private int Run(bool effects, out int comfortBefore, out int comfortAfter)
        {
            var settings = new ModSettings { WeatherEffects = effects };
            var host = new ModHost(new ModsConfig(), _ => { });
            var seasons = new SeasonsModule(settings, null);
            var weather = new WeatherModule(settings, seasons) { Force = Weather.Rain };
            var exposure = new ExposureModule(settings, weather, seasons);
            host.Register(seasons); host.Register(weather); host.Register(exposure);
            host.Start();
            try
            {
                var vm = _fixture.LoadHouse(5);
                vm.Tick();
                var sim = vm.Entities.OfType<VMAvatar>().First(a => !a.IsPet);
                var placed = false;
                for (short x = 1; x < 60 && !placed; x++)
                    for (short y = 1; y < 60 && !placed; y++)
                    {
                        var at = LotTilePos.FromBigTile(x, y, 1);
                        var room = vm.Context.GetRoomAt(at);
                        var data = vm.Context.Architecture.RoomData;
                        if (room == 0 || room >= data.Count || !data[room].IsOutside) continue;
                        placed = sim.SetPosition(at, Direction.NORTH, vm.Context).Status == VMPlacementError.Success;
                    }
                Assert.True(placed, "no outdoor tile");
                sim.SetMotiveData(VMMotive.Comfort, 80);
                comfortBefore = sim.GetMotiveData(VMMotive.Comfort);
                var wet = 0;
                for (var i = 0; i < 400; i++)
                {
                    vm.Tick();
                    wet = Math.Max(wet, exposure.Of(sim.ObjectID).Wet);
                }
                comfortAfter = sim.GetMotiveData(VMMotive.Comfort);
                return wet;
            }
            finally { host.Stop(); }
        }

        [SkippableFact, Trait("Req", "SEAS-10")]
        public void OutdoorsInTheRainASimGetsWetAndUncomfortable()
        {
            Skip.IfNot(_fixture.SkipReason == null, _fixture.SkipReason);
            var wet = Run(true, out var before, out var after);
            Assert.True(wet >= Exposure.Soaked, $"wet only {wet}");
            Assert.True(after < before, $"comfort {before} -> {after}");
        }

        [SkippableFact, Trait("Req", "SEAS-10")]
        public void WithTheSwitchOffNothingHappens()
        {
            Skip.IfNot(_fixture.SkipReason == null, _fixture.SkipReason);
            Assert.Equal(0, Run(false, out _, out _));
        }
    }
}
