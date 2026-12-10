namespace Simitone.Mods
{
    /// <summary>
    /// Writes one log line per interface event and changes nothing. Only registered with -testhook -testprobe, to check
    /// that each hook fires exactly once per action.
    /// </summary>
    public class TestProbeModule : IModule
    {
        public string Id => "testprobe";

        public void Start(ModContext context)
        {
            context.Hooks.ScreenChanged(screen => context.Log("ScreenChanged " + screen.GetType().Name));
            context.Hooks.MainPanelCreated(panel => context.Log("MainPanelCreated"));
            context.Hooks.LotEntered(screen => context.Log("LotEntered"));
            context.Hooks.LotLeft(screen => context.Log("LotLeft"));
            context.Hooks.OptionsRequested(frontend => { context.Log("OptionsRequested"); return false; });
            context.Hooks.PieMenuRequested(request => { context.Log("PieMenuRequested"); return false; });
        }

        public void Stop() { }
    }
}
