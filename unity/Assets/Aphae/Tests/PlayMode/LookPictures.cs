using System.Collections;
using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;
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
            foreach (var room in new[] { "studio", "arcade", "pool", "story_room" })
            {
                var data = PlayableSetDefinition.Load(room);
                _root.Sets.Show(room, PlayableSetBuilder.CreateSimulation(data, 7));
                Sim.EarlySocialHook = false;
                Sim.Brain = _ => Decision.Idle;
                Time.timeScale = 1;
                yield return Frames(40);
                Time.timeScale = 0;
                foreach (int width in new[] { 1024, 1280 })
                {
                    int height = width == 1024 ? 768 : 720;
                    Size(width, height);
                    foreach (string look in data.supportedLooks)
                    {
                        _root.Sets.PreviewLook(look);
                        yield return Shoot($"{room}-{look}-{width}x{height}");
                    }
                }
            }

            // A cast call at the front of the Studio, at the same scale as in play.
            var studio = PlayableSetDefinition.Load(SetId);
            _root.Sets.Show(SetId, PlayableSetBuilder.CreateSimulation(studio, 7));
            for (int i = 0; i < _root.AgentViews.Count; i++)
            {
                var view = _root.AgentViews[i];
                view.Agent.Position = studio.WorldXZToSim(3.2f - i * 1.6f, -3.9f);
                view.Snap();
            }
            yield return Look(new Vector3(0, 1, -3.9f), 0, 20, 9.5f);
            foreach (string look in studio.supportedLooks)
            {
                _root.Sets.PreviewLook(look);
                yield return Shoot("cast-" + look);
            }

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
