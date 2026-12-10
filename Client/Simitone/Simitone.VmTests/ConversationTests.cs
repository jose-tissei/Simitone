using System;
using System.Collections.Generic;
using System.Linq;
using FSO.SimAntics;
using FSO.SimAntics.Model;
using FSO.SimAntics.NetPlay.Model.Commands;
using Simitone.Conversations;
using Simitone.Mods;
using Simitone.Mods.Conversations;
using Xunit;

namespace Simitone.VmTests
{
    /// <summary>A real social interaction on the Newbie lot goes through the conversation module (CONV-01).</summary>
    [Collection("vm")]
    [Trait("Req", "CONV-01")]
    public class ConversationTests
    {
        private readonly VmFixture _fixture;
        public ConversationTests(VmFixture fixture) => _fixture = fixture;

        // about a minute of play: long enough to walk over and talk, shorter than the visitors' departure on a pristine lot
        private const int MaxTicks = 1500;
        // "Talk.../About Interests" in the Sim's interaction table, the one whose script asks for a topic
        private const int TalkAboutInterests = 24;

        [SkippableFact]
        public void ThePlayerGetsThreeLinesAndTheChosenOneIsSaid()
        {
            Skip.IfNot(_fixture.SkipReason == null, _fixture.SkipReason);
            var log = new List<string>();
            var host = new ModHost(new ModsConfig(), log.Add);
            var module = new ConversationsModule { PlayerControls = (speaker, listener) => true };
            host.Register(module);
            host.Start();
            try
            {
                var vm = _fixture.LoadHouse(7);
                var dialogs = new List<VMDialogInfo>();
                // only questions: script errors the engine suppresses arrive here too
                vm.OnDialog += info => { if (info?.Yes != null) dialogs.Add(info); };
                var tried = new List<string>();

                var sims = vm.Entities.OfType<VMAvatar>().Where(s => !s.IsPet).ToList();
                var me = sims[0];
                var other = sims[1];
                var social = other.GetPieMenu(vm, me, false, true)
                    .FirstOrDefault(i => new[] { "Joke", "Compliment", "Tickle", "Brag", "Tease", "Hug" }
                        .Any(word => i.Name.Contains(word, StringComparison.OrdinalIgnoreCase)));
                Assert.True(social != null, "no social on offer: " + string.Join(", ", other.GetPieMenu(vm, me, false, true).Select(i => i.Name)));
                other.PushUserInteraction(social.ID, me, vm.Context, social.Global, new short[] { social.Param0, 0, 0, 0 });

                for (var tick = 0; tick < MaxTicks && dialogs.Count == 0; tick++) vm.Tick();
                Assert.True(dialogs.Count > 0, $"'{social.Name}' never asked what to say. Log: {string.Join(" | ", log)}");
                var dialog = dialogs[0];
                Assert.Equal(new[] { "Gentle", "Playful", "Bold" }, new[] { dialog.Yes, dialog.No, dialog.Cancel });
                Assert.Null(module.LastDecision);

                vm.SendCommand(new VMNetDialogResponseCmd { ActorUID = me.PersistID, ResponseCode = 1, ResponseText = "" });
                for (var tick = 0; tick < MaxTicks && module.LastDecision == null; tick++) vm.Tick();

                var decision = module.LastDecision;
                Assert.True(decision != null, $"answered but nothing was decided. Log: {string.Join(" | ", log)}");
                Assert.Equal("Playful", decision.Tone.ToString());
                Assert.InRange(decision.Outcome - decision.GameOutcome, -1, 1);
                Assert.Contains(decision.Line, dialog.Message); // the line the player saw is the line that is said
                Assert.True(!log.Any(l => l.StartsWith("ModHost fault")), string.Join("\n", log));
            }
            finally { host.Stop(); }
        }

        /// <summary>Makes two Sims good friends and puts their relationship back afterwards: the neighbourhood is shared.</summary>
        private sealed class Friendship : IDisposable
        {
            private readonly List<Action> _undo = new List<Action>();

            public Friendship(VMAvatar a, VMAvatar b)
            {
                Befriend(a, b);
                Befriend(b, a);
            }

            private void Befriend(VMAvatar from, VMAvatar to)
            {
                var neighbor = FSO.Content.Content.Get().Neighborhood.GetNeighborByID(from.GetPersonData(VMPersonDataVariable.NeighborId));
                var other = to.GetPersonData(VMPersonDataVariable.NeighborId);
                var had = neighbor.Relationships.TryGetValue(other, out var before);
                neighbor.Relationships[other] = new List<short> { 80, 1, 80 };
                _undo.Add(() => { if (had) neighbor.Relationships[other] = before; else neighbor.Relationships.Remove(other); });
            }

            public void Dispose() => _undo.ForEach(undo => undo());
        }

        private class DeadTransport : ILayaTransport
        {
            public string Post(string url, string json, string bearer, int timeoutMs) => throw new TimeoutException("nothing listens");
        }

        [SkippableFact]
        [Trait("Req", "CONV-02")]
        public void WithLayaDownTheSocialStillHappensAsTheGameDecidedIt()
        {
            Skip.IfNot(_fixture.SkipReason == null, _fixture.SkipReason);
            var log = new List<string>();
            var laya = new LayaClient(new DeadTransport());
            laya.Configure("http://127.0.0.1:9", null);
            var module = new ConversationsModule(laya: laya) { PlayerControls = (speaker, listener) => true, AutoTone = (int)Tone.Bold };
            var host = Host(module, log);
            try
            {
                var (vm, _, _) = Start("Joke", "Compliment", "Tickle", "Brag", "Tease", "Hug");
                for (var tick = 0; tick < MaxTicks && module.LastDecision == null; tick++) vm.Tick();
                // the request runs on a worker thread: give its failure time to be noticed
                for (var wait = 0; wait < 100 && !log.Any(l => l.Contains("Laya")); wait++) { System.Threading.Thread.Sleep(10); vm.Tick(); }
                Assert.True(module.LastDecision != null, "nothing was decided. Log: " + string.Join(" | ", log));
                Assert.Equal(module.LastDecision.GameOutcome, module.LastDecision.Outcome);
                Assert.Single(log, l => l.Contains("Laya"));
            }
            finally { host.Stop(); }
        }

        [SkippableFact]
        public void TheGamesTestsReadEverySimFieldWithoutErrors()
        {
            Skip.IfNot(_fixture.SkipReason == null, _fixture.SkipReason);
            var vm = _fixture.LoadHouse(7);
            var errors = new List<string>();
            vm.OnDialog += info => { if (info?.Yes == null) errors.Add(info.Message); };
            var sims = vm.Entities.OfType<VMAvatar>().Where(s => !s.IsPet).ToList();
            sims[1].GetPieMenu(vm, sims[0], false, true);
            Assert.True(errors.Count == 0, errors.Count + " errors: " + string.Join(" ", errors.Take(1)));
        }

        // starts a social from the pie of the other Sim and plays until a question is asked or the time is up
        private (VM Vm, VMAvatar Me, List<VMDialogInfo> Dialogs) Start(params string[] words)
        {
            var vm = _fixture.LoadHouse(7);
            var dialogs = new List<VMDialogInfo>();
            vm.OnDialog += info => { if (info?.Yes != null) dialogs.Add(info); };
            var sims = vm.Entities.OfType<VMAvatar>().Where(s => !s.IsPet).ToList();
            var menu = sims[1].GetPieMenu(vm, sims[0], false, true);
            var social = menu.FirstOrDefault(i => words.Any(word => i.Name.StartsWith(word, StringComparison.OrdinalIgnoreCase)));
            Assert.True(social != null, "not on offer: " + string.Join(", ", menu.Select(i => i.Name)));
            sims[1].PushUserInteraction(social.ID, sims[0], vm.Context, social.Global, new short[] { social.Param0, 0, 0, 0 });
            return (vm, sims[0], dialogs);
        }

        private static ModHost Host(ConversationsModule module, List<string> log)
        {
            var host = new ModHost(new ModsConfig(), log.Add);
            host.Register(module);
            host.Start();
            return host;
        }

        [SkippableFact]
        public void TalkOffersThreeSubjectsAndTheChosenOneIsTalkedAbout()
        {
            Skip.IfNot(_fixture.SkipReason == null, _fixture.SkipReason);
            var log = new List<string>();
            var module = new ConversationsModule { PlayerControls = (speaker, listener) => true };
            var host = Host(module, log);
            try
            {
                var vm = _fixture.LoadHouse(7);
                var dialogs = new List<VMDialogInfo>();
                vm.OnDialog += info => { if (info?.Yes != null) dialogs.Add(info); };
                var sims = vm.Entities.OfType<VMAvatar>().Where(s => !s.IsPet).ToList();
                var me = sims[0];
                // the game offers it only to friends
                using var friends = new Friendship(me, sims[1]);
                sims[1].PushUserInteraction(TalkAboutInterests, me, vm.Context, false, new short[] { 0, 0, 0, 0 });
                for (var tick = 0; tick < MaxTicks && dialogs.Count == 0; tick++) vm.Tick();
                Assert.True(dialogs.Count > 0, "Talk never asked about what. Log: " + string.Join(" | ", log));
                var subjects = new[] { dialogs[0].Yes, dialogs[0].No, dialogs[0].Cancel };
                Assert.Equal(3, subjects.Distinct().Count());

                vm.SendCommand(new VMNetDialogResponseCmd { ActorUID = me.PersistID, ResponseCode = 2, ResponseText = "" });
                for (var tick = 0; tick < MaxTicks && module.LastDecision == null; tick++) vm.Tick();
                Assert.True(module.LastDecision != null, "answered but nothing was said. Log: " + string.Join(" | ", log));
                Assert.Equal("talk", module.LastDecision.Interaction);
                Assert.True(!log.Any(l => l.StartsWith("ModHost fault")), string.Join(" | ", log));
            }
            finally { host.Stop(); }
        }

        [SkippableFact]
        public void SwitchedOffNothingIsAsked()
        {
            Skip.IfNot(_fixture.SkipReason == null, _fixture.SkipReason);
            var log = new List<string>();
            var module = new ConversationsModule { PlayerControls = (speaker, listener) => true };
            var host = Host(module, log);
            try
            {
                module.Enabled = false;
                var (vm, _, dialogs) = Start("Joke", "Compliment", "Tickle", "Brag", "Tease", "Hug");
                for (var tick = 0; tick < MaxTicks; tick++) vm.Tick();
                Assert.Empty(dialogs);
                Assert.Null(module.LastDecision);
                Assert.True(!log.Any(l => l.StartsWith("ModHost fault")), string.Join(" | ", log));
            }
            finally { host.Stop(); }
        }
    }
}
