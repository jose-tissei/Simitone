using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Simitone.Mods;
using Xunit;

public class ModHostTests
{
    private class Probe : IModule
    {
        private readonly List<string> _calls;
        public Probe(string id, List<string> calls) { Id = id; _calls = calls; }
        public string Id { get; }
        public void Start(ModContext context) { _calls.Add("start " + Id); context.Log("hello"); }
        public void Stop() => _calls.Add("stop " + Id);
    }

    private readonly List<string> _calls = new List<string>();
    private readonly List<string> _log = new List<string>();

    private ModHost Host(params string[] ini)
    {
        var host = new ModHost(ModsConfig.Parse(ini), _log.Add);
        foreach (var id in new[] { "pie", "pages", "convo" }) host.Register(new Probe(id, _calls));
        return host;
    }

    [Fact]
    [Trait("Req", "HOST-01")]
    public void ModulesStartInRegistrationOrderAndStopInReverse()
    {
        var host = Host();
        host.Start();
        host.Stop();
        Assert.Equal(new[] { "start pie", "start pages", "start convo", "stop convo", "stop pages", "stop pie" }, _calls);
    }

    [Fact]
    [Trait("Req", "HOST-01")]
    public void EveryModuleIsLoggedWithItsState()
    {
        Host("[modules]", "pages=off").Start();
        Assert.Equal(new[] { "module pie: on", "module pages: off", "module convo: on" }, _log.Where(l => l.StartsWith("module ")));
        Assert.Contains("[pie] hello", _log);
    }

    [Fact]
    [Trait("Req", "HOST-04")]
    public void ADisabledModuleIsNeverStarted()
    {
        var host = Host("[modules]", "pages=off");
        host.Start();
        host.Stop();
        Assert.DoesNotContain(_calls, c => c.EndsWith(" pages"));
        Assert.Equal(new[] { "pie", "convo" }, _calls.Where(c => c.StartsWith("start")).Select(c => c.Substring(6)));
    }

    [Theory]
    [Trait("Req", "HOST-04")]
    [InlineData("pie=off", false)]
    [InlineData("PIE = False", false)]
    [InlineData("pie=0", false)]
    [InlineData("pie=on", true)]
    [InlineData("; pie=off", true)]
    public void ModsIniSwitchesAModule(string line, bool enabled) =>
        Assert.Equal(enabled, ModsConfig.Parse(new[] { "[modules]", line }).IsEnabled("pie"));

    [Fact]
    [Trait("Req", "HOST-04")]
    public void OnlyTheModulesSectionCountsAndAMissingFileEnablesAll()
    {
        Assert.True(ModsConfig.Parse(new[] { "pie=off", "[other]", "pie=off" }).IsEnabled("pie"));
        Assert.True(ModsConfig.Load(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".ini")).IsEnabled("pie"));
    }

    [Fact]
    public void ADuplicateIdAndLateRegistrationAreRefused()
    {
        var host = Host();
        Assert.Throws<ArgumentException>(() => host.Register(new Probe("PIE", _calls)));
        host.Start();
        Assert.Throws<InvalidOperationException>(() => host.Register(new Probe("late", _calls)));
    }

    private class Failing : IModule
    {
        public bool Stopped;
        public bool FailOnStart, FailOnStop;
        public string Id => "bad";
        public void Start(ModContext context) { if (FailOnStart) throw new InvalidOperationException("boom"); }
        public void Stop() { Stopped = true; if (FailOnStop) throw new InvalidOperationException("stop boom"); }
    }

    [Theory]
    [Trait("Req", "HOST-03")]
    [InlineData(false)]
    [InlineData(true)]
    public void AThrowingModuleIsTurnedOffAndTheOthersCarryOn(bool failOnStop)
    {
        var notices = new List<string>();
        var bad = new Failing { FailOnStop = failOnStop };
        var good = new Probe("good", _calls);
        var host = new ModHost(new ModsConfig(), _log.Add, notices.Add);
        host.Register(bad);
        host.Register(good);
        host.Start();

        var after = 0;
        Assert.False(host.Dispatch(bad, () => throw new InvalidOperationException("boom")));
        Assert.False(host.Dispatch(bad, () => after++));
        Assert.True(host.Dispatch(good, () => after++));

        Assert.Equal(1, after);
        Assert.True(bad.Stopped);
        Assert.Equal(new[] { "good" }, host.Running);
        var fault = Assert.Single(_log, l => l.StartsWith("ModHost fault"));
        Assert.Contains("module bad", fault);
        Assert.Contains("boom", fault);
        Assert.Contains("AThrowingModule", fault); // the stack
        Assert.Contains("bad", Assert.Single(notices));
    }

    [Fact]
    [Trait("Req", "HOST-03")]
    public void AFailureAtStartDoesNotStopTheRestFromStarting()
    {
        var host = new ModHost(new ModsConfig(), _log.Add, _ => throw new InvalidOperationException("no screen"));
        host.Register(new Failing { FailOnStart = true });
        host.Register(new Probe("good", _calls));
        host.Start();

        Assert.Equal(new[] { "good" }, host.Running);
        Assert.Contains(_log, l => l.StartsWith("could not show the notice"));
    }

    [Fact]
    public void LogLinesAreAppended()
    {
        var path = Path.GetTempFileName();
        new ModLog(path).Write("one");
        new ModLog(path).Write("two");
        var lines = File.ReadAllLines(path);
        File.Delete(path);
        Assert.Equal(new[] { "one", "two" }, lines.Select(l => l.Substring(20)));
    }
}
