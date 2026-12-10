using FSO.Client;
using FSO.LotView;
using FSO.UI;
using Simitone.Client;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Simitone.Windows
{
    public class GameStartProxy
    {
        public void Start(bool useDX)
        {
            GameFacade.DirectX = useDX;
            World.DirectX = useDX;
            var focus = BackgroundWindow.CurrentFocus();
            SimitoneGame game = new SimitoneGame();
            if (BackgroundWindow.Enabled) BackgroundWindow.Apply(game, focus);

            game.Run();
            game.Dispose();
        }
    }
}
