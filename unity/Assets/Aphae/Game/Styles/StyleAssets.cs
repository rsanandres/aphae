using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Aphae.Game
{
    /// <summary>
    /// The assets the looks are built from. Holding them here by reference
    /// (never Shader.Find) is what gets the shaders into player builds.
    /// Created and filled in by the editor project setup.
    /// </summary>
    public sealed class StyleAssets : ScriptableObject
    {
        [Header("Template materials (copied at runtime, never edited)")]
        public Material toon;
        public Material glow;
        public Material transparent;
        public Material clay;
        [Tooltip("For particle effects; tinted per particle.")]
        public Material particle;

        [Header("Renderer features, toggled per look")]
        public ScriptableRendererFeature outlineFeature;
        public ScriptableRendererFeature quantizeFeature;
        public ScriptableRendererFeature ambientOcclusionFeature;

        public UniversalRenderPipelineAsset pipeline;

        public bool IsComplete =>
            toon != null && glow != null && transparent != null && clay != null && particle != null &&
            outlineFeature != null && quantizeFeature != null && ambientOcclusionFeature != null && pipeline != null;
    }
}
