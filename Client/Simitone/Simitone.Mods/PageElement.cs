using FSO.Client.UI.Framework;
using FSO.Common.Utils;

namespace Simitone.Mods
{
    /// <summary>
    /// A page that is a UI element on the current screen. Closing hides it at once and takes it off on the next frame:
    /// a page can be closed while the screen is walking its children (a fault in Draw), where removing would crash.
    /// </summary>
    public abstract class PageElement : UIContainer, IPage
    {
        private bool _attached;

        public abstract bool PausesGame { get; }

        public virtual void Attach()
        {
            _attached = true;
            Visible = true;
            UIScreen.Current.Add(this);
        }

        public virtual void Detach()
        {
            _attached = false;
            Visible = false;
            GameThread.NextUpdate(state => { if (!_attached) Parent?.Remove(this); });
        }
    }
}
