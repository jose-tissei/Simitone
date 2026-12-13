using Simitone.Mods.Seasons;
using Simitone.Mods.Sky;
using Xunit;

namespace Simitone.Mods.Tests
{
    /// <summary>What the weather sounds like (.specs/features/seasons, SEAS-13).</summary>
    [Trait("Req", "SEAS-13")]
    public class WeatherSoundTests
    {
        [Fact]
        public void AClearSkyIsSilent()
        {
            var m = SoundMix.For(Weather.Clear, true);
            Assert.Equal(0, m.Rain + m.Storm + m.Wind);
            Assert.Equal(0, SoundMix.For(null, true).Rain);
        }

        [Fact]
        public void RainIsHeardAndAStormIsLouder()
        {
            Assert.True(SoundMix.For(Weather.Rain, true).Rain > 0);
            Assert.True(SoundMix.For(Weather.Thunderstorm, true).Storm > SoundMix.For(Weather.Rain, true).Rain);
        }

        [Fact]
        public void ABlizzardHowlsMoreThanSnowWhispers()
        {
            Assert.True(SoundMix.For(Weather.Blizzard, true).Wind > SoundMix.For(Weather.Snow, true).Wind);
        }

        [Fact]
        public void IndoorsIsQuieterThanOutdoors()
        {
            var outside = SoundMix.For(Weather.Rain, true).Rain;
            var inside = SoundMix.For(Weather.Rain, false).Rain;
            Assert.True(inside > 0 && inside < outside);
        }

        [Fact]
        public void ThunderFollowsTheFlashAfterAMomentAndIsSofterIndoors()
        {
            Assert.InRange(SoundMix.ThunderDelay(0), 6, 30);
            Assert.InRange(SoundMix.ThunderDelay(0.999), 60, 90);
            Assert.True(SoundMix.ThunderVolume(false) < SoundMix.ThunderVolume(true));
        }
    }
}
