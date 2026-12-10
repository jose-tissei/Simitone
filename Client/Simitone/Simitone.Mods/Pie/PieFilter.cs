using System.Collections.Generic;
using System.Linq;
using FSO.SimAntics;
using FSO.SimAntics.Model;
using Simitone.Conversations;

namespace Simitone.Mods.Pie
{
    /// <summary>
    /// What an adult sees on another adult: one "Talk" bubble, the romantic actions under "Romance", the rest as the game
    /// made it (PIE-04). Children, pets, objects and the Sim itself are left alone.
    /// </summary>
    public static class PieFilter
    {
        public static List<VMPieMenuInteraction> Apply(List<VMPieMenuInteraction> menu, VMEntity target, VM vm, VMEntity caller)
        {
            if (!(target is VMAvatar other) || !(caller is VMAvatar self) || !IsAdult(other) || !IsAdult(self)) return menu;
            var names = menu.Select(i => i.Name ?? "").ToList();
            return PieMenuLogic.Filter(names, true, true, ReferenceEquals(other, self))
                .Select(entry => Renamed(menu[entry.OriginalIndex], entry.DisplayName))
                .ToList();
        }

        private static bool IsAdult(VMAvatar sim) => !sim.IsPet && sim.GetPersonData(VMPersonDataVariable.PersonsAge) >= 18;

        private static VMPieMenuInteraction Renamed(VMPieMenuInteraction source, string name) =>
            source.Name == name ? source : new VMPieMenuInteraction
            {
                Name = name,
                ID = source.ID,
                Param0 = source.Param0,
                Entry = source.Entry,
                Score = source.Score,
                Callee = source.Callee,
                Global = source.Global,
                MotiveAdChanges = source.MotiveAdChanges,
            };
    }
}
