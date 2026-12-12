namespace Simitone.Mods.Objects
{
    /// <summary>
    /// How a SimAntics script reaches a mod. A script calls a routine number nobody defined; the host sees the call
    /// before the engine looks it up, runs the module's C# routine and ends the call as true. The numbers are the top
    /// of the game-wide range (4000..4095), which no game or downloaded object uses.
    /// </summary>
    public static class ModRoutines
    {
        public const ushort First = 4000;
        public const ushort Last = 4095;

        public static bool IsRoutine(ushort number) => number >= First && number <= Last;
    }
}
