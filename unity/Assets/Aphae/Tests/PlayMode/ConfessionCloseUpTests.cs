using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Aphae.Tests
{
    /// <summary>
    /// The confession close-up in the running game. Every frame is a sixtieth
    /// of a second whatever the machine, so a seed gives the same run.
    /// </summary>
    public class ConfessionCloseUpTests
    {
        const string ModeKey = "aphae.confession_camera", PaperKey = "aphae.look.studio";
        const int Seed = 7;

        GameRoot _root;
        Simulation _sim;
        GalleryKeyboard _keys;
        InputTestFixture _fixture;
        Mouse _mouse;
        InputSettings.BackgroundBehavior _background;
        InputSettings.EditorInputBehaviorInPlayMode _editorInput;
        bool _hadMode, _hadPaper;
        int _mode, _vsync;
        string _paper;

        ConfessionCloseUp CloseUp => _root.CloseUp;
        ObserverCameraModel Model => _root.CameraRig.Model;

        [UnitySetUp]
        public IEnumerator Load()
        {
            _hadMode = PlayerPrefs.HasKey(ModeKey);
            _mode = PlayerPrefs.GetInt(ModeKey, 0);
            _hadPaper = PlayerPrefs.HasKey(PaperKey);
            _paper = PlayerPrefs.GetString(PaperKey, "");
            PlayerPrefs.DeleteKey(ModeKey);
            PlayerPrefs.DeleteKey(PaperKey);
            _vsync = QualitySettings.vSyncCount;
            QualitySettings.vSyncCount = 0;
            Time.captureDeltaTime = 1f / 60f;
            yield return Start(Seed);
        }

        [TearDown]
        public void Reset()
        {
            Time.captureDeltaTime = 0f;
            Time.timeScale = 1f;
            QualitySettings.vSyncCount = _vsync;
            if (_mouse != null)
            {
                InputSystem.RemoveDevice(_mouse);
                InputSystem.settings.backgroundBehavior = _background;
                InputSystem.settings.editorInputBehaviorInPlayMode = _editorInput;
            }
            _mouse = null;
            if (_fixture != null)
                _fixture.TearDown();
            _fixture = null;
            if (_keys != null)
                Object.Destroy(_keys.gameObject);
            if (_hadMode) PlayerPrefs.SetInt(ModeKey, _mode); else PlayerPrefs.DeleteKey(ModeKey);
            if (_hadPaper) PlayerPrefs.SetString(PaperKey, _paper); else PlayerPrefs.DeleteKey(PaperKey);
        }

        // --- Setting up ---

        IEnumerator Start(int seed)
        {
            yield return SceneManager.LoadSceneAsync("Office");
            _root = Object.FindFirstObjectByType<GameRoot>();
            ShowSet(PlayableSetDefinition.Load("studio"), seed);
        }

        // Put a set on screen with a known seed, from its data alone.
        void ShowSet(PlayableSetDefinition set, int seed)
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            var sims = (Dictionary<string, Simulation>)typeof(PlayableSetController).GetField("_sims", hidden).GetValue(_root.Sets);
            sims[set.id] = PlayableSetBuilder.CreateSimulation(set, seed);
            typeof(PlayableSetController).GetField("_definition", hidden).SetValue(_root.Sets, set);
            _root.Sets.Activate(set.id);
            _sim = _root.ActiveSim;
            Assert.AreSame(sims[set.id], _sim);
        }

        void UseKeyboard()
        {
            _fixture = new InputTestFixture();
            _fixture.Setup();
            _keys = new GameObject("Test Keyboard").AddComponent<GalleryKeyboard>();
            _keys.Device = InputSystem.AddDevice<Keyboard>();
        }

        IEnumerator Tap(Key key)
        {
            _keys.State = new KeyboardState(key);
            yield return null;
            _keys.State = new KeyboardState();
            yield return null;
        }

        void UseMouse()
        {
            var settings = InputSystem.settings;
            _background = settings.backgroundBehavior;
            _editorInput = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            _mouse = InputSystem.AddDevice<Mouse>();
        }

        IEnumerator Point(Vector2 at, bool down)
        {
            _mouse.MakeCurrent();
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = at }.WithButton(MouseButton.Left, down));
            yield return Frames(3);
        }

        static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++)
                yield return null;
        }

        static IEnumerator Until(Func<bool> done, float seconds, string what)
        {
            for (float t = 0f; !done(); t += Time.deltaTime)
            {
                Assert.Less(t, seconds, what);
                yield return null;
            }
        }

        // A free spot for a booth in the old office, which has none of its own.
        static readonly Vector2 OfficeBooth = new Vector2(140f, 48f);

        static OfficeObject Booth(Simulation sim) => sim.Office.Objects.First(o => o.Type == OfficeObject.ConfessionBooth);
        AgentSim Agent(string id) => _sim.Agents.First(a => a.Id == id);

        // Nobody decides anything, so only what the test asks for happens.
        void Quiet()
        {
            _sim.EarlySocialHook = false;
            _sim.Brain = _ => Decision.Idle;
        }

        IEnumerator Confess(string id)
        {
            var agent = Agent(id);
            agent.Position = Booth(_sim).UsePoint;
            agent.Execute(Decision.GoTo(Booth(_sim)));
            yield return Until(() => _sim.Secrets.InBooth.Any(c => c.Agent == agent), 5f, id + " never sat down");
        }

        IEnumerator Play(ConfessionCamera mode)
        {
            CloseUp.Mode = mode;
            _root.Loop.StartRun();
            Quiet();
            Model.Snap();
            yield return Frames(30);
        }

        IEnumerator InCloseUp(string id = "alice")
        {
            yield return Play(ConfessionCamera.Always);
            yield return Confess(id);
            yield return null;
            Assert.IsTrue(CloseUp.Active, "Always cut did not cut");
        }

        // Everything that makes up the player's view.
        sealed class View
        {
            public float Yaw, Pitch, Distance, TargetYaw, TargetPitch, TargetDistance, FieldOfView;
            public Vector3 Focus, TargetFocus, Position;
            public Quaternion Rotation;
            public bool Following;

            public static View Of(GameRoot root)
            {
                var m = root.CameraRig.Model;
                var camera = root.CameraRig.Camera;
                return new View
                {
                    Yaw = m.Yaw, Pitch = m.Pitch, Distance = m.Distance, Focus = m.Focus,
                    TargetYaw = m.TargetYaw, TargetPitch = m.TargetPitch, TargetDistance = m.TargetDistance, TargetFocus = m.TargetFocus,
                    Following = m.IsFollowing, FieldOfView = camera.fieldOfView,
                    Position = camera.transform.position, Rotation = camera.transform.rotation,
                };
            }

            public void AssertSame(View now, string when)
            {
                const float tiny = 0.001f;
                Assert.AreEqual(TargetYaw, now.TargetYaw, tiny, when + ": target yaw");
                Assert.AreEqual(TargetPitch, now.TargetPitch, tiny, when + ": target pitch");
                Assert.AreEqual(TargetDistance, now.TargetDistance, tiny, when + ": target distance");
                Assert.Less(Vector3.Distance(TargetFocus, now.TargetFocus), tiny, when + ": target focus");
                Assert.AreEqual(Yaw, now.Yaw, tiny, when + ": yaw");
                Assert.AreEqual(Pitch, now.Pitch, tiny, when + ": pitch");
                Assert.AreEqual(Distance, now.Distance, tiny, when + ": distance");
                Assert.Less(Vector3.Distance(Focus, now.Focus), tiny, when + ": focus");
                Assert.AreEqual(Following, now.Following, when + ": following");
                Assert.AreEqual(FieldOfView, now.FieldOfView, tiny, when + ": field of view");
                Assert.Less(Vector3.Distance(Position, now.Position), 0.01f, when + ": the camera itself");
                Assert.Less(Quaternion.Angle(Rotation, now.Rotation), 0.1f, when + ": the camera's aim");
            }
        }

        void AssertFaceOn(string when)
        {
            var subject = CloseUp.Subject;
            var camera = _root.CameraRig.Camera.transform;
            Assert.Less(Vector3.Dot(camera.forward, subject.transform.forward), -0.99f, when + ": not looking them in the face");
            Vector3 anchor = _root.CameraRig.Camera.WorldToViewportPoint(subject.Visual.BubbleAnchor.position);
            Assert.AreEqual(0.5f, anchor.x, 0.05f, when);
            Assert.That(anchor.y, Is.InRange(0.75f, 1f), when);
        }

        void AssertNormal(string when)
        {
            Assert.IsFalse(CloseUp.Active, when + ": still in the close-up");
            Assert.AreEqual(0, CloseUp.Clearing.HiddenCount, when + ": something is still hidden");
            foreach (var renderer in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                Assert.IsFalse(renderer.forceRenderingOff, when + ": " + renderer.name + " was not put back");
            foreach (var layer in new Component[] { _root.Labels, _root.Bubbles, _root.Floating, _root.Inspector })
                Assert.AreEqual(1f, layer.GetComponent<CanvasGroup>().alpha, when + ": " + layer.name);
        }

        // --- Getting in ---

        [UnityTest]
        public IEnumerator AskIsTheDefaultAndCutsInOnlyWhenTheButtonIsClicked()
        {
            Assert.AreEqual(ConfessionCamera.Ask, CloseUp.Mode);
            yield return Play(CloseUp.Mode);
            Assert.IsFalse(CloseUp.Overlay.PromptVisible);
            string secret = _sim.Secrets.Say(_sim.Secrets.HiddenBy(Agent("bob")));
            yield return Confess("bob");
            yield return Frames(30);
            Assert.IsFalse(CloseUp.Active, "nobody asked for it");
            Assert.IsTrue(CloseUp.Overlay.PromptVisible);
            Assert.AreEqual("Confession in the booth", CloseUp.Overlay.Prompt.GetComponentInChildren<TMPro.TMP_Text>().text);
            StringAssert.DoesNotContain(secret, CloseUp.Overlay.Prompt.GetComponentInChildren<TMPro.TMP_Text>().text);

            var view = View.Of(_root);
            Assert.AreEqual("ConfessionPrompt", TopHit(Centre(CloseUp.Overlay.Prompt)).name, "a click there has to stop at the button");
            ClickPrompt();
            yield return null;
            Assert.IsTrue(CloseUp.Active);
            Assert.AreSame(Agent("bob"), CloseUp.Subject.Agent);
            Assert.IsFalse(CloseUp.Overlay.PromptVisible);
            Assert.IsNull(_root.Selection.Selected, "the click reached the world");
            AssertFaceOn("clicked");

            yield return Until(() => _sim.Secrets.InBooth.Count == 0, 30f, "never came out");
            yield return null;
            AssertNormal("over");
            view.AssertSame(View.Of(_root), "over");
            Assert.IsFalse(CloseUp.Overlay.PromptVisible);
        }

        [UnityTest]
        public IEnumerator TheButtonGoesAwayWhenTheConfessionEnds()
        {
            yield return Play(ConfessionCamera.Ask);
            yield return Confess("bob");
            yield return null;
            Assert.IsTrue(CloseUp.Overlay.PromptVisible);
            Agent("bob").Execute(Decision.Wander);
            yield return Frames(2);
            Assert.IsFalse(CloseUp.Overlay.PromptVisible);
            Assert.IsFalse(CloseUp.Overlay.CaptionVisible);
        }

        [UnityTest]
        public IEnumerator NeverMeansNothingButTheBubble()
        {
            yield return Play(ConfessionCamera.Never);
            var view = View.Of(_root);
            yield return Confess("bob");
            while (_sim.Secrets.InBooth.Count > 0)
            {
                Assert.IsFalse(CloseUp.Active || CloseUp.Overlay.PromptVisible || CloseUp.Overlay.CaptionVisible);
                yield return null;
            }
            view.AssertSame(View.Of(_root), "never");
        }

        [UnityTest]
        public IEnumerator TheChoiceIsSavedAndOfferedInSettings()
        {
            _root.Loop.StartRun();
            _root.Loop.Pause();
            _root.Shell.OpenSettings(true);
            yield return Until(() => _root.Shell.SettingsVisible, 3f, "settings never opened");
            var body = _root.Shell.transform.Find("Settings/Body");
            foreach (var (label, mode) in new[] { ("Never", ConfessionCamera.Never), ("Always cut", ConfessionCamera.Always), ("Ask", ConfessionCamera.Ask) })
            {
                body.Find("Button " + label).GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
                Assert.AreEqual(mode, CloseUp.Mode);
                foreach (string other in new[] { "Never", "Always cut", "Ask" })
                    Assert.AreEqual(other == label ? Palette.Teal : Palette.DarkGray, body.Find("Button " + other).GetComponent<UnityEngine.UI.Image>().color, other);
            }
            CloseUp.Mode = ConfessionCamera.Never;
            yield return Start(Seed);
            Assert.AreEqual(ConfessionCamera.Never, CloseUp.Mode, "forgotten on a new day");
        }

        // --- Getting back ---

        [UnityTest]
        public IEnumerator TheExactViewComesBackWithNobodyFollowed()
        {
            yield return Play(ConfessionCamera.Always);
            Model.SetView(33f, 28f, 14.5f, new Vector3(2f, 0.7f, -1f));
            Model.Snap();
            yield return Frames(30);
            var before = View.Of(_root);
            yield return Confess("alice");
            yield return null;
            Assert.IsTrue(CloseUp.Active);
            AssertFaceOn("in");
            Assert.Greater(Vector3.Distance(before.Position, _root.CameraRig.Camera.transform.position), 3f);
            yield return Until(() => !CloseUp.Active, 30f, "never cut back");
            AssertNormal("over");
            Assert.IsTrue(_sim.Secrets.Admissions.Count == 1);
            before.AssertSame(View.Of(_root), "the same frame");
            // Names are placed from the right view in the very frame of the cut, not one behind.
            yield return null;
            var emma = _root.ViewOf(Agent("emma"));
            var label = (RectTransform)_root.Labels.transform.Find("Label Emma");
            Assert.IsTrue(label.gameObject.activeInHierarchy, "the name is missing for a frame");
            Assert.Less(Vector2.Distance(label.position, _root.CameraRig.Camera.WorldToScreenPoint(emma.Visual.BubbleAnchor.position)), 12f, "the name is out of place for a frame");
            yield return Frames(5);
            before.AssertSame(View.Of(_root), "and after");
        }

        [UnityTest]
        public IEnumerator TheExactViewComesBackWhileFollowingSomeoneElse()
        {
            yield return Play(ConfessionCamera.Always);
            var emma = _root.ViewOf(Agent("emma"));
            _root.Selection.Select(emma);
            Model.Snap();
            yield return Frames(5);
            var before = View.Of(_root);
            Assert.IsTrue(before.Following);
            yield return Confess("alice");
            yield return null;
            Assert.IsTrue(CloseUp.Active);
            Assert.AreEqual(0f, _root.Inspector.GetComponent<CanvasGroup>().alpha, "the panel covers the shot");
            yield return Until(() => !CloseUp.Active, 30f, "never cut back");
            before.AssertSame(View.Of(_root), "over");
            Assert.AreSame(emma, _root.Selection.Selected);
            Assert.IsTrue(_root.Inspector.Visible);
            // Still following: they walk off and the view goes with them.
            Agent("emma").Execute(Decision.Wander);
            yield return Frames(120);
            Assert.Less(Vector3.Distance(Model.TargetFocus, emma.FocusPoint), 0.05f);
        }

        [UnityTest]
        public IEnumerator PulledAwayMidSentenceCutsBackAtOnceAndTheLineStaysReadable()
        {
            yield return Play(ConfessionCamera.Always);
            var before = View.Of(_root);
            yield return Confess("alice");
            var confession = _sim.Secrets.InBooth[0];
            yield return Until(() => CloseUp.Overlay.LineText == confession.Text, 10f, "the admission never showed");
            yield return Frames(30);
            Agent("alice").Execute(Decision.Wander);
            yield return null;
            AssertNormal("pulled away");
            Assert.IsFalse(confession.Said);
            before.AssertSame(View.Of(_root), "pulled away");
            float shown = 0.5f;
            for (; CloseUp.Overlay.CaptionVisible && shown < 60f; shown += Time.deltaTime)
            {
                Assert.AreEqual(confession.Text, CloseUp.Overlay.LineText);
                Assert.IsFalse(CloseUp.Active);
                yield return null;
            }
            Assert.AreEqual(CaptionQueue.ReadingSeconds(confession.Text), shown, 0.2f);
        }

        // --- Leaving ---

        static readonly string[] Ways =
        {
            "pan", "orbit", "zoom", "home key", "pan key", "follow", "select", "select the subject", "pause menu", "escape", "set button", "set key", "gallery",
        };

        [UnityTest]
        public IEnumerator EveryWayOfLeavingRestoresTheViewFirstAndNeverCutsBackIn([ValueSource(nameof(Ways))] string way)
        {
            yield return Play(ConfessionCamera.Always);
            Model.SetView(20f, 35f, 15f, new Vector3(1f, 0.6f, 0f));
            Model.Snap();
            yield return Frames(30);
            UseKeyboard();
            yield return Confess("alice");
            var confession = _sim.Secrets.InBooth[0];
            yield return Until(() => confession.Speaking, 10f, "never got to it");
            Assert.IsTrue(CloseUp.Active);
            Assert.IsTrue(CloseUp.Overlay.CaptionVisible);

            // What the same input does to the same view with no close-up in the way.
            var expected = new ObserverCameraModel(new Vector2(10.375f, 6f));
            expected.SetView(20f, 35f, 15f, new Vector3(1f, 0.6f, 0f));
            bool sameView = true;
            switch (way)
            {
                case "pan": Model.Pan(new Vector2(0.05f, 0.1f)); expected.Pan(new Vector2(0.05f, 0.1f)); break;
                case "orbit": Model.Orbit(25f, 5f); expected.Orbit(25f, 5f); break;
                case "zoom": Model.Zoom(1f); expected.Zoom(1f); break;
                case "home key": yield return Tap(Key.Home); expected.SetView(0f, 42f, 26f, new Vector3(0f, 0.9f, 0.1f)); break;
                case "pan key":
                    float x = Model.TargetFocus.x;
                    yield return Tap(Key.D);
                    Assert.Greater(Model.TargetFocus.x, x, "the pan was lost");
                    sameView = false;
                    break;
                case "follow": Model.Follow(() => new Vector3(2f, 0.5f, 2f)); sameView = false; break;
                case "select": _root.Selection.Select(_root.ViewOf(Agent("bob"))); sameView = false; break;
                case "select the subject": _root.Selection.Select(CloseUp.Subject); sameView = false; break;
                case "pause menu": _root.Loop.Pause(); break;
                case "escape": yield return Tap(Key.Escape); break;
                case "set button": _root.Hud.transform.Find("SetButton").GetComponent<UnityEngine.UI.Button>().onClick.Invoke(); sameView = false; break;
                case "set key": yield return Tap(Key.O); sameView = false; break;
                case "gallery": yield return Tap(Key.G); break;
            }
            AssertNormal(way);
            Assert.IsFalse(CloseUp.Overlay.CaptionVisible, "the caption goes too");
            Assert.AreEqual("", CloseUp.Captions.Text);
            if (sameView)
            {
                Assert.AreEqual(expected.TargetYaw, Model.TargetYaw, 0.001f);
                Assert.AreEqual(expected.TargetPitch, Model.TargetPitch, 0.001f);
                Assert.AreEqual(expected.TargetDistance, Model.TargetDistance, 0.001f);
                Assert.Less(Vector3.Distance(expected.TargetFocus, Model.TargetFocus), 0.001f);
            }
            if (way.StartsWith("select") || way == "follow")
            {
                Assert.IsTrue(Model.IsFollowing);
                Assert.AreEqual(20f, Model.TargetYaw, 0.001f);
                Assert.AreEqual(13f, Model.TargetDistance, 0.001f, "the usual follow distance");
                _root.Selection.Deselect();
                Model.Release();
                Assert.AreEqual(15f, Model.TargetDistance, 0.001f, "and back to the distance before the close-up");
            }
            if (way.StartsWith("set"))
            {
                Assert.AreEqual("velvet", _root.Sets.ActiveSetId);
                Assert.AreEqual(_root.Sets.ActiveDefinition.camera.defaultDistance, Model.Distance, 0.001f, "the new set's own view");
                Assert.AreEqual(0f, Model.Yaw, 0.001f);
                _root.Sets.Activate("studio");
                Quiet();
            }
            if (way == "escape")
            {
                Assert.IsTrue(_root.Loop.IsPlaying, "the first Escape only leaves the close-up");
            }
            if (way == "gallery")
            {
                Assert.IsFalse(_root.gameObject.activeInHierarchy);
                yield return Tap(Key.Escape);
                Assert.IsTrue(_root.gameObject.activeInHierarchy);
            }
            if (way == "pause menu")
            {
                _root.Loop.Resume();
                yield return null;
            }

            // Still in there, and nothing cuts back in by itself.
            Assert.AreEqual(1, _sim.Secrets.InBooth.Count, "the confession should still be going");
            while (_sim.Secrets.InBooth.Count > 0)
            {
                Assert.IsFalse(CloseUp.Active, "cut back in");
                yield return null;
            }
            if (way == "escape")
            {
                yield return Tap(Key.Escape);
                Assert.AreEqual(RunState.Paused, _root.Loop.State, "the next Escape opens the menu");
            }
        }

        [UnityTest]
        public IEnumerator LeavingWhileFollowingSomeoneKeepsFollowingThemFromTheSameView([Values("escape", "pause menu", "gallery")] string way)
        {
            yield return Play(ConfessionCamera.Always);
            Model.SetView(20f, 35f, 15f, new Vector3(1f, 0.6f, 0f));
            var emma = _root.ViewOf(Agent("emma"));
            _root.Selection.Select(emma);
            Model.Snap();
            UseKeyboard();
            yield return Frames(30);
            var before = View.Of(_root);
            Assert.IsTrue(before.Following);
            yield return Confess("alice");
            yield return Frames(30);
            Assert.IsTrue(CloseUp.Active);

            switch (way)
            {
                case "escape": yield return Tap(Key.Escape); break;
                case "pause menu": _root.Loop.Pause(); break;
                case "gallery": yield return Tap(Key.G); break;
            }
            AssertNormal(way);
            before.AssertSame(View.Of(_root), way);
            Assert.AreSame(emma, _root.Selection.Selected, way + " let go of them");
            if (way == "gallery")
            {
                Assert.IsFalse(_root.gameObject.activeInHierarchy);
                yield return Tap(Key.Escape);
                Assert.IsTrue(_root.gameObject.activeInHierarchy);
            }
            if (way == "pause menu")
                _root.Loop.Resume();
            yield return Frames(5);
            Assert.IsTrue(_root.Loop.IsPlaying);
            before.AssertSame(View.Of(_root), "back from " + way);
            Assert.AreSame(emma, _root.Selection.Selected);
            // The same person, still followed: they walk off and the view goes with them.
            Vector3 was = emma.FocusPoint;
            Agent("emma").Execute(Decision.Wander);
            yield return Frames(120);
            Assert.Greater(Vector3.Distance(was, emma.FocusPoint), 0.3f, "they never walked");
            Assert.Less(Vector3.Distance(Model.TargetFocus, emma.FocusPoint), 0.05f);
        }

        // A set change also moves the camera and lets go of the selection, and both of those leave too.
        // Here there is only the news that another simulation is on screen.
        [UnityTest]
        public IEnumerator AnotherSimulationOnScreenIsEnoughToLeave()
        {
            yield return Play(ConfessionCamera.Always);
            var before = View.Of(_root);
            yield return Confess("alice");
            yield return null;
            Assert.IsTrue(CloseUp.Active);
            CloseUp.Rebind(_root.Sim);
            AssertNormal("rebound");
            before.AssertSame(View.Of(_root), "rebound");
            Assert.IsFalse(CloseUp.Overlay.CaptionVisible);
            Assert.IsFalse(CloseUp.Overlay.PromptVisible);
        }

        [UnityTest]
        public IEnumerator AfterASetChangeNobodyWhoWasAlreadyInThereIsCutTo()
        {
            yield return Play(ConfessionCamera.Always);
            UseKeyboard();
            _keys.State = new KeyboardState(Key.D);
            yield return Frames(5);
            yield return Confess("alice");
            yield return Frames(5);
            Assert.IsFalse(CloseUp.Active, "cut in on a moving camera");
            string line = CloseUp.Overlay.LineText;

            // Round all the sets and back, with the pan key down all the while.
            foreach (string set in new[] { "velvet", "arcade", PlayableSetController.OfficeSetId, "studio" })
            {
                _keys.State = new KeyboardState(Key.D, Key.O);
                yield return null;
                _keys.State = new KeyboardState(Key.D);
                yield return Frames(5);
                Assert.AreEqual(set, _root.Sets.ActiveSetId);
                Assert.IsFalse(CloseUp.Active);
            }
            Assert.AreSame(_sim, _root.ActiveSim);
            Assert.AreEqual(1, _sim.Secrets.InBooth.Count, "still in there");

            _keys.State = new KeyboardState();
            for (int i = 0; i < 60; i++)
            {
                yield return null;
                Assert.IsFalse(CloseUp.Active, "cut in by itself after the set change");
            }
            Assert.IsTrue(CloseUp.Overlay.PromptVisible, "but they may look in");
            ClickPrompt();
            yield return null;
            Assert.IsTrue(CloseUp.Active);
            Assert.AreEqual(line, CloseUp.Overlay.LineText, "the line they are in the middle of");
        }

        [UnityTest]
        public IEnumerator GoingAwayAndBackLeavesNobodyOnTheListWhoHasLeftTheBooth()
        {
            yield return Play(ConfessionCamera.Always);
            yield return Confess("alice");
            yield return null;
            Assert.IsTrue(CloseUp.Active);
            Assert.AreEqual(1, VisitCount);

            _root.Sets.Activate(PlayableSetController.OfficeSetId);
            // Off screen, Alice finishes and Bob sits down. The close-up hears none of it.
            void Pass(Func<bool> done, string what)
            {
                for (int i = 0; !done(); i++)
                {
                    Assert.Less(i, 60 * 60, what);
                    _sim.Tick(1f / 60f);
                }
            }
            Pass(() => _sim.Secrets.InBooth.Count == 0, "Alice never came out");
            _root.Sets.Activate("studio");
            Assert.AreEqual(0, VisitCount, "Alice is still on the list");
            yield return Frames(2);
            Assert.IsFalse(CloseUp.Active || CloseUp.Overlay.PromptVisible);

            _root.Sets.Activate(PlayableSetController.OfficeSetId);
            Agent("bob").Position = Booth(_sim).UsePoint;
            Agent("bob").Execute(Decision.GoTo(Booth(_sim)));
            Pass(() => _sim.Secrets.InBooth.Count == 1, "Bob never sat down");
            _root.Sets.Activate("studio");
            _root.Sets.Activate("studio");
            Assert.AreEqual(1, VisitCount, "Bob, once");
            yield return Frames(30);
            Assert.IsFalse(CloseUp.Active, "Bob sat down before the set was on screen");
            Assert.IsTrue(CloseUp.Overlay.PromptVisible);
        }

        int VisitCount => ((ICollection)typeof(ConfessionCloseUp).GetField("_visits", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(CloseUp)).Count;

        [UnityTest]
        public IEnumerator FurnitureCanBeDraggedAgainAfterTheCloseUpWhereTheSetAllowsIt()
        {
            // Not in the Studio, before or after.
            yield return InCloseUp();
            CloseUp.Leave();
            Assert.IsFalse(_root.Drag.InputEnabled, "the Studio's furniture stays put");

            // In the old office it can.
            _root.Sim.Office.Place(OfficeObject.ConfessionBooth, OfficeBooth);
            _root.Sets.Activate(PlayableSetController.OfficeSetId);
            _sim = _root.ActiveSim;
            yield return Play(ConfessionCamera.Always);
            Assert.IsTrue(_root.Drag.InputEnabled);
            UseMouse();
            var camera = _root.CameraRig.Camera;
            ObjectView piece = null;
            Vector2 from = default, to = default, spot = default;
            foreach (var view in _root.Office.ObjectViews)
            {
                from = camera.WorldToScreenPoint(view.GetComponentInChildren<Collider>().bounds.center);
                if (view.Model.OccupantCount > 0 || view.Model.Type == OfficeObject.ConfessionBooth ||
                    _root.Drag.Pick(from) != view || _root.Selection.Pick(from) != null)
                    continue;
                foreach (var step in new[] { Vector2.right, Vector2.left, Vector2.up, Vector2.down })
                {
                    spot = FurnitureDrag.Resolve(_sim.Office, view.Model, view.Model.Position + step * 64f, out bool valid);
                    if (!valid || spot == view.Model.Position)
                        continue;
                    piece = view;
                    to = camera.WorldToScreenPoint(WorldSpace.ToUnity(spot));
                    break;
                }
                if (piece != null)
                    break;
            }
            Assert.IsNotNull(piece, "nothing here can be moved");
            Vector2 was = piece.Model.Position;

            yield return Confess(_sim.Agents[0].Id);
            yield return null;
            Assert.IsTrue(CloseUp.Active);
            Assert.IsFalse(_root.Drag.InputEnabled, "nothing to drag in a close-up");
            yield return Until(() => !CloseUp.Active, 30f, "never cut back");
            Assert.IsTrue(_root.Drag.InputEnabled, "dragging is still off");

            yield return Point(from, false);
            yield return Point(from, true);
            yield return Point(to, true);
            Assert.AreSame(piece, _root.Drag.Dragged);
            yield return Point(to, false);
            Assert.AreNotEqual(was, piece.Model.Position, "it did not move");
            Assert.AreEqual(spot, piece.Model.Position);
        }

        [UnityTest]
        public IEnumerator PauseSpeedAndLookKeysDoNotLeave()
        {
            yield return InCloseUp();
            UseKeyboard();
            foreach (var key in new[] { Key.Space, Key.Space, Key.Period, Key.Comma, Key.Digit2, Key.Digit1 })
            {
                yield return Tap(key);
                Assert.IsTrue(CloseUp.Active, key + " left the close-up");
            }
            yield return Tap(Key.Space);
            Assert.IsTrue(_sim.Clock.IsPaused);
            string line = CloseUp.Overlay.LineText;
            yield return Frames(60 * 20);
            Assert.IsTrue(CloseUp.Active);
            Assert.AreEqual(line, CloseUp.Overlay.LineText, "paused, so they are still saying it");
        }

        [UnityTest]
        public IEnumerator AfterLeavingTheButtonLetsThePlayerBackIn()
        {
            yield return InCloseUp();
            CloseUp.Leave();
            yield return null;
            Assert.IsTrue(CloseUp.Overlay.PromptVisible);
            ClickPrompt();
            yield return null;
            Assert.IsTrue(CloseUp.Active);
            Assert.IsTrue(CloseUp.Overlay.CaptionVisible, "the line they are in the middle of");
        }

        [UnityTest]
        public IEnumerator AlwaysCutWaitsWhileThePlayerIsMovingTheCamera()
        {
            yield return Play(ConfessionCamera.Always);
            UseKeyboard();
            _keys.State = new KeyboardState(Key.D);
            yield return Frames(5);
            yield return Confess("alice");
            yield return Frames(30);
            Assert.IsFalse(CloseUp.Active, "cut in on a moving camera");
            _keys.State = new KeyboardState();
            yield return Frames(30);
            Assert.IsTrue(CloseUp.Active);
        }

        [UnityTest]
        public IEnumerator AMouseClickOnTheButtonDoesNotReachTheWorld()
        {
            yield return Play(ConfessionCamera.Ask);
            yield return Confess("alice");
            yield return Frames(2);
            // Someone is selected, so a click that got through to the floor would let them go.
            var emma = _root.ViewOf(Agent("emma"));
            _root.Selection.Select(emma);
            yield return Frames(2);
            UseMouse();
            Vector2 at = Centre(CloseUp.Overlay.Prompt);
            yield return Point(at, false);
            Assert.IsTrue(EventSystem.current.IsPointerOverGameObject(), "the pointer is not over the button");
            yield return Point(at, true);
            Assert.AreSame(emma, _root.Selection.Selected, "the press let go of the person behind the button");
            Assert.IsFalse(CloseUp.Active, "a press alone is not a click");
            yield return Point(at, false);
            Assert.IsTrue(CloseUp.Active, "the click did not cut");
            Assert.AreSame(emma, _root.Selection.Selected);
        }

        // --- Where nothing may happen ---

        [UnityTest]
        public IEnumerator NothingOnTheTitleScreen()
        {
            CloseUp.Mode = ConfessionCamera.Always;
            Quiet();
            yield return Confess("alice");
            yield return Frames(10);
            Assert.AreEqual(RunState.Title, _root.Loop.State);
            Assert.IsFalse(CloseUp.Active || CloseUp.Overlay.PromptVisible || CloseUp.Overlay.CaptionVisible);
            _root.Loop.StartRun();
            yield return Frames(30);
            Assert.IsFalse(CloseUp.Active, "it began before the player did");
            Assert.IsTrue(CloseUp.Overlay.PromptVisible, "but they may look in");
        }

        [UnityTest]
        public IEnumerator NothingForASetThatIsNotOnScreen()
        {
            yield return Play(ConfessionCamera.Always);
            var hidden = _root.Sim; // the old office, with a booth put in it
            hidden.EarlySocialHook = false;
            hidden.Brain = _ => Decision.Idle;
            var booth = hidden.Office.Place(OfficeObject.ConfessionBooth, OfficeBooth);
            hidden.Agents[0].Position = booth.UsePoint;
            hidden.Agents[0].Execute(Decision.GoTo(booth));
            for (int i = 0; i < 300; i++)
            {
                hidden.Tick(Time.deltaTime);
                Assert.IsFalse(CloseUp.Active || CloseUp.Overlay.PromptVisible || CloseUp.Overlay.CaptionVisible);
                yield return null;
            }
            Assert.AreEqual(1, hidden.Secrets.InBooth.Count, "there was something to see");

            // Looking at that set finds them mid-way: offered, not cut to.
            _root.Sets.Activate(PlayableSetController.OfficeSetId);
            yield return Frames(30);
            Assert.IsFalse(CloseUp.Active);
            Assert.IsTrue(CloseUp.Overlay.PromptVisible);
            ClickPrompt();
            yield return Frames(2);
            AssertFaceOn("the old office");
            AssertFaceVisible("the old office");
            CloseUp.Leave();
            AssertNormal("the old office");
        }

        // --- The caption ---

        [UnityTest]
        public IEnumerator TheCaptionReplacesTheBubbleAndTheyGestureOnlyWhileTheyTalk()
        {
            yield return InCloseUp();
            var view = CloseUp.Subject;
            var rig = view.GetComponentInChildren<VelvetCharacter>();
            Assert.IsNotNull(rig);
            Transform arm = System.Array.Find(rig.GetComponentsInChildren<Transform>(), t => t.name == "ArmRight");
            // HipAnchor is never rotated, so a check on it cannot fail. Body is what a walk turns.
            Transform body = System.Array.Find(rig.GetComponentsInChildren<Transform>(), t => t.name == "Body");
            Assert.IsNotNull(body);
            Assert.AreEqual("Boo", CloseUp.Overlay.NameText);
            var bubble = _root.Bubbles.FrameFor(view);
            Assert.IsNotNull(bubble);
            Assert.IsFalse(bubble.gameObject.activeInHierarchy, "the line is on screen twice");
            Assert.AreEqual(_root.Bubbles.TextFor("Alice"), CloseUp.Overlay.LineText);

            yield return Frames(60);
            Quaternion planted = body.localRotation;
            Vector3 hips = view.transform.position;
            float swing = 0f, first = Angle(arm);
            for (int i = 0; i < 90; i++)
            {
                swing = Mathf.Max(swing, Mathf.Abs(Angle(arm) - first));
                Assert.Less(Quaternion.Angle(planted, body.localRotation), 1f, "the body turned while the caption played");
                Assert.Less(Vector3.Distance(hips, view.transform.position), 0.01f);
                yield return null;
            }
            Assert.Greater(swing, 10f, "sat still while talking");
            CloseUp.Leave();
            yield return null;
            Assert.IsTrue(_root.Bubbles.FrameFor(view).gameObject.activeInHierarchy, "the bubble comes back");
            yield return Until(() => _sim.Secrets.Admissions.Count == 1, 20f, "never said it");
            yield return Frames(2);
            Assert.IsFalse(rig.Speaking, "the line is over");
        }

        static float Angle(Transform limb) => Mathf.DeltaAngle(0f, limb.localEulerAngles.x);

        [UnityTest]
        public IEnumerator AtTheFastestSpeedEveryLineCanStillBeRead()
        {
            yield return Play(ConfessionCamera.Always);
            _sim.Clock.SetSpeed(3);
            var lines = new List<(string text, float seconds)>();
            var before = View.Of(_root);
            yield return Confess("alice");
            var confession = _sim.Secrets.InBooth[0];
            string opener = null;
            float t = 0f, cutBack = -1f;
            do
            {
                string text = CloseUp.Overlay.CaptionVisible ? CloseUp.Overlay.LineText : "";
                opener ??= text;
                if (lines.Count == 0 || lines[lines.Count - 1].text != text)
                    lines.Add((text, 0f));
                lines[lines.Count - 1] = (text, lines[lines.Count - 1].seconds + Time.deltaTime);
                if (!CloseUp.Active && cutBack < 0f)
                {
                    cutBack = t;
                    Assert.AreEqual(0, _sim.Secrets.InBooth.Count, "cut back early");
                    before.AssertSame(View.Of(_root), "cut back");
                }
                Assert.AreEqual(3, _sim.Clock.SpeedIndex, "the game was slowed down");
                t += Time.deltaTime;
                yield return null;
            }
            while (CloseUp.Overlay.CaptionVisible && t < 60f);

            Assert.AreEqual(2, lines.Count, string.Join(" | ", lines));
            Assert.AreEqual(confession.Text, lines[1].text);
            Assert.GreaterOrEqual(lines[0].seconds, CaptionQueue.ReadingSeconds(opener) - 0.1f);
            Assert.GreaterOrEqual(lines[1].seconds, CaptionQueue.ReadingSeconds(confession.Text) - 0.1f);
            Assert.AreEqual(5f, cutBack, 0.3f, "fifteen game seconds at three times the speed");
            Assert.Greater(t, cutBack + 1f, "the caption outlasts the close-up");
        }

        [UnityTest]
        public IEnumerator BackToBackAtTheFastestSpeedBothAdmissionsCanBeReadAndNoFaceGetsSomeoneElsesWords()
        {
            yield return Play(ConfessionCamera.Always);
            _sim.Clock.SetSpeed(3);
            var read = new Dictionary<string, float>();
            void Look()
            {
                if (CloseUp.Overlay.CaptionVisible)
                {
                    string text = CloseUp.Overlay.LineText;
                    read[text] = (read.TryGetValue(text, out float so) ? so : 0f) + Time.deltaTime;
                }
                if (CloseUp.Active)
                    Assert.AreEqual(CastNames.Of(CloseUp.Subject.Agent), CloseUp.Overlay.NameText);
            }
            var said = new List<string>();
            foreach (string id in new[] { "alice", "bob" })
            {
                Agent(id).Position = Booth(_sim).UsePoint;
                Agent(id).Execute(Decision.GoTo(Booth(_sim)));
                for (int i = 0; i < 30 && _sim.Secrets.InBooth.Count == 0; i++)
                {
                    yield return null;
                    Look();
                }
                said.Add(_sim.Secrets.InBooth[0].Text);
                while (_sim.Secrets.InBooth.Count > 0)
                {
                    yield return null;
                    Look();
                }
            }
            for (float t = 0f; CloseUp.Captions.Busy && t < 60f; t += Time.deltaTime)
            {
                yield return null;
                Look();
            }
            foreach (string text in said)
                Assert.GreaterOrEqual(read.TryGetValue(text, out float seconds) ? seconds : 0f, CaptionQueue.ReadingSeconds(text) - 0.1f, text);
        }

        [UnityTest]
        public IEnumerator TheButtonForTheNextOneSitsAboveACaptionStillBeingRead()
        {
            yield return Play(ConfessionCamera.Ask);
            _sim.Clock.SetSpeed(3);
            yield return Confess("alice");
            ClickPrompt();
            yield return Until(() => _sim.Secrets.InBooth.Count == 0, 20f, "never came out");
            yield return Confess("bob");
            yield return Frames(2);
            Assert.IsTrue(CloseUp.Overlay.CaptionVisible);
            Assert.IsTrue(CloseUp.Overlay.PromptVisible);
            var prompt = new Vector3[4];
            var caption = new Vector3[4];
            CloseUp.Overlay.Prompt.GetWorldCorners(prompt);
            CloseUp.Overlay.Caption.GetWorldCorners(caption);
            Assert.Greater(prompt[0].y, caption[1].y, "one covers the other");
        }

        // Out of the booth at the fastest speed, with what they said still up to be read.
        IEnumerator OutWithTheCaptionUp(string id)
        {
            _sim.Clock.SetSpeed(3);
            yield return Confess(id);
            if (!CloseUp.Active && CloseUp.Overlay.PromptVisible)
                ClickPrompt();
            string text = _sim.Secrets.InBooth[0].Text;
            yield return Until(() => _sim.Secrets.InBooth.Count == 0, 20f, id + " never came out");
            Assert.IsFalse(CloseUp.Active);
            Assert.IsTrue(CloseUp.Overlay.CaptionVisible);
            Assert.AreEqual(text, CloseUp.Overlay.LineText);
        }

        // The first line of a talk, the way the room hears it.
        IEnumerator Talk(string id, string to)
        {
            Assert.IsTrue(_sim.Conversations.TryStart(Agent(id), Agent(to)), $"{id} could not talk to {to}");
            yield return null;
            Assert.AreEqual(_sim.Conversations.ConversationOf(Agent(id)).History[0].line, _root.Bubbles.TextFor(Agent(id).Name));
        }

        bool HasBubble(string id) => _root.Bubbles.FrameFor(_root.ViewOf(Agent(id))).gameObject.activeInHierarchy;

        [UnityTest]
        public IEnumerator SomeoneWhoTalksInTheRoomHasABubbleWhileTheirCaptionIsStillBeingRead()
        {
            yield return Play(ConfessionCamera.Always);
            yield return OutWithTheCaptionUp("alice");
            string caption = CloseUp.Overlay.LineText;
            yield return Talk("alice", "emma");
            Assert.IsTrue(HasBubble("alice"), "what they say in the room cannot be read");
            Assert.IsTrue(CloseUp.Overlay.CaptionVisible, "what they said in the booth was cut off");
            Assert.AreEqual(caption, CloseUp.Overlay.LineText);
            Assert.AreNotEqual(caption, _root.Bubbles.TextFor("Alice"), "the line is on screen twice");
        }

        [UnityTest]
        public IEnumerator TheCaptionKeepsTheNameOfWhoSaidItWhileOthersTalkInTheRoom()
        {
            yield return Play(ConfessionCamera.Always);
            yield return OutWithTheCaptionUp("alice");
            string caption = CloseUp.Overlay.LineText;
            yield return Talk("bob", "clara");
            yield return Talk("emma", "alice");
            int frames = 0;
            for (; CloseUp.Overlay.CaptionVisible && frames < 60 * 60; frames++)
            {
                Assert.AreEqual(caption, CloseUp.Overlay.LineText);
                Assert.AreEqual("Boo", CloseUp.Overlay.NameText, "someone else's name is on it");
                yield return null;
            }
            Assert.Greater(frames, 10, "it was hardly up");
            Assert.IsFalse(CloseUp.Overlay.CaptionVisible, "it never went");
        }

        [UnityTest]
        public IEnumerator TheNextOneInTheBoothStillHasACaptionInsteadOfABubble()
        {
            yield return Play(ConfessionCamera.Always);
            yield return OutWithTheCaptionUp("alice");
            yield return Confess("bob");
            _sim.Clock.SetSpeed(1); // or Bob can be out again before Alice's has been read
            Assert.AreEqual("Boo", CloseUp.Overlay.NameText, "nobody is waiting");
            yield return Talk("alice", "emma");
            Assert.AreEqual("Boo", CloseUp.Overlay.NameText, "cut off");
            Assert.IsTrue(HasBubble("alice"));
            yield return Until(() => CloseUp.Overlay.NameText == "Dot", 15f, "Dot's never came up");
            yield return null;
            Assert.IsTrue(_sim.Secrets.InBooth.Any(c => c.Agent == Agent("bob")), "Bob is out already");
            Assert.IsFalse(HasBubble("bob"), "the line is on screen twice");
        }

        // --- Any set, any of the cast ---

        [UnityTest]
        public IEnumerator EveryFaceIsClearOfTheStudio()
        {
            yield return Play(ConfessionCamera.Always);
            foreach (string id in new[] { "alice", "bob", "clara", "dave", "emma" })
            {
                // Someone else is standing right in front of the booth.
                var bystander = Agent(id == "emma" ? "bob" : "emma");
                bystander.Position = PlayableSetDefinition.Load("studio").CellToSim(65, 13);
                yield return Confess(id);
                yield return Frames(45);
                Assert.AreSame(Agent(id), CloseUp.Subject.Agent);
                AssertFaceOn(id);
                AssertFaceVisible(id);
                // The studio camera is in front of the booth. A tall close-up can look over it,
                // so it is hidden only when this shot actually takes it in.
                var studioCamera = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)
                    .First(r => r.name == "Body" && r.transform.parent != null && r.transform.parent.name == "Studio camera");
                var shot = CloseUpShot.Of(CloseUp.Subject, 16f / 9f);
                var corridor = new Plane[6];
                var box = shot.Corridor(16f / 9f, corridor);
                bool blocks = shot.Blocks(studioCamera.bounds, corridor, box);
                if (blocks)
                    Assert.IsTrue(studioCamera.forceRenderingOff, "the camera prop stands in the way here");
                else
                    Assert.IsFalse(studioCamera.forceRenderingOff, "the camera prop was hidden though it is out of the shot");
                foreach (var dust in Object.FindObjectsByType<ParticleSystemRenderer>(FindObjectsSortMode.None))
                    Assert.IsTrue(dust.forceRenderingOff, "footsteps raise dust in front of the lens");
                Agent(id).Execute(Decision.Wander);
                yield return Until(() => !CloseUp.Captions.Busy && _sim.Secrets.InBooth.Count == 0, 60f, id);
                AssertNormal(id);
            }
        }

        [UnityTest]
        public IEnumerator ASetOfNothingButDataWorksWhicheverWayItsBoothFaces()
        {
            foreach (var (model, turn, x, z, faceX, faceZ) in new[]
            {
                ("Gallery/Studio", 180f, -2.445f, -2.785f, 1f, 0f),
                ("Gallery/Studio", 180f, 2f, 1f, -0.7f, 0.7f),
                ("Gallery/Velvet", 0f, 0.7f, 0.33f, 0f, 1f),
            })
            {
                var set = PlayableSetDefinition.Load("studio");
                set.id = "elsewhere " + faceX + " " + faceZ;
                set.displayName = "Elsewhere";
                set.visualAsset = model;
                set.roomRotationY = turn;
                // The gallery's own posed cast makes way for the live one.
                set.hiddenPreviewGroups = new[] { "Pip • lounge frog", "Mona • grumpy cat", "Boo • ghost", "Peel • banana", "Dot • undercover pigeon" };
                set.blockedRects = new SetBlockedRect[0];
                set.walkTargets = new SetWalkTarget[0];
                var sim = new Vector2(x, z);
                Vector2Int cell = set.SimToCell(set.WorldXZToSim(sim.x, sim.y));
                set.stations = new[]
                {
                    new SetStationData
                    {
                        id = "diary_room", displayName = "Diary room", kind = OfficeObject.ConfessionBooth, pose = "Sit",
                        approachCol = cell.x, approachRow = cell.y + 4, useWorldX = x, useWorldY = 1.05f, useWorldZ = z, facingX = faceX, facingZ = faceZ,
                    },
                };
                ShowSet(set, 3);
                yield return Play(ConfessionCamera.Always);
                var before = View.Of(_root);
                yield return Confess("clara");
                yield return Frames(45);
                Assert.IsTrue(CloseUp.Active, set.id);
                Vector3 way = CloseUp.Subject.transform.forward;
                Assert.AreEqual(turn > 0f ? -faceX : faceX, way.x, 0.05f, "the station's facing, as the set shows it");
                Assert.AreEqual(faceZ, way.z, 0.05f);
                AssertFaceOn(set.id);
                AssertFaceVisible(set.id);
                yield return Until(() => !CloseUp.Active, 30f, set.id);
                before.AssertSame(View.Of(_root), set.id);
                AssertNormal(set.id);
            }
        }

        // Paint the face a colour nothing else has, and compare what the close-up shows of it
        // with what it would show if there were nothing else in the world.
        void AssertFaceVisible(string who)
        {
            var camera = _root.CameraRig.Camera;
            var subject = CloseUp.Subject;
            var paint = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = Color.magenta };
            string[] faceNames = subject.Agent.Id switch
            {
                "clara" => new[] { "Cheeks", "Eye", "Eye.001" },
                "dave" => new[] { "Skull", "Eye.002", "Eye.003" },
                "bob" => new[] { "Head.001", "Shades", "Shades.001" },
                "emma" => new[] { "Gasp", "Eye.004", "Eye.005" },
                "alice" => new[] { "Sheet", "Eye.006", "Eye.007" },
                _ => new[] { "Face", "Eye" }
            };
            var face = subject.GetComponentsInChildren<MeshRenderer>().Where(r => faceNames.Contains(r.name)).ToArray();
            Assert.AreEqual(3, face.Length, who);
            var painted = face.ToDictionary(r => r, r => r.sharedMaterials);
            var blocks = face.ToDictionary(r => r, r => { var b = new MaterialPropertyBlock(); r.GetPropertyBlock(b); return b; });
            var target = new RenderTexture(640, 360, 24);
            var others = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.enabled && !r.transform.IsChildOf(subject.transform)).ToArray();
            try
            {
                foreach (var part in face)
                {
                    part.SetPropertyBlock(null);
                    part.sharedMaterials = painted[part].Select(_ => paint).ToArray();
                }
                int seen = Magenta(camera, target);
                foreach (var other in others)
                    other.enabled = false;
                int whole = Magenta(camera, target);
                Debug.Log($"[closeup] {who}: {seen} of {whole} face pixels visible");
                Assert.Greater(whole, 640 * 360 / 60, who + ": the face is too small or not there");
                Assert.GreaterOrEqual(seen, whole * 0.995f, who + ": something is in front of the face");
            }
            finally
            {
                foreach (var other in others)
                    other.enabled = true;
                foreach (var part in face)
                {
                    part.sharedMaterials = painted[part];
                    part.SetPropertyBlock(blocks[part]);
                }
                target.Release();
                Object.Destroy(paint);
            }
        }

        static int Magenta(Camera camera, RenderTexture target)
        {
            var picture = Grab(camera, target);
            int count = picture.GetPixels32().Count(p => p.r > 200 && p.b > 200 && p.g < 60);
            Object.Destroy(picture);
            return count;
        }

        // --- The sim does not notice ---

        [UnityTest, Timeout(600000)]
        public IEnumerator TheSameSeedGivesTheSameRunOnAlwaysAndOnNever()
        {
            var runs = new List<string>();
            foreach (var mode in new[] { ConfessionCamera.Always, ConfessionCamera.Never })
            {
                ShowSet(PlayableSetDefinition.Load("studio"), Seed);
                if (_root.Loop.State == RunState.Title)
                    _root.Loop.StartRun();
                CloseUp.Mode = mode;
                _sim.Clock.SetSpeed(3);
                var log = new StringBuilder();
                int confessions = 0, cuts = 0;
                bool was = false;
                _sim.Secrets.ConfessionStarted += _ => confessions++;
                for (int i = 0; i < 60 * 240; i++) // long enough for three confessions
                {
                    yield return null;
                    if (CloseUp.Active && !was)
                        cuts++;
                    was = CloseUp.Active;
                    log.Append(_sim.Clock.GameMinutes).Append(' ');
                    foreach (var agent in _sim.Agents)
                    {
                        log.Append(agent.State).Append(agent.Position.x.ToString("R")).Append(',').Append(agent.Position.y.ToString("R"));
                        foreach (var need in NeedTypes.All)
                            log.Append(',').Append(agent.Needs.Get(need).ToString("R"));
                        log.Append(agent.Reasons.Latest?.Text).Append(';');
                    }
                    log.Append(_sim.Secrets.Admissions.Count).Append('\n');
                }
                Debug.Log($"[closeup] {mode}: {confessions} confessions, {cuts} close-ups");
                Assert.Greater(confessions, 2);
                if (mode == ConfessionCamera.Always)
                    Assert.Greater(cuts, 2);
                else
                    Assert.AreEqual(0, cuts);
                runs.Add(log.ToString());
            }
            Assert.IsTrue(runs[0] == runs[1], "the close-up changed the run");
        }

        // --- The look the player picked ---

        [UnityTest]
        public IEnumerator PaperStaysWhenLeavingTheStudioAndComingBack()
        {
            int office = _root.Styles.CurrentIndex;
            _root.Loop.StartRun();
            Assert.AreEqual("Night", _root.Sets.CurrentLookName);
            _root.Sets.SelectLook("Paper");
            Color paper = _root.CameraRig.Camera.backgroundColor;
            _root.Sets.Activate(PlayableSetController.OfficeSetId);
            Assert.AreEqual(office, _root.Styles.CurrentIndex, "the old office keeps its own look");
            yield return null;
            _root.Sets.Activate("studio");
            Assert.AreEqual("Paper", _root.Sets.CurrentLookName);
            Assert.AreEqual(paper, _root.CameraRig.Camera.backgroundColor);
            yield return Start(Seed);
            Assert.AreEqual("Paper", _root.Sets.CurrentLookName, "and on a new day");
            Assert.AreEqual(paper, _root.CameraRig.Camera.backgroundColor);
        }

        // --- Pictures to look at, only when a folder is given ---

        [UnityTest, Timeout(300000)]
        public IEnumerator CastFaces()
        {
            string folder = Environment.GetEnvironmentVariable("APHAE_SHOTS");
            if (string.IsNullOrEmpty(folder))
                Assert.Ignore("set APHAE_SHOTS to a folder to save frames");
            Directory.CreateDirectory(folder);
            _root.Loop.StartRun();
            _root.Sets.Activate("studio");
            var camera = new GameObject("cast face camera").AddComponent<Camera>();
            camera.CopyFrom(_root.CameraRig.Camera);
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.09f, .07f, .13f);
            camera.orthographic = true;
            camera.enabled = false;
            var close = new RenderTexture(960, 720, 24);
            var tile = new RenderTexture(480, 640, 24);
            camera.targetTexture = close;
            try
            {
                foreach (var view in _root.AgentViews.ToArray())
                {
                    var actor = (VelvetCharacter)view.Visual;
                    view.enabled = false;
                    Vector2 was = view.Agent.Position;
                    view.Agent.Position = _root.ActiveSim.Space.ClearSpot(view.Agent, new Vector2(160, 180));
                    view.Snap();
                    Quaternion facing = view.transform.rotation;
                    view.transform.rotation = Quaternion.Euler(0, 180, 0);
                    actor.SetPose(CharacterPose.Idle);
                    actor.SetLocomotion(0);
                    actor.SetSpeaking(false);
                    void Shoot(string name, RenderTexture target, float size, float height, float pitch)
                    {
                        for (int i = 0; i < 50; i++) actor.Tick(0, 1f / 60f);
                        Vector3 focus = view.transform.position + Vector3.up * height * view.transform.lossyScale.y;
                        camera.orthographicSize = size * view.transform.lossyScale.y;
                        camera.transform.rotation = Quaternion.Euler(pitch, 0, 0);
                        camera.transform.position = focus - camera.transform.forward * 8;
                        camera.targetTexture = target;
                        var picture = Grab(camera, target);
                        File.WriteAllBytes(Path.Combine(folder, name + ".png"), picture.EncodeToPNG());
                        Object.Destroy(picture);
                    }
                    actor.LookAt(view.transform.position + view.transform.right * 1.2f + Vector3.up);
                    if (view.Agent.Id == "alice")
                    {
                        foreach (VelvetMood mood in Enum.GetValues(typeof(VelvetMood)))
                        {
                            actor.SetMood(mood);
                            Shoot("boo-" + mood.ToString().ToLowerInvariant(), close, .68f, .72f, 8f);
                        }
                    }
                    actor.LookAt(null);
                    actor.SetMood(VelvetMood.Smug);
                    Shoot(VelvetCharacter.ModelFor(view.Agent.Id).ToLowerInvariant() + "-closeup", close, .68f, .72f, 8f);
                    if (view.Agent.Id == "alice" || view.Agent.Id == "dave")
                    {
                        var objects = actor.GetComponentsInChildren<Transform>(true);
                        var layers = objects.Select(t => t.gameObject.layer).ToArray();
                        foreach (var part in objects) part.gameObject.layer = 31;
                        int mask = camera.cullingMask;
                        camera.cullingMask = 1 << 31;
                        camera.clearFlags = CameraClearFlags.SolidColor;
                        camera.backgroundColor = new Color(.09f, .07f, .13f);
                        var sheet = new Texture2D(480 * 5, 640, TextureFormat.RGB24, false);
                        try
                        {
                            int column = 0;
                            foreach (VelvetMood mood in Enum.GetValues(typeof(VelvetMood)))
                            {
                                actor.SetMood(mood);
                                actor.SetPose(CharacterPose.Idle);
                                actor.LookAt(null);
                                for (int i = 0; i < 60; i++) actor.Tick(0, 1f / 60f);
                                Vector3 focus = view.transform.position + Vector3.up * .57f * view.transform.lossyScale.y;
                                camera.orthographicSize = 1.05f * view.transform.lossyScale.y;
                                camera.transform.rotation = Quaternion.Euler(14, 0, 0);
                                camera.transform.position = focus - camera.transform.forward * 15;
                                camera.targetTexture = tile;
                                var picture = Grab(camera, tile);
                                sheet.SetPixels(column * 480, 0, 480, 640, picture.GetPixels());
                                Object.Destroy(picture);
                                column++;
                            }
                            sheet.Apply();
                            File.WriteAllBytes(Path.Combine(folder, VelvetCharacter.ModelFor(view.Agent.Id) + "-moods.png"), sheet.EncodeToPNG());
                        }
                        finally
                        {
                            Object.Destroy(sheet);
                            camera.cullingMask = mask;
                            for (int i = 0; i < objects.Length; i++) objects[i].gameObject.layer = layers[i];
                        }
                    }
                    view.Agent.Position = was;
                    view.Snap();
                    view.transform.rotation = facing;
                    view.enabled = true;
                }
                yield return BooOn("velvet", "bar_stool_1", Path.Combine(folder, "boo-velvet-stool.png"), 70f);
                yield return BooOn("studio", "lounge_center", Path.Combine(folder, "boo-studio-couch.png"), 0f);
                yield return BooInTheBooth(Path.Combine(folder, "boo-booth.png"));
            }
            finally
            {
                close.Release();
                tile.Release();
                Object.Destroy(camera.gameObject);
            }
            yield return null;
        }


        IEnumerator BooOn(string set, string seat, string file, float yaw)
        {
            _root.Sets.Activate(set);
            _sim = _root.ActiveSim;
            Quiet();
            CloseUp.Mode = ConfessionCamera.Never;
            yield return null;
            var place = _sim.Office.Objects.First(o => o.Id == seat);
            var agent = Agent("alice");
            foreach (var other in _sim.Agents.Where(a => a != agent).ToArray())
            {
                other.Position = _sim.Space.ClearSpot(other, new Vector2(4f, 4f));
                other.Execute(Decision.Idle);
            }
            agent.Position = place.UsePoint;
            agent.Execute(Decision.GoTo(place));
            yield return Until(() => agent.UsingObject == place, 8f, seat);
            yield return Frames(30);
            yield return ShootRoom(agent, file, yaw);
            agent.Execute(Decision.Idle);
        }

        IEnumerator BooInTheBooth(string file)
        {
            _root.Sets.Activate("studio");
            _sim = _root.ActiveSim;
            Quiet();
            CloseUp.Mode = ConfessionCamera.Always;
            yield return null;
            var agent = Agent("alice");
            agent.Position = Booth(_sim).UsePoint;
            agent.Execute(Decision.GoTo(Booth(_sim)));
            yield return Until(() => CloseUp.Active, 8f, "the booth close-up");
            yield return Frames(15);
            yield return ShootRoom(agent, file, 0f);
            CloseUp.Mode = ConfessionCamera.Never;
        }

        IEnumerator ShootRoom(AgentSim agent, string file, float yaw)
        {
            bool hud = _root.Hud.Canvas.enabled;
            _root.Hud.Canvas.enabled = false;
            _root.Selection.Deselect();
            if (!CloseUp.Active)
            {
                Model.SetView(yaw, 16f, 4.5f, _root.ViewOf(agent).FocusPoint + Vector3.up * 0.4f);
                Model.Snap();
            }
            yield return Frames(3);
            var camera = _root.CameraRig.Camera;
            var target = new RenderTexture(1280, 720, 24);
            var previous = camera.targetTexture;
            camera.targetTexture = target;
            var picture = Grab(camera, target);
            File.WriteAllBytes(file, picture.EncodeToPNG());
            Object.Destroy(picture);
            camera.targetTexture = previous;
            target.Release();
            _root.Hud.Canvas.enabled = hud;
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TakeFrames()
        {
            string folder = Environment.GetEnvironmentVariable("APHAE_SHOTS");
            if (string.IsNullOrEmpty(folder))
                Assert.Ignore("set APHAE_SHOTS to a folder to save frames");
            var canvas = _root.Hud.Canvas;
            var camera = _root.CameraRig.Camera;
            var target = new RenderTexture(1280, 720, 24);
            _root.Loop.StartRun();
            camera.targetTexture = target;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 0.5f;
            IEnumerator Shoot(string name)
            {
                // A canvas drawn by the camera is laid out a frame behind a cut. The real overlay is not.
                yield return Frames(3);
                int speed = _sim.Clock.SpeedIndex;
                var picture = Grab(camera, target);
                File.WriteAllBytes(Path.Combine(folder, name + ".png"), picture.EncodeToPNG());
                Object.Destroy(picture);
                Assert.AreEqual(speed, _sim.Clock.SpeedIndex);
            }
            try
            {
                // Confessions the sim chooses by itself.
                _sim.Clock.SetSpeed(1);
                yield return Until(() => CloseUp.Overlay.PromptVisible, 600f, "nobody chose the booth");
                Assert.IsTrue(_sim.Secrets.InBooth[0].Agent.Reasons.Latest.Text.IndexOf("confession", StringComparison.OrdinalIgnoreCase) >= 0);
                yield return Shoot("1-prompt");
                ClickPrompt();
                yield return Frames(60);
                yield return Shoot("2-closeup-opener");
                yield return Until(() => _sim.Secrets.InBooth[0].Speaking, 20f, "");
                yield return Frames(90);
                yield return Shoot("3-closeup");
                yield return Until(() => !CloseUp.Active, 30f, "");
                yield return Shoot("4-after");
                yield return Until(() => !CloseUp.Captions.Busy, 30f, "");

                CloseUp.Mode = ConfessionCamera.Always;
                _sim.Clock.SetSpeed(3);
                for (int i = 0; i < 6; i++)
                {
                    yield return Until(() => CloseUp.Active, 600f, "nobody chose the booth");
                    string who = CloseUp.Subject.Agent.Id, text = _sim.Secrets.InBooth[0].Text;
                    yield return Until(() => CloseUp.Overlay.LineText == text || !CloseUp.Active, 10f, "");
                    yield return Frames(20);
                    if (CloseUp.Active)
                        yield return Shoot($"5-fastest-{i}-{who}");
                    yield return Until(() => !CloseUp.Active, 30f, "");
                    yield return Frames(20);
                    if (CloseUp.Captions.Busy)
                        yield return Shoot($"6-fastest-{i}-{who}-caption-after");
                    yield return Until(() => !CloseUp.Captions.Busy, 30f, "");
                }

                // The settings panel.
                var shell = _root.Shell.GetComponent<Canvas>();
                shell.renderMode = RenderMode.ScreenSpaceCamera;
                shell.worldCamera = camera;
                shell.planeDistance = 0.4f;
                _root.Loop.Pause();
                _root.Shell.OpenSettings(true);
                yield return Until(() => _root.Shell.SettingsVisible, 5f, "");
                yield return Frames(40);
                yield return Shoot("7-settings");
                _root.Loop.Resume();
                yield return Frames(40);
                shell.renderMode = RenderMode.ScreenSpaceOverlay;

                // Alice on each seat of the sofa, by night.
                Quiet();
                _sim.Clock.SetSpeed(1);
                CloseUp.Mode = ConfessionCamera.Never;
                foreach (string look in new[] { "Night", "Paper" })
                {
                    _root.Sets.SelectLook(look);
                    foreach (string seat in new[] { "lounge_left", "lounge_center", "lounge_right" })
                    {
                        var sofa = _sim.Office.Objects.First(o => o.Id == seat);
                        yield return Until(() => _sim.Agents.All(a => a.UsingObject == null), 60f, "");
                        Agent("alice").Position = sofa.UsePoint;
                        Agent("alice").Execute(Decision.GoTo(sofa));
                        yield return Frames(60);
                        _root.Selection.Deselect();
                        Model.SetView(0f, 35f, 7f, _root.ViewOf(Agent("alice")).FocusPoint + Vector3.up * 0.5f);
                        Model.Snap();
                        yield return null;
                        yield return Shoot($"8-{look}-{seat}");
                        Agent("alice").Execute(Decision.Wander);
                    }
                    _root.Sets.ApplySavedView(true);
                    yield return null;
                    yield return Shoot($"9-{look}-wide");
                }
            }
            finally
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.worldCamera = null;
                camera.targetTexture = null;
                target.Release();
            }
        }

        // --- Helpers ---

        void ClickPrompt()
        {
            var prompt = CloseUp.Overlay.Prompt;
            ExecuteEvents.Execute(prompt.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);
        }

        static Vector2 Centre(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return (corners[0] + corners[2]) * 0.5f;
        }

        static GameObject TopHit(Vector2 screen)
        {
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = screen }, hits);
            Assert.IsNotEmpty(hits, "nothing was hit at " + screen);
            return hits[0].gameObject;
        }

        static Texture2D Grab(Camera camera, RenderTexture target)
        {
            if (!target.IsCreated())
                target.Create();
            RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
            var active = RenderTexture.active;
            RenderTexture.active = target;
            var picture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            picture.Apply();
            RenderTexture.active = active;
            return picture;
        }
    }
}
