using System.Linq;
using Simitone.Mods.Seasons;
using Simitone.Mods.Sky;
using Xunit;

namespace Simitone.Mods.Tests
{
    /// <summary>What the sky does for each weather (.specs/features/seasons, SEAS-09).</summary>
    [Trait("Req", "SEAS-09")]
    public class WeatherSimTests
    {
        private static WeatherSim Run(Weather weather, float seconds, WeatherSim sim = null)
        {
            sim ??= new WeatherSim(7);
            for (var t = 0f; t < seconds; t += 1 / 30f) sim.Update(1 / 30f, weather, 1920, 1080);
            return sim;
        }

        [Fact]
        public void AClearSkyHasNothingInIt()
        {
            var sim = Run(Weather.Clear, 20);
            Assert.Empty(sim.Particles);
            Assert.Equal(0, sim.Dark);
            Assert.Equal(0, sim.Fog);
        }

        [Fact]
        public void RainFallsFastAndDarkensTheDay()
        {
            var sim = Run(Weather.Rain, 12);
            Assert.True(sim.Particles.Count > 200);
            Assert.All(sim.Particles, p => Assert.Equal(ParticleKind.Rain, p.Kind));
            Assert.InRange(sim.Dark, 0.1f, 0.3f);
            var before = sim.Particles.Select(p => p.Y).ToList();
            sim.Update(1 / 30f, Weather.Rain, 1920, 1080);
            var moved = sim.Particles.Take(before.Count).Select((p, i) => p.Y - before[i]).Where(d => d > 0).ToList(); // those that wrapped to the top are not counted
            Assert.True(moved.Count > before.Count * 0.9 && moved.Average() > 20, $"{moved.Count} of {before.Count} moved {(moved.Count > 0 ? moved.Average() : 0)} px per frame");
        }

        [Fact]
        public void SnowDriftsSlowerThanRainFalls()
        {
            var rain = Run(Weather.Rain, 10).Particles.Average(p => p.Speed);
            var snow = Run(Weather.Snow, 10).Particles.Average(p => p.Speed);
            Assert.True(snow * 5 < rain, $"{snow} vs {rain}");
            Assert.All(Run(Weather.Snow, 10).Particles, p => Assert.Equal(ParticleKind.Snow, p.Kind));
        }

        [Fact]
        public void AChangeOfWeatherFadesInsteadOfSwitching()
        {
            var sim = Run(Weather.Rain, 12);
            var raining = sim.Particles.Count;
            Run(Weather.Clear, 1, sim);
            Assert.InRange(sim.Particles.Count, 1, raining - 1); // thinner, not gone
            Run(Weather.Clear, 20, sim);
            Assert.Empty(sim.Particles);
            Assert.Equal(0, sim.Dark);
        }

        [Fact]
        public void OnlyAThunderstormFlashes()
        {
            float Brightest(Weather weather)
            {
                var sim = new WeatherSim(3);
                float best = 0;
                for (var t = 0f; t < 90; t += 1 / 30f) { sim.Update(1 / 30f, weather, 1920, 1080); best = System.Math.Max(best, sim.Flash); }
                return best;
            }
            Assert.True(Brightest(Weather.Thunderstorm) > 0.5f);
            Assert.Equal(0, Brightest(Weather.Rain));
            Assert.Equal(0, Brightest(Weather.Snow));
        }

        [Fact]
        public void ABlizzardIsWindyAndFoggy()
        {
            var sim = Run(Weather.Blizzard, 15);
            Assert.True(sim.Wind > 200);
            Assert.True(sim.Fog > 0.2f);
            Assert.True(sim.Particles.Count > Run(Weather.Snow, 15).Particles.Count);
        }

        [Fact]
        public void FogHasNoParticlesAndHailIsFast()
        {
            Assert.Empty(Run(Weather.Fog, 15).Particles);
            Assert.True(Run(Weather.Fog, 15).Fog > 0.4f);
            var hail = Run(Weather.Hail, 10);
            Assert.All(hail.Particles, p => Assert.Equal(ParticleKind.Hail, p.Kind));
            Assert.True(hail.Particles.Average(p => p.Speed) > 900);
        }

        [Fact]
        public void EveryForecastWeatherHasASky()
        {
            foreach (Weather weather in System.Enum.GetValues(typeof(Weather)))
            {
                var sim = Run(weather, 5);
                Assert.True(sim.Dark >= 0 && sim.Dark <= 1 && sim.Fog >= 0 && sim.Fog <= 1, weather.ToString());
            }
        }
    }
}
