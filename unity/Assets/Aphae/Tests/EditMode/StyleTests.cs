using System.Collections.Generic;
using Aphae.Core;
using Aphae.EditorTools;
using Aphae.Game;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Aphae.Tests
{
    public class StyleTests
    {
        TestStage _stage;

        [SetUp]
        public void SetUp() => _stage = new TestStage();

        [TearDown]
        public void TearDown() => _stage.Dispose();

        [Test]
        public void TheProjectHasEveryStyleAsset()
        {
            var assets = StyleStateGuard.LoadAssets();
            Assert.IsNotNull(assets);
            Assert.IsTrue(assets.IsComplete);
            Assert.AreEqual("Aphae/Toon", assets.toon.shader.name);
            Assert.AreEqual("Universal Render Pipeline/Lit", assets.clay.shader.name);
            Assert.IsInstanceOf<FullScreenPassRendererFeature>(assets.outlineFeature);
        }

        [Test]
        public void ThereAreFourLooks()
        {
            var names = new List<string>();
            foreach (var look in _stage.Styles.Presets)
                names.Add(look.Name);
            CollectionAssert.AreEqual(new[] { "Toon", "Flat diorama", "Pixelated", "Clay" }, names);
        }

        [Test]
        public void EveryLookDressesEveryPartInItsOwnShaderFamily()
        {
            var office = _stage.BuildOffice(new Simulation(1));
            Assert.Greater(_stage.Styles.Parts.Count, 100);

            for (int i = 0; i < _stage.Styles.Presets.Count; i++)
            {
                _stage.Styles.Apply(i);
                var look = _stage.Styles.Current;
                foreach (var part in _stage.Styles.Parts)
                {
                    var material = part.Renderer.sharedMaterial;
                    string label = $"{look.Name}: {part.name}";
                    Assert.IsNotNull(material, label);
                    Assert.IsNotNull(part.Filter.sharedMesh, label);
                    string expected = part.Kind == SurfaceKind.Glow ? "Aphae/Glow"
                        : part.Kind == SurfaceKind.Transparent ? "Aphae/Transparent"
                        : look.ClaySurface ? "Universal Render Pipeline/Lit" : "Aphae/Toon";
                    Assert.AreEqual(expected, material.shader.name, label);
                }
            }
            Assert.IsNotNull(office);
        }

        [Test]
        public void SwitchingLooksAndBackReusesTheSameMaterialsAndMeshes()
        {
            _stage.BuildOffice(new Simulation(1));
            var styles = _stage.Styles;
            styles.Apply(0);
            var firstMaterials = new List<Material>();
            var firstMeshes = new List<Mesh>();
            foreach (var part in styles.Parts)
            {
                firstMaterials.Add(part.Renderer.sharedMaterial);
                firstMeshes.Add(part.Filter.sharedMesh);
            }

            for (int i = 1; i < styles.Presets.Count; i++)
                styles.Apply(i);
            int materials = styles.MaterialCount, meshes = styles.MeshCount;
            for (int i = 0; i < styles.Presets.Count; i++)
                styles.Apply(i);
            styles.Apply(0);

            Assert.AreEqual(materials, styles.MaterialCount, "no new materials on the second time round");
            Assert.AreEqual(meshes, styles.MeshCount, "no new meshes on the second time round");
            for (int i = 0; i < styles.Parts.Count; i++)
            {
                Assert.AreSame(firstMaterials[i], styles.Parts[i].Renderer.sharedMaterial);
                Assert.AreSame(firstMeshes[i], styles.Parts[i].Filter.sharedMesh);
            }
        }

        [Test]
        public void APartCanChangeColourAndKindAndKeepsItAcrossLooks()
        {
            var styles = _stage.Styles;
            styles.Apply(0);
            var screen = styles.AddPart(_stage.Root.transform, "Screen", Shape.Box(0.5f, 0.3f, 0.01f), Palette.ScreenOff);
            Assert.AreEqual("Aphae/Toon", screen.Renderer.sharedMaterial.shader.name);

            screen.Set(Palette.ScreenOn, SurfaceKind.Glow, 1.5f);
            Assert.AreEqual("Aphae/Glow", screen.Renderer.sharedMaterial.shader.name);
            styles.Apply(3);
            Assert.AreEqual("Aphae/Glow", screen.Renderer.sharedMaterial.shader.name);
            Assert.AreEqual(Palette.ScreenOn, screen.Color);
        }

        [Test]
        public void ShadowBandsAreTintedNeverBlack()
        {
            foreach (var look in _stage.Styles.Presets)
            {
                if (look.ClaySurface)
                    continue;
                Color shadow = look.ShadowOf(Palette.FloorBase);
                Assert.Greater(shadow.maxColorComponent, 0.3f, look.Name);
                Assert.Less(shadow.grayscale, Palette.FloorBase.grayscale, look.Name);
            }
        }

        [Test]
        public void ThePixelatedLookRendersAtAWholeNumberFraction()
        {
            Assert.AreEqual(2, StylePreset.PixelScale(543, 270));
            Assert.AreEqual(3, StylePreset.PixelScale(720, 270));
            Assert.AreEqual(4, StylePreset.PixelScale(1080, 270));
            Assert.AreEqual(5, StylePreset.PixelScale(1440, 270));
            Assert.AreEqual(1, StylePreset.PixelScale(200, 270));

            var assets = StyleStateGuard.LoadAssets();
            _stage.Styles.Apply(2);
            int k = StylePreset.PixelScale(_stage.Camera.pixelHeight, 270);
            Assert.AreEqual(1f / k, assets.pipeline.renderScale, 0.0001f);
            Assert.AreEqual(UpscalingFilterSelection.Point, assets.pipeline.upscalingFilter);
            Assert.IsTrue(assets.outlineFeature.isActive);
            Assert.IsFalse(assets.ambientOcclusionFeature.isActive);

            _stage.Styles.Apply(3);
            Assert.AreEqual(1f, assets.pipeline.renderScale);
            Assert.IsTrue(assets.ambientOcclusionFeature.isActive);
            Assert.IsFalse(assets.outlineFeature.isActive);
        }

        [Test]
        public void DisposingPutsTheSharedAssetsBackToNeutral()
        {
            _stage.Styles.Apply(2);
            Assert.IsNotNull(StyleStateGuard.Problem());
            _stage.Styles.Dispose();
            Assert.IsNull(StyleStateGuard.Problem());
        }
    }

    public class ProjectSetupTests
    {
        // Setup opens the office scene on its own, which closes every other loaded scene without
        // asking. A clean active scene is not enough: one loaded beside it can hold unsaved work.
        [Test]
        public void SetupDoesNothingWhileAnyLoadedSceneHasUnsavedChanges()
        {
            Scene active = SceneManager.GetActiveScene();
            Assume.That(!active.isDirty, "the open scene has unsaved changes of its own");

            // Unity's batch runner starts in an untitled scene. Unity requires a
            // saved scene before it will allow another one to open alongside it.
            bool bootstrap = Application.isBatchMode && SceneManager.sceneCount == 1 &&
                string.IsNullOrEmpty(active.path);
            if (bootstrap)
                active = EditorSceneManager.OpenScene("Assets/Scenes/Office.unity");
            Assume.That(!string.IsNullOrEmpty(active.path), "a second scene cannot be opened beside an untitled one");

            Scene extra = default;
            try
            {
                extra = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                var work = new GameObject("Unsaved Work");
                SceneManager.MoveGameObjectToScene(work, extra);
                // NewScene can activate the additive scene. Exercise the intended
                // case with a clean foreground and unsaved work in the background.
                Assert.IsTrue(SceneManager.SetActiveScene(active));
                EditorSceneManager.MarkSceneDirty(extra);
                Assert.IsTrue(extra.isDirty);
                Assert.IsFalse(active.isDirty, "only the scene beside the active one is unsaved");

                string log = ProjectSetup.Run();

                StringAssert.Contains("NOTHING SET UP", log);
                Assert.IsTrue(extra.IsValid() && extra.isLoaded, "the unsaved scene is still open");
                Assert.IsTrue(extra.isDirty, "and still unsaved");
                Assert.AreEqual(1, extra.rootCount, "with its work in it");
                Assert.AreEqual(active, SceneManager.GetActiveScene(), "and the scene in front has not been swapped");
            }
            finally
            {
                if (extra.IsValid())
                    EditorSceneManager.CloseScene(extra, true);
                if (bootstrap)
                    EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            }
        }
    }
}
