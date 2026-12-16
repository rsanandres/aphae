using System.Collections;
using System.Collections.Generic;
using System.IO;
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

namespace Aphae.Tests
{
    [KeepsSavedSettings]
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
                Assert.AreEqual(0f, root.CameraRig.Model.Yaw, 0.05f, "Play kept the saved yaw");
                Assert.AreEqual(42f, root.CameraRig.Model.Pitch, 0.05f, "Play kept the saved pitch");
                Assert.AreEqual(26f, root.CameraRig.Model.Distance, 0.05f, "Play kept the saved distance");
                var sim = root.ActiveSim;
                sim.EarlySocialHook = false;
                sim.Brain = _ => Decision.Idle;
                sim.Clock.SetSpeed(3);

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

                string room = Path.Combine(folder, "studio-bubble.png");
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
                string selected = Path.Combine(folder, "studio-bubble-selected.png");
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

        [UnityTest]
        public IEnumerator TheWideViewHoldsTheBoothDesksSofaAndCoffeeBar()
        {
            int vsync = QualitySettings.vSyncCount;
            QualitySettings.vSyncCount = 0;
            Camera camera = null;
            RenderTexture taken = null;
            try
            {
                yield return SceneManager.LoadSceneAsync("Office");
                var root = Object.FindFirstObjectByType<GameRoot>();
                root.Loop.StartRun();
                AssertSavedWideView(root, "Play");

                root.CameraRig.Model.SetView(40f, 25f, 10f, Vector3.zero);
                root.CameraRig.Model.Snap();
                Assert.IsTrue(root.CameraRig.HomeBookmark.HasValue, "Home has no saved view");
                root.CameraRig.GoTo(root.CameraRig.HomeBookmark.Value, snap: true);
                AssertSavedWideView(root, "Home");

                root.Sets.Activate(PlayableSetController.OfficeSetId);
                root.Sets.Activate(PlayableSetController.DefaultSetId);
                AssertSavedWideView(root, "coming back");
                yield return null;

                camera = root.CameraRig.Camera;
                taken = new RenderTexture(1280, 720, 24);
                camera.targetTexture = taken;
                Assert.AreEqual(16f / 9f, camera.aspect, 0.02f, "the wide view is 16:9");

                var stage = Object.FindFirstObjectByType<PlayableSetStage>();
                var def = root.Sets.ActiveDefinition;
                AssertInFrame(camera, stage, def, "booth", 2.4f, "booth_back", "booth_left_wall", "booth_right_wall", "red_chair");
                AssertInFrame(camera, stage, def, "writer desk", 1.25f, "writer1_desk", "writer1_chair");
                AssertInFrame(camera, stage, def, "writer desk", 1.25f, "writer2_desk", "writer2_chair");
                AssertInFrame(camera, stage, def, "sofa", 1.1f, "lounge_back", "lounge_seats", "lounge_arm_l", "lounge_arm_r");
                AssertInFrame(camera, stage, def, "coffee bar", 1.45f, "coffee_bar");
            }
            finally
            {
                if (camera != null)
                    camera.targetTexture = null;
                if (taken != null)
                    taken.Release();
                QualitySettings.vSyncCount = vsync;
            }
        }

        [UnityTest]
        public IEnumerator TitleStaysInFrontAndPauseBlocksTheSetButton()
        {
            yield return SceneManager.LoadSceneAsync("Office");
            var root = Object.FindFirstObjectByType<GameRoot>();
            Assert.IsFalse(root.CameraRig.Model.IdleOrbit, "the title is orbiting the Studio");
            float yaw = root.CameraRig.Model.Yaw;
            float waited = 0f;
            while (waited < 3f)
            {
                waited += Time.unscaledDeltaTime;
                yield return null;
            }
            Assert.AreEqual(yaw, root.CameraRig.Model.Yaw, 0.5f, "the title camera moved");

            root.Loop.StartRun();
            root.Loop.Pause();
            var pause = root.Shell.transform.Find("Pause").GetComponent<CanvasGroup>();
            float faded = 0f;
            while ((!pause.blocksRaycasts || pause.alpha < 0.99f) && faded < 2f)
            {
                faded += Time.unscaledDeltaTime;
                yield return null;
            }
            yield return null;
            Assert.IsTrue(pause.blocksRaycasts, "the pause menu never started taking clicks");

            var dim = root.Shell.transform.Find("Dim").GetComponent<Image>();
            Assert.IsTrue(dim.raycastTarget);
            Assert.IsTrue(dim.GetComponent<CanvasGroup>().blocksRaycasts);
            var setButton = root.Hud.transform.Find("SetButton") as RectTransform;
            var resume = root.Shell.transform.Find("Pause/Body/Button Resume") as RectTransform;
            var settings = root.Shell.transform.Find("Pause/Body/Button Settings") as RectTransform;
            Assert.AreEqual("Dim", TopHit(Centre(setButton)).name, "the set button still takes the click");
            Assert.AreEqual("Button Resume", TopHit(Centre(resume)).name);
            Assert.AreEqual("Button Settings", TopHit(Centre(settings)).name);

            var pointer = new PointerEventData(EventSystem.current) { position = Centre(resume) };
            ExecuteEvents.Execute(resume.gameObject, pointer, ExecuteEvents.pointerClickHandler);
            Assert.IsTrue(root.Loop.IsPlaying, "Resume did not leave the pause menu");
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

        [UnityTest]
        public IEnumerator EverySetFitsANarrowWindowAndAWideOneIsAsItWas()
        {
            RenderTexture wide = null, narrow = null;
            Camera camera = null;
            try
            {
                yield return SceneManager.LoadSceneAsync("Office");
                var root = Object.FindFirstObjectByType<GameRoot>();
                root.Loop.StartRun();
                camera = root.CameraRig.Camera;
                wide = new RenderTexture(1280, 720, 24);
                narrow = new RenderTexture(1024, 768, 24);
                foreach (var asset in Resources.LoadAll<TextAsset>("Data/sets"))
                {
                    camera.targetTexture = wide;
                    root.Sets.Activate(asset.name);
                    yield return null;
                    yield return null;
                    var def = root.Sets.ActiveDefinition;
                    Assert.AreEqual(def.camera.fieldOfView, camera.fieldOfView, 0.01f, asset.name);

                    // The window changes shape while the set is open.
                    camera.targetTexture = narrow;
                    yield return null;
                    yield return null;
                    var stage = Object.FindFirstObjectByType<PlayableSetStage>();
                    var grid = def.grid;
                    foreach (int col in new[] { 0, grid.columns })
                    foreach (int row in new[] { 0, grid.rows })
                    {
                        var sim = new Vector2(grid.marginPixels + col * grid.cellSizePixels, grid.marginPixels + row * grid.cellSizePixels);
                        Vector3 seen = camera.WorldToViewportPoint(stage.ToWorld(sim, 0f));
                        Assert.That(seen.x, Is.InRange(0f, 1f), $"{asset.name}: the corner at {col}, {row} is off the side");
                        Assert.That(seen.y, Is.InRange(0f, 1f), $"{asset.name}: the corner at {col}, {row} is off the top or bottom");
                    }
                }
            }
            finally
            {
                if (camera != null)
                    camera.targetTexture = null;
                if (wide != null)
                    wide.Release();
                if (narrow != null)
                    narrow.Release();
            }
        }

        static void AssertSavedWideView(GameRoot root, string when)
        {
            Assert.AreEqual(0f, root.CameraRig.Model.Yaw, 0.05f, when);
            Assert.AreEqual(42f, root.CameraRig.Model.Pitch, 0.05f, when);
            Assert.AreEqual(26f, root.CameraRig.Model.Distance, 0.05f, when);
        }

        static void AssertInFrame(Camera camera, PlayableSetStage stage, PlayableSetDefinition def, string label, float top, params string[] rects)
        {
            int c0 = int.MaxValue, r0 = int.MaxValue, c1 = int.MinValue, r1 = int.MinValue;
            foreach (string name in rects)
            {
                SetBlockedRect rect = null;
                foreach (var candidate in def.blockedRects)
                    if (candidate.name == name)
                        rect = candidate;
                Assert.IsNotNull(rect, name);
                c0 = Mathf.Min(c0, rect.minCol);
                r0 = Mathf.Min(r0, rect.minRow);
                c1 = Mathf.Max(c1, rect.maxCol);
                r1 = Mathf.Max(r1, rect.maxRow);
            }
            var grid = def.grid;
            foreach (int col in new[] { c0, c1 + 1 })
            foreach (int row in new[] { r0, r1 + 1 })
            foreach (float height in new[] { 0.05f, top })
            {
                var sim = new Vector2(
                    grid.marginPixels + col * grid.cellSizePixels,
                    grid.marginPixels + row * grid.cellSizePixels);
                Vector3 vp = camera.WorldToViewportPoint(stage.ToWorld(sim, height));
                Assert.Greater(vp.z, 0f, label);
                Assert.That(vp.x, Is.InRange(0.02f, 0.98f), $"{label} x {vp.x}");
                Assert.That(vp.y, Is.InRange(0.02f, 0.98f), $"{label} y {vp.y}");
            }
        }

        [UnityTest]
        public IEnumerator AChosenVisitShowsTheRoomAndTheSeats()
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
                root.Loop.StartRun();
                var sim = root.ActiveSim;
                sim.Clock.SetSpeed(3);

                AgentSim confessor = null;
                float waited = 0f;
                while (confessor == null && waited < 120f)
                {
                    foreach (var agent in sim.Agents)
                    {
                        if (agent.UsingObject != null && agent.UsingObject.Type == OfficeObject.ConfessionBooth)
                        {
                            confessor = agent;
                            break;
                        }
                    }
                    waited += Time.unscaledDeltaTime;
                    yield return null;
                }
                Assert.IsNotNull(confessor, "nobody chose the booth");
                var view = ViewOf(root, confessor.Id);
                float bubbleWait = 0f;
                while (root.Bubbles.FrameFor(view) == null && bubbleWait < 8f)
                {
                    bubbleWait += Time.unscaledDeltaTime;
                    yield return null;
                }
                sim.Clock.SetSpeed(0);
                string reason = confessor.Reasons.Latest != null ? confessor.Reasons.Latest.Text : "";
                Assert.IsTrue(reason.IndexOf("confession", System.StringComparison.OrdinalIgnoreCase) >= 0, reason);
                root.CameraRig.Model.Release();
                root.Sets.ApplySavedView(true);
                yield return null;
                yield return null;

                camera = root.CameraRig.Camera;
                canvas = root.Hud.Canvas;
                taken = new RenderTexture(1280, 720, 24);
                camera.targetTexture = taken;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 2f;
                Canvas.ForceUpdateCanvases();
                yield return null;
                yield return null;
                root.Bubbles.Relayout();

                string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../../StudioShots"));
                Directory.CreateDirectory(folder);
                Capture(camera, taken, Path.Combine(folder, "studio-room.png"));
                root.Selection.Select(view);
                yield return null;
                yield return null;
                root.Bubbles.Relayout();
                Capture(camera, taken, Path.Combine(folder, "studio-selected.png"));
                root.Selection.Deselect();
                root.CameraRig.Model.Release();
                root.Sets.ApplySavedView(true);

                sim.Brain = _ => Decision.Idle;
                sim.Clock.SetSpeed(3);
                var sent = new System.Collections.Generic.HashSet<string>();
                float seated = 0f;
                while (seated < 40f && !SeatsHeld(sim))
                {
                    SendToEmptySeat(sim, sent, "writer_desk_1");
                    SendToEmptySeat(sim, sent, "lounge_left");
                    SendToEmptySeat(sim, sent, "pouf_left");
                    SendToEmptySeat(sim, sent, "coffee_bar");
                    seated += Time.unscaledDeltaTime;
                    yield return null;
                }
                Assert.IsTrue(SeatsHeld(sim), "a desk, a sofa, a pouf and the coffee machine should be in use");
                sim.Clock.SetSpeed(0);
                root.CameraRig.Model.Release();
                root.Sets.ApplySavedView(true);
                yield return null;
                yield return null;
                root.Bubbles.Relayout();
                Capture(camera, taken, Path.Combine(folder, "studio-seats.png"));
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

        static void SendToEmptySeat(Simulation sim, System.Collections.Generic.HashSet<string> sent, string stationId)
        {
            foreach (var agent in sim.Agents)
                if (agent.UsingObject != null && agent.UsingObject.Id == stationId)
                    return;
            OfficeObject station = null;
            foreach (var obj in sim.Office.Objects)
                if (obj.Id == stationId)
                    station = obj;
            if (station == null)
                return;
            foreach (var agent in sim.Agents)
            {
                if (sent.Contains(agent.Id))
                    continue;
                if (agent.UsingObject != null)
                    continue;
                agent.Execute(Decision.GoTo(station));
                sent.Add(agent.Id);
                return;
            }
        }

        static bool SeatsHeld(Simulation sim)
        {
            bool desk = false, sofa = false, pouf = false, coffee = false;
            foreach (var agent in sim.Agents)
            {
                var used = agent.UsingObject;
                if (used == null || used.Id == null)
                    continue;
                if (used.Id.StartsWith("writer_desk")) desk = true;
                if (used.Id.StartsWith("lounge")) sofa = true;
                if (used.Id.StartsWith("pouf")) pouf = true;
                if (used.Id == "coffee_bar") coffee = true;
            }
            return desk && sofa && pouf && coffee;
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
