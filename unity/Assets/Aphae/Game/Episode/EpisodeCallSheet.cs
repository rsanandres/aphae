using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Aphae.Game
{
    /// <summary>Choose where to shoot. No simulation changes until Play the episode.</summary>
    sealed class EpisodeCallSheet
    {
        internal static readonly string[] Sets = { "studio", "velvet", "arcade", "pool", "story_room" };
        static readonly string[] Names = { "Studio", "Velvet", "Arcade", "Pool", "Story room" };
        readonly Image[] _frames = new Image[Sets.Length];
        readonly TMP_Text[] _labels = new TMP_Text[Sets.Length];
        readonly GameRoot _root;
        int _selected;

        public string Selected => Sets[_selected];

        public EpisodeCallSheet(GameRoot root, RectTransform title, float bottom, float lift)
        {
            _root = root;
            var sheet = UiKit.MakePanel("Call sheet", title, Palette.Outline);
            var anchor = new Vector2(0.5f, bottom);
            UiKit.Anchor(sheet, anchor, anchor, new Vector2(0.5f, 0));
            sheet.anchoredPosition = new Vector2(0, lift);
            sheet.sizeDelta = new Vector2(476, 88);
            var heading = UiKit.MakeText("Heading", sheet, "EPISODE CALL SHEET", 10, Palette.WarmYellow, TextAlignmentOptions.MidlineLeft);
            heading.fontStyle = FontStyles.Bold;
            heading.characterSpacing = 8;
            At(heading.rectTransform, 9, 2, 170, 16);
            At(UiKit.MakePanel("Rule", sheet, Palette.MidGray), 157, 10, 188, 1);
            var hint = UiKit.MakeText("Keys", sheet, "Choose a place   1 - 5", 9.5f, Palette.Cream, TextAlignmentOptions.MidlineRight);
            At(hint.rectTransform, 348, 2, 120, 16);

            for (int i = 0; i < Sets.Length; i++)
            {
                int slot = i;
                var frame = UiKit.MakePanel(Sets[i], sheet, Palette.DarkGray);
                At(frame, 8 + i * 93, 20, 88, 61);
                _frames[i] = frame.GetComponent<Image>();
                _frames[i].raycastTarget = true;
                var button = frame.gameObject.AddComponent<Button>();
                button.targetGraphic = _frames[i];
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.onClick.AddListener(() => Select(slot));
                At(Photo(frame, Sets[i]), 2, 2, 84, 43);
                _labels[i] = UiKit.MakeText("Place", frame, $"{i + 1}   {Names[i]}", 10, Palette.White, TextAlignmentOptions.Center);
                _labels[i].fontStyle = FontStyles.Bold;
                At(_labels[i].rectTransform, 0, 45, 88, 15);
            }
            Highlight();
        }

        public static string NameOf(string set)
        {
            int index = System.Array.IndexOf(Sets, set);
            return index >= 0 ? Names[index] : "";
        }

        public static RectTransform Photo(RectTransform parent, string set)
        {
            var rect = UiKit.MakeRect("Location", parent);
            var image = rect.gameObject.AddComponent<RawImage>();
            image.texture = Resources.Load<Texture2D>("Venues/" + set);
            image.raycastTarget = false;
            return rect;
        }

        static void At(RectTransform rect, float x, float y, float w, float h)
        {
            UiKit.Anchor(rect, Vector2.up, Vector2.up, Vector2.up);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(w, h);
        }

        void Highlight()
        {
            for (int i = 0; i < Sets.Length; i++)
            {
                _frames[i].color = i == _selected ? Palette.WarmYellow : Palette.DarkGray;
                _labels[i].color = i == _selected ? Palette.Outline : Palette.White;
            }
        }

        void Select(int slot)
        {
            EventSystem.current?.SetSelectedGameObject(null);
            if (_selected == slot) return;
            _selected = slot;
            Highlight();
            _root.Audio?.PlayClick();
        }

        public void Keys(Keyboard keys)
        {
            for (int i = 0; i < Sets.Length; i++)
                if (keys[Key.Digit1 + i].wasPressedThisFrame || keys[Key.Numpad1 + i].wasPressedThisFrame)
                    Select(i);
            if (keys.leftArrowKey.wasPressedThisFrame) Select((_selected + Sets.Length - 1) % Sets.Length);
            if (keys.rightArrowKey.wasPressedThisFrame) Select((_selected + 1) % Sets.Length);
        }
    }
}
