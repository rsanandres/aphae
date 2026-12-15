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
using Object = UnityEngine.Object;

namespace Aphae.Tests
{
    /// <summary>The episode in the real game: the title, the cards and their buttons, the room behind them, and what comes after.</summary>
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

        void CheckLayout()
        {
            var card = Cards.Shown;
            Canvas.ForceUpdateCanvases();
            Assert.Less(Cards.Panel.rect.width, Hud.ReferenceWidth - 10f, $"{card.Kind} is too wide");
            Assert.Less(Cards.Panel.rect.height, Hud.ReferenceHeight - 10f, $"{card.Kind} is too high");
            foreach (var label in Cards.GetComponentsInChildren<TMP_Text>())
            {
                label.ForceMeshUpdate();
                Assert.IsFalse(label.isTextOverflowing, $"{card.Kind} cuts off: {label.text}");
                Assert.GreaterOrEqual(label.fontSize, 9f, label.text); // 18 pixels at 1280x720
                Assert.LessOrEqual(label.textBounds.size.y, label.rectTransform.rect.height + 2f, $"{card.Kind} runs on: {label.text}");
            }
        }

        [UnityTest]
        public IEnumerator EnterPlaysTheEpisodeAndAnyOtherKeyPlaysFree()
        {
            Assert.IsTrue(_root.Shell.TitleVisible);
            Assert.IsFalse(_root.Episode.Running);
            yield return Tap(Key.Enter);
            Assert.IsTrue(_root.Episode.Running);
            Assert.IsTrue(_root.Loop.IsPlaying);
            Assert.AreEqual(EpisodeCardKind.Title, Cards.Shown.Kind, "the same press went through to the card");
            yield return Scene();
            yield return Tap(Key.F);
            Assert.IsTrue(_root.Loop.IsPlaying);
            Assert.IsFalse(_root.Episode.Running);
            Assert.IsFalse(Cards.Canvas.enabled);
            Assert.AreEqual("", _root.Episode.Bar.Text);
        }

        [UnityTest]
        public IEnumerator TheOpeningHoldsTheClockAndTheKeysAndCanBeSkipped()
        {
            yield return null;
            Press(_root.Shell.EpisodeButton);
            Assert.AreEqual(EpisodeCardKind.Title, Cards.Shown.Kind);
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
                CheckLayout();
                yield return Tap(Key.Space);
            }
            CollectionAssert.AreEqual(new[] { EpisodeCardKind.Title, EpisodeCardKind.Intro }, kinds);
            Assert.AreEqual(start, Episode.Sim.Clock.GameMinutes);
            yield return Ready();
            yield return new WaitForSecondsRealtime(0.4f); // the title has faded from over it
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
            CheckLayout();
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
                CheckLayout();
                seen.Add(Cards.Shown.Kind);
                yield return Ready();
                Press(Cards.Buttons[0]);
            }
            Assert.IsTrue(seen.Contains(EpisodeCardKind.Headline));
            CheckLayout();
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
            yield return Tap(Key.O);
            Assert.IsTrue(_root.Sets.IsOffice);
            yield return Tap(Key.O);
            Assert.AreSame(sim, _root.ActiveSim, "the set came back with another simulation");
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
