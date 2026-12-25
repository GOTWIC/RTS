using UnityEngine;

namespace Rts.Client
{
    /// <summary>Colours that stay apart on a dark background. Later factions repeat them in other shades.</summary>
    public static class TeamColors
    {
        private static readonly Color[] Palette =
        {
            Rgb(0x3D9BFF), Rgb(0xFF4B3A), Rgb(0x46D369), Rgb(0xFFC23D), Rgb(0xB06BFF), Rgb(0x35D6D0), Rgb(0xFF7FC0), Rgb(0xFF8A2B),
            Rgb(0xB7E04A), Rgb(0x6C7BFF), Rgb(0xE8D9B0), Rgb(0x2FA38A), Rgb(0xD14F8E), Rgb(0x9CC7E8), Rgb(0xC98A52), Rgb(0x8FD8A6)
        };

        public static Color For(int faction)
        {
            int index = (faction - 1) % Palette.Length, round = (faction - 1) / Palette.Length;
            if (round == 0) { return Palette[index]; }
            Color.RGBToHSV(Palette[index], out float h, out float s, out float v);
            return Color.HSVToRGB((h + round * 0.031f) % 1f, Mathf.Clamp01(s * (round % 2 == 0 ? 1.1f : 0.65f)), v * (round % 3 == 0 ? 1f : 0.85f));
        }

        private static Color Rgb(int hex) => new Color((hex >> 16 & 255) / 255f, (hex >> 8 & 255) / 255f, (hex & 255) / 255f);
    }
}
