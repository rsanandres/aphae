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
        const float BottomMargin = 12f, SideMargin = 12f, CaptionWidth = 430f, MinCaptionWidth = 280f, PromptGap = 5f, Padding = 9f, HeaderHeight = 15f;
        static Color CaptionFill => Palette.WithAlpha(Palette.Outline, 0.88f);

        RectTransform _rect, _prompt, _caption;
        TMP_Text _name, _line, _promptLabel;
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
            _promptLabel = UiKit.MakeText("Label", _prompt, PromptText, PromptTextSize, Palette.WarmYellow, TextAlignmentOptions.Center);
            UiKit.Stretch(_promptLabel.rectTransform, 4f, 0f, 4f, 0f);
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

        internal void SetInterview(bool interview) =>
            _promptLabel.text = interview ? "Watch booth interview" : PromptText;

        public void ShowPrompt(bool show)
        {
            if (_prompt.gameObject.activeSelf != show)
                _prompt.gameObject.SetActive(show);
        }

        /// <summary>A long line has less than <see cref="MinCaptionWidth"/> beside the info panel, so that panel should wait.</summary>
        public bool CaptionNeedsLeftClear(float screenWidth, float rightReserve)
        {
            if (!CaptionVisible || string.IsNullOrEmpty(_line.text))
                return false;
            if (_line.GetPreferredValues(_line.text, 4000f, 0f).x <= CaptionWidth)
                return false;
            float room = screenWidth - AgentInspector.Width - rightReserve - SideMargin * 2f;
            return room < MinCaptionWidth;
        }

        /// <summary>Show a line, clear of a panel that takes this much of the left side. An empty line hides the caption.</summary>
        public void ShowCaption(string speaker, string line, float leftInUse, float rightInUse = 0f)
        {
            bool show = !string.IsNullOrEmpty(line);
            if (_caption.gameObject.activeSelf != show)
                _caption.gameObject.SetActive(show);
            if (!show)
            {
                PlacePrompt(leftInUse, rightInUse, 0f, false);
                return;
            }
            _name.text = speaker;
            _line.text = line;
            bool longLine = _line.GetPreferredValues(line, 4000f, 0f).x > CaptionWidth;
            if (longLine && leftInUse > 0f && RoomFor(leftInUse, rightInUse) < MinCaptionWidth)
            {
                var inspector = Inspector();
                if (inspector != null)
                    inspector.HoldAside(true);
                leftInUse = 0f;
            }
            float room = RoomFor(leftInUse, rightInUse);
            bool lift = longLine && room < MinCaptionWidth;
            float width = lift
                ? Mathf.Min(CaptionWidth, Mathf.Max(40f, _rect.rect.width - SideMargin * 2f))
                : Mathf.Min(CaptionWidth, Mathf.Max(40f, room));
            float height = _line.GetPreferredValues(line, width - Padding * 2f, 0f).y + HeaderHeight + Padding * 2f;
            _shownWidth = width;
            _caption.sizeDelta = new Vector2(width, height);
            float bottom = lift ? SideTop() + PromptGap : BottomMargin;
            float center = lift ? _rect.rect.width * 0.5f : leftInUse + SideMargin + Mathf.Max(0f, room) * 0.5f;
            _caption.anchoredPosition = new Vector2(center, bottom);
            PlacePrompt(leftInUse, rightInUse, height, lift);
        }

        float RoomFor(float leftInUse, float rightInUse) =>
            _rect.rect.width - (leftInUse + SideMargin) - (rightInUse + SideMargin);

        void PlacePrompt(float leftInUse, float rightInUse, float captionHeight, bool captionLifted)
        {
            float width = _rect.rect.width;
            float gapLeft = leftInUse;
            float gapRight = width - rightInUse;
            float gap = gapRight - gapLeft;
            float y = BottomMargin + (captionHeight > 0f ? captionHeight + PromptGap : 0f);
            float centerFromLeft = width * 0.5f;
            if (captionLifted)
                y = SideTop() + PromptGap + captionHeight + PromptGap;
            else if (gap >= PromptSize.x + 8f)
                centerFromLeft = (gapLeft + gapRight) * 0.5f;
            else
                y = Mathf.Max(y, SideTop() + PromptGap);
            _prompt.anchoredPosition = new Vector2(centerFromLeft - width * 0.5f, y);
        }

        // How high the side panels reach, measured from the bottom of this overlay.
        float SideTop()
        {
            float top = 0f;
            var producer = _rect.parent != null ? _rect.parent.GetComponentInChildren<ProducerPanel>(true) : null;
            if (producer != null)
            {
                top = Mathf.Max(top, TopOf(producer.WindowRect));
                top = Mathf.Max(top, TopOf(producer.ButtonRect));
            }
            var inspector = Inspector();
            if (inspector != null)
                top = Mathf.Max(top, TopOf(inspector.Panel));
            return top;
        }

        float TopOf(RectTransform panel)
        {
            if (panel == null || !panel.gameObject.activeInHierarchy)
                return 0f;
            var corners = new Vector3[4];
            panel.GetWorldCorners(corners);
            float top = 0f;
            for (int i = 0; i < 4; i++)
            {
                float fromBottom = ((Vector2)_rect.InverseTransformPoint(corners[i])).y - _rect.rect.yMin;
                if (fromBottom > top)
                    top = fromBottom;
            }
            return top;
        }

        AgentInspector Inspector() =>
            _rect.parent != null ? _rect.parent.GetComponentInChildren<AgentInspector>(true) : null;
    }
}
