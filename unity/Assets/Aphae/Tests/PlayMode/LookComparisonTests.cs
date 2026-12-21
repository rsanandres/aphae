using System.Collections;
using System.Linq;
using Aphae.Core;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Aphae.Tests
{
    [KeepsSavedSettings]
    public class LookComparisonTests : SetRoomTests
    {
        protected override string SetId => "studio";
        static readonly string[] Rooms = { "studio", "velvet", "arcade", "pool", "story_room" };
        PlayableSetController Sets => _root.Sets;
        UniversalRenderPipelineAsset Pipeline => (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;

        void Click(string path)
        {
            var button = _root.Shell.transform.Find(path).GetComponent<Button>();
            Assert.IsTrue(button.isActiveAndEnabled && button.IsInteractable(), path);
            button.onClick.Invoke();
        }

        void Begin()
        {
            _root.Loop.Pause();
            _root.Shell.OpenSettings(true);
            _root.Shell.Refresh(instant: true);
            Click("Settings/Body/Button Compare");
            Assert.IsTrue(_root.Shell.Comparing);
            Assert.IsFalse(_root.Shell.SettingsVisible);
        }

        byte[] State() => SavedGame.Write(Sets.ActiveSetId, _root.RunSeed, Sets.Visited(), _root.Episode.Episode);

        [UnityTest]
        public IEnumerator CompareKeepsTheShotAndCancelWritesNothing()
        {
            Open();
            foreach (string room in Rooms)
            {
                Sets.Activate(room);
                yield return Frames(4);
                Begin();
                yield return Frames(2);
                var sim = Sim;
                var before = State();
                var views = _root.AgentViews.ToArray();
                var parts = views.SelectMany(v => v.GetComponentsInChildren<MeshFilter>(true)).ToArray();
                var shapes = parts.Select(p => p.sharedMesh).ToArray();
                var face = parts.First(p => !p.TryGetComponent<StyledRenderer>(out _)).GetComponent<MeshRenderer>();
                var original = face.sharedMaterial;
                var camera = View.transform.position;
                var rotation = View.transform.rotation;
                var status = _root.Hud.transform.Find("StatusBar").GetComponent<Image>();
                var color = status.color;
                foreach (string look in new[] { "Paper", "Noir", "Pixel", "Night", "Pixel" })
                {
                    int key = System.Array.IndexOf(Sets.ActiveDefinition.supportedLooks, look) + 1;
                    Click($"Compare looks/Button {key}  {look}");
                    yield return Frames(3);
                    Assert.AreEqual(look, Sets.CurrentLookName);
                    Assert.IsFalse(PlayerPrefs.HasKey("aphae.look." + room));
                    Assert.AreSame(sim, Sim);
                    CollectionAssert.AreEqual(before, State(), room + " " + look);
                    CollectionAssert.AreEqual(views, _root.AgentViews);
                    CollectionAssert.AreEqual(shapes, parts.Select(p => p.sharedMesh));
                    Assert.Less(Vector3.Distance(camera, View.transform.position), .001f);
                    Assert.Less(Quaternion.Angle(rotation, View.transform.rotation), .05f);
                    bool styled = look == "Noir" || look == "Pixel";
                    Assert.AreEqual(styled, face.sharedMaterial != original);
                    Assert.AreEqual(styled, status.color != color);
                    Assert.AreEqual(look == "Pixel" ? 1f / 3 : 1f, Pipeline.renderScale, .001f);
                    Assert.AreEqual(look == "Pixel" ? UpscalingFilterSelection.Point : UpscalingFilterSelection.Auto, Pipeline.upscalingFilter);
                    Assert.AreEqual(look != "Pixel", View.allowMSAA);
                    Assert.IsTrue(Stage.GetComponentsInChildren<MeshRenderer>().All(r =>
                        r.sharedMaterial != null && r.sharedMaterial.name != "Default-Material" &&
                        (!styled || r.sharedMaterial.name.StartsWith(look + " "))), room);
                }
                Click("Compare looks/Button Cancel");
                Assert.IsFalse(_root.Shell.Comparing);
                Assert.IsTrue(_root.Shell.SettingsVisible);
                Assert.AreEqual("Night", Sets.CurrentLookName);
                Assert.AreSame(original, face.sharedMaterial);
                Assert.AreEqual(color, status.color);
                Assert.IsFalse(PlayerPrefs.HasKey("aphae.look." + room));
                _root.Loop.Resume();
            }
        }

        [UnityTest]
        public IEnumerator VelvetDuetKeepsItsBeatAndBothMicrophones()
        {
            Open();
            var velvet = PlayableSetDefinition.Load("velvet");
            Sets.Show("velvet", PlayableSetBuilder.CreateSimulation(velvet, 7));
            Sim.EarlySocialHook = false;
            Sim.Brain = _ => Decision.Idle;
            foreach (var agent in Sim.Agents)
                agent.Needs.Set(NeedType.Hunger, 25f);
            Who("bob").Relationships.With(Who("emma").Name).Affinity = -12;
            yield return Frames(3);
            _root.Hud.transform.Find("DuetButton").GetComponent<Button>().onClick.Invoke();
            yield return Until(() => Sim.Duet.Beat >= 8.2f, 30, "No chorus");
            Begin();
            yield return Frames(2);
            var before = State();
            float beat = Sim.Duet.Beat;
            foreach (var look in velvet.supportedLooks)
            {
                Sets.PreviewLook(look);
                yield return Frames(3);
                Assert.AreEqual(beat, Sim.Duet.Beat);
                CollectionAssert.AreEqual(before, State());
                foreach (var (id, part) in new[] { ("emma", "Microphone stand"), ("clara", "Harmony stand") })
                {
                    var actor = (VelvetCharacter)ViewOf(id).Visual;
                    Assert.AreEqual(CharacterPose.Sing, actor.Pose);
                    var stand = Stage.GetComponentsInChildren<Renderer>().Single(r => r.name == part);
                    Assert.Less(stand.bounds.SqrDistance(actor.RightHandPoint), .01f, look + " " + id);
                }
            }
            Click("Compare looks/Button Cancel");
            _root.Loop.Resume();
            yield return Frames(3);
            Assert.Greater(Sim.Duet.Beat, beat);
        }

        IEnumerator KeyPress(Key key)
        {
            _keys.State = new KeyboardState(key);
            yield return null;
            _keys.State = new KeyboardState();
            yield return null;
        }

        [UnityTest]
        public IEnumerator KeepIsLocalAndTheGalleryAndOfficeRestoreTheirOwnPresentation()
        {
            Open();
            yield return Frames(3);
            _fixture = new InputTestFixture();
            _fixture.Setup();
            _keys = new GameObject("Look keyboard").AddComponent<GalleryKeyboard>();
            _keys.Device = InputSystem.AddDevice<Keyboard>();
            yield return KeyPress(Key.Digit3);
            Assert.AreEqual("Noir", Sets.CurrentLookName);
            Begin();
            yield return KeyPress(Key.Tab);
            Assert.AreEqual("Pixel", Sets.CurrentLookName);
            Assert.AreEqual("Noir", PlayerPrefs.GetString("aphae.look.studio"));
            yield return KeyPress(Key.Escape);
            Assert.AreEqual("Noir", Sets.CurrentLookName);
            Assert.IsTrue(_root.Shell.SettingsVisible);
            Begin();
            yield return KeyPress(Key.Digit4);
            Click("Compare looks/Button Keep");
            Assert.AreEqual("Pixel", PlayerPrefs.GetString("aphae.look.studio"));
            _root.Loop.Resume();
            yield return KeyPress(Key.G);
            Assert.AreEqual(1f, Pipeline.renderScale);
            yield return KeyPress(Key.Escape);
            Assert.AreEqual("Pixel", Sets.CurrentLookName);
            Assert.AreEqual(1f / 3, Pipeline.renderScale, .001f);
            Sets.Activate("pool");
            Assert.AreEqual("Night", Sets.CurrentLookName);
            Sets.SelectLook("Noir");
            Sets.Activate("office");
            _root.Styles.Apply(2);
            Sets.Activate("studio");
            Assert.AreEqual("Pixel", Sets.CurrentLookName);
            var small = new RenderTexture(800, 450, 24);
            try
            {
                View.targetTexture = small;
                yield return Frames(3);
                Assert.AreEqual(.5f, Pipeline.renderScale, .001f);
                Sets.Activate("pool");
                Assert.AreEqual("Noir", Sets.CurrentLookName);
                Assert.AreEqual(1f, Pipeline.renderScale);
                Sets.Activate("office");
                Assert.AreEqual(2, _root.Styles.CurrentIndex);
                Assert.AreEqual(2, PlayerPrefs.GetInt("aphae.look"));
                Assert.AreEqual(.5f, Pipeline.renderScale, .001f);
            }
            finally
            {
                View.targetTexture = _target;
                small.Release();
                Object.Destroy(small);
            }
        }
    }
}
