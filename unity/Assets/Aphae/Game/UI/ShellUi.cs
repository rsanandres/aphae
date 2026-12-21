using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Aphae.Core;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Aphae.Game
{
    /// <summary>
    /// The screens around the game: a title over the live office, a pause
    /// menu and a settings panel. It only reads and drives the GameLoop;
    /// the loop stays the one owner of run state. Everything here moves on
    /// unscaled time, since the game clock is stopped while paused.
    /// </summary>
    public sealed class ShellUi : MonoBehaviour
    {
        const float TitlePitch = 54f;
        const float FadeSeconds = 0.3f, DimAlpha = 0.62f, NoticeSeconds = 8f, ReadingSeconds = 0.1f;

        GameRoot _root;
        GameLoop _loop;
        EpisodeCallSheet _sheet;
        CanvasGroup _title, _pause, _settings, _dim;
        RectTransform _settingsBody;
        TMP_Text _prompt, _seedLabel, _notice;
        RectTransform _noticePanel;
        float _noticeLeft, _noticeRoom;
        readonly List<UnityEngine.UI.Image> _lookButtons = new List<UnityEngine.UI.Image>();
        readonly List<UnityEngine.UI.Image> _confessionButtons = new List<UnityEngine.UI.Image>(); // in ConfessionCamera order
        string _lookKey = "";
        Coroutine _fade;
        bool _settingsOpen;
        WitnessBoardView _board;
        UnityEngine.UI.Button _compare;
        RectTransform _strip;
        readonly List<UnityEngine.UI.Image> _swatches = new();
        string _before, _comparingSet;
        public bool Comparing => _before != null;

        /// <summary>Only there when the title found a save to go on from.</summary>
        public UnityEngine.UI.Button ContinueButton { get; private set; }
        public UnityEngine.UI.Button EpisodeButton { get; private set; }
        public UnityEngine.UI.Button FreePlayButton { get; private set; }
        public UnityEngine.UI.Button ResumeButton { get; private set; }
        public UnityEngine.UI.Button NewDayButton { get; private set; }
        public UnityEngine.UI.Button TitleButton { get; private set; }
        public UnityEngine.UI.Button SettingsButton { get; private set; }
        public UnityEngine.UI.Button QuitButton { get; private set; }
        public UnityEngine.UI.Button BackButton { get; private set; }
        public UnityEngine.UI.Button AmbienceButton { get; private set; }
        public UnityEngine.UI.Slider MusicSlider { get; private set; }
        public UnityEngine.UI.Slider SfxSlider { get; private set; }

        public bool TitleVisible => _title.alpha > 0.5f && _title.gameObject.activeSelf;
        public bool PauseVisible => _pause.gameObject.activeSelf && _pause.alpha > 0.5f;
        public bool SettingsVisible => _settings.gameObject.activeSelf && _settings.alpha > 0.5f;
        /// <summary>The pause menu or one of its panels is up, or still fading.</summary>
        public bool MenuUp => Comparing || _board != null || _pause.gameObject.activeSelf || _settings.gameObject.activeSelf;
        public string TitleText { get; private set; }
        public string PromptText => _prompt.text;
        /// <summary>What the title says about the save it found, or "".</summary>
        public string SaveText { get; private set; } = "";
        /// <summary>The line over the game, or "" when there is none.</summary>
        public string NoticeText => _noticePanel.gameObject.activeSelf ? _notice.text : "";

        public static ShellUi Create(GameRoot root)
        {
            var go = new GameObject("Shell", typeof(RectTransform));
            go.transform.SetParent(root.transform, false);
            var shell = go.AddComponent<ShellUi>();
            shell._root = root;
            shell._loop = root.Loop;
            UiKit.MakeCanvas(go, sortingOrder: 30);
            shell.Build();
            shell._loop.StateChanged += (from, _) =>
            {
                // Leaving the title: a data set keeps the view saved in its file.
                if (from == RunState.Title && root.CameraRig != null)
                {
                    if (root.Sets != null && !root.Sets.IsOffice)
                        root.Sets.ApplySavedView(true);
                    else
                        root.CameraRig.Model.Reframe();
                }
                shell.Refresh(instant: false);
            };
            shell.Refresh(instant: true);
            return shell;
        }

        // --- Construction ---

        void Build()
        {
            // A scrim in the palette's darkest colour, never pure black.
            var dim = UiKit.MakePanel("Dim", transform, Palette.Outline);
            dim.GetComponent<UnityEngine.UI.Image>().raycastTarget = true; // the kit leaves clicks off, so the scrim never caught them
            UiKit.Stretch(dim);
            _dim = dim.gameObject.AddComponent<CanvasGroup>();
            _dim.blocksRaycasts = false;

            BuildTitle();
            BuildPause();
            BuildSettings();
            BuildNotice();
        }

        void BuildTitle()
        {
            var root = UiKit.MakeRect("Title", transform);
            UiKit.Stretch(root);
            _title = root.gameObject.AddComponent<CanvasGroup>();

            // Keep the middle of the set clear for the cast.
            const float masthead = 0.84f;
            TitleText = "APHAE";
            var band = UiKit.MakePanel("Masthead", root, Palette.Outline);
            PlaceCentred(band, masthead, new Vector2(0f, -10f), new Vector2(248f, 78f));
            var name = UiKit.MakeText("Name", band, TitleText, 46f, Palette.WarmYellow, TextAlignmentOptions.Center);
            UiKit.Stretch(name.rectTransform, 0f, 0f, 0f, 26f);
            StyleHeading(name, 14f);

            var tagline = UiKit.MakeText("Tagline", band, "one cast, many sets", 11f, Palette.Cream, TextAlignmentOptions.Center);
            UiKit.Stretch(tagline.rectTransform, 0f, 56f, 0f, 5f);
            tagline.characterSpacing = 8f;

            var words = EpisodeWords.Load(_root.RunSeed);
            var saves = _root.Saves;
            var left = saves.Game;
            SaveText = saves.File != null ? string.Join("\n", SaveLines.About(saves.File.Found, left)) : "";
            float bottom = SaveText.Length > 0 ? SaveTextAt : 0;
            _sheet = new EpisodeCallSheet(_root, root, bottom, left == null ? 63 : 74);
            float y = left == null ? 42 : 49;
            EpisodeButton = MakeTitleButton(root, WithKey(left, "E", words.Say("button_play")), bottom,
                left == null ? -121 : 39, y, left == null ? 234 : 138, left == null ? 29 : 38, () => _root.Episode.Begin(_sheet.Selected));
            FreePlayButton = MakeTitleButton(root, WithKey(left, "F", words.Say("button_free")), bottom,
                left == null ? 121 : 177, y, left == null ? 234 : 122, left == null ? 29 : 38, () => _loop.StartRun());
            if (left == null)
                EpisodeButton.GetComponent<UnityEngine.UI.Image>().color = Palette.Teal;
            else
            {
                ContinueButton = MakeTitleButton(root, WithKey(left, "ENTER", SaveLines.Continue), bottom,
                    -138, y, 200, 38, () => _root.Continue());
                ContinueButton.GetComponent<UnityEngine.UI.Image>().color = Palette.Teal; // the one that Enter presses
                UiKit.Stretch(ContinueButton.GetComponentInChildren<TMP_Text>().rectTransform, 4f, 4f, 4f, 16f);
                var where = UiKit.MakeText("Where", ContinueButton.transform, SaveLines.Left(left), 9f, Palette.UiText, TextAlignmentOptions.Center);
                UiKit.Stretch(where.rectTransform, 4f, 20f, 4f, 4f);
            }
            if (SaveText.Length > 0)
                MakeSaveText(root, saves.File);

            var backing = UiKit.MakePanel("Prompt Band", root, Palette.Outline);
            _prompt = UiKit.MakeText("Prompt", backing, left != null ? SaveLines.Replaces : words.Say("title_keys"), 10f, Palette.White, TextAlignmentOptions.Center);
            _prompt.characterSpacing = 4f;
            _prompt.fontStyle = FontStyles.Bold;
            PlaceCentred(backing, bottom, new Vector2(0, 14), new Vector2(_prompt.preferredWidth + 20f, 18f));
            UiKit.Stretch(_prompt.rectTransform);
        }

        const float SaveTextAt = 0.14f, SaveTextWidth = 500f;
        const float NoticeWidth = 350f;

        // As on the cards. With no save the line below the buttons has the keys.
        static string WithKey(SavedGame left, string key, string label) =>
            left == null ? label : $"<color=#{ColorUtility.ToHtmlStringRGB(Palette.UiTextDim)}>{key}</color>  {label}";

        // What became of the last save. It hangs from its place, so that it grows down below the buttons.
        void MakeSaveText(RectTransform root, SaveFile file)
        {
            var panel = UiKit.MakePanel("Save Text", root, Palette.WithAlpha(Palette.Outline, 0.85f));
            var text = UiKit.MakeText("Label", panel, SaveText, 10f, Palette.WarmYellow, TextAlignmentOptions.Center);
            text.textWrappingMode = TextWrappingModes.Normal;
            var size = text.GetPreferredValues(SaveText, SaveTextWidth, 0f);
            // A save from another version may list many more places than today's six.
            if (size.y + 8f > SaveTextAt * Hud.ReferenceHeight)
            {
                text.text = SaveText = string.Join("\n", SaveLines.About(file.Found, file.Game, countsOnly: true));
                size = text.GetPreferredValues(SaveText, SaveTextWidth, 0f);
            }
            PlaceCentred(panel, SaveTextAt, Vector2.zero, new Vector2(Mathf.Min(size.x, SaveTextWidth) + 16f, size.y + 8f));
            panel.pivot = new Vector2(0.5f, 1f);
            UiKit.Stretch(text.rectTransform, 8f, 4f, 8f, 4f);
        }

        // One line over everything, for something the player should know while they play.
        void BuildNotice()
        {
            _noticePanel = UiKit.MakePanel("Notice", transform, Palette.WithAlpha(Palette.Outline, 0.95f));
            UiKit.Anchor(_noticePanel, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            _notice = UiKit.MakeText("Label", _noticePanel, "", 10f, Palette.WarmYellow, TextAlignmentOptions.Center);
            _notice.textWrappingMode = TextWrappingModes.Normal;
            UiKit.Stretch(_notice.rectTransform, 8f, 3f, 8f, 3f);
            _noticePanel.gameObject.SetActive(false);
        }

        /// <summary>Show a line for a while, over whatever is on screen.</summary>
        public void ShowNotice(string line)
        {
            _noticePanel.gameObject.SetActive(true); // text that has never been on cannot be measured
            _notice.text = line;
            _noticeLeft = Mathf.Max(NoticeSeconds, line.Length * ReadingSeconds);
            _noticeRoom = 0f;
            LayoutNotice();
        }

        // Centre in the space left by Producer, including a result that arrives mid-notice.
        void LateUpdate()
        {
            if (_noticePanel.gameObject.activeSelf)
                LayoutNotice();
        }

        void LayoutNotice()
        {
            float reserve = _root.Producer?.NoticeReserve ?? 0f;
            float room = ((RectTransform)transform).rect.width - reserve;
            if (Mathf.Approximately(room, _noticeRoom))
                return;
            _noticeRoom = room;
            const float padding = 17f, margins = 12f;
            float width = Mathf.Clamp(room - margins - padding, 80f, NoticeWidth);
            var size = _notice.GetPreferredValues(_notice.text, width, 0f);
            _noticePanel.sizeDelta = new Vector2(Mathf.Min(size.x, width) + padding, size.y + 6f);
            _noticePanel.anchoredPosition = new Vector2(-reserve / 2f, 6f);
        }

        UnityEngine.UI.Button MakeTitleButton(RectTransform root, string label, float bottom, float x, float y, float width, float height, UnityEngine.Events.UnityAction onClick)
        {
            var button = MakeSmallButton(root, label, Vector2.zero, Vector2.zero, onClick);
            button.name = "Button " + label.Substring(label.LastIndexOf('>') + 1).Trim();
            button.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None }; // Enter is read below
            PlaceCentred((RectTransform)button.transform, bottom, new Vector2(x, y), new Vector2(width, height));
            return button;
        }

        void BuildPause()
        {
            var panel = MakeMenuPanel("Pause", new Vector2(170f, 220f), "PAUSED", out _pause);
            ResumeButton = MakeButton(panel, "Resume", 44f, () => _loop.Resume());
            MakeButton(panel, "B   Witness board", 70f, OpenBoard);
            NewDayButton = MakeButton(panel, "New day", 96f, () => _root.NewDay(episode: _root.Episode.Running)); // another of whatever this is
            SettingsButton = MakeButton(panel, "Settings", 122f, () => OpenSettings(true));
            TitleButton = MakeButton(panel, "Title", 148f, () => _root.ToTitle());
            QuitButton = MakeButton(panel, "Quit", 174f, Quit);
        }

        void OpenBoard()
        {
            if (_loop.State != RunState.Paused || _settingsOpen || _board != null)
                return;
            var sim = _root.ActiveSim;
            var ids = PersonalityProfile.CastIds.Where(id => sim.Agents.Any(a => a.Id == id)).ToArray();
            _board = new WitnessBoardView(transform, new WitnessBoard(sim.Witnesses, ids), ids, CloseBoard);
            Refresh(instant: true);
        }

        void CloseBoard()
        {
            _board.Close();
            _board = null;
            Set(_pause, 1f);
        }

        void BuildSettings()
        {
            var panel = MakeMenuPanel("Settings", new Vector2(230f, 276f), "SETTINGS", out _settings);

            MakeLabel(panel, "Music", 46f);
            MusicSlider = MakeSlider(panel, 46f, _root.Audio != null ? _root.Audio.MusicVolume : 0.7f, v => { if (_root.Audio != null) _root.Audio.MusicVolume = v; });
            MakeLabel(panel, "Sound", 68f);
            SfxSlider = MakeSlider(panel, 68f, _root.Audio != null ? _root.Audio.SfxVolume : 0.8f, v =>
            {
                if (_root.Audio == null)
                    return;
                _root.Audio.SfxVolume = v;
            });

            MakeLabel(panel, "Ambience", 92f, 50f);
            string AmbienceLabel() => _root.Audio.AmbienceMuted ? "Muted" : "On";
            AmbienceButton = MakeSmallButton(panel, AmbienceLabel(), new Vector2(64f, 90f), new Vector2(150f, 18f), () =>
            {
                _root.Audio.AmbienceMuted = !_root.Audio.AmbienceMuted;
                AmbienceButton.GetComponentInChildren<TMP_Text>().text = AmbienceLabel();
            });

            MakeLabel(panel, "Look", 118f);
            _compare = MakeSmallButton(panel, "Compare", new Vector2(12, 138), new Vector2(47, 18), Compare);
            _settingsBody = panel;
            _root.Styles.StyleChanged += _ => HighlightLook();
            SyncLookChoices();

            MakeLabel(panel, "Confession camera", 164f, 200f);
            string[] choices = { "Always cut", "Ask", "Never" };
            for (int i = 0; i < choices.Length; i++)
            {
                var mode = (ConfessionCamera)i;
                var button = MakeSmallButton(panel, choices[i], new Vector2(14f + i * 68f, 179f), new Vector2(64f, 18f), () =>
                {
                    _root.CloseUp.Mode = mode;
                    HighlightConfessionCamera();
                });
                _confessionButtons.Add(button.GetComponent<UnityEngine.UI.Image>());
            }

            _seedLabel = UiKit.MakeText("Seed", panel, $"Seed {_root.RunSeed}", 8f, Palette.UiTextDim, TextAlignmentOptions.Center);
            PlaceFromTop(_seedLabel.rectTransform, 206f, new Vector2(210f, 12f));
            BackButton = MakeButton(panel, "Back", 230f, () => OpenSettings(false));
        }

        RectTransform MakeMenuPanel(string panelName, Vector2 size, string heading, out CanvasGroup group)
        {
            // A one-pixel frame in a lighter palette tone around the panel.
            var frame = UiKit.MakePanel(panelName, transform, Palette.MidGray);
            frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(0.5f, 0.5f);
            frame.sizeDelta = size + Vector2.one * 2f;
            group = frame.gameObject.AddComponent<CanvasGroup>();
            frame.GetComponent<UnityEngine.UI.Image>().raycastTarget = true; // clicks stop at the panel
            var panel = UiKit.MakePanel("Body", frame, Palette.WithAlpha(Palette.Outline, 0.97f));
            UiKit.Stretch(panel, 1f, 1f, 1f, 1f);

            var title = UiKit.MakeText("Heading", panel, heading, 14f, Palette.WarmYellow, TextAlignmentOptions.Center);
            PlaceFromTop(title.rectTransform, 12f, new Vector2(size.x - 16f, 20f));
            StyleHeading(title, 10f);
            return panel;
        }

        static void StyleHeading(TMP_Text text, float spacing)
        {
            text.fontStyle = FontStyles.Bold;
            text.characterSpacing = spacing;
            text.outlineWidth = 0.16f;
            text.outlineColor = Palette.Outline;
        }

        UnityEngine.UI.Button MakeButton(RectTransform panel, string label, float top, UnityEngine.Events.UnityAction onClick)
        {
            var button = MakeSmallButton(panel, label, new Vector2(0f, top), new Vector2(130f, 20f), onClick);
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -top);
            return button;
        }

        UnityEngine.UI.Button MakeSmallButton(RectTransform panel, string label, Vector2 topLeft, Vector2 size,
            UnityEngine.Events.UnityAction onClick)
        {
            var rect = UiKit.MakePanel("Button " + label, panel, Palette.DarkGray);
            UiKit.Anchor(rect, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            rect.anchoredPosition = new Vector2(topLeft.x, -topLeft.y);
            rect.sizeDelta = size;
            var image = rect.GetComponent<UnityEngine.UI.Image>();
            image.raycastTarget = true;

            var button = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = Palette.NoTint;
            colors.highlightedColor = Palette.Lightened(Palette.MidGray, 0.35f);
            colors.pressedColor = Palette.WarmYellow;
            colors.selectedColor = Palette.NoTint;
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            button.onClick.AddListener(onClick);
            button.onClick.AddListener(() => { if (_root.Audio != null) _root.Audio.PlayClick(); });

            var text = UiKit.MakeText("Label", rect, label, 9f, Palette.UiText, TextAlignmentOptions.Center);
            UiKit.Stretch(text.rectTransform);
            text.fontStyle = FontStyles.Bold;
            text.characterSpacing = 4f;
            return button;
        }

        void MakeLabel(RectTransform panel, string label, float top, float width = 48f)
        {
            var text = UiKit.MakeText("Label " + label, panel, label, 9f, Palette.UiTextDim, TextAlignmentOptions.MidlineLeft);
            UiKit.Anchor(text.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            text.rectTransform.anchoredPosition = new Vector2(14f, -top);
            text.rectTransform.sizeDelta = new Vector2(width, 14f);
            text.characterSpacing = 4f;
        }

        UnityEngine.UI.Slider MakeSlider(RectTransform panel, float top, float value, UnityEngine.Events.UnityAction<float> onChanged)
        {
            var root = UiKit.MakeRect("Slider", panel);
            UiKit.Anchor(root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f));
            root.anchoredPosition = new Vector2(64f, -top - 2f);
            root.sizeDelta = new Vector2(150f, 10f);

            var track = UiKit.MakePanel("Track", root, Palette.DarkGray);
            UiKit.Stretch(track, 0f, 3f, 0f, 3f);
            track.GetComponent<UnityEngine.UI.Image>().raycastTarget = true;
            var fillArea = UiKit.MakeRect("Fill Area", root);
            UiKit.Stretch(fillArea, 0f, 3f, 0f, 3f);
            var fill = UiKit.MakePanel("Fill", fillArea, Palette.WarmYellow);
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            var handleArea = UiKit.MakeRect("Handle Area", root);
            UiKit.Stretch(handleArea, 3f, 0f, 3f, 0f);
            var handle = UiKit.MakePanel("Handle", handleArea, Palette.White);
            handle.sizeDelta = new Vector2(6f, 0f);
            handle.GetComponent<UnityEngine.UI.Image>().raycastTarget = true;

            var slider = root.gameObject.AddComponent<UnityEngine.UI.Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handle.GetComponent<UnityEngine.UI.Image>();
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.SetValueWithoutNotify(value);
            slider.onValueChanged.AddListener(onChanged);
            return slider;
        }

        static void PlaceCentred(RectTransform rect, float heightFraction, Vector2 offset, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, heightFraction);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = offset;
            rect.sizeDelta = size;
        }

        static void PlaceFromTop(RectTransform rect, float top, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -top);
            rect.sizeDelta = size;
        }

        // Keep the pause and its input shield. Move only the look choices into the margin.
        void Compare()
        {
            if (!_settingsOpen || _root.Sets.IsOffice)
                return;
            _before = _root.Sets.CurrentLookName;
            _comparingSet = _root.Sets.ActiveSetId;
            _root.CameraRig.HoldView = true;
            Refresh(instant: true);
        }

        void EndComparison(bool keep)
        {
            if (!Comparing)
                return;
            string original = _before;
            _before = null;
            _root.CameraRig.HoldView = false;
            if (_comparingSet == _root.Sets.ActiveSetId)
            {
                if (keep)
                    _root.Sets.SelectLook(_root.Sets.CurrentLookName);
                else
                    _root.Sets.PreviewLook(original);
            }
            Refresh(instant: true);
        }

        void BuildComparison(string[] looks)
        {
            _strip = UiKit.MakePanel("Compare looks", transform, Palette.Outline);
            UiKit.Anchor(_strip, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(.5f, 0));
            _strip.anchoredPosition = new Vector2(0, 5);
            float actions = 12 + looks.Length * 59;
            _strip.sizeDelta = new Vector2(actions + 109, 26);
            _strip.gameObject.SetActive(false);
            for (int i = 0; i < looks.Length; i++)
            {
                string name = looks[i];
                var button = MakeSmallButton(_strip, $"{i + 1}  {name}", new Vector2(4 + i * 59, 4), new Vector2(56, 18),
                    () => _root.Sets.PreviewLook(name));
                _swatches.Add(button.GetComponent<UnityEngine.UI.Image>());
            }
            MakeSmallButton(_strip, "Keep", new Vector2(actions, 4), new Vector2(47, 18), () => EndComparison(true));
            MakeSmallButton(_strip, "Cancel", new Vector2(actions + 50, 4), new Vector2(55, 18), () => EndComparison(false));
        }

        public void RefreshLook() => HighlightLook();

        void SyncLookChoices()
        {
            if (_settingsBody == null)
                return;
            string key = LookKey();
            if (key == _lookKey && _lookButtons.Count > 0)
                return;
            _lookKey = key;
            for (int i = _lookButtons.Count - 1; i >= 0; i--)
            {
                if (_lookButtons[i] != null)
                    Destroy(_lookButtons[i].gameObject);
            }
            _lookButtons.Clear();
            if (_strip != null)
                Destroy(_strip.gameObject);
            _swatches.Clear();

            bool dataSet = _root.Sets != null && !_root.Sets.IsOffice && _root.Sets.ActiveDefinition != null;
            _compare.gameObject.SetActive(dataSet);
            if (dataSet)
            {
                var looks = _root.Sets.ActiveDefinition.supportedLooks;
                BuildComparison(looks);
                for (int i = 0; i < looks.Length; i++)
                {
                    string name = looks[i];
                    var button = MakeSmallButton(_settingsBody, name, new Vector2(64f + (i % 2) * 80f, 116f + (i / 2) * 22f), new Vector2(76f, 18f),
                        () => _root.Sets.SelectLook(name));
                    _lookButtons.Add(button.GetComponent<UnityEngine.UI.Image>());
                }
            }
            else
            {
                var styles = _root.Styles;
                for (int i = 0; i < styles.Presets.Count; i++)
                {
                    int index = i;
                    var button = MakeSmallButton(_settingsBody, styles.Presets[i].Name, new Vector2(64f + (i % 2) * 80f, 116f + (i / 2) * 22f), new Vector2(76f, 18f),
                        () => styles.Apply(index));
                    _lookButtons.Add(button.GetComponent<UnityEngine.UI.Image>());
                }
            }
            HighlightLook();
        }

        string LookKey()
        {
            if (_root.Sets == null || _root.Sets.IsOffice || _root.Sets.ActiveDefinition == null)
                return "office";
            return "data:" + string.Join(",", _root.Sets.ActiveDefinition.supportedLooks);
        }

        void HighlightLook()
        {
            bool dataSet = _root.Sets != null && !_root.Sets.IsOffice && _root.Sets.ActiveDefinition != null;
            if (dataSet)
            {
                var looks = _root.Sets.ActiveDefinition.supportedLooks;
                string current = _root.Sets.CurrentLookName;
                Color selected = current == "Noir" ? Palette.Darkened(Palette.NoirRed, .23f)
                    : current == "Pixel" ? Palette.AlicePrimary : Palette.Teal;
                if (_strip != null)
                    _strip.GetComponent<UnityEngine.UI.Image>().color = current == "Noir" ? Palette.NoirBlack
                        : current == "Pixel" ? Palette.PixelShadow : Palette.Outline;
                for (int i = 0; i < _lookButtons.Count; i++)
                {
                    Color color = i < looks.Length && looks[i] == current ? selected : Palette.DarkGray;
                    _lookButtons[i].color = color;
                    if (i < _swatches.Count)
                        _swatches[i].color = color;
                }
                return;
            }
            for (int i = 0; i < _lookButtons.Count; i++)
                _lookButtons[i].color = i == _root.Styles.CurrentIndex ? Palette.Teal : Palette.DarkGray;
        }

        void HighlightConfessionCamera()
        {
            if (_root.CloseUp == null)
                return;
            for (int i = 0; i < _confessionButtons.Count; i++)
                _confessionButtons[i].color = i == (int)_root.CloseUp.Mode ? Palette.Teal : Palette.DarkGray;
        }

        // --- Behaviour ---

        public void OpenSettings(bool open)
        {
            _settingsOpen = open && _loop.State == RunState.Paused;
            Refresh(instant: false);
        }

        void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        /// <summary>Bring every screen in line with the run state.</summary>
        public void Refresh(bool instant)
        {
            var state = _loop.State;
            if (state != RunState.Paused)
            {
                _settingsOpen = false;
                _board?.Close();
                _board = null;
            }

            if (Comparing && (!_settingsOpen || _root.Sets.ActiveSetId != _comparingSet))
            {
                EndComparison(false);
                return;
            }

            Time.timeScale = state == RunState.Paused ? 0f : 1f;
            bool playing = state == RunState.Playing;
            bool card = _root.Episode != null && _root.Episode.CardUp; // an episode's card keeps the room behind it still
            if (_root.Hud != null)
                _root.Hud.gameObject.SetActive(state != RunState.Title); // the title is the office with no HUD
            if (_root.CameraRig != null)
            {
                _root.CameraRig.InputEnabled = playing && !card;
                // The Studio has no wall cutaway, so the title must not swing around to the back wall.
                bool officeTitle = _root.Sets == null || _root.Sets.IsOffice;
                _root.CameraRig.Model.IdleOrbit = state == RunState.Title && officeTitle;
                // See over the monitor to Peel. Leaving the title restores the set's view.
                if (state == RunState.Title && _root.Sets?.ActiveSetId == PlayableSetController.DefaultSetId && _root.CameraRig.HomeBookmark is CameraBookmark home)
                    _root.CameraRig.GoTo(new CameraBookmark("title", home.Yaw, TitlePitch, home.Distance, home.Focus), snap: true);
            }
            SyncLookChoices();
            HighlightLook();
            if (_strip != null)
                _strip.gameObject.SetActive(Comparing);
            HighlightConfessionCamera();
            _dim.blocksRaycasts = state == RunState.Paused;
            if (_root.Drag != null)
            {
                if (!playing)
                    _root.Drag.Cancel();
                _root.Drag.InputEnabled = playing && _root.AllowFurnitureDrag;
            }
            // After the drag: ending one hands input back to selection, which a menu must not have.
            if (_root.Selection != null)
                _root.Selection.InputEnabled = playing && !card;

            float title = state == RunState.Title ? 1f : 0f;
            float pause = state == RunState.Paused && !_settingsOpen && _board == null ? 1f : 0f;
            float settings = state == RunState.Paused && _settingsOpen && !Comparing ? 1f : 0f;
            float dim = Comparing ? 0f : state == RunState.Paused ? DimAlpha : state == RunState.Title ? 0.25f : 0f;

            if (_fade != null)
                StopCoroutine(_fade);
            if (instant || !Application.isPlaying || !gameObject.activeInHierarchy)
            {
                Set(_title, title);
                Set(_pause, pause);
                Set(_settings, settings);
                _dim.alpha = dim;
            }
            else
            {
                _fade = StartCoroutine(FadeTo(title, pause, settings, dim));
            }
        }

        // Not Tab, Escape or the arrows: those are pressed on the way to something else.
        static bool LetterPressed(Keyboard keys)
        {
            for (var key = Key.A; key <= Key.Z; key++)
                if (keys[key].wasPressedThisFrame)
                    return true;
            return false;
        }

        static void Set(CanvasGroup group, float alpha)
        {
            group.alpha = alpha;
            bool on = alpha > 0.01f;
            if (group.gameObject.activeSelf != on)
                group.gameObject.SetActive(on);
            group.interactable = group.blocksRaycasts = alpha > 0.99f;
        }

        IEnumerator FadeTo(float title, float pause, float settings, float dim)
        {
            float title0 = _title.alpha, pause0 = _pause.alpha, settings0 = _settings.alpha, dim0 = _dim.alpha;
            // Panels that are coming in need to be active while they fade.
            if (title > 0f) _title.gameObject.SetActive(true);
            if (pause > 0f) _pause.gameObject.SetActive(true);
            if (settings > 0f) _settings.gameObject.SetActive(true);
            if (pause > 0f || settings > 0f)
                _dim.blocksRaycasts = true;
            yield return Ease.Tween(FadeSeconds, t =>
            {
                _title.alpha = Mathf.Lerp(title0, title, t);
                _pause.alpha = Mathf.Lerp(pause0, pause, t);
                _settings.alpha = Mathf.Lerp(settings0, settings, t);
                _dim.alpha = Mathf.Lerp(dim0, dim, t);
            }, Ease.OutCubic);
            Set(_title, title);
            Set(_pause, pause);
            Set(_settings, settings);
            _fade = null;
        }

        void Update()
        {
            if (_noticeLeft > 0f && (_noticeLeft -= Time.unscaledDeltaTime) <= 0f)
                _noticePanel.gameObject.SetActive(false);
            if (_loop.State == RunState.Title)
            {
                var keys = Keyboard.current;
                if (keys == null || UiKit.HasModifier(keys))
                    return;
                _sheet.Keys(keys);
                bool enter = keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame;
                if (ContinueButton != null)
                {
                    // Only E or F can replace a save.
                    if (enter)
                        _root.Continue();
                    else if (keys.eKey.wasPressedThisFrame)
                        _root.Episode.Begin(_sheet.Selected);
                    else if (keys.fKey.wasPressedThisFrame)
                        _loop.StartRun();
                }
                else if (enter)
                    _root.Episode.Begin(_sheet.Selected);
                else if (keys.spaceKey.wasPressedThisFrame || LetterPressed(keys))
                    _loop.StartRun();
                return;
            }

            var keyboard = Keyboard.current;
            if (Comparing && keyboard != null)
            {
                if (keyboard.escapeKey.wasPressedThisFrame)
                    EndComparison(false);
                else if (!UiKit.HasModifier(keyboard))
                    _root.Sets.HandleLookKeys(keyboard, preview: true);
                return;
            }
            if (keyboard == null)
                return;
            bool boardKey = keyboard.bKey.wasPressedThisFrame && !UiKit.HasModifier(keyboard);
            if (_board != null)
            {
                if (keyboard.escapeKey.wasPressedThisFrame || boardKey)
                    CloseBoard();
                else if (!UiKit.HasModifier(keyboard))
                    _board.Keys(keyboard);
                return;
            }
            if (boardKey && _loop.State == RunState.Paused && !_settingsOpen)
            {
                OpenBoard();
                return;
            }
            if (!keyboard.escapeKey.wasPressedThisFrame)
                return;
            if (_settingsOpen)
                OpenSettings(false);
            else if (_loop.State == RunState.Paused)
                _loop.Resume();
            else if (_root.Selection == null || _root.Selection.EscapeHandledFrame != Time.frameCount)
                _loop.Pause(); // Escape lets go of a selected agent first; only then does it pause
        }
    }
}
