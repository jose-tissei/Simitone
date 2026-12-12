using System;
using System.Collections.Generic;
using System.Linq;
using FSO.Content;
using FSO.Files.Formats.IFF.Chunks;
using FSO.LotView.Model;
using FSO.SimAntics;
using FSO.SimAntics.Model;
using Simitone.Mods;
using Xunit;

namespace Simitone.VmTests
{
    /// <summary>An object made by the kit shows its interactions, and picking one runs the module's routine (OBJ-04).</summary>
    [Collection("vm")]
    public class ObjectKitVmTests
    {
        private readonly VmFixture _fixture;
        public ObjectKitVmTests(VmFixture fixture) => _fixture = fixture;

        private sealed class Probe : IModule
        {
            public readonly List<(ushort Routine, uint Callee, bool CallerIsSim)> Calls = new();
            public string Id => "kitprobe";
            public void Start(ModContext context)
            {
                context.Hooks.Routine(ModObjectFiles.LookRoutine, f => Calls.Add((ModObjectFiles.LookRoutine, f.Callee.Object.OBJ.GUID, f.Caller is VMAvatar)));
                context.Hooks.Routine(ModObjectFiles.PokeRoutine, f => Calls.Add((ModObjectFiles.PokeRoutine, f.Callee.Object.OBJ.GUID, f.Caller is VMAvatar)));
            }
            public void Stop() { }
        }

        private static VMEntity PutNear(VM vm, VMAvatar sim)
        {
            var group = vm.Context.CreateObjectInstance(ModObjectFiles.KitGuid, LotTilePos.OUT_OF_WORLD, Direction.NORTH);
            var last = VMPlacementError.Success;
            for (var r = 2; r < 12; r++)
                for (var dx = -r; dx <= r; dx++)
                    for (var dy = -r; dy <= r; dy++)
                    {
                        var at = LotTilePos.FromBigTile((short)(sim.Position.TileX + dx), (short)(sim.Position.TileY + dy), sim.Position.Level);
                        if (vm.Context.GetRoomAt(at) != vm.Context.GetRoomAt(sim.Position)) continue;
                        last = group.ChangePosition(at, Direction.SOUTH, vm.Context, VMPlaceRequestFlags.Default).Status;
                        if (last == VMPlacementError.Success) return group.BaseObject;
                    }
            throw new InvalidOperationException("nowhere to put it: " + last);
        }

        [SkippableFact, Trait("Req", "OBJ-04")]
        public void PickingAnInteractionRunsTheModRoutine()
        {
            Skip.IfNot(_fixture.SkipReason == null, _fixture.SkipReason);
            var probe = new Probe();
            var log = new List<string>();
            var host = new ModHost(new ModsConfig(), log.Add);
            host.Register(probe);
            host.Start();
            try
            {
                var vm = _fixture.LoadHouse(5);
                var sim = vm.Entities.OfType<VMAvatar>().First(s => !s.IsPet);
                var thing = PutNear(vm, sim);
                Assert.Equal(new[] { "Look", "Poke" }, thing.TreeTable.Interactions
                    .Select(e => thing.TreeTableStrings.GetString((int)e.TTAIndex, STRLangCode.EnglishUS)).ToArray());

                foreach (var queued in sim.Thread.Queue.ToList()) sim.Thread.CancelAction(queued.UID);
                var wanted = thing.TreeTable.Interactions
                    .Where(e => thing.TreeTableStrings.GetString((int)e.TTAIndex, STRLangCode.EnglishUS) == "Poke")
                    .Select(e => thing.GetAction((int)e.TTAIndex, sim, vm.Context, false))
                    .First(a => a != null && sim.Thread.CheckAction(a) != null);
                sim.Thread.EnqueueAction(wanted);
                for (var i = 0; i < 600 && probe.Calls.Count == 0; i++)
                {
                    vm.Tick();
                    if (vm.SpeedMultiplier <= 0 && vm.GlobalBlockingDialog == null) vm.SpeedMultiplier = 1;
                }

                Assert.True(!log.Any(l => l.StartsWith("ModHost fault")), string.Join(" | ", log));
                var call = Assert.Single(probe.Calls);
                Assert.Equal(ModObjectFiles.PokeRoutine, call.Routine); // the one picked, not the other
                Assert.Equal(ModObjectFiles.KitGuid, call.Callee);
                Assert.True(call.CallerIsSim);
            }
            finally { host.Stop(); }
        }
    }
}
