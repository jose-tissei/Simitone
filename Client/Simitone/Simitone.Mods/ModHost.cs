using System;
using System.Collections.Generic;
using System.Linq;

namespace Simitone.Mods
{
    /// <summary>
    /// The one place that knows the modules. Starts them in registration order (HOST-01), leaves a disabled one
    /// completely unstarted (HOST-04) and logs the state of each.
    /// </summary>
    public class ModHost
    {
        private readonly List<IModule> _modules = new List<IModule>();
        private readonly List<IModule> _running = new List<IModule>();
        private readonly Action<string> _log;
        private bool _started;

        public ModsConfig Config { get; }
        public IEnumerable<string> Running => _running.Select(m => m.Id);

        public ModHost(ModsConfig config, Action<string> log)
        {
            Config = config;
            _log = log;
        }

        public void Log(string message) => _log(message);

        public void Register(IModule module)
        {
            if (_started) throw new InvalidOperationException("modules are registered before Start");
            if (_modules.Any(m => m.Id.Equals(module.Id, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException($"module '{module.Id}' is registered twice");
            _modules.Add(module);
        }

        public void Start()
        {
            if (_started) throw new InvalidOperationException("ModHost already started");
            _started = true;
            Log($"ModHost start: {_modules.Count} module(s)");
            foreach (var module in _modules)
            {
                var enabled = Config.IsEnabled(module.Id);
                Log($"module {module.Id}: {(enabled ? "on" : "off")}");
                if (!enabled) continue;
                module.Start(new ModContext(this, module));
                _running.Add(module);
            }
        }

        public void Stop()
        {
            for (var i = _running.Count - 1; i >= 0; i--) _running[i].Stop();
            _running.Clear();
        }
    }
}
