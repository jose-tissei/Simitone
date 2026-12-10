using System;

namespace Simitone.Mods
{
    /// <summary>Fails on purpose when it starts. Only registered with -testhook -testfault, to check fault isolation in the game.</summary>
    public class TestFaultModule : IModule
    {
        public string Id => "testfault";
        public void Start(ModContext context) => throw new InvalidOperationException("test fault (-testfault)");
        public void Stop() { }
    }
}
