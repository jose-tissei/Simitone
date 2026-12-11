using System;
using System.Collections.Generic;
using System.Linq;
using Simitone.Conversations;

namespace ConversationSim
{
    public class SimSpec
    {
        public string Name = "Sim";
        public short Nice = 500, Playful = 500, Outgoing = 500;
        public short Charisma, Cooking, Logic, Mechanical, Creativity, Body;
        public short Mood;
        public short Str, Ltr;                     // daily and lifetime: how this Sim feels about the other one
        public short[] Interests = { 500, 500, 500, 500, 500, 500, 500, 500 };
        public string Career = "", JobTitle = "";
    }

    public class Scenario
    {
        public string Name = "Custom";
        public SimSpec Speaker = new SimSpec(), Listener = new SimSpec();
        public bool News;                          // the speaker saw something happen to a third Sim
        public int BadHistory;                     // chats that already went badly, speaker to listener
    }

    public class Turn
    {
        public string Kind = "auto";               // "auto": the speaker chats on their own; "talk": the player picked a topic
        public int? Seed;                          // null: derived from the session seed and the turn number
        public int Subject;                        // talk: which of the three offered topics
        public string Tone;                        // talk: "gentle", "playful" or "bold"; null is the Sim's own
        public string Words;                       // talk: the player's own line
    }

    public class SimRequest
    {
        public Scenario Scenario = new Scenario();
        public int Seed = 4821;
        public List<Turn> Turns = new List<Turn>();
        public int Runs = 1000;
    }

    public class Relation { public short Str, Ltr; }

    public class TurnResult
    {
        public int Number, Seed;
        public bool Player, HeldBack;
        public string Interaction, Topic, Tone;
        public int Quality;
        public List<string[]> Lines = new List<string[]>();   // [who, text]; who is "speaker" or "listener"
        public int SocialSpeaker, SocialListener;
        public Relation Speaker, Listener;                    // relationship after the turn
        public List<string> Notes = new List<string>();
        public PlanTrace Trace;
    }

    public class SimResult
    {
        public List<TurnResult> Turns = new List<TurnResult>();
        public Relation Speaker, Listener;
        public double Knowledge, Accuracy, Reading;           // as the next turn would see it
    }

    public class Offer
    {
        public List<TalkRow> Rows = new List<TalkRow>();
        public string Tone, Hint;
    }

    public class RuleCount { public string Rule; public int Count; public int FirstSeed; }

    public class BatchResult
    {
        public int Runs;
        public Dictionary<string, int> Interactions = new Dictionary<string, int>();
        public Dictionary<string, int> Qualities = new Dictionary<string, int>();
        public List<RuleCount> Rules = new List<RuleCount>();
    }

    // A session is the scenario plus the list of turns; every request replays it from the start, so a rebuilt logic
    // shows what it would have done with the same seeds. Mirrors Simitone.Mods/Conversations/ParallelSocialDriver.cs
    // and TalkStep.cs for what happens around the planner.
    public class Simulator
    {
        private const short SpeakerId = 1, ListenerId = 2, ThirdId = 3, Today = 10;

        private readonly DialogueBank _bank;
        private readonly AiSubjectBank _subjects;
        private readonly LayaClient _laya;

        public Simulator(DialogueBank bank, LayaClient laya = null)
        {
            _bank = bank;
            _subjects = AiSubjectBank.FromBank(bank);
            _laya = laya;
        }

        private class State
        {
            public Scenario Scenario;
            public Relation Speaker, Listener;
            public SocialMemory Memory = new SocialMemory();
            public GossipBook Gossip = new GossipBook();

            private static RawSim Read(SimSpec s, short id, Relation own, Relation other) => new RawSim
            {
                Name = s.Name, NeighborId = id, Nice = s.Nice, Playful = s.Playful, Outgoing = s.Outgoing,
                Charisma = s.Charisma, Cooking = s.Cooking, Logic = s.Logic, Mechanical = s.Mechanical, Creativity = s.Creativity, Body = s.Body,
                Mood = s.Mood, Career = s.Career ?? "", JobTitle = s.JobTitle ?? "",
                Interests = TopicLogic.Normalize(Eight(s.Interests)),
                StrToTarget = own.Str, LtrToTarget = own.Ltr, TargetStrToMe = other.Str, TargetLtrToMe = other.Ltr,
            };

            private static short[] Eight(short[] interests)
            {
                var eight = new short[8];
                if (interests != null) Array.Copy(interests, eight, Math.Min(8, interests.Length));
                return eight;
            }

            public RawSim A => Read(Scenario.Speaker, SpeakerId, Speaker, Listener);
            public RawSim B => Read(Scenario.Listener, ListenerId, Listener, Speaker);
        }

        private State Start(Scenario scenario)
        {
            _bank.ForgetRecent();
            var state = new State
            {
                Scenario = scenario,
                Speaker = new Relation { Str = scenario.Speaker.Str, Ltr = scenario.Speaker.Ltr },
                Listener = new Relation { Str = scenario.Listener.Str, Ltr = scenario.Listener.Ltr },
            };
            for (var i = 0; i < Math.Min(10, scenario.BadHistory); i++)
                state.Memory.Record(state.A, state.B, "tease", Tone.Bold, null, 1);
            if (scenario.News)
            {
                state.Gossip.SetName(ThirdId, "Mortimer");
                state.Gossip.SetName(SpeakerId, scenario.Speaker.Name);
                var fact = state.Gossip.AddFact(FactKind.Promoted, "Judge", ThirdId, 0, 5, Today - 1);
                state.Gossip.Witness(SpeakerId, fact.Id, 0);
            }
            return state;
        }

        private static int SeedFor(SimRequest request, int index) => request.Turns[index].Seed ?? unchecked(request.Seed * 31 + index);

        private State Replay(SimRequest request, SimResult into)
        {
            var state = Start(request.Scenario);
            for (var i = 0; i < request.Turns.Count; i++)
            {
                var turn = request.Turns[i];
                var result = turn.Kind == "talk" ? PlayerTalk(state, turn, SeedFor(request, i)) : OwnChat(state, SeedFor(request, i), i);
                result.Number = i + 1;
                result.Speaker = new Relation { Str = state.Speaker.Str, Ltr = state.Speaker.Ltr };
                result.Listener = new Relation { Str = state.Listener.Str, Ltr = state.Listener.Ltr };
                into?.Turns.Add(result);
            }
            return state;
        }

        public SimResult Run(SimRequest request)
        {
            var result = new SimResult();
            var state = Replay(request, result);
            var now = SocialIntelligence.Assess(state.A, state.B, Temperament.Unknown, state.Memory);
            result.Speaker = state.Speaker;
            result.Listener = state.Listener;
            result.Knowledge = now.Knowledge;
            result.Accuracy = now.Accuracy;
            result.Reading = now.EffectiveReading;
            return result;
        }

        private ParallelSocialPlan Plan(State state, RawSim a, RawSim b, Random rng, long tick, PlanTrace trace) =>
            ParallelSocialPlanner.Plan(a, b, _laya, _bank, _subjects, state.Memory, rng, state.Gossip, Today, tick, trace);

        private TurnResult OwnChat(State state, int seed, int index)
        {
            var result = new TurnResult { Seed = seed };
            var a = state.A;
            var b = state.B;
            if (state.Memory.ConsumeBackoff(a, b))
            {
                result.HeldBack = true;
                result.Notes.Add(a.Name + " holds back: chats with " + b.Name + " keep going badly.");
                return result;
            }
            var trace = new PlanTrace();
            var plan = Plan(state, a, b, new Random(seed), index * 270, trace);
            Explain(state, a, b, trace, result);

            Move(state.Speaker, plan.SpeakerStrDelta, plan.SpeakerLtrDelta);
            Move(state.Listener, plan.ListenerStrDelta, plan.ListenerLtrDelta);
            ParallelSocialPlanner.Remember(state.Memory, state.A, state.B, plan);
            if (plan.Gossip != null) state.Gossip.Apply(plan.Gossip);

            result.Interaction = plan.Interaction;
            result.Topic = plan.Subject?.Title;
            result.Tone = Names.Label(plan.Tone);
            result.Quality = plan.Quality;
            result.SocialSpeaker = plan.SpeakerSocialDelta;
            result.SocialListener = plan.ListenerSocialDelta;
            result.Trace = trace;
            if (plan.Balloons != null)
                foreach (var balloon in plan.Balloons) result.Lines.Add(new[] { balloon.Speaker == SpeakerId ? "speaker" : "listener", balloon.Text });
            else
            {
                result.Lines.Add(new[] { "speaker", plan.SpeakerLine });
                result.Lines.Add(new[] { "listener", plan.ReplyLine });
            }
            return result;
        }

        private static void Explain(State state, RawSim a, RawSim b, PlanTrace trace, TurnResult result)
        {
            var seen = trace.Assessment;
            if (b.Mood < -30 && !seen.PerceivesListenerBadMood)
                result.Notes.Add(b.Name + " is in a bad mood, but " + a.Name + " does not notice (reads " +
                    seen.EffectiveReading.ToString("0.00") + ", needs 0.45). So \"cheer up\" was not on the list.");
            if (state.Memory.IsDeescalating(a, b))
                result.Notes.Add("Things are tense: no brag, flirt or tease, and the tone is gentle.");
        }

        private static void Move(Relation r, short str, short ltr)
        {
            r.Str = (short)Math.Clamp(r.Str + str, -100, 100);
            r.Ltr = (short)Math.Clamp(r.Ltr + ltr, -100, 100);
        }

        private List<AiSubject> Subjects(State state, int seed) =>
            _subjects.OfferForManualTalk(state.A, state.B, _laya, state.Memory, new Random(seed));

        // the three rows of the Talk sheet for the next turn
        public Offer Offer(SimRequest request)
        {
            var state = Replay(request, null);
            var seed = unchecked(request.Seed * 31 + request.Turns.Count);
            var a = state.A;
            var b = state.B;
            var knows = Math.Max(0.4, Math.Min(1.0, (a.LtrToTarget + 20) / 120.0)) >= 0.55;
            var adjust = new[] { Tone.Gentle, Tone.Playful, Tone.Bold }.Select(t => state.Memory.ToneAdjustment(a, b, t)).ToArray();
            var offer = new Offer
            {
                Tone = TalkSheetPageData.BestTone(adjust) ?? (a.Playful > 650 ? "playful" : a.Outgoing > 650 && a.Nice < 400 ? "bold" : "gentle"),
                Hint = TalkSheetPageData.Hint(b.Name, adjust),
            };
            foreach (var s in Subjects(state, seed))
                offer.Rows.Add(new TalkRow
                {
                    Title = s.Title,
                    Why = TalkSheetPageData.Why(b.Name, knows || state.Memory.HasLearnedInterest(a, b, s.Interest), TopicLogic.Liking(b.Interests[s.Interest])),
                });
            return offer;
        }

        // The player's pick. The relationship change is made by the game's own script, which is not part of this logic.
        private TurnResult PlayerTalk(State state, Turn turn, int seed)
        {
            var a = state.A;
            var b = state.B;
            var offered = Subjects(state, seed);
            var subject = offered[Math.Clamp(turn.Subject, 0, offered.Count - 1)];
            var temperament = _laya == null ? Temperament.Unknown : _laya.CachedTemperament(TraitProfile.From(b));
            var quality = TalkRules.Quality(a, b, subject);
            var tone = turn.Tone == null ? TalkRules.OwnTone(a, subject) : (Tone)TalkSheetPageData.ToneIndex(turn.Tone);
            var rng = new Random(unchecked(seed + 1));
            string Fill(string line) => DialogueBank.Fill(line, a.Name, b.Name, b.JobTitle, subject.Title);
            var said = string.IsNullOrWhiteSpace(turn.Words) ? Fill(_bank.SpeakerLine("talk", tone, rng)) : turn.Words.Trim();
            var reply = Fill(_bank.ReplyLine("talk", quality, temperament, rng));

            state.Memory.Record(a, b, "talk", tone, subject.Id, quality, subject.Interest, subject.Skill, subject.Title, temperament);
            state.Memory.RecordReciprocal(b, a, "talk", quality, subject.Interest, subject.Skill, subject.Id, subject.Title);

            var result = new TurnResult
            {
                Seed = seed, Player = true, Interaction = "talk", Topic = subject.Title, Tone = Names.Label(tone), Quality = quality,
            };
            result.Lines.Add(new[] { "speaker", said });
            result.Lines.Add(new[] { "listener", reply });
            result.Notes.Add("Picked by the player: the topic's result depends on interest and skills only. The game's own script then changes the relationship, which is not simulated.");
            return result;
        }

        // what the speaker would do next, over many seeds, without any of them changing the session
        public BatchResult Batch(SimRequest request)
        {
            var state = Replay(request, null);
            var a = state.A;
            var b = state.B;
            var runs = Math.Clamp(request.Runs, 1, 10000);
            var batch = new BatchResult { Runs = runs, Rules = Rules.All.Select(r => new RuleCount { Rule = r.Name }).ToList() };
            for (var i = 0; i < runs; i++)
            {
                var seed = unchecked(request.Seed + i);
                var plan = Plan(state, a, b, new Random(seed), request.Turns.Count * 270, null);
                Count(batch.Interactions, plan.Interaction);
                Count(batch.Qualities, plan.Quality.ToString());
                for (var r = 0; r < Rules.All.Length; r++)
                {
                    if (!Rules.All[r].Broken(a, b, plan)) continue;
                    if (batch.Rules[r].Count++ == 0) batch.Rules[r].FirstSeed = seed;
                }
            }
            return batch;
        }

        private static void Count(Dictionary<string, int> map, string key) => map[key] = map.TryGetValue(key, out var n) ? n + 1 : 1;
    }
}
