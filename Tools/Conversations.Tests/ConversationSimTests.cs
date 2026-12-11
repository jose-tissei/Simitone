using System;
using System.IO;
using System.Linq;
using ConversationSim;
using Simitone.Conversations;
using Xunit;

// Tools/ConversationSim: the simulator must show what the game's logic does, not something of its own.
public class ConversationSimTests
{
    private static DialogueBank Bank()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !File.Exists(Path.Combine(d.FullName, ".gitmodules"))) d = d.Parent;
        return DialogueBank.Load(Path.Combine(d.FullName, "Client", "Simitone", "Simitone.Conversations", "bank", "bank.json"));
    }

    private static SimRequest Request(string scenario, int turns = 0)
    {
        var request = new SimRequest { Scenario = Scenarios.All().Single(s => s.Name == scenario) };
        for (var i = 0; i < turns; i++) request.Turns.Add(new Turn());
        return request;
    }

    private static string Said(SimResult r) => string.Join("\n", r.Turns.SelectMany(t => t.Lines).Select(l => l[1]));

    [Fact]
    public void TheSameRequestGivesTheSameConversation()
    {
        var sim = new Simulator(Bank());
        Assert.Equal(Said(sim.Run(Request("Bad day at home", 8))), Said(sim.Run(Request("Bad day at home", 8))));
        var other = Request("Bad day at home", 8);
        other.Seed = 7;
        Assert.NotEqual(Said(sim.Run(Request("Bad day at home", 8))), Said(sim.Run(other)));
    }

    [Fact]
    public void TheTraceExplainsTheChoiceAndDoesNotChangeIt()
    {
        var bank = Bank();
        var subjects = AiSubjectBank.FromBank(bank);
        var a = new RawSim { Name = "Bob", Nice = 600, Playful = 700, StrToTarget = 42, LtrToTarget = 25, TargetStrToMe = 38, Charisma = 200 };
        var b = new RawSim { Name = "Betty", Nice = 700, Mood = -45 };
        for (var seed = 0; seed < 200; seed++)
        {
            bank.ForgetRecent();
            var plain = ParallelSocialPlanner.Plan(a, b, null, bank, subjects, new SocialMemory(), new Random(seed));
            var trace = new PlanTrace();
            bank.ForgetRecent();
            var traced = ParallelSocialPlanner.Plan(a, b, null, bank, subjects, new SocialMemory(), new Random(seed), trace: trace);
            Assert.Equal((plain.Interaction, plain.Tone, plain.Quality, plain.SpeakerLine, plain.ReplyLine),
                (traced.Interaction, traced.Tone, traced.Quality, traced.SpeakerLine, traced.ReplyLine));
            var chosen = trace.Interactions.Single(o => o.Chosen);
            Assert.Equal(plain.Interaction, chosen.Key);
            Assert.Equal(trace.Interactions.Max(o => o.Total), chosen.Total);
            Assert.Equal(trace.Score, trace.Outcome.Sum(c => c.Value), 6);
            if (plain.Interaction == "talk") Assert.Equal(plain.Subject.Title, trace.Subjects.Single(o => o.Chosen).Label);
        }
    }

    [Fact]
    public void ChatsMoveTheRelationshipFromWhereTheSlidersPutIt()
    {
        var result = new Simulator(Bank()).Run(Request("Sweethearts", 6));
        var first = result.Turns[0];
        Assert.NotEqual((short)80, first.Speaker.Str);
        Assert.Equal(result.Turns[^1].Speaker.Str, result.Speaker.Str);
        Assert.InRange(result.Speaker.Str, (short)-100, (short)100);
        Assert.True(result.Knowledge > 0.5);
    }

    [Fact]
    public void ItSaysWhenTheSpeakerMisreadsTheListener()
    {
        var turn = new Simulator(Bank()).Run(Request("Bad day at home", 1)).Turns[0];
        Assert.Contains(turn.Notes, n => n.Contains("does not notice"));
        Assert.DoesNotContain(turn.Trace.Interactions, o => o.Key == "cheerup");
    }

    [Fact]
    public void AThousandSeedsAreCountedAndRulesChecked()
    {
        var sim = new Simulator(Bank());
        var request = Request("Bad day at home");
        var batch = sim.Batch(request);
        Assert.Equal(1000, batch.Interactions.Values.Sum());
        Assert.Equal(1000, batch.Qualities.Values.Sum());

        // a seed reported for a broken rule shows that same thing when opened as a turn
        var flirt = batch.Rules.Single(r => r.Rule == "No flirting with someone in a bad mood");
        Assert.True(flirt.Count > 0);
        request.Turns.Add(new Turn { Seed = flirt.FirstSeed });
        Assert.Equal("flirt", sim.Run(request).Turns[0].Interaction);
        Assert.Equal(0, batch.Rules.Single(r => r.Rule.StartsWith("No flirting below")).Count);
    }

    [Fact]
    public void ATopicPickedByThePlayerIsOneOfTheOfferedOnes()
    {
        var sim = new Simulator(Bank());
        var request = Request("Bad day at home", 2);
        var offer = sim.Offer(request);
        request.Turns.Add(new Turn { Kind = "talk", Subject = 1, Tone = "bold", Words = "Seen the sky?" });
        var turn = sim.Run(request).Turns[2];
        Assert.Equal(offer.Rows[1].Title, turn.Topic);
        Assert.Equal("Bold", turn.Tone);
        Assert.Equal("Seen the sky?", turn.Lines[0][1]);
    }

    [Fact]
    public void NewsIsToldAndBadHistoryMakesThingsCareful()
    {
        var sim = new Simulator(Bank());
        var told = sim.Run(Request("News to tell", 6)).Turns.FirstOrDefault(t => t.Interaction == "gossip");
        Assert.NotNull(told);
        Assert.True(told.Lines.Count >= 2);

        var tense = sim.Run(Request("After an argument", 1)).Turns[0];
        Assert.True(tense.HeldBack || tense.Notes.Any(n => n.Contains("tense")));
    }

    [Fact]
    public void ATalkGoesAsWellAsTheListenerLikesTheTopic()
    {
        var subject = new AiSubject { Id = "x", Title = "X", Interest = 4, Skill = SkillKind.Cooking };
        var a = new RawSim { Cooking = 300 };
        var b = new RawSim { Cooking = 400 };
        Assert.Equal(2, TalkRules.Quality(a, b, subject));              // bored by it (1), but both cook
        b.Interests[4] = 900;
        Assert.Equal(3, TalkRules.Quality(a, b, subject));
        Assert.Equal(Tone.Playful, TalkRules.OwnTone(new RawSim { Playful = 700 }, subject));
    }
}
