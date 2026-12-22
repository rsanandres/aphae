using System;
using System.Collections.Generic;
using System.Linq;
using Aphae.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Aphae.Game
{
    /// <summary>
    /// The edit desk, the audience verdicts and the night after the cut.
    /// </summary>
    public sealed partial class EpisodeCards
    {
        // --- The look ---
        const int Columns = 3;
        const float CellGap = 5f, CellPadding = 5f, MostCellHeight = 84f, PlaceHeight = 31f, SwapWidth = 34f, ReadingHeight = 27f, StampSize = 40f, LetterSize = 23f, NightBar = 6f;
        static Color FilmFace => Palette.Darkened(Palette.DarkGray, 0.18f);
        static Color PickedFace => Color.Lerp(Palette.Outline, Palette.Teal, 0.55f);
        static Color Warning => Palette.Lightened(Palette.Red, 0.45f);

        // Regions use the top-left coordinates of Tools/EpisodeCut.svg. Only the
        // decoration stretches. The text, buttons and their state tints stay live.
        Texture2D _cutArt, _stills;

        RectTransform Art(string name, RectTransform parent, float x, float y, float w, float h, Color? tint = null)
        {
            if (_cutArt == null)
                _cutArt = Resources.Load<Texture2D>("EpisodeCut");
            var rect = UiKit.MakeRect(name, parent);
            var image = rect.gameObject.AddComponent<RawImage>();
            image.texture = _cutArt;
            image.uvRect = new Rect(x / 640f, 1f - (y + h) / 512f, w / 640f, h / 512f);
            image.color = tint ?? Palette.NoTint;
            image.raycastTarget = false;
            return rect;
        }

        void Bench()
        {
            UiKit.Stretch(Art("Splicing desk", _panel, 0, 0, 620, 320));
            Place(Art("Reels", _panel, 260, 324, 114, 28), _left + _width - 91f, _y - 2f, 91f, 22f);
        }

        void Icon(RectTransform parent, int slot, float x, float y, float size)
        {
            Place(Art("Symbol", parent, slot * 20, 328, 16, 16), x, y, size, size);
        }

        static (int slot, Color ink) Kind(string tag)
        {
            switch (tag)
            {
                case "secret": return (0, Palette.Lightened(Palette.Blue, 0.4f));
                case "gossip": return (1, Palette.Lightened(Palette.Orange, 0.35f));
                case "row": return (2, Palette.Lightened(Palette.Red, 0.5f));
                case "kind": return (3, Palette.Lightened(Palette.Affection, 0.4f));
                case "laugh": return (4, Palette.WarmYellow);
                default: return (5, Palette.Lightened(Palette.Teal, 0.6f));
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
            Bench();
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
            float height = Mathf.Min(MostCellHeight, Mathf.Floor((room + CellGap) / rows) - CellGap), width = (_width - CellGap * (Columns - 1)) / Columns;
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
            if (Screening?.Cut != null)
            {
                var costs = Screening.TrustCosts();
                string names = string.Join(", ", costs.Select(m => CastNames.Of(m.who)));
                var leaks = OwnersAtRisk();
                string risk = leaks == "" ? "" : $"Secret out: {leaks}    ";
                Type(costs.Count == 0 ? "Trust safe" : $"{risk}Trust down: {names}", _left, _y, _width - 246, ButtonHeight,
                    SmallSize, costs.Count == 0 ? Palette.Green : Warning);
            }
            Row(card, "");
            _buttons[0].interactable = InPlace(card, 0) != null && InPlace(card, 1) != null && InPlace(card, 2) != null;
            if (!_buttons[0].interactable)
                _buttons[0].GetComponentInChildren<TMP_Text>().alpha = 0.4f;
        }

        string OwnersAtRisk() => string.Join(", ", Screening.Cut.footage
            .Where(c => Screening.Cut.PlaceOf(c.id) >= 0 && Screening.PrivateClip(c))
            .Select(c => CastNames.Of(c.owner)).Distinct());

        // Who is going to watch, next to each other, and what each of them likes.
        void Tastes(EpisodeCard card)
        {
            float left = _left, width = _width, top = _y, bottom = _y;
            const float badge = 22f;
            _width = (width - ColumnGap) * 0.5f - badge;
            foreach (var audience in card.Audiences)
            {
                _y = top;
                Icon(_panel, audience.Id == "blankets" ? 6 : 7, _left, top + 1f, 17f);
                _left += badge;
                string taste = audience.Taste;
                if (Screening?.Cut != null)
                {
                    bool end = audience.Id == "blankets";
                    string tag = CutScreening.Request(Screening.CutRules, Screening.Cut, audience.Id);
                    bool hit = InPlace(card, end ? 2 : 0)?.Tag == tag;
                    string ask = tag == "" ? "" : (end ? "End on " : "Open on ") + tag.ToUpperInvariant();
                    string hook = end ? "Kindness after trouble" : "Bonus for a SCOOP";
                    taste = $"{Tint(hit ? Palette.Green : Body)}<b>{ask}{(hit ? "  HIT" : "")}</b></color>\n{hook}";
                }
                Put($"{Tint(Heading)}<b>{audience.Name}</b></color>   {taste}", SmallSize, Palette.Lightened(Dim, 0.35f), 5f);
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
            Place(UiKit.MakePanel("Band", rect, Palette.WithAlpha(Palette.Outline, 0.48f)), 0f, 0f, width, 14f);
            UiKit.Stretch(Art("Film", rect, picked ? 200 : 0, 360, 190, 54));
            var kind = Kind(moment.Tag);
            const float inset = 11f;
            Icon(rect, kind.slot, inset, 2.5f, 11f);
            if (moment.Starred)
            {
                Place(UiKit.MakePanel("Star tab", rect, Palette.WarmYellow), width - 18f, -1f, 17f, 16f);
                Place(PencilStar.Draw(rect, 13f), width - 16f, 0.5f, 13f, 13f);
            }
            bool check = picked && width >= 180f && !moment.Starred;
            if (check)
                Icon(rect, 11, width - 15f, 2.5f, 11f);

            float inner = width - inset - CellPadding;
            bool scoop = Screening?.Cut?.Clip(moment.Id) is FootageClip clip && Screening.PrivateClip(clip);
            var metadata = Palette.Lightened(Dim, 0.45f);
            var head = UiKit.MakeText("Head", rect, $"{Tint(metadata)}{index + 1}</color> {Tint(kind.ink)}{moment.TagWord}</color> " +
                (scoop ? $"{Tint(Warning)}SCOOP</color>" : $"{Tint(metadata)}{moment.Time}</color>") +
                (picked ? $" {Tint(Heading)}{card.Places[moment.Place].ToUpperInvariant()}</color>" : ""), SmallSize, Body, TextAlignmentOptions.TopLeft);
            head.fontStyle = FontStyles.Bold;
            float y = 4f + Fit(head, inset + 14f, 3f, inner - 14f - (moment.Starred ? 15f : check ? 12f : 0f));
            float textLeft = inset;
            if (moment.Still > 0)
            {
                int shot = moment.Still - 1;
                float h = Mathf.Min(36, height - y - 4);
                float w = Mathf.Floor(h * 4 / 3);
                if (_stills == null) _stills = Resources.Load<Texture2D>("StationStills");
                var still = UiKit.MakeRect("Station still", rect);
                Place(still, inset, y + 1, w, h);
                var image = still.gameObject.AddComponent<RawImage>();
                image.texture = _stills;
                image.raycastTarget = false;
                image.uvRect = new Rect(shot % 5 * 0.2f, 0.5f - shot / 5 * 0.5f, 0.2f, 0.5f);
                textLeft += w + 5;
                inner -= w + 5;
            }
            var caption = UiKit.MakeText("Caption", rect, moment.Caption, SmallSize, Body, TextAlignmentOptions.TopLeft);
            caption.fontStyle = FontStyles.Bold;
            y += Fit(caption, textLeft, y, inner) + 1f;
            var line = UiKit.MakeText("Line", rect, "", SmallSize, Quote, TextAlignmentOptions.TopLeft);
            Shorten(line, moment.Line, inner, height - y - 2f, quoted: moment.Still == 0);
            Fit(line, textLeft, y, inner);

            string whole = moment.Still > 0 ? moment.Line : $"{Tint(Quote)}\"{moment.Line}\"</color>";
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
            UiKit.Stretch(Art("Splice", rect, 400, moment == null ? 360 : 400, 160, 31));
            Icon(rect, 8 + place, CellPadding, 3f, 11f);
            var name = UiKit.MakeText("Name", rect, card.Places[place], SmallSize, Heading, TextAlignmentOptions.TopLeft);
            name.fontStyle = FontStyles.Bold;
            float y = 3f + Fit(name, CellPadding + 14f, 3f, width - CellPadding * 2f - 14f);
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
            Bench();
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
                Icon(_panel, audience.Id == "blankets" ? 6 : 7, _left, _y, 13f);
                _left += 16f;
                _width -= 16f;
                Put(audience.Name, BodySize, Heading, 1f, bold: true);
                _left -= 16f;
                _width += 16f;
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
                Put(line.Text, SmallSize, Palette.Lightened(Dim, 0.35f), 3f);
            foreach (var warning in card.Warnings)
                Put(warning.Text, SmallSize, Warning, 3f, bold: true);
            _y += 4f;
            Row(card, "");
        }

        /// <summary>The grade, as it is pressed on the cut.</summary>
        void Stamp(string letter, float left, float top)
        {
            var edge = Art("Stamp", _panel, 580, 360, 36, 36, LetterColor(letter));
            Place(edge, left, top, StampSize, StampSize);
            var label = UiKit.MakeText("Letter", edge, letter, LetterSize, LetterColor(letter), TextAlignmentOptions.Center);
            label.fontStyle = FontStyles.Bold;
            UiKit.Stretch(label.rectTransform);
        }

        // --- The night ---

        void Night(EpisodeCard card)
        {
            Place(Art("Off air", _panel, 0, 436, 268, 74), _left, _y, _width, 74f);
            _y += 74f + Gap;
            Put(card.Heading, HeadingSize, Heading, bold: true);
            foreach (var line in card.Lines)
                Put(line.Text, BodySize, Body);
            var bar = UiKit.MakePanel("Night", _panel, Palette.DarkGray);
            Place(bar, _left, _y + 2f, _width, NightBar);
            _nightFill = UiKit.MakePanel("Gone", bar, Heading);
            UiKit.Stretch(Art("Leader", bar, 290, 446, 268, 6));
            SetNight(0f);
            _y += 2f + NightBar;
        }

        /// <summary>How much of the night has gone by, 0 to 1.</summary>
        public void SetNight(float gone)
        {
            for (int i = 0; i < _tracks.Count; i++)
                _tracks[i].alpha = Mathf.SmoothStep(0, 1, Mathf.Clamp01(gone * 4 - i + .35f) * 2);
            if (_nightFill == null)
                return;
            UiKit.Anchor(_nightFill, Vector2.zero, new Vector2(Mathf.Clamp01(gone), 1f), new Vector2(0f, 0.5f));
            _nightFill.offsetMin = _nightFill.offsetMax = Vector2.zero;
        }

        void ClearCut()
        {
            _tracks.Clear();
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
