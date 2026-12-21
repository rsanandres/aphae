using Aphae.Core;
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
        Simulation _shown;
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
            // A click can arrive after the room or overlay changed and before LateUpdate.
            if (isActiveAndEnabled && _shown == _root.ActiveSim && Available)
                _shown.Duet.Request();
        }

        // A live episode can film the chorus. Cards, including the cut, own input instead.
        bool Available
        {
            get
            {
                var sim = _root.ActiveSim;
                if (sim?.Duet == null || sim.Clock.IsPaused || !_root.Loop.IsPlaying || _root.Hushed ||
                    !_root.Hud.Canvas.isActiveAndEnabled || _root.Shell?.MenuUp == true ||
                    _root.Shell?.TitleVisible == true || _root.Episode?.HoldsKeys == true ||
                    _root.Producer?.Open == true || _root.Inspector?.Visible == true || _root.CloseUp?.Active == true ||
                    _root.CloseUp?.Overlay?.PromptVisible == true || _root.CloseUp?.Overlay?.CaptionVisible == true)
                    return false;
                // A call starts with the walk, before the close-up or the first line.
                for (int i = 0; i < sim.Agents.Count; i++)
                    if (sim.Privacy.IsConfessing(sim.Agents[i])) return false;
                return true;
            }
        }

        public void Refresh()
        {
            // During an episode the set switch is gone and the episode bar
            // needs the space to its left.
            ((RectTransform)transform).anchoredPosition = new Vector2(_root.Episode?.Running == true ? -6 : -98, -6);
            _shown = Available ? _root.ActiveSim : null;
            gameObject.SetActive(_shown != null);
            if (!gameObject.activeSelf) return;
            var duet = _shown.Duet;
            _button.interactable = duet.CanAsk;
            _label.text = duet.Status;
        }
    }
}
