namespace Simitone.Mods.Pie
{
    /// <summary>Our pie menu instead of the game's (PIE-01), with the filtered interaction list (PIE-04).</summary>
    public class PieModule : IModule
    {
        private PieMenu _open;

        public string Id => "pie";

        public void Start(ModContext context)
        {
            context.Hooks.PieMenuBuilt(PieFilter.Apply);
            context.Hooks.PieMenuRequested(request =>
            {
                if (_open != null) context.Pages.Close(_open);
                _open = new PieMenu(request, context);
                context.Pages.Open(_open);
                // false (the game shows its own) if it could not be shown
                return context.Pages.IsOpen(_open);
            });
        }

        public void Stop() => _open = null;
    }
}
