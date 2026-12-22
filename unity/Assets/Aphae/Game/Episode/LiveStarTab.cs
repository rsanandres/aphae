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
        readonly Button _back, _push;
        readonly TMP_Text _risk;
        readonly RectTransform _timer;
        bool _prompt, _calling, _reply;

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
            _back = ButtonAt("Back", 15, 55, 138, 21, Palette.Cream, () => Call(false));
            _push = ButtonAt("Push", 158, 55, 142, 21, Palette.WarmYellow, () => Call(true));
            _risk = UiKit.MakeText("Risk", _tab, "", 9, Palette.White, TextAlignmentOptions.MidlineLeft);
            Place(_risk.rectTransform, 15, 77, 285, 16);
            _timer = UiKit.MakePanel("Time left", _tab, Palette.WarmYellow);
            Place(_timer, 0, 94, 305, 2);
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
                _shown == null || episode.LivePairKept || _shown == _marked || confirm != _prompt)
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

        void Call(bool push)
        {
            var episode = _root.Episode.Episode;
            if (!_calling || _prompt || !_tab.gameObject.activeInHierarchy || !_root.Loop.IsPlaying ||
                !episode.CallForReply(_shown.Id, push))
                return;
            Click();
            _root.Saves.Save();
            Refresh(episode);
        }

        public void Keys(Keyboard keys)
        {
            if (!_tab.gameObject.activeSelf || keys == null || UiKit.HasModifier(keys))
                return;
            if (_calling && !_prompt && keys.hKey.wasPressedThisFrame)
                Call(false);
            else if (_calling && !_prompt && keys.lKey.wasPressedThisFrame)
                Call(true);
            else if (!_prompt && keys.jKey.wasPressedThisFrame)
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
            bool calling = episode.CanCall;
            if (calling)
                _timer.sizeDelta = new Vector2(305 * episode.ReplyTime / Episode.ReplyWindow, 2);
            if (_shown == live && _marked == episode.Starred && _calling == calling && _reply == episode.ShowingReply)
                return;
            _prompt = false;
            _calling = calling;
            _reply = episode.ShowingReply;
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
            var episode = _root.Episode.Episode;
            bool kept = _shown == _marked;
            bool offer = _calling && !_prompt;
            _tab.sizeDelta = new Vector2(305, offer ? 96 : 40);
            _line.textWrappingMode = offer ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            _line.rectTransform.sizeDelta = new Vector2(186, offer ? 28 : 16);
            _headline.rectTransform.anchoredPosition = new Vector2(15, offer ? 32 : 20);
            _timer.gameObject.SetActive(offer);
            _risk.gameObject.SetActive(offer);
            _back.gameObject.SetActive(offer);
            _push.gameObject.SetActive(offer);
            if (offer)
            {
                string name = CastNames.Of(_shown.Other);
                _risk.text = $"Ask {name} for a reply. A refusal costs 5 trust.";
                _back.GetComponentInChildren<TMP_Text>().text = $"H   Back them   ·   {episode.RefusalChance(false)}% no";
                _push.GetComponentInChildren<TMP_Text>().text = $"L   Take a jab   ·   {episode.RefusalChance(true)}% no";
            }
            _headline.text = _prompt ? "Replace " + Name(_marked) + "?" : Name(_shown);
            if (_reply && !_prompt)
            {
                string effect = _shown.Kind == "refusal" ? "Trust in you -5" :
                    _shown.Kind == "cold" ? "Friction" : "Closer";
                _headline.text = $"{CastNames.Of(_shown.Who)}   /   {effect}";
            }
            _line.text = _prompt ? "With " + Name(_shown) :
                _shown.Still > 0 ? _root.Episode.Episode.Words.Say("still_" + _shown.Kind, 0) : _shown.ObservedLine;
            _star.gameObject.SetActive(!_prompt);
            _star.interactable = !kept;
            _action.text = kept ? "On the desk" : _marked == null ? "J   Star\nfor desk" : "J   Move star";
            if (episode.LivePairKept)
            {
                _action.text = "Pair kept";
                _star.interactable = false;
            }
            else if (_reply && _marked == null)
                _action.text = "J   Star pair";
            _yes.gameObject.SetActive(_prompt);
            _no.gameObject.SetActive(_prompt);
        }
    }
}
