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

        /// <summary>Between m6x11's crisp 16 (too small at 1080p) and 32 (too big, per Alice).</summary>
        internal const int FontSize = 24;

        /// <summary>Screen pixels per art pixel for our pixel-art textures (the game uses 3 at 1080p).</summary>
        internal const int Unit = 2;

        /// <summary>Art pixels of drop shadow under a button, as the game draws it.</summary>
        internal const int ShadowArt = 2;

        /// <summary>
        /// Layout scale to go with it: 1 on the default font, larger on the pixel font. Reads the cached
        /// result only: the lookup itself runs once, from the first OnGUI, after the game has loaded
        /// its fonts (a lookup at plugin start would find none and stay small).
        /// </summary>
        internal static float Scale
        {
            get { return _font != null ? 1.35f : 1f; }
        }

        static Font _font;
        static bool _fontLooked;

        /// <summary>
        /// A palette colour for IMGUI text. The game renders in linear colour space, which darkens text
        /// colours (not textures) once more: Ink came out as #120a08, so owned and missing items both
        /// read as black on parchment (playtest 2026-12-11). Pre-correcting with .gamma cancels it.
        /// </summary>
        internal static Color Text(Color color)
        {
            return QualitySettings.activeColorSpace == ColorSpace.Linear ? color.gamma : color;
        }

        static Texture2D _hintIcon;

        /// <summary>A small map pin in the window's palette, marking hints (pixel art, point-filtered).</summary>
        internal static Texture2D HintIcon
        {
            get
            {
                if (_hintIcon != null) return _hintIcon;
                string[] art =
                {
                    "..XXXX..",
                    ".XggggX.",
                    "XggXXggX",
                    "XggXXggX",
                    ".XggggX.",
                    "..XggX..",
                    "...XX...",
                    "...XX...",
                };
                var texture = new Texture2D(8, 8, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                var clear = new Color(0f, 0f, 0f, 0f);
                for (var y = 0; y < 8; y++)
                {
                    for (var x = 0; x < 8; x++)
                    {
                        var c = art[7 - y][x]; // texture rows run bottom-up
                        texture.SetPixel(x, y, c == 'X' ? WoodDark : c == 'g' ? Gold : clear);
                    }
                }
                texture.Apply();
                _hintIcon = texture;
                return _hintIcon;
            }
        }

        static Sprite _archipelagoIcon;

        /// <summary>The Archipelago ring of islands, for the shop cache card (row 110).</summary>
        internal static Sprite ArchipelagoIcon
        {
            get
            {
                if (_archipelagoIcon != null) return _archipelagoIcon;
                string[] art =
                {
                    "................",
                    "......XXXX......",
                    ".....XrrrrX.....",
                    ".XXXXXrrrrXXXXX.",
                    "XppppXrrrrXggggX",
                    "XppppXXXXXXggggX",
                    "XppppX....XggggX",
                    ".XXXX......XXXX.",
                    ".XXXX......XXXX.",
                    "XooooX....XyyyyX",
                    "XooooXXXXXXyyyyX",
                    "XooooXbbbbXyyyyX",
                    ".XXXXXbbbbXXXXX.",
                    ".....XbbbbX.....",
                    "......XXXX......",
                    "................",
                };
                var texture = new Texture2D(16, 16, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                for (var y = 0; y < 16; y++)
                {
                    for (var x = 0; x < 16; x++)
                    {
                        Color colour;
                        switch (art[15 - y][x]) // texture rows run bottom-up
                        {
                            case 'X': colour = WoodDark; break;
                            case 'r': colour = Hex(0xc97682); break;
                            case 'g': colour = Hex(0x75c275); break;
                            case 'p': colour = Hex(0xca94c2); break;
                            case 'o': colour = Hex(0xd9a07d); break;
                            case 'y': colour = Hex(0xeee391); break;
                            case 'b': colour = Hex(0x767ebd); break;
                            default: colour = new Color(0f, 0f, 0f, 0f); break;
                        }
                        texture.SetPixel(x, y, colour);
                    }
                }
                texture.Apply();
                _archipelagoIcon = Sprite.Create(texture, new Rect(0f, 0f, 16f, 16f), new Vector2(0.5f, 0.5f), 16f);
                // Unity unloads unreferenced assets on a scene change; this one is kept for the session.
                texture.hideFlags = HideFlags.HideAndDontSave;
                _archipelagoIcon.hideFlags = HideFlags.HideAndDontSave;
                return _archipelagoIcon;
            }
        }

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

        /// <summary>
        /// A button the way the game draws one, in art pixels of <see cref="Unit"/> screen pixels: a rim
        /// with notched corners, a highlight line along the top, a solid face, and a black drop shadow
        /// under the bottom edge, inset at both ends.
        /// </summary>
        internal static Texture2D GameButton(Color face, Color highlight, Color rim)
        {
            const int W = 8, H = 8; // art pixels, before the shadow
            var height = H + ShadowArt;
            var texture = new Texture2D(W * Unit, height * Unit, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            var clear = new Color(0f, 0f, 0f, 0f);
            var shadow = new Color(0.06f, 0.05f, 0.06f, 1f);
            for (var ay = 0; ay < height; ay++)
            {
                for (var ax = 0; ax < W; ax++)
                {
                    var corner = (ax == 0 || ax == W - 1);
                    Color c;
                    if (ay >= H) c = corner ? clear : shadow;               // drop shadow, inset at the ends
                    else if (ay == 0 || ay == H - 1) c = corner ? clear : rim; // top and bottom rim, notched
                    else if (corner) c = rim;                                  // side rim
                    else if (ay == 1) c = highlight;                           // highlight line
                    else c = face;
                    // Texture rows run bottom-up; art rows here run top-down.
                    for (var py = 0; py < Unit; py++)
                    {
                        for (var px = 0; px < Unit; px++)
                        {
                            texture.SetPixel(ax * Unit + px, (height - 1 - ay) * Unit + py, c);
                        }
                    }
                }
            }
            texture.Apply();
            return texture;
        }

        /// <summary>The 9-slice border for <see cref="GameButton"/>: rim and highlight on top, rim and shadow below.</summary>
        internal static RectOffset ButtonBorder
        {
            get { return new RectOffset(2 * Unit, 2 * Unit, 2 * Unit, (1 + ShadowArt + 1) * Unit); }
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
