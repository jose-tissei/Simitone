using System;
using System.IO;
using Simitone.Mods.Objects;

namespace Simitone.Mods.Seasons
{
    /// <summary>
    /// The weather station: a small buyable object made with the object kit (so nothing of the Four Seasons mod is used).
    /// Its two interactions show the forecast of the home's calendar (.specs/features/objects, step 4).
    /// </summary>
    public sealed class WeatherStation : IModule
    {
        public const uint Guid = 0x5E570100;
        public const ushort TodayRoutine = ModRoutines.First;
        public const ushort TomorrowRoutine = ModRoutines.First + 1;
        public const string FileName = "simitone-weather-station.iff";

        private readonly SeasonsModule _seasons;
        private readonly Action<string, string> _show;

        public WeatherStation(SeasonsModule seasons, Action<string, string> show = null)
        {
            _seasons = seasons;
            _show = show ?? Notice.Show;
        }

        public string Id => "weatherstation";

        /// <summary>Writes the object file into the folder of mod objects (before the game reads its content).</summary>
        public static void Install(string objectsFolder)
        {
            Directory.CreateDirectory(objectsFolder);
            File.WriteAllBytes(Path.Combine(objectsFolder, FileName), ObjectKit.Build(Spec()));
        }

        public static ObjectSpec Spec()
        {
            const int draw = 32, drawH = 40, scale = 2, w = draw * scale, h = drawH * scale;
            var rgba = new byte[w * h * 4];
            void Dot(int x, int y, byte r, byte g, byte b)
            {
                for (var sy = 0; sy < scale; sy++)
                    for (var sx = 0; sx < scale; sx++)
                    {
                        var o = ((y * scale + sy) * w + x * scale + sx) * 4;
                        rgba[o] = r; rgba[o + 1] = g; rgba[o + 2] = b; rgba[o + 3] = 255;
                    }
            }
            for (var y = 14; y < drawH; y++) for (var x = 14; x < 18; x++) { var lit = x < 16; Dot(x, y, (byte)(lit ? 95 : 130), (byte)(lit ? 95 : 130), (byte)(lit ? 105 : 140)); } // the post
            for (var y = 0; y < 16; y++)                                                              // the dome on top
                for (var x = 3; x < 29; x++)
                {
                    var dx = x - 15.5; var dy = y - 15.0;
                    if (dx * dx + dy * dy * 1.2 < 150) Dot(x, y, 235, 240, 250);
                }
            for (var x = 3; x < 29; x++) for (var y = 9; y < 12; y++) if (rgba[((y * scale) * w + x * scale) * 4 + 3] != 0) Dot(x, y, 70, 130, 200); // a blue band on it
            var spec = new ObjectSpec { Guid = Guid, Name = "Weather Station", Price = 250, Width = w, Height = h, Rgba = rgba };
            spec.Interactions.Add(new KitInteraction { Label = "Forecast: today", Routine = TodayRoutine });
            spec.Interactions.Add(new KitInteraction { Label = "Forecast: tomorrow", Routine = TomorrowRoutine });
            return spec;
        }

        public void Start(ModContext context)
        {
            context.Hooks.Routine(TodayRoutine, _ => Show(0));
            context.Hooks.Routine(TomorrowRoutine, _ => Show(1));
        }

        public void Stop() { }

        private void Show(int daysAhead)
        {
            var text = ForecastText.Describe(_seasons, daysAhead);
            _show("Weather station", text == "" ? "No forecast: seasons are switched off for this home." : text);
        }
    }
}
