using System.Collections;
using System.IO;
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
    public class StudioPlayTests
    {
        [UnityTest]
        public IEnumerator PlayShowsTheCastWithSelectionBubbleAndInspector()
        {
            int vsync = QualitySettings.vSyncCount;
            QualitySettings.vSyncCount = 0;
            Camera camera = null;
            Canvas canvas = null;
            RenderTexture taken = null;
            try
            {
                yield return SceneManager.LoadSceneAsync("Office");
                var root = Object.FindFirstObjectByType<GameRoot>();
                Assert.IsNotNull(root.Sets);
                Assert.AreEqual(PlayableSetController.DefaultSetId, "studio");
                Assert.AreEqual("studio", root.Sets.ActiveSetId);
                Assert.IsFalse(root.Office.gameObject.activeInHierarchy);
                Assert.AreEqual(5, root.AgentViews.Count);

                root.Loop.StartRun();
                var sim = root.ActiveSim;
                sim.EarlySocialHook = false;
                sim.Brain = _ => Decision.Idle;
                sim.Clock.SetSpeed(8);

                var bob = FindAgent(sim, "bob");
                var clara = FindAgent(sim, "clara");
                var alice = FindAgent(sim, "alice");
                var couch = FindObject(sim, "lounge_center");
                var coffee = FindObject(sim, "coffee_bar");
                var booth = FindBooth(sim);
                bob.Execute(Decision.GoTo(couch));
                clara.Execute(Decision.GoTo(coffee));
                FindAgent(sim, "dave").Execute(Decision.Idle);
                FindAgent(sim, "emma").Execute(Decision.Idle);

                float waited = 0f;
                while ((bob.UsingObject != couch || clara.UsingObject != coffee) && waited < 25f)
                {
                    waited += Time.unscaledDeltaTime;
                    yield return null;
                }
                Assert.AreSame(couch, bob.UsingObject, "bob should be sitting");
                Assert.AreSame(coffee, clara.UsingObject, "clara should be at the coffee machine");

                alice.Execute(Decision.GoTo(booth));
                var aliceView = ViewOf(root, "alice");
                waited = 0f;
                while ((alice.UsingObject != booth || root.Bubbles.FrameFor(aliceView) == null) && waited < 25f)
                {
                    waited += Time.unscaledDeltaTime;
                    yield return null;
                }
                Assert.AreSame(booth, alice.UsingObject, "alice should be confessing");
                sim.Clock.SetSpeed(0);
                yield return null;

                camera = root.CameraRig.Camera;
                canvas = root.Hud.Canvas;
                Assert.AreEqual(RenderMode.ScreenSpaceOverlay, canvas.renderMode);
                var setButton = (RectTransform)root.Hud.transform.Find("SetButton");
                var statusBar = (RectTransform)root.Hud.transform.Find("StatusBar");
                AssertBubbleOverHead(camera, aliceView, root.Bubbles.FrameFor(aliceView), setButton, statusBar, overlay: true);

                string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../../StudioShots"));
                Directory.CreateDirectory(folder);
                taken = new RenderTexture(1280, 720, 24);
                // Draw the same overlay into a 1280x720 frame. LateUpdate has to run
                // after the canvas is on this camera, or the bubble keeps its old place.
                camera.targetTexture = taken;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 2f;
                Canvas.ForceUpdateCanvases();
                yield return null;
                yield return null;
                root.Bubbles.Relayout();
                AssertBubbleOverHead(camera, aliceView, root.Bubbles.FrameFor(aliceView), setButton, statusBar, overlay: false);

                string room = Path.Combine(folder, "studio-room.png");
                Capture(camera, taken, room);
                Assert.IsTrue(new FileInfo(room).Length > 1000, room);

                root.Selection.Select(aliceView);
                Assert.IsTrue(root.Inspector.Visible);
                Assert.Greater(aliceView.Agent.Reasons.Recent.Count, 0);
                Assert.Greater(root.Inspector.Reasons.Text.Length, 0);
                yield return null;
                yield return null;
                root.Bubbles.Relayout();
                AssertBubbleOverHead(camera, aliceView, root.Bubbles.FrameFor(aliceView), setButton, statusBar, overlay: false);
                string selected = Path.Combine(folder, "studio-selected.png");
                Capture(camera, taken, selected);
                Assert.IsTrue(new FileInfo(selected).Length > 1000, selected);
            }
            finally
            {
                if (canvas != null)
                {
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                    canvas.worldCamera = null;
                }
                if (camera != null)
                    camera.targetTexture = null;
                if (taken != null)
                    taken.Release();
                QualitySettings.vSyncCount = vsync;
            }
        }

        static void AssertBubbleOverHead(Camera camera, AgentView speaker, RectTransform frame, RectTransform setButton, RectTransform statusBar, bool overlay)
        {
            Assert.IsNotNull(frame, "a line should sit on the speaker");
            Vector3 head = camera.WorldToScreenPoint(speaker.Visual.BubbleAnchor.position);
            Assert.Greater(head.z, 0f, "the speaker is off screen");
            Rect bubble = ScreenRect(frame, overlay ? null : camera);
            float midX = (bubble.xMin + bubble.xMax) * 0.5f;
            Assert.Less(Mathf.Abs(midX - head.x), 80f, $"bubble x {midX} is far from the head at {head.x}");
            Assert.Greater(bubble.yMin, head.y - 48f, "the bubble dropped below the head");
            Assert.Less(bubble.yMin, head.y + 160f, "the bubble left the head for the top of the screen");
            Assert.IsFalse(Overlaps(bubble, ScreenRect(setButton, overlay ? null : camera)), "the bubble covers the set label");
            Assert.IsFalse(Overlaps(bubble, ScreenRect(statusBar, overlay ? null : camera)), "the bubble covers the clock");
        }

        static Rect ScreenRect(RectTransform rect, Camera eventCamera)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            if (eventCamera == null)
                return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            Vector3 a = eventCamera.WorldToScreenPoint(corners[0]);
            Vector3 b = eventCamera.WorldToScreenPoint(corners[2]);
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }

        static bool Overlaps(Rect a, Rect b) =>
            a.xMin < b.xMax - 1f && a.xMax > b.xMin + 1f && a.yMin < b.yMax - 1f && a.yMax > b.yMin + 1f;

        static AgentSim FindAgent(Simulation sim, string id)
        {
            foreach (var agent in sim.Agents)
                if (agent.Id == id)
                    return agent;
            Assert.Fail("missing " + id);
            return null;
        }

        static AgentView ViewOf(GameRoot root, string id)
        {
            foreach (var view in root.AgentViews)
                if (view.Agent.Id == id)
                    return view;
            Assert.Fail("missing view " + id);
            return null;
        }

        static OfficeObject FindObject(Simulation sim, string id)
        {
            foreach (var obj in sim.Office.Objects)
                if (obj.Id == id)
                    return obj;
            Assert.Fail("missing " + id);
            return null;
        }

        static OfficeObject FindBooth(Simulation sim)
        {
            foreach (var obj in sim.Office.Objects)
                if (obj.Type == OfficeObject.ConfessionBooth)
                    return obj;
            Assert.Fail("missing booth");
            return null;
        }

        static void Capture(Camera camera, RenderTexture target, string path)
        {
            if (!target.IsCreated())
                target.Create();
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            if (RenderPipeline.SupportsRenderRequest(camera, request))
                RenderPipeline.SubmitRenderRequest(camera, request);
            else
                camera.Render();

            var previousActive = RenderTexture.active;
            RenderTexture.active = target;
            var tex = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            tex.Apply();
            RenderTexture.active = previousActive;

            var pixels = tex.GetPixels32();
            bool varied = false;
            var first = pixels[0];
            for (int i = 0; i < pixels.Length; i += 64)
            {
                if (pixels[i].r != first.r || pixels[i].g != first.g || pixels[i].b != first.b)
                {
                    varied = true;
                    break;
                }
            }
            byte[] png = tex.EncodeToPNG();
            Object.Destroy(tex);
            Assert.IsTrue(varied, "frame is blank: " + path);
            File.WriteAllBytes(path, png);
        }
    }
}
