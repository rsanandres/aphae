using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// A small pixel buffer with a top-left origin (y down), matching how the
    /// Godot sprite factory addresses pixels. Converts to a point-filtered
    /// texture or sprite at 16 pixels per unit.
    /// </summary>
    public sealed class PixelCanvas
    {
        public int Width { get; }
        public int Height { get; }
        readonly Color[] _pixels;

        public PixelCanvas(int width, int height)
        {
            Width = width;
            Height = height;
            _pixels = new Color[width * height]; // transparent
        }

        public bool Contains(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

        public Color Get(int x, int y) => Contains(x, y) ? _pixels[y * Width + x] : Palette.Clear;

        /// <summary>Set one pixel; writes outside the canvas are ignored.</summary>
        public void Set(int x, int y, Color color)
        {
            if (Contains(x, y))
                _pixels[y * Width + x] = color;
        }

        public void Row(int y, int xFrom, int xToExclusive, Color color)
        {
            for (int x = xFrom; x < xToExclusive; x++)
                Set(x, y, color);
        }

        public void Column(int x, int yFrom, int yToExclusive, Color color)
        {
            for (int y = yFrom; y < yToExclusive; y++)
                Set(x, y, color);
        }

        public void Rect(int x, int y, int w, int h, Color color)
        {
            for (int py = y; py < y + h; py++)
                for (int px = x; px < x + w; px++)
                    Set(px, py, color);
        }

        /// <summary>Alpha-blend a colour over what is already there.</summary>
        public void BlendRect(int x, int y, int w, int h, Color color)
        {
            for (int py = y; py < y + h; py++)
            {
                for (int px = x; px < x + w; px++)
                {
                    if (!Contains(px, py))
                        continue;
                    Color dst = Get(px, py);
                    float a = color.a + dst.a * (1f - color.a);
                    Color rgb = a <= 0f ? Palette.Clear : (color * color.a + dst * dst.a * (1f - color.a)) / a;
                    Set(px, py, new Color(rgb.r, rgb.g, rgb.b, a));
                }
            }
        }

        public void RectOutline(int x, int y, int w, int h, Color color)
        {
            Row(y, x, x + w, color);
            Row(y + h - 1, x, x + w, color);
            Column(x, y, y + h, color);
            Column(x + w - 1, y, y + h, color);
        }

        /// <summary>
        /// A copy grown by 1px per side with a 1px outline around every
        /// opaque region (4-connected), so a silhouette separates from any
        /// floor colour.
        /// </summary>
        public PixelCanvas Outlined() => Outlined(Palette.Outline);

        public PixelCanvas Outlined(Color outline)
        {
            var result = new PixelCanvas(Width + 2, Height + 2);
            for (int y = 0; y < Height; y++)
                for (int x = 0; x < Width; x++)
                    result.Set(x + 1, y + 1, Get(x, y));

            for (int y = 0; y < result.Height; y++)
            {
                for (int x = 0; x < result.Width; x++)
                {
                    if (result.Get(x, y).a > 0.01f)
                        continue;
                    if (IsBody(result, x + 1, y, outline) || IsBody(result, x - 1, y, outline) ||
                        IsBody(result, x, y + 1, outline) || IsBody(result, x, y - 1, outline))
                        result.Set(x, y, outline);
                }
            }
            return result;
        }

        static bool IsBody(PixelCanvas canvas, int x, int y, Color outline)
        {
            if (!canvas.Contains(x, y))
                return false;
            Color p = canvas.Get(x, y);
            return p.a > 0.01f && !Approximately(p, outline);
        }

        static bool Approximately(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) < 0.001f && Mathf.Abs(a.g - b.g) < 0.001f &&
                   Mathf.Abs(a.b - b.b) < 0.001f && Mathf.Abs(a.a - b.a) < 0.001f;
        }

        public Texture2D ToTexture(string name)
        {
            var texture = new Texture2D(Width, Height, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave,
            };
            var flipped = new Color[_pixels.Length]; // textures are bottom-up
            for (int y = 0; y < Height; y++)
                System.Array.Copy(_pixels, y * Width, flipped, (Height - 1 - y) * Width, Width);
            texture.SetPixels(flipped);
            texture.Apply(false, false);
            return texture;
        }

        /// <summary>A centred sprite at 16 pixels per unit.</summary>
        public Sprite ToSprite(string name)
        {
            var sprite = Sprite.Create(ToTexture(name), new Rect(0, 0, Width, Height), new Vector2(0.5f, 0.5f),
                WorldSpace.PixelsPerUnit, 0, SpriteMeshType.FullRect);
            sprite.name = name;
            sprite.hideFlags = HideFlags.DontSave;
            return sprite;
        }
    }
}
