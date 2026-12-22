using System;
using Aphae.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Aphae.Game
{
    /// <summary>
    /// Screen-space HUD: a status bar with the day, the clock and the speed.
    /// Laid out against the Godot build's 640x360 UI space.
    /// </summary>
    public sealed class Hud : MonoBehaviour
    {
        public const float ReferenceWidth = 640f;
        public const float ReferenceHeight = 360f;

        Simulation _sim;
        TMP_Text _timeLabel;
        TMP_Text _speedLabel;
        int _shownMinute = -1;
        int _shownSpeed = -1;
        RectTransform _lookPill;
        TMP_Text _lookLabel;
        TMP_Text _setLabel;
        Image _status, _setButton;
        Color _speedColor = Palette.WarmYellow;
        float _lookPillUntil;

        public event Action SetToggleRequested;

        public Canvas Canvas { get; private set; }
        public string TimeText => _timeLabel.text;
        int _pace = 1;
        public void SetPace(int pace)
        {
            if (_pace == pace) return;
            _pace = pace;
            _shownSpeed = -1;
        }

        public string SpeedText => _speedLabel.text;
        public string LookText => _lookLabel.text;
        public bool LookPillVisible => _lookPill.gameObject.activeSelf;

        /// <summary>Briefly name the look that was just switched to.</summary>
        public void ShowLook(string lookName, int index, int count) => ShowBanner($"Look: {lookName} ({index + 1}/{count})");

        public void ShowBanner(string text)
        {
            _lookLabel.text = text;
            _lookPill.gameObject.SetActive(true);
            _lookPillUntil = Time.unscaledTime + 2f;
        }

        public void SetLook(string look)
        {
            bool noir = look == "Noir", pixel = look == "Pixel";
            Color background = noir ? Palette.NoirBlack : pixel ? Palette.PixelShadow : Palette.UiPanel;
            _speedColor = noir ? Palette.NoirSilver : pixel ? Palette.PixelMint : Palette.WarmYellow;
            _status.color = _setButton.color = _lookPill.GetComponent<Image>().color = background;
            _lookLabel.color = _setLabel.color = noir || pixel ? _speedColor : Palette.UiText;
            foreach (var stripe in _stripes)
            {
                stripe.color = noir ? Palette.NoirRed : Palette.PixelMint;
                stripe.enabled = noir || pixel;
            }
            _shownSpeed = -1;
            Refresh();
        }

        readonly System.Collections.Generic.List<Image> _stripes = new();

        void AddStripe(RectTransform panel)
        {
            var edge = UiKit.MakePanel("Accent", panel, Palette.Clear);
            UiKit.Anchor(edge, Vector2.zero, Vector2.right, Vector2.zero);
            edge.sizeDelta = new Vector2(0, 1.5f);
            _stripes.Add(edge.GetComponent<Image>());
        }

        public void SetActiveSetName(string name)
        {
            if (_setLabel != null)
                _setLabel.text = string.IsNullOrEmpty(name) ? "Set" : "Set: " + name;
        }

        public void ShowSetButton(bool show) => _setLabel.transform.parent.gameObject.SetActive(show);

        public void Rebind(Simulation sim)
        {
            _sim = sim;
            _shownMinute = -1;
            _shownSpeed = -1;
            Refresh();
        }

        public static Hud Create(Transform parent, Simulation sim)
        {
            var go = new GameObject("Hud", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var hud = go.AddComponent<Hud>();
            hud.Build(sim);
            return hud;
        }

        void Build(Simulation sim)
        {
            _sim = sim;
            Canvas = UiKit.MakeCanvas(gameObject, sortingOrder: 10);

            var bar = UiKit.MakePanel("StatusBar", transform, Palette.UiPanel);
            UiKit.Anchor(bar, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            bar.anchoredPosition = new Vector2(6f, -6f);
            bar.sizeDelta = new Vector2(132f, 18f);
            bar.GetComponent<UnityEngine.UI.Image>().raycastTarget = true; // a click on the bar is not a click on the office

            _timeLabel = UiKit.MakeText("TimeLabel", bar, "", 10f, Palette.UiText, TextAlignmentOptions.MidlineLeft);
            UiKit.Stretch(_timeLabel.rectTransform, 6f, 0f, 40f, 0f);

            _speedLabel = UiKit.MakeText("SpeedLabel", bar, "", 10f, Palette.WarmYellow, TextAlignmentOptions.MidlineRight);
            UiKit.Stretch(_speedLabel.rectTransform, 90f, 0f, 6f, 0f);

            _lookPill = UiKit.MakePanel("LookPill", transform, Palette.UiPanel);
            UiKit.Anchor(_lookPill, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            _lookPill.anchoredPosition = new Vector2(0f, -6f);
            _lookPill.sizeDelta = new Vector2(150f, 18f);
            _lookLabel = UiKit.MakeText("LookLabel", _lookPill, "", 10f, Palette.UiText, TextAlignmentOptions.Center);
            UiKit.Stretch(_lookLabel.rectTransform, 6f, 0f, 6f, 0f);
            _lookPill.gameObject.SetActive(false);

            var setButton = UiKit.MakePanel("SetButton", transform, Palette.UiPanel);
            setButton.GetComponent<Image>().raycastTarget = true;
            UiKit.Anchor(setButton, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f));
            setButton.anchoredPosition = new Vector2(-6f, -6f);
            setButton.sizeDelta = new Vector2(88f, 18f);
            _setLabel = UiKit.MakeText("SetLabel", setButton, "Set", 10f, Palette.UiText, TextAlignmentOptions.Center);
            UiKit.Stretch(_setLabel.rectTransform, 4f, 0f, 4f, 0f);
            _status = bar.GetComponent<Image>();
            _setButton = setButton.GetComponent<Image>();
            AddStripe(bar);
            AddStripe(setButton);
            AddStripe(_lookPill);
            var button = setButton.gameObject.AddComponent<Button>();
            button.targetGraphic = setButton.GetComponent<Image>();
            button.onClick.AddListener(() => SetToggleRequested?.Invoke());

            Refresh();
        }

        void LateUpdate()
        {
            Refresh();
            if (_lookPill.gameObject.activeSelf && Time.unscaledTime >= _lookPillUntil)
                _lookPill.gameObject.SetActive(false);
        }

        void Refresh()
        {
            var clock = _sim.Clock;
            int minute = (int)clock.GameMinutes;
            if (minute != _shownMinute)
            {
                _shownMinute = minute;
                _timeLabel.text = $"Day {clock.Day}  {clock.TimeString}";
            }
            if (clock.SpeedIndex != _shownSpeed)
            {
                _shownSpeed = clock.SpeedIndex;
                _speedLabel.text = clock.IsPaused || _pace == 1 ? clock.SpeedLabel : $"{_pace * clock.SpeedIndex}x";
                _speedLabel.color = clock.IsPaused ? Palette.Red : _speedColor;
            }
        }
    }
}
