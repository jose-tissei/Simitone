using System.IO;
using FSO.Files.Formats.IFF;
using FSO.Files.Formats.IFF.Chunks;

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
