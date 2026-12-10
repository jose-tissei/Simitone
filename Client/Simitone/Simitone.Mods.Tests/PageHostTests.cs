using System;
using System.Collections.Generic;
using Simitone.Client.UI.Panels;
using Simitone.Mods;
using Xunit;

public class PageHostTests
{
    private class Game : IGameState
    {
        public int? Speed { get; set; } = 3;
        public UIMainPanelMode? Mode { get; set; } = UIMainPanelMode.BUY;
    }

    private class Page : IPage
    {
        public bool PausesGame { get; set; } = true;
        public int Attached, Detached;
        public bool FailAttach, FailDetach;
        public void Attach() { Attached++; if (FailAttach) throw new InvalidOperationException("attach"); }
        public void Detach() { Detached++; if (FailDetach) throw new InvalidOperationException("detach"); }
    }

    private class Module : IModule
    {
        public ModContext Context;
        public string Id => "pages";
        public void Start(ModContext context) => Context = context;
        public void Stop() { }
    }

    private readonly Game _game = new Game();
    private readonly Module _module = new Module();
    private readonly List<string> _log = new List<string>();

    private ModHost Host()
    {
        var host = new ModHost(new ModsConfig(), _log.Add, null, _game);
        host.Register(_module);
        host.Start();
        return host;
    }

    [Fact]
    [Trait("Req", "OPT-02")]
    public void TheHostKnowsWhatIsOpen()
    {
        var host = Host();
        var page = new Page();
        var pages = _module.Context.Pages;
        for (var i = 0; i < 200; i++)
        {
            pages.Open(page);
            pages.Open(page); // already open: nothing happens
            Assert.True(pages.IsOpen(page));
            pages.Close(page);
            pages.Close(page);
            Assert.False(pages.IsOpen(page));
        }
        Assert.Equal((200, 200), (page.Attached, page.Detached));
        host.Stop();
    }

    [Fact]
    [Trait("Req", "OPT-04")]
    public void SpeedAndModeComeBackWhenTheLastPausingPageCloses()
    {
        var host = Host();
        Page first = new Page(), second = new Page(), overlay = new Page { PausesGame = false };
        var pages = _module.Context.Pages;

        pages.Open(overlay);
        Assert.Equal(3, _game.Speed);
        pages.Open(first);
        pages.Open(second);
        Assert.Equal(0, _game.Speed);
        _game.Mode = UIMainPanelMode.OPTIONS;
        pages.Close(first);
        Assert.Equal(0, _game.Speed);
        pages.Close(second);
        Assert.Equal(3, _game.Speed);
        Assert.Equal(UIMainPanelMode.BUY, _game.Mode);
        host.Stop();
    }

    [Fact]
    [Trait("Req", "OPT-02")]
    public void AWindowClosesTheMenusAndAMenuDoesNotCloseTheWindow()
    {
        var host = Host();
        Page menu = new Page { PausesGame = false }, window = new Page();
        var pages = _module.Context.Pages;

        pages.Open(menu);
        pages.Open(window);
        Assert.False(pages.IsOpen(menu));
        Assert.Equal(1, menu.Detached);

        pages.Open(menu);
        Assert.True(pages.IsOpen(window));
        pages.Close(menu);
        pages.Close(window);
        Assert.Equal(3, _game.Speed);
        host.Stop();
    }

    [Fact]
    [Trait("Req", "OPT-02")]
    public void ClosingEverythingForANewScreenRestoresNothing()
    {
        var host = Host();
        var page = new Page();
        _module.Context.Pages.Open(page);
        host.Pages.CloseAll();
        Assert.False(host.Pages.IsOpen(page));
        Assert.Equal(1, page.Detached);
        Assert.Equal(0, _game.Speed);
        host.Stop();
    }

    [Theory]
    [Trait("Req", "HOST-03")]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void AFailingPageIsTakenDownAndItsModuleSwitchedOff(bool failAttach, bool failDetach)
    {
        var host = Host();
        var other = new Page();
        var bad = new Page { FailAttach = failAttach, FailDetach = failDetach };
        var pages = _module.Context.Pages;
        pages.Open(other);
        pages.Open(bad);
        pages.Close(bad);
        Assert.Empty(host.Running);
        Assert.False(pages.IsOpen(other));
        Assert.False(pages.IsOpen(bad));
        Assert.Equal(1, other.Detached);
        Assert.Equal(3, _game.Speed);
        Assert.Contains(_log, l => l.StartsWith("ModHost fault"));
        host.Stop();
    }
}
