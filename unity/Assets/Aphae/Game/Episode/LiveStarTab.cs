using Aphae.Core;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Aphae.Game
{
    /// <summary>One strip of film at the foot of the room. Only the buttons act on a click.</summary>
    sealed class LiveStarTab
    {
        public const string PanelName = "Live exchange";
        readonly GameRoot _root;
        readonly RectTransform _tab;
        readonly TMP_Text _headline, _line, _action;
        readonly Button _star, _yes, _no;
        WitnessBeat _shown, _marked;
        bool _prompt;

        public bool Asking => _prompt;

        public LiveStarTab(GameRoot root)
        {
            _root = root;
            _tab = UiKit.MakePanel(PanelName, root.Hud.transform, Palette.Outline);
            _tab.GetComponent<Image>().raycastTarget = true; // keep the whole strip off the room behind it
            Place(_tab, 6, 6, 305, 40);
            Place(UiKit.MakePanel("Film edge", _tab, Palette.WarmYellow), 0, 0, 8, 40);
            for (int i = 0; i < 5; i++)
                Place(UiKit.MakePanel("Sprocket", _tab, Palette.Outline), 2, i * 8 + 2, 4, 4);
            _headline = UiKit.MakeText("Exchange", _tab, "", 10, Palette.WarmYellow, TextAlignmentOptions.MidlineLeft);
            _headline.fontStyle = FontStyles.Bold;
            _line = UiKit.MakeText("Spoken", _tab, "", 9.5f, Palette.White, TextAlignmentOptions.MidlineLeft);
            _line.overflowMode = TextOverflowModes.Ellipsis;
            Place(_headline.rectTransform, 15, 20, 186, 17);
            Place(_line.rectTransform, 15, 4, 186, 16);

            _star = ButtonAt("Star for desk", 205, 5, 95, 30, Palette.WarmYellow, () => Choose(false), label: false);
            Place(PencilStar.Draw(_star.transform, 20), 4, 5, 20, 20);
            _action = UiKit.MakeText("Action", _star.transform, "", 9, Palette.Outline, TextAlignmentOptions.Center);
            _action.fontStyle = FontStyles.Bold;
            UiKit.Stretch(_action.rectTransform, 26, 0, 2);
            _yes = ButtonAt("Y   Replace", 205, 21, 95, 18, Palette.WarmYellow, () => Choose(true));
            _no = ButtonAt("N   Keep old", 205, 1, 95, 18, Palette.Cream, Cancel);
            _tab.gameObject.SetActive(false);
        }

        static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            UiKit.Anchor(rect, Vector2.zero, Vector2.zero, Vector2.zero);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(width, height);
        }

        Button ButtonAt(string name, float x, float y, float width, float height, Color color, UnityEngine.Events.UnityAction click, bool label = true)
        {
            var rect = UiKit.MakePanel(name, _tab, color);
            Place(rect, x, y, width, height);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = rect.GetComponent<Image>();
            button.targetGraphic.raycastTarget = true;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(click);
            if (label)
                UiKit.Stretch(UiKit.MakeText("Answer", rect, name, 9.5f, Palette.Outline, TextAlignmentOptions.Center).rectTransform);
            return button;
        }

        void Click()
        {
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
            _root.Audio?.PlayClick();
        }

        void Cancel()
        {
            Click();
            _prompt = false;
            Draw();
        }

        void Choose(bool confirm)
        {
            var episode = _root.Episode.Episode;
            if (!_tab.gameObject.activeInHierarchy || !_root.Loop.IsPlaying || _shown != episode?.LiveExchange ||
                _shown == null || _shown == _marked || confirm != _prompt)
                return;
            Click();
            _prompt = _marked != null && !confirm;
            if (!_prompt && episode.TryStar(_shown.Id, confirm))
            {
                _marked = episode.Starred;
                _root.Saves.Save();
            }
            Draw();
        }

        public void Keys(Keyboard keys)
        {
            if (!_tab.gameObject.activeSelf || keys == null || UiKit.HasModifier(keys))
                return;
            if (!_prompt && keys.jKey.wasPressedThisFrame)
                Choose(false);
            else if (_prompt && keys.yKey.wasPressedThisFrame)
                Choose(true);
            else if (_prompt && keys.nKey.wasPressedThisFrame)
                Cancel();
        }

        public void Refresh(Episode episode)
        {
            var live = episode?.LiveExchange;
            var overlay = _root.CloseUp?.Overlay;
            bool visible = live != null && !_root.Inspector.Visible && !_root.Producer.Open &&
                string.IsNullOrEmpty(_root.Shell.NoticeText) && (overlay == null || !overlay.PromptVisible && !overlay.CaptionVisible);
            _tab.gameObject.SetActive(visible);
            if (!visible)
            {
                _prompt = false;
                _shown = null;
                return;
            }
            if (_shown == live && _marked == episode.Starred)
                return;
            _prompt = false;
            _shown = live;
            _marked = episode.Starred;
            Draw();
        }

        static string Name(WitnessBeat beat)
        {
            string name = $"{EpisodeData.Time(beat.Minutes)}   {CastNames.Of(beat.Who)}";
            if (beat.Other == "") return name;
            return name + (beat.Still > 0 ? " + " : " to ") + CastNames.Of(beat.Other);
        }

        void Draw()
        {
            bool kept = _shown == _marked;
            _headline.text = _prompt ? "Replace " + Name(_marked) + "?" : Name(_shown);
            _line.text = _prompt ? "With " + Name(_shown) :
                _shown.Still > 0 ? _root.Episode.Episode.Words.Say("still_" + _shown.Kind, 0) : _shown.ObservedLine;
            _star.gameObject.SetActive(!_prompt);
            _star.interactable = !kept;
            _action.text = kept ? "On the desk" : _marked == null ? "J   Star\nfor desk" : "J   Move star";
            _yes.gameObject.SetActive(_prompt);
            _no.gameObject.SetActive(_prompt);
        }
    }
}
