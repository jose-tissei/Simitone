using System;
using System.Collections.Generic;
using System.Linq;
using FSO.Files.Formats.IFF.Chunks;
using FSO.LotView.Model;
using FSO.SimAntics;
using FSO.SimAntics.Engine;
using FSO.SimAntics.Entities;
using FSO.SimAntics.Model;

namespace Simitone.Mods.Devices
{
    /// <summary>
    /// A Sim who stops using the TV, the radio or another electronic thing switches it off, unless someone else is using it
    /// or about to. The order goes to the front of the Sim's queue, where the player can see and cancel it. What the player
    /// switched on by hand ("Turn On") stays on.
    /// </summary>
    public class SwitchOffModule : IModule
    {
        private const int Electronics = 8; // the catalog's function flag; lamps are lighting and are left to the game

        private readonly ModSettings _settings;
        private readonly Dictionary<VMMultitileGroup, short> _users = new();
        private ModContext _context;
        private VM _vm;

        public SwitchOffModule(ModSettings settings) => _settings = settings;

        public string Id => "switchoff";

        public bool Running => _context != null;

        public void Start(ModContext context)
        {
            _context = context;
            // every tick: the order has to be in the queue before the Sim gets going with the next thing
            context.Hooks.Tick((vm, _) => OnTick(vm));
        }

        public void Stop()
        {
            _context = null;
            _users.Clear();
            _vm = null;
        }

        private void OnTick(VM vm)
        {
            if (vm == null || !vm.Ready) return;
            if (vm != _vm || !_settings.SwitchOff)
            {
                _users.Clear();
                _vm = vm;
                if (!_settings.SwitchOff) return;
            }

            var kept = new HashSet<VMMultitileGroup>(); // used now, or in someone's queue
            foreach (var sim in vm.Entities.OfType<VMAvatar>())
            {
                var thread = sim.Thread;
                if (thread == null) continue;
                for (var i = 0; i < thread.Queue.Count; i++)
                {
                    var action = thread.Queue[i];
                    if (!(action.Callee is VMGameObject device) || !IsElectronic(device)) continue;
                    var name = Name(device, action.InteractionNumber);
                    if (name == "Turn Off" || (name == "Turn On" && action.Priority >= (short)VMQueuePriority.UserDriven)) continue;
                    kept.Add(device.MultitileGroup);
                    if (i == thread.ActiveQueueBlock) _users[device.MultitileGroup] = sim.ObjectID;
                }
            }

            foreach (var left in _users.Where(u => !kept.Contains(u.Key)).ToList())
            {
                _users.Remove(left.Key);
                if (vm.GetObjectById(left.Value) is VMAvatar sim && !sim.Dead && sim.Position != LotTilePos.OUT_OF_WORLD)
                    SwitchOff(vm, sim, left.Key);
            }
        }

        private void SwitchOff(VM vm, VMAvatar sim, VMMultitileGroup device)
        {
            var action = TurnOff(vm, sim, device);
            if (action == null) return; // already off, broken or gone
            action.Flags |= TTABFlags.FSOPushHead;
            sim.Thread.EnqueueAction(action);
            _context.Log($"{sim.Name} switches off {action.Callee.Object.OBJ.ChunkLabel}");
        }

        /// <summary>The thing's "Turn Off" as <paramref name="sim"/> could order it now; null when it cannot be.</summary>
        public static VMQueuedAction TurnOff(VM vm, VMAvatar sim, VMMultitileGroup device)
        {
            foreach (var part in device.Objects.OfType<VMGameObject>())
            {
                if (part.Dead || part.TreeTable == null) continue;
                foreach (var entry in part.TreeTable.Interactions)
                {
                    if (Name(part, (int)entry.TTAIndex) != "Turn Off") continue;
                    var action = part.GetAction((int)entry.TTAIndex, sim, vm.Context, false);
                    // the object's own test says whether it is on
                    if (action != null && sim.Thread.CheckAction(action) != null) return action;
                }
            }
            return null;
        }

        private static bool IsElectronic(VMGameObject thing) => (thing.Object.OBJ.FunctionFlags & Electronics) != 0;

        // the English name, whatever language the game is in; the number is the interaction's TTA index
        private static string Name(VMEntity thing, int interaction) =>
            interaction < 0 ? null : thing.TreeTableStrings?.GetString(interaction, STRLangCode.EnglishUS);
    }
}
