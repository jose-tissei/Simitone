using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using FSO.SimAntics;
using FSO.SimAntics.Engine;
using FSO.SimAntics.Primitives;
using Simitone.Conversations;
using Simitone.Mods.Pages;

namespace Simitone.Mods.Conversations
{
    internal class TalkOperand : VMPrimitiveOperand
    {
        public ushort OriginalOpcode;
        public VMPrimitiveOperand OriginalOperand;
        public void Read(byte[] bytes) { }
        public void Write(byte[] bytes) { }
    }

    /// <summary>
    /// What to talk about. The first instruction of a Talk script's topic routine is replaced by this step: a Sim the player
    /// controls picks one of three subjects, others take the one the listener is likeliest to enjoy, and the matching game
    /// interest goes into the social object so the game scores it as usual.
    /// </summary>
    internal class TalkStep : VMPrimitiveHandler
    {
        public const ushort Opcode = 202;
        private const int MaxWaitTicks = 45; // for the ranking on a worker thread
        private static readonly string[] RoutineLabels = { "select topic i like.", "shd select topic i like" };

        private class Pending
        {
            public RawSim Speaker, Listener;
            public TraitProfile SpeakerProfile, ListenerProfile;
            public Task<List<AiSubject>> Ranking;
            public List<AiSubject> Subjects;
            public bool Asked, PlayerControlled;
            public int Waits;
        }

        private readonly ConversationsModule _module;
        private readonly Random _random = new Random();
        private readonly ConditionalWeakTable<VMThread, Pending> _pending = new ConditionalWeakTable<VMThread, Pending>();
        private readonly HashSet<VMRoutine> _seen = new HashSet<VMRoutine>();

        public TalkStep(ConversationsModule module) => _module = module;

        public void OnSubroutine(VMStackFrame frame, ushort opcode)
        {
            if (opcode < 4096) return;
            var owner = frame.CodeOwner;
            var routine = (opcode >= 8192 ? owner?.Resource.SemiGlobal?.GetRoutine(opcode) : owner?.Resource.GetRoutine(opcode)) as VMRoutine;
            if (routine == null || !_seen.Add(routine)) return;
            var label = routine.Chunk?.ChunkLabel;
            if (label == null || Array.IndexOf(RoutineLabels, label.Trim().ToLowerInvariant()) < 0) return;
            var first = routine.Instructions[0];
            if (first.Opcode == Opcode || first.Opcode >= 256 || VMContext.Primitives[first.Opcode] == null) return;
            first.Operand = new TalkOperand { OriginalOpcode = first.Opcode, OriginalOperand = first.Operand };
            first.Opcode = Opcode;
        }

        public override VMPrimitiveExitCode Execute(VMStackFrame frame, VMPrimitiveOperand operand)
        {
            var op = (TalkOperand)operand;
            VMPrimitiveExitCode? result = null;
            _module.Context.Run(() => result = Step(frame));
            // nothing to add (or the module is off): the game picks, as it did before
            return result ?? VMContext.Primitives[op.OriginalOpcode].GetHandler().Execute(frame, op.OriginalOperand);
        }

        private VMPrimitiveExitCode? Step(VMStackFrame frame)
        {
            var thread = frame.Thread;
            if (!_pending.TryGetValue(thread, out var p))
            {
                p = Begin(frame);
                if (p == null) return null;
                _pending.Add(thread, p);
            }

            if (p.Subjects == null)
            {
                if (p.Ranking != null && !p.Ranking.IsCompleted && ++p.Waits < MaxWaitTicks) return VMPrimitiveExitCode.CONTINUE_NEXT_TICK;
                p.Subjects = p.Ranking != null && p.Ranking.IsCompletedSuccessfully ? p.Ranking.Result : null;
                if (p.Subjects == null || p.Subjects.Count == 0)
                    p.Subjects = _module.Subjects.OfferForManualTalk(p.Speaker, p.Listener, null, _module.Memory, _random);
            }
            var subjects = p.Subjects;

            if (!p.Asked)
            {
                if (_module.AutoTone >= 0) return Finish(frame, p, subjects[Math.Min(subjects.Count - 1, _module.AutoTone)]);
                if (!p.PlayerControlled) return Finish(frame, p, Favourite(p, subjects));
                if (_module.OpenTalkSheet(SheetFor(frame, p, subjects))) Choice.Block(frame);
                else
                    Choice.Show(frame, "Talk", "What should " + p.SpeakerProfile.Name + " talk to " + p.ListenerProfile.Name + " about?",
                        subjects.Select(s => s.Title).ToArray());
                p.Asked = true;
                return VMPrimitiveExitCode.CONTINUE_NEXT_TICK;
            }

            var answer = thread.BlockingState as VMDialogResult;
            if (answer == null)
            {
                _pending.Remove(thread);
                return null;
            }
            if (!answer.Responded && answer.WaitTime <= answer.Timeout) return VMPrimitiveExitCode.CONTINUE_NEXT_TICK;
            thread.BlockingState = null;
            if (answer.Responded && answer.ResponseCode == TalkSheetPage.NeverMind)
            {
                _pending.Remove(thread);
                return VMPrimitiveExitCode.RETURN_FALSE; // the routine fails: the Sim does not start the chat
            }
            Tone? tone = null;
            string words = null;
            if (answer.Responded && !string.IsNullOrEmpty(answer.ResponseText)) // the sheet's reply; the engine dialog has none
            {
                TalkSheetPageData.DecodeReply(answer.ResponseText, out var toneKey, out words);
                tone = (Tone)TalkSheetPageData.ToneIndex(toneKey);
            }
            return Finish(frame, p, subjects[answer.Responded ? Math.Min(subjects.Count - 1, (int)answer.ResponseCode) : 0], tone, words);
        }

        // the sheet's rows: the offered subjects with why each is on offer, and the tone that worked before or the Sim's own
        private TalkAsk SheetFor(VMStackFrame frame, Pending p, List<AiSubject> subjects)
        {
            var know = Math.Max(0.4, Math.Min(1.0, (p.Speaker.LtrToTarget + 20) / 120.0));
            var adjust = new[] { Tone.Gentle, Tone.Playful, Tone.Bold }.Select(t => _module.Memory.ToneAdjustment(p.Speaker, p.Listener, t)).ToArray();
            var ask = new TalkAsk
            {
                Vm = frame.VM,
                Speaker = frame.Caller,
                SpeakerName = p.SpeakerProfile.Name,
                ListenerName = p.ListenerProfile.Name,
                Prompt = "What should " + p.SpeakerProfile.Name + " talk about?",
                Tone = TalkSheetPageData.BestTone(adjust) ?? (p.Speaker.Playful > 650 ? "playful" : p.Speaker.Outgoing > 650 && p.Speaker.Nice < 400 ? "bold" : "gentle"),
                ToneAdj = adjust,
            };
            foreach (var s in subjects)
            {
                var knows = know >= 0.55 || _module.Memory.HasLearnedInterest(p.Speaker, p.Listener, s.Interest);
                ask.Rows.Add(new TalkRow { Title = s.Title, Why = TalkSheetPageData.Why(p.ListenerProfile.Name, knows, TopicLogic.Liking(p.Listener.Interests[s.Interest])) });
            }
            return ask;
        }

        private Pending Begin(VMStackFrame frame)
        {
            if (!_module.Enabled) return null;
            var speaker = frame.Caller as VMAvatar;
            var social = frame.StackObject;
            if (speaker == null || social == null) return null;
            var listener = frame.VM.GetObjectById(social.GetAttribute(0)) as VMAvatar;
            if (listener == null || speaker.IsPet || listener.IsPet) return null;

            var p = new Pending
            {
                Speaker = SimReader.Read(speaker, listener, frame.VM),
                Listener = SimReader.Read(listener, speaker, frame.VM),
                PlayerControlled = _module.PlayerControls(speaker, listener),
            };
            p.SpeakerProfile = TraitProfile.From(p.Speaker);
            p.ListenerProfile = TraitProfile.From(p.Listener);
            if (p.SpeakerProfile.IsChild || p.ListenerProfile.IsChild) return null;

            _module.Laya.Prefetch(p.ListenerProfile);
            if (_module.Laya.Available)
            {
                var subjects = _module.Subjects;
                var laya = _module.Laya;
                var memory = _module.Memory;
                p.Ranking = Task.Run(() => subjects.OfferForManualTalk(p.Speaker, p.Listener, laya, memory, new Random(Guid.NewGuid().GetHashCode())));
            }
            return p;
        }

        // a Sim chatting on its own brings up what the listener is likeliest to enjoy; the jitter varies it
        private AiSubject Favourite(Pending p, List<AiSubject> subjects)
        {
            var know = Math.Max(0.4, Math.Min(1.0, (p.Speaker.LtrToTarget + 20) / 120.0));
            return subjects.OrderByDescending(s => AiSubjectBank.ListenerTaste(p.Listener, s, know) + p.Speaker.Interests[s.Interest] / 1000.0 * 0.2 + _random.NextDouble() * 0.3).First();
        }

        // writes the subject, remembers it and shows the lines; the routine's job (choosing a topic) is then done
        private VMPrimitiveExitCode Finish(VMStackFrame frame, Pending p, AiSubject subject, Tone? chosen = null, string words = null)
        {
            _pending.Remove(frame.Thread);
            var social = frame.StackObject;
            social.SetAttribute(2, (short)subject.Interest);

            var temperament = _module.Laya.CachedTemperament(p.ListenerProfile);
            var liking = TopicLogic.Liking(p.Listener.Interests[subject.Interest]);
            var quality = liking == 2 ? 3 : liking == 1 ? 2 : 1;
            if (subject.Skill != SkillKind.None && p.Listener.SkillValue(subject.Skill) >= 400 && p.Speaker.SkillValue(subject.Skill) >= 300)
                quality = Math.Min(3, quality + 1);
            var tone = chosen ?? (p.Speaker.Playful > 650 ? Tone.Playful : p.Speaker.Outgoing > 650 && p.Speaker.Nice < 400 ? Tone.Bold : subject.ToneHint);

            string Fill(string line) => DialogueBank.Fill(line, p.SpeakerProfile.Name, p.ListenerProfile.Name, p.ListenerProfile.JobTitle, subject.Title);
            var decision = new ConvoDecision
            {
                Interaction = "talk",
                Tone = tone,
                GameOutcome = quality,
                Outcome = quality,
                Quality = quality,
                // the player's own words are what the Sim says
                Line = string.IsNullOrEmpty(words) ? Fill(_module.Bank.SpeakerLine("talk", tone, _random)) : words,
                Reply = Fill(_module.Bank.ReplyLine("talk", quality, temperament, _random)),
            };
            _module.Memory.Record(p.Speaker, p.Listener, "talk", tone, subject.Id, quality, subject.Interest, subject.Skill, subject.Title, temperament);
            _module.Memory.RecordReciprocal(p.Listener, p.Speaker, "talk", quality, subject.Interest, subject.Skill, subject.Id, subject.Title);
            _module.SaveMemory();
            _module.Report(decision, frame.VM, frame.Caller, p.SpeakerProfile.Name,
                frame.VM.GetObjectById(social.GetAttribute(0)), p.ListenerProfile.Name);
            return VMPrimitiveExitCode.RETURN_TRUE;
        }
    }
}
