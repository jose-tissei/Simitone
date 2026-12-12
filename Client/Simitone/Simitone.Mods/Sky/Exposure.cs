using System;
using Simitone.Mods.Seasons;

namespace Simitone.Mods.Sky
{
    /// <summary>What the weather does to one Sim, in game ticks: wet outdoors, dry indoors, chilled in the cold, ill after
    /// a long soaking in the cold. Pure arithmetic; the module applies it to the Sims.</summary>
    public struct Exposure
    {
        public const int Soaked = 600, MaxWet = 1000, IllTicks = 4500, ComfortEvery = 150; // about every 5 seconds: a soaked Sim wears down a few times faster than comfort fades by itself

        /// <summary>0 dry .. 1000 dripping.</summary>
        public int Wet;
        /// <summary>Ticks of illness left; 0 is healthy.</summary>
        public int Ill;

        public bool IsSoaked => Wet >= Soaked;

        /// <summary>How fast the weather wets a Sim standing in it, per tick.</summary>
        public static int Wetting(Weather weather) => weather switch
        {
            Weather.Rain => 3,
            Weather.Thunderstorm => 5,
            Weather.Hail => 3,
            Weather.Snow => 2,
            Weather.Blizzard => 4,
            Weather.Fog => 1,
            _ => 0,
        };

        /// <summary>Freezing air bites even when dry.</summary>
        public static bool Freezing(Conditions c) => c.Celsius <= 0;

        /// <summary>One tick. Returns true the moment the Sim falls ill.</summary>
        public bool Step(bool outdoors, Conditions c)
        {
            var fellIll = false;
            if (outdoors) Wet = Math.Min(MaxWet, Wet + Wetting(c.Weather));
            else Wet = Math.Max(0, Wet - 4);
            if (Ill > 0) Ill--;
            else if (outdoors && Wet >= MaxWet && c.Celsius < 12)
            {
                Ill = IllTicks;
                fellIll = true;
            }
            return fellIll;
        }

        /// <summary>How much comfort to take off every <see cref="ComfortEvery"/> ticks.</summary>
        public int ComfortLoss(bool outdoors, Conditions c) =>
            (IsSoaked ? 1 : 0) + (outdoors && Freezing(c) ? 1 : 0) + (Ill > 0 ? 1 : 0);
    }
}
