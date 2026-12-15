using System.Collections;
using System.IO;
using System.Reflection;
using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Aphae.Tests
{
    /// <summary>Frames of a result line, and the cases the suites do not already walk.</summary>
    public class ResultStripShots
    {
        const string Folder = "/tmp/aphae-pr31-shots";

        GameRoot _root;

        [UnitySetUp]
        public IEnumerator Load()
        {
            QualitySettings.vSyncCount = 0;
            Time.captureDeltaTime = 1f / 60f;
            yield return SceneManager.LoadSceneAsync("Office");
            _root = Object.FindFirstObjectByType<GameRoot>();
        }

        [TearDown]
        public void Reset()
        {
            Time.captureDeltaTime = 0f;
            Time.timeScale = 1f;
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator StudioLineSurvivesPauseAndACloseUp()
        {
            // Always is saved on this machine. Put back the value this test found, including after a failure.
            const string modeKey = "aphae.confession_camera";
            bool hadMode = PlayerPrefs.HasKey(modeKey);
            int savedMode = PlayerPrefs.GetInt(modeKey, (int)ConfessionCamera.Ask);
            try
            {
                _root.Loop.StartRun();
                Rest();
                Ask("alice", "bob");
                var strip = Strip();
                Assert.IsTrue(strip.gameObject.activeInHierarchy, "the studio result never came up");
                yield return Shoot("studio", 1280, 720);
                yield return Shoot("studio", 1024, 768);

                _root.Loop.Pause();
                yield return Until(() => _root.Shell.PauseVisible, "the pause menu");
                yield return null;
                Assert.IsFalse(strip.gameObject.activeInHierarchy, "the line stayed up over the pause menu");
                _root.Loop.Resume();
                yield return Until(() => !_root.Shell.PauseVisible, "the pause menu to go");
                yield return null;
                Assert.IsTrue(strip.gameObject.activeInHierarchy, "unpausing lost the line");

                _root.CloseUp.Mode = ConfessionCamera.Always;
                var alice = Agent("alice");
                var booth = Booth();
                alice.Position = booth.UsePoint;
                alice.Execute(Decision.GoTo(booth));
                yield return Until(() => _root.CloseUp.Active, "the close-up");
                int before = _root.ActiveSim.Producer.Notes.Count;
                _root.ActiveSim.Producer.Issue(ProducerMove.PlantRumour, Agent("clara"), Agent("bob"));
                Assert.Greater(_root.ActiveSim.Producer.Notes.Count, before, "nothing landed during the close-up");
                yield return null;
                Assert.IsFalse(strip.gameObject.activeInHierarchy, "a result showed during the close-up");
                _root.CloseUp.Leave();
                yield return null;
                Assert.IsFalse(_root.CloseUp.Active);
                Assert.IsTrue(strip.gameObject.activeInHierarchy, "the result never showed once the close-up ended");
            }
            finally
            {
                if (hadMode)
                    PlayerPrefs.SetInt(modeKey, savedMode);
                else
                    PlayerPrefs.DeleteKey(modeKey);
                PlayerPrefs.Save();
            }
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator VelvetLineIsOnScreen()
        {
            _root.Loop.StartRun();
            _root.Sets.Activate("velvet");
            Rest();
            Ask("alice", "bob");
            var strip = Strip();
            Assert.IsTrue(strip.gameObject.activeInHierarchy, "the velvet result never came up");
            string line = strip.GetComponentInChildren<TMPro.TMP_Text>().text.ToLowerInvariant();
            Assert.IsFalse(line.Contains("office") || line.Contains("desk") || line.Contains("spreadsheet"), line);
            yield return Shoot("velvet", 1280, 720);
            yield return Shoot("velvet", 1024, 768);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator EpisodeLineStaysBehindTheChoiceAndOffAfterKeepWatching()
        {
            _root.Episode.Begin();
            yield return null;
            var episode = _root.Episode.Episode;
            episode.SkipOpening();
            yield return null;
            var panel = _root.Producer;
            bool counted = false;
            for (int i = 0; i < 250000 && episode.Card?.Kind != EpisodeCardKind.Choice; i++)
            {
                if (episode.Card != null)
                    episode.Answer(0);
                else if (!counted && episode.Phase == EpisodePhase.Midday)
                {
                    // The episode keeps running on its own clock. A card from that would hide the line.
                    episode.Sim.Clock.SetSpeed(0);
                    yield return null;
                    StringAssert.Contains("Moves left: 2", _root.Episode.Bar.Text);
                    foreach (var agent in _root.ActiveSim.Agents)
                        agent.Needs.Set(NeedType.Hunger, 0f);
                    panel.SetOpen(true);
                    panel.Choose(ProducerMove.PlantRumour);
                    panel.Pick(Agent("alice"));
                    panel.Pick(Agent("bob"));
                    panel.Ask();
                    yield return null;
                    Assert.IsFalse(panel.Open, "Ask left the panel open");
                    StringAssert.Contains("Moves left: 1", _root.Episode.Bar.Text);
                    panel.SetOpen(true);
                    panel.CancelMove();
                    Assert.AreEqual(2, _root.ActiveSim.Producer.MovesLeft, "Cancel did not return the charge");
                    yield return null;
                    StringAssert.Contains("Moves left: 2", _root.Episode.Bar.Text);
                    panel.SetOpen(false);
                    yield return null;
                    Assert.IsFalse(Strip().gameObject.activeInHierarchy, "Cancel in the panel came back above the button");
                    Rest();
                    // A confession is what made it midday, and that close-up hides the room, line included.
                    if (_root.CloseUp.Active)
                        _root.CloseUp.Leave();
                    panel.SetOpen(true);
                    panel.Choose(ProducerMove.PlantRumour);
                    var flags = BindingFlags.NonPublic | BindingFlags.Instance;
                    typeof(ProducerPanel).GetField("_a", flags).SetValue(panel, null);
                    typeof(ProducerPanel).GetField("_b", flags).SetValue(panel, null);
                    AgentSim first = null, second = null;
                    foreach (var agent in _root.ActiveSim.Agents)
                    {
                        bool booth = false;
                        foreach (var confession in _root.ActiveSim.Secrets.InBooth)
                            if (confession.Agent == agent)
                                booth = true;
                        if (booth)
                            continue;
                        if (first == null)
                            first = agent;
                        else
                        {
                            second = agent;
                            break;
                        }
                    }
                    Assert.IsNotNull(second, "nobody free to ask");
                    panel.Pick(first);
                    panel.Pick(second);
                    panel.Ask();
                    var shown = Strip();
                    Assert.IsTrue(shown.gameObject.activeInHierarchy, "the episode result never came up: " + panel.HistoryText);
                    Assert.IsFalse(Hits(shown, (RectTransform)_root.Episode.Bar.transform), "the result covers the Moves left bar");
                    TwoBubblesStayClear(shown);
                    yield return Shoot("episode", 1280, 720);
                    yield return Shoot("episode", 1024, 768);
                    counted = true;
                }
                else
                    episode.Step();
            }
            Assert.IsTrue(counted, "midday never came");
            var strip = Strip();
            Assert.AreEqual(EpisodeCardKind.Choice, episode.Card.Kind, "the choice never came");
            yield return null;
            Assert.IsFalse(strip.gameObject.activeInHierarchy, "the result showed on top of the choice");

            for (int i = 0; i < 250000 && episode.Card?.Kind != EpisodeCardKind.Wrap; i++)
            {
                if (episode.Card != null)
                    episode.Answer(0);
                else
                    episode.Step();
            }
            Assert.AreEqual(EpisodeCardKind.Wrap, episode.Card.Kind, "the wrap never came");
            yield return null;
            Assert.IsFalse(_root.Hud.Canvas.enabled, "the wrap left the HUD on");
            Assert.IsFalse(strip.gameObject.activeInHierarchy, "the result showed through the wrap");
            episode.KeepWatching();
            yield return null;
            Assert.IsTrue(_root.Hud.Canvas.enabled, "Keep watching left the HUD off");
            Assert.IsFalse(strip.gameObject.activeInHierarchy, "Keep watching brought an old line back");
        }

        void Rest()
        {
            var sim = _root.ActiveSim;
            sim.EarlySocialHook = false;
            sim.Brain = _ => Decision.Idle;
            sim.Clock.SetSpeed(1);
            foreach (var agent in sim.Agents)
            {
                agent.Needs.Set(NeedType.Hunger, 100f);
                agent.Needs.Set(NeedType.Energy, 100f);
            }
        }

        void Ask(string a, string b)
        {
            var panel = _root.Producer;
            panel.SetOpen(true);
            panel.Choose(ProducerMove.PlantRumour);
            panel.Pick(Agent(a));
            panel.Pick(Agent(b));
            panel.Ask();
        }

        RectTransform Strip() => (RectTransform)_root.Producer.transform.Find("Result");

        AgentSim Agent(string id)
        {
            foreach (var agent in _root.ActiveSim.Agents)
                if (agent.Id == id)
                    return agent;
            Assert.Fail("missing " + id);
            return null;
        }

        OfficeObject Booth()
        {
            foreach (var obj in _root.ActiveSim.Office.Objects)
                if (obj.Type == OfficeObject.ConfessionBooth)
                    return obj;
            Assert.Fail("missing booth");
            return null;
        }

        IEnumerator Until(System.Func<bool> done, string what)
        {
            for (float t = 0f; !done(); t += Time.unscaledDeltaTime)
            {
                Assert.Less(t, 8f, what + " never happened");
                yield return null;
            }
        }

        void TwoBubblesStayClear(RectTransform strip)
        {
            var views = _root.GetComponentsInChildren<AgentView>();
            Assert.GreaterOrEqual(views.Length, 2);
            _root.Bubbles.Show(views[0], "One line from the sofa.", 30f);
            _root.Bubbles.Show(views[1], "And another, just as long.", 30f);
            _root.Bubbles.Relayout();
            var bar = (RectTransform)_root.Episode.Bar.transform;
            foreach (var view in new[] { views[0], views[1] })
            {
                var frame = _root.Bubbles.FrameFor(view);
                Assert.IsNotNull(frame, view.name);
                Assert.IsFalse(Hits(frame, strip), "a bubble covers the result");
                Assert.IsFalse(Hits(frame, bar), "a bubble covers the episode bar");
            }
            var panels = (string[])typeof(SpeechBubbleLayer).GetField("Panels", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
            CollectionAssert.Contains(panels, EpisodeBar.Name);
            CollectionAssert.Contains(panels, "Producer/Result");
        }

        static bool Hits(RectTransform a, RectTransform b)
        {
            if (a == null || b == null || !a.gameObject.activeInHierarchy || !b.gameObject.activeInHierarchy)
                return false;
            Rect World(RectTransform rect)
            {
                var corners = new Vector3[4];
                rect.GetWorldCorners(corners);
                return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            }
            var left = World(a);
            var right = World(b);
            left.xMin += 1f;
            left.yMin += 1f;
            left.xMax -= 1f;
            left.yMax -= 1f;
            return left.width > 1f && left.height > 1f && left.Overlaps(right);
        }

        IEnumerator Shoot(string name, int width, int height)
        {
            var camera = _root.CameraRig.Camera;
            var canvas = _root.Hud.Canvas;
            var target = new RenderTexture(width, height, 24);
            var previous = camera.targetTexture;
            var mode = canvas.renderMode;
            try
            {
                camera.targetTexture = target;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 2f;
                Canvas.ForceUpdateCanvases();
                _root.Producer.ApplyLayout();
                yield return null;
                yield return null;
                Directory.CreateDirectory(Folder);
                string path = Path.Combine(Folder, name + "-" + width + "x" + height + ".png");
                if (!target.IsCreated())
                    target.Create();
                RenderPipeline.SubmitRenderRequest(camera, new UniversalRenderPipeline.SingleCameraRequest { destination = target });
                var active = RenderTexture.active;
                RenderTexture.active = target;
                var picture = new Texture2D(width, height, TextureFormat.RGB24, false);
                picture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                picture.Apply();
                RenderTexture.active = active;
                var pixels = picture.GetPixels32();
                var first = pixels[0];
                bool varied = false;
                for (int i = 0; i < pixels.Length; i += 64)
                    if (pixels[i].r != first.r || pixels[i].g != first.g || pixels[i].b != first.b)
                    {
                        varied = true;
                        break;
                    }
                File.WriteAllBytes(path, picture.EncodeToPNG());
                Object.Destroy(picture);
                Assert.IsTrue(varied, "frame is blank: " + path);
                Assert.Greater(new FileInfo(path).Length, 1000, path);
            }
            finally
            {
                canvas.renderMode = mode;
                canvas.worldCamera = null;
                camera.targetTexture = previous;
                target.Release();
            }
        }
    }
}
