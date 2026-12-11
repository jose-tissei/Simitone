using System;
using System.Collections.Generic;
using System.Linq;
using FSO.Files.Formats.IFF.Chunks;
using FSO.LotView.Model;
using FSO.SimAntics;
using FSO.SimAntics.Model;
using Simitone.Mods;
using Simitone.Mods.Devices;
using Xunit;

namespace Simitone.VmTests
{
    /// <summary>Sims switch off the TV and the radio when they are done with them (the "switchoff" module).</summary>
    [Collection("vm")]
    public class SwitchOffTests
    {
        private readonly VmFixture _fixture;
        public SwitchOffTests(VmFixture fixture) => _fixture = fixture;

        // a family that stays home; the TV or jukebox is bought for the test
        private const short House = 5;
        private const uint Tv = 0xC192DACC, Jukebox = 0x29CB5A51;

        [SkippableTheory]
        [InlineData(Tv, "Watch TV")]
        [InlineData(Jukebox, "Dance")]
        public void ASimWhoStopsUsingItSwitchesItOff(uint thing, string use) => Use(thing, use, on: true, (leftOn, log) =>
            {
            Assert.False(leftOn, $"still on. Log: {string.Join(" | ", log)}");
            Assert.Contains(log, l => l.Contains("switches off")); // by the module, not by the game
        });

        [SkippableFact]
        public void SwitchedOffItIsLeftAsItIs() => Use(Tv, "Watch TV", on: false, (leftOn, _) => Assert.True(leftOn));

        [SkippableFact]
        public void WhatThePlayerTurnedOnStaysOn() => Use(Jukebox, null, on: true, (leftOn, log) =>
            Assert.True(leftOn, string.Join(" | ", log)));

        private static VMEntity PutNear(VM vm, uint guid, VMAvatar sim)
        {
            var group = vm.Context.CreateObjectInstance(guid, LotTilePos.OUT_OF_WORLD, Direction.NORTH);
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

        private void Use(uint guid, string use, bool on, Action<bool, List<string>> check)
        {
            Skip.IfNot(_fixture.SkipReason == null, _fixture.SkipReason);
            var log = new List<string>();
            var host = new ModHost(new ModsConfig(), log.Add);
            var settings = new ModSettings { SwitchOff = on };
            host.Register(new SwitchOffModule(settings));
            host.Start();
            try
            {
                var vm = _fixture.LoadHouse(House);
                var sim = vm.Entities.OfType<VMAvatar>().First(s => !s.IsPet && s.GetPersonData(VMPersonDataVariable.PersonsAge) >= 18);
                var thing = PutNear(vm, guid, sim);
                bool IsOn() => SwitchOffModule.TurnOff(vm, sim, thing.MultitileGroup) != null;
                bool Doing() => sim.Thread.ActiveAction?.Callee?.MultitileGroup == thing.MultitileGroup;
                void Tick(int limit, Func<bool> until)
                {
                    for (var i = 0; i < limit && !until(); i++)
                    {
                        vm.Tick();
                        if (vm.SpeedMultiplier <= 0 && vm.GlobalBlockingDialog == null) vm.SpeedMultiplier = 1;
                    }
                }
                bool Queued(string name) => sim.Thread.Queue.Any(q => q.Callee?.MultitileGroup == thing.MultitileGroup && q.Name == name);
                void Order(string name)
                {
                    foreach (var queued in sim.Thread.Queue.ToList()) sim.Thread.CancelAction(queued.UID);
                    var action = thing.TreeTable.Interactions
                        .Where(e => thing.TreeTableStrings.GetString((int)e.TTAIndex, STRLangCode.EnglishUS) == name)
                        .Select(e => thing.GetAction((int)e.TTAIndex, sim, vm.Context, false))
                        .First(a => a != null && sim.Thread.CheckAction(a) != null);
                    sim.Thread.EnqueueAction(action);
                }
                string State() => $"on={IsOn()} queue=[{string.Join(",", sim.Thread.Queue.Select(q => q.Name))}] at {sim.Position.TileX},{sim.Position.TileY}. Log: {string.Join(" | ", log)}";

                Order("Turn On");
                Tick(3000, () => IsOn() && !Queued("Turn On"));
                Assert.True(IsOn(), "it never came on: " + State());
                if (use != null)
                {
                    Order(use);
                    Tick(3000, () => Doing());
                    Assert.True(Doing(), $"never got to {use}: " + State());
                    Tick(100, () => false);
                    foreach (var queued in sim.Thread.Queue.Where(q => q.Callee?.MultitileGroup == thing.MultitileGroup).ToList())
                        sim.Thread.CancelAction(queued.UID);
                }
                Tick(1500, () => !IsOn());

                Assert.True(!log.Any(l => l.StartsWith("ModHost fault")), string.Join(" | ", log));
                check(IsOn(), log);
            }
            finally { host.Stop(); }
        }
    }
}
