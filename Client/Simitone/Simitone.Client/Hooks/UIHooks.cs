using System;
using System.Collections.Generic;
using FSO.Client.UI.Framework;
using FSO.SimAntics;
using Microsoft.Xna.Framework;
using Simitone.Client.UI.Panels;
using Simitone.Client.UI.Screens;

namespace Simitone.Client.Hooks
{
    /// <summary>The player asked for the pie menu of an object: what the game would show, and where.</summary>
    public class PieRequest
    {
        public List<VMPieMenuInteraction> Menu;
        public VMEntity Target;
        public VMEntity Caller;
        public UILotControl LotControl;
        /// <summary>The click, in window pixels.</summary>
        public Point ScreenPoint;
    }

    /// <summary>
    /// The places where code outside the client can react to the interface. The client only calls these; with nothing
    /// subscribed each is a null check. One subscriber is expected: Simitone's ModHost, which isolates its modules.
    /// The two Func hooks return true to replace what the game would have done.
    /// </summary>
    public static class UIHooks
    {
        public static Func<PieRequest, bool> PieMenuRequested;
        public static Func<UISimitoneFrontend, bool> OptionsRequested;
        public static event Action<UIMainPanel> MainPanelCreated;
        public static event Action<UIScreen> ScreenChanged;
        public static event Action<TS1GameScreen> LotEntered;
        public static event Action<TS1GameScreen> LotLeft;

        internal static bool OnPieMenuRequested(PieRequest request) => PieMenuRequested?.Invoke(request) ?? false;
        internal static bool OnOptionsRequested(UISimitoneFrontend frontend) => OptionsRequested?.Invoke(frontend) ?? false;
        internal static void OnMainPanelCreated(UIMainPanel panel) => MainPanelCreated?.Invoke(panel);
        internal static void OnScreenChanged(UIScreen screen) => ScreenChanged?.Invoke(screen);
        internal static void OnLotEntered(TS1GameScreen screen) => LotEntered?.Invoke(screen);
        internal static void OnLotLeft(TS1GameScreen screen) => LotLeft?.Invoke(screen);
    }
}
