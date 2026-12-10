using System.Collections.Generic;
using System.Linq;
using Simitone.Client.UI.Panels;

namespace Simitone.Mods
{
    /// <summary>A window, menu or overlay a module shows. It only puts itself on screen and takes itself off.</summary>
    public interface IPage
    {
        /// <summary>Whether the simulation stops while this page is open.</summary>
        bool PausesGame { get; }
        void Attach();
        void Detach();
    }

    /// <summary>What a pausing page changes and has to give back.</summary>
    public interface IGameState
    {
        /// <summary>The simulation speed multiplier, or null when no lot is loaded.</summary>
        int? Speed { get; set; }
        /// <summary>Live, Buy, Build or Options, or null when no lot is loaded.</summary>
        UIMainPanelMode? Mode { get; set; }
    }

    /// <summary>
    /// The one owner of every page (OPT-02): it alone knows what is open. All pages close when the lot or the screen goes
    /// away, a switched-off module takes its pages with it, and a pausing page closes the menus (pages that do not
    /// pause). When the last pausing page closes, the speed and mode from
    /// before the first one opened come back (OPT-04).
    /// </summary>
    public class PageHost
    {
        private readonly ModHost _host;
        private readonly IGameState _game;
        private readonly List<(IModule Owner, IPage Page)> _open = new();
        private (int? Speed, UIMainPanelMode? Mode) _before;

        internal PageHost(ModHost host, IGameState game)
        {
            _host = host;
            _game = game;
        }

        public bool IsOpen(IPage page) => _open.Any(o => o.Page == page);

        internal void Open(IModule owner, IPage page)
        {
            if (IsOpen(page)) return;
            var pauses = page.PausesGame;
            // a window takes the place of whatever menus were up
            if (pauses)
                foreach (var menu in _open.Where(o => !o.Page.PausesGame).ToList()) Close(menu.Page, false);
            if (pauses && !_open.Any(o => o.Page.PausesGame) && _game != null)
            {
                _before = (_game.Speed, _game.Mode);
                _game.Speed = 0;
            }
            _open.Add((owner, page));
            _host.Dispatch(owner, page.Attach);
        }

        public void Close(IPage page) => Close(page, true);

        internal void CloseOwnedBy(IModule owner)
        {
            foreach (var entry in _open.Where(o => o.Owner == owner).ToList()) Close(entry.Page, true);
        }

        /// <summary>For when the lot or screen under the pages is going away: nothing is restored.</summary>
        internal void CloseAll()
        {
            foreach (var entry in _open.ToList()) Close(entry.Page, false);
        }

        private void Close(IPage page, bool restore)
        {
            var index = _open.FindIndex(o => o.Page == page);
            if (index < 0) return;
            var owner = _open[index].Owner;
            _open.RemoveAt(index);
            // not Dispatch: a module that has just been switched off still has to take its page down
            _host.Detach(owner, page);
            if (!restore || _game == null || !page.PausesGame || _open.Any(o => o.Page.PausesGame)) return;
            if (_before.Mode != null) _game.Mode = _before.Mode;
            if (_before.Speed != null) _game.Speed = _before.Speed;
        }
    }

    /// <summary>A module's view of the page host: what it opens belongs to it.</summary>
    public class ModPages
    {
        private readonly PageHost _pages;
        private readonly IModule _module;

        internal ModPages(PageHost pages, IModule module)
        {
            _pages = pages;
            _module = module;
        }

        public void Open(IPage page) => _pages.Open(_module, page);
        public void Close(IPage page) => _pages.Close(page);
        public bool IsOpen(IPage page) => _pages.IsOpen(page);
    }
}
