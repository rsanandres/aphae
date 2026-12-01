using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Aphae.Game
{
    /// <summary>
    /// One look: how primitives are cut, how surfaces are shaded, how the
    /// scene is lit and finished. Every colour is a palette colour.
    /// </summary>
    public sealed class StylePreset
    {
        public string Name;

        // Surfaces
        public MeshVariant Mesh;
        public bool ClaySurface;           // stock URP Lit instead of the toon family
        public float Bands;                // 0 soft, 2 or 3 stepped
        public float BandEdge = 0.02f;
        public float ShadowDarkness;       // how far the shadow band is darkened
        public Color ShadowTint;           // the cool colour shadows lean toward
        public float ShadowTintAmount;
        public float Smoothness = 0.2f;    // clay only
        public float Warmth;               // palette transform: lean every colour toward cream
        public float LampStrength = 1f;

        // Key light and ambient
        public Color KeyColor;
        public float KeyIntensity;
        public float KeyElevation;
        public float KeyAzimuth;
        public float ShadowStrength = 1f;
        public Color AmbientSky, AmbientEquator, AmbientGround;
        public Color Background;
        public bool Fog;
        public Color FogColor;
        public float FogDensity;

        // Post-processing
        public TonemappingMode Tonemapping;
        public float Bloom;
        public float BloomThreshold = 1.1f;
        public float Vignette;
        public float Saturation;
        public float Contrast;
        public bool DepthOfField;
        public float Aperture = 2.8f;
        public float FocalLength = 120f;

        // Renderer
        public bool Outline;
        public float OutlineThickness = 2f;
        public bool AmbientOcclusion;
        public int Msaa = 4;
        public bool Pixelated;
        public int PixelHeight = 270;
        public bool Quantize;
        public float Dither = 0.06f;

        /// <summary>The palette transform this look applies to every surface colour.</summary>
        public Color Surface(Color color)
        {
            if (Warmth <= 0f)
                return color;
            Color warm = Color.Lerp(color, Palette.Cream, Warmth);
            warm.a = color.a;
            return warm;
        }

        /// <summary>The shadow band for a surface colour: darker and leaning cool, never black.</summary>
        public Color ShadowOf(Color surface)
        {
            Color dark = Palette.Darkened(surface, ShadowDarkness);
            Color result = Color.Lerp(dark, ShadowTint, ShadowTintAmount);
            result.a = 1f;
            return result;
        }

        /// <summary>The whole-number pixel size for the pixelated look at a given view height.</summary>
        public static int PixelScale(int viewHeight, int targetHeight)
        {
            return Mathf.Clamp(Mathf.RoundToInt(viewHeight / (float)Mathf.Max(targetHeight, 1)), 1, 10);
        }
    }

    /// <summary>The four looks.</summary>
    public static class StylePresets
    {
        public static StylePreset[] All() => new[] { Toon(), FlatDiorama(), Pixelated(), Clay() };

        public static StylePreset Toon() => new StylePreset
        {
            Name = "Toon",
            Mesh = MeshVariant.Bevelled,
            Bands = 3f,
            ShadowDarkness = 0.34f, ShadowTint = Palette.ShadowCool, ShadowTintAmount = 0.22f,
            KeyColor = Palette.KeyLight, KeyIntensity = 1.2f, KeyElevation = 52f, KeyAzimuth = 32f,
            AmbientSky = Palette.SkyDay, AmbientEquator = Palette.LightGray, AmbientGround = Palette.Baseboard,
            Background = Palette.Backdrop,
            Tonemapping = TonemappingMode.None,
            Bloom = 0.15f, Vignette = 0.2f,
            Outline = true, OutlineThickness = 2f,
            Msaa = 4,
        };

        public static StylePreset FlatDiorama() => new StylePreset
        {
            Name = "Flat diorama",
            Mesh = MeshVariant.Sharp,
            Bands = 0f,
            ShadowDarkness = 0.26f, ShadowTint = Palette.ShadowCool, ShadowTintAmount = 0.16f,
            Warmth = 0.08f,
            KeyColor = Palette.KeyLight, KeyIntensity = 1.15f, KeyElevation = 44f, KeyAzimuth = 32f,
            ShadowStrength = 0.8f,
            AmbientSky = Palette.SkyDay, AmbientEquator = Palette.Cream, AmbientGround = Palette.Baseboard,
            Background = Palette.Backdrop,
            Fog = true, FogColor = Palette.Backdrop, FogDensity = 0.006f,
            Tonemapping = TonemappingMode.Neutral,
            Bloom = 0.3f, Vignette = 0.25f, Saturation = 8f, Contrast = 5f,
            Msaa = 4,
        };

        public static StylePreset Pixelated() => new StylePreset
        {
            Name = "Pixelated",
            Mesh = MeshVariant.SharpSmooth,
            Bands = 2f, BandEdge = 0.005f,
            ShadowDarkness = 0.36f, ShadowTint = Palette.ShadowCool, ShadowTintAmount = 0.24f,
            KeyColor = Palette.KeyLight, KeyIntensity = 1.2f, KeyElevation = 52f, KeyAzimuth = 32f,
            AmbientSky = Palette.SkyDay, AmbientEquator = Palette.LightGray, AmbientGround = Palette.Baseboard,
            Background = Palette.Backdrop,
            Tonemapping = TonemappingMode.None,
            Bloom = 0f, Vignette = 0f,
            Outline = true, OutlineThickness = 1f,
            Msaa = 1,
            Pixelated = true, PixelHeight = 270,
        };

        public static StylePreset Clay() => new StylePreset
        {
            Name = "Clay",
            Mesh = MeshVariant.Rounded,
            ClaySurface = true, Smoothness = 0.22f,
            Warmth = 0.12f,
            KeyColor = Palette.KeyLight, KeyIntensity = 1.35f, KeyElevation = 40f, KeyAzimuth = 32f,
            ShadowStrength = 0.85f,
            AmbientSky = Palette.SkyDay, AmbientEquator = Palette.Cream, AmbientGround = Palette.WoodMid,
            Background = Palette.BackdropWarm,
            Tonemapping = TonemappingMode.ACES,
            Bloom = 0.3f, Vignette = 0.25f, Saturation = 6f, Contrast = 4f,
            DepthOfField = true, Aperture = 2.4f, FocalLength = 130f,
            AmbientOcclusion = true,
            Msaa = 4,
        };
    }
}
