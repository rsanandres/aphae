using System.Collections;
using System.IO;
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
            RenderTexture taken = null;
            try
            {
                yield return SceneManager.LoadSceneAsync("Office");
                var root = Object.FindFirstObjectByType<GameRoot>();
                Assert.IsNotNull(root.Sets);
                Assert.AreEqual("studio", root.Sets.ActiveSetId);
                Assert.IsFalse(root.Office.gameObject.activeInHierarchy);
                Assert.AreEqual(5, root.AgentViews.Count);

                root.Loop.StartRun();
                yield return null;
                root.ActiveSim.Clock.SetSpeed(2);
                var canvas = root.Hud.Canvas;
                camera = root.CameraRig.Camera;
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = 2f;

                float waited = 0f;
                while (root.Bubbles.VisibleCount == 0 && waited < 20f)
                {
                    waited += Time.unscaledDeltaTime;
                    yield return null;
                }
                Assert.Greater(root.Bubbles.VisibleCount, 0, "a line should appear in the studio");

                string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../../StudioShots"));
                Directory.CreateDirectory(folder);
                taken = new RenderTexture(1280, 720, 24);
                Canvas.ForceUpdateCanvases();
                string room = Path.Combine(folder, "studio-room.png");
                Capture(camera, taken, room);
                Assert.IsTrue(new FileInfo(room).Length > 1000, room);

                AgentView speaker = root.AgentViews[0];
                foreach (var view in root.AgentViews)
                {
                    if (root.Bubbles.TextFor(view.Agent.Name) != null)
                    {
                        speaker = view;
                        break;
                    }
                }
                root.Selection.Select(speaker);
                Assert.IsTrue(root.Inspector.Visible);
                Assert.Greater(speaker.Agent.Reasons.Recent.Count, 0);
                Assert.Greater(root.Inspector.Reasons.Text.Length, 0);
                Canvas.ForceUpdateCanvases();
                string selected = Path.Combine(folder, "studio-selected.png");
                Capture(camera, taken, selected);
                Assert.IsTrue(new FileInfo(selected).Length > 1000, selected);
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

        static void Capture(Camera camera, RenderTexture target, string path)
        {
            if (!target.IsCreated())
                target.Create();
            var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
            if (RenderPipeline.SupportsRenderRequest(camera, request))
                RenderPipeline.SubmitRenderRequest(camera, request);
            else
            {
                var previous = camera.targetTexture;
                camera.targetTexture = target;
                camera.Render();
                camera.targetTexture = previous;
            }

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
