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
        }

        public ModHooks Hooks { get; }

        public ModsConfig Config => _host.Config;

        public void Log(string message) => _host.Log($"[{_module.Id}] {message}");
    }
}
