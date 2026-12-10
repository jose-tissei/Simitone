namespace Simitone.Mods
{
    /// <summary>A feature that can be switched off on its own (mods.ini). Subscribes to the game only through its context.</summary>
    public interface IModule
    {
        /// <summary>Name used in mods.ini and the log, e.g. "pie".</summary>
        string Id { get; }
        void Start(ModContext context);
        void Stop();
    }
}
