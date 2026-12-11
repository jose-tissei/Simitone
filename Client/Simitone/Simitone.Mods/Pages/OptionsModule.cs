using System.IO;
using Simitone.Mods.Conversations;
using Simitone.Mods.Devices;
using Simitone.Mods.Seasons;

namespace Simitone.Mods.Pages
{
    /// <summary>Our Options page instead of the game's bottom bar (OPT-01).</summary>
    public class OptionsModule : IModule
    {
        private readonly ModSettings _settings;
        private readonly ConversationsModule _conversations;
        private readonly SwitchOffModule _switchOff;
        private readonly SeasonsModule _seasons;
        private OptionsPage _page;

        /// <param name="conversations">Whose switches the page shows; null shows none.</param>
        public OptionsModule(ModSettings settings, ConversationsModule conversations = null, SwitchOffModule switchOff = null, SeasonsModule seasons = null)
        {
            _settings = settings;
            _conversations = conversations;
            _switchOff = switchOff;
            _seasons = seasons;
        }

        public string Id => "options";

        public void Start(ModContext context) => context.Hooks.OptionsRequested(frontend =>
        {
            if (_page != null && context.Pages.IsOpen(_page))
            {
                context.Pages.Close(_page);
                return true;
            }
            if (!File.Exists(OptionsPage.TemplatePath))
            {
                context.Log("missing " + OptionsPage.TemplatePath);
                return false; // the game shows its own
            }
            _page ??= new OptionsPage(context, _settings, _conversations, _switchOff, _seasons);
            context.Pages.Open(_page);
            return context.Pages.IsOpen(_page);
        });

        public void Stop() => _page = null;
    }
}
