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
using TMPro;
using Object = UnityEngine.Object;

namespace Aphae.Tests
{
    /// <summary>
    /// The producer panel in the running game: the odds, a refusal, a backfire,
    /// and the same hide the confession close-up already uses for the HUD.
    /// </summary>
    [KeepsSavedSettings]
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

            panel.SetOpen(true);
            yield return null;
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

        [UnityTest, Timeout(120000)]
        public IEnumerator AskClosesThePanelAndShowsTheResultAboveTheButton()
        {
            _root.Loop.StartRun();
            _sim.EarlySocialHook = false;
            _sim.Brain = _ => Decision.Idle;
            _sim.Clock.SetSpeed(1);
            var panel = _root.Producer;
            var alice = Agent("alice");
            var bob = Agent("bob");
            _root.Inspector.Show(alice);
            foreach (var agent in _sim.Agents)
            {
                agent.Needs.Set(NeedType.Hunger, 100f);
                agent.Needs.Set(NeedType.Energy, 100f);
            }
            panel.SetOpen(true);
            panel.Choose(ProducerMove.PlantRumour);
            panel.Pick(alice);
            panel.Pick(bob);
            yield return null;

            int before = _sim.Producer.Notes.Count;
            panel.Ask();
            yield return null;
            Assert.Greater(_sim.Producer.Notes.Count, before, "Ask did not record a result");
            Assert.IsFalse(panel.Open, "Ask left the panel open");
            var strip = (RectTransform)panel.transform.Find("Result");
            Assert.IsNotNull(strip, "the result strip was never built");
            Assert.IsTrue(strip.gameObject.activeInHierarchy, "the result never came up");
            string lines = strip.GetComponentInChildren<TMP_Text>().text;
            Assert.IsFalse(string.IsNullOrEmpty(lines), "the result strip is blank");
            StringAssert.Contains(lines, panel.HistoryText);

            foreach (var shape in new[] { new Vector2(640f, 360f), new Vector2(360f, 640f) })
            {
                Fit(shape.x, shape.y);
                _root.CloseUp.Overlay.ShowCaption("Alice", "This line stays up after the close-up.",
                    _root.Inspector.Visible ? AgentInspector.Width : 0f, panel.RightReserve);
                _root.CloseUp.Overlay.ShowPrompt(true);
                Canvas.ForceUpdateCanvases();
                panel.ApplyLayout();
                string where = shape.x + "x" + shape.y;
                Assert.IsTrue(strip.gameObject.activeInHierarchy, where + ": the strip vanished");
                Assert.IsFalse(Hits(strip, panel.ButtonRect), where + ": the result covers the Producer button");
                Assert.IsFalse(Hits(strip, _root.CloseUp.Overlay.Caption), where + ": the result covers the caption");
                Assert.IsFalse(Hits(strip, _root.CloseUp.Overlay.Prompt), where + ": the result covers Confession in the booth");
                Assert.GreaterOrEqual(World(strip).yMin, World(panel.ButtonRect).yMax - 2f, where + ": the result is not above the button");
            }

            Fit(360f, 640f);
            string line = LongestSecretLine();
            _root.CloseUp.Overlay.ShowCaption("Alice", line, _root.Inspector.Visible ? AgentInspector.Width : 0f, panel.RightReserve);
            Canvas.ForceUpdateCanvases();
            panel.ApplyLayout();
            Assert.IsTrue(_root.Inspector.Visible, "the shut panel hid the info panel out from under the wide caption");
            Assert.GreaterOrEqual(_root.CloseUp.Overlay.Caption.sizeDelta.x, 250f, "the wide caption shrank while the panel was shut");
            Assert.IsFalse(Hits(strip, _root.CloseUp.Overlay.Caption), "the result covers the wide caption");
            Assert.IsFalse(Hits(strip, _root.CloseUp.Overlay.Prompt), "the result covers the booth button under the wide caption");

            panel.SetOpen(true);
            yield return null;
            StringAssert.Contains(lines, panel.HistoryText);
            Assert.IsFalse(strip.gameObject.activeInHierarchy, "the strip stayed up over the open panel");

            var field = typeof(SpeechBubbleLayer).GetField("Panels", BindingFlags.NonPublic | BindingFlags.Static);
            var panels = (string[])field.GetValue(null);
            CollectionAssert.Contains(panels, "Producer/Result");
            CollectionAssert.Contains(panels, "Producer/ProducerWindow");
            CollectionAssert.Contains(panels, "Producer/ProducerButton");
        }

        [UnityTest]
        public IEnumerator CancelNeverReplaysThePausedWaitOrTheRefund()
        {
            _root.Loop.StartRun();
            _sim.Clock.SetSpeed(0);
            var panel = _root.Producer;
            Agent("alice").Needs.Set(NeedType.Hunger, 0f);
            panel.SetOpen(true);
            panel.Choose(ProducerMove.PlantRumour);
            panel.Pick(Agent("alice"));
            panel.Pick(Agent("bob"));
            panel.Ask();
            yield return null;
            var strip = panel.transform.Find("Result").gameObject;
            Assert.IsTrue(strip.activeSelf);
            panel.SetOpen(true);
            panel.CancelMove();
            Assert.AreEqual(ProducerOutcome.Returned, _sim.Producer.Notes[1].Outcome);
            StringAssert.Contains(_sim.Producer.Notes[1].Text, panel.HistoryText);
            yield return null;
            panel.SetOpen(false);
            yield return null;
            Assert.IsFalse(strip.activeSelf);
        }

        [UnityTest, Timeout(30000)]
        public IEnumerator ALineFromTheOpenPanelDoesNotAppearWhenItCloses()
        {
            _root.Loop.StartRun();
            _sim.Clock.SetSpeed(0);
            var panel = _root.Producer;
            panel.SetOpen(true);
            var note = _sim.Producer.Issue(ProducerMove.PickStar, null, null);
            yield return null;
            StringAssert.Contains(note.Text, panel.HistoryText);
            yield return new WaitForSecondsRealtime(6.2f);
            panel.SetOpen(false);
            yield return null;
            Assert.IsFalse(panel.transform.Find("Result").gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator ANoticeLeavesRoomForAnAnswerThatArrivesLater()
        {
            _root.Loop.StartRun();
            _sim.Clock.SetSpeed(0);
            _root.Shell.ShowNotice(SaveLines.Stopped);
            var notice = (RectTransform)_root.Shell.transform.Find("Notice");
            var panel = _root.Producer;
            var result = (RectTransform)panel.transform.Find("Result");
            _sim.Producer.Issue(ProducerMove.PickStar, null, null);
            foreach (var shape in new[] { new Vector2(554.3f, 415.7f), new Vector2(640f, 360f) })
            {
                foreach (var canvas in new[] { _root.Hud.Canvas, _root.Shell.GetComponent<Canvas>() })
                {
                    canvas.GetComponent<CanvasScaler>().enabled = false;
                    canvas.renderMode = RenderMode.WorldSpace;
                    var rect = (RectTransform)canvas.transform;
                    rect.localPosition = Vector3.zero;
                    rect.localScale = Vector3.one;
                    rect.sizeDelta = shape;
                }
                yield return null;
                yield return null;
                Assert.IsTrue(notice.gameObject.activeInHierarchy && result.gameObject.activeInHierarchy);
                Assert.Less(World(notice).xMax, World(result).xMin);
                Assert.Less(World(notice).xMax, World(panel.ButtonRect).xMin);
                Assert.Greater(World(notice).xMin, World((RectTransform)_root.Shell.transform).xMin);
                Assert.IsFalse(notice.GetComponentInChildren<TMP_Text>().isTextOverflowing);
            }
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator EveryAnswerGetsSixVisibleSecondsAcrossReopensAndLaterNotes()
        {
            _root.Loop.StartRun();
            _sim.Clock.SetSpeed(0);
            var panel = _root.Producer;
            var alice = Agent("alice");
            var bob = Agent("bob");
            alice.Needs.Set(NeedType.Hunger, 0f);
            panel.SetOpen(true);
            Assert.AreEqual(1f, panel.WindowRect.GetComponent<Image>().color.a);
            panel.Choose(ProducerMove.PlantRumour);
            panel.Pick(alice);
            panel.Pick(bob);
            panel.Ask();
            yield return null;

            var strip = (RectTransform)panel.transform.Find("Result");
            var line = strip.GetComponentInChildren<TMP_Text>(true);
            var notes = _sim.Producer.Notes;
            Assert.AreEqual(1, notes.Count);
            Assert.AreEqual(ProducerOutcome.Waiting, notes[0].Outcome);
            float firstTurn = 0f;
            while (firstTurn < 1f)
            {
                Assert.AreEqual(notes[0].Text, line.text);
                Assert.IsTrue(strip.gameObject.activeSelf);
                yield return null;
                firstTurn += Time.unscaledDeltaTime;
            }
            panel.SetOpen(true);
            // A second, identical wait is still queued. Cancelling it cannot
            // erase the first, paused one. Two other answers arrive together.
            var cancelled = _sim.Producer.Issue(ProducerMove.PlantRumour, alice, bob);
            panel.CancelMove();
            var second = _sim.Producer.Issue(ProducerMove.PickStar, null, null);
            var third = _sim.Producer.Issue(ProducerMove.SeatRivals, alice, alice);
            Assert.IsTrue(cancelled.CancelledWait);
            yield return new WaitForSecondsRealtime(1f);
            Assert.IsFalse(strip.gameObject.activeSelf);
            panel.SetOpen(false);
            panel.SetOpen(true);
            yield return null;
            panel.SetOpen(false);
            foreach (var note in new[] { notes[0], second, third })
            {
                Assert.IsTrue(strip.gameObject.activeSelf);
                Assert.AreEqual(note.Text, line.text);
                line.ForceMeshUpdate();
                Assert.IsFalse(line.isTextTruncated);
                float visible = note == notes[0] ? firstTurn : 0f;
                while (strip.gameObject.activeSelf && line.text == note.Text)
                {
                    yield return null;
                    visible += Time.unscaledDeltaTime;
                    Assert.Less(visible, 6.3f, "answer never advanced");
                }
                Assert.AreEqual(6f, visible, 0.2f, note.Text);
            }
            Assert.IsFalse(strip.gameObject.activeSelf);
            panel.SetOpen(true);
            panel.SetOpen(false);
            Assert.IsFalse(strip.gameObject.activeSelf, "a completed answer replayed");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator AskAndCancelLookOffWhenTheyHaveNothingToDo()
        {
            _root.Loop.StartRun();
            _sim.Brain = _ => Decision.Idle;
            var panel = _root.Producer;
            panel.SetOpen(true);
            panel.Choose(ProducerMove.PlantRumour);
            var alice = Agent("alice");
            var bob = Agent("bob");
            panel.Pick(alice);
            panel.Pick(bob);
            foreach (var agent in _sim.Agents)
            {
                agent.Needs.Set(NeedType.Hunger, 100f);
                agent.Needs.Set(NeedType.Energy, 100f);
            }
            yield return null;
            panel.Ask();
            panel.Ask();
            Assert.AreEqual(0, _sim.Producer.MovesLeft);
            Assert.AreEqual(0, _sim.Producer.WaitingCount);
            yield return null;
            var ask = panel.transform.Find("ProducerWindow/Ask").GetComponent<Button>();
            var cancel = panel.transform.Find("ProducerWindow/Cancel").GetComponent<Button>();
            Assert.IsFalse(ask.interactable, "Ask still looks live with no moves left");
            Assert.IsFalse(cancel.interactable, "Cancel still looks live with nothing waiting");
            Assert.AreEqual(Palette.DarkGray, ask.GetComponent<Image>().color);
            Assert.AreEqual(Palette.DarkGray, cancel.GetComponent<Image>().color);
            int notes = _sim.Producer.Notes.Count;
            panel.Ask();
            panel.CancelMove();
            Assert.AreEqual(notes, _sim.Producer.Notes.Count, "Ask or Cancel did something with nothing to do");
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ALongCaptionKeepsItsWidthAndTheBoothButtonStaysClear()
        {
            _root.Loop.StartRun();
            _sim.Brain = _ => Decision.Idle;
            var panel = _root.Producer;
            _root.Inspector.Show(Agent("alice"));
            panel.SetOpen(true);
            yield return null;
            string line = LongestSecretLine();
            Assert.Greater(line.Length, 80, "the longest confession line was not loaded");

            foreach (var shape in new[] { new Vector2(640f, 360f), new Vector2(554f, 415f), new Vector2(480f, 480f), new Vector2(360f, 640f) })
            {
                Fit(shape.x, shape.y);
                _root.CloseUp.Overlay.ShowCaption("Alice", line, _root.Inspector.Visible ? AgentInspector.Width : 0f, panel.RightReserve);
                Canvas.ForceUpdateCanvases();
                var caption = _root.CloseUp.Overlay.Caption;
                var hud = World((RectTransform)_root.Hud.transform);
                var words = World(caption);
                string where = shape.x + "x" + shape.y;
                Assert.GreaterOrEqual(caption.sizeDelta.x, 250f, where + " caption width " + caption.sizeDelta.x);
                Assert.LessOrEqual(words.yMax, hud.yMax + 1f, where + " the caption runs off the top");
                Assert.GreaterOrEqual(words.yMin, hud.yMin - 1f, where);
                Assert.IsFalse(Hits(panel.WindowRect, caption), where + ": the panel covers the caption");
                Assert.IsFalse(Hits(panel.ButtonRect, caption), where + ": the button covers the caption");
            }

            foreach (var shape in new[] { new Vector2(554f, 415f), new Vector2(360f, 640f) })
            {
                Fit(shape.x, shape.y);
                _root.CloseUp.Overlay.ShowCaption("Alice", "This line stays up after the close-up.",
                    _root.Inspector.Visible ? AgentInspector.Width : 0f, panel.RightReserve);
                _root.CloseUp.Overlay.ShowPrompt(true);
                Canvas.ForceUpdateCanvases();
                string where = shape.x + "x" + shape.y;
                Assert.IsFalse(Hits(panel.WindowRect, _root.CloseUp.Overlay.Prompt), where + ": the panel covers Confession in the booth");
                Assert.IsFalse(Hits(panel.ButtonRect, _root.CloseUp.Overlay.Prompt), where + ": the producer button covers Confession in the booth");
            }
            yield return null;
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator TheCaptionStaysCentredWhileTheCloseUpHidesThePanel()
        {
            _root.Loop.StartRun();
            _sim.EarlySocialHook = false;
            _sim.Brain = _ => Decision.Idle;
            _sim.Clock.SetSpeed(1);
            var panel = _root.Producer;
            panel.SetOpen(true);
            Fit(640f, 360f);
            var alice = Agent("alice");
            alice.Needs.Set(NeedType.Hunger, 100f);
            alice.Needs.Set(NeedType.Energy, 100f);
            alice.Position = Booth().UsePoint;
            _root.CloseUp.Mode = ConfessionCamera.Always;
            alice.Execute(Decision.GoTo(Booth()));
            for (float t = 0f; !_root.CloseUp.Active; t += Time.deltaTime)
            {
                Assert.Less(t, 8f, "the close-up never started");
                yield return null;
            }
            _root.CloseUp.Captions.Say(this, "Alice", "A centred line.", false, 30f);
            yield return null;
            Assert.IsTrue(_root.CloseUp.Overlay.CaptionVisible, "the close-up showed no caption");
            float width = ((RectTransform)_root.Hud.transform).rect.width;
            float center = _root.CloseUp.Overlay.Caption.anchoredPosition.x;
            Assert.Less(Mathf.Abs(center - width * 0.5f), 20f, "caption centre " + center + " on width " + width);
            _root.CloseUp.Leave();
        }

        static string LongestSecretLine()
        {
            var asset = Resources.Load<TextAsset>("Data/secrets");
            Assert.IsNotNull(asset, "secrets.json was not loaded");
            string best = "";
            string text = asset.text;
            int i = 0;
            while ((i = text.IndexOf("\"text\"", i, StringComparison.Ordinal)) >= 0)
            {
                int colon = text.IndexOf(':', i);
                int start = text.IndexOf('"', colon + 1);
                int end = start + 1;
                while (end < text.Length && text[end] != '"')
                {
                    if (text[end] == '\\')
                        end++;
                    end++;
                }
                string line = text.Substring(start + 1, end - start - 1);
                if (line.Length > best.Length)
                    best = line;
                i = end + 1;
            }
            return best;
        }

        static Rect World(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }
    }
}
