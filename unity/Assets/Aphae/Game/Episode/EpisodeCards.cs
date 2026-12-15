using System;
using System.Collections.Generic;
using Aphae.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Aphae.Game
{
    /// <summary>
    /// The full-screen cards of an episode. Everything about how they look is
    /// in this file and nothing about what they mean: it is given a card,
    /// draws it, and says which button was pressed. Each card is one panel,
    /// filled from the top down, in the 640x360 space of the HUD.
    /// </summary>
    public sealed class EpisodeCards : MonoBehaviour
    {
        // --- The look ---
        const int SortingOrder = 20; // over the HUD, under the menus
        const float FadeSeconds = 0.2f;
        // A click meant for the room must not land on a card that has only just come up.
        const float ReadyAfter = 0.35f, ChoiceReadyAfter = 0.7f;
        const float Padding = 16f, Gap = 8f, ButtonHeight = 22f, ButtonWidth = 112f, OptionGap = 8f, OptionPadding = 9f, NameWidth = 46f;
        const float SmallSize = 9f, NoteSize = 9.5f, BodySize = 11f, QuoteSize = 13f, HeadingSize = 17f, TitleSize = 30f;
        static Color Face => Palette.WithAlpha(Palette.Outline, 0.97f);
        static Color Frame => Palette.MidGray;
        static Color Heading => Palette.WarmYellow;
        static Color Quote => Palette.Cream;
        static Color Body => Palette.UiText;
        static Color Dim => Palette.UiTextDim;

        static float WidthOf(EpisodeCardKind kind)
        {
            switch (kind)
            {
                case EpisodeCardKind.Choice: return 590f;
                case EpisodeCardKind.Wrap: return 560f;
                case EpisodeCardKind.Headline: return 460f;
                default: return 400f;
            }
        }

        // The title hides the room, where everyone is just taking their places. Behind the rest it can be seen.
        static float ScrimOf(EpisodeCardKind kind) => kind == EpisodeCardKind.Title ? 1f : IsLow(kind) ? 0.2f : 0.6f;

        // Somebody is speaking, so the card stays below them.
        static bool IsLow(EpisodeCardKind kind) => kind == EpisodeCardKind.Intro || kind == EpisodeCardKind.Exchange;
        const float LowMargin = 14f;

        CanvasGroup _group;
        Image _scrim;
        RectTransform _frame, _panel;
        float _width, _y, _shownAt;
        readonly List<Button> _buttons = new List<Button>();

        /// <summary>The button of an option was pressed, by its place in the card.</summary>
        public event Action<int> Picked;
        public event Action SkipPicked;

        public EpisodeCard Shown { get; private set; }
        public IReadOnlyList<Button> Buttons => _buttons;
        public Button SkipButton { get; private set; }
        public RectTransform Panel => _frame;
        public Canvas Canvas { get; private set; }
        /// <summary>It has been up long enough for a press to be meant for it.</summary>
        public bool Ready => Shown != null && Time.unscaledTime - _shownAt >= (Shown.MustChoose ? ChoiceReadyAfter : ReadyAfter);

        public static EpisodeCards Create(GameObject go)
        {
            var cards = go.AddComponent<EpisodeCards>();
            cards.Canvas = UiKit.MakeCanvas(go, SortingOrder);
            cards._group = go.AddComponent<CanvasGroup>();
            var scrim = UiKit.MakePanel("Scrim", go.transform, Palette.Outline);
            UiKit.Stretch(scrim);
            cards._scrim = scrim.GetComponent<Image>();
            cards._scrim.raycastTarget = true; // a click on a card is not a click on the room
            cards._frame = UiKit.MakePanel("Card", go.transform, Frame);
            cards.Canvas.enabled = false;
            cards._group.blocksRaycasts = false;
            return cards;
        }

        /// <summary>Put a card up, or none. The skip button is there if it has words.</summary>
        public void Show(EpisodeCard card, string skip = "")
        {
            bool wasUp = Shown != null;
            Shown = card;
            Canvas.enabled = card != null;
            _group.blocksRaycasts = card != null;
            if (_panel != null)
            {
                _panel.gameObject.SetActive(false);
                Destroy(_panel.gameObject);
                _panel = null;
            }
            _buttons.Clear();
            SkipButton = null;
            if (card == null)
                return;
            _shownAt = Time.unscaledTime;
            // From card to card only the words change. The title covers the room at once.
            _group.alpha = wasUp || card.Kind == EpisodeCardKind.Title ? 1f : 0f;
            _scrim.color = Palette.WithAlpha(Palette.Outline, ScrimOf(card.Kind));
            _width = WidthOf(card.Kind);
            _y = Padding;
            _panel = UiKit.MakePanel("Body", _frame, Face);
            UiKit.Stretch(_panel, 1f, 1f, 1f, 1f);
            Fill(card, skip);
            var edge = new Vector2(0.5f, IsLow(card.Kind) ? 0f : 0.5f);
            UiKit.Anchor(_frame, edge, edge, edge);
            _frame.anchoredPosition = new Vector2(0f, IsLow(card.Kind) ? LowMargin : 0f);
            _frame.sizeDelta = new Vector2(_width, _y + Padding) + Vector2.one * 2f;
        }

        void Update()
        {
            if (Shown != null && _group.alpha < 1f)
                _group.alpha = Mathf.MoveTowards(_group.alpha, 1f, Time.unscaledDeltaTime / FadeSeconds);
        }

        // --- What goes where ---

        void Fill(EpisodeCard card, string skip)
        {
            if (card.Small != "")
                Put(card.Small, SmallSize, Dim, 2f);
            switch (card.Kind)
            {
                case EpisodeCardKind.Title:
                    Put(card.Heading, TitleSize, Heading, Gap, bold: true);
                    foreach (var line in card.Lines)
                        Put(line.Text, BodySize, Body);
                    break;
                case EpisodeCardKind.Intro:
                    Put(card.Heading, HeadingSize, Heading, bold: true);
                    foreach (var line in card.Lines)
                        Put(line.Text, QuoteSize, Quote);
                    break;
                case EpisodeCardKind.Choice:
                    Put(card.Heading, HeadingSize, Heading, bold: true);
                    foreach (var line in card.Lines)
                        Put(line.Who != null ? $"\"{line.Text}\"" : line.Text, BodySize, line.Who != null ? Quote : Body);
                    _y += Gap;
                    Options(card);
                    return;
                case EpisodeCardKind.Exchange:
                    foreach (var line in card.Lines)
                    {
                        Put(line.Who != null ? line.Who.Personality.Name : card.Heading, SmallSize, line.Who != null ? Heading : Dim, 1f, bold: true);
                        Put(line.Text, QuoteSize, line.Who != null ? Quote : Body, Gap + 2f);
                    }
                    break;
                case EpisodeCardKind.Moment:
                    foreach (var line in card.Lines)
                        Put(line.Text, QuoteSize, Body);
                    break;
                case EpisodeCardKind.Headline:
                    for (int i = 0; i < card.Lines.Count; i++)
                        Put(card.Lines[i].Text, i == 0 ? HeadingSize + 2f : BodySize, i == 0 ? Heading : Body, bold: i == 0);
                    break;
                default:
                    Put(card.Heading, HeadingSize, Heading, bold: true);
                    foreach (var line in card.Lines)
                        Put(line.Text, NoteSize, Body, 4f);
                    _y += 4f;
                    var rule = UiKit.MakePanel("Rule", _panel, Frame);
                    Place(rule, Padding, _y, _width - Padding * 2f, 1f);
                    _y += 1f + Gap;
                    foreach (var line in card.People)
                    {
                        float top = _y;
                        Put(line.Who.Personality.Name, NoteSize, Heading, bold: true);
                        _y = top;
                        // How it moved, and then what they say about it themselves.
                        var parts = line.Text.Split('\n');
                        Put(parts[0] + (parts.Length > 1 ? $"\n<color=#{ColorUtility.ToHtmlStringRGB(Quote)}>\"{parts[1]}\"</color>" : ""), NoteSize, Dim, 5f, left: NameWidth);
                    }
                    break;
            }
            _y += Gap;
            Row(card, skip);
        }

        // Three things to pick from, each with what is likely under its name.
        void Options(EpisodeCard card)
        {
            int count = card.Options.Count;
            float width = (_width - Padding * 2f - OptionGap * (count - 1)) / count, inner = width - OptionPadding * 2f, height = 0f;
            var rects = new List<RectTransform>();
            for (int i = 0; i < count; i++)
            {
                var button = MakeButton("Option " + i, i);
                var rect = (RectTransform)button.transform;
                var label = UiKit.MakeText("Label", rect, card.Options[i].Label, BodySize, Heading, TextAlignmentOptions.TopLeft);
                label.fontStyle = FontStyles.Bold;
                float labelHeight = Fit(label, OptionPadding, OptionPadding, inner);
                var body = UiKit.MakeText("Body", rect, card.Options[i].Body, NoteSize, Body, TextAlignmentOptions.TopLeft);
                float bodyHeight = Fit(body, OptionPadding, OptionPadding + labelHeight + 5f, inner);
                height = Mathf.Max(height, OptionPadding * 2f + labelHeight + 5f + bodyHeight);
                rects.Add(rect);
            }
            for (int i = 0; i < count; i++)
                Place(rects[i], Padding + i * (width + OptionGap), _y, width, height);
            _y += height;
        }

        // The plain buttons, from the right, and the way out of the opening on the left.
        void Row(EpisodeCard card, string skip)
        {
            float right = _width - Padding;
            for (int i = card.Options.Count - 1; i >= 0; i--)
            {
                var button = MakeButton("Option " + i, i);
                Place((RectTransform)button.transform, right - ButtonWidth, _y, ButtonWidth, ButtonHeight);
                Label(button, card.Options[i].Label);
                right -= ButtonWidth + OptionGap;
            }
            if (card.Options.Count > 1)
                _buttons.Reverse();
            if (skip != "")
            {
                SkipButton = MakeButton("Skip", -1);
                Place((RectTransform)SkipButton.transform, Padding, _y, ButtonWidth, ButtonHeight);
                Label(SkipButton, skip);
            }
            _y += ButtonHeight;
        }

        // --- Pieces ---

        void Put(string text, float size, Color color, float after = Gap, bool bold = false, float left = 0f)
        {
            var label = UiKit.MakeText("Text", _panel, text, size, color, TextAlignmentOptions.TopLeft);
            if (bold)
                label.fontStyle = FontStyles.Bold;
            _y += Fit(label, Padding + left, _y, _width - Padding * 2f - left) + after;
        }

        static float Fit(TMP_Text label, float left, float top, float width)
        {
            label.textWrappingMode = TextWrappingModes.Normal;
            label.characterSpacing = 1f;
            label.lineSpacing = 4f;
            float height = Mathf.Ceil(label.GetPreferredValues(label.text, width, 0f).y);
            Place(label.rectTransform, left, top, width, height);
            return height;
        }

        static void Place(RectTransform rect, float left, float top, float width, float height)
        {
            UiKit.Anchor(rect, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            rect.anchoredPosition = new Vector2(left, -top);
            rect.sizeDelta = new Vector2(width, height);
        }

        static void Label(Button button, string text)
        {
            var label = UiKit.MakeText("Label", button.transform, text, SmallSize, Palette.UiText, TextAlignmentOptions.Center);
            label.fontStyle = FontStyles.Bold;
            UiKit.Stretch(label.rectTransform);
        }

        Button MakeButton(string name, int option)
        {
            var rect = UiKit.MakePanel(name, _panel, Palette.DarkGray);
            var image = rect.GetComponent<Image>();
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = button.colors;
            colors.normalColor = colors.selectedColor = Palette.NoTint;
            colors.highlightedColor = Palette.Lightened(Palette.MidGray, 0.35f);
            colors.pressedColor = Palette.LightGray;
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            if (option >= 0)
                _buttons.Add(button);
            button.onClick.AddListener(() =>
            {
                if (!Ready)
                    return;
                if (option >= 0) Picked?.Invoke(option);
                else SkipPicked?.Invoke();
            });
            return button;
        }
    }
}
