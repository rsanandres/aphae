using System.Text;
using Aphae.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Aphae.EditorTools
{
    /// <summary>
    /// One repeatable step that puts the project in its 3D shape: the
    /// forward renderer with its features, the template materials, the
    /// style assets and the scene objects the game expects. It can be run
    /// again at any time, and does nothing while any open scene has
    /// unsaved changes.
    /// </summary>
    public static class ProjectSetup
    {
        const string PipelinePath = "Assets/Settings/UniversalRP.asset";
        const string RendererPath = "Assets/Settings/Renderer3D.asset";
        const string StyleAssetsPath = "Assets/Settings/StyleAssets.asset";
        const string ShaderDir = "Assets/Aphae/Shaders/";
        const string ScenePath = "Assets/Scenes/Office.unity";

        public const string OutlineFeature = "Edge Outline";
        public const string QuantizeFeature = "Palette Quantize";
        public const string AmbientOcclusionFeature = "Ambient Occlusion";

        [MenuItem("Aphae/Set Up 3D Project")]
        public static void RunFromMenu() => Debug.Log(Run());

        public static string Run()
        {
            // Setup opens the office scene on its own, which closes every other loaded scene, and
            // from a script nothing asks to save first. So while any of them has unsaved changes
            // it stops here, before a single asset is touched.
            string unsaved = UnsavedScenes();
            if (unsaved != null)
                return "NOTHING SET UP: save or discard the changes in " + unsaved + ", then run this again";

            var log = new StringBuilder();
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline == null)
                return "No render pipeline asset at " + PipelinePath;

            var renderer = EnsureRenderer(log);
            ConfigurePipeline(pipeline, renderer, log);

            var toon = EnsureMaterial("Toon", LoadShader("Toon.shader"), log);
            var glow = EnsureMaterial("Glow", LoadShader("Glow.shader"), log);
            var transparent = EnsureMaterial("Transparent", LoadShader("Transparent.shader"), log);
            var clay = EnsureMaterial("Clay", Shader.Find("Universal Render Pipeline/Lit"), log);
            var particle = EnsureMaterial("Particle", Shader.Find("Sprites/Default"), log);
            var outline = EnsureMaterial("EdgeOutline", LoadShader("EdgeOutline.shader"), log);
            var quantize = EnsureMaterial("PaletteQuantize", LoadShader("PaletteQuantize.shader"), log);

            var outlineFeature = EnsureFullScreenPass(renderer, OutlineFeature, outline,
                FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingTransparents,
                ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal, log);
            var quantizeFeature = EnsureFullScreenPass(renderer, QuantizeFeature, quantize,
                FullScreenPassRendererFeature.InjectionPoint.AfterRenderingPostProcessing,
                ScriptableRenderPassInput.None, log);
            var aoFeature = EnsureAmbientOcclusion(renderer, log);

            var assets = AssetDatabase.LoadAssetAtPath<StyleAssets>(StyleAssetsPath);
            if (assets == null)
            {
                assets = ScriptableObject.CreateInstance<StyleAssets>();
                AssetDatabase.CreateAsset(assets, StyleAssetsPath);
                log.AppendLine("created " + StyleAssetsPath);
            }
            assets.toon = toon;
            assets.glow = glow;
            assets.transparent = transparent;
            assets.clay = clay;
            assets.particle = particle;
            assets.outlineFeature = outlineFeature;
            assets.quantizeFeature = quantizeFeature;
            assets.ambientOcclusionFeature = aoFeature;
            assets.pipeline = pipeline;
            EditorUtility.SetDirty(assets);

            SetUpScene(assets, log);
            AssetDatabase.SaveAssets();
            log.AppendLine("style assets complete: " + assets.IsComplete);
            return log.ToString();
        }

        /// <summary>Delete what the 2D template left behind. Run after Run().</summary>
        public static string RemoveLeftovers()
        {
            var log = new StringBuilder();
            foreach (string path in new[]
            {
                "Assets/Settings/Renderer2D.asset",
                "Assets/Settings/Lit2DSceneTemplate.scenetemplate",
                "Assets/Settings/Scenes/URP2DSceneTemplate.unity",
                "Assets/Settings/Scenes",
                "Assets/Settings/GlobalVolumeProfile.asset",
            })
            {
                if (AssetDatabase.DeleteAsset(path))
                    log.AppendLine("deleted " + path);
            }
            AssetDatabase.SaveAssets();
            return log.ToString();
        }

        // --- Render pipeline ---

        static UniversalRendererData EnsureRenderer(StringBuilder log)
        {
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (renderer != null)
                return renderer;

            renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(renderer, RendererPath);
            ResourceReloader.ReloadAllNullIn(renderer, UniversalRenderPipelineAsset.packagePath);
            renderer.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(
                UniversalRenderPipelineAsset.packagePath + "/Runtime/Data/PostProcessData.asset");
            renderer.renderingMode = RenderingMode.Forward;
            EditorUtility.SetDirty(renderer);
            log.AppendLine("created " + RendererPath + " postProcessData=" + (renderer.postProcessData != null));
            return renderer;
        }

        static void ConfigurePipeline(UniversalRenderPipelineAsset pipeline, UniversalRendererData renderer, StringBuilder log)
        {
            var so = new SerializedObject(pipeline);
            var list = so.FindProperty("m_RendererDataList");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).objectReferenceValue = renderer;
            so.FindProperty("m_DefaultRendererIndex").intValue = 0;
            so.FindProperty("m_SupportsHDR").boolValue = true;
            so.FindProperty("m_MSAA").intValue = 4;
            so.FindProperty("m_RenderScale").floatValue = 1f;
            so.FindProperty("m_UpscalingFilter").intValue = 0;
            so.FindProperty("m_MainLightShadowsSupported").boolValue = true;
            so.FindProperty("m_MainLightShadowmapResolution").intValue = 4096;
            so.FindProperty("m_AdditionalLightsRenderingMode").intValue = 1; // per pixel
            so.FindProperty("m_AdditionalLightsPerObjectLimit").intValue = 8;
            so.FindProperty("m_ShadowDistance").floatValue = 60f;
            so.FindProperty("m_ShadowCascadeCount").intValue = 2;
            so.FindProperty("m_Cascade2Split").floatValue = 0.4f;
            so.FindProperty("m_ShadowDepthBias").floatValue = 0.6f;
            so.FindProperty("m_ShadowNormalBias").floatValue = 0.6f;
            so.FindProperty("m_SoftShadowsSupported").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);

            if (GraphicsSettings.defaultRenderPipeline != pipeline)
            {
                GraphicsSettings.defaultRenderPipeline = pipeline;
                log.AppendLine("set the default render pipeline");
            }
        }

        static Shader LoadShader(string file) => AssetDatabase.LoadAssetAtPath<Shader>(ShaderDir + file);

        static Material EnsureMaterial(string name, Shader shader, StringBuilder log)
        {
            string path = ShaderDir + "Materials/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (shader == null)
            {
                log.AppendLine("MISSING SHADER for " + name);
                return material;
            }
            if (material == null)
            {
                if (!AssetDatabase.IsValidFolder(ShaderDir + "Materials"))
                    AssetDatabase.CreateFolder("Assets/Aphae/Shaders", "Materials");
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
                log.AppendLine("created " + path);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
                EditorUtility.SetDirty(material);
            }
            return material;
        }

        // --- Renderer features (added the way the renderer inspector adds them) ---

        static T FindFeature<T>(ScriptableRendererData renderer, string name) where T : ScriptableRendererFeature
        {
            foreach (var feature in renderer.rendererFeatures)
                if (feature is T typed && feature.name == name)
                    return typed;
            return null;
        }

        static T AddFeature<T>(ScriptableRendererData renderer, string name) where T : ScriptableRendererFeature
        {
            var feature = ScriptableObject.CreateInstance<T>();
            feature.name = name;
            AssetDatabase.AddObjectToAsset(feature, renderer);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId);

            var so = new SerializedObject(renderer);
            var features = so.FindProperty("m_RendererFeatures");
            var map = so.FindProperty("m_RendererFeatureMap");
            features.arraySize++;
            features.GetArrayElementAtIndex(features.arraySize - 1).objectReferenceValue = feature;
            map.arraySize++;
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
            so.ApplyModifiedPropertiesWithoutUndo();
            return feature;
        }

        static FullScreenPassRendererFeature EnsureFullScreenPass(ScriptableRendererData renderer, string name,
            Material material, FullScreenPassRendererFeature.InjectionPoint injection, ScriptableRenderPassInput needs,
            StringBuilder log)
        {
            var feature = FindFeature<FullScreenPassRendererFeature>(renderer, name);
            if (feature == null)
            {
                feature = AddFeature<FullScreenPassRendererFeature>(renderer, name);
                log.AppendLine("added renderer feature " + name);
            }
            feature.passMaterial = material;
            feature.passIndex = 0;
            feature.injectionPoint = injection;
            feature.requirements = needs;
            feature.fetchColorBuffer = true;
            feature.bindDepthStencilAttachment = false;
            feature.SetActive(true);
            EditorUtility.SetDirty(feature);
            renderer.SetDirty();
            return feature;
        }

        static ScreenSpaceAmbientOcclusion EnsureAmbientOcclusion(ScriptableRendererData renderer, StringBuilder log)
        {
            var feature = FindFeature<ScreenSpaceAmbientOcclusion>(renderer, AmbientOcclusionFeature);
            if (feature == null)
            {
                feature = AddFeature<ScreenSpaceAmbientOcclusion>(renderer, AmbientOcclusionFeature);
                log.AppendLine("added renderer feature " + AmbientOcclusionFeature);
            }
            // Its settings are private; a miniature needs a wider, gentler radius than the default.
            var so = new SerializedObject(feature);
            SetFloat(so, "m_Settings.Intensity", 1.6f);
            SetFloat(so, "m_Settings.Radius", 0.35f);
            SetFloat(so, "m_Settings.DirectLightingStrength", 0.35f);
            SetFloat(so, "m_Settings.Falloff", 100f);
            so.ApplyModifiedPropertiesWithoutUndo();
            feature.SetActive(true);
            EditorUtility.SetDirty(feature);
            renderer.SetDirty();
            return feature;
        }

        static void SetFloat(SerializedObject so, string path, float value)
        {
            var property = so.FindProperty(path);
            if (property != null)
                property.floatValue = value;
        }

        // --- Scene ---

        // The loaded scenes that have unsaved changes, by name, or null when there are none.
        // Every loaded scene counts, not only the active one: opening the office closes them all.
        static string UnsavedScenes()
        {
            var names = new StringBuilder();
            for (int i = 0; i < EditorSceneManager.sceneCount; i++)
            {
                var scene = EditorSceneManager.GetSceneAt(i);
                if (!scene.isDirty)
                    continue;
                if (names.Length > 0)
                    names.Append(", ");
                names.Append(string.IsNullOrEmpty(scene.name) ? "an untitled scene" : scene.name);
            }
            return names.Length > 0 ? names.ToString() : null;
        }

        static void SetUpScene(StyleAssets assets, StringBuilder log)
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single); // closes the rest: Run checked none is unsaved

            var camera = Camera.main;
            if (camera != null)
            {
                foreach (var component in camera.GetComponents<MonoBehaviour>())
                {
                    if (component != null && component.GetType().Name == "PixelPerfectCamera")
                    {
                        Object.DestroyImmediate(component);
                        log.AppendLine("removed the pixel perfect camera");
                    }
                }
                camera.orthographic = false;
                camera.fieldOfView = 30f;
                camera.nearClipPlane = 0.3f;
                camera.farClipPlane = 200f;
                camera.allowHDR = true;
                camera.allowMSAA = true;
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Palette.Backdrop;
                camera.transform.SetPositionAndRotation(new Vector3(0f, 17f, -19f), Quaternion.Euler(42f, 0f, 0f));
                camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            }

            var light2D = GameObject.Find("Global Light 2D");
            if (light2D != null)
            {
                Object.DestroyImmediate(light2D);
                log.AppendLine("removed the global 2D light");
            }

            var keyLight = GameObject.Find("Key Light");
            if (keyLight == null)
            {
                keyLight = new GameObject("Key Light");
                var light = keyLight.AddComponent<Light>();
                light.type = LightType.Directional;
                light.shadows = LightShadows.Soft;
                light.color = Palette.KeyLight;
                light.intensity = 1.2f;
                keyLight.transform.rotation = Quaternion.Euler(50f, 32f, 0f);
                log.AppendLine("added the key light");
            }
            RenderSettings.sun = keyLight.GetComponent<Light>();
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Palette.SkyDay;
            RenderSettings.ambientEquatorColor = Palette.LightGray;
            RenderSettings.ambientGroundColor = Palette.Baseboard;

            var volume = Object.FindFirstObjectByType<Volume>();
            if (volume != null)
            {
                volume.isGlobal = true;
                volume.sharedProfile = null; // each look supplies its own profile at runtime
            }

            if (Object.FindFirstObjectByType<EventSystem>() == null)
            {
                new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                log.AppendLine("added the event system");
            }

            var root = Object.FindFirstObjectByType<GameRoot>();
            if (root != null)
            {
                var so = new SerializedObject(root);
                so.FindProperty("assets").objectReferenceValue = assets;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            else
            {
                log.AppendLine("NO GameRoot in the scene");
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }
}
