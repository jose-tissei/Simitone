using System;
using System.Collections.Generic;
using System.Linq;
using FSO.SimAntics;
using Simitone.Mods;
using Xunit;

public class HookDispatchTests
{
    private class Module : IModule
    {
        private readonly Action<ModContext> _start;
        public Module(string id, Action<ModContext> start) { Id = id; _start = start; }
        public string Id { get; }
        public void Start(ModContext context) => _start(context);
        public void Stop() { }
    }

    private static VMPieMenuInteraction Item(string name) => new VMPieMenuInteraction { Name = name };

    // these call the host's handlers directly: the engine events are static and the vm tests cover the wiring
    [Fact]
    [Trait("Req", "HOST-02")]
    public void PieHandlersRunInOrderAndAFailingOneLeavesNoTrace()
    {
        var host = new ModHost(new ModsConfig(), _ => { });
        host.Register(new Module("a", c => c.Hooks.PieMenuBuilt((menu, t, vm, caller) => { menu.Add(Item("a")); return menu; })));
        host.Register(new Module("bad", c => c.Hooks.PieMenuBuilt((menu, t, vm, caller) => { menu.Clear(); throw new InvalidOperationException(); })));
        host.Register(new Module("b", c => c.Hooks.PieMenuBuilt((menu, t, vm, caller) => menu.Append(Item("b")).ToList())));
        host.Start();
        try
        {
            var original = new List<VMPieMenuInteraction> { Item("game") };
            var shown = host.OnPieMenu(original, null, null, null);
            Assert.Equal(new[] { "game", "a", "b" }, shown.Select(i => i.Name));
            Assert.Single(original);
            Assert.Equal(new[] { "a", "b" }, host.Running);
        }
        finally { host.Stop(); }
    }

    [Fact]
    [Trait("Req", "HOST-03")]
    public void ARequestFallsBackToTheGameWhenNobodyTakesIt()
    {
        var asked = new List<string>();
        var host = new ModHost(new ModsConfig(), _ => { });
        host.Register(new Module("bad", c => c.Hooks.PieMenuRequested(r => { asked.Add("bad"); throw new InvalidOperationException(); })));
        host.Register(new Module("no", c => c.Hooks.PieMenuRequested(r => { asked.Add("no"); return false; })));
        host.Start();
        try
        {
            Assert.False(host.OnPieRequest(null));
            Assert.Equal(new[] { "bad", "no" }, asked);
        }
        finally { host.Stop(); }
    }

    [Fact]
    [Trait("Req", "HOST-02")]
    public void TheFirstModuleThatTakesARequestWins()
    {
        var asked = new List<string>();
        var host = new ModHost(new ModsConfig(), _ => { });
        foreach (var id in new[] { "first", "second" })
            host.Register(new Module(id, c => c.Hooks.OptionsRequested(f => { asked.Add(c.ToString()); return true; })));
        host.Start();
        try
        {
            Assert.True(host.OnOptionsRequest(null));
            Assert.Single(asked);
        }
        finally { host.Stop(); }
    }

    [Fact]
    [Trait("Req", "HOST-03")]
    public void ATickHandlerThatThrowsIsNotCalledAgain()
    {
        var calls = 0;
        var good = 0;
        var host = new ModHost(new ModsConfig(), _ => { });
        host.Register(new Module("bad", c => c.Hooks.Tick((vm, id) => { calls++; throw new InvalidOperationException(); })));
        host.Register(new Module("good", c => c.Hooks.Tick((vm, id) => good++)));
        host.Start();
        try
        {
            host.OnTick(null, 1);
            host.OnTick(null, 2);
            Assert.Equal(1, calls);
            Assert.Equal(2, good);
        }
        finally { host.Stop(); }
    }
}
