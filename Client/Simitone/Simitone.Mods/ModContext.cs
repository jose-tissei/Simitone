namespace Simitone.Mods
{
    /// <summary>What one module gets from the host.</summary>
    public class ModContext
    {
        private readonly ModHost _host;
        private readonly IModule _module;

        internal ModContext(ModHost host, IModule module)
        {
            _host = host;
            _module = module;
            Hooks = new ModHooks(host, module);
            Pages = new ModPages(host.Pages, module);
        }

        public ModPages Pages { get; }

        public ModHooks Hooks { get; }

        public ModsConfig Config => _host.Config;

        /// <summary>For the module's own UI callbacks: runs the action under the same fault isolation as a hook.</summary>
        public void Run(System.Action action) => _host.Dispatch(_module, action);

        public void Log(string message) => _host.Log($"[{_module.Id}] {message}");
    }
}
