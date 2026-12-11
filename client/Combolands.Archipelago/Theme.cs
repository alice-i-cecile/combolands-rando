using System;
using System.Collections.Generic;
using UnityEngine;

namespace Combolands.Archipelago
{
    /// <summary>
    /// The AP window's look, taken from the game's own UI (DESIGN 13, row 64): parchment panels in
    /// wood-brown frames, dark brown text, green and red buttons. Colours were sampled from the game's
    /// end screen. Textures are drawn here, so nothing depends on finding the game's sprites; the game's
    /// font is used if one can be found at runtime.
    /// </summary>
    internal static class Theme
    {
        internal static readonly Color Parchment = Hex(0xecd9b5);
        internal static readonly Color ParchmentDark = Hex(0xd9c29a);
        internal static readonly Color Wood = Hex(0x845b40);
        internal static readonly Color WoodLight = Hex(0x9a6c4d);
        internal static readonly Color WoodDark = Hex(0x5e3f2b);
        internal static readonly Color Ink = Hex(0x4c3832);
        internal static readonly Color InkMuted = Hex(0x7d6250);
        internal static readonly Color Green = Hex(0x40792d);
        internal static readonly Color GreenLight = Hex(0x52923b);
        internal static readonly Color Red = Hex(0x9c2d2d);
        internal static readonly Color Blue = Hex(0x2f5a86);
        internal static readonly Color Gold = Hex(0x8a5a00);

        const string PixelFont = "m6x11";

        /// <summary>m6x11 is drawn on a 16px grid: multiples stay crisp, and 16 read too small at 1080p.</summary>
        internal const int FontSize = 32;

        /// <summary>
        /// Layout scale to go with it: 1 on the default font, larger on the pixel font. Reads the cached
        /// result only: the lookup itself runs once, from the first OnGUI, after the game has loaded
        /// its fonts (a lookup at plugin start would find none and stay small).
        /// </summary>
        internal static float Scale
        {
            get { return _font != null ? 1.7f : 1f; }
        }

        static Font _font;
        static bool _fontLooked;

        static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
        }

        /// <summary>
        /// A small 9-slice texture: a <paramref name="fill"/> body in a <paramref name="frame"/> border
        /// with a darker outer line, and optionally a solid band across the top (a title bar). Use with
        /// <see cref="Border"/> so only the body stretches.
        /// </summary>
        internal static Texture2D Framed(Color fill, Color frame, int frameWidth, int topBand = 0)
        {
            var size = 16;
            var height = size + topBand;
            var texture = new Texture2D(size, height, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            var outline = Color.Lerp(frame, Color.black, 0.35f);
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    // Texture rows run bottom-up: the band is at the top, so high y.
                    var fromTop = height - 1 - y;
                    var edge = Math.Min(Math.Min(x, size - 1 - x), Math.Min(y, fromTop));
                    Color c;
                    if (edge == 0) c = outline;
                    else if (edge < frameWidth || fromTop < topBand) c = frame;
                    else c = fill;
                    texture.SetPixel(x, y, c);
                }
            }
            texture.Apply();
            return texture;
        }

        internal static RectOffset Border(int frameWidth, int topBand = 0)
        {
            return new RectOffset(frameWidth + 1, frameWidth + 1, Math.Max(frameWidth + 1, topBand + 1), frameWidth + 1);
        }

        /// <summary>
        /// The game's own font, if one is loaded. IMGUI needs a UnityEngine.Font; the game draws with
        /// TextMeshPro, whose assets sometimes keep their source font. Falls back to the default.
        /// </summary>
        internal static Font GameFont
        {
            get
            {
                if (_fontLooked) return _font;
                _fontLooked = true;
                try
                {
                    // m6x11plus is the game's own pixel font (seen loaded in the 2026-12-11 rehearsal); the
                    // first dynamic font found was a DOS font, which is not what the game draws with.
                    var names = new List<string>();
                    foreach (var font in Resources.FindObjectsOfTypeAll<Font>())
                    {
                        if (font == null) continue;
                        names.Add(font.name + (font.dynamic ? " (dynamic)" : ""));
                        if (font.name.StartsWith(PixelFont, StringComparison.OrdinalIgnoreCase)) _font = font;
                    }
                    Log.Info("theme: fonts loaded [" + string.Join(", ", names.ToArray()) + "]; using " +
                             (_font != null ? _font.name : "the default") + ".");
                }
                catch (Exception e)
                {
                    Log.Once("theme:font", "could not look for the game's font: " + e.Message);
                }
                return _font;
            }
        }
    }
}
