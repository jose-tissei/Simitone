using System;
using System.Collections.Generic;
using System.Linq;
using FSO.LotView.Model;
using FSO.SimAntics;
using FSO.SimAntics.Model;
using Simitone.Mods.Seasons;

namespace Simitone.Mods.Sky
{
    /// <summary>
    /// The weather has an effect on Sims (.specs/features/seasons, phase 3): outdoors in rain, snow or frost they get wet and
    /// cold, which wears down their comfort; stay out long enough in the cold and they fall ill and tire. Indoors they dry.
    /// Only the motives are touched, through the game's own setters.
    /// </summary>
    public class ExposureModule : IModule
    {
        private readonly ModSettings _settings;
        private readonly WeatherModule _weather;
        private readonly SeasonsModule _seasons;
        private readonly Dictionary<short, Exposure> _sims = new();
        private ModContext _context;
        private VM _vm;
        private int _ticks;

        public ExposureModule(ModSettings settings, WeatherModule weather, SeasonsModule seasons)
        {
            _settings = settings;
            _weather = weather;
            _seasons = seasons;
        }

        public string Id => "exposure";

        public bool Running => _context != null;

        /// <summary>Test aid: how a Sim stands now, or default.</summary>
        public Exposure Of(short sim) => _sims.TryGetValue(sim, out var e) ? e : default;

        public void Start(ModContext context)
        {
            _context = context;
            context.Hooks.Tick((vm, _) => OnTick(vm));
        }

        public void Stop()
        {
            _context = null;
            _sims.Clear();
            _vm = null;
        }

        private Conditions? Now()
        {
            if (_weather.Showing is not Weather weather) return null;
            return new Conditions(weather, _seasons?.Now?.Celsius ?? 10);
        }

        private void OnTick(VM vm)
        {
            if (vm == null || !vm.Ready) return;
            if (vm != _vm)
            {
                _sims.Clear();
                _vm = vm;
            }
            if (!_settings.WeatherEffects) { if (_sims.Count > 0) _sims.Clear(); return; }
            var now = Now() ?? new Conditions(Weather.Clear, 20);
            var data = vm.Context.Architecture?.RoomData;
            var comfort = _ticks++ % Exposure.ComfortEvery == 0;

            foreach (var sim in vm.Entities.OfType<VMAvatar>())
            {
                if (sim.Dead || sim.Position == LotTilePos.OUT_OF_WORLD || sim.IsPet) continue;
                var room = vm.Context.GetObjectRoom(sim);
                var outdoors = room == 0 || data == null || room >= data.Count || data[room].IsOutside;
                _sims.TryGetValue(sim.ObjectID, out var e);
                var before = e;
                if (e.Step(outdoors, now))
                    _context.Log($"{sim.Name} catches a cold in the {now.Weather.ToString().ToLowerInvariant()}");
                else if (before.Wet < Exposure.Soaked && e.IsSoaked)
                    _context.Log($"{sim.Name} is soaked");
                if (e.Wet == 0 && e.Ill == 0) _sims.Remove(sim.ObjectID); else _sims[sim.ObjectID] = e;

                if (!comfort) continue;
                var loss = e.ComfortLoss(outdoors, now);
                if (loss > 0) Add(sim, VMMotive.Comfort, -loss);
                if (e.Ill > 0) Add(sim, VMMotive.Energy, -1);
            }
        }

        private static void Add(VMAvatar sim, VMMotive motive, int delta) =>
            sim.SetMotiveData(motive, (short)Math.Clamp(sim.GetMotiveData(motive) + delta, -100, 100));
    }
}
