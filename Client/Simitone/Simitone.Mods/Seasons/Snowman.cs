using System;
using System.IO;
using System.Linq;
using FSO.SimAntics;
using FSO.SimAntics.Engine;
using FSO.SimAntics.Model;
using Simitone.Mods.Objects;
using Simitone.Mods.Sky;

namespace Simitone.Mods.Seasons
{
    /// <summary>
    /// A snowman, made with the object kit. Sims can admire it (a little fun) or knock it down, and it melts away when the
    /// snow on the lot is gone (.specs/features/objects, step 5).
    /// </summary>
    public sealed class Snowman : IModule
    {
        public const uint Guid = 0x5E570101;
        public const ushort AdmireRoutine = ModRoutines.First + 2;
        public const ushort KnockDownRoutine = ModRoutines.First + 3;
        public const string FileName = "simitone-snowman.iff";
        public const int FunGain = 20;
        public const float MeltBelow = 0.02f;
        private const int LookEveryTicks = 150;

        private readonly WeatherModule _weather;
        private ModContext _context;
        private int _ticks;

        public Snowman(WeatherModule weather) => _weather = weather;

        public string Id => "snowman";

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
                if (x < 0 || y < 0 || x >= draw || y >= drawH) return;
                for (var sy = 0; sy < scale; sy++)
                    for (var sx = 0; sx < scale; sx++)
                    {
                        var o = ((y * scale + sy) * w + x * scale + sx) * 4;
                        rgba[o] = r; rgba[o + 1] = g; rgba[o + 2] = b; rgba[o + 3] = 255;
                    }
            }
            void Ball(double cx, double cy, double r)
            {
                for (var y = (int)(cy - r); y <= cy + r; y++)
                    for (var x = (int)(cx - r); x <= cx + r; x++)
                    {
                        double dx = x - cx, dy = y - cy;
                        if (dx * dx + dy * dy > r * r) continue;
                        var shade = (byte)(dx + dy > r * 0.6 ? 205 : 245); // a grey side away from the light
                        Dot(x, y, shade, shade, (byte)Math.Min(255, shade + 8));
                    }
            }
            Ball(16, 30, 10);
            Ball(16, 18, 7.5);
            Ball(16, 9, 5.5);
            Dot(14, 8, 30, 30, 30); Dot(18, 8, 30, 30, 30);                                    // eyes
            Dot(16, 10, 240, 130, 30); Dot(17, 10, 240, 130, 30); Dot(18, 10, 240, 130, 30);   // a carrot
            Dot(16, 17, 30, 30, 30); Dot(16, 21, 30, 30, 30);                                  // buttons
            var spec = new ObjectSpec { Guid = Guid, Name = "Snowman", Price = 0, Width = w, Height = h, Rgba = rgba };
            spec.Interactions.Add(new KitInteraction { Label = "Admire", Routine = AdmireRoutine });
            spec.Interactions.Add(new KitInteraction { Label = "Knock down", Routine = KnockDownRoutine });
            return spec;
        }

        public void Start(ModContext context)
        {
            _context = context;
            context.Hooks.Routine(AdmireRoutine, frame =>
            {
                if (frame.Caller is VMAvatar sim)
                    sim.SetMotiveData(VMMotive.Fun, (short)Math.Min(100, sim.GetMotiveData(VMMotive.Fun) + FunGain));
            });
            context.Hooks.Routine(KnockDownRoutine, frame => Remove(frame.VM, frame.Callee, "is knocked down"));
            context.Hooks.Tick((vm, _) =>
            {
                if (_ticks++ % LookEveryTicks != 0 || !_weather.Running || _weather.Snow.Amount >= MeltBelow) return;
                foreach (var thing in vm.Entities.Where(e => e is VMGameObject && e.Object.OBJ.GUID == Guid).ToList())
                    Remove(vm, thing, "melts");
            });
        }

        public void Stop() { }

        private void Remove(VM vm, VMEntity thing, string how)
        {
            _context?.Log("a snowman " + how);
            thing.MultitileGroup.Delete(vm.Context);
        }
    }
}
