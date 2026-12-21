using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// The curated cozy-office palette (Sweetie-16 + Endesga-32), ported from
    /// scripts/utils/palette.gd. Every colour in the game reads from here.
    /// </summary>
    public static class Palette
    {
        // Core
        public static readonly Color Outline = Hex("#1a1c2c");    // near-black, selective outlines
        public static readonly Color DarkGray = Hex("#3a4466");   // dark accents, shadows
        public static readonly Color MidGray = Hex("#5a6988");    // metallic, cool mid-tone
        public static readonly Color LightGray = Hex("#8b9bb4");  // light surfaces, cool highlight
        public static readonly Color Cream = Hex("#ead4aa");      // warm cream, backgrounds
        public static readonly Color White = Hex("#f4f4f4");      // highlights, eyes

        // Wood / furniture
        public static readonly Color WoodDark = Hex("#733e39");
        public static readonly Color WoodMid = Hex("#b86f50");
        public static readonly Color WoodLight = Hex("#e4a672");

        // Accents
        public static readonly Color WarmYellow = Hex("#ffcd75");
        public static readonly Color Green = Hex("#38b764");
        public static readonly Color Blue = Hex("#41a6f6");
        public static readonly Color Red = Hex("#e43b44");
        public static readonly Color Orange = Hex("#ef7d57");
        public static readonly Color Purple = Hex("#5d275d");
        public static readonly Color Teal = Hex("#257179");

        // Room (the Godot floor colours; cool walls against the warm floor)
        public static readonly Color FloorBase = new Color(0.847f, 0.769f, 0.604f);
        public static readonly Color FloorAlt = new Color(0.818f, 0.737f, 0.572f);
        public static readonly Color Wall = LightGray;
        public static readonly Color WallCap = MidGray;
        public static readonly Color Baseboard = Hex("#6b5b4a");
        public static readonly Color Plinth = DarkGray;
        public static readonly Color WindowFrame = White;
        public static readonly Color Glass = new Color(Blue.r, Blue.g, Blue.b, 0.22f);
        public static readonly Color Spray = Lightened(Blue, 0.6f);
        public static readonly Color SkyDay = Lightened(Blue, 0.45f);
        public static readonly Color SkyNight = Darkened(DarkGray, 0.35f);

        // Furniture and decor
        public static readonly Color Cushion = Hex("#4a6fa5");
        public static readonly Color CushionDark = Hex("#3a5580");
        public static readonly Color CushionLight = Hex("#6088b8");
        public static readonly Color ScreenOff = DarkGray;
        public static readonly Color ScreenOn = Blue;
        public static readonly Color Rug = Teal;
        public static readonly Color RugBorder = Cream;
        public static readonly Color Pot = Orange;
        public static readonly Color Leaf = Green;
        public static readonly Color LeafDark = Hex("#265c42");
        public static readonly Color LampShade = Cream;
        public static readonly Color LampGlow = WarmYellow;
        public static readonly Color ClockFace = White;

        // Light and backdrop
        public static readonly Color KeyLight = Lightened(WarmYellow, 0.7f);
        public static readonly Color Backdrop = Darkened(DarkGray, 0.45f);
        public static readonly Color BackdropWarm = Darkened(Baseboard, 0.35f);
        public static readonly Color ShadowCool = Hex("#29366f");
        public static readonly Color GhostValid = new Color(Green.r, Green.g, Green.b, 0.45f);
        public static readonly Color GhostInvalid = new Color(Red.r, Red.g, Red.b, 0.45f);

        // Agent clothing and hair
        public static readonly Color AlicePrimary = Hex("#3b5dc9");
        public static readonly Color AliceSecondary = Hex("#29366f");
        public static readonly Color AliceHair = WoodMid;
        public static readonly Color BobPrimary = Green;
        public static readonly Color BobSecondary = Hex("#265c42");
        public static readonly Color BobHair = DarkGray;
        public static readonly Color ClaraPrimary = Hex("#b55088");
        public static readonly Color ClaraSecondary = Hex("#68386c");
        public static readonly Color ClaraHair = Lightened(Red, 0.3f);
        public static readonly Color DavePrimary = Orange;
        public static readonly Color DaveSecondary = WoodMid;
        public static readonly Color DaveHair = MidGray;
        public static readonly Color EmmaPrimary = Blue;
        public static readonly Color EmmaSecondary = Teal;
        public static readonly Color EmmaHair = Outline;

        // Playable sets. Noir reserves its spot colour for vermilion, pink and cherry
        // surfaces. Wood stays silver. Give the five faces distinct values against the set.
        public static readonly Color NoirBlack = Hex("#100f19");
        public static readonly Color NoirBackdrop = Hex("#514e62");
        public static readonly Color NoirRed = Hex("#ed2343");
        public static readonly Color NoirSilver = Hex("#e7e5ee");
        public static readonly Color PixelShadow = Hex("#271b51");
        public static readonly Color PixelMint = Hex("#6affdd");

        public static Color Noir(Color c, bool actor)
        {
            if (c.r > .54f && c.g < .63f && c.r - c.g > .29f && c.b > .26f)
                return NoirRed;
            if (actor && c.r > .9f && c.g < .65f && c.b < .29f)
                return NoirRed; // Mona
            float value = Mathf.InverseLerp(.17f, .94f, c.grayscale);
            if (actor && value > .1f)
                value = .25f + value * .75f;
            return Color.Lerp(NoirBlack, NoirSilver, value);
        }

        // Eight stops per channel, before the shadow and lamp bands.
        public static Color Pixel(Color c)
        {
            if (c.maxColorComponent < .25f)
                return Outline;
            Color.RGBToHSV(c, out float h, out float s, out float v);
            var vivid = Color.HSVToRGB(h, Mathf.Clamp01(s * 1.18f), Mathf.Min(1, v * 1.12f));
            float Step(float channel) => Mathf.Round(channel * 7f) / 7f;
            return new Color(Step(vivid.r), Step(vivid.g), Step(vivid.b));
        }

        // UI
        public static readonly Color UiPanel = new Color(Outline.r, Outline.g, Outline.b, 0.82f);
        public static readonly Color UiText = White;
        public static readonly Color UiTextDim = LightGray;
        public static readonly Color Shadow = new Color(0f, 0f, 0f, 0.22f);
        public static readonly Color Clear = new Color(0f, 0f, 0f, 0f);
        /// <summary>A multiplier that leaves a colour as it is (not a surface colour).</summary>
        public static readonly Color NoTint = new Color(1f, 1f, 1f, 1f);
        public static readonly Color SelectionRing = new Color(WarmYellow.r, WarmYellow.g, WarmYellow.b, 0.55f);
        public static readonly Color Bubble = new Color(White.r, White.g, White.b, 0.96f);
        public static readonly Color BubbleText = Outline;
        public static readonly Color BubbleHostile = Lightened(Red, 0.72f);
        public static readonly Color Affection = Lightened(ClaraPrimary, 0.35f);
        public static readonly Color Friction = Red;

        /// <summary>The sixteen core colours, for palette-quantized rendering.</summary>
        public static readonly Color[] Core16 =
        {
            Outline, DarkGray, MidGray, LightGray, Cream, White,
            WoodDark, WoodMid, WoodLight,
            WarmYellow, Green, Blue, Red, Orange, Purple, Teal,
        };

        public static Color Hex(string hex)
        {
            return ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
        }

        /// <summary>Godot's Color.darkened: scale RGB toward black.</summary>
        public static Color Darkened(Color c, float amount)
        {
            float k = 1f - amount;
            return new Color(c.r * k, c.g * k, c.b * k, c.a);
        }

        /// <summary>Godot's Color.lightened: move RGB toward white.</summary>
        public static Color Lightened(Color c, float amount)
        {
            return new Color(c.r + (1f - c.r) * amount, c.g + (1f - c.g) * amount, c.b + (1f - c.b) * amount, c.a);
        }

        public static Color WithAlpha(Color c, float alpha) => new Color(c.r, c.g, c.b, alpha);
    }
}
