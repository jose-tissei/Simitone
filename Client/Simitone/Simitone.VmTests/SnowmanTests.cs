using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FSO.Files.Formats.IFF.Chunks;
using FSO.LotView.Model;
using FSO.SimAntics;
using FSO.SimAntics.Model;
using Simitone.Mods;
using Simitone.Mods.Seasons;
using Simitone.Mods.Sky;
using Xunit;

namespace Simitone.VmTests
{
    /// <summary>A snowman can be admired and knocked down, and melts when the snow is gone (OBJ-06).</summary>
    [Collection("vm")]
    public class SnowmanTests
    {
        private readonly VmFixture _fixture;
        public SnowmanTests(VmFixture fixture) => _fixture = fixture;

        private static VMEntity Put(VM vm, VMAvatar sim)
        {
            var group = vm.Context.CreateObjectInstance(Snowman.Guid, LotTilePos.OUT_OF_WORLD, Direction.NORTH);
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

        private static int Count(VM vm) => vm.Entities.Count(e => e is VMGameObject && e.Object.OBJ.GUID == Snowman.Guid);

        private void Run(Weather weather, Action<VM, VMAvatar, VMEntity, Func<string, bool>> check)
        {
            Skip.IfNot(_fixture.SkipReason == null, _fixture.SkipReason);
            var settings = new ModSettings();
            var seasons = new SeasonsModule(settings, Directory.CreateTempSubdirectory("simitone-snowman-").FullName);
            var weatherModule = new WeatherModule(settings, seasons) { Force = weather };
            var log = new List<string>();
            var host = new ModHost(new ModsConfig(), log.Add);
            host.Register(seasons); host.Register(weatherModule); host.Register(new Snowman(weatherModule));
            host.Start();
            try
            {
                var vm = _fixture.LoadHouse(5);
                vm.Tick();
                var sim = vm.Entities.OfType<VMAvatar>().First(s => !s.IsPet);
                var thing = Put(vm, sim);
                Assert.Equal(1, Count(vm));
                bool Order(string label)
                {
                    foreach (var queued in sim.Thread.Queue.ToList()) sim.Thread.CancelAction(queued.UID);
                    var action = thing.TreeTable.Interactions
                        .Where(e => thing.TreeTableStrings.GetString((int)e.TTAIndex, STRLangCode.EnglishUS) == label)
                        .Select(e => thing.GetAction((int)e.TTAIndex, sim, vm.Context, false))
                        .First(a => a != null && sim.Thread.CheckAction(a) != null);
                    sim.Thread.EnqueueAction(action);
                    return true;
                }
                check(vm, sim, thing, Order);
                Assert.True(!log.Any(l => l.StartsWith("ModHost fault")), string.Join(" | ", log));
            }
            finally { host.Stop(); }
        }

        private static void Tick(VM vm, int n, Func<bool> until = null)
        {
            for (var i = 0; i < n && (until == null || !until()); i++)
            {
                vm.Tick();
                if (vm.SpeedMultiplier <= 0 && vm.GlobalBlockingDialog == null) vm.SpeedMultiplier = 1;
            }
        }

        [SkippableFact, Trait("Req", "OBJ-06")]
        public void ItMeltsWhenThereIsNoSnow() => Run(Weather.Clear, (vm, sim, thing, order) =>
        {
            Tick(vm, 400, () => Count(vm) == 0);
            Assert.Equal(0, Count(vm));
        });

        [SkippableFact, Trait("Req", "OBJ-06")]
        public void ItStaysWhileSnowLies() => Run(Weather.Snow, (vm, sim, thing, order) =>
        {
            Tick(vm, 450);
            Assert.Equal(1, Count(vm));
        });

        [SkippableFact, Trait("Req", "OBJ-06")]
        public void AdmiringItCheersASimUp() => Run(Weather.Snow, (vm, sim, thing, order) =>
        {
            sim.SetMotiveData(VMMotive.Fun, 0);
            order("Admire");
            Tick(vm, 600, () => sim.GetMotiveData(VMMotive.Fun) >= Snowman.FunGain - 5); // it decays a little as it rises
            Assert.True(sim.GetMotiveData(VMMotive.Fun) >= Snowman.FunGain - 5, $"fun {sim.GetMotiveData(VMMotive.Fun)}");
        });

        [SkippableFact, Trait("Req", "OBJ-06")]
        public void KnockingItDownRemovesIt() => Run(Weather.Snow, (vm, sim, thing, order) =>
        {
            order("Knock down");
            Tick(vm, 600, () => Count(vm) == 0);
            Assert.Equal(0, Count(vm));
        });
    }
}
