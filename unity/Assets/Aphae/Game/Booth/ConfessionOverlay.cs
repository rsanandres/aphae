using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Aphae.Game
{
    /// <summary>
    /// What a confession puts on the screen: the button that offers the
    /// close-up, and the caption. All of its looks are in this file, and
    /// none of the rules are.
    /// </summary>
    public sealed class ConfessionOverlay : MonoBehaviour
    {
        // --- The look ---
        const string PromptText = "Confession in the booth", RecText = "REC";
        static readonly Vector2 PromptSize = new Vector2(150f, 20f);
        const float PromptTextSize = 9f, LineSize = 14f, NameSize = 10f, RecSize = 8f, RecDot = 5f;
        const float BottomMargin = 12f, SideMargin = 12f, CaptionWidth = 430f, PromptGap = 5f, Padding = 9f, HeaderHeight = 15f;
        static Color CaptionFill => Palette.WithAlpha(Palette.Outline, 0.88f);

        RectTransform _rect, _prompt, _caption;
        TMP_Text _name, _line;
        float _shownWidth;

        public event Action PromptClicked;

        public RectTransform Prompt => _prompt;
        public RectTransform Caption => _caption;
        public bool PromptVisible => _prompt.gameObject.activeSelf;
        public bool CaptionVisible => _caption.gameObject.activeSelf;
        public string NameText => _name.text;
        public string LineText => _line.text;
        public TMP_Text LineLabel => _line;

        public static ConfessionOverlay Create(Transform canvas)
        {
            var go = new GameObject("Confession", typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            var overlay = go.AddComponent<ConfessionOverlay>();
            overlay.Build();
            return overlay;
        }

        void Build()
        {
            _rect = (RectTransform)transform;
            UiKit.Stretch(_rect);

            _prompt = UiKit.MakePanel("ConfessionPrompt", _rect, Palette.UiPanel);
            UiKit.Anchor(_prompt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            _prompt.anchoredPosition = new Vector2(0f, BottomMargin);
            _prompt.sizeDelta = PromptSize;
            var image = _prompt.GetComponent<Image>();
            image.raycastTarget = true; // a click on the button is not a click on the room
            var promptLabel = UiKit.MakeText("Label", _prompt, PromptText, PromptTextSize, Palette.WarmYellow, TextAlignmentOptions.Center);
            UiKit.Stretch(promptLabel.rectTransform, 4f, 0f, 4f, 0f);
            var button = _prompt.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => PromptClicked?.Invoke());
            _prompt.gameObject.SetActive(false);

            _caption = UiKit.MakePanel("ConfessionCaption", _rect, CaptionFill);
            UiKit.Anchor(_caption, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0f));
            _name = UiKit.MakeText("Name", _caption, "", NameSize, Palette.WarmYellow, TextAlignmentOptions.MidlineLeft);
            _name.fontStyle = FontStyles.Bold;
            Header(_name.rectTransform);
            var rec = UiKit.MakeText("Rec", _caption, RecText, RecSize, Palette.Red, TextAlignmentOptions.MidlineRight);
            rec.fontStyle = FontStyles.Bold;
            Header(rec.rectTransform);
            var dot = UiKit.MakePanel("Rec Dot", rec.transform, Palette.Red);
            UiKit.Anchor(dot, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f));
            dot.anchoredPosition = new Vector2(-24f, 0f);
            dot.sizeDelta = Vector2.one * RecDot;
            _line = UiKit.MakeText("Line", _caption, "", LineSize, Palette.UiText, TextAlignmentOptions.Center);
            _line.textWrappingMode = TextWrappingModes.Normal;
            UiKit.Stretch(_line.rectTransform, Padding, Padding + HeaderHeight, Padding, Padding);
            _caption.gameObject.SetActive(false);
        }

        static void Header(RectTransform rect)
        {
            UiKit.Anchor(rect, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f));
            rect.offsetMin = new Vector2(Padding, -Padding * 0.5f - HeaderHeight);
            rect.offsetMax = new Vector2(-Padding, -Padding * 0.5f);
        }

        public void ShowPrompt(bool show)
        {
            if (_prompt.gameObject.activeSelf != show)
                _prompt.gameObject.SetActive(show);
        }

        /// <summary>Show a line, clear of a panel that takes this much of the left side. An empty line hides the caption.</summary>
        public void ShowCaption(string speaker, string line, float leftInUse, float rightInUse = 0f)
        {
            bool show = !string.IsNullOrEmpty(line);
            if (_caption.gameObject.activeSelf != show)
                _caption.gameObject.SetActive(show);
            _prompt.anchoredPosition = new Vector2(0f, BottomMargin);
            if (!show)
                return;
            float left = leftInUse + SideMargin;
            float right = rightInUse + SideMargin;
            float room = _rect.rect.width - left - right;
            float width = Mathf.Min(CaptionWidth, Mathf.Max(40f, room));
            _caption.anchoredPosition = new Vector2(left + Mathf.Max(0f, room) * 0.5f, BottomMargin);
            _name.text = speaker;
            if (_line.text != line || !Mathf.Approximately(width, _shownWidth))
            {
                _line.text = line;
                _shownWidth = width;
                float height = _line.GetPreferredValues(line, width - Padding * 2f, 0f).y;
                _caption.sizeDelta = new Vector2(width, height + HeaderHeight + Padding * 2f);
            }
            // Someone else may sit down before this has been read: their button goes above it.
            _prompt.anchoredPosition += new Vector2(0f, _caption.sizeDelta.y + PromptGap);
        }
    }
}
