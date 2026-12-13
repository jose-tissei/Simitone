using System;
using System.Collections.Generic;
using System.IO;
using FSO.SimAntics;
using Microsoft.Xna.Framework.Audio;
using Simitone.Mods.Seasons;

namespace Simitone.Mods.Sky
{
    /// <summary>What should be heard: a volume (0..1) for each of the three loops.</summary>
    public readonly struct SoundMix
    {
        public SoundMix(float rain, float storm, float wind) { Rain = rain; Storm = storm; Wind = wind; }
        public float Rain { get; }
        public float Storm { get; }
        public float Wind { get; }

        /// <summary>Indoors the weather is only a murmur through the walls.</summary>
        public const float IndoorsFactor = 0.3f;

        /// <summary>Thunder follows the flash after a moment (random 0..1), in ticks: 0.4 to 2.5 s at 30 a second.</summary>
        public static int ThunderDelay(double random) => (int)(12 + random * 63);

        public static float ThunderVolume(bool outdoors) => outdoors ? 0.7f : 0.7f * 0.5f;

        public static SoundMix For(Weather? weather, bool outdoors)
        {
            var m = weather switch
            {
                Weather.Rain => new SoundMix(0.55f, 0, 0),
                Weather.Thunderstorm => new SoundMix(0, 0.8f, 0),
                Weather.Hail => new SoundMix(0.7f, 0, 0.1f),
                Weather.Snow => new SoundMix(0, 0, 0.15f),
                Weather.Blizzard => new SoundMix(0, 0, 0.6f),
                Weather.Fog => new SoundMix(0, 0, 0.08f),
                _ => new SoundMix(0, 0, 0)
            };
            var k = outdoors ? 1f : IndoorsFactor;
            return new SoundMix(m.Rain * k, m.Storm * k, m.Wind * k);
        }
    }

    /// <summary>
    /// The sound of the weather (.specs/features/seasons): rain, storms and wind as looping beds that fade in and out,
    /// quieter indoors, and a chime when a spell is cast. Free CC0 sounds, see Sounds/CREDITS.md.
    /// </summary>
    public class WeatherSound : IModule
    {
        private const float FadePerTick = 0.01f;
        private readonly ModSettings _settings;
        private readonly WeatherModule _weather;
        private SoundEffectInstance _rain, _storm, _wind;
        private SoundEffect _chime, _thunder;
        private int _thunderIn = -1;
        private bool _outdoors = true;
        private readonly Random _random = new Random();
        private float _vRain, _vStorm, _vWind;
        private Weather? _lastSpell;
        private ModContext _context;
        private string _bed = "silence";

        public WeatherSound(ModSettings settings, WeatherModule weather)
        {
            _settings = settings;
            _weather = weather;
        }

        public string Id => "weather-sound";

        /// <summary>Test aid: the volumes now.</summary>
        public SoundMix Volumes => new SoundMix(_vRain, _vStorm, _vWind);

        public bool HasAudio => _rain != null;

        private static SoundEffect Load(string name)
        {
            using var stream = typeof(WeatherSound).Assembly.GetManifestResourceStream("Simitone.Mods.Sounds." + name + ".wav");
            return stream == null ? null : SoundEffect.FromStream(stream);
        }

        private static SoundEffectInstance Loop(string name)
        {
            var effect = Load(name);
            if (effect == null) return null;
            var instance = effect.CreateInstance();
            instance.IsLooped = true;
            instance.Volume = 0;
            return instance;
        }

        public void Start(ModContext context)
        {
            _context = context;
            // no sound device: this throws and the ModHost switches the module off, the weather stays silent
            _rain = Loop("rain");
            _storm = Loop("storm");
            _wind = Loop("wind");
            _chime = Load("chime");
            _thunder = Load("thunder");
            _weather.Struck += OnStruck;
            context.Log("weather sound ready");
            context.Hooks.Tick((vm, _) => OnTick(vm));
            context.Hooks.LotLeft(_ => Silence());
        }

        private void OnStruck()
        {
            if (_settings.WeatherSound && _thunder != null) _thunderIn = SoundMix.ThunderDelay(_random.NextDouble());
        }

        public void Stop() { _weather.Struck -= OnStruck; Silence(); _rain?.Dispose(); _storm?.Dispose(); _wind?.Dispose(); _rain = _storm = _wind = null; }

        private void Silence()
        {
            _vRain = _vStorm = _vWind = 0;
            _thunderIn = -1;
            foreach (var i in new[] { _rain, _storm, _wind })
                if (i != null && i.State == SoundState.Playing) i.Stop();
        }

        private void OnTick(VM vm)
        {
            if (vm == null || !vm.Ready || !_weather.Running) return;
            // a spell has just been cast
            if (_weather.Spell != null && _lastSpell == null && _settings.WeatherSound) _chime?.Play(0.6f, 0, 0);
            _lastSpell = _weather.Spell;

            var showing = _settings.WeatherSound ? _weather.Showing : null;
            _outdoors = IsOutdoors(vm);
            if (_thunderIn >= 0 && --_thunderIn < 0) _thunder?.Play(SoundMix.ThunderVolume(_outdoors), 0, 0);
            var mix = SoundMix.For(showing, _outdoors);
            Approach(ref _vRain, mix.Rain); Approach(ref _vStorm, mix.Storm); Approach(ref _vWind, mix.Wind);
            var bed = _vRain > 0 ? "rain" : _vStorm > 0 ? "storm" : _vWind > 0 ? "wind" : "silence";
            if (bed != _bed) { _bed = bed; _context?.Log("weather sound: " + bed); }
            Apply(_rain, _vRain); Apply(_storm, _vStorm); Apply(_wind, _vWind);
        }

        private static float Step(float now, float target) =>
            now < target ? Math.Min(target, now + FadePerTick) : Math.Max(target, now - FadePerTick);

        private static void Approach(ref float now, float target) => now = Step(now, target);

        private static void Apply(SoundEffectInstance i, float volume)
        {
            if (i == null) return;
            if (volume <= 0.001f) { if (i.State == SoundState.Playing) i.Pause(); return; }
            i.Volume = Math.Min(1f, volume);
            if (i.State != SoundState.Playing) i.Play();
        }

        /// <summary>Whether the Sim in control is out of doors (or no one is: the lot, heard from the street).</summary>
        private static bool IsOutdoors(VM vm)
        {
            var sim = vm.GetObjectById(vm.GetGlobalValue(3)) as VMAvatar;
            if (sim == null) return true;
            var room = vm.Context.GetObjectRoom(sim);
            var data = vm.Context.Architecture?.RoomData;
            return room == 0 || data == null || room >= data.Count || data[room].IsOutside;
        }
    }
}
