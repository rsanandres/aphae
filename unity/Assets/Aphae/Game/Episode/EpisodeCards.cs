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
    /// filled from the top down, in the 640x360 space of the HUD. A narrower
    /// window makes that space narrower and higher, and the card follows it.
    /// The edit desk and what comes after it are in EpisodeCutCards.cs.
    /// </summary>
    public sealed partial class EpisodeCards : MonoBehaviour
    {
        // --- The look ---
        const int SortingOrder = 20; // over the HUD, under the menus
        const float FadeSeconds = 0.2f;
        // A click meant for the room must not land on a card that has only just come up.
        const float ReadyAfter = 0.35f, ChoiceReadyAfter = 0.7f;
        const float Padding = 16f, Gap = 8f, ButtonHeight = 22f, ButtonWidth = 112f, OptionGap = 8f, OptionPadding = 9f, NameWidth = 40f, ColumnGap = 24f;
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
                case EpisodeCardKind.Wrap:
                case EpisodeCardKind.Cut:
                case EpisodeCardKind.Grades: return 620f;
                case EpisodeCardKind.Night:
                case EpisodeCardKind.LastTime:
                case EpisodeCardKind.Week:
                case EpisodeCardKind.Verdict: return 532f;
                case EpisodeCardKind.Headline: return 460f;
                default: return 400f;
            }
        }

        // The title hides the room, where everyone is just taking their places, and the night a room in a great hurry. Behind the rest it can be seen.
        static float ScrimOf(EpisodeCardKind kind) => kind == EpisodeCardKind.Title || kind == EpisodeCardKind.Night ? 1f : IsLow(kind) ? 0.2f : 0.6f;

        // Somebody is speaking, so the card stays below them.
        static bool IsLow(EpisodeCardKind kind) => kind == EpisodeCardKind.Intro || kind == EpisodeCardKind.Exchange;
        const float LowMargin = 14f;
        // What a card leaves free at the sides, and a low one more, for the Producer button in the corner.
        const float Margin = 8f, LowSideMargin = 92f;

        CanvasGroup _group;
        Image _scrim;
        RectTransform _frame, _panel;
        float _left, _width, _y, _shownAt;
        Vector2 _space;
        string _skip = "";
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

        string _venue;

        /// <summary>Put a card up, or none. The skip button is there if it has words.</summary>
        public void Show(EpisodeCard card, string skip = "", string venue = null)
        {
            bool wasUp = Shown != null;
            bool sameDesk = card?.Kind == EpisodeCardKind.Cut && Shown?.Kind == EpisodeCardKind.Cut;
            Shown = card;
            _skip = skip;
            _venue = venue;
            Canvas.enabled = card != null;
            _group.blocksRaycasts = card != null;
            if (card == null)
            {
                Clear();
                return;
            }
            if (!sameDesk) // a moment goes in or out, and the next press is as good as the last
                _shownAt = Time.unscaledTime;
            // From card to card only the words change. The title covers the room at once.
            _group.alpha = wasUp || ScrimOf(card.Kind) == 1f ? 1f : 0f;
            _scrim.color = Palette.WithAlpha(Palette.Outline, ScrimOf(card.Kind));
            LayOut();
        }

        Vector2 Space => ((RectTransform)Canvas.transform).rect.size;

        void Clear()
        {
            if (_panel != null)
            {
                _panel.gameObject.SetActive(false);
                Destroy(_panel.gameObject);
                _panel = null;
            }
            _buttons.Clear();
            SkipButton = null;
            ClearCut();
        }

        void LayOut()
        {
            Clear();
            _space = Space;
            bool low = IsLow(Shown.Kind);
            float width = Mathf.Min(WidthOf(Shown.Kind), _space.x - (low ? LowSideMargin : Margin) * 2f);
            _left = Padding;
            _width = width - Padding * 2f;
            _y = Padding;
            _panel = UiKit.MakePanel("Body", _frame, Face);
            UiKit.Stretch(_panel, 1f, 1f, 1f, 1f);
            Fill(Shown, _skip);
            var edge = new Vector2(0.5f, low ? 0f : 0.5f);
            UiKit.Anchor(_frame, edge, edge, edge);
            _frame.anchoredPosition = new Vector2(0f, low ? LowMargin : 0f);
            _frame.sizeDelta = new Vector2(width, _y + Padding);
            // Every card fits at 16:9 and 4:3 as it is. In a stranger window it shrinks before its buttons leave the screen.
            float room = _space.y - (low ? LowMargin : Margin) * 2f;
            _frame.localScale = Vector3.one * Mathf.Min(1f, room / _frame.sizeDelta.y);
        }

        void Update()
        {
            if (Shown != null && Space != _space)
                LayOut(); // the window changed shape
            if (Shown != null && _group.alpha < 1f)
                _group.alpha = Mathf.MoveTowards(_group.alpha, 1f, Time.unscaledDeltaTime / FadeSeconds);
        }

        // --- What goes where ---

        void Opening(string title)
        {
            string place = EpisodeCallSheet.NameOf(_venue);
            if (place == "")
            {
                Put(title, TitleSize, Heading, Gap, bold: true);
                return;
            }
            float top = _y, width = _width;
            Place(UiKit.MakePanel("Print", _panel, Palette.Cream), _left + width - 120, top, 120, 69);
            Place(EpisodeCallSheet.Photo(_panel, _venue), _left + width - 118, top + 2, 116, 65);
            _width -= 132;
            Put("DAY 1 OF 3    /    " + place.ToUpperInvariant(), SmallSize, Quote, 5, bold: true);
            Put(title, 21, Heading, 4, bold: true);
            Put("08:00     CALL        22:00     ON AIR", NoteSize, Body, 0, bold: true);
            _width = width;
            _y = Mathf.Max(_y, top + 69) + Gap;
            Place(UiKit.MakePanel("Rule", _panel, Frame), _left, _y, _width, 1);
            _y += Gap;
        }

        void Fill(EpisodeCard card, string skip)
        {
            if (card.Small != "" && card.Kind != EpisodeCardKind.Cut)
                Put(card.Small, SmallSize, Dim, 2f);
            switch (card.Kind)
            {
                case EpisodeCardKind.Title:
                    Opening(card.Heading);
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
                        Put(line.Who != null ? CastNames.Of(line.Who) : card.Heading, SmallSize, line.Who != null ? Heading : Dim, 1f, bold: true);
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
                case EpisodeCardKind.Cut:
                    Desk(card);
                    return;
                case EpisodeCardKind.Grades:
                    Grades(card);
                    return;
                case EpisodeCardKind.LastTime:
                case EpisodeCardKind.Week:
                case EpisodeCardKind.Verdict:
                    ScreeningCard(card.Kind);
                    return;
                case EpisodeCardKind.Night:
                    if (Screening?.Cut?.grades.Count == 2) ScreeningCard(card.Kind);
                    else Night(card);
                    return;
                default:
                    Put(card.Heading, HeadingSize, Heading, bold: true);
                    Wrap(card);
                    break;
            }
            _y += Gap;
            Row(card, skip);
        }

        // What happened on the left, and on the right what each of them makes of the producer now.
        void Wrap(EpisodeCard card)
        {
            float left = _left, width = _width, top = _y, half = (width - ColumnGap) * 0.5f;
            _width = half;
            foreach (var line in card.Lines)
                Put(line.Text, NoteSize, Body, 5f);
            float bottom = _y;
            _y = top;
            foreach (var line in card.People)
            {
                _left = left + half + ColumnGap;
                _width = NameWidth;
                float from = _y;
                Put(CastNames.Of(line.Who), NoteSize, Heading, bold: true);
                _left += NameWidth;
                _width = half - NameWidth;
                _y = from;
                // How it moved, and then what they say about it themselves.
                var parts = line.Text.Split('\n');
                Put(parts[0] + (parts.Length > 1 ? $"\n{Tint(Quote)}\"{parts[1]}\"</color>" : ""), NoteSize, Dim, 5f);
            }
            _y = Mathf.Max(bottom, _y);
            _left = left;
            _width = width;
            Place(UiKit.MakePanel("Rule", _panel, Frame), left + half + ColumnGap * 0.5f, top, 1f, _y - top - 5f);
        }

        // Three things to pick from, each with what is likely under its name.
        void Options(EpisodeCard card)
        {
            int count = card.Options.Count;
            float width = (_width - OptionGap * (count - 1)) / count, inner = width - OptionPadding * 2f, height = 0f;
            var rects = new List<RectTransform>();
            for (int i = 0; i < count; i++)
            {
                var button = MakeButton("Option " + i, i);
                var rect = (RectTransform)button.transform;
                var label = UiKit.MakeText("Label", rect, WithKey(KeyOf(card, i), card.Options[i].Label), BodySize, Heading, TextAlignmentOptions.TopLeft);
                label.fontStyle = FontStyles.Bold;
                float labelHeight = Fit(label, OptionPadding, OptionPadding, inner);
                var body = UiKit.MakeText("Body", rect, card.Options[i].Body, NoteSize, Body, TextAlignmentOptions.TopLeft);
                float bodyHeight = Fit(body, OptionPadding, OptionPadding + labelHeight + 5f, inner);
                height = Mathf.Max(height, OptionPadding * 2f + labelHeight + 5f + bodyHeight);
                rects.Add(rect);
            }
            for (int i = 0; i < count; i++)
                Place(rects[i], _left + i * (width + OptionGap), _y, width, height);
            _y += height;
        }

        // The plain buttons, from the right, and the way out of the opening on the left.
        void Row(EpisodeCard card, string skip)
        {
            float right = _left + _width;
            // A pre-week save can open directly on grades with its original three options.
            bool grades = card.Kind == EpisodeCardKind.Grades;
            if (grades)
            {
                var air = MakeButton("Broadcast", 3, Palette.Teal);
                Label(air, Screening?.Week.Count == 2 ? "N    Final verdict" : "N    Next day");
                Place((RectTransform)air.transform, right - ButtonWidth, _y, ButtonWidth, ButtonHeight);
                right -= ButtonWidth + OptionGap;
            }
            for (int i = card.Options.Count - 1; i >= 0; i--)
            {
                bool first = i == 0 && KeyOf(card, i) == NextKey && card.Options.Count > 1;
                var button = MakeButton("Option " + i, i, first ? Palette.Teal : Palette.DarkGray); // the one that Enter presses
                string text = grades && i == 2 ? "Free play" : card.Options[i].Label;
                // An old desk save still has the original preview button label.
                if (card.Kind == EpisodeCardKind.Cut && i == 0) text = "Air cut";
                float width = Mathf.Max(ButtonWidth, Label(button, WithKey(KeyOf(card, i), text)) + OptionPadding * 2f);
                Place((RectTransform)button.transform, right - width, _y, width, ButtonHeight);
                right -= width + OptionGap;
            }
            if (card.Options.Count > 1)
                _buttons.Reverse();
            if (skip != "")
            {
                SkipButton = MakeButton("Skip", -1);
                Place((RectTransform)SkipButton.transform, _left, _y, ButtonWidth, ButtonHeight);
                Label(SkipButton, WithKey(SkipKey, skip));
            }
            _y += ButtonHeight;
        }

        // --- Keys ---

        // Not a key the game behind the cards uses for anything: O, G, WASD and the numbers are all taken there.
        const string SkipKey = "X", AgainKey = "P", WatchKey = "K", NextKey = "ENTER", ChangeKey = "C", BackKey = "B";
        static readonly string[] SwapKeys = { "N", "M" };

        static string KeyOf(EpisodeCard card, int option)
        {
            switch (card.Kind)
            {
                case EpisodeCardKind.Choice: return (option + 1).ToString();
                case EpisodeCardKind.Wrap: return option == 0 ? NextKey : option == 1 ? AgainKey : WatchKey;
                case EpisodeCardKind.Cut: return option == 0 ? NextKey : BackKey;
                case EpisodeCardKind.Grades: return option == 0 ? ChangeKey : option == 1 ? AgainKey : WatchKey;
                default: return NextKey;
            }
        }

        static string WithKey(string key, string label) => $"{Tint(Dim)}{key}</color>  {label}";
        static string Tint(Color color) => $"<color=#{ColorUtility.ToHtmlStringRGB(color)}>";

        // --- Pieces ---

        void Put(string text, float size, Color color, float after = Gap, bool bold = false)
        {
            var label = UiKit.MakeText("Text", _panel, text, size, color, TextAlignmentOptions.TopLeft);
            if (bold)
                label.fontStyle = FontStyles.Bold;
            _y += Fit(label, _left, _y, _width) + after;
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

        static float Label(Button button, string text)
        {
            var label = UiKit.MakeText("Label", button.transform, text, SmallSize, Palette.UiText, TextAlignmentOptions.Center);
            label.fontStyle = FontStyles.Bold;
            UiKit.Stretch(label.rectTransform);
            return label.GetPreferredValues(text, 1000f, ButtonHeight).x;
        }

        Button MakeButton(string name, int option, Color? face = null)
        {
            var button = MakeButton(name, () =>
            {
                if (option >= 0) Picked?.Invoke(option);
                else SkipPicked?.Invoke();
            }, face ?? Palette.DarkGray);
            if (option >= 0)
                _buttons.Add(button);
            return button;
        }

        Button MakeButton(string name, Action press, Color face)
        {
            var rect = UiKit.MakePanel(name, _panel, face);
            var image = rect.GetComponent<Image>();
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = button.colors;
            colors.normalColor = colors.selectedColor = Palette.NoTint;
            colors.highlightedColor = Palette.Lightened(Palette.MidGray, 0.35f);
            colors.pressedColor = Palette.LightGray;
            colors.disabledColor = Palette.WithAlpha(Palette.NoTint, 0.5f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            button.onClick.AddListener(() =>
            {
                if (Ready)
                    press();
            });
            return button;
        }
    }
}
