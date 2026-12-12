using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FSO.Content;
using FSO.Files.Formats.IFF.Chunks;
using FSO.LotView.Model;
using FSO.SimAntics;
using FSO.SimAntics.Model;
using Simitone.Mods;
using Simitone.Mods.Seasons;
using Xunit;

namespace Simitone.VmTests
{
    /// <summary>The weather station, an object made with the object kit, shows the home's forecast (OBJ-05).</summary>
    [Collection("vm")]
    public class WeatherStationTests
    {
        private readonly VmFixture _fixture;
        public WeatherStationTests(VmFixture fixture) => _fixture = fixture;

        [SkippableFact, Trait("Req", "OBJ-05")]
        public void TheStationIsInTheCatalogAndShowsTodaysAndTomorrowsForecast()
        {
            Skip.IfNot(_fixture.SkipReason == null, _fixture.SkipReason);
            var item = Content.Get().WorldCatalog.GetItemByGUID(WeatherStation.Guid);
            Assert.NotNull(item);
            Assert.Equal("Weather Station", item.Value.Name);

            var shown = new List<(string Title, string Text)>();
            var folder = Directory.CreateTempSubdirectory("simitone-station-").FullName;
            var host = new ModHost(new ModsConfig(), _ => { });
            var seasons = new SeasonsModule(new ModSettings(), folder);
            host.Register(seasons);
            host.Register(new WeatherStation(seasons, (t, m) => shown.Add((t, m))));
            host.Start();
            try
            {
                var vm = _fixture.LoadHouse(5);
                vm.Tick();
                var sim = vm.Entities.OfType<VMAvatar>().First(s => !s.IsPet);
                var thing = Put(vm, sim);
                foreach (var label in new[] { "Forecast: today", "Forecast: tomorrow" })
                {
                    foreach (var queued in sim.Thread.Queue.ToList()) sim.Thread.CancelAction(queued.UID);
                    var before = shown.Count;
                    var action = thing.TreeTable.Interactions
                        .Where(e => thing.TreeTableStrings.GetString((int)e.TTAIndex, STRLangCode.EnglishUS) == label)
                        .Select(e => thing.GetAction((int)e.TTAIndex, sim, vm.Context, false))
                        .First(a => a != null && sim.Thread.CheckAction(a) != null);
                    sim.Thread.EnqueueAction(action);
                    for (var i = 0; i < 600 && shown.Count == before; i++)
                    {
                        vm.Tick();
                        if (vm.SpeedMultiplier <= 0 && vm.GlobalBlockingDialog == null) vm.SpeedMultiplier = 1;
                    }
                }
                Assert.Equal(2, shown.Count);
                Assert.StartsWith("Today: night ", shown[0].Text);
                Assert.StartsWith("Tomorrow: night ", shown[1].Text);
                Assert.Equal("Weather station", shown[0].Title);
            }
            finally { host.Stop(); }
        }

        private static VMEntity Put(VM vm, VMAvatar sim)
        {
            var group = vm.Context.CreateObjectInstance(WeatherStation.Guid, LotTilePos.OUT_OF_WORLD, Direction.NORTH);
            for (var r = 2; r < 12; r++)
                for (var dx = -r; dx <= r; dx++)
                    for (var dy = -r; dy <= r; dy++)
                    {
                        var at = LotTilePos.FromBigTile((short)(sim.Position.TileX + dx), (short)(sim.Position.TileY + dy), sim.Position.Level);
                        if (vm.Context.GetRoomAt(at) != vm.Context.GetRoomAt(sim.Position)) continue;
                        if (group.ChangePosition(at, Direction.SOUTH, vm.Context, VMPlaceRequestFlags.Default).Status == VMPlacementError.Success)
                            return group.BaseObject;
                    }
            throw new InvalidOperationException("nowhere to put it");
        }
    }
}
