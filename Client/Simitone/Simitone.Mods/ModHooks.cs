using System;
using System.Collections.Generic;
using FSO.SimAntics;
using FSO.SimAntics.Engine;

namespace Simitone.Mods
{
    /// <summary>
    /// What a module can react to. Subscribe in Start. Handlers run in module registration order, and only while the
    /// module is running: one that throws is switched off by the host (HOST-03).
    /// </summary>
    public class ModHooks
    {
        private readonly ModHost _host;
        private readonly IModule _module;

        internal ModHooks(ModHost host, IModule module)
        {
            _host = host;
            _module = module;
        }

        /// <summary>After each simulation tick.</summary>
        public void Tick(Action<VM, uint> handler) => _host.Ticks.Add((_module, handler));
        /// <summary>A lot context was created.</summary>
        public void ContextReady(Action<VMContext> handler) => _host.Contexts.Add((_module, handler));
        /// <summary>A SimAntics subroutine is about to run: the calling frame and routine number. Very frequent.</summary>
        public void SubroutineCalled(Action<VMStackFrame, ushort> handler) => _host.Subroutines.Add((_module, handler));
        /// <summary>Change an interaction list: (list, target, vm, caller). Each handler sees the previous one's result.</summary>
        public void PieMenuBuilt(Func<List<VMPieMenuInteraction>, VMEntity, VM, VMEntity, List<VMPieMenuInteraction>> handler) =>
            _host.PieMenus.Add((_module, handler));
    }
}
