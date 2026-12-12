using System;
using System.Collections.Generic;
using FSO.SimAntics;
using FSO.Client.UI.Framework;
using FSO.SimAntics.Engine;
using Simitone.Client.Hooks;
using Simitone.Client.UI.Panels;
using Simitone.Client.UI.Screens;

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
        /// <summary>
        /// Skip these routines of the object with this GUID while <paramref name="when"/> says so: the call then simply
        /// returns true and none of it runs.
        /// </summary>
        public void SkipRoutines(uint objectGuid, ushort[] routines, Func<bool> when) =>
            _host.Skips.Add((_module, objectGuid, new HashSet<ushort>(routines), when));
        /// <summary>
        /// A routine a script can call: when SimAntics reaches a call to this number (see <see cref="Objects.ModRoutines"/>)
        /// the handler runs with the calling frame (Caller is the Sim, Callee the object) and the call ends as true.
        /// </summary>
        public void Routine(ushort number, Action<VMStackFrame> handler) => _host.Routines.Add((_module, number, handler));
        /// <summary>Change an interaction list: (list, target, vm, caller). Each handler sees the previous one's result.</summary>
        public void PieMenuBuilt(Func<List<VMPieMenuInteraction>, VMEntity, VM, VMEntity, List<VMPieMenuInteraction>> handler) =>
            _host.PieMenus.Add((_module, handler));

        /// <summary>The player asked for a pie menu. Return true to show your own instead of the game's.</summary>
        public void PieMenuRequested(Func<PieRequest, bool> handler) => _host.PieRequests.Add((_module, handler));
        /// <summary>The player asked for Options. Return true to show your own instead of the game's.</summary>
        public void OptionsRequested(Func<UISimitoneFrontend, bool> handler) => _host.OptionRequests.Add((_module, handler));
        public void MainPanelCreated(Action<UIMainPanel> handler) => _host.MainPanels.Add((_module, handler));
        public void ScreenChanged(Action<UIScreen> handler) => _host.Screens.Add((_module, handler));
        public void LotEntered(Action<TS1GameScreen> handler) => _host.LotsEntered.Add((_module, handler));
        public void LotLeft(Action<TS1GameScreen> handler) => _host.LotsLeft.Add((_module, handler));
    }
}
