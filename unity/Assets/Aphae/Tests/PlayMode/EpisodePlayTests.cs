using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aphae.Tests
{
    /// <summary>The episode in the real game: the title, the cards and their buttons, the room behind them, and what comes after.</summary>
    [KeepsSavedSettings]
    public class EpisodePlayTests
    {
        InputTestFixture _fixture;
        GalleryKeyboard _keys;
        GameRoot _root;
        int _vsync;

        Episode Episode => _root.Episode.Episode;
        EpisodeCards Cards => _root.Episode.Cards;

        [UnitySetUp]
        public IEnumerator Load()
        {
            _vsync = QualitySettings.vSyncCount;
            QualitySettings.vSyncCount = 0;
            yield return Scene();
        }

        // The scene loads with the real input and the keyboard is put in after, or the input system loses track of it.
        IEnumerator Scene()
        {
            DropKeyboard();
            yield return SceneManager.LoadSceneAsync("Office");
            _fixture = new InputTestFixture();
            _fixture.Setup();
            _keys = new GameObject("Test Keyboard").AddComponent<GalleryKeyboard>();
            _keys.Device = InputSystem.AddDevice<Keyboard>();
            _root = Object.FindFirstObjectByType<GameRoot>();
            Assert.AreEqual(RunState.Title, _root.Loop.State);
        }

        void DropKeyboard()
        {
            if (_fixture == null)
                return;
            _fixture.TearDown();
            _fixture = null;
            if (_keys != null)
                Object.DestroyImmediate(_keys.gameObject);
        }

        [TearDown]
        public void Reset()
        {
            Time.captureDeltaTime = 0f;
            Time.timeScale = 1f;
            QualitySettings.vSyncCount = _vsync;
            DropKeyboard();
        }

        IEnumerator Tap(Key key)
        {
            _keys.State = new KeyboardState(key);
            yield return null;
            _keys.State = new KeyboardState();
            yield return null;
        }

        IEnumerator Ready()
        {
            float until = Time.realtimeSinceStartup + 5f;
            while (!Cards.Ready)
            {
                Assert.Less(Time.realtimeSinceStartup, until, "the card never took a press");
                yield return null;
            }
        }

        static void Press(UnityEngine.UI.Button button)
        {
            // The way a pointer would: whatever is on top at its middle gets the click.
            var rect = (RectTransform)button.transform;
            var at = new PointerEventData(EventSystem.current) { position = RectTransformUtility.WorldToScreenPoint(null, rect.TransformPoint(rect.rect.center)) };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(at, hits);
            Assert.IsNotEmpty(hits, button.name);
            Assert.AreSame(button.gameObject, ExecuteEvents.GetEventHandler<IPointerClickHandler>(hits[0].gameObject), $"something is over {button.name}");
            ExecuteEvents.Execute(button.gameObject, at, ExecuteEvents.pointerClickHandler);
        }

        // Steps without waiting for real time, so a day takes seconds.
        void RunTo(Func<bool> done)
        {
            for (int i = 0; !done(); i++)
            {
                Assert.Less(i, 200000, "stuck");
                if (Episode.Card == null)
                    Episode.Step();
                else
                    Episode.Answer(0);
            }
        }

        // The canvas as a window of that shape makes it: 1280x720, then 1024x768 and 800x600, which are the same to it.
        static readonly Vector2[] Shapes = { new Vector2(640f, 360f), new Vector2(554.3f, 415.7f) };

        IEnumerator CheckLayout()
        {
            foreach (var shape in Shapes)
            {
                // Free of the Game view's own size, whatever that is in this run.
                var canvas = (RectTransform)Cards.Canvas.transform;
                var scaler = Cards.Canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                scaler.enabled = false;
                Cards.Canvas.renderMode = RenderMode.WorldSpace;
                canvas.sizeDelta = shape;
                yield return null;
                yield return null;
                CheckFits($"{Cards.Shown.Kind} at {shape.x:0}x{shape.y:0}");
                Cards.Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                scaler.enabled = true;
                yield return null;
                yield return null;
            }
        }

        void CheckFits(string where)
        {
            Canvas.ForceUpdateCanvases();
            var canvas = (RectTransform)Cards.Canvas.transform;
            Rect In(RectTransform rect)
            {
                var corners = new Vector3[4];
                rect.GetWorldCorners(corners);
                Vector2 low = canvas.InverseTransformPoint(corners[0]), high = canvas.InverseTransformPoint(corners[2]);
                return Rect.MinMaxRect(low.x, low.y, high.x, high.y);
            }
            Rect screen = canvas.rect, card = In(Cards.Panel);
            void Inside(Rect inner, Rect outer, float margin, string what)
            {
                Assert.GreaterOrEqual(inner.xMin, outer.xMin + margin, $"{where}: {what} runs off the left");
                Assert.LessOrEqual(inner.xMax, outer.xMax - margin, $"{where}: {what} runs off the right");
                Assert.GreaterOrEqual(inner.yMin, outer.yMin + margin, $"{where}: {what} runs off the bottom");
                Assert.LessOrEqual(inner.yMax, outer.yMax - margin, $"{where}: {what} runs off the top");
            }
            Inside(card, screen, 4f, "the card");
            Assert.AreEqual(1f, Cards.Panel.localScale.x, $"{where}: it only fits because it was shrunk");
            foreach (var button in Cards.GetComponentsInChildren<UnityEngine.UI.Button>())
                Inside(In((RectTransform)button.transform), card, 0f, button.name);
            if (Cards.Shown.Kind == EpisodeCardKind.Intro)
            {
                // The Producer button is 78 wide, 6 from the corner.
                Assert.LessOrEqual(card.xMax, screen.xMax - 84f, $"{where}: the card touches the Producer button");
            }
            var labels = Cards.GetComponentsInChildren<TMP_Text>();
            foreach (var label in labels)
            {
                label.ForceMeshUpdate();
                Assert.IsFalse(label.isTextOverflowing, $"{where} cuts off: {label.text}");
                Assert.GreaterOrEqual(label.fontSize * Cards.Panel.localScale.x, 9f, $"{where} is too small to read: {label.text}"); // 18 pixels at 1280x720
                Assert.LessOrEqual(label.textBounds.size.y, label.rectTransform.rect.height + 2f, $"{where} runs on: {label.text}");
                Inside(In(label.rectTransform), card, 0f, label.text);
                foreach (var other in labels)
                    Assert.IsTrue(other == label || !In(other.rectTransform).Overlaps(In(label.rectTransform)), $"{where}: \"{label.text}\" is over \"{other.text}\"");
            }
        }

        // --- The most a card could ever have to hold ---

        static EpisodeCard MakeCard(params (string name, object value)[] fields)
        {
            var card = new EpisodeCard();
            foreach (var (name, value) in fields)
                typeof(EpisodeCard).GetProperty(name).SetValue(card, value);
            return card;
        }

        static EpisodeLine Line(string text, AgentSim who = null) => new EpisodeLine(text, new EpisodeRecord[0], who);

        // Two moves made, and for every line the longest the data has for its place.
        EpisodeCard LongestWrap()
        {
            var words = Episode.Words;
            var agents = Episode.Sim.Agents.OrderByDescending(a => a.Personality.Name.Length).ToList();
            words.With("owner", agents[0]).With("who", agents[0]).With("other", agents[1]).With("focus", agents[0]).With("third", agents[2]).With("time", "11:45").With("when", "15:00")
                .With("until", "22:00").With("names", EpisodeWords.Names(agents.Skip(1).ToList()));
            string Longest(params string[] starts) => words.Shared.Where(e => starts.Any(s => e.key.StartsWith(s))).Select(e => words.Say(e.key)).OrderByDescending(t => t.Length).First();
            var lines = new List<EpisodeLine>
            {
                Line(Longest("wrap_tape")), Line(words.Say("wrap_before") + " " + words.Say("wrap_passed")),
                // Told, asked, passed on twice, and one of the two found out.
                Line(words.Say("chose_bury") + " " + words.With("names", agents[1]).Say("came_told") + " " + words.Say("came_asked") + " " + words.Say("wrap_passed") + " " + words.Say("wrap_passed") + " " + words.Say("came_found") + " " + words.Say("came_unknown")),
                Line(Longest("wrap_in_")), Line(Longest("move_")), Line(Longest("move_")),
            };
            var people = new List<EpisodeLine>();
            foreach (var agent in agents)
                people.Add(Line(new[] { "feel_up", "feel_same", "feel_down" }.Select(key => words.Say(key) + "\n" +
                    words.People.First(v => v.id == agent.Id).lines.First(e => e.key == key).say.OrderByDescending(t => t.Length).First()).OrderByDescending(t => t.Length).First(), agent));
            return MakeCard(("Kind", EpisodeCardKind.Wrap), ("Heading", words.Say("wrap_heading")), ("Lines", lines), ("People", people),
                ("Options", new[] { new EpisodeOption(words.Say("button_again")), new EpisodeOption(words.Say("button_watch")) }));
        }

        EpisodeCard LongestChoice()
        {
            var words = Episode.Words;
            var agents = Episode.Sim.Agents.OrderByDescending(a => a.Personality.Name.Length).ToList();
            words.With("owner", agents[0]).With("other", agents[1]).With("names", EpisodeWords.Names(agents.Skip(1).ToList()));
            string Longest(params string[] starts) => words.Shared.Where(e => starts.Any(s => e.key.StartsWith(s))).Select(e => words.Say(e.key)).OrderByDescending(t => t.Length).First();
            string tape = SecretPool.Load().Characters.SelectMany(c => c.secrets).Select(e => e.text).OrderByDescending(t => t.Length).First();
            return MakeCard(("Kind", EpisodeCardKind.Choice), ("Small", "15:00"), ("Heading", Longest("known_choice_heading")),
                ("Lines", new[] { Line(tape, agents[0]), Line(words.With("who", agents[2]).Say("knows_told") + " " + words.Say("knows_from") + " " + words.Say("knows_unaware")) }),
                ("Options", new[]
                {
                    new EpisodeOption(words.Say("known_air_label"), words.Say("known_air_body") + " " + words.Say("air_kind") + " " + words.Say("air_unkind")),
                    new EpisodeOption(words.Say("bury_label"), words.Say("bury_body") + " " + words.Say("bury_tells_last") + " " + words.Say("bury_passes") + " " + words.Say("bury_asks_probably")),
                    new EpisodeOption(words.Say("known_warn_label"), words.Say("warn_body") + " " + Longest("warn_blame_") + " " + Longest("warn_tell_", "warn_quiet_")),
                }));
        }

        [UnityTest]
        public IEnumerator TheFullestCardsFitEveryWindow([Values(EpisodeCardKind.Choice, EpisodeCardKind.Wrap)] EpisodeCardKind kind)
        {
            _root.Episode.Begin();
            yield return null;
            Cards.Show(kind == EpisodeCardKind.Wrap ? LongestWrap() : LongestChoice());
            yield return CheckLayout();
        }

        [UnityTest]
        public IEnumerator EnterPlaysTheEpisodeAndOnlyADeliberateKeyPlaysFree()
        {
            Assert.IsTrue(_root.Shell.TitleVisible);
            Assert.IsFalse(_root.Episode.Running);
            yield return Tap(Key.Enter);
            Assert.IsTrue(_root.Episode.Running);
            Assert.IsTrue(_root.Loop.IsPlaying);
            Assert.AreEqual(EpisodeCardKind.Title, Cards.Shown.Kind, "the same press went through to the card");
            yield return Scene();
            foreach (var key in new[] { Key.Tab, Key.Escape, Key.UpArrow, Key.DownArrow, Key.LeftArrow, Key.RightArrow, Key.LeftMeta, Key.RightMeta,
                Key.LeftShift, Key.RightShift, Key.LeftCtrl, Key.LeftAlt, Key.CapsLock, Key.F5 })
            {
                yield return Tap(key);
                Assert.AreEqual(RunState.Title, _root.Loop.State, key + " left the title");
            }
            foreach (var key in new[] { Key.Space, Key.Enter, Key.F })
            {
                _keys.State = new KeyboardState(Key.LeftMeta, key);
                yield return null;
                _keys.State = new KeyboardState();
                yield return null;
                Assert.AreEqual(RunState.Title, _root.Loop.State, "Cmd and " + key + " left the title");
            }
            yield return Tap(Key.Space);
            Assert.IsTrue(_root.Loop.IsPlaying);
            Assert.IsFalse(_root.Episode.Running);
            Assert.IsFalse(Cards.Canvas.enabled);
            Assert.AreEqual("", _root.Episode.Bar.Text);
        }

        [UnityTest]
        public IEnumerator TheKeyThatLeavesTheTitleDoesNothingElse()
        {
            yield return Tap(Key.Space);
            Assert.IsTrue(_root.Loop.IsPlaying);
            Assert.AreEqual(1, _root.ActiveSim.Clock.SpeedIndex, "the same Space stopped the clock");
            yield return Tap(Key.Space);
            Assert.AreEqual(0, _root.ActiveSim.Clock.SpeedIndex, "and the next one no longer does");
            yield return Scene();
            string set = _root.Sets.ActiveSetId;
            yield return Tap(Key.O);
            Assert.IsTrue(_root.Loop.IsPlaying);
            Assert.AreEqual(set, _root.Sets.ActiveSetId, "the same O changed the set");
            yield return Tap(Key.O);
            Assert.AreNotEqual(set, _root.Sets.ActiveSetId, "and the next one no longer does");
        }

        [UnityTest]
        public IEnumerator TheOpeningHoldsTheClockAndTheKeysAndCanBeSkipped()
        {
            yield return null;
            Press(_root.Shell.EpisodeButton);
            Assert.AreEqual(EpisodeCardKind.Title, Cards.Shown.Kind);
            Assert.IsFalse(_root.Shell.transform.Find("Title").gameObject.activeSelf, "the title screen is still there under the first card");
            Assert.IsFalse(_root.CameraRig.InputEnabled || _root.Selection.InputEnabled, "input got through as it began");
            Assert.AreSame(Episode.Sim, _root.ActiveSim);
            Assert.AreEqual(5, _root.AgentViews.Count);
            foreach (var view in _root.AgentViews)
                Assert.IsTrue(Episode.Sim.Agents.Contains(view.Agent));
            var kinds = new List<EpisodeCardKind>();
            float start = Episode.Sim.Clock.GameMinutes;
            string set = _root.Sets.ActiveSetId;
            foreach (var key in new[] { Key.O, Key.G, Key.Period, Key.Comma })
                yield return Tap(key);
            Assert.AreEqual(set, _root.Sets.ActiveSetId);
            Assert.IsTrue(_root.isActiveAndEnabled, "the gallery opened");
            for (int i = 0; i < 2; i++)
            {
                yield return Ready();
                kinds.Add(Cards.Shown.Kind);
                yield return CheckLayout();
                yield return Tap(Key.Space);
            }
            CollectionAssert.AreEqual(new[] { EpisodeCardKind.Title, EpisodeCardKind.Intro }, kinds);
            Assert.AreEqual(start, Episode.Sim.Clock.GameMinutes);
            yield return Ready();
            Press(Cards.SkipButton);
            Assert.IsNull(Episode.Card);
            Assert.IsFalse(Cards.Canvas.enabled);
            yield return new WaitForSecondsRealtime(1.3f); // the clock counts whole minutes
            Assert.Greater(Episode.Sim.Clock.GameMinutes, start);
            Assert.IsTrue(_root.CameraRig.InputEnabled);
            Assert.IsFalse(_root.Hud.transform.Find("SetButton").gameObject.activeSelf);
            Assert.IsNotEmpty(_root.Episode.Bar.Text);
        }

        [UnityTest]
        public IEnumerator EachChoiceCanBePlayedToTheEndWithTheButtons([Values(EpisodeChoice.Air, EpisodeChoice.Bury, EpisodeChoice.Warn)] EpisodeChoice choice)
        {
            _root.Episode.Begin();
            Episode.SkipOpening();
            RunTo(() => Episode.Card?.Kind == EpisodeCardKind.Choice);
            yield return new WaitForSecondsRealtime(0.4f);
            yield return CheckLayout();
            Assert.AreEqual(3, Cards.Buttons.Count);
            foreach (var key in new[] { Key.Enter, Key.Space, Key.O })
                yield return Tap(key);
            Assert.AreEqual(EpisodeCardKind.Choice, Cards.Shown.Kind, "a key chose for the player");
            yield return Tap(Key.Escape);
            Assert.AreEqual(RunState.Paused, _root.Loop.State);
            _root.Loop.Resume();
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.AreEqual(EpisodeCardKind.Choice, Cards.Shown.Kind);
            Assert.IsFalse(_root.Selection.InputEnabled, "the room behind the card takes clicks");
            yield return Ready();
            Press(Cards.Buttons[(int)choice - 1]);
            Assert.AreEqual(choice, Episode.Choice);
            Assert.AreEqual(EpisodeCardKind.Exchange, Cards.Shown.Kind);
            var seen = new HashSet<EpisodeCardKind>();
            while (Cards.Shown?.Kind != EpisodeCardKind.Wrap)
            {
                if (Episode.Card == null)
                    RunTo(() => Episode.Card != null);
                yield return CheckLayout();
                seen.Add(Cards.Shown.Kind);
                yield return Ready();
                Press(Cards.Buttons[0]);
            }
            Assert.IsTrue(seen.Contains(EpisodeCardKind.Headline));
            yield return CheckLayout();
            yield return Ready();

            // And on, as free play, in the same simulation.
            var sim = Episode.Sim;
            Press(Cards.Buttons[1]);
            Assert.IsFalse(_root.Episode.Running);
            Assert.IsFalse(Cards.Canvas.enabled);
            Assert.AreSame(sim, _root.ActiveSim);
            Assert.IsTrue(_root.Hud.transform.Find("SetButton").gameObject.activeSelf);
            float from = sim.Clock.GameMinutes;
            yield return new WaitForSecondsRealtime(1.3f);
            Assert.Greater(sim.Clock.GameMinutes, from);
            string home = _root.Sets.ActiveSetId;
            for (int i = 0; i < 10 && (i == 0 || _root.Sets.ActiveSetId != home); i++)
                yield return Tap(Key.O);
            Assert.AreEqual(home, _root.Sets.ActiveSetId);
            Assert.AreSame(sim, _root.ActiveSim, "the set came back with another simulation");
        }

        /// <summary>Nothing the player can press takes an episode out of its set. After the wrap every set works again, close-up and all.</summary>
        [UnityTest]
        public IEnumerator AnEpisodeKeepsItsSetAndTheOthersAreThereAfterIt()
        {
            _root.Episode.Begin();
            Episode.SkipOpening();
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.IsFalse(_root.Episode.CardUp);
            string home = _root.Sets.ActiveSetId;
            var sim = Episode.Sim;
            var button = _root.Hud.transform.Find("SetButton").GetComponent<Button>();
            Assert.IsFalse(button.gameObject.activeSelf);
            foreach (string way in new[] { "O", "the button", "G" })
            {
                if (way == "the button")
                    button.onClick.Invoke();
                else
                    yield return Tap(way == "O" ? Key.O : Key.G);
                yield return null;
                Assert.AreEqual(home, _root.Sets.ActiveSetId, way);
                Assert.AreSame(sim, _root.ActiveSim, way);
                Assert.IsTrue(_root.CameraRig.Camera.isActiveAndEnabled && _root.AgentsRoot.gameObject.activeInHierarchy, way + " left the room");
                Assert.IsTrue(_root.Episode.Running, way);
            }
            int steps = Episode.Steps;
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.Greater(Episode.Steps, steps, "the episode has stopped");

            RunTo(() => Episode.Card?.Kind == EpisodeCardKind.Wrap);
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Ready();
            DropKeyboard();
            Press(Cards.Buttons[1]); // keep watching
            Assert.IsTrue(button.gameObject.activeSelf);
            var seen = new HashSet<string>();
            for (int i = 0; i < 10 && (i == 0 || _root.Sets.ActiveSetId != home); i++)
            {
                button.onClick.Invoke();
                yield return null;
                Assert.IsTrue(seen.Add(_root.Sets.ActiveSetId));
                var here = _root.ActiveSim;
                var booth = here.Office.Objects.FirstOrDefault(o => o.Type == OfficeObject.ConfessionBooth);
                if (booth == null || _root.Sets.ActiveSetId == home)
                    continue;
                Assert.AreNotSame(sim, here);
                here.EarlySocialHook = false;
                here.Brain = _ => Decision.Idle;
                foreach (var each in here.Agents)
                    each.Execute(Decision.Idle);
                yield return new WaitForSecondsRealtime(3f); // whoever was talking has finished
                here.Agents[0].Position = booth.UsePoint;
                here.Agents[0].Execute(Decision.GoTo(booth));
                for (float until = Time.realtimeSinceStartup + 15f; !_root.CloseUp.Active && Time.realtimeSinceStartup < until;)
                {
                    if (_root.CloseUp.Overlay.PromptVisible)
                        _root.CloseUp.Overlay.Prompt.GetComponent<Button>().onClick.Invoke();
                    yield return null;
                }
                Assert.IsTrue(_root.CloseUp.Active, "no close-up in " + _root.Sets.ActiveSetId);
                _root.CloseUp.Leave();
            }
            Assert.AreEqual(home, _root.Sets.ActiveSetId);
            Assert.AreSame(sim, _root.ActiveSim);
            Assert.AreEqual(PlayableSets(), seen.Count, "a set is missing from the round");
        }

        // The sets with data, and the test office.
        static int PlayableSets() => Resources.LoadAll<TextAsset>("Data/sets").Length + 1;

        // What the keys do in the game behind the cards.
        (string set, string look, int style, bool paused, int speed) Behind() =>
            (_root.Sets.ActiveSetId, _root.Hud.LookText, _root.Styles.CurrentIndex, _root.Loop.State == RunState.Paused, Episode.Sim.Clock.SpeedIndex);

        [UnityTest]
        public IEnumerator EveryCardHasAKeyThatDoesNothingElse()
        {
            _root.Episode.Begin();
            yield return Ready();
            var before = Behind();
            // X skips, and the last Next is a Space: neither may reach the game, where Space stops the clock.
            yield return Tap(Key.X);
            Assert.IsNull(Episode.Card);
            Assert.AreEqual(1, Episode.Sim.Clock.SpeedIndex);
            for (int i = 0; i < 3; i++)
            {
                if (i > 0)
                {
                    yield return Scene();
                    _root.Episode.Begin();
                    Episode.SkipOpening();
                }
                RunTo(() => Episode.Card?.Kind == EpisodeCardKind.Choice);
                yield return Ready();
                before = Behind();
                yield return Tap(new[] { Key.Digit1, Key.Digit2, Key.Numpad3 }[i]);
                Assert.AreEqual((EpisodeChoice)(i + 1), Episode.Choice);
                Assert.AreEqual(before, Behind());
                yield return Ready();
                yield return Tap(Key.Space);
                Assert.IsNull(Episode.Card);
                Assert.AreEqual(1, Episode.Sim.Clock.SpeedIndex, "the Space that closed the card also stopped the clock");
                Assert.AreEqual(before.look, _root.Hud.LookText);
            }
            RunTo(() => Episode.Card?.Kind == EpisodeCardKind.Wrap);
            yield return Ready();
            before = Behind();
            foreach (var key in new[] { Key.Space, Key.Enter, Key.Digit1, Key.Digit2, Key.X, Key.O, Key.G })
                yield return Tap(key);
            Assert.AreEqual(EpisodeCardKind.Wrap, Cards.Shown.Kind);
            Assert.AreEqual(before, Behind());
            Assert.IsFalse(_root.Hud.Canvas.enabled, "the clock shows around the wrap");
            yield return Tap(Key.K);
            Assert.IsFalse(_root.Episode.Running);
            Assert.IsTrue(_root.Hud.Canvas.enabled);
        }

        [UnityTest]
        public IEnumerator ThePauseMenuKnowsItIsAnEpisodeAndLeadsBackToTheTitle()
        {
            IEnumerator FromPause(Func<UnityEngine.UI.Button> button)
            {
                _root.Loop.Pause();
                yield return new WaitForSecondsRealtime(0.4f);
                DropKeyboard();
                Press(button());
                yield return null;
                yield return null;
                _root = Object.FindFirstObjectByType<GameRoot>();
            }

            _root.Episode.Begin();
            Episode.SkipOpening();
            yield return FromPause(() => _root.Shell.NewDayButton);
            Assert.IsTrue(_root.Episode.Running, "New day left the episode");
            Assert.AreEqual(EpisodeCardKind.Title, Cards.Shown.Kind);
            yield return FromPause(() => _root.Shell.TitleButton);
            Assert.AreEqual(RunState.Title, _root.Loop.State);
            Assert.IsTrue(_root.Shell.TitleVisible);
            Assert.IsFalse(_root.Episode.Running);
            _root.Loop.StartRun();
            yield return FromPause(() => _root.Shell.NewDayButton);
            Assert.IsTrue(_root.Loop.IsPlaying);
            Assert.IsFalse(_root.Episode.Running, "New day in free play started an episode");
        }

        [UnityTest]
        public IEnumerator MovesLeftFollowsAMoveMadeWhileTheClockStandsStill()
        {
            _root.Episode.Begin();
            Episode.SkipOpening();
            RunTo(() => Episode.Phase == EpisodePhase.Midday);
            yield return null;
            StringAssert.Contains("Moves left: 2", _root.Episode.Bar.Text);
            Episode.Sim.Clock.SetSpeed(0);
            _root.Producer.SetOpen(true);
            _root.Producer.Choose(ProducerMove.PlantRumour);
            _root.Producer.Pick(Episode.Sim.Agents[0]);
            _root.Producer.Pick(Episode.Sim.Agents[1]);
            _root.Producer.Ask();
            yield return null;
            yield return null;
            StringAssert.Contains("Moves left: 1", _root.Episode.Bar.Text);
        }

        // At the fastest speed, with a card coming up in the middle of it.
        [UnityTest]
        public IEnumerator WhoToldWhomCanBeReadAtThreeTimesTheSpeedAndWaitsBehindACard()
        {
            const System.Reflection.BindingFlags hidden = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            _root.Episode.Begin();
            Episode.SkipOpening();
            // Someone is in the booth when this starts, and a cut to them would hide the line. Not saved, so whoever uses this Editor keeps their setting.
            typeof(ConfessionCloseUp).GetProperty("PersistSettings", hidden).SetValue(_root.CloseUp, false);
            _root.CloseUp.Mode = ConfessionCamera.Ask;
            RunTo(() => Episode.Phase == EpisodePhase.Midday);
            var sim = Episode.Sim;
            var secret = Episode.Tape.Secret;
            foreach (var agent in sim.Agents)
                typeof(AgentSim).GetField("QuietUntil", hidden).SetValue(agent, float.MaxValue); // or someone might tell someone else meanwhile
            sim.Clock.SetSpeed(3);
            _root.Producer.Choose(ProducerMove.PlantRumour);
            _root.Producer.Pick(sim.Agents[0]);
            _root.Producer.Pick(sim.Agents[1]);
            _root.Producer.Ask();
            var whom = sim.Agents.First(a => a.Id != secret.Owner && a.Id != secret.About && !secret.KnownBy(a.Id));
            typeof(Secrets).GetMethod("Confide", hidden).Invoke(sim.Secrets, new object[] { secret, Episode.Owner, whom, null });
            var note = _root.Episode.Note;
            yield return null;
            yield return null;
            Assert.IsTrue(note.Showing);
            Assert.AreEqual($"{CastNames.Of(Episode.Owner)} told {CastNames.Of(whom)}.", note.Text);
            Rect On(Component of)
            {
                var corners = new Vector3[4];
                ((RectTransform)of.transform).GetWorldCorners(corners);
                return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            }
            foreach (string panel in new[] { "StatusBar", EpisodeBar.Name, "SetButton", "Producer/Result", "Producer/ProducerButton" })
            {
                var other = _root.Hud.transform.Find(panel);
                Assert.IsNotNull(other, panel);
                Assert.IsFalse(other.gameObject.activeInHierarchy && On(note).Overlaps(On(other)), "it is over " + panel);
            }
            float shown = 0f, behind = Time.realtimeSinceStartup + 1f;
            for (; Time.realtimeSinceStartup < behind; shown += Time.unscaledDeltaTime)
                yield return null;
            typeof(Episode).GetMethod("Show", hidden).Invoke(Episode, new object[] { LongestChoice() });
            Assert.IsFalse(note.Showing, "it is up with the card for a frame");
            float until = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < until)
            {
                yield return null;
                Assert.IsFalse(note.Showing, "it is up behind a card");
            }
            typeof(Episode).GetMethod("NextCard", hidden).Invoke(Episode, null);
            Assert.IsNull(Episode.Card);
            yield return null;
            yield return null;
            Assert.IsTrue(note.Showing, "the card took its time away");
            until = Time.realtimeSinceStartup + 10f;
            for (; note.Showing; shown += Time.unscaledDeltaTime)
            {
                Assert.Less(Time.realtimeSinceStartup, until, "it never goes");
                yield return null;
            }
            Assert.That(shown, Is.InRange(EpisodeNote.Seconds - 0.3f, EpisodeNote.Seconds + 0.5f));
        }

        /// <summary>Looks at every frame as it is drawn: is the line up, and may it be. After everything else, or it would see the frame half done.</summary>
        [DefaultExecutionOrder(32000)]
        sealed class NoteWatch : MonoBehaviour
        {
            public GameRoot Root;
            public float Shown;
            public string Wrong = "";

            void LateUpdate()
            {
                if (!Root.Episode.Note.Showing)
                    return;
                Shown += Time.unscaledDeltaTime;
                if (!Root.Loop.IsPlaying || Root.Shell.PauseVisible || Root.Shell.SettingsVisible)
                    Wrong += "behind a menu. ";
                if (Root.CloseUp.Active)
                    Wrong += "over the close-up. ";
            }
        }

        [UnityTest]
        public IEnumerator WhoToldWhomWaitsBehindPauseSettingsAndTheCloseUp()
        {
            var was = _root.CloseUp.Mode;
            try
            {
                _root.Episode.Begin();
                Episode.SkipOpening();
                _root.CloseUp.Mode = ConfessionCamera.Ask;
                RunTo(() => Episode.Sim.Secrets.InBooth.Count > 0);
                Episode.Sim.Clock.SetSpeed(0);
                var note = _root.Episode.Note;
                var watch = new GameObject("Note Watch").AddComponent<NoteWatch>();
                watch.Root = _root;
                note.Show("Dave told Clara.");
                yield return new WaitForSecondsRealtime(0.5f);
                Assert.IsTrue(note.Showing);

                _root.Loop.Pause();
                yield return new WaitForSecondsRealtime(0.8f);
                _root.Shell.OpenSettings(true);
                yield return new WaitForSecondsRealtime(0.8f);
                Assert.IsTrue(_root.Shell.SettingsVisible);
                _root.Shell.OpenSettings(false);
                yield return new WaitForSecondsRealtime(0.8f);
                _root.Loop.Resume();
                yield return new WaitForSecondsRealtime(0.8f);
                Assert.IsTrue(note.Showing, "the menu took its time away");

                _root.CloseUp.Mode = ConfessionCamera.Always;
                yield return new WaitForSecondsRealtime(0.5f);
                Assert.IsTrue(_root.CloseUp.Active, "it never cut to the booth");
                yield return new WaitForSecondsRealtime(1f);
                _root.CloseUp.Leave();
                yield return null;
                yield return null;
                Assert.IsTrue(note.Showing, "the close-up took its time away");
                float until = Time.realtimeSinceStartup + 10f;
                while (note.Showing)
                {
                    Assert.Less(Time.realtimeSinceStartup, until, "it never goes");
                    yield return null;
                }
                Assert.AreEqual("", watch.Wrong);
                Assert.That(watch.Shown, Is.InRange(EpisodeNote.Seconds - 0.3f, EpisodeNote.Seconds + 0.5f));
            }
            finally
            {
                _root.CloseUp.Mode = was;
            }
        }

        [UnityTest]
        public IEnumerator TwoWhoWhisperLeanInUntilTheyWalkAway()
        {
            yield return null;
            _root.Episode.Begin();
            Episode.SkipOpening();
            Episode.Sim.Clock.SetSpeed(0);
            var two = _root.AgentViews.Take(2).ToList();
            foreach (var view in two)
                view.Agent.Execute(Decision.Idle); // on their feet, and not on the way anywhere
            // The office episode is the Velvet cast. Primitives still report their own lean.
            var upright = new Dictionary<AgentView, float>();
            float Lean(AgentView view)
            {
                if (view.Visual is PrimitiveCharacter primitive)
                    return primitive.Motion.Lean;
                var body = ((Component)view.Visual).GetComponentsInChildren<Transform>(true).First(t => t.name == "Body");
                float x = body.localEulerAngles.x;
                if (x > 180f) x -= 360f;
                if (!upright.ContainsKey(view))
                    upright[view] = x;
                return x - upright[view];
            }
            void Whisper(float seconds)
            {
                two[0].Whisper(two[1].Agent, seconds);
                two[1].Whisper(two[0].Agent, seconds);
            }
            void Check(bool leaning, string when)
            {
                foreach (var view in two)
                    Assert.AreEqual(leaning, Lean(view) > (leaning ? 4f : 3f), $"{view.Agent.Name} {when}: {Lean(view)}");
            }
            yield return new WaitForSecondsRealtime(0.5f);
            Check(false, "before");
            Whisper(1.2f);
            yield return new WaitForSecondsRealtime(0.8f);
            Check(true, "whispering");
            yield return new WaitForSecondsRealtime(1.2f);
            Check(false, "when the time is up");

            Whisper(30f);
            yield return new WaitForSecondsRealtime(0.8f);
            Check(true, "whispering again");
            var sim = Episode.Sim;
            two[1].Agent.Execute(Decision.GoTo(sim.Office.Objects.OrderByDescending(o => Vector2.Distance(o.UsePoint, two[1].Agent.Position)).First()));
            Assert.AreEqual(AgentState.Walking, two[1].Agent.State);
            yield return new WaitForSecondsRealtime(0.8f);
            Check(false, "after one of them walked away");
        }

        [UnityTest]
        public IEnumerator TheBoothWaitsBehindACard()
        {
            var was = _root.CloseUp.Mode;
            try
            {
                _root.Episode.Begin();
                Episode.SkipOpening();
                _root.CloseUp.Mode = ConfessionCamera.Always;
                RunTo(() => Episode.Sim.Secrets.InBooth.Count > 0);
                // A card comes up while they are still in there.
                typeof(Episode).GetMethod("Show", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(Episode, new object[] { LongestChoice() });
                float until = Time.realtimeSinceStartup + 2f;
                while (Time.realtimeSinceStartup < until)
                {
                    yield return null;
                    Assert.IsFalse(_root.CloseUp.Active, "it cut to the booth behind a card");
                    Assert.IsFalse(_root.CloseUp.Overlay.Prompt.gameObject.activeInHierarchy, "the booth prompt is up behind a card");
                }
            }
            finally
            {
                _root.CloseUp.Mode = was;
            }
        }

        [UnityTest]
        public IEnumerator PlayAgainIsAnotherEpisodeWithANewSeed()
        {
            _root.Episode.Begin();
            Episode.SkipOpening();
            RunTo(() => Episode.Card?.Kind == EpisodeCardKind.Wrap);
            int seed = _root.RunSeed;
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Ready();
            DropKeyboard();
            Press(Cards.Buttons[0]);
            yield return null;
            yield return null;
            _root = Object.FindFirstObjectByType<GameRoot>();
            Assert.AreNotEqual(seed, _root.RunSeed);
            Assert.IsTrue(_root.Episode.Running);
            Assert.AreEqual(EpisodeCardKind.Title, Cards.Shown.Kind);
            Assert.AreEqual(0, Episode.Steps);
            Assert.AreEqual(0, _root.Audio.PlayedCount, "it started with the free play sting");
            Assert.AreEqual(0, _root.Vfx.transform.Find("Confetti").GetComponent<ParticleSystem>().particleCount, "confetti over the first card");
        }

        [UnityTest]
        public IEnumerator PeopleMoveAsSmoothlyAtThreeTimesTheSpeedAsInFreePlay()
        {
            // How much longer or shorter one frame's walk is than the last one's, on average, for someone crossing the room.
            float jerk = 0f, length = 0f;
            IEnumerator Walk()
            {
                Time.captureDeltaTime = 1f / 60f;
                var sim = _root.ActiveSim;
                sim.EarlySocialHook = false;
                sim.Brain = _ => Decision.Idle;
                sim.Clock.SetSpeed(3);
                var view = _root.AgentViews[0];
                foreach (var agent in sim.Agents)
                    agent.Execute(Decision.Idle);
                var far = sim.Office.Objects.OrderByDescending(o => Vector2.Distance(o.UsePoint, view.Agent.Position)).First();
                view.Agent.Execute(Decision.GoTo(far));
                yield return null;
                var steps = new List<float>();
                Vector3 last = view.transform.position;
                for (int i = 0; i < 600 && view.Agent.State == AgentState.Walking; i++)
                {
                    yield return null;
                    steps.Add(Vector3.Distance(view.transform.position, last));
                    last = view.transform.position;
                }
                steps = steps.Skip(10).Take(steps.Count - 20).ToList();
                Assert.Greater(steps.Count, 20, "the walk was too short to tell");
                length = steps.Average();
                jerk = steps.Zip(steps.Skip(1), (a, b) => Mathf.Abs(a - b)).Average() / length;
            }

            _root.Loop.StartRun();
            yield return Walk();
            float freeJerk = jerk, freeLength = length;
            Time.captureDeltaTime = 0f;
            yield return Scene();
            _root.Episode.Begin();
            Episode.SkipOpening();
            yield return Walk();
            TestContext.WriteLine($"free play: {freeJerk:P2} of {freeLength:0.0000} a frame; episode: {jerk:P2} of {length:0.0000}");
            Assert.AreEqual(freeLength, length, freeLength * 0.1f, "not the same speed");
            Assert.Less(jerk, freeJerk + 0.03f);
        }
    }
}
