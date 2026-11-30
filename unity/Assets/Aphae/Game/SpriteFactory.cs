using Aphae.Core;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// Generates the pixel art procedurally, pixel for pixel as
    /// scripts/utils/sprite_factory.gd does in the Godot project.
    /// </summary>
    public static partial class SpriteFactory
    {
        // --- ROOM ---

        /// <summary>
        /// The room on a view-sized canvas: warm floor with a faint 32px
        /// checker, a wall face along the top, baseboards on the other
        /// three sides, and an outline around the whole thing.
        /// </summary>
        public static PixelCanvas DrawRoom(Office office)
        {
            var c = new PixelCanvas(Config.ViewWidth, Config.ViewHeight);
            int m = Mathf.RoundToInt(office.Margin);
            int w = Mathf.RoundToInt(office.Width);
            int h = Mathf.RoundToInt(office.Height);

            c.Rect(m, m, w, h, Palette.FloorBase);
            const int checker = 32;
            for (int ty = 0; ty <= h / checker; ty++)
            {
                for (int tx = 0; tx <= w / checker; tx++)
                {
                    if ((tx + ty) % 2 != 1)
                        continue;
                    int cw = Mathf.Min(checker, w - tx * checker);
                    int ch = Mathf.Min(checker, h - ty * checker);
                    if (cw > 0 && ch > 0)
                        c.Rect(m + tx * checker, m + ty * checker, cw, ch, Palette.FloorAlt);
                }
            }

            c.Rect(m - 4, m - 10, w + 8, 10, Palette.WallFace);
            c.Rect(m - 4, m - 10, w + 8, 2, Palette.WallTop);
            c.BlendRect(m - 4, m, w + 8, 2, Palette.WithAlpha(Palette.Outline, 0.35f));
            c.Rect(m - 4, m + h, w + 8, 3, Palette.Baseboard);
            c.Rect(m - 4, m, 4, h, Palette.Baseboard);
            c.Rect(m + w, m, 4, h, Palette.Baseboard);
            c.RectOutline(m - 4, m - 10, w + 8, h + 13, Palette.Outline);
            return c;
        }

        // --- FURNITURE ---

        public static PixelCanvas DrawObject(string type)
        {
            switch (type)
            {
                case "desk": return DrawDesk();
                case "couch": return DrawCouch();
                case "coffee_machine": return DrawCoffeeMachine();
                default: return null;
            }
        }

        public static PixelCanvas DrawDesk()
        {
            var c = new PixelCanvas(24, 16);
            c.Row(3, 1, 23, Palette.WoodMid);
            c.Row(4, 1, 23, Palette.WoodMid);
            c.Row(5, 1, 23, Palette.WoodDark);
            c.Row(2, 1, 23, Palette.WoodLight);
            foreach (int x in new[] { 2, 3, 20, 21 })
                c.Column(x, 6, 14, Palette.WoodDark);
            foreach (int x in new[] { 1, 2, 3, 4, 19, 20, 21, 22 })
                c.Set(x, 14, Palette.Outline);
            c.Rect(8, 0, 8, 2, Palette.DarkGray); // monitor
            c.Row(0, 9, 15, Palette.Blue);
            c.Row(1, 9, 15, Palette.Darkened(Palette.Blue, 0.2f));
            c.Set(11, 2, Palette.MidGray);
            c.Set(12, 2, Palette.MidGray);
            return c.Outlined();
        }

        public static PixelCanvas DrawCoffeeMachine()
        {
            var c = new PixelCanvas(14, 14);
            c.Rect(3, 1, 8, 10, Palette.MidGray);
            c.Column(2, 1, 11, Palette.DarkGray);
            c.Column(11, 1, 11, Palette.DarkGray);
            c.Row(0, 2, 12, Palette.DarkGray);
            c.Row(11, 2, 12, Palette.DarkGray);
            c.Row(1, 3, 11, Palette.LightGray);
            c.Row(2, 3, 11, Palette.Red);
            c.Set(10, 4, Palette.Green);
            c.Set(6, 7, Palette.DarkGray);
            c.Set(7, 7, Palette.DarkGray);
            c.Set(5, 9, Palette.Cream);
            c.Set(6, 8, Palette.Cream);
            c.Set(7, 8, Palette.Cream);
            c.Set(8, 9, Palette.Cream);
            c.Set(5, 10, Palette.Cream);
            c.Set(6, 10, Palette.WoodLight);
            c.Set(7, 10, Palette.WoodLight);
            c.Set(8, 10, Palette.Cream);
            c.Row(12, 1, 13, Palette.Outline);
            return c.Outlined();
        }

        public static PixelCanvas DrawCouch()
        {
            var c = new PixelCanvas(32, 16);
            Color frame = Palette.DarkGray;
            c.Rect(2, 2, 28, 4, Palette.CushionDark);
            c.Row(2, 3, 29, Palette.CushionLight);
            c.Rect(2, 6, 28, 5, Palette.Cushion);
            c.Column(15, 6, 11, Palette.CushionDark);
            c.Column(16, 6, 11, Palette.CushionDark);
            c.Row(6, 3, 14, Palette.CushionLight);
            c.Row(6, 17, 29, Palette.CushionLight);
            c.Column(0, 3, 11, frame);
            c.Column(1, 3, 11, Palette.CushionDark);
            c.Column(30, 3, 11, Palette.CushionDark);
            c.Column(31, 3, 11, frame);
            c.Set(0, 2, Palette.CushionLight);
            c.Set(1, 2, Palette.CushionLight);
            c.Set(30, 2, Palette.CushionLight);
            c.Set(31, 2, Palette.CushionLight);
            foreach (int x in new[] { 3, 4, 27, 28 })
                c.Column(x, 11, 14, Palette.Outline);
            c.Row(11, 3, 29, frame);
            return c.Outlined();
        }

        // --- SHADOWS ---

        /// <summary>A flat ellipse to ground a sprite; the caller sets its alpha.</summary>
        public static PixelCanvas DrawShadow(float radius, float squash)
        {
            int w = Mathf.Max(2, Mathf.CeilToInt(radius * 2f));
            int h = Mathf.Max(2, Mathf.CeilToInt(radius * 2f * squash));
            var c = new PixelCanvas(w, h);
            float rx = w * 0.5f, ry = h * 0.5f;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f - rx) / rx, dy = (y + 0.5f - ry) / ry;
                    if (dx * dx + dy * dy <= 1f)
                        c.Set(x, y, Color.black);
                }
            }
            return c;
        }
    }
}
