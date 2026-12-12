using System;
using Simitone.Mods.Seasons;

namespace Simitone.Mods.Sky
{
    /// <summary>How much snow lies on the lawn, 0 to 1: it builds up while it snows and melts when it is warmer than frost,
    /// faster in rain. Pure; the Weather module hands the number to the world's terrain.</summary>
    public class SnowCover
    {
        public float Amount { get; private set; }

        /// <summary>Test aid: start with this much snow.</summary>
        public void Preset(float amount) => Amount = Math.Clamp(amount, 0f, 1f);

        /// <summary>Seconds of snow to cover the lawn, and of 1 °C to melt it.</summary>
        public const float SecondsToCover = 60, SecondsToMeltPerDegree = 400;

        public void Update(float seconds, Weather weather, int celsius)
        {
            var rate = 0f;
            if (weather == Weather.Snow) rate = 1f / SecondsToCover;
            else if (weather == Weather.Blizzard) rate = 2f / SecondsToCover;
            if (rate > 0 && celsius <= 1) Amount += rate * seconds;
            else if (celsius > 0)
            {
                var melt = celsius / SecondsToMeltPerDegree;
                if (weather == Weather.Rain || weather == Weather.Thunderstorm) melt *= 3;
                Amount -= melt * seconds;
            }
            Amount = Math.Clamp(Amount, 0f, 1f);
        }
    }
}
