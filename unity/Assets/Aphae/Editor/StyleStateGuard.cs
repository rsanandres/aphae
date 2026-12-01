using Aphae.Game;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Aphae.EditorTools
{
    /// <summary>
    /// Switching looks in Play mode changes shared assets (renderer feature
    /// states, render scale), and build stripping reads those states. This
    /// keeps the project's assets in their neutral state: every feature on,
    /// native resolution. It restores them when Play mode ends and refuses a
    /// build that would strip a look.
    /// </summary>
    [InitializeOnLoad]
    public static class StyleStateGuard
    {
        const string StyleAssetsPath = "Assets/Settings/StyleAssets.asset";

        static StyleStateGuard()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        static void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode)
                Restore();
        }

        public static StyleAssets LoadAssets() => AssetDatabase.LoadAssetAtPath<StyleAssets>(StyleAssetsPath);

        public static void Restore()
        {
            var assets = LoadAssets();
            if (assets == null || !assets.IsComplete)
                return;
            StyleManager.RestoreSharedAssets(assets);
        }

        /// <summary>Null when the assets are in their neutral state, else what is wrong.</summary>
        public static string Problem()
        {
            var assets = LoadAssets();
            if (assets == null || !assets.IsComplete)
                return "Style assets are missing or incomplete; run Aphae > Set Up 3D Project.";
            if (!assets.outlineFeature.isActive || !assets.quantizeFeature.isActive || !assets.ambientOcclusionFeature.isActive)
                return "A renderer feature is switched off, so its shaders would be stripped from the build.";
            if (!Mathf.Approximately(assets.pipeline.renderScale, 1f))
                return "The render scale is not 1.";
            if (assets.pipeline.upscalingFilter != UpscalingFilterSelection.Auto)
                return "The upscaling filter is not Auto.";
            return null;
        }
    }

    /// <summary>Stops a player build that would ship without one of the looks.</summary>
    public sealed class BuildCheck : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            StyleStateGuard.Restore();
            string problem = StyleStateGuard.Problem();
            if (problem != null)
                throw new BuildFailedException("Aphae build check: " + problem);
        }
    }
}
