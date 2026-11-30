using System;
using Aphae.Core;
using Aphae.EditorTools;
using Aphae.Game;
using UnityEngine;
using UnityEngine.Rendering;

namespace Aphae.Tests
{
    /// <summary>
    /// A throwaway camera, light, volume and style manager for view tests.
    /// Disposing it destroys everything and puts the shared render assets
    /// back to neutral.
    /// </summary>
    public sealed class TestStage : IDisposable
    {
        public readonly GameObject Root;
        public readonly StyleManager Styles;
        public readonly Camera Camera;
        public readonly Light KeyLight;
        public readonly Volume Volume;

        public TestStage()
        {
            Root = new GameObject("Test Stage");
            Camera = Child("Camera").AddComponent<Camera>();
            KeyLight = Child("Key Light").AddComponent<Light>();
            KeyLight.type = LightType.Directional;
            Volume = Child("Volume").AddComponent<Volume>();
            Styles = StyleManager.Create(Root.transform, StyleStateGuard.LoadAssets(), KeyLight, Volume, Camera);
        }

        GameObject Child(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Root.transform, false);
            return go;
        }

        public OfficeView BuildOffice(Simulation sim) => OfficeView.Create(Root.transform, sim, Styles);

        public void Dispose()
        {
            Styles.Dispose();
            UnityEngine.Object.DestroyImmediate(Root);
        }
    }
}
