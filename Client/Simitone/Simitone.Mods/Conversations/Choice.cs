using FSO.SimAntics;
using FSO.SimAntics.Engine;
using FSO.SimAntics.Model;
using FSO.SimAntics.Primitives;

namespace Simitone.Mods.Conversations
{
    /// <summary>
    /// A blocking dialog of up to three buttons on the engine's own path: the clock stops, a click answers it, and 0, 1 or 2
    /// arrives in the thread's VMDialogResult.
    /// </summary>
    internal static class Choice
    {
        public static void Show(VMStackFrame frame, string title, string message, string[] buttons)
        {
            var vm = frame.VM;
            vm.SignalDialog(new VMDialogInfo
            {
                Block = true,
                Caller = frame.Caller,
                Icon = vm.GetObjectById(frame.StackObject.GetAttribute(0)),
                Operand = new VMDialogOperand { Type = VMDialogType.YesNoCancel },
                Title = title,
                Message = message,
                IconName = "",
                Yes = buttons[0],
                No = buttons.Length > 1 ? buttons[1] : buttons[0],
                Cancel = buttons.Length > 2 ? buttons[2] : buttons[buttons.Length - 1],
                DialogID = 0xC0DE000000000000UL | (uint)frame.Caller.ObjectID,
            });
            Block(frame);
        }

        /// <summary>Stops the clock and parks the thread until a dialog response arrives, whoever asks the question.</summary>
        public static void Block(VMStackFrame frame)
        {
            var vm = frame.VM;
            frame.Thread.BlockingState = new VMDialogResult { Type = VMDialogType.YesNoCancel, HasDisplayed = true };
            if (!vm.TS1) return;
            vm.GlobalBlockingDialog = frame.Caller;
            vm.LastSpeedMultiplier = vm.SpeedMultiplier;
            vm.SpeedMultiplier = -2;
        }
    }
}
