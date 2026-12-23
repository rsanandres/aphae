using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Aphae.Game
{
    /// <summary>
    /// Owns the looks. Creates every visible part, and applies the current
    /// look to all of them (mesh variant and material) and to the scene
    /// (key light, ambient, fog, post-processing, resolution, renderer
    /// features). Switching is safe at any time, including mid-play.
    /// </summary>
    public sealed class StyleManager : MonoBehaviour
    {
        const string PrefsKey = "aphae.look";
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int LegacyColorId = Shader.PropertyToID("_Color");
        static readonly int ShadowColorId = Shader.PropertyToID("_ShadowColor");
        static readonly int BandsId = Shader.PropertyToID("_Bands");
        static readonly int BandEdgeId = Shader.PropertyToID("_BandEdge");
        static readonly int LampStrengthId = Shader.PropertyToID("_LampStrength");
        static readonly int IntensityId = Shader.PropertyToID("_Intensity");
        static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        static readonly int TintId = Shader.PropertyToID("_AphaeTint");
        static readonly int OutlineColorId = Shader.PropertyToID("_AphaeOutlineColor");
        static readonly int OutlineThicknessId = Shader.PropertyToID("_AphaeOutlineThickness");
        static readonly int OutlineDepthId = Shader.PropertyToID("_AphaeOutlineDepth");
        static readonly int OutlineNormalId = Shader.PropertyToID("_AphaeOutlineNormal");
        static readonly int PaletteId = Shader.PropertyToID("_AphaePalette");
        static readonly int PaletteCountId = Shader.PropertyToID("_AphaePaletteCount");
        static readonly int DitherId = Shader.PropertyToID("_AphaeDither");

        StyleAssets _assets;
        Light _keyLight;
        Volume _volume;
        Camera _camera;
        bool _disposed;

        readonly MeshLibrary _meshes = new MeshLibrary();
        readonly List<StyledRenderer> _parts = new List<StyledRenderer>();
        readonly Dictionary<(int look, SurfaceKind kind, Color color, float glow), Material> _materials =
            new Dictionary<(int, SurfaceKind, Color, float), Material>();
        VolumeProfile[] _profiles;
        DepthOfField[] _depthOfField;
        int _pixelViewHeight = -1, _pixelTarget;
        Color _tint = Palette.NoTint;
        float _darkness;

        public IReadOnlyList<StylePreset> Presets { get; private set; }
        public int CurrentIndex { get; private set; } = -1;
        public StylePreset Current => CurrentIndex >= 0 ? Presets[CurrentIndex] : null;
        public IReadOnlyList<StyledRenderer> Parts => _parts;
        public int MaterialCount => _materials.Count;
        public int MeshCount => _meshes.Count;
        /// <summary>Where the camera is looking; the clay look focuses its depth of field here.</summary>
        public Vector3 FocusPoint { get; set; }

        public event Action<StylePreset> StyleChanged;

        public static StyleManager Create(Transform parent, StyleAssets assets, Light keyLight, Volume volume, Camera camera)
        {
            var go = new GameObject("Styles");
            go.transform.SetParent(parent, false);
            var manager = go.AddComponent<StyleManager>();
            manager.Init(assets, keyLight, volume, camera);
            return manager;
        }

        void Init(StyleAssets assets, Light keyLight, Volume volume, Camera camera)
        {
            _assets = assets;
            _keyLight = keyLight;
            _volume = volume;
            _camera = camera;
            Presets = StylePresets.All();

            _profiles = new VolumeProfile[Presets.Count];
            _depthOfField = new DepthOfField[Presets.Count];
            for (int i = 0; i < Presets.Count; i++)
                _profiles[i] = BuildProfile(Presets[i], out _depthOfField[i]);

            var palette = new Vector4[32];
            for (int i = 0; i < Palette.Core16.Length; i++)
                palette[i] = Palette.Core16[i]; // sRGB values on purpose: the shader compares in sRGB
            Shader.SetGlobalVectorArray(PaletteId, palette);
            Shader.SetGlobalFloat(PaletteCountId, Palette.Core16.Length);
        }

        public static int SavedLook(int count) => Mathf.Clamp(PlayerPrefs.GetInt(PrefsKey, 0), 0, Mathf.Max(count - 1, 0));

        // --- Parts ---

        /// <summary>Create a visible part under a parent, dressed in the current look.</summary>
        public StyledRenderer AddPart(Transform parent, string partName, Shape shape, Color color,
            SurfaceKind kind = SurfaceKind.Opaque, float glow = 1f, bool castShadows = true, bool flat = false)
        {
            var go = new GameObject(partName, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            var part = go.AddComponent<StyledRenderer>();
            part.Init(this, shape, color, kind, glow);
            part.Flat = flat;
            part.Renderer.shadowCastingMode = castShadows && kind == SurfaceKind.Opaque
                ? ShadowCastingMode.On : ShadowCastingMode.Off;
            part.Renderer.receiveShadows = kind == SurfaceKind.Opaque;
            _parts.Add(part);
            if (Current != null)
                Dress(part);
            return part;
        }

        internal void Unregister(StyledRenderer part) => _parts.Remove(part);

        internal void Refresh(StyledRenderer part)
        {
            if (Current != null && part != null)
                Dress(part);
        }

        void Dress(StyledRenderer part)
        {
            part.Filter.sharedMesh = _meshes.Get(part.Shape, part.Flat ? MeshVariant.Sharp : Current.Mesh);
            part.Renderer.sharedMaterial = MaterialFor(part.Color, part.Kind, part.Glow);
        }

        /// <summary>The current look's material for a palette colour (cached per look).</summary>
        public Material MaterialFor(Color color, SurfaceKind kind, float glow = 1f)
        {
            var key = (CurrentIndex, kind, color, kind == SurfaceKind.Glow ? glow : 1f);
            if (_materials.TryGetValue(key, out var material) && material != null)
                return material;

            var look = Current;
            Color surface = look.Surface(color);
            switch (kind)
            {
                case SurfaceKind.Glow:
                    material = new Material(_assets.glow);
                    material.SetColor(BaseColorId, surface);
                    material.SetFloat(IntensityId, glow);
                    break;
                case SurfaceKind.Transparent:
                    material = new Material(_assets.transparent);
                    material.SetColor(BaseColorId, surface);
                    break;
                default:
                    if (look.ClaySurface)
                    {
                        material = new Material(_assets.clay);
                        material.SetColor(BaseColorId, surface);
                        material.SetColor(LegacyColorId, surface);
                        material.SetFloat(SmoothnessId, look.Smoothness);
                    }
                    else
                    {
                        material = new Material(_assets.toon);
                        material.SetColor(BaseColorId, surface);
                        material.SetColor(ShadowColorId, look.ShadowOf(surface));
                        material.SetFloat(BandsId, look.Bands);
                        material.SetFloat(BandEdgeId, look.BandEdge);
                        material.SetFloat(LampStrengthId, look.LampStrength);
                    }
                    break;
            }
            material.name = $"{look.Name} {kind} #{ColorUtility.ToHtmlStringRGBA(color)}";
            material.hideFlags = HideFlags.DontSave;
            _materials[key] = material;
            return material;
        }

        // --- Looks ---

        public void Next() => Apply((CurrentIndex + 1) % Presets.Count);

        public void Apply(int index, bool persist = true)
        {
            index = Mathf.Clamp(index, 0, Presets.Count - 1);
            CurrentIndex = index;
            var look = Current;

            foreach (var part in _parts)
                if (part != null)
                    Dress(part);

            // Renderer features and resolution.
            _assets.outlineFeature.SetActive(look.Outline);
            _assets.quantizeFeature.SetActive(look.Pixelated && look.Quantize);
            _assets.ambientOcclusionFeature.SetActive(look.AmbientOcclusion);
            _assets.pipeline.msaaSampleCount = look.Msaa;
            SetResolution(look.Pixelated ? look.PixelHeight : 0);

            Shader.SetGlobalVector(OutlineColorId, ((Color)Palette.Outline).linear);
            Shader.SetGlobalFloat(OutlineThicknessId, look.OutlineThickness);
            Shader.SetGlobalFloat(OutlineDepthId, 0.035f);
            Shader.SetGlobalFloat(OutlineNormalId, 0.6f);
            Shader.SetGlobalFloat(DitherId, look.Dither);

            // Camera and post-processing. Post-processing stays on in every
            // look: URP only upscales with the nearest filter in its final
            // post pass.
            if (_camera != null)
            {
                _camera.allowHDR = true;
                _camera.allowMSAA = look.Msaa > 1;
                _camera.clearFlags = CameraClearFlags.SolidColor;
                var data = _camera.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.None;
            }
            if (_volume != null)
            {
                _volume.isGlobal = true;
                _volume.sharedProfile = _profiles[index];
            }

            if (_keyLight != null)
            {
                _keyLight.transform.rotation = Quaternion.Euler(look.KeyElevation, look.KeyAzimuth, 0f);
                _keyLight.shadows = LightShadows.Soft;
                _keyLight.shadowStrength = look.ShadowStrength;
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = look.Fog;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = look.FogDensity;
            ApplyLighting(_tint, _darkness);

            if (persist) PlayerPrefs.SetInt(PrefsKey, index);
            StyleChanged?.Invoke(look);
        }

        /// <summary>
        /// Time of day on top of the look: the day/night tint colours the
        /// key light, the ambient and the backdrop; darkness dims them.
        /// </summary>
        public void ApplyLighting(Color tint, float darkness)
        {
            _tint = tint;
            _darkness = Mathf.Clamp01(darkness);
            var look = Current;
            if (look == null)
                return;

            float keyDim = Mathf.Lerp(1f, 0.3f, _darkness);
            float ambientDim = Mathf.Lerp(1f, 0.6f, _darkness);
            if (_keyLight != null)
            {
                _keyLight.color = look.KeyColor * tint;
                _keyLight.intensity = look.KeyIntensity * keyDim;
            }
            RenderSettings.ambientSkyColor = look.AmbientSky * tint * ambientDim;
            RenderSettings.ambientEquatorColor = look.AmbientEquator * tint * ambientDim;
            RenderSettings.ambientGroundColor = look.AmbientGround * tint * ambientDim;
            RenderSettings.fogColor = look.FogColor * tint;
            if (_camera != null)
                _camera.backgroundColor = look.Background * tint;

            // The toon family is lit by this tint, not by the light's colour.
            Color sceneTint = tint * Mathf.Lerp(1f, 0.85f, _darkness);
            sceneTint.a = 1f;
            Shader.SetGlobalVector(TintId, sceneTint.linear);
        }

        void LateUpdate()
        {
            if (Current == null)
                return;
            ApplyResolution();
            var dof = _depthOfField[CurrentIndex];
            if (dof != null && _camera != null)
                dof.focusDistance.value = Mathf.Max(0.5f, Vector3.Distance(_camera.transform.position, FocusPoint));
        }

        // Remember the active scene's target across resizes, independently of the office preset.
        internal void SetResolution(int targetHeight)
        {
            _pixelTarget = targetHeight;
            _pixelViewHeight = -1;
            ApplyResolution();
        }

        /// <summary>The pixelated look renders at a whole-number fraction of the view.</summary>
        void ApplyResolution()
        {
            if (_pixelTarget == 0)
            {
                if (_pixelViewHeight != 0)
                {
                    _pixelViewHeight = 0;
                    _assets.pipeline.renderScale = 1f;
                    _assets.pipeline.upscalingFilter = UpscalingFilterSelection.Auto;
                }
                return;
            }

            int height = _camera != null ? _camera.pixelHeight : Screen.height;
            if (height == _pixelViewHeight)
                return;
            _pixelViewHeight = height;
            _assets.pipeline.renderScale = 1f / StylePreset.PixelScale(height, _pixelTarget);
            _assets.pipeline.upscalingFilter = UpscalingFilterSelection.Point;
        }

        static VolumeProfile BuildProfile(StylePreset look, out DepthOfField depthOfField)
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = look.Name + " (runtime)";
            profile.hideFlags = HideFlags.DontSave;

            var tonemapping = profile.Add<Tonemapping>();
            tonemapping.mode.Override(look.Tonemapping);

            var bloom = profile.Add<Bloom>();
            bloom.intensity.Override(look.Bloom);
            bloom.threshold.Override(look.BloomThreshold);
            bloom.scatter.Override(0.6f);

            var vignette = profile.Add<Vignette>();
            vignette.intensity.Override(look.Vignette);
            vignette.smoothness.Override(0.4f);

            var grade = profile.Add<ColorAdjustments>();
            grade.saturation.Override(look.Saturation);
            grade.contrast.Override(look.Contrast);

            depthOfField = null;
            if (look.DepthOfField)
            {
                depthOfField = profile.Add<DepthOfField>();
                depthOfField.mode.Override(DepthOfFieldMode.Bokeh);
                depthOfField.focusDistance.Override(20f);
                depthOfField.aperture.Override(look.Aperture);
                depthOfField.focalLength.Override(look.FocalLength);
            }
            return profile;
        }

        // --- Teardown ---

        void OnDestroy() => Dispose();

        /// <summary>
        /// Destroy everything created at runtime and put the shared render
        /// pipeline asset back to its neutral state (all features on,
        /// native resolution), so a look never leaks into the project.
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;

            if (_assets != null)
                RestoreSharedAssets(_assets);
            if (_volume != null)
                _volume.sharedProfile = null;

            foreach (var material in _materials.Values)
                DestroyObject(material);
            _materials.Clear();
            if (_profiles != null)
                foreach (var profile in _profiles)
                    DestroyObject(profile);
            _meshes.Dispose();
            _parts.Clear();
        }

        /// <summary>The neutral state the project's assets are kept in on disk.</summary>
        public static void RestoreSharedAssets(StyleAssets assets)
        {
            if (assets == null || !assets.IsComplete)
                return;
            assets.outlineFeature.SetActive(true);
            assets.quantizeFeature.SetActive(true);
            assets.ambientOcclusionFeature.SetActive(true);
            assets.pipeline.renderScale = 1f;
            assets.pipeline.upscalingFilter = UpscalingFilterSelection.Auto;
            assets.pipeline.msaaSampleCount = 4;
        }

        static void DestroyObject(UnityEngine.Object obj)
        {
            if (obj == null)
                return;
            if (Application.isPlaying)
                Destroy(obj);
            else
                DestroyImmediate(obj);
        }
    }
}
