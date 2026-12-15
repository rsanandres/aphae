using TMPro;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>Small helpers for building the uGUI hierarchy from code.</summary>
    public static class UiKit
    {
        public static Canvas MakeCanvas(GameObject go, int sortingOrder)
        {
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; // native resolution, outside the pixel-perfect view
            canvas.sortingOrder = sortingOrder;
            var scaler = go.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(Hud.ReferenceWidth, Hud.ReferenceHeight);
            scaler.matchWidthOrHeight = 0.5f;
            go.AddComponent<UnityEngine.UI.GraphicRaycaster>();
            return canvas;
        }

        /// <summary>
        /// Overlay canvases map a screen point with a null camera. A canvas drawn
        /// by a camera needs that camera, or the point lands away from the head.
        /// </summary>
        public static Camera EventCamera(RectTransform rect, Camera fallback)
        {
            var canvas = rect != null ? rect.GetComponentInParent<Canvas>() : null;
            if (canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay)
                return null;
            return canvas.worldCamera != null ? canvas.worldCamera : fallback;
        }

        /// <summary>Cmd, Ctrl, Alt or Shift is down, so a key is part of a shortcut and not a press of its own.</summary>
        public static bool HasModifier(UnityEngine.InputSystem.Keyboard keyboard) =>
            keyboard.shiftKey.isPressed || keyboard.ctrlKey.isPressed || keyboard.altKey.isPressed ||
            keyboard.leftMetaKey.isPressed || keyboard.rightMetaKey.isPressed;

        public static RectTransform MakeRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform MakePanel(string name, Transform parent, Color color)
        {
            var rect = MakeRect(name, parent);
            var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        public static TMP_Text MakeText(string name, Transform parent, string text, float size, Color color,
            TextAlignmentOptions alignment)
        {
            var rect = MakeRect(name, parent);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.characterSpacing = 3f; // the stock font, deliberately set a little wide
            return label;
        }

        /// <summary>Pin a rect to one anchor point with a matching pivot.</summary>
        public static void Anchor(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
        }

        /// <summary>Fill the parent, inset by the given margins.</summary>
        public static void Stretch(RectTransform rect, float left = 0f, float top = 0f, float right = 0f, float bottom = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }
    }
}
