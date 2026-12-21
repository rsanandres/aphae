using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Aphae.Game
{
    /// <summary>A Velvet request. The singers decide whether to take it.</summary>
    public sealed class DuetButton : MonoBehaviour
    {
        GameRoot _root;
        Button _button;
        TMP_Text _label;

        public static DuetButton Create(GameRoot root)
        {
            var panel = UiKit.MakePanel("DuetButton", root.Hud.transform, Palette.UiPanel);
            var corner = new Vector2(1, 1);
            UiKit.Anchor(panel, corner, corner, corner);
            panel.anchoredPosition = new Vector2(-98, -6);
            panel.sizeDelta = new Vector2(91, 18);
            var control = panel.gameObject.AddComponent<DuetButton>();
            control._root = root;
            var image = panel.GetComponent<Image>();
            image.raycastTarget = true;
            control._button = panel.gameObject.AddComponent<Button>();
            control._button.targetGraphic = image;
            control._button.onClick.AddListener(control.Ask);
            control._label = UiKit.MakeText("DuetLabel", panel, "", 10, Palette.WarmYellow, TextAlignmentOptions.Center);
            UiKit.Stretch(control._label.rectTransform, 2, 0, 2, 0);
            panel.gameObject.SetActive(false);
            return control;
        }

        void Ask()
        {
            if (Available) _root.ActiveSim.Duet.Request();
        }

        bool Available => _root.Loop.IsPlaying && !_root.Hushed && _root.Episode?.HoldsKeys != true &&
            _root.Producer?.Open != true && _root.CloseUp?.Active != true && _root.ActiveSim.Duet != null;

        public void Refresh()
        {
            // During an episode the set switch is gone and the episode bar
            // needs the space to its left.
            ((RectTransform)transform).anchoredPosition = new Vector2(_root.Episode?.Running == true ? -6 : -98, -6);
            gameObject.SetActive(Available);
            if (!gameObject.activeSelf) return;
            var duet = _root.ActiveSim.Duet;
            _button.interactable = duet.CanAsk;
            _label.text = duet.Status;
        }
    }
}
