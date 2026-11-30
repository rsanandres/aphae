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

        // Office surfaces (scenes/world/office.gd)
        public static readonly Color FloorBase = new Color(0.847f, 0.769f, 0.604f);
        public static readonly Color FloorAlt = new Color(0.818f, 0.737f, 0.572f);
        public static readonly Color WallFace = DarkGray;
        public static readonly Color WallTop = MidGray;
        public static readonly Color Baseboard = Hex("#6b5b4a");

        // Couch upholstery (scripts/utils/sprite_factory.gd)
        public static readonly Color Cushion = Hex("#4a6fa5");
        public static readonly Color CushionDark = Hex("#3a5580");
        public static readonly Color CushionLight = Hex("#6088b8");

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

        // UI
        public static readonly Color UiPanel = new Color(Outline.r, Outline.g, Outline.b, 0.82f);
        public static readonly Color UiText = White;
        public static readonly Color UiTextDim = LightGray;
        public static readonly Color Shadow = new Color(0f, 0f, 0f, 0.22f);
        public static readonly Color Clear = new Color(0f, 0f, 0f, 0f);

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
