using System;
using System.Collections.Generic;
using Simitone.Mods.Seasons;

namespace Simitone.Mods.Sky
{
    public enum ParticleKind { Rain, Hail, Snow }

    public class Particle
    {
        public ParticleKind Kind;
        public float X, Y, Length, Speed, Drift, Alpha, Size, Phase;
    }

    /// <summary>
    /// The sky over the lot, in screen terms and without any drawing: what falls, how dark and foggy it is and when the lightning
    /// flashes. Each amount eases towards what the weather asks for, so a change of weather fades instead of switching.
    /// </summary>
    public class WeatherSim
    {
        // how much each thing is at full strength, per 1920 x 1080 of screen
        private const float RainCount = 520, HailCount = 260, SnowCount = 420;
        private const float EaseSpeed = 0.35f; // amount per second

        private readonly Random _random;
        private float _nextFlash = 6;
        private float _flashLeft;

        public WeatherSim(int seed = 1) => _random = new Random(seed);

        public List<Particle> Particles { get; } = new List<Particle>();
        public float Rain, Hail, Snow, Fog, Dark, Wind;
        /// <summary>A lightning flash has just begun.</summary>
        public event Action Struck;

        /// <summary>0..1, the white of a lightning flash.</summary>
        public float Flash { get; private set; }

        public static void Targets(Weather weather, out float rain, out float hail, out float snow, out float fog, out float dark, out float wind)
        {
            rain = hail = snow = fog = dark = wind = 0;
            switch (weather)
            {
                case Weather.Cloudy: dark = 0.08f; break;
                case Weather.Rain: rain = 0.6f; dark = 0.16f; wind = 30; break;
                case Weather.Thunderstorm: rain = 1f; dark = 0.3f; wind = 80; break;
                case Weather.Hail: hail = 0.8f; dark = 0.2f; wind = 40; break;
                case Weather.Snow: snow = 0.6f; dark = 0.05f; wind = 20; break;
                case Weather.Blizzard: snow = 1f; fog = 0.3f; dark = 0.12f; wind = 260; break;
                case Weather.Fog: fog = 0.5f; dark = 0.04f; break;
            }
        }

        public void Update(float seconds, Weather weather, float width, float height)
        {
            seconds = Math.Min(seconds, 0.1f);
            Targets(weather, out var rain, out var hail, out var snow, out var fog, out var dark, out var wind);
            var step = EaseSpeed * seconds;
            Rain = Toward(Rain, rain, step);
            Hail = Toward(Hail, hail, step);
            Snow = Toward(Snow, snow, step);
            Fog = Toward(Fog, fog, step);
            Dark = Toward(Dark, dark, step * 0.5f);
            Wind = Toward(Wind, wind, step * 300);

            var area = width * height / (1920f * 1080f);
            Fall(ParticleKind.Rain, Rain * RainCount * area, seconds, width, height);
            Fall(ParticleKind.Hail, Hail * HailCount * area, seconds, width, height);
            Fall(ParticleKind.Snow, Snow * SnowCount * area, seconds, width, height);
            Lightning(seconds, weather);
        }

        private static float Toward(float value, float target, float step) =>
            value < target ? Math.Min(target, value + step) : Math.Max(target, value - step);

        private void Fall(ParticleKind kind, float wanted, float seconds, float width, float height)
        {
            var have = 0;
            foreach (var p in Particles) if (p.Kind == kind) have++;
            for (var add = have; add < wanted; add++) Particles.Add(New(kind, width, height, true));

            // a few at a time more than wanted are let go when they reach the bottom
            for (var i = Particles.Count - 1; i >= 0; i--)
            {
                var p = Particles[i];
                if (p.Kind != kind) continue;
                p.Phase += seconds;
                p.Y += p.Speed * seconds;
                p.X += (Wind + (kind == ParticleKind.Snow ? (float)Math.Sin(p.Phase * 1.7 + p.Drift) * 25 : 0)) * seconds * (kind == ParticleKind.Rain ? 0.6f : 1f);
                if (p.Y < height + 20 && p.X > -80 && p.X < width + 80) continue;
                if (have > wanted) { Particles.RemoveAt(i); have--; }
                else { var fresh = New(kind, width, height, false); p.X = fresh.X; p.Y = fresh.Y; }
            }
        }

        private Particle New(ParticleKind kind, float width, float height, bool anywhere)
        {
            var near = (float)_random.NextDouble(); // nearer drops are bigger, faster and brighter
            var p = new Particle
            {
                Kind = kind,
                X = (float)_random.NextDouble() * (width + 160) - 80,
                Y = anywhere ? (float)_random.NextDouble() * height : -20 - (float)_random.NextDouble() * 60,
                Phase = (float)_random.NextDouble() * 10,
                Drift = (float)_random.NextDouble() * 6.28f,
            };
            switch (kind)
            {
                case ParticleKind.Rain: p.Length = 14 + near * 22; p.Speed = 900 + near * 700; p.Alpha = 0.25f + near * 0.35f; p.Size = 1.5f + near; break;
                case ParticleKind.Hail: p.Length = 0; p.Speed = 1000 + near * 500; p.Alpha = 0.7f + near * 0.3f; p.Size = 3 + near * 3; break;
                default: p.Length = 0; p.Speed = 55 + near * 90; p.Alpha = 0.55f + near * 0.4f; p.Size = 2 + near * 4; break;
            }
            return p;
        }

        // two quick flashes, every so often, while it thunders
        private void Lightning(float seconds, Weather weather)
        {
            if (weather == Weather.Thunderstorm && Rain > 0.5f)
            {
                _nextFlash -= seconds;
                if (_nextFlash <= 0)
                {
                    _flashLeft = 0.5f;
                    Struck?.Invoke();
                    _nextFlash = 5 + (float)_random.NextDouble() * 9;
                }
            }
            if (_flashLeft > 0)
            {
                _flashLeft -= seconds;
                var t = 0.5f - _flashLeft; // 0 .. 0.5
                Flash = t < 0.08f ? 1f : t < 0.18f ? 0.15f : t < 0.26f ? 0.8f : Math.Max(0, 0.8f * (0.5f - t) / 0.24f);
            }
            else Flash = 0;
        }
    }
}
