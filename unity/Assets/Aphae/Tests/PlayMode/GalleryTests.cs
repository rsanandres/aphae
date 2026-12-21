using System.Collections;
using Aphae.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Aphae.Tests
{
    [KeepsSavedSettings]
    public class GalleryTests
    {
        readonly InputTestFixture _fixture = new();
        GalleryKeyboard _input;
        GameRoot _root;
        SetGallery _gallery;
        int _look;

        [UnitySetUp]
        public IEnumerator LoadOffice()
        {
            yield return SceneManager.LoadSceneAsync("Office");
            // UnitySetUp loads the real scene before installing the isolated input runtime.
            _fixture.Setup();
            _input = new GameObject("Test Keyboard").AddComponent<GalleryKeyboard>();
            _input.Device = InputSystem.AddDevice<Keyboard>();
            _root = Object.FindFirstObjectByType<GameRoot>();
            _root.Audio.AmbienceMuted = false;
            _gallery = Object.FindFirstObjectByType<SetGallery>();
            _look = _root.Styles.CurrentIndex;
            Assert.AreEqual(RunState.Title, _root.Loop.State);
        }

        [TearDown]
        public void Reset()
        {
            Time.timeScale = 1;
            if (_root != null && _root.Styles.CurrentIndex != _look)
                _root.Styles.Apply(_look);
            _fixture.TearDown();
            if (_input != null) Object.Destroy(_input.gameObject);
        }

        IEnumerator TapKey(Key key)
        {
            _input.State = new KeyboardState(key);
            yield return null;
            _input.State = new KeyboardState();
            yield return null;
        }

        void CheckOffice()
        {
            Assert.IsTrue(_root.isActiveAndEnabled);
            Assert.IsTrue(_root.Loop.IsPlaying);
            Assert.IsTrue(_root.Audio.Bed.isPlaying, "Ambient bed");
            Assert.IsTrue(_root.Audio.MurmurSource.isPlaying, "Murmur");
            Assert.AreEqual(.35f * _root.Audio.MusicVolume, _root.Audio.Bed.volume, .0001f);
            Assert.AreEqual(_root.Audio.SfxVolume, _root.Audio.OneShotSource.volume, .0001f);
            Assert.AreEqual(0, _gallery.transform.childCount);
            Assert.AreEqual(0f, _root.Shell.transform.Find("Dim").GetComponent<CanvasGroup>().alpha);
            foreach (string name in new[] { "Title", "Pause", "Settings" })
            {
                var panel = _root.Shell.transform.Find(name).GetComponent<CanvasGroup>();
                Assert.AreEqual(0f, panel.alpha, name);
                Assert.IsFalse(panel.blocksRaycasts, name);
            }
        }

        [UnityTest]
        public IEnumerator TitleGStartsOnlyThenEscapeRestoresSound()
        {
            yield return TapKey(Key.G);
            Assert.IsTrue(_root.isActiveAndEnabled);
            Assert.IsTrue(_root.Loop.IsPlaying);
            Assert.IsTrue(_root.Audio.Bed.isPlaying && _root.Audio.MurmurSource.isPlaying);
            yield return TapKey(Key.G);
            Assert.IsFalse(_root.isActiveAndEnabled);
            yield return TapKey(Key.Escape);
            CheckOffice();
        }

        [UnityTest]
        public IEnumerator EntryRestoresPopBaselineAndCancelsDrag()
        {
            yield return TapKey(Key.Space);
            yield return null;
            _root.Sets.Activate(PlayableSetController.OfficeSetId);
            yield return null;
            var furniture = Object.FindFirstObjectByType<ObjectView>();
            Assert.IsTrue(_root.Drag.Begin(furniture));
            var target = _root.AgentViews[0].transform;
            var baseline = target.localScale;
            _root.Feel.PopSeconds = 10;
            _root.Feel.Pop(target);
            yield return null;
            Assert.AreNotEqual(baseline, target.localScale);
            yield return TapKey(Key.G);
            Assert.IsFalse(_root.isActiveAndEnabled);
            Assert.IsFalse(_root.Drag.IsDragging);
            Assert.IsFalse(_root.Feel.IsPopping(target));
            Assert.AreEqual(baseline, target.localScale);
            yield return TapKey(Key.Escape);
            CheckOffice();
        }

        [UnityTest]
        public IEnumerator ImmediateGalleryAfterResumeCannotLeavePauseBlockingInput()
        {
            yield return TapKey(Key.Space);
            yield return TapKey(Key.Escape);
            yield return new WaitForSecondsRealtime(.4f);
            Assert.IsTrue(_root.Shell.PauseVisible);
            yield return TapKey(Key.G);
            Assert.AreEqual(RunState.Paused, _root.Loop.State);
            yield return TapKey(Key.Escape);
            yield return TapKey(Key.G);
            Assert.IsFalse(_root.isActiveAndEnabled);
            yield return TapKey(Key.Escape);
            CheckOffice();
        }

        [UnityTest]
        public IEnumerator EveryLookSurvivesFullCycleAndVelvetSwap()
        {
            yield return TapKey(Key.Space);
            _root.Sets.Activate(PlayableSetController.OfficeSetId);
            yield return null;
            _root.Audio.SetMurmur(true);
            yield return new WaitForSecondsRealtime(.5f);
            var camera = _root.CameraRig.Camera;
            var volume = Object.FindFirstObjectByType<Volume>();
            var assets = Resources.FindObjectsOfTypeAll<StyleAssets>()[0];
            for (int i = 0; i < 4; ++i)
            {
                _root.Styles.Apply(i);
                _root.CameraRig.GoTo(ObserverCameraRig.Wide, snap: true);
                yield return null;
                var position = camera.transform.position;
                var rotation = camera.transform.rotation;
                var profile = volume.sharedProfile;
                var pipeline = assets.pipeline;
                var state = (pipeline.renderScale, pipeline.msaaSampleCount, pipeline.upscalingFilter,
                    assets.outlineFeature.isActive, assets.quantizeFeature.isActive,
                    assets.ambientOcclusionFeature.isActive, RenderSettings.fog);
                foreach (string set in new[] { "Studio", "Velvet", "Arcade", "Pool", "Office" })
                {
                    yield return TapKey(Key.G);
                    Assert.IsFalse(camera.enabled);
                    Assert.IsFalse(volume.enabled);
                    var stage = _gallery.transform.Find(set);
                    Assert.IsNotNull(stage, set);
                    Assert.IsTrue(stage.GetComponentInChildren<Camera>().orthographic);
                    if (set != "Velvet") continue;
                    var original = stage.GetChild(0);
                    yield return TapKey(Key.Tab);
                    Assert.IsTrue(original == null);
                    Assert.AreEqual(i, _root.Styles.CurrentIndex);
                }
                yield return TapKey(Key.G);
                CheckOffice();
                Assert.AreEqual(.3f * _root.Audio.SfxVolume, _root.Audio.MurmurSource.volume, .0001f);
                Assert.IsTrue(camera.enabled && volume.enabled);
                Assert.AreSame(profile, volume.sharedProfile);
                Assert.Less(Vector3.Distance(position, camera.transform.position), .01f);
                Assert.Less(Quaternion.Angle(rotation, camera.transform.rotation), .1f);
                Assert.AreEqual(i, _root.Styles.CurrentIndex);
                Assert.AreEqual(state, (pipeline.renderScale, pipeline.msaaSampleCount, pipeline.upscalingFilter,
                    assets.outlineFeature.isActive, assets.quantizeFeature.isActive,
                    assets.ambientOcclusionFeature.isActive, RenderSettings.fog));
            }
        }
    }
}
