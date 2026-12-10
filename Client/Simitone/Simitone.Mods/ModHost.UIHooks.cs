using System;
using System.Collections.Generic;
using FSO.Client.UI.Framework;
using Simitone.Client.Hooks;
using Simitone.Client.UI.Panels;
using Simitone.Client.UI.Screens;

namespace Simitone.Mods
{
    // the interface side of the host, like ModHost.Hooks.cs for the engine
    public partial class ModHost
    {
        internal readonly List<(IModule Module, Func<PieRequest, bool> Handler)> PieRequests = new();
        internal readonly List<(IModule Module, Func<UISimitoneFrontend, bool> Handler)> OptionRequests = new();
        internal readonly List<(IModule Module, Action<UIMainPanel> Handler)> MainPanels = new();
        internal readonly List<(IModule Module, Action<UIScreen> Handler)> Screens = new();
        internal readonly List<(IModule Module, Action<TS1GameScreen> Handler)> LotsEntered = new();
        internal readonly List<(IModule Module, Action<TS1GameScreen> Handler)> LotsLeft = new();

        private void WireUI()
        {
            // the host's own: pages never outlive the lot or screen they were opened on
            UIHooks.ScreenChanged += ClosePages;
            UIHooks.LotLeft += ClosePagesWithLot;
            if (PieRequests.Count > 0) UIHooks.PieMenuRequested += OnPieRequest;
            if (OptionRequests.Count > 0) UIHooks.OptionsRequested += OnOptionsRequest;
            if (MainPanels.Count > 0) UIHooks.MainPanelCreated += OnMainPanel;
            if (Screens.Count > 0) UIHooks.ScreenChanged += OnScreen;
            if (LotsEntered.Count > 0) UIHooks.LotEntered += OnLotEntered;
            if (LotsLeft.Count > 0) UIHooks.LotLeft += OnLotLeft;
        }

        private void UnwireUI()
        {
            UIHooks.ScreenChanged -= ClosePages;
            UIHooks.LotLeft -= ClosePagesWithLot;
            UIHooks.PieMenuRequested -= OnPieRequest;
            UIHooks.OptionsRequested -= OnOptionsRequest;
            UIHooks.MainPanelCreated -= OnMainPanel;
            UIHooks.ScreenChanged -= OnScreen;
            UIHooks.LotEntered -= OnLotEntered;
            UIHooks.LotLeft -= OnLotLeft;
            PieRequests.Clear();
            OptionRequests.Clear();
            MainPanels.Clear();
            Screens.Clear();
            LotsEntered.Clear();
            LotsLeft.Clear();
        }

        private void ClosePages(UIScreen screen) => Pages.CloseAll();
        private void ClosePagesWithLot(TS1GameScreen screen) => Pages.CloseAll();

        // the first module that says it took the request wins; one that throws counts as not having taken it
        private bool Ask<T>(List<(IModule Module, Func<T, bool> Handler)> handlers, T request)
        {
            foreach (var (module, handler) in handlers)
            {
                var taken = false;
                if (Dispatch(module, () => taken = handler(request)) && taken) return true;
            }
            return false;
        }

        private void Tell<T>(List<(IModule Module, Action<T> Handler)> handlers, T argument)
        {
            foreach (var (module, handler) in handlers) Dispatch(module, () => handler(argument));
        }

        internal bool OnPieRequest(PieRequest request) => Ask(PieRequests, request);
        internal bool OnOptionsRequest(UISimitoneFrontend frontend) => Ask(OptionRequests, frontend);
        internal void OnMainPanel(UIMainPanel panel) => Tell(MainPanels, panel);
        internal void OnScreen(UIScreen screen) => Tell(Screens, screen);
        internal void OnLotEntered(TS1GameScreen screen) => Tell(LotsEntered, screen);
        internal void OnLotLeft(TS1GameScreen screen) => Tell(LotsLeft, screen);
    }
}
