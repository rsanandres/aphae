using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// Short text that rises from a point in the world and fades: how a
    /// conversation went, what using something gave. Drawn on the overlay
    /// canvas; labels are pooled, never created per event.
    /// </summary>
    public sealed class FloatingText : MonoBehaviour
    {
        const float Lifetime = 1.1f, Rise = 26f;

        sealed class Item
        {
            public TMP_Text Label;
            public Vector3 World;
            public float Age;
        }

        Camera _camera;
        RectTransform _rect;
        readonly List<Item> _live = new List<Item>();
        readonly Stack<TMP_Text> _pool = new Stack<TMP_Text>();
        int _created;

        public int LiveCount => _live.Count;
        /// <summary>How many labels have ever been made (stays flat once the pool is warm).</summary>
        public int CreatedCount => _created;

        public static FloatingText Create(Transform canvas, Camera camera)
        {
            var go = new GameObject("FloatingText", typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            go.transform.SetAsLastSibling(); // over bubbles and labels
            var floating = go.AddComponent<FloatingText>();
            floating._camera = camera;
            floating._rect = (RectTransform)go.transform;
            UiKit.Stretch(floating._rect);
            return floating;
        }

        public void Spawn(Vector3 world, string text, Color color)
        {
            // Hidden with the HUD on the title screen: a text made now would not age until the
            // run starts, and every one since launch would appear at once.
            if (!gameObject.activeInHierarchy)
                return;
            TMP_Text label;
            if (_pool.Count > 0)
            {
                label = _pool.Pop();
                label.gameObject.SetActive(true);
            }
            else
            {
                label = UiKit.MakeText("Float", transform, "", 11f, color, TextAlignmentOptions.Center);
                label.rectTransform.sizeDelta = new Vector2(160f, 14f);
                label.fontStyle = FontStyles.Bold;
                label.outlineWidth = 0.22f;
                label.outlineColor = Palette.Outline;
                _created++;
            }
            label.text = text;
            label.color = color;
            _live.Add(new Item { Label = label, World = world, Age = 0f });
        }

        void LateUpdate()
        {
            for (int i = _live.Count - 1; i >= 0; i--)
            {
                var item = _live[i];
                item.Age += Time.unscaledDeltaTime;
                float t = item.Age / Lifetime;
                if (t >= 1f)
                {
                    item.Label.gameObject.SetActive(false);
                    _pool.Push(item.Label);
                    _live.RemoveAt(i);
                    continue;
                }
                Vector3 screen = _camera.WorldToScreenPoint(item.World);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_rect, screen, null, out Vector2 local);
                float eased = 1f - (1f - t) * (1f - t) * (1f - t); // out-cubic
                item.Label.rectTransform.anchoredPosition = local + new Vector2(0f, eased * Rise);
                item.Label.alpha = screen.z > 0f ? 1f - t * t : 0f;
                item.Label.rectTransform.localScale = Vector3.one * (t < 0.15f ? Mathf.Lerp(0.6f, 1.15f, t / 0.15f) : Mathf.Lerp(1.15f, 1f, (t - 0.15f) / 0.2f));
            }
        }
    }
}
