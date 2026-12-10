using System;
using System.Collections.Generic;
using System.Linq;

namespace Simitone.Mods
{
    /// <summary>
    /// The one place that knows the modules. Starts them in registration order (HOST-01), leaves a disabled one
    /// completely unstarted (HOST-04) and logs the state of each.
    /// </summary>
    public partial class ModHost
    {
        private readonly List<IModule> _modules = new List<IModule>();
        private readonly List<IModule> _running = new List<IModule>();
        private readonly Action<string> _log;
        private readonly Action<string> _notify;
        private bool _started;

        public ModsConfig Config { get; }
        public IEnumerable<string> Running => _running.Select(m => m.Id);

        public PageHost Pages { get; }

        /// <param name="notify">Shows a message to the player.</param>
        /// <param name="game">What a pausing page changes; null when there is no game (tests).</param>
        public ModHost(ModsConfig config, Action<string> log, Action<string> notify = null, IGameState game = null)
        {
            Pages = new PageHost(this, game);
            Config = config;
            _log = log;
            _notify = notify ?? (_ => { });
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
                _running.Add(module);
                Dispatch(module, () => module.Start(new ModContext(this, module)));
            }
            Wire();
        }

        /// <summary>
        /// Every call into a module goes through here (HOST-03). If it throws, that module is switched off, the stack is
        /// logged and the player is told; the game and the other modules carry on.
        /// </summary>
        /// <returns>true when the action ran to the end; false when it threw or the module is not running.</returns>
        public bool Dispatch(IModule module, Action action)
        {
            if (!_running.Contains(module)) return false;
            var error = Attempt(action);
            if (error == null) return true;
            Fault(module, error);
            return false;
        }

        private void Fault(IModule module, Exception error)
        {
            // false: it already faulted further down the same call
            if (!_running.Remove(module)) return;
            Log($"ModHost fault: module {module.Id} turned off: {error}");
            Pages.CloseOwnedBy(module);
            var stopError = Attempt(module.Stop);
            if (stopError != null) Log($"module {module.Id} also failed to stop: {stopError}");
            var noticeError = Attempt(() => _notify($"The {module.Id} mod was turned off after an error. Details are in mods.log."));
            if (noticeError != null) Log($"could not show the notice: {noticeError}");
        }

        internal void Detach(IModule owner, IPage page)
        {
            var error = Attempt(page.Detach);
            if (error == null) return;
            Log($"module {owner.Id} failed to close a page: {error}");
            // while the module is still running this is a fault like any other
            Dispatch(owner, () => throw new InvalidOperationException("a page did not close", error));
        }

        // the one try/catch for module code; Caught keeps the exception for the caller to report
        private static Exception Attempt(Action action)
        {
            Exception error = null;
            try { action(); }
            catch (Exception e) { ModHost.Caught(e, out error); }
            return error;
        }

        private static void Caught(Exception e, out Exception error) => error = e;

        public void Stop()
        {
            Unwire();
            foreach (var module in _running.AsEnumerable().Reverse().ToList()) Dispatch(module, module.Stop);
            _running.Clear();
        }
    }
}
