using UnityEngine;

namespace Aphae.Game
{
    /// <summary>A slightly crooked five-stroke mark with a second, lighter pass of the pencil.</summary>
    public sealed class PencilStar : MonoBehaviour
    {
        static readonly Vector2[] Stroke = {
            new Vector2(0.12f, 0.04f), new Vector2(0.46f, 0.96f), new Vector2(0.83f, 0.13f),
            new Vector2(0.04f, 0.62f), new Vector2(0.96f, 0.70f), new Vector2(0.09f, 0.03f),
        };

        public static RectTransform Draw(Transform parent, float size)
        {
            var rect = UiKit.MakeRect("Grease pencil star", parent);
            rect.gameObject.AddComponent<PencilStar>();
            for (int i = 1; i < Stroke.Length; i++)
            {
                var a = Stroke[i - 1];
                var b = Stroke[i];
                var direction = b - a;
                void Line(Vector2 at, float width, float alpha)
                {
                    var stroke = UiKit.MakePanel("Pencil", rect, Palette.WithAlpha(Palette.Outline, alpha));
                    UiKit.Anchor(stroke, at, at, new Vector2(0.5f, 0.5f));
                    stroke.sizeDelta = new Vector2(size * (direction.magnitude + 0.04f), size * width);
                    stroke.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
                }
                var middle = (a + b) * 0.5f;
                Line(middle, 0.105f, 1f);
                Line(middle + Vector2.Perpendicular(direction).normalized * 0.075f, 0.035f, 0.65f);
            }
            return rect;
        }
    }
}
