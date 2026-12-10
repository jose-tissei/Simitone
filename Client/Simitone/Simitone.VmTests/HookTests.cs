using System;
using System.Collections.Generic;
using System.Linq;
using FSO.SimAntics;
using FSO.SimAntics.Hooks;
using Simitone.Mods;
using Xunit;

namespace Simitone.VmTests
{
    /// <summary>The engine hooks, through ModHost, on the Newbie lot (HOST-02).</summary>
    [Collection("vm")]
    public class HookTests
    {
        private readonly VmFixture _fixture;
        public HookTests(VmFixture fixture) => _fixture = fixture;

        private class Probe : IModule
        {
            public int Ticks, Contexts, Subroutines, PieMenus;
            public VM TickVm, PieVm;
            public VMEntity PieTarget, PieCaller;
            public bool FailOnTick;
            public string Id => "probe";
            public void Start(ModContext context)
            {
                context.Hooks.Tick((vm, id) => { Ticks++; TickVm = vm; if (FailOnTick) throw new InvalidOperationException("probe"); });
                context.Hooks.ContextReady(c => { if (c.Globals != null) Contexts++; });
                context.Hooks.SubroutineCalled((frame, opcode) => { if (frame?.Caller != null && opcode >= 256) Subroutines++; });
                context.Hooks.PieMenuBuilt((menu, target, vm, caller) =>
                {
                    PieMenus++; PieTarget = target; PieVm = vm; PieCaller = caller;
                    menu.Add(new VMPieMenuInteraction { Name = "added by probe" });
                    return menu;
                });
            }
            public void Stop() { }
        }

        private static ModHost Start(Probe probe)
        {
            var host = new ModHost(new ModsConfig(), _ => { });
            host.Register(probe);
            host.Start();
            return host;
        }

        [SkippableFact]
        [Trait("Req", "HOST-02")]
        public void EveryVmHookReachesAModule()
        {
            Skip.IfNot(_fixture.SkipReason == null, _fixture.SkipReason);
            var probe = new Probe();
            var host = Start(probe);
            try
            {
                var vm = _fixture.LoadHouse(7);
                Assert.True(probe.Contexts > 0, "ContextReady");
                var before = probe.Ticks;
                for (var i = 0; i < 300; i++) vm.Tick();
                Assert.Equal(300, probe.Ticks - before);
                Assert.Same(vm, probe.TickVm);
                Assert.True(probe.Subroutines > 0, "SubroutineCalled");

                var sims = vm.Entities.OfType<VMAvatar>().ToList();
                var menu = sims[1].GetPieMenu(vm, sims[0], false, true);
                Assert.Equal(1, probe.PieMenus);
                Assert.Same(sims[1], probe.PieTarget);
                Assert.Same(sims[0], probe.PieCaller);
                Assert.Same(vm, probe.PieVm);
                Assert.Equal("added by probe", menu.Last().Name);
            }
            finally { host.Stop(); }
        }

        [SkippableFact]
        [Trait("Req", "HOST-04")]
        public void ADisabledModuleLeavesTheEngineUntouched()
        {
            Skip.IfNot(_fixture.SkipReason == null, _fixture.SkipReason);
            var probe = new Probe();
            var host = new ModHost(ModsConfig.Parse(new[] { "[modules]", "probe=off" }), _ => { });
            host.Register(probe);
            host.Start();
            try
            {
                var vm = _fixture.LoadHouse(7);
                vm.Tick();
                Assert.Equal(0, probe.Ticks + probe.Contexts + probe.Subroutines);
                Assert.Null(VMHooks.PieMenuBuilt);
            }
            finally { host.Stop(); }
        }

        [SkippableFact]
        [Trait("Req", "HOST-03")]
        public void TheLotKeepsRunningWhenAModuleThrows()
        {
            Skip.IfNot(_fixture.SkipReason == null, _fixture.SkipReason);
            var probe = new Probe { FailOnTick = true };
            var host = Start(probe);
            try
            {
                var vm = _fixture.LoadHouse(7);
                var clock = (vm.Context.Clock.Hours, vm.Context.Clock.Minutes);
                for (var i = 0; i < 300; i++) vm.Tick();
                Assert.Equal(1, probe.Ticks);
                Assert.Empty(host.Running);
                Assert.NotEqual(clock, (vm.Context.Clock.Hours, vm.Context.Clock.Minutes));
            }
            finally { host.Stop(); }
        }

        // the hooks must not change the simulation: same seed, same result with and without a listening module
        [SkippableFact]
        [Trait("Req", "HOST-02")]
        public void ListeningDoesNotChangeTheSimulation()
        {
            Skip.IfNot(_fixture.SkipReason == null, _fixture.SkipReason);
            var alone = Run();
            Assert.DoesNotContain("seed 12345", alone); // the run used randomness, so the comparison means something
            var host = Start(new Probe());
            try { Assert.Equal(alone, Run()); }
            finally { host.Stop(); }
        }

        private List<string> Run()
        {
            var vm = _fixture.LoadHouse(7);
            vm.Context.RandomSeed = 12345;
            for (var i = 0; i < 600; i++) vm.Tick();
            return vm.Entities.Select(e => $"{e.ObjectID} {e.Position.x},{e.Position.y},{e.Position.Level} {e.Thread?.Stack.Count}")
                .Append($"seed {vm.Context.RandomSeed}").ToList();
        }
    }
}
