using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FSO.Files.Formats.IFF;
using FSO.Files.Formats.IFF.Chunks;
using FSO.Files.Utils;
using Microsoft.Xna.Framework;

namespace Simitone.Mods.Objects
{
    /// <summary>One entry of an object's pie menu: its label and the mod routine that runs when a Sim picks it.</summary>
    public sealed class KitInteraction
    {
        public string Label = "";
        /// <summary>A number from <see cref="ModRoutines"/>: the routine a module registered with ModHooks.Routine.</summary>
        public ushort Routine;
    }

    /// <summary>What <see cref="ObjectKit"/> builds an object from. Pixels are RGBA, 4 bytes each, row by row.</summary>
    public sealed class ObjectSpec
    {
        public uint Guid;
        public string Name = "Object";
        public ushort Price = 100;
        /// <summary>The buy-mode category as the game's function flags (1 = seating, 2 = surfaces ... bit n is category n).</summary>
        public ushort FunctionFlags = 1 << 5;
        public ushort RoomFlags = 0x1F;
        public int Width, Height;
        public byte[] Rgba = new byte[0];
        /// <summary>Where it may stand, as the game's placement flags: 1 on a floor, 2 on the lawn, 4 in water, 256 on a slope. Default: floor, lawn or slope.</summary>
        public ushort Placement = 1 | 2 | 256;
        public List<KitInteraction> Interactions = new();
    }

    /// <summary>
    /// Builds the bytes of an object file from a description, so a mod can ship its own objects without art tools
    /// (.specs/features/objects). The result is an ordinary TS1 object file: put it in Documents\Simitone\Objects.
    /// Behaviour is not scripted here: every interaction is one SimAntics call into a mod routine, which is plain C#.
    /// </summary>
    public static class ObjectKit
    {
        public const ushort ObjectChunk = 0x80;
        private const ushort PrivateBhav = 0x1000;
        private const byte ZNear = 150; // depth of the flat sprite; the game's own sprites run from about 120 to 210, 255 is nothing
        private const ushort InitBhav = 0x1100;
        private const ushort ExpressionOpcode = 2; // the SimAntics primitive that sets a value
        private const int PlacementFlagsData = 42; // "placement flags" in the object's own data
        private const int AllowedHeightData = 4; // "allowed heights": bit 0 is floor level
        // instruction pointers of SimAntics
        private const byte ReturnFalse = 0xFF, ReturnTrue = 0xFE;
        private static readonly uint[] Directions = { 0x01, 0x04, 0x10, 0x40 };

        public static byte[] Build(ObjectSpec spec)
        {
            if (spec.Width <= 0 || spec.Height <= 0 || spec.Rgba.Length != spec.Width * spec.Height * 4)
                throw new ArgumentException("the picture needs Width x Height x 4 bytes of RGBA");
            if (spec.Interactions.Count == 0) throw new ArgumentException("an object needs at least one interaction");
            foreach (var i in spec.Interactions)
                if (!ModRoutines.IsRoutine(i.Routine)) throw new ArgumentException($"{i.Routine} is not a mod routine number");

            var iff = new IffFile();
            iff.AddChunk(new OBJD
            {
                ChunkID = ObjectChunk, ChunkLabel = spec.Name, GUID = spec.Guid, ObjectType = OBJDType.Normal,
                StackSize = 16, BaseGraphicID = ObjectChunk, NumGraphics = 1, TreeTableID = ObjectChunk,
                InteractionGroupID = 0, SubIndex = -1, Price = spec.Price, FunctionFlags = spec.FunctionFlags,
                RoomFlags = spec.RoomFlags, NumAttributes = 4, TileWidth = 1, BHAV_Init = InitBhav, ChunkProcessed = true,
            });
            iff.AddChunk(new BHAV
            {
                ChunkID = InitBhav, ChunkLabel = "Init", Type = 0, Args = 0, Locals = 0, Version = 0, ChunkProcessed = true,
                Instructions = new[]
                {
                    // what the game reads whenever the object is put down: where it may stand, and that it stands on the floor
                    new BHAVInstruction { Opcode = ExpressionOpcode, TruePointer = 1, FalsePointer = ReturnFalse, Operand = SetMyData(PlacementFlagsData, spec.Placement) },
                    new BHAVInstruction { Opcode = ExpressionOpcode, TruePointer = ReturnTrue, FalsePointer = ReturnFalse, Operand = SetMyData(AllowedHeightData, 1) },
                },
            });

            // the picture: one palette, one sprite per zoom (frame 0 full, 1 half, 2 quarter; in DGRPs zoom 3 is the near one), the same for the four directions
            var palette = Palette(spec.Rgba, out var map);
            iff.AddChunk(new PALT { ChunkID = ObjectChunk, Colors = palette, ChunkProcessed = true });
            var frames = new List<byte[]>();
            for (var zoom = 1; zoom <= 3; zoom++)
            {
                var w = Math.Max(1, spec.Width >> (zoom - 1));
                var h = Math.Max(1, spec.Height >> (zoom - 1));
                frames.Add(Frame(spec, map, w, h));
            }
            iff.AddChunk(new RawChunk("SPR2", ObjectChunk, spec.Name, Sprites(frames)));

            var dgrp = new DGRP { ChunkID = ObjectChunk, ChunkLabel = spec.Name, ChunkProcessed = true };
            var images = new List<DGRPImage>();
            foreach (var direction in Directions)
                for (uint zoom = 1; zoom <= 3; zoom++)
                {
                    var image = new DGRPImage(dgrp) { Direction = direction, Zoom = zoom };
                    image.Sprites = new[] { new DGRPSprite(dgrp) { SpriteID = ObjectChunk, SpriteFrameIndex = 3 - zoom } };
                    images.Add(image);
                }
            dgrp.Images = images.ToArray();
            iff.AddChunk(dgrp);

            var ttab = new TTAB { ChunkID = ObjectChunk, ChunkProcessed = true };
            var labels = new TTAs { ChunkID = ObjectChunk, ChunkProcessed = true };
            var texts = new List<STRItem>();
            var list = new List<TTABInteraction>();
            for (var i = 0; i < spec.Interactions.Count; i++)
            {
                var it = spec.Interactions[i];
                list.Add(new TTABInteraction
                {
                    ActionFunction = (ushort)(PrivateBhav + i), TestFunction = 0, MotiveEntries = new TTABMotiveEntry[0],
                    Flags = TTABFlags.AllowVisitors, TTAIndex = (uint)i, AttenuationCode = 1, AttenuationValue = 0,
                    AutonomyThreshold = 0, JoiningIndex = -1,
                });
                texts.Add(new STRItem(it.Label) { LanguageCode = 1 });
                iff.AddChunk(new BHAV
                {
                    ChunkID = (ushort)(PrivateBhav + i), ChunkLabel = it.Label, Type = 0, Args = 0, Locals = 0, Version = 0, ChunkProcessed = true,
                    Instructions = new[]
                    {
                        // call the mod routine; whatever it does the interaction ends well
                        new BHAVInstruction { Opcode = it.Routine, TruePointer = ReturnTrue, FalsePointer = ReturnTrue, Operand = new byte[8] },
                    },
                });
            }
            ttab.Interactions = list.ToArray();
            foreach (var i in ttab.Interactions) ttab.InteractionByIndex[i.TTAIndex] = i;
            labels.LanguageSets[0].Strings = texts.ToArray();
            iff.AddChunk(ttab);
            iff.AddChunk(labels);

            foreach (var chunk in iff.ListAll()) chunk.ChunkLabel ??= spec.Name;

            var was = IffFile.TargetTS1;
            IffFile.TargetTS1 = true; // the game's own object format
            try
            {
                using var stream = new MemoryStream();
                iff.Write(stream);
                return stream.ToArray();
            }
            finally { IffFile.TargetTS1 = was; }
        }

        // the operand of "expression": left (2 bytes), right (2), signed, operator, left scope, right scope
        private static byte[] SetMyData(int index, ushort value)
        {
            const byte assign = 5, myObject = 3, literal = 7;
            var bytes = new byte[8];
            bytes[0] = (byte)index;
            bytes[2] = (byte)value;
            bytes[3] = (byte)(value >> 8);
            bytes[5] = assign;
            bytes[6] = myObject;
            bytes[7] = literal;
            return bytes;
        }

        /// <summary>The colours of the picture,</summary> as at most 255 palette entries (entry 0 is the see-through one).</summary>
        private static Color[] Palette(byte[] rgba, out Func<byte, byte, byte, byte> map)
        {
            var colors = new List<(byte R, byte G, byte B)>();
            for (var i = 0; i < rgba.Length; i += 4)
            {
                if (rgba[i + 3] < 128) continue;
                var c = (rgba[i], rgba[i + 1], rgba[i + 2]);
                if (!colors.Contains(c)) colors.Add(c);
                if (colors.Count > 255) break;
            }
            var palette = new Color[256];
            if (colors.Count <= 255)
            {
                for (var i = 0; i < colors.Count; i++) palette[i + 1] = new Color(colors[i].R, colors[i].G, colors[i].B);
                var lookup = colors.Select((c, i) => (c, i)).ToDictionary(x => x.c, x => (byte)(x.i + 1));
                map = (r, g, b) => lookup[(r, g, b)];
            }
            else
            {
                // too many colours: six levels a channel (216 colours)
                for (var i = 0; i < 216; i++) palette[i + 1] = new Color((i / 36) * 51, (i / 6 % 6) * 51, (i % 6) * 51);
                map = (r, g, b) => (byte)(1 + (r + 25) / 51 * 36 + (g + 25) / 51 * 6 + (b + 25) / 51);
            }
            return palette;
        }

        // one sprite, nearest-neighbour scaled to w x h, in the game's compressed row format: runs of (z, colour) pairs
        private static byte[] Frame(ObjectSpec spec, Func<byte, byte, byte, byte> map, int w, int h)
        {
            using var stream = new MemoryStream();
            var io = IoWriter.FromStream(stream, ByteOrder.LITTLE_ENDIAN);
            io.WriteUInt16((ushort)w);
            io.WriteUInt16((ushort)h);
            io.WriteUInt32(0x3); // colours and a z buffer
            io.WriteUInt16(ObjectChunk); // palette
            io.WriteUInt16(0); // see-through colour
            io.WriteUInt16((ushort)(short)(-h + h / 4)); // y of the top left, from the tile centre
            io.WriteUInt16((ushort)(short)(-w / 2)); // x
            for (var y = 0; y < h; y++)
            {
                var row = new List<byte>();
                var pixels = new byte[w];
                var last = -1;
                for (var x = 0; x < w; x++)
                {
                    var sx = x * spec.Width / w;
                    var sy = y * spec.Height / h;
                    var o = (sy * spec.Width + sx) * 4;
                    if (spec.Rgba[o + 3] < 128) continue;
                    pixels[x] = map(spec.Rgba[o], spec.Rgba[o + 1], spec.Rgba[o + 2]);
                    last = x;
                }
                var cursor = 0;
                while (cursor <= last)
                {
                    var start = cursor;
                    var opaque = pixels[cursor] != 0;
                    while (cursor <= last && (pixels[cursor] != 0) == opaque) cursor++;
                    var count = cursor - start;
                    Add(row, (ushort)((opaque ? 1 : 3) << 13 | count));
                    if (opaque)
                        for (var x = start; x < cursor; x++) { row.Add(ZNear); row.Add(pixels[x]); }
                }
                io.WriteUInt16((ushort)(row.Count + 2));
                io.WriteBytes(row.ToArray());
            }
            io.WriteUInt16(5 << 13); // end of the sprite
            return stream.ToArray();
        }

        private static void Add(List<byte> bytes, ushort value) { bytes.Add((byte)value); bytes.Add((byte)(value >> 8)); }

        // the TS1 sprite chunk (version 1000): a table of where each frame starts, then the frames
        private static byte[] Sprites(List<byte[]> frames)
        {
            using var stream = new MemoryStream();
            var io = IoWriter.FromStream(stream, ByteOrder.LITTLE_ENDIAN);
            io.WriteUInt32(1000);
            io.WriteUInt32((uint)frames.Count);
            io.WriteUInt32(ObjectChunk); // default palette
            var offset = 12 + 4 * frames.Count;
            foreach (var f in frames) { io.WriteUInt32((uint)offset); offset += f.Length; }
            foreach (var f in frames) io.WriteBytes(f);
            return stream.ToArray();
        }
    }

    /// <summary>A chunk whose bytes were made elsewhere: written as given.</summary>
    internal sealed class RawChunk : IffChunk
    {
        private readonly byte[] _data;

        public RawChunk(string type, ushort id, string label, byte[] data)
        {
            ChunkType = type;
            ChunkID = id;
            ChunkLabel = label;
            ChunkProcessed = true;
            _data = data;
        }

        public override void Read(IffFile iff, Stream stream) { }

        public override bool Write(IffFile iff, Stream stream)
        {
            stream.Write(_data, 0, _data.Length);
            return true;
        }
    }
}
