using System;
using System.Collections.Generic;
using Aphae.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aphae.Game
{
    /// <summary>
    /// The three screens of cutting an episode: the edit desk, what the two
    /// audiences made of it, and the night. How they look is all in here, in
    /// four pieces that can each be given a picture later: a frame of film
    /// (<see cref="FilmFrame"/>), a place in the cut (<see cref="PlaceBox"/>),
    /// a stamp (<see cref="Stamp"/>) and the night (<see cref="Night"/>).
    /// </summary>
    public sealed partial class EpisodeCards
    {
        // --- The look ---
        const int Columns = 3;
        const float CellGap = 5f, CellPadding = 5f, MostCellHeight = 84f, PlaceHeight = 31f, SwapWidth = 34f, ReadingHeight = 27f, StampSize = 34f, LetterSize = 24f, NightBar = 4f;
        static Color FilmFace => Palette.DarkGray;
        static Color PickedFace => Palette.ShadowCool;
        static Color Warning => Palette.Lightened(Palette.Red, 0.45f);

        static Color TagColor(string tag)
        {
            switch (tag)
            {
                case "secret": return Palette.Lightened(Palette.Blue, 0.2f);
                case "gossip": return Palette.Orange;
                case "row": return Palette.Lightened(Palette.Red, 0.4f);
                case "kind": return Palette.Affection;
                case "laugh": return Palette.WarmYellow;
                default: return Palette.LightGray;
            }
        }

        static Color LetterColor(string letter) => letter == "A" ? Palette.Green : letter == "B" ? Palette.Lightened(Palette.Green, 0.35f) : letter == "C" ? Palette.WarmYellow : letter == "D" ? Palette.Orange : Palette.Red;

        readonly List<Button> _moments = new List<Button>(), _places = new List<Button>(), _swaps = new List<Button>();
        TMP_Text _reading;
        RectTransform _nightFill;

        /// <summary>A moment on the desk was pressed, or one in the cut: its id.</summary>
        public event Action<int> MomentPicked;
        /// <summary>The one in this place and the one after it are to change over.</summary>
        public event Action<int> SwapPicked;

        public IReadOnlyList<Button> Moments => _moments;
        public IReadOnlyList<Button> PlaceButtons => _places;
        public IReadOnlyList<Button> Swaps => _swaps;
        /// <summary>The whole line of the moment the pointer is on, or how it works.</summary>
        public string Reading => _reading != null ? _reading.text : "";

        // --- The edit desk ---

        void Desk(EpisodeCard card)
        {
            Put(card.Heading, HeadingSize, Heading, 2f, bold: true);
            string how = card.Lines[0].Text;
            _reading = UiKit.MakeText("Reading", _panel, how, SmallSize, Body, TextAlignmentOptions.TopLeft);
            Fit(_reading, _left, _y, _width);
            Place(_reading.rectTransform, _left, _y, _width, ReadingHeight);
            _y += ReadingHeight + 2f;
            Tastes(card);

            // What is left for the film after the places and the buttons.
            int rows = (card.Moments.Count + Columns - 1) / Columns;
            float room = _space.y - Margin * 2f - Padding - _y - Gap - PlaceHeight - Gap - ButtonHeight;
            float height = Mathf.Min(MostCellHeight, Mathf.Floor(room / rows) - CellGap), width = (_width - CellGap * (Columns - 1)) / Columns;
            for (int i = 0; i < card.Moments.Count; i++)
                FilmFrame(card, i, how, _left + i % Columns * (width + CellGap), _y + i / Columns * (height + CellGap), width, height);
            _y += rows * (height + CellGap) - CellGap + Gap;

            float place = (_width - (SwapWidth + CellGap * 2f) * (EpisodeCut.Places - 1)) / EpisodeCut.Places;
            for (int i = 0; i < EpisodeCut.Places; i++)
            {
                float x = _left + i * (place + SwapWidth + CellGap * 2f);
                PlaceBox(card, i, x, place);
                if (i + 1 < EpisodeCut.Places)
                    SwapButton(i, x + place + CellGap);
            }
            _y += PlaceHeight + Gap;
            Row(card, "");
            _buttons[0].interactable = InPlace(card, 0) != null && InPlace(card, 1) != null && InPlace(card, 2) != null;
            if (!_buttons[0].interactable)
                _buttons[0].GetComponentInChildren<TMP_Text>().alpha = 0.4f;
        }

        // Who is going to watch, next to each other, and what each of them likes.
        void Tastes(EpisodeCard card)
        {
            float left = _left, width = _width, top = _y, bottom = _y;
            _width = (width - ColumnGap) * 0.5f;
            foreach (var audience in card.Audiences)
            {
                _y = top;
                Put($"{Tint(Heading)}<b>{audience.Name}.</b></color> {audience.Taste}", SmallSize, Dim, 5f);
                bottom = Mathf.Max(bottom, _y);
                _left += _width + ColumnGap;
            }
            _left = left;
            _width = width;
            _y = bottom;
        }

        /// <summary>One moment: its number, what sort it is, when, who, and the line.</summary>
        void FilmFrame(EpisodeCard card, int index, string how, float left, float top, float width, float height)
        {
            var moment = card.Moments[index];
            bool picked = moment.Place >= 0;
            var button = MakeButton("Moment " + (index + 1), () => MomentPicked?.Invoke(moment.Id), picked ? PickedFace : FilmFace);
            _moments.Add(button);
            var rect = (RectTransform)button.transform;
            Place(rect, left, top, width, height);
            Place(UiKit.MakePanel("Edge", rect, picked ? Heading : TagColor(moment.Tag)), 0f, 0f, 2f, height);

            float inner = width - CellPadding * 2f;
            var head = UiKit.MakeText("Head", rect, $"{Tint(Dim)}{index + 1}</color>  {Tint(TagColor(moment.Tag))}{moment.TagWord}</color>  {Tint(Dim)}{moment.Time}</color>" +
                (picked ? $"  {Tint(Heading)}{card.Places[moment.Place].ToUpperInvariant()}</color>" : ""), SmallSize, Body, TextAlignmentOptions.TopLeft);
            head.fontStyle = FontStyles.Bold;
            float y = 3f + Fit(head, CellPadding, 3f, inner);
            var caption = UiKit.MakeText("Caption", rect, moment.Caption, SmallSize, Body, TextAlignmentOptions.TopLeft);
            caption.fontStyle = FontStyles.Bold;
            y += Fit(caption, CellPadding, y, inner) + 1f;
            var line = UiKit.MakeText("Line", rect, "", SmallSize, Quote, TextAlignmentOptions.TopLeft);
            Shorten(line, moment.Line, inner, height - y - 2f);
            Fit(line, CellPadding, y, inner);

            string whole = $"{Tint(Quote)}\"{moment.Line}\"</color>";
            Hover(button, () => _reading.text = whole, () => _reading.text = how);
        }

        /// <summary>The opening, the middle or the ending, and what is in it. Pressing it takes the moment out.</summary>
        void PlaceBox(EpisodeCard card, int place, float left, float width)
        {
            var moment = InPlace(card, place);
            var button = MakeButton("Place " + place, () => { if (moment != null) MomentPicked?.Invoke(moment.Id); }, moment != null ? PickedFace : Palette.Darkened(Palette.DarkGray, 0.35f));
            button.interactable = moment != null;
            _places.Add(button);
            var rect = (RectTransform)button.transform;
            Place(rect, left, _y, width, PlaceHeight);
            var name = UiKit.MakeText("Name", rect, card.Places[place], SmallSize, Heading, TextAlignmentOptions.TopLeft);
            name.fontStyle = FontStyles.Bold;
            float y = 3f + Fit(name, CellPadding, 3f, width - CellPadding * 2f);
            var what = UiKit.MakeText("What", rect, "", SmallSize, moment != null ? Body : Dim, TextAlignmentOptions.TopLeft);
            Shorten(what, moment != null ? moment.Caption : card.Small, width - CellPadding * 2f, PlaceHeight - y, quoted: false);
            Fit(what, CellPadding, y, width - CellPadding * 2f);
        }

        void SwapButton(int place, float left)
        {
            var button = MakeButton("Swap " + place, () => SwapPicked?.Invoke(place), Palette.DarkGray);
            _swaps.Add(button);
            Place((RectTransform)button.transform, left, _y, SwapWidth, PlaceHeight);
            Label(button, $"{Tint(Dim)}{SwapKeys[place]}</color>\nSwap");
        }

        // --- What they thought ---

        void Grades(EpisodeCard card)
        {
            Put(card.Heading, HeadingSize, Heading, 4f, bold: true);
            float left = _left, width = _width, top = _y, bottom = _y;
            // The cut itself, so that nobody has to remember it.
            _width = (width - Gap * (EpisodeCut.Places - 1)) / EpisodeCut.Places;
            for (int i = 0; i < EpisodeCut.Places; i++)
            {
                var moment = InPlace(card, i);
                _left = left + i * (_width + Gap);
                _y = top;
                Put($"{Tint(Dim)}{card.Places[i]}</color>  <b>{moment.Caption}</b>", SmallSize, Body, 0f);
                bottom = Mathf.Max(bottom, _y);
            }
            Place(UiKit.MakePanel("Line", _panel, Frame), left, bottom + 4f, width, 1f);

            top = bottom = bottom + 11f;
            _width = (width - ColumnGap) * 0.5f;
            for (int i = 0; i < card.Audiences.Count; i++)
            {
                var audience = card.Audiences[i];
                float column = left + i * (_width + ColumnGap), full = _width;
                Stamp(audience.Letter, column, top);
                _left = column + StampSize + Gap;
                _width = full - StampSize - Gap;
                _y = top;
                Put(audience.Name, BodySize, Heading, 1f, bold: true);
                Put(audience.Summary, NoteSize, Quote, 5f);
                _y = Mathf.Max(_y, top + StampSize + 5f);
                _left = column;
                _width = full;
                foreach (string comment in audience.Comments)
                    Put(comment, SmallSize, Body, 4f);
                bottom = Mathf.Max(bottom, _y);
            }
            _left = left;
            _width = width;
            Place(UiKit.MakePanel("Rule", _panel, Frame), left + (width - 1f) * 0.5f, top, 1f, bottom - top - 4f);
            _y = bottom + 3f;
            foreach (var line in card.Lines)
                Put(line.Text, SmallSize, Dim, 3f);
            foreach (var warning in card.Warnings)
                Put(warning.Text, SmallSize, Warning, 3f, bold: true);
            _y += 4f;
            Row(card, "");
        }

        /// <summary>The grade, as it is pressed on the cut.</summary>
        void Stamp(string letter, float left, float top)
        {
            var edge = UiKit.MakePanel("Stamp", _panel, LetterColor(letter));
            Place(edge, left, top, StampSize, StampSize);
            var face = UiKit.MakePanel("Face", edge, Face);
            UiKit.Stretch(face, 2f, 2f, 2f, 2f);
            var label = UiKit.MakeText("Letter", edge, letter, LetterSize, LetterColor(letter), TextAlignmentOptions.Center);
            label.fontStyle = FontStyles.Bold;
            UiKit.Stretch(label.rectTransform);
        }

        // --- The night ---

        void Night(EpisodeCard card)
        {
            Put(card.Heading, HeadingSize, Heading, bold: true);
            foreach (var line in card.Lines)
                Put(line.Text, BodySize, Body);
            var bar = UiKit.MakePanel("Night", _panel, Palette.DarkGray);
            Place(bar, _left, _y + 2f, _width, NightBar);
            _nightFill = UiKit.MakePanel("Gone", bar, Heading);
            SetNight(0f);
            _y += 2f + NightBar;
        }

        /// <summary>How much of the night has gone by, 0 to 1.</summary>
        public void SetNight(float gone)
        {
            if (_nightFill == null)
                return;
            UiKit.Anchor(_nightFill, Vector2.zero, new Vector2(Mathf.Clamp01(gone), 1f), new Vector2(0f, 0.5f));
            _nightFill.offsetMin = _nightFill.offsetMax = Vector2.zero;
        }

        void ClearCut()
        {
            _moments.Clear();
            _places.Clear();
            _swaps.Clear();
            _reading = null;
            _nightFill = null;
        }

        // --- Pieces ---

        static CutMoment InPlace(EpisodeCard card, int place)
        {
            foreach (var moment in card.Moments)
                if (moment.Place == place)
                    return moment;
            return null;
        }

        // As much of it as there is room for: whole sentences if that is a fair part of it, else whole words.
        static void Shorten(TMP_Text label, string text, float width, float height, bool quoted = true)
        {
            label.textWrappingMode = TextWrappingModes.Normal;
            label.characterSpacing = 1f;
            label.lineSpacing = 4f;
            bool Fits(string part)
            {
                label.text = quoted ? $"\"{part}\"" : part;
                return Mathf.Ceil(label.GetPreferredValues(label.text, width, 0f).y) <= height;
            }
            if (Fits(text))
                return;
            for (int end = text.Length - 2; end > text.Length * 2 / 5; end--)
                if ((text[end] == '.' || text[end] == '!' || text[end] == '?') && text[end + 1] == ' ' && Fits(text.Substring(0, end + 1)))
                    return;
            for (int end = text.LastIndexOf(' '); end > 0; end = text.LastIndexOf(' ', end - 1))
                if (Fits(text.Substring(0, end).TrimEnd(',', '.', '!', '?', ';') + "..."))
                    return;
        }

        static void Hover(Button button, Action enter, Action exit)
        {
            var trigger = button.gameObject.AddComponent<EventTrigger>();
            void On(EventTriggerType type, Action what)
            {
                var entry = new EventTrigger.Entry { eventID = type };
                entry.callback.AddListener(_ => what());
                trigger.triggers.Add(entry);
            }
            On(EventTriggerType.PointerEnter, enter);
            On(EventTriggerType.PointerExit, exit);
        }
    }
}
