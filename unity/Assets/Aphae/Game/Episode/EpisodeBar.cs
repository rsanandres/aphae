using TMPro;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>The line next to the clock that says what an episode is waiting for.</summary>
    public sealed class EpisodeBar : MonoBehaviour
    {
        public const string Name = "EpisodeBar";

        // --- The look ---
        const float Left = 142f, Top = 6f, Height = 18f, Padding = 6f, TextSize = 9f;

        TMP_Text _label;

        public string Text => _label.text;

        public static EpisodeBar Create(Transform hud)
        {
            var rect = UiKit.MakePanel(Name, hud, Palette.UiPanel);
            UiKit.Anchor(rect, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            rect.anchoredPosition = new Vector2(Left, -Top);
            rect.SetSiblingIndex(2); // under the note that names a look
            var bar = rect.gameObject.AddComponent<EpisodeBar>();
            bar._label = UiKit.MakeText("Label", rect, "", TextSize, Palette.UiText, TextAlignmentOptions.MidlineLeft);
            UiKit.Stretch(bar._label.rectTransform, Padding, 0f, Padding, 0f);
            rect.gameObject.SetActive(false);
            return bar;
        }

        /// <summary>Nothing to say hides it.</summary>
        public void Show(string text)
        {
            bool show = !string.IsNullOrEmpty(text);
            gameObject.SetActive(show);
            if (!show || _label.text == text)
                return;
            _label.text = text;
            ((RectTransform)transform).sizeDelta = new Vector2(_label.GetPreferredValues(text, 1000f, Height).x + Padding * 2f, Height);
        }
    }
}
