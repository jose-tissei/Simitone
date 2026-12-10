using System;
using System.Runtime.CompilerServices;
using FSO.SimAntics;
using FSO.SimAntics.Engine;
using FSO.SimAntics.Engine.Primitives;
using FSO.SimAntics.Engine.Scopes;
using FSO.SimAntics.Model;
using FSO.SimAntics.Primitives;
using Simitone.Conversations;
using Simitone.Mods.Pages;

namespace Simitone.Mods.Conversations
{
    internal class ConvoOperand : VMPrimitiveOperand
    {
        public void Read(byte[] bytes) { }
        public void Write(byte[] bytes) { }
    }

    internal class ApplyOperand : VMPrimitiveOperand
    {
        public VMPrimitiveOperand Original;
        public void Read(byte[] bytes) { }
        public void Write(byte[] bytes) { }
    }

    /// <summary>
    /// The three-line choice. The game's social scripts all call the global script 397 "enable social outcome choice?" where
    /// they use the outcome; its only instruction is replaced by this step, which returns FALSE as before, but first asks for
    /// a line and moves the outcome. Anything it does not understand it leaves alone.
    /// </summary>
    internal class OutcomeStep : VMPrimitiveHandler
    {
        private const ushort Opcode = 200, ApplyOpcode = 201, RoutineId = 397;
        private const int MaxAutoWaitTicks = 90; // about 3 s of game time for Laya, when nobody is choosing

        private class Pending
        {
            public string Key;
            public TraitProfile Speaker, Listener;
            public RawSim RawSpeaker, RawListener;
            public string[] Lines; // one per tone
            public Tone Tone;
            public bool Auto;
            public int Waits;
        }

        private readonly ConversationsModule _module;
        private readonly Random _random = new Random();
        private readonly ConditionalWeakTable<VMThread, Pending> _pending = new ConditionalWeakTable<VMThread, Pending>();
        private readonly ConditionalWeakTable<VMThread, Pending> _armed = new ConditionalWeakTable<VMThread, Pending>();

        public OutcomeStep(ConversationsModule module) => _module = module;

        public void Install(VMContext context, TalkStep talk)
        {
            VMContext.AddPrimitive(new VMPrimitiveRegistration(this) { Opcode = Opcode, Name = "social_conversation", OperandModel = typeof(ConvoOperand) });
            VMContext.AddPrimitive(new VMPrimitiveRegistration(new Apply(this)) { Opcode = ApplyOpcode, Name = "social_conversation_apply", OperandModel = typeof(ApplyOperand) });
            VMContext.AddPrimitive(new VMPrimitiveRegistration(talk) { Opcode = TalkStep.Opcode, Name = "social_talk_subject", OperandModel = typeof(TalkOperand) });

            var routine = context.Globals?.Resource.GetRoutine(RoutineId) as VMRoutine;
            if (routine?.Instructions == null || routine.Instructions.Length == 0)
            {
                _module.Context.Log($"script {RoutineId} not found: interactions stay as the game has them");
                return;
            }
            var instruction = routine.Instructions[0];
            if (instruction.Opcode == Opcode) return; // the scripts are shared between lots
            if (!(routine.Chunk?.ChunkLabel ?? "").Contains("social outcome"))
            {
                _module.Context.Log($"script {RoutineId} is not the expected one ({routine.Chunk?.ChunkLabel})");
                return;
            }
            instruction.Opcode = Opcode;
            instruction.Operand = new ConvoOperand();
            instruction.TruePointer = 255; // return FALSE: the caller goes on with the outcome it has
            instruction.FalsePointer = 255;
        }

        public override VMPrimitiveExitCode Execute(VMStackFrame frame, VMPrimitiveOperand operand)
        {
            var result = VMPrimitiveExitCode.GOTO_FALSE; // also what a switched-off module answers
            _module.Context.Run(() => result = Step(frame));
            return result;
        }

        private VMPrimitiveExitCode Step(VMStackFrame frame)
        {
            var thread = frame.Thread;
            if (!_pending.TryGetValue(thread, out var p))
            {
                p = Begin(frame);
                if (p == null) return VMPrimitiveExitCode.GOTO_FALSE;
                var listener = frame.VM.GetObjectById(frame.StackObject.GetAttribute(0));
                if (_module.AutoTone >= 0) p.Tone = (Tone)Math.Min(2, _module.AutoTone);
                else if (_module.PlayerControls(frame.Caller, listener))
                {
                    Ask(frame, p);
                    _pending.Add(thread, p);
                    return VMPrimitiveExitCode.CONTINUE_NEXT_TICK;
                }
                else
                {
                    p.Tone = OwnTone(p.RawSpeaker);
                    if (_module.Laya.Available && !_module.Laya.HasTemperament(p.Listener))
                    {
                        p.Auto = true;
                        _pending.Add(thread, p);
                        return VMPrimitiveExitCode.CONTINUE_NEXT_TICK;
                    }
                }
            }
            else if (p.Auto)
            {
                if (_module.Laya.Available && !_module.Laya.HasTemperament(p.Listener) && ++p.Waits < MaxAutoWaitTicks) return VMPrimitiveExitCode.CONTINUE_NEXT_TICK;
                _pending.Remove(thread);
            }
            else
            {
                var answer = thread.BlockingState as VMDialogResult;
                if (answer != null && !answer.Responded && answer.WaitTime <= answer.Timeout) return VMPrimitiveExitCode.CONTINUE_NEXT_TICK;
                _pending.Remove(thread);
                if (answer == null) return VMPrimitiveExitCode.GOTO_FALSE; // something else ended the wait
                thread.BlockingState = null;
                p.Tone = answer.Responded && answer.ResponseCode != TalkSheetPage.NeverMind ? (Tone)Math.Min(2, (int)answer.ResponseCode) : Tone.Gentle;
            }

            Decide(frame, p);
            return VMPrimitiveExitCode.GOTO_FALSE;
        }

        private Pending Begin(VMStackFrame frame)
        {
            if (!_module.Enabled) return null;
            var speaker = frame.Caller as VMAvatar;
            var social = frame.StackObject;
            if (speaker == null || social == null) return null;
            var listener = frame.VM.GetObjectById(social.GetAttribute(0)) as VMAvatar;
            if (listener == null || speaker.IsPet || listener.IsPet) return null;
            var key = OutcomeResolver.KeyFromScriptName(ScriptLabel(frame.Thread));
            if (key == null) return null;

            var rawSpeaker = SimReader.Read(speaker, listener, frame.VM);
            var rawListener = SimReader.Read(listener, speaker, frame.VM);
            var p = new Pending
            {
                Key = key,
                RawSpeaker = rawSpeaker,
                RawListener = rawListener,
                Speaker = TraitProfile.From(rawSpeaker),
                Listener = TraitProfile.From(rawListener),
            };
            if (p.Speaker.IsChild || p.Listener.IsChild) return null;
            _module.Laya.Prefetch(p.Listener); // by the time the player has chosen, the answer is usually there
            p.Lines = new string[3];
            for (var i = 0; i < 3; i++)
                p.Lines[i] = DialogueBank.Fill(_module.Bank.SpeakerLine(key, (Tone)i, _random), p.Speaker.Name, p.Listener.Name, p.Listener.JobTitle);
            return p;
        }

        // the calling script is the nearest frame whose name ends in "- Person A"
        private static string ScriptLabel(VMThread thread)
        {
            for (var i = thread.Stack.Count - 1; i >= 0; i--)
            {
                var label = thread.Stack[i].Routine?.Chunk?.ChunkLabel;
                if (label != null && label.IndexOf(" - Person", StringComparison.OrdinalIgnoreCase) > 0) return label;
            }
            return null;
        }

        private static Tone OwnTone(RawSim sim) =>
            sim.Playful > 650 ? Tone.Playful : sim.Outgoing > 650 && sim.Nice < 400 ? Tone.Bold : Tone.Gentle;

        private void Ask(VMStackFrame frame, Pending p)
        {
            var sheet = new TalkAsk
            {
                Vm = frame.VM,
                Speaker = frame.Caller,
                SpeakerName = p.Speaker.Name,
                ListenerName = p.Listener.Name,
                Prompt = Title(p.Key),
                Lines = true,
            };
            for (var i = 0; i < 3; i++) sheet.Rows.Add(new TalkRow { Title = p.Lines[i], Why = Names.ToneLabels[i] });
            if (_module.OpenTalkSheet(sheet))
            {
                Choice.Block(frame);
                return;
            }
            Choice.Show(frame, Title(p.Key),
                "What do you say to " + p.Listener.Name + "?\n\n" +
                Names.Label(Tone.Gentle) + ": \"" + p.Lines[0] + "\"\n" +
                Names.Label(Tone.Playful) + ": \"" + p.Lines[1] + "\"\n" +
                Names.Label(Tone.Bold) + ": \"" + p.Lines[2] + "\"",
                new[] { Names.Label(Tone.Gentle), Names.Label(Tone.Playful), Names.Label(Tone.Bold) });
        }

        private static string Title(string key) => key switch
        {
            "backrub" => "Back Rub",
            "cheerup" => "Cheer Up",
            "dancewith" => "Dance",
            "givegift" => "Give Gift",
            _ => char.ToUpperInvariant(key[0]) + key.Substring(1),
        };

        // Two shapes of social script exist: (a) the outcome is already in the social object (attribute 9 > 0) when script
        // 397 is called; (b) it is computed afterwards and then stored with "StackObjAttr[9] = Temps[0]", which gets swapped
        // for the apply step.
        private void Decide(VMStackFrame frame, Pending p)
        {
            var outcome = frame.StackObject.GetAttribute(9);
            if (outcome >= 1)
            {
                var changed = Settle(frame, p, outcome);
                if (changed != outcome) frame.StackObject.SetAttribute(9, (short)changed);
                return;
            }
            _armed.Remove(frame.Thread);
            if (ArmApply(frame)) _armed.Add(frame.Thread, p);
            else _module.Context.Log($"no outcome to change in {p.Key}: left to the game");
        }

        private static bool ArmApply(VMStackFrame frame)
        {
            var stack = frame.Thread.Stack;
            if (stack.Count < 2) return false;
            var caller = stack[stack.Count - 2];
            var routine = caller.Routine;
            int index = caller.GetCurrentInstruction().FalsePointer;
            for (var hop = 0; hop < 6 && index >= 0 && index < routine.Instructions.Length; hop++)
            {
                var instruction = routine.Instructions[index];
                if (instruction.Opcode == ApplyOpcode) return true; // swapped earlier
                if (instruction.Opcode == 2 && instruction.Operand is VMExpressionOperand e && e.LhsOwner == VMVariableScope.StackObjectAttributes &&
                    e.LhsData == 9 && e.Operator == VMExpressionOperator.Assign && e.RhsOwner == VMVariableScope.Temps && e.RhsData == 0)
                {
                    instruction.Operand = new ApplyOperand { Original = instruction.Operand };
                    instruction.Opcode = ApplyOpcode;
                    return true;
                }
                index = instruction.TruePointer;
            }
            return false;
        }

        // the outcome the game computed -> the one it gets; remembers the exchange and shows the lines
        private int Settle(VMStackFrame frame, Pending p, int gameOutcome)
        {
            var temperament = _module.Laya.CachedTemperament(p.Listener);
            var outcome = OutcomeResolver.Resolve(gameOutcome, p.Key, p.Tone, temperament);
            var quality = OutcomeResolver.Quality(outcome < 1 ? 2 : outcome, p.Key);
            var listener = frame.VM.GetObjectById(frame.StackObject.GetAttribute(0));
            var decision = new ConvoDecision
            {
                Interaction = p.Key,
                Tone = p.Tone,
                GameOutcome = gameOutcome,
                Outcome = outcome,
                Quality = quality,
                Line = p.Lines[(int)p.Tone],
                Reply = DialogueBank.Fill(_module.Bank.ReplyLine(p.Key, quality, temperament, _random), p.Speaker.Name, p.Listener.Name, p.Listener.JobTitle),
            };

            var listenerSkills = p.RawListener.TopSkills(300);
            var speakerSkills = p.RawSpeaker.TopSkills(300);
            _module.Memory.Record(p.RawSpeaker, p.RawListener, p.Key, p.Tone, null, quality, -1, listenerSkills.Length > 0 ? listenerSkills[0] : SkillKind.None, null, temperament);
            _module.Memory.RecordReciprocal(p.RawListener, p.RawSpeaker, p.Key, quality, -1, speakerSkills.Length > 0 ? speakerSkills[0] : SkillKind.None);
            _module.SaveMemory();
            _module.Report(decision, frame.VM, frame.Caller, p.Speaker.Name, listener, p.Listener.Name);
            return outcome;
        }

        // runs in place of "StackObjAttr[9] = Temps[0]"
        private class Apply : VMPrimitiveHandler
        {
            private readonly OutcomeStep _step;
            public Apply(OutcomeStep step) => _step = step;

            public override VMPrimitiveExitCode Execute(VMStackFrame frame, VMPrimitiveOperand operand)
            {
                _step._module.Context.Run(() =>
                {
                    if (!_step._armed.TryGetValue(frame.Thread, out var p)) return;
                    _step._armed.Remove(frame.Thread);
                    frame.Thread.TempRegisters[0] = (short)_step.Settle(frame, p, frame.Thread.TempRegisters[0]);
                });
                // then exactly what the game's instruction did
                return VMContext.Primitives[2].GetHandler().Execute(frame, ((ApplyOperand)operand).Original);
            }
        }
    }
}
