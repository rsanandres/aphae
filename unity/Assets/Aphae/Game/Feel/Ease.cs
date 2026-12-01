using System;
using System.Collections;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>Easing curves and a small tween helper; no packages needed.</summary>
    public static class Ease
    {
        public static float OutCubic(float t)
        {
            float u = 1f - Mathf.Clamp01(t);
            return 1f - u * u * u;
        }

        /// <summary>Overshoots a little past 1 before settling.</summary>
        public static float OutBack(float t)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            float u = Mathf.Clamp01(t) - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }

        public static float OutElastic(float t)
        {
            t = Mathf.Clamp01(t);
            if (t <= 0f) return 0f;
            if (t >= 1f) return 1f;
            const float c4 = 2f * Mathf.PI / 3f;
            return Mathf.Pow(2f, -10f * t) * Mathf.Sin((t * 10f - 0.75f) * c4) + 1f;
        }

        /// <summary>
        /// Runs on unscaled time by default, so menus and feedback keep
        /// moving while the game is paused; pass unscaled: false for
        /// gameplay motion that should freeze with it.
        /// </summary>
        public static IEnumerator Tween(float duration, Action<float> apply, Func<float, float> ease, bool unscaled = true)
        {
            for (float t = 0f; t < 1f; t += (unscaled ? Time.unscaledDeltaTime : Time.deltaTime) / Mathf.Max(duration, 0.0001f))
            {
                apply(ease(t));
                yield return null;
            }
            apply(1f);
        }
    }
}
