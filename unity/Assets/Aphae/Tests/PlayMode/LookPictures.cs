using System.Collections;
using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aphae.Tests
{
    // This also runs on the original two-look build for matched before frames.
    [KeepsSavedSettings]
    public class LookPictures : SetRoomTests
    {
        protected override string SetId => "studio";

        [UnityTest, Timeout(300000)]
        public IEnumerator SameFrame()
        {
            AskForAFolder();
            Open();
            foreach (var room in new[] { "studio", "velvet", "arcade", "pool", "story_room" })
            {
                var data = PlayableSetDefinition.Load(room);
                _root.Sets.Show(room, PlayableSetBuilder.CreateSimulation(data, 7));
                Sim.EarlySocialHook = false;
                Sim.Brain = _ => Decision.Idle;
                Time.timeScale = 1;
                yield return Frames(40);
                Time.timeScale = 0;
                // Clear the Studio monitor and the Story room tripod. Same free cells on both builds.
                if (room == "studio")
                    Who("emma").Position = data.CellToSim(50, 10);
                if (room == "story_room")
                {
                    Who("clara").Position = data.CellToSim(46, 19);
                    Who("alice").Position = data.CellToSim(41, 23);
                    Who("emma").Position = data.CellToSim(35, 18);
                    Who("bob").Position = data.CellToSim(30, 25);
                    Who("dave").Position = data.CellToSim(25, 18);
                }
                foreach (var view in _root.AgentViews)
                    view.Snap();
                foreach (int width in new[] { 1024, 1280 })
                {
                    int height = width == 1024 ? 768 : 720;
                    Size(width, height);
                    foreach (string look in data.supportedLooks)
                    {
                        _root.Sets.PreviewLook(look);
                        yield return Picture($"{room}-{look}-{width}x{height}", look);
                    }
                }
            }

            // An unobstructed line across the front of the Arcade, at the live cast scale.
            var arcade = PlayableSetDefinition.Load("arcade");
            _root.Sets.Show("arcade", PlayableSetBuilder.CreateSimulation(arcade, 7));
            Time.timeScale = 0;
            for (int i = 0; i < _root.AgentViews.Count; i++)
            {
                var view = _root.AgentViews[i];
                view.Agent.Position = arcade.WorldXZToSim(3.2f - i * 1.6f, -4.28f);
                view.Snap();
            }
            yield return Look(new Vector3(0, 1, -4.28f), 0, 18, 9.5f);
            foreach (string look in arcade.supportedLooks)
            {
                _root.Sets.PreviewLook(look);
                yield return Picture("cast-" + look, look);
            }

            // Use the same marks and camera as the Studio wide shot.
            var studio = PlayableSetDefinition.Load(SetId);
            _root.Sets.Show(SetId, PlayableSetBuilder.CreateSimulation(studio, 7));
            Sim.EarlySocialHook = false;
            Sim.Brain = _ => Decision.Idle;
            yield return Frames(40);
            Who("emma").Position = studio.CellToSim(50, 10);
            ViewOf("emma").Snap();
            _root.Sets.ApplySavedView(true);
            var shell = _root.Shell;
            var canvas = shell.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = View;
            canvas.planeDistance = .45f;
            _root.Loop.Pause();
            shell.OpenSettings(true);
            shell.Refresh(instant: true);
            foreach (int width in new[] { 1024, 1280 })
            {
                int height = width == 1024 ? 768 : 720;
                Size(width, height);
                _root.Sets.PreviewLook("Night");
                yield return Shoot($"settings-{width}x{height}");
                var compare = shell.transform.Find("Settings/Body/Button Compare");
                if (compare == null)
                    continue;
                compare.GetComponent<Button>().onClick.Invoke();
                _root.Sets.PreviewLook("Noir");
                yield return Shoot($"compare-{width}x{height}");
                shell.transform.Find("Compare looks/Button Cancel").GetComponent<Button>().onClick.Invoke();
            }
        }

        // In play the HUD is a native-resolution overlay. A batch-mode camera request
        // omits overlays, so draw its point-upscaled room first, then the HUD at 1:1.
        IEnumerator Picture(string file, string look)
        {
            if (look != "Pixel")
            {
                yield return Shoot(file);
                yield break;
            }
            var pipeline = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            var hud = _root.Hud;
            var scene = new RenderTexture(_target.width, _target.height, 24);
            var panel = UiKit.MakeRect("Room", hud.transform);
            var background = panel.gameObject.AddComponent<RawImage>();
            var mask = View.cullingMask;
            float scale = pipeline.renderScale;
            var layers = hud.GetComponentsInChildren<Transform>(true);
            var original = System.Array.ConvertAll(layers, part => part.gameObject.layer);
            try
            {
                foreach (var part in layers)
                    part.gameObject.layer = 5;
                View.cullingMask = mask & ~(1 << 5);
                yield return Frames(3);
                scene.Create();
                RenderPipeline.SubmitRenderRequest(View, new UniversalRenderPipeline.SingleCameraRequest { destination = scene });
                background.texture = scene;
                panel.SetAsFirstSibling();
                UiKit.Stretch(panel);
                View.cullingMask = 1 << 5;
                pipeline.renderScale = 1;
                yield return Shoot(file);
            }
            finally
            {
                View.cullingMask = mask;
                pipeline.renderScale = scale;
                for (int i = 0; i < layers.Length; i++)
                    if (layers[i] != null)
                        layers[i].gameObject.layer = original[i];
                Object.Destroy(panel.gameObject);
                scene.Release();
                Object.Destroy(scene);
            }
        }

        void Size(int width, int height)
        {
            View.targetTexture = null;
            _target.Release();
            Object.Destroy(_target);
            _target = new RenderTexture(width, height, 24);
            View.targetTexture = _target;
        }
    }
}
