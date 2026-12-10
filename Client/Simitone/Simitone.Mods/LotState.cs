using FSO.Client.UI.Framework;
using Simitone.Client.UI.Panels;
using Simitone.Client.UI.Screens;

namespace Simitone.Mods
{
    /// <summary>The loaded lot's speed and mode, as the game screen has them.</summary>
    public class LotState : IGameState
    {
        private static TS1GameScreen Screen => UIScreen.Current as TS1GameScreen;

        public int? Speed
        {
            get => Screen?.vm?.SpeedMultiplier;
            set { if (Screen?.vm != null && value != null) Screen.vm.SpeedMultiplier = value.Value; }
        }

        public UIMainPanelMode? Mode
        {
            get => Screen?.Frontend?.MainPanel?.Mode;
            set { if (value != null && value != Mode) Screen?.Frontend?.MainPanel?.SetMode(value.Value); }
        }
    }
}
