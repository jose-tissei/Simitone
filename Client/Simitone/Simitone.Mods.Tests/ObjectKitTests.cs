using System.IO;
using System.Linq;
using FSO.Files.Formats.IFF;
using FSO.Files.Formats.IFF.Chunks;
using Simitone.Mods.Objects;
using Xunit;

namespace Simitone.Mods.Tests
{
    /// <summary>The object kit builds a file the game reads back as the object that was described (OBJ-04).</summary>
    public class ObjectKitTests
    {
        public static ObjectSpec Spec()
        {
            // 8 x 6: a red block on the left, a blue one on the right, see-through in between and below
            var rgba = new byte[8 * 6 * 4];
            for (var y = 0; y < 4; y++)
                for (var x = 0; x < 8; x++)
                {
                    var o = (y * 8 + x) * 4;
                    if (x < 3) { rgba[o] = 200; rgba[o + 3] = 255; }
                    else if (x >= 5) { rgba[o + 2] = 200; rgba[o + 3] = 255; }
                }
            var spec = new ObjectSpec { Guid = 0x5E570010, Name = "Kit Thing", Price = 250, Width = 8, Height = 6, Rgba = rgba };
            spec.Interactions.Add(new KitInteraction { Label = "Look", Routine = ModRoutines.First });
            spec.Interactions.Add(new KitInteraction { Label = "Poke", Routine = ModRoutines.First + 1 });
            return spec;
        }

        private static IffFile Read(byte[] bytes)
        {
            var path = Path.Combine(Path.GetTempPath(), "kit-" + System.Guid.NewGuid().ToString("N") + ".iff");
            File.WriteAllBytes(path, bytes);
            try { return new IffFile(path); }
            finally { File.Delete(path); }
        }

        [Fact, Trait("Req", "OBJ-04")]
        public void TheFileHoldsTheDescribedObject()
        {
            var iff = Read(ObjectKit.Build(Spec()));
            var obj = iff.List<OBJD>().Single();
            Assert.Equal(0x5E570010u, obj.GUID);
            Assert.Equal("Kit Thing", obj.ChunkLabel);
            Assert.Equal(250, obj.Price);
            Assert.Equal(1, obj.NumGraphics);
            Assert.Equal(ObjectKit.ObjectChunk, obj.TreeTableID);
        }

        [Fact, Trait("Req", "OBJ-04")]
        public void EveryInteractionCallsItsModRoutine()
        {
            var iff = Read(ObjectKit.Build(Spec()));
            var ttab = iff.Get<TTAB>(ObjectKit.ObjectChunk);
            Assert.Equal(2, ttab.Interactions.Length);
            var labels = iff.Get<TTAs>(ObjectKit.ObjectChunk);
            Assert.Equal("Look", labels.GetString((int)ttab.Interactions[0].TTAIndex));
            Assert.Equal("Poke", labels.GetString((int)ttab.Interactions[1].TTAIndex));
            for (var i = 0; i < 2; i++)
            {
                var bhav = iff.Get<BHAV>(ttab.Interactions[i].ActionFunction);
                Assert.NotNull(bhav);
                Assert.Equal(ModRoutines.First + i, bhav.Instructions.Single().Opcode);
            }
        }

        [Fact, Trait("Req", "OBJ-04")]
        public void ThePictureComesBackPixelForPixelAtEveryZoom()
        {
            var iff = Read(ObjectKit.Build(Spec()));
            var sprites = iff.Get<SPR2>(ObjectKit.ObjectChunk);
            Assert.Equal(3, sprites.Frames.Length);
            Assert.Equal(new[] { 8, 4, 2 }, sprites.Frames.Select(f => f.Width).ToArray());
            var full = sprites.Frames[0];
            full.DecodeIfRequired(false);
            Assert.Equal(200, full.GetPixel(0, 0).R);
            Assert.Equal(0, full.GetPixel(0, 0).B);
            Assert.Equal(200, full.GetPixel(7, 3).B);
            Assert.Equal(0, full.GetPixel(4, 0).A); // between the blocks
            Assert.Equal(0, full.GetPixel(0, 5).A); // under them

            var dgrp = iff.Get<DGRP>(ObjectKit.ObjectChunk);
            Assert.Equal(12, dgrp.Images.Length); // four directions, three zooms
            Assert.All(dgrp.Images, i => Assert.Single(i.Sprites));
        }

        [Fact, Trait("Req", "OBJ-04")]
        public void ADescriptionThatCannotWorkIsRefused()
        {
            var bad = Spec();
            bad.Interactions[0].Routine = 12; // a game routine, not one for mods
            Assert.Throws<System.ArgumentException>(() => ObjectKit.Build(bad));
            var small = Spec();
            small.Rgba = new byte[10];
            Assert.Throws<System.ArgumentException>(() => ObjectKit.Build(small));
        }

        [Fact, Trait("Req", "OBJ-04")]
        public void APictureWithManyColoursStillFitsThePalette()
        {
            var spec = Spec();
            spec.Width = 20; spec.Height = 20;
            spec.Rgba = new byte[20 * 20 * 4];
            for (var i = 0; i < 400; i++) { spec.Rgba[i * 4] = (byte)i; spec.Rgba[i * 4 + 1] = (byte)(i * 7); spec.Rgba[i * 4 + 2] = (byte)(i * 13); spec.Rgba[i * 4 + 3] = 255; }
            var sprites = Read(ObjectKit.Build(spec)).Get<SPR2>(ObjectKit.ObjectChunk);
            sprites.Frames[0].DecodeIfRequired(false);
            Assert.Equal(255, sprites.Frames[0].GetPixel(0, 0).A);
        }
    }
}
