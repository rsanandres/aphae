using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Aphae.Tests
{
    /// <summary>
    /// The producer panel in the running game: the odds, a refusal, a backfire,
    /// and the same hide the confession close-up already uses for the HUD.
    /// </summary>
    public class ProducerPanelTests
    {
        const int Seed = 7;

        GameRoot _root;
        Simulation _sim;

        [UnitySetUp]
        public IEnumerator Load()
        {
            Time.captureDeltaTime = 1f / 60f;
            yield return SceneManager.LoadSceneAsync("Office");
            _root = Object.FindFirstObjectByType<GameRoot>();
            ShowSet(PlayableSetDefinition.Load("studio"), Seed);
            _sim = _root.ActiveSim;
        }

        [TearDown]
        public void Reset()
        {
            Time.captureDeltaTime = 0f;
            Time.timeScale = 1f;
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator ThePanelShowsTheOddsARefusalAndABackfireAndHidesInTheCloseUp()
        {
            _root.Loop.StartRun();
            _sim.EarlySocialHook = false;
            _sim.Brain = _ => Decision.Idle;
            _sim.Clock.SetSpeed(1);
            yield return null;

            var panel = _root.Producer;
            Assert.IsNotNull(panel, "the producer panel was never built");
            Assert.IsFalse(panel.Open);
            var alice = Agent("alice");
            var bob = Agent("bob");
            _root.Inspector.Show(alice);
            panel.SetOpen(true);
            Fit(640f, 360f);
            yield return null;
            panel.Choose(ProducerMove.PlantRumour);
            panel.Pick(alice);
            panel.Pick(bob);
            Assert.IsTrue(panel.Open);
            StringAssert.Contains("2 left", panel.MovesText);
            StringAssert.Contains("refuse", panel.ForecastText);
            StringAssert.DoesNotContain("%", panel.ForecastText);
            Assert.IsFalse(panel.ForecastText.Contains("0") || panel.ForecastText.Contains("1"), panel.ForecastText);
            Assert.IsNotNull(panel.transform.Find("ProducerWindow/MoveSeatRivals/PlaceCard"));
            Assert.IsNotNull(panel.transform.Find("ProducerWindow/MovePlantRumour/Note"));
            Assert.IsNotNull(panel.transform.Find("ProducerWindow/MovePickStar/Star"));
            yield return Shoot("producer-panel");

            var refused = Seek(ProducerOutcome.Refused, 0f);
            StringAssert.Contains(refused.Text, panel.HistoryText);
            StringAssert.Contains("buy", panel.HistoryText.ToLowerInvariant());
            yield return Shoot("producer-refusal");

            var backfired = Seek(ProducerOutcome.Backfired, 30f);
            StringAssert.Contains(backfired.Text, panel.HistoryText);
            StringAssert.Contains("trust", panel.HistoryText.ToLowerInvariant());
            yield return Shoot("producer-backfire");

            var group = panel.GetComponent<CanvasGroup>();
            Assert.IsNotNull(group, "the close-up has nothing to hide the producer with");
            Assert.AreEqual(1f, group.alpha);
            _root.CloseUp.Mode = ConfessionCamera.Always;
            alice.Needs.Set(NeedType.Hunger, 100f);
            alice.Needs.Set(NeedType.Energy, 100f);
            alice.Position = Booth().UsePoint;
            alice.Execute(Decision.GoTo(Booth()));
            for (float t = 0f; !_root.CloseUp.Active; t += Time.deltaTime)
            {
                Assert.Less(t, 8f, "the close-up never hid the room");
                yield return null;
            }
            Assert.AreEqual(0f, group.alpha, "the producer stayed up during the close-up");
            Assert.IsFalse(group.blocksRaycasts);
            _root.CloseUp.Leave();
            yield return null;
            Assert.IsFalse(_root.CloseUp.Active);
            Assert.AreEqual(1f, group.alpha, "the producer did not come back after the close-up");
            Assert.IsTrue(panel.Open);
        }

        ProducerNote Seek(ProducerOutcome want, float trust)
        {
            var panel = _root.Producer;
            for (int i = 0; i < 40; i++)
            {
                if (_sim.Producer.MovesLeft == 0)
                    _sim.Clock.Advance(1440f);
                foreach (var agent in _sim.Agents)
                {
                    agent.Needs.Set(NeedType.Hunger, 100f);
                    agent.Needs.Set(NeedType.Energy, 100f);
                    _sim.Producer.SetTrust(agent, trust);
                }
                int before = _sim.Producer.Notes.Count;
                panel.Ask();
                Assert.Greater(_sim.Producer.Notes.Count, before, "Ask did not record a note");
                var note = _sim.Producer.Notes[_sim.Producer.Notes.Count - 1];
                if (note.Outcome == want)
                    return note;
            }
            Assert.Fail("never saw " + want);
            return null;
        }

        void ShowSet(PlayableSetDefinition set, int seed)
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic;
            var sims = (Dictionary<string, Simulation>)typeof(PlayableSetController).GetField("_sims", hidden).GetValue(_root.Sets);
            sims[set.id] = PlayableSetBuilder.CreateSimulation(set, seed);
            typeof(PlayableSetController).GetField("_definition", hidden).SetValue(_root.Sets, set);
            _root.Sets.Activate(set.id);
        }

        AgentSim Agent(string id)
        {
            foreach (var agent in _sim.Agents)
                if (agent.Id == id)
                    return agent;
            Assert.Fail(id);
            return null;
        }

        OfficeObject Booth()
        {
            foreach (var obj in _sim.Office.Objects)
                if (obj.Type == OfficeObject.ConfessionBooth)
                    return obj;
            Assert.Fail("no booth");
            return null;
        }

        IEnumerator Shoot(string name)
        {
            string folder = Environment.GetEnvironmentVariable("APHAE_SHOTS");
            if (string.IsNullOrEmpty(folder))
                yield break;
            Directory.CreateDirectory(folder);
            var canvas = _root.Hud.Canvas;
            var camera = _root.CameraRig.Camera;
            var target = new RenderTexture(1280, 720, 24);
            var mode = canvas.renderMode;
            var previous = camera.targetTexture;
            camera.targetTexture = target;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 0.5f;
            try
            {
                yield return null;
                yield return null;
                yield return null;
                var picture = Grab(camera, target);
                File.WriteAllBytes(Path.Combine(folder, name + ".png"), picture.EncodeToPNG());
                Object.Destroy(picture);
            }
            finally
            {
                canvas.renderMode = mode;
                canvas.worldCamera = null;
                camera.targetTexture = previous;
                target.Release();
            }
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

        [UnityTest, Timeout(120000)]
        public IEnumerator TheOpenPanelDoesNotCoverTheOtherPanels()
        {
            _root.Loop.StartRun();
            _sim.Brain = _ => Decision.Idle;
            var panel = _root.Producer;
            var alice = Agent("alice");
            _root.Inspector.Show(alice);
            panel.SetOpen(true);
            panel.Choose(ProducerMove.PlantRumour);
            yield return null;

            foreach (var button in panel.GetComponentsInChildren<Button>(true))
                Assert.AreEqual(Navigation.Mode.None, button.navigation.mode, button.name);
            var ask = panel.transform.Find("ProducerWindow/Ask").gameObject;
            EventSystem.current.SetSelectedGameObject(ask);
            ExecuteEvents.Execute(ask, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);
            Assert.IsNull(EventSystem.current.currentSelectedGameObject, "Enter would press Ask again");

            var note = panel.transform.Find("ProducerWindow/MovePlantRumour/Note").GetComponent<Image>();
            var face = panel.transform.Find("ProducerWindow/MovePlantRumour").GetComponent<Image>();
            float apart = Mathf.Abs(note.color.r - face.color.r) + Mathf.Abs(note.color.g - face.color.g) + Mathf.Abs(note.color.b - face.color.b);
            Assert.Greater(apart, 0.35f, "the note disappears into the selected chip");

            CheckShape(panel, 640f, 360f, both: true);
            CheckShape(panel, 554f, 415f, both: true);
            CheckShape(panel, 480f, 480f, both: true);
            CheckShape(panel, 780f, 334f, both: true);
            CheckShape(panel, 360f, 640f, both: false);
            yield return null;
        }

        void CheckShape(ProducerPanel panel, float width, float height, bool both)
        {
            Fit(width, height);
            var hud = _root.Hud.transform;
            var clock = (RectTransform)hud.Find("StatusBar");
            var setButton = (RectTransform)hud.Find("SetButton");
            _root.CloseUp.Overlay.ShowCaption("Alice", "This line stays up after the close-up.",
                _root.Inspector.Visible ? AgentInspector.Width : 0f, panel.RightReserve);
            var caption = _root.CloseUp.Overlay.Caption;
            string shape = width + "x" + height;
            if (both)
            {
                Assert.IsTrue(_root.Inspector.Visible, shape + ": the info panel hid on a screen wide enough for both");
                Assert.IsFalse(Hits(panel.WindowRect, _root.Inspector.Panel), shape + ": the producer panel covers the info panel");
                Assert.IsFalse(Hits(panel.ButtonRect, _root.Inspector.Panel), shape + ": the producer button covers the info panel");
            }
            else
                Assert.IsFalse(_root.Inspector.Visible, shape + ": the info panel stayed up under the producer panel");
            Assert.IsFalse(Hits(panel.WindowRect, clock), shape + ": the panel covers the clock");
            Assert.IsFalse(Hits(panel.ButtonRect, clock), shape + ": the button covers the clock");
            Assert.IsFalse(Hits(panel.WindowRect, setButton), shape + ": the panel covers the set button");
            Assert.IsFalse(Hits(panel.ButtonRect, setButton), shape + ": the button covers the set button");
            Assert.IsFalse(Hits(panel.WindowRect, caption), shape + ": the panel covers the caption");
            Assert.IsFalse(Hits(panel.ButtonRect, caption), shape + ": the button covers the caption");
        }

        void Fit(float width, float height)
        {
            var scaler = _root.Hud.Canvas.GetComponent<CanvasScaler>();
            scaler.enabled = false;
            var hud = (RectTransform)_root.Hud.transform;
            hud.anchorMin = hud.anchorMax = new Vector2(0.5f, 0.5f);
            hud.pivot = new Vector2(0.5f, 0.5f);
            hud.sizeDelta = new Vector2(width, height);
            Canvas.ForceUpdateCanvases();
            _root.Producer.ApplyLayout();
        }

        static bool Hits(RectTransform a, RectTransform b)
        {
            if (a == null || b == null || !a.gameObject.activeInHierarchy || !b.gameObject.activeInHierarchy)
                return false;
            var left = World(a);
            var right = World(b);
            left.xMin += 1f;
            left.yMin += 1f;
            left.xMax -= 1f;
            left.yMax -= 1f;
            return left.width > 1f && left.height > 1f && left.Overlaps(right);
        }

        static Rect World(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }
    }
}
