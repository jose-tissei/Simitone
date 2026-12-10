using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using FSO.Content;
using FSO.SimAntics;
using FSO.SimAntics.Model;
using FSO.SimAntics.NetPlay.Model.Commands;
using Simitone.Conversations;
using Simitone.Mods;
using Simitone.Mods.Conversations;
using Xunit;

namespace Simitone.VmTests
{
    /// <summary>Sims chat on their own over a day with a family at home (CONV-04).</summary>
    [Collection("vm")]
    [Trait("Req", "CONV-04")]
    public class AutonomousSocialTests
    {
        private readonly VmFixture _fixture;
        public AutonomousSocialTests(VmFixture fixture) => _fixture = fixture;

        private const int TicksPerDayAtMost = 80000;
        // two adults and a child who stay home on the untouched neighbourhood (the Newbies walk off: known gap B1)
        private const short House = 5;

        [SkippableFact]
        public void OverADaySimsChatOnTheirOwnByTheRules() => Day(on: true, (exchanges, log) =>
        {
            Assert.True(exchanges.Count > 1, $"{exchanges.Count} chats in a day. Log: {string.Join(" | ", log.Take(20))}");
            Assert.All(exchanges, e => Assert.InRange(e.SocialBefore, -100, 50));
            Assert.All(exchanges, e => Assert.InRange(e.Quality, 1, 3));
            var lastOfSim = new Dictionary<short, long>();
            foreach (var e in exchanges)
                foreach (var sim in new[] { e.SpeakerId, e.ListenerId })
                {
                    if (lastOfSim.TryGetValue(sim, out var before)) Assert.True(e.Tick - before >= 240, $"Sim {sim} chatted again after {e.Tick - before} ticks");
                    lastOfSim[sim] = e.Tick;
                }
        });

        [SkippableFact]
        public void ASimWhoIsAsleepNeitherTalksNorIsTalkedTo()
        {
            var asleep = new List<string>();
            var sleptThroughTheNight = false;
            Day(on: true, (_, _) =>
            {
                Assert.True(sleptThroughTheNight, "nobody slept, so the day proved nothing");
                Assert.True(asleep.Count == 0, $"{asleep.Count} chats with a sleeping Sim: {string.Join(" | ", asleep.Take(5))}");
            }, onExchange: (vm, exchange) =>
            {
                foreach (var id in new[] { exchange.SpeakerId, exchange.ListenerId })
                    if (vm.GetObjectById(id) is VMAvatar sim && Asleep(sim)) asleep.Add($"{sim.Name} at {vm.Context.Clock.Hours}h");
            }, onTick: vm => sleptThroughTheNight |= vm.Entities.OfType<VMAvatar>().Any(Asleep));
        }

        // in bed, on the sofa or passed out on the floor
        private static bool Asleep(VMAvatar sim) =>
            sim.GetMotiveData(VMMotive.SleepState) != 0 ||
            sim.Animations.Any(a => a.Anim?.Name is string name && (name.Contains("sleep") || name.Contains("sofa-nap")));

        [SkippableFact]
        public void WhatHappensOnTheLotBecomesNewsThatIsKept()
        {
            var folder = Directory.CreateTempSubdirectory("simitone-news-").FullName;
            try
            {
                Day(on: true, (_, log) =>
                {
                    // the book is written off the game thread
                    var path = Path.Combine(folder, "conversations.gossip.json");
                    GossipBook book = null;
                    for (var wait = 0; wait < 200 && (book == null || book.FactCount == 0); wait++, Thread.Sleep(10))
                        if (File.Exists(path)) book = GossipBook.Load(path);
                    Assert.True(book?.FactCount > 0, "no news was kept. Log: " + string.Join(" | ", log.Take(20)));
                }, folder, learnsSomething: true);
            }
            finally { Directory.Delete(folder, true); }
        }

        [SkippableFact]
        public void SwitchedOffNobodyChats() => Day(on: false, (exchanges, _) => Assert.Empty(exchanges));

        private void Day(bool on, Action<List<SocialExchange>, List<string>> check, string folder = null, bool learnsSomething = false,
            Action<VM, SocialExchange> onExchange = null, Action<VM> onTick = null)
        {
            Skip.IfNot(_fixture.SkipReason == null, _fixture.SkipReason);
            var log = new List<string>();
            var host = new ModHost(new ModsConfig(), log.Add);
            var module = new ConversationsModule(folder);
            var exchanges = new List<SocialExchange>();
            module.Exchanged += exchanges.Add;
            host.Register(module);
            host.Start();
            Action restore = null;
            try
            {
                module.Enabled = on;
                var vm = _fixture.LoadHouse(House);
                if (onExchange != null) module.Exchanged += exchange => onExchange(vm, exchange);
                var sims = vm.Entities.OfType<VMAvatar>().Where(s => !s.IsPet).ToList();
                restore = KeepRelationships(sims); // the neighbourhood is shared with the other tests
                var adult = sims.First(s => s.GetPersonData(VMPersonDataVariable.PersonsAge) >= 18);
                vm.OnDialog += info => vm.SendCommand(new VMNetDialogResponseCmd { ActorUID = sims[0].PersistID, ResponseCode = 0, ResponseText = "" });

                var day = vm.Context.Clock.DayOfMonth;
                var hour = vm.Context.Clock.Hours;
                var tick = 0;
                for (; tick < TicksPerDayAtMost && !(vm.Context.Clock.DayOfMonth != day && vm.Context.Clock.Hours >= hour); tick++)
                {
                    // lonely every game hour or so, so the day does not depend on how the Sims fared otherwise
                    if (tick % 2000 == 0) sims.ForEach(s => s.SetMotiveData(VMMotive.Social, -20));
                    if (learnsSomething && tick == 1000) adult.SetPersonData(VMPersonDataVariable.CookingSkill, (short)(adult.GetPersonData(VMPersonDataVariable.CookingSkill) + 100));
                    vm.Tick();
                    onTick?.Invoke(vm);
                    // some messages leave the game paused until the screen resumes it, as the player would
                    if (vm.SpeedMultiplier <= 0 && vm.GlobalBlockingDialog == null) vm.SpeedMultiplier = 1;
                }
                Assert.True(tick < TicksPerDayAtMost, $"the day did not pass: day {day}->{vm.Context.Clock.DayOfMonth} hour {hour}->{vm.Context.Clock.Hours}:{vm.Context.Clock.Minutes} speed {vm.SpeedMultiplier} blocked {vm.GlobalBlockingDialog != null}");
                Assert.True(!log.Any(l => l.StartsWith("ModHost fault")), string.Join(" | ", log));
                check(exchanges, log);
            }
            finally
            {
                host.Stop();
                restore?.Invoke();
            }
        }

        private static Action KeepRelationships(List<VMAvatar> sims)
        {
            var undo = new List<Action>();
            foreach (var sim in sims)
            {
                var neighbor = Content.Get().Neighborhood.GetNeighborByID(sim.GetPersonData(VMPersonDataVariable.NeighborId));
                if (neighbor == null) continue;
                var kept = neighbor.Relationships.ToDictionary(pair => pair.Key, pair => pair.Value.ToList());
                undo.Add(() =>
                {
                    neighbor.Relationships.Clear();
                    foreach (var pair in kept) neighbor.Relationships.Add(pair.Key, pair.Value);
                });
            }
            return () => undo.ForEach(action => action());
        }
    }
}
