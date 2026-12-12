using System;
using System.Collections.Generic;
using FSO.SimAntics;
using FSO.SimAntics.Engine;
using FSO.SimAntics.Hooks;

namespace Simitone.Mods
{
    // the engine side of the host: subscribed once, and only to the hooks some module asked for
    public partial class ModHost
    {
        internal readonly List<(IModule Module, Action<VM, uint> Handler)> Ticks = new();
        internal readonly List<(IModule Module, Action<VMContext> Handler)> Contexts = new();
        internal readonly List<(IModule Module, Action<VMStackFrame, ushort> Handler)> Subroutines = new();
        internal readonly List<(IModule Module, uint Guid, HashSet<ushort> Routines, Func<bool> When)> Skips = new();
        internal readonly List<(IModule Module, ushort Number, Action<VMStackFrame> Handler)> Routines = new();
        internal readonly List<(IModule Module, Func<List<VMPieMenuInteraction>, VMEntity, VM, VMEntity, List<VMPieMenuInteraction>> Handler)> PieMenus = new();

        private void Wire()
        {
            if (Ticks.Count > 0) VMHooks.Tick += OnTick;
            if (Contexts.Count > 0) VMHooks.ContextReady += OnContextReady;
            if (Subroutines.Count > 0) VMHooks.SubroutineCalled += OnSubroutine;
            if (Skips.Count > 0 || Routines.Count > 0) VMHooks.SubroutineSkipped = OnSkip;
            if (PieMenus.Count > 0) VMHooks.PieMenuBuilt += OnPieMenu;
            WireUI();
        }

        private void Unwire()
        {
            VMHooks.Tick -= OnTick;
            VMHooks.ContextReady -= OnContextReady;
            VMHooks.SubroutineCalled -= OnSubroutine;
            VMHooks.SubroutineSkipped = null;
            VMHooks.PieMenuBuilt -= OnPieMenu;
            UnwireUI();
            Ticks.Clear();
            Contexts.Clear();
            Subroutines.Clear();
            Skips.Clear();
            Routines.Clear();
            PieMenus.Clear();
        }

        internal void OnTick(VM vm, uint tickID)
        {
            foreach (var (module, handler) in Ticks) Dispatch(module, () => handler(vm, tickID));
        }

        internal void OnContextReady(VMContext context)
        {
            foreach (var (module, handler) in Contexts) Dispatch(module, () => handler(context));
        }

        // very frequent: the object and routine are compared before anything else is done
        internal bool OnSkip(VMStackFrame frame, ushort routine)
        {
            if (routine >= Objects.ModRoutines.First && routine <= Objects.ModRoutines.Last)
            {
                var called = false;
                foreach (var (module, number, handler) in Routines)
                {
                    if (number != routine) continue;
                    called = true;
                    Dispatch(module, () => handler(frame));
                }
                if (called) return true;
            }
            var guid = frame.Callee?.Object.OBJ.GUID;
            foreach (var (module, objectGuid, routines, when) in Skips)
            {
                if (guid != objectGuid || !routines.Contains(routine)) continue;
                var skip = false;
                Dispatch(module, () => skip = when());
                if (skip) return true;
            }
            return false;
        }

        internal void OnSubroutine(VMStackFrame frame, ushort opcode)
        {
            foreach (var (module, handler) in Subroutines) Dispatch(module, () => handler(frame, opcode));
        }

        internal List<VMPieMenuInteraction> OnPieMenu(List<VMPieMenuInteraction> menu, VMEntity target, VM vm, VMEntity caller)
        {
            foreach (var (module, handler) in PieMenus)
            {
                // a copy, so a handler that fails half way leaves no half-edited menu behind
                var copy = new List<VMPieMenuInteraction>(menu);
                Dispatch(module, () => menu = handler(copy, target, vm, caller) ?? menu);
            }
            return menu;
        }
    }
}
