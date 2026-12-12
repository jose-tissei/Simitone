using FSO.Client;
using FSO.Client.UI.Controls;
using FSO.Client.UI.Framework;
using FSO.Common.Utils;
using Simitone.Client.UI.Panels;
using Simitone.Client.UI.Screens;

namespace Simitone.Mods
{
    /// <summary>A plain message box in the game, for objects and modules that have something to tell the player.</summary>
    public static class Notice
    {
        public static void Show(string title, string message) => GameThread.NextUpdate(_ =>
        {
            if (!(GameFacade.Screens?.CurrentUIScreen is TS1GameScreen)) return;
            UIScreen.GlobalShowDialog(new UIMobileAlert(new UIAlertOptions { Title = title, Message = message, Buttons = UIAlertButton.Ok() }), true);
        });
    }
}
