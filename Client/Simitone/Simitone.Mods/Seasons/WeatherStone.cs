using System;
using System.IO;
using Simitone.Mods.Objects;
using Simitone.Mods.Sky;

namespace Simitone.Mods.Seasons
{
    /// <summary>
    /// A stone for the two Four Seasons spells (.specs/features/objects, step 5b): "Call magic mist" and "Call magic rain"
    /// change the lot's weather for three Sim hours. A simpler version of the original (no wand charger or ingredients).
    /// </summary>
    public sealed class WeatherStone : IModule
    {
        public const uint Guid = 0x5E570102;
        public const ushort MistRoutine = ModRoutines.First + 4;
        public const ushort RainRoutine = ModRoutines.First + 5;
        public const string FileName = "simitone-weather-stone.iff";

        private readonly WeatherModule _weather;

        public WeatherStone(WeatherModule weather) => _weather = weather;

        public string Id => "weather-stone";

        public static void Install(string objectsFolder)
        {
            Directory.CreateDirectory(objectsFolder);
            File.WriteAllBytes(Path.Combine(objectsFolder, FileName), ObjectKit.Build(Spec()));
        }

        public static ObjectSpec Spec()
        {
            const int draw = 32, drawH = 32, scale = 2, w = draw * scale, h = drawH * scale;
            var rgba = new byte[w * h * 4];
            void Dot(int x, int y, byte r, byte g, byte b)
            {
                if (x < 0 || y < 0 || x >= draw || y >= drawH) return;
                for (var sy = 0; sy < scale; sy++)
                    for (var sx = 0; sx < scale; sx++)
                    {
                        var o = ((y * scale + sy) * w + x * scale + sx) * 4;
                        rgba[o] = r; rgba[o + 1] = g; rgba[o + 2] = b; rgba[o + 3] = 255;
                    }
            }
            // a violet standing stone with a bright rune
            for (var y = 4; y < 30; y++)
            {
                var half = 5 + (y < 10 ? (y - 4) : 6) - (y > 24 ? (y - 24) : 0);
                for (var x = 16 - half; x <= 16 + half; x++)
                {
                    var lit = x < 16 ? 1.0 : 0.75;
                    Dot(x, y, (byte)(130 * lit), (byte)(80 * lit), (byte)(190 * lit));
                }
            }
            for (var y = 12; y < 22; y++) Dot(16, y, 250, 235, 120);
            Dot(14, 15, 250, 235, 120); Dot(18, 15, 250, 235, 120); Dot(15, 13, 250, 235, 120); Dot(17, 13, 250, 235, 120);
            var spec = new ObjectSpec { Guid = Guid, Name = "Weather Stone", Price = 400, Width = w, Height = h, Rgba = rgba };
            spec.Interactions.Add(new KitInteraction { Label = "Call magic mist", Routine = MistRoutine });
            spec.Interactions.Add(new KitInteraction { Label = "Call magic rain", Routine = RainRoutine });
            return spec;
        }

        public void Start(ModContext context)
        {
            context.Hooks.Routine(MistRoutine, _ => { _weather.Cast(Weather.Fog); context.Log("magic mist called"); });
            context.Hooks.Routine(RainRoutine, _ => { _weather.Cast(Weather.Rain); context.Log("magic rain called"); });
        }

        public void Stop() { }
    }
}
