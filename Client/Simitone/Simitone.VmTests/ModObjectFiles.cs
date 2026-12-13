using System.IO;
using FSO.Files.Formats.IFF;
using FSO.Files.Formats.IFF.Chunks;
using Simitone.Mods.Objects;

namespace Simitone.VmTests
{
    /// <summary>Tiny object files made on the spot, to see that the folder for mod objects is read (.specs/features/objects).</summary>
    public static class ModObjectFiles
    {
        public const uint NewGuid = 0x5E570001;
        public const uint TvGuid = 0xC192DACC; // a game object: a mod may not replace it

        public static void Write(string folder)
        {
            Directory.CreateDirectory(folder);
            Write(Path.Combine(folder, "newthing.iff"), NewGuid, "Test Thing");
            Directory.CreateDirectory(Path.Combine(folder, "sub"));
            Write(Path.Combine(folder, "sub", "imposter.iff"), TvGuid, "Imposter");
            File.WriteAllText(Path.Combine(folder, "notes.txt"), "not an object");
            File.WriteAllBytes(Path.Combine(folder, "kit.iff"), ObjectKit.Build(KitSpec()));
            Simitone.Mods.Seasons.WeatherStation.Install(folder);
            Simitone.Mods.Seasons.Snowman.Install(folder);
            Simitone.Mods.Seasons.WeatherStone.Install(folder);
        }

        /// <summary>An object made by the kit: a 16 x 16 green square with two interactions into mod routines.</summary>
        public const uint KitGuid = 0x5E570020;
        public const ushort LookRoutine = ModRoutines.First + 10;
        public const ushort PokeRoutine = ModRoutines.First + 11;

        public static ObjectSpec KitSpec()
        {
            var rgba = new byte[16 * 16 * 4];
            for (var i = 0; i < 256; i++) { rgba[i * 4 + 1] = 160; rgba[i * 4 + 3] = 255; }
            var spec = new ObjectSpec { Guid = KitGuid, Name = "Kit Square", Price = 40, Width = 16, Height = 16, Rgba = rgba };
            spec.Interactions.Add(new KitInteraction { Label = "Look", Routine = LookRoutine });
            spec.Interactions.Add(new KitInteraction { Label = "Poke", Routine = PokeRoutine });
            return spec;
        }

        private static void Write(string path, uint guid, string name)
        {
            var iff = new IffFile();
            iff.AddChunk(new OBJD
            {
                ChunkID = 0x80, ChunkLabel = name, GUID = guid, NumGraphics = 1, FunctionFlags = 1, Price = 100,
                ObjectType = OBJDType.Normal, ChunkProcessed = true,
            });
            var was = IffFile.TargetTS1;
            IffFile.TargetTS1 = true; // the game's own object format
            try { using var stream = File.Create(path); iff.Write(stream); }
            finally { IffFile.TargetTS1 = was; }
        }
    }
}
