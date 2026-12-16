using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// A short line under the one next to the clock: who has just told whom.
    /// It stays up for real seconds, whatever the speed, and one that comes
    /// while another is up waits for its turn.
    /// </summary>
    public sealed class EpisodeNote : MonoBehaviour
    {
        public const string Name = "EpisodeNote";
        public const float Seconds = 4f;

        // --- The look ---
        const float Left = 142f, Top = 27f, Height = 16f, Padding = 6f, TextSize = 9f;

        readonly Queue<string> _waiting = new Queue<string>();
        TMP_Text _label;
        RectTransform _panel;
        float _left;

        public bool Showing => _panel.gameObject.activeSelf;
        public string Text => _label.text;

        public static EpisodeNote Create(Transform hud)
        {
            var rect = UiKit.MakePanel(Name, hud, Palette.UiPanel);
            UiKit.Anchor(rect, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            rect.anchoredPosition = new Vector2(Left, -Top);
            rect.SetSiblingIndex(3);
            var note = rect.gameObject.AddComponent<EpisodeNote>();
            note._panel = rect;
            note._label = UiKit.MakeText("Label", rect, "", TextSize, Palette.WarmYellow, TextAlignmentOptions.MidlineLeft);
            UiKit.Stretch(note._label.rectTransform, Padding, 0f, Padding, 0f);
            rect.gameObject.SetActive(false);
            return note;
        }

        public void Show(string text) => _waiting.Enqueue(text);

        public void Clear()
        {
            _waiting.Clear();
            _left = 0f;
            _panel.gameObject.SetActive(false);
        }

        /// <summary>Time that nobody could read it in does not count.</summary>
        public void Tick(float realDelta, bool readable)
        {
            if (readable)
                _left -= realDelta;
            if (_left <= 0f && _waiting.Count > 0)
            {
                _left = Seconds;
                _panel.gameObject.SetActive(true); // text that has never been on cannot be measured
                _label.text = _waiting.Dequeue();
                _panel.sizeDelta = new Vector2(_label.GetPreferredValues(_label.text, 1000f, Height).x + Padding * 2f, Height);
            }
            bool show = readable && _left > 0f;
            if (_panel.gameObject.activeSelf != show)
                _panel.gameObject.SetActive(show);
        }
    }
}
