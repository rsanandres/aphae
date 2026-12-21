using System;
using System.Collections.Generic;
using Aphae.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using static Aphae.Core.WitnessBoard;
using Object = UnityEngine.Object;

namespace Aphae.Game
{
    /// <summary>One pause-menu snapshot. Only the highlighted thread and note change.</summary>
    sealed class WitnessBoardView
    {
        readonly RectTransform _screen, _threads;
        readonly WitnessBoard _board;
        readonly string[] _people;
        readonly Dictionary<string, Vector2> _positions = new Dictionary<string, Vector2>();
        readonly Dictionary<string, Image> _frames = new Dictionary<string, Image>();
        readonly TMP_Text _pair, _time, _quote, _count, _type;
        readonly RawImage _badge;
        int _index = -1;

        static readonly Vector2[] Seats = {
            new Vector2(166, 49), new Vector2(282, 105), new Vector2(232, 220),
            new Vector2(100, 220), new Vector2(50, 105)
        };
        static readonly Color[] Backdrops = { Palette.Teal, Palette.WoodLight, Palette.Cushion,
            Palette.Lightened(Palette.Teal, .4f), Palette.Purple };
        static readonly Color Paper = Palette.Lightened(Palette.Cream, .7f);

        public WitnessBoardView(Transform parent, WitnessBoard board, string[] people, Action close)
        {
            _board = board;
            _people = people;
            _screen = UiKit.MakePanel("Witness board", parent, Palette.Outline);
            _screen.GetComponent<Image>().raycastTarget = true;
            UiKit.Stretch(_screen);
            var page = UiKit.MakeRect("Case", _screen);
            page.anchorMin = page.anchorMax = page.pivot = Vector2.one * .5f;
            page.sizeDelta = new Vector2(536, 344);

            Label(page, "WITNESS BOARD", 3, 0, 184, 30, 15, Palette.WarmYellow, true);
            Label(page, "Pick a photo or press 1 to " + people.Length, 196, 0, 235, 30, 10, Palette.White);
            ButtonAt(page, "Esc   Back", 458, 3, 76, 24, close);

            Box(page, "Oak", Palette.WoodMid, 0, 34, 536, 310);
            Box(page, "Lip", Palette.WoodDark, 3, 37, 530, 304);
            var cork = Art(page, "Cork", 6, 40, 524, 298);
            cork.uvRect = new Rect(0, 0, 2.05f, 1.16f);
            var field = cork.rectTransform;
            _threads = Place(UiKit.MakeRect("Threads", field), 0, 0, 332, 264);
            for (int i = 0; i < people.Length; i++)
                Photo(field, i, people.Length == 3 ? Seats[i == 0 ? 0 : i + 1] : Seats[i]);

            var legend = Box(field, "Key", Palette.Outline, 7, 268, 320, 24);
            int slot = 0;
            foreach (Tie tie in Enum.GetValues(typeof(Tie)))
            {
                Art(legend, tie.ToString(), slot + 5, 4, 16, 16);
                Label(legend, tie.ToString(), slot + 25, 0, 52, 24, 9.5f, Palette.White, true);
                slot += 80;
            }

            Box(field, "Shadow", Palette.Shadow, 337, 16, 178, 278);
            var note = Box(field, "Notes", Paper, 334, 12, 178, 278);
            Art(note, "Pin", 81, -8, 16, 16);
            _badge = Art(note, "Told", 10, 14, 20, 20);
            _type = Label(note, "", 36, 12, 135, 24, 11, Palette.Teal, true);
            _pair = Label(note, "", 10, 38, 158, 24, 13, Palette.Outline, true);
            _time = Label(note, "", 10, 62, 158, 18, 9, Palette.DarkGray);
            Box(note, "Rule", Palette.Cream, 10, 84, 158, 1);
            _quote = Label(note, "", 10, 93, 158, 109, 10.5f, Palette.Outline);
            _quote.richText = false;
            _quote.textWrappingMode = TextWrappingModes.Normal;
            _quote.alignment = TextAlignmentOptions.TopLeft;
            _quote.enableAutoSizing = true;
            _quote.fontSizeMin = 9;
            _quote.fontSizeMax = 10.5f;
            _quote.overflowMode = TextOverflowModes.Ellipsis;
            _count = Label(note, "", 9, 201, 160, 18, 9, Palette.DarkGray, true);
            _count.alignment = TextAlignmentOptions.Center;
            if (board.Links.Count > 0)
            {
                ButtonAt(note, "<  Prev", 10, 222, 76, 24, () => Step(-1));
                ButtonAt(note, "Next  >", 92, 222, 76, 24, () => Step(1));
            }
            var totals = Label(note, "Public reveals   " + board.Revelations, 8, 251, 162, 19, 9, Palette.DarkGray);
            totals.alignment = TextAlignmentOptions.Center;
            Select(board.Links.Count > 0 ? 0 : -1);
        }

        public void Close()
        {
            _screen.gameObject.SetActive(false);
            Object.Destroy(_screen.gameObject);
        }

        public void Keys(Keyboard keys)
        {
            if (keys.leftArrowKey.wasPressedThisFrame) Step(-1);
            if (keys.rightArrowKey.wasPressedThisFrame) Step(1);
            for (int i = 0; i < _people.Length; i++)
                if (keys[Key.Digit1 + i].wasPressedThisFrame)
                    Pick(_people[i]);
        }

        void Photo(Transform parent, int i, Vector2 point)
        {
            string id = _people[i], name = CastNames.Of(id);
            _positions[id] = point;
            var card = Place(UiKit.MakeRect(name, parent), point.x - 34, point.y - 39, 68, 78);
            card.localEulerAngles = Vector3.forward * (i % 2 == 0 ? 4 : -4);
            Box(card, "Shadow", Palette.WithAlpha(Palette.Outline, .38f), 2, 3, 68, 78);
            var frame = Box(card, "Print", Paper, 0, 0, 68, 78);
            _frames[id] = frame.GetComponent<Image>();
            Click(frame, () => Pick(id));
            Box(frame, "Backdrop", Backdrops[i], 4, 4, 60, 56);
            Art(frame, name, 6, 4, 56, 56);
            Label(frame, $"{i + 1}   {name}", 0, 60, 68, 18, 10, Palette.Outline, true).alignment = TextAlignmentOptions.Center;
            Art(frame, "Pin", 27, -6, 14, 14);
        }

        void Pick(string id)
        {
            var links = _board.Links;
            for (int i = 1; i <= links.Count; i++)
            {
                int next = (_index + i) % links.Count;
                var beat = links[next].Moment;
                if (beat.Who == id || beat.Other == id)
                {
                    Select(next);
                    return;
                }
            }
            Select(-1, id);
        }

        void Step(int by)
        {
            int n = _board.Links.Count;
            if (n > 0)
                Select(_index < 0 ? (by > 0 ? 0 : n - 1) : (_index + n + by) % n);
        }

        void Select(int index, string alone = null)
        {
            _index = index;
            var links = _board.Links;
            var selected = index >= 0 ? links[index] : null;
            var beat = selected?.Moment;
            foreach (var pair in _frames)
                pair.Value.color = pair.Key == alone || pair.Key == beat?.Who || pair.Key == beat?.Other
                    ? Palette.WarmYellow : Paper;

            // A single cord per pair. Bring the chosen direction and symbol
            // to the front even if several kinds of evidence share its pins.
            foreach (Transform old in _threads)
            {
                old.gameObject.SetActive(false);
                Object.Destroy(old.gameObject);
            }
            var drawn = new HashSet<(string, string)>();
            if (beat != null) drawn.Add((beat.Who, beat.Other));
            for (int i = 0; i < links.Count; i++)
            {
                var b = links[i].Moment;
                if (!drawn.Contains((b.Other, b.Who)) && drawn.Add((b.Who, b.Other)))
                    StringBetween(i, false);
            }
            _badge.enabled = beat != null;
            _count.text = beat == null ? "" : $"Thread  {index + 1}  /  {links.Count}";
            if (beat == null)
            {
                _type.text = "FIELD NOTES";
                _pair.text = alone == null ? "No threads yet" : CastNames.Of(alone);
                _time.text = "Nothing witnessed yet";
                _quote.text = "Threads come from moments you saw or heard in the episode. Private whispers stay private.";
                return;
            }
            StringBetween(index, true);
            _badge.texture = Resources.Load<Texture2D>("Board/" + selected.Style);
            _type.text = beat.Kind == "rumour_pass" ? "RUMOUR" : selected.Style.ToString().ToUpperInvariant();
            string from = CastNames.Of(beat.Who), to = CastNames.Of(beat.Other);
            _pair.text = selected.Style == Tie.Told ? $"{from} told {to}" :
                selected.Style == Tie.Crush ? $"{from} likes {to}" : $"{from} & {to}";
            _time.text = $"Day {(int)(beat.Minutes / 1440) + 1}   {EpisodeData.Time(beat.Minutes)}   /   {Source(beat.Kind)}";
            _quote.text = selected.Style == Tie.Told ? selected.Evidence : $"{from} said\n“{selected.Evidence}”";
        }

        static string Source(string kind)
        {
            switch (kind)
            {
                case "rumour_pass": return "Wrap";
                case "row": return "Row";
                case "kind": return "Kind words";
                case "side_kind": return "On air";
                default: return "Room note";
            }
        }

        void StringBetween(int i, bool focus)
        {
            var link = _board.Links[i];
            Vector2 a = _positions[link.Moment.Who], b = _positions[link.Moment.Other];
            Vector2 mid = (a + b) * .5f, delta = b - a;
            float length = delta.magnitude, angle = Mathf.Atan2(-delta.y, delta.x) * Mathf.Rad2Deg;
            float width = focus ? 10 : 6;
            var line = Art(_threads, link.Style + "Thread", mid.x - length / 2, mid.y - width / 2, length, width);
            line.uvRect = new Rect(0, 0, length / (width * 2), 1);
            line.rectTransform.localEulerAngles = Vector3.forward * angle;
            float size = focus ? 24 : 17;
            var mark = Art(_threads, link.Style.ToString(), mid.x - size / 2, mid.y - size / 2, size, size);
            if (link.Style == Tie.Told)
                mark.rectTransform.localEulerAngles = Vector3.forward * angle;
            Click(mark.rectTransform, () => Select(i));
        }

        static RectTransform Place(RectTransform rect, float x, float y, float w, float h)
        {
            UiKit.Anchor(rect, Vector2.up, Vector2.up, Vector2.one * .5f);
            rect.sizeDelta = new Vector2(w, h);
            rect.anchoredPosition = new Vector2(x + w / 2, -y - h / 2);
            return rect;
        }

        static RectTransform Box(Transform parent, string name, Color ink, float x, float y, float w, float h) =>
            Place(UiKit.MakePanel(name, parent, ink), x, y, w, h);

        static RawImage Art(Transform parent, string name, float x, float y, float w, float h)
        {
            var image = Place(UiKit.MakeRect(name, parent), x, y, w, h).gameObject.AddComponent<RawImage>();
            image.texture = Resources.Load<Texture2D>("Board/" + name);
            image.raycastTarget = false;
            return image;
        }

        static TMP_Text Label(Transform parent, string value, float x, float y, float w, float h,
            float size, Color ink, bool bold = false)
        {
            var text = UiKit.MakeText("Text", parent, value, size, ink, TextAlignmentOptions.MidlineLeft);
            if (bold) text.fontStyle = FontStyles.Bold;
            Place(text.rectTransform, x, y, w, h);
            return text;
        }

        static void Click(RectTransform target, Action action)
        {
            var button = target.gameObject.AddComponent<Button>();
            button.targetGraphic = target.GetComponent<Graphic>();
            button.targetGraphic.raycastTarget = true;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => action());
        }

        static void ButtonAt(Transform parent, string text, float x, float y, float w, float h, Action action)
        {
            var rect = Box(parent, text, Palette.DarkGray, x, y, w, h);
            Label(rect, text, 0, 0, w, h, 10, Palette.White, true).alignment = TextAlignmentOptions.Center;
            Click(rect, action);
        }
    }
}
