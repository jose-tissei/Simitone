using FSO.Client.UI.Controls;
using FSO.Client.UI.Framework;
using Microsoft.Xna.Framework;

namespace Simitone.Mods
{
    /// <summary>
    /// A bare page that the Options button opens and closes. Only registered with -testhook -testpage, to check the page
    /// host in the game.
    /// </summary>
    public class TestPageModule : IModule, IPage
    {
        private TestPageElement _element;

        public string Id => "testpage";
        public bool PausesGame => true;

        public void Start(ModContext context) => context.Hooks.OptionsRequested(frontend =>
        {
            if (context.Pages.IsOpen(this)) context.Pages.Close(this);
            else context.Pages.Open(this);
            return true;
        });

        public void Stop() { }

        public void Attach()
        {
            _element = new TestPageElement();
            UIScreen.Current.Add(_element);
        }

        public void Detach()
        {
            _element.Parent?.Remove(_element);
            _element = null;
        }
    }

    internal class TestPageElement : UIContainer
    {
        public TestPageElement() => Add(new UILabel { Caption = "Test page", Position = new Vector2(40, 200) });
    }
}
