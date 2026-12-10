using FSO.Client;
using FSO.Client.UI.Controls;
using FSO.Client.UI.Framework;
using FSO.Common.Rendering.Framework.Model;
using FSO.Common.Utils;
using Simitone.Client.UI.Panels;
using Simitone.Client.UI.Screens;

namespace Simitone.Mods
{
    /// <summary>
    /// The in-game "a mod was turned off" message. A fault can happen before there is anything to show it on (at start
    /// up, or while loading), so it waits for the game screen.
    /// </summary>
    public static class FaultNotice
    {
        public static void Show(string message) => GameThread.NextUpdate(state => TryShow(message, state));

        private static void TryShow(string message, UpdateState state)
        {
            if (!(GameFacade.Screens?.CurrentUIScreen is TS1GameScreen))
            {
                GameThread.NextUpdate(next => TryShow(message, next));
                return;
            }
            UIScreen.GlobalShowDialog(new UIMobileAlert(new UIAlertOptions
            {
                Title = "Mod turned off",
                Message = message,
                Buttons = UIAlertButton.Ok(),
            }), true);
        }
    }
}
