using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FSO.Content;
using FSO.LotView.Model;
using FSO.SimAntics;
using FSO.SimAntics.Model;
using Simitone.Conversations;

namespace Simitone.Mods.Conversations
{
    /// <summary>A chat two Sims had on their own.</summary>
    public class SocialExchange
    {
        public short SpeakerId, ListenerId;
        public string Interaction;
        public int Quality;
        /// <summary>The speaker's Social need when it was decided to talk.</summary>
        public short SocialBefore;
        /// <summary>Game ticks since the lot was loaded when it was decided.</summary>
        public long Tick;
    }

    /// <summary>
    /// Sims in the same room chat on their own (CONV-04), beside whatever they are doing: no queued action is touched. A Sim
    /// whose Social need is low enough picks someone nearby; what is said is planned off the game thread when Laya is used,
    /// and applied on a later tick: both needs, the relationship both ways, what each remembers, and the balloons.
    /// </summary>
    internal class ParallelSocialDriver
    {
        private const int ScanIntervalTicks = 30;  // about 1 s of game time between looks
        private const int SimCooldownTicks = 240;
        private const int PairCooldownTicks = 270;
        private const int TicksBetweenBalloonPairs = 200; // a pair of balloons stays up for about 195 ticks

        private class Planned
        {
            public Task<ParallelSocialPlan> Plan;
            public short SpeakerId, ListenerId, SocialBefore;
            public RawSim Speaker, Listener;
            public long Tick;
        }

        private class Lines
        {
            public long Due;
            public short Speaker, Listener;
            public string SpeakerName, ListenerName, Line, Reply;
        }

        private readonly ConversationsModule _module;
        private readonly GossipDirector _gossip;
        private readonly Random _random = new Random();
        private readonly List<Planned> _planned = new List<Planned>();
        private readonly List<Lines> _later = new List<Lines>();
        private readonly Dictionary<short, long> _simFreeAt = new Dictionary<short, long>();
        private readonly Dictionary<int, long> _pairFreeAt = new Dictionary<int, long>();
        private VM _vm;
        private long _tick;
        private int _unsaved;

        public ParallelSocialDriver(ConversationsModule module, GossipDirector gossip)
        {
            _module = module;
            _gossip = gossip;
        }

        public void OnTick(VM vm)
        {
            if (vm == null || !vm.Ready) return; // no lot yet
            if (vm != _vm) Reset(vm);
            if (!_module.Enabled || vm.SpeedMultiplier <= 0 || vm.GlobalBlockingDialog != null) return;

            _tick++;
            ApplyFinished(vm);
            ShowDue(vm);
            if (_tick % ScanIntervalTicks != 0) return;

            var sims = vm.Entities.OfType<VMAvatar>().Where(IsEligible).ToList();
            if (_module.GossipEnabled) _gossip.Observe(vm, sims);
            Scan(vm, sims);
        }

        private void Reset(VM vm)
        {
            _vm = vm;
            _tick = 0;
            _planned.Clear();
            _later.Clear();
            _simFreeAt.Clear();
            _pairFreeAt.Clear();
            _gossip.Reset();
        }

        /// <summary>A grown Sim who is on the lot, awake and not in one of the game's own social scripts.</summary>
        public static bool IsEligible(VMAvatar sim) =>
            sim != null && !sim.Dead && !sim.IsPet && sim.Position != LotTilePos.OUT_OF_WORLD &&
            sim.GetPersonData(VMPersonDataVariable.PersonsAge) >= 18 && !IsAsleep(sim) &&
            sim.GetPersonData(VMPersonDataVariable.SocialTargetID) <= 0;

        // The game's SleepState is 0 awake and negative asleep (bed -40, nap -20, passed out -50). A nap on the sofa goes
        // back to 0 while the Sim still lies there, so what the body is doing counts too.
        private static bool IsAsleep(VMAvatar sim) =>
            sim.GetMotiveData(VMMotive.SleepState) != 0 ||
            sim.Animations.Any(a => a.Anim?.Name is string name && (name.Contains("sleep") || name.Contains("sofa-nap")));

        public static bool SameRoom(VM vm, VMAvatar a, VMAvatar b)
        {
            var roomA = vm.Context.GetObjectRoom(a);
            var roomB = vm.Context.GetObjectRoom(b);
            return ParallelSocialPlanner.IsSameRoom(roomA, Outside(vm, roomA), a.Position.TileX, a.Position.TileY,
                roomB, Outside(vm, roomB), b.Position.TileX, b.Position.TileY);
        }

        private static bool Outside(VM vm, ushort room)
        {
            var data = vm.Context.Architecture?.RoomData;
            return room == 0 || data == null || room >= data.Count || data[room].IsOutside;
        }

        private bool Busy(short sim) =>
            _planned.Any(p => p.SpeakerId == sim || p.ListenerId == sim) || (_simFreeAt.TryGetValue(sim, out var at) && _tick < at);

        private static int Pair(short a, short b) => (Math.Min(a, b) << 16) | (ushort)Math.Max(a, b);

        private void Scan(VM vm, List<VMAvatar> sims)
        {
            foreach (var speaker in sims)
            {
                var social = speaker.GetMotiveData(VMMotive.Social);
                if (!ParallelSocialPlanner.ShouldTriggerSocial(social) || Busy(speaker.ObjectID)) continue;

                var near = sims.Where(other => other != speaker && !Busy(other.ObjectID) && SameRoom(vm, speaker, other) &&
                    (!_pairFreeAt.TryGetValue(Pair(speaker.ObjectID, other.ObjectID), out var at) || _tick >= at));
                foreach (var listener in near.OrderByDescending(other => ShortTerm(vm, speaker, other)).ToList())
                {
                    var rawSpeaker = SimReader.Read(speaker, listener, vm);
                    var rawListener = SimReader.Read(listener, speaker, vm);
                    if (_module.Memory.ConsumeBackoff(rawSpeaker, rawListener))
                    {
                        _pairFreeAt[Pair(speaker.ObjectID, listener.ObjectID)] = _tick + PairCooldownTicks;
                        continue;
                    }
                    Dispatch(vm, speaker.ObjectID, listener.ObjectID, rawSpeaker, rawListener, social);
                    return; // at most one new chat per look
                }
            }
        }

        private static short ShortTerm(VM vm, VMAvatar from, VMAvatar to)
        {
            SimReader.Relationship(vm, from, to, out var shortTerm, out _);
            return shortTerm;
        }

        private void Dispatch(VM vm, short speaker, short listener, RawSim rawSpeaker, RawSim rawListener, short social)
        {
            _simFreeAt[speaker] = _simFreeAt[listener] = _tick + SimCooldownTicks;
            _pairFreeAt[Pair(speaker, listener)] = _tick + PairCooldownTicks;

            var today = GossipDirector.Today(vm);
            var now = vm.Context.Clock.Ticks;
            var seed = _random.Next();
            var book = _module.GossipEnabled ? _gossip.Book : null;
            Func<ParallelSocialPlan> plan = () => ParallelSocialPlanner.Plan(rawSpeaker, rawListener, _module.Laya, _module.Bank,
                _module.Subjects, _module.Memory, new Random(seed), book, today, now);
            _planned.Add(new Planned
            {
                // without Laya the rules answer at once; with it the questions go out on a worker
                Plan = _module.Laya.Available ? Task.Run(plan) : Task.FromResult(plan()),
                SpeakerId = speaker,
                ListenerId = listener,
                SocialBefore = social,
                Speaker = rawSpeaker,
                Listener = rawListener,
                Tick = _tick,
            });
        }

        private void ApplyFinished(VM vm)
        {
            foreach (var done in _planned.Where(p => p.Plan.IsCompleted).ToList())
            {
                _planned.Remove(done);
                var plan = done.Plan.GetAwaiter().GetResult(); // a planning error faults the module, here on the game thread
                var speaker = vm.GetObjectById(done.SpeakerId) as VMAvatar;
                var listener = vm.GetObjectById(done.ListenerId) as VMAvatar;
                if (plan == null || !IsEligible(speaker) || !IsEligible(listener) || !SameRoom(vm, speaker, listener)) continue;
                Apply(vm, done, plan, speaker, listener);
            }
        }

        private void Apply(VM vm, Planned done, ParallelSocialPlan plan, VMAvatar speaker, VMAvatar listener)
        {
            AddSocial(speaker, plan.SpeakerSocialDelta);
            AddSocial(listener, plan.ListenerSocialDelta);
            AddRelationship(speaker, listener, plan.SpeakerStrDelta, plan.SpeakerLtrDelta);
            AddRelationship(listener, speaker, plan.ListenerStrDelta, plan.ListenerLtrDelta);
            // what is remembered shows the relationship as it is after this chat
            SimReader.Relationship(vm, speaker, listener, out done.Speaker.StrToTarget, out done.Speaker.LtrToTarget);
            SimReader.Relationship(vm, listener, speaker, out done.Listener.StrToTarget, out done.Listener.LtrToTarget);

            var interest = plan.Subject != null ? plan.Subject.Interest : -1;
            _module.Memory.Record(done.Speaker, done.Listener, plan.Interaction, plan.Tone, plan.Subject?.Id, plan.Quality, interest,
                plan.DiscoveredSkill, plan.Subject?.Title, plan.ListenerTemperament);

            if (plan.Gossip != null)
            {
                _gossip.Book.Apply(plan.Gossip);
                _module.Memory.RecordReciprocal(done.Listener, done.Speaker, plan.Interaction, plan.Quality, -1, SkillKind.None, null, null);
                QueueLines(done, plan);
                ShowDue(vm);
                _gossip.Save();
            }
            else
            {
                if (_module.GossipEnabled) _gossip.OnInteraction(vm, speaker, listener, plan.Interaction, plan.Quality);
                _module.Memory.RecordReciprocal(done.Listener, done.Speaker, plan.Interaction, plan.Quality, interest,
                    plan.Subject?.Skill ?? SkillKind.None, plan.Subject?.Id, plan.Subject?.Title);
                _module.Say(vm, speaker, done.Speaker.Name, plan.SpeakerLine, listener, done.Listener.Name, plan.ReplyLine);
            }
            if (++_unsaved >= 2)
            {
                _unsaved = 0;
                _module.SaveMemory();
            }

            _module.Log($"{done.Speaker.Name} -> {done.Listener.Name}: {plan.Interaction} on their own, quality {plan.Quality}");
            _module.Report(new SocialExchange
            {
                SpeakerId = done.SpeakerId,
                ListenerId = done.ListenerId,
                Interaction = plan.Interaction,
                Quality = plan.Quality,
                SocialBefore = done.SocialBefore,
                Tick = done.Tick,
            });
        }

        // a news conversation is longer than two lines: they show two at a time, and both stay out of other chats until then
        private void QueueLines(Planned done, ParallelSocialPlan plan)
        {
            var lines = plan.Balloons;
            short Id(int neighbour) => neighbour == done.Speaker.NeighborId ? done.SpeakerId : done.ListenerId;
            string Name(int neighbour) => neighbour == done.Speaker.NeighborId ? done.Speaker.Name : done.Listener.Name;
            for (var i = 0; i < lines.Count; i += 2)
            {
                var first = lines[i];
                var second = i + 1 < lines.Count ? lines[i + 1] : null;
                _later.Add(new Lines
                {
                    Due = _tick + i / 2 * TicksBetweenBalloonPairs,
                    Speaker = Id(first.Speaker),
                    Listener = second != null ? Id(second.Speaker) : Id(first.Speaker) == done.SpeakerId ? done.ListenerId : done.SpeakerId,
                    SpeakerName = Name(first.Speaker),
                    ListenerName = second != null ? Name(second.Speaker) : "",
                    Line = first.Text,
                    Reply = second?.Text ?? "",
                });
            }
            var until = _tick + (lines.Count + 1) / 2 * TicksBetweenBalloonPairs + 120;
            _simFreeAt[done.SpeakerId] = _simFreeAt[done.ListenerId] = until;
            _pairFreeAt[Pair(done.SpeakerId, done.ListenerId)] = until + PairCooldownTicks;
        }

        private void ShowDue(VM vm)
        {
            foreach (var due in _later.Where(l => _tick >= l.Due).ToList())
            {
                _later.Remove(due);
                if (vm.GetObjectById(due.Speaker) is VMAvatar a && vm.GetObjectById(due.Listener) is VMAvatar b && !IsAsleep(a) && !IsAsleep(b))
                    _module.Say(vm, a, due.SpeakerName, due.Line, b, due.ListenerName, due.Reply);
            }
        }

        private static void AddSocial(VMAvatar sim, short delta)
        {
            if (delta != 0) sim.SetMotiveData(VMMotive.Social, (short)Math.Clamp(sim.GetMotiveData(VMMotive.Social) + delta, -100, 100));
        }

        // short term, friend, long term, friend: as the neighbourhood file keeps them
        private static void AddRelationship(VMAvatar from, VMAvatar to, short shortDelta, short longDelta)
        {
            if (shortDelta == 0 && longDelta == 0) return;
            var neighbor = Content.Get().Neighborhood?.GetNeighborByID(from.GetPersonData(VMPersonDataVariable.NeighborId));
            int other = to.GetPersonData(VMPersonDataVariable.NeighborId);
            if (neighbor?.Relationships == null || other <= 0) return;
            if (!neighbor.Relationships.TryGetValue(other, out var values) || values == null)
                neighbor.Relationships[other] = values = new List<short>();
            while (values.Count < 4) values.Add(0);
            values[0] = (short)Math.Clamp(values[0] + shortDelta, -100, 100);
            values[1] = (short)(values[0] >= 70 ? 1 : 0);
            values[2] = (short)Math.Clamp(values[2] + longDelta, -100, 100);
            values[3] = (short)(values[2] >= 70 ? 1 : 0);
        }
    }
}
