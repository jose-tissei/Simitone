using System;

namespace Simitone.Mods.Sky
{
    /// <summary>The colours of magical weather (the weather stone's spells): pastel mist and drops of many colours.</summary>
    public static class MagicLook
    {
        private static readonly (byte R, byte G, byte B)[] Drops =
        {
            (255, 140, 200), // pink
            (255, 215, 110), // gold
            (120, 225, 255), // sky
            (190, 150, 255), // violet
            (140, 255, 180), // mint
            (255, 170, 120), // peach
        };

        /// <summary>The colour of a drop that falls at this x on the screen.</summary>
        public static (byte R, byte G, byte B) Drop(float x) => Drops[(int)(Math.Abs(x) * 0.37f) % Drops.Length];

        public static byte Blend(byte plain, byte magic, float amount) =>
            (byte)Math.Round(plain + (magic - plain) * Math.Max(0, Math.Min(1, amount)));

        /// <summary>The mist of the plain weather turns a rosy violet.</summary>
        public static (byte R, byte G, byte B) Mist(float amount) =>
            (Blend(205, 215, amount), Blend(215, 170, amount), Blend(220, 240, amount));

        /// <summary>How quickly the magic comes and goes (per second).</summary>
        public const float EasePerSecond = 0.4f;

        public static float Ease(float now, bool on, float seconds) =>
            on ? Math.Min(1, now + EasePerSecond * seconds) : Math.Max(0, now - EasePerSecond * seconds);
    }
}
