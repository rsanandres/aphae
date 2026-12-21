using System.Collections.Generic;
using Aphae.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Aphae.Game
{
    /// <summary>
    /// The visible set: the gallery model, the selected light, and the
    /// floor mapping agents stand on. It does not change the saved office look.
    /// </summary>
    public sealed class PlayableSetStage : MonoBehaviour, IStationPlacement
    {
        PlayableSetDefinition _def;
        StyleAssets _assets;
        Camera _camera;
        Light _key, _warm, _cool;
        GameObject _room, _props;
        readonly MeshLibrary _shapes = new MeshLibrary();
        CardWall _cards;
        string _loadedAsset = "";
        bool _paper;
        readonly SetMaterials _materials = new();

        internal ArcadeProps Arcade { get; private set; }
        public string SetId => _def != null ? _def.id : "";

        public static PlayableSetStage Create(Transform parent, PlayableSetDefinition def, Camera camera, StyleAssets assets)
        {
            var go = new GameObject("Playable Set " + def.id);
            go.transform.SetParent(parent, false);
            var stage = go.AddComponent<PlayableSetStage>();
            stage._def = def;
            stage._camera = camera;
            stage._assets = assets;
            stage._paper = def.defaultLook == "Paper";
            stage.BuildLights();
            stage.LoadRoom();
            return stage;
        }

        /// <summary>The cards this simulation has on the wall, or null in a set without one.</summary>
        public void ShowCards(CardWall cards)
        {
            if (cards == _cards)
                return;
            bool isHung = _cards != null;
            _cards = cards;
            if (isHung)
                LoadRoom(); // with every card back where the model has it
            else if (_room != null)
                CardWallView.Create(_room.transform, _cards);
        }

        public void SetLook(string name, IReadOnlyList<AgentView> cast)
        {
            _paper = name == "Paper";
            if (AssetFor(_paper) != _loadedAsset)
                LoadRoom();
            _materials.Dress(_room, _assets, name);
            _materials.Dress(_props, _assets, name);
            foreach (var view in cast)
            {
                _materials.Dress(view.gameObject, _assets, name, actor: true);
                if (SetId == PlayableSetController.StoryRoomSetId && view.Visual is VelvetCharacter character)
                    character.DressStoryProp = prop => _materials.Dress(prop, _assets, name, actor: true);
            }

            var look = _paper ? _def.paperLook : _def.nightLook;
            bool noir = name == "Noir", pixel = name == "Pixel";
            GetComponentInParent<GameRoot>().Styles.SetResolution(pixel ? 225 : 0);
            if (_camera != null)
                _camera.allowMSAA = !pixel;
            if (_assets != null && _assets.pipeline != null)
            {
                _assets.pipeline.msaaSampleCount = pixel ? 1 : 4;
                _assets.outlineFeature?.SetActive(noir);
                _assets.quantizeFeature?.SetActive(false);
                _assets.ambientOcclusionFeature?.SetActive(!pixel && !noir);
                if (noir)
                {
                    // Strong silhouettes, but skip shallow creases on faces and floorboards.
                    Shader.SetGlobalVector("_AphaeOutlineColor", Palette.NoirBlack.linear);
                    Shader.SetGlobalFloat("_AphaeOutlineThickness", 2f);
                    Shader.SetGlobalFloat("_AphaeOutlineDepth", .027f);
                    Shader.SetGlobalFloat("_AphaeOutlineNormal", 1.55f);
                }
            }
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = SetLookConfig.ToColor(look.ambientSky, Color.white);
            RenderSettings.ambientEquatorColor = SetLookConfig.ToColor(look.ambientEquator, Color.gray);
            RenderSettings.ambientGroundColor = SetLookConfig.ToColor(look.ambientGround, new Color(0.32f, 0.21f, 0.26f));
            if (_camera != null)
            {
                _camera.clearFlags = CameraClearFlags.SolidColor;
                _camera.backgroundColor = SetLookConfig.ToColor(look.backgroundColor, new Color(0.14f, 0.1f, 0.22f));
            }
            // The office day tint would grade the set. White leaves the model's own colors.
            Shader.SetGlobalVector("_AphaeTint", Color.white);

            if (_key != null)
            {
                Vector3 euler = ToVector3(look.keyRotation, new Vector3(48f, 32f, 0f));
                _key.transform.rotation = Quaternion.Euler(euler);
                _key.color = SetLookConfig.ToColor(look.keyColor, new Color(1f, 0.84f, 0.73f));
                _key.intensity = look.keyIntensity;
                _key.shadowStrength = look.keyShadowStrength;
            }
            PlaceFill(_warm, look.warmPosition, look.warmColor, look.warmIntensity, look.warmRange, new Color(1f, 0.86f, 0.7f));
            PlaceFill(_cool, look.coolPosition, look.coolColor, look.coolIntensity, look.coolRange, new Color(0.52f, 0.73f, 1f));
            if (noir || pixel)
            {
                if (_camera != null)
                    _camera.backgroundColor = noir ? Palette.NoirBackdrop : Palette.PixelShadow;
                _key.transform.rotation = noir ? Quaternion.Euler(31, -56, 0) : Quaternion.Euler(54, 24, 0);
                _key.color = noir ? Palette.NoirSilver : Palette.KeyLight;
                _key.shadowStrength = noir ? 1f : .78f;
                _warm.color = noir ? Palette.NoirSilver : Palette.WarmYellow;
                _cool.color = noir ? Palette.LightGray : Palette.PixelMint;
                _warm.intensity = noir ? 2f : 5f;
                _cool.intensity = noir ? 3f : 7f;
            }
        }

        public bool TryGetUsePose(OfficeObject station, out Vector3 position, out Vector3 forward, out CharacterPose pose)
        {
            position = default;
            forward = Vector3.forward;
            pose = CharacterPose.Idle;
            var data = station != null ? _def.FindStation(station.Id) : null;
            if (data == null)
                return false;
            // The room mesh is mirrored in X from the sim. Seats are stored in sim space.
            Vector3 placed = Present(new Vector3(data.useWorldX + data.seatOffsetX, data.useWorldY, data.useWorldZ + data.seatOffsetZ));
            position = placed;
            forward = Present(new Vector3(data.facingX, 0f, data.facingZ));
            if (forward.sqrMagnitude < 1e-6f)
                forward = Vector3.forward;
            else
                forward.Normalize();
            if (!System.Enum.TryParse(data.pose, out pose))
                pose = CharacterPose.Sit;
            return true;
        }

        public Vector3 ToWorld(Vector2 sim, float extraHeight)
        {
            Vector2 xz = _def.SimToWorldXZ(sim);
            var placed = Present(new Vector3(xz.x, _def.FloorElevationAt(sim) + extraHeight, xz.y));
            return placed;
        }

        public Vector3 Direction(Vector2 simDirection) => Present(new Vector3(simDirection.x, 0f, -simDirection.y));

        /// <summary>
        /// A room turned 180 degrees to face the camera has its X axis opposite the sim.
        /// Walking stays in sim space; only the picture is mirrored.
        /// </summary>
        Vector3 Present(Vector3 simWorld) =>
            _def != null && Mathf.Abs(Mathf.DeltaAngle(_def.roomRotationY, 180f)) < 1f
                ? new Vector3(-simWorld.x, simWorld.y, simWorld.z)
                : simWorld;

        void BuildLights()
        {
            _key = AddLight("Key");
            _key.type = LightType.Directional;
            _key.shadows = LightShadows.Soft;
            _warm = AddLight("Warm");
            _warm.type = LightType.Point;
            _cool = AddLight("Cool");
            _cool.type = LightType.Point;
        }

        Light AddLight(string label)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            return go.AddComponent<Light>();
        }

        string AssetFor(bool paper) =>
            paper && !string.IsNullOrEmpty(_def.paperVisualAsset) ? _def.paperVisualAsset : _def.visualAsset;

        void LoadRoom()
        {
            if (_room != null)
            {
                _room.SetActive(false);
                Destroy(_room);
                _room = null;
            }
            if (_props != null)
            {
                _props.SetActive(false);
                Destroy(_props);
                _props = null;
            }
            _loadedAsset = AssetFor(_paper);
            var prefab = Resources.Load<GameObject>(_loadedAsset);
            if (prefab == null)
            {
                Debug.LogError($"[set] missing visual '{_loadedAsset}'");
                return;
            }
            _room = Instantiate(prefab, transform);
            _room.transform.localRotation = Quaternion.Euler(0f, _def.roomRotationY, 0f);
            foreach (var collider in _room.GetComponentsInChildren<Collider>(true))
                collider.enabled = false;
            foreach (var light in _room.GetComponentsInChildren<Light>(true))
                light.enabled = false;
            foreach (var camera in _room.GetComponentsInChildren<Camera>(true))
                camera.enabled = false;
            AddProps();
            foreach (var moved in _def.movedGroups)
            {
                var group = FindNamed(_room.transform, moved.name);
                if (group == null)
                    continue;
                group.position += transform.TransformVector(Present(new Vector3(moved.x, moved.y, moved.z)));
                if (moved.scale > 0f && moved.scale != 1f)
                    group.localScale *= moved.scale;
            }
            if (SetId == PlayableSetController.PoolSetId)
            {
                var parasol = FindNamed(_room.transform, "Parasol");
                if (parasol != null)
                    parasol.gameObject.AddComponent<ParasolCutaway>().Init(_camera, GetComponentInParent<GameRoot>().Labels);
            }
            CardWallView.Create(_room.transform, _cards);
            if (_def.hiddenPreviewGroups == null)
                return;
            foreach (string name in _def.hiddenPreviewGroups)
            {
                var hidden = FindNamed(_room.transform, name);
                if (hidden != null)
                    hidden.gameObject.SetActive(false);
            }
            if (SetId == "arcade")
                Arcade = new ArcadeProps(_room.transform);
        }

        // Rebuilt with the room, because the Paper model brings its own materials.
        void AddProps()
        {
            _props = new GameObject("Props");
            _props.transform.SetParent(transform, false);
            foreach (var prop in _def.props)
            {
                Vector3 position = Present(new Vector3(prop.x, prop.y, prop.z));
                if (!string.IsNullOrEmpty(prop.model))
                {
                    var prefab = Resources.Load<GameObject>(prop.model);
                    if (prefab == null)
                    {
                        Debug.LogError($"[set] missing prop '{prop.model}'");
                        continue;
                    }
                    var model = Instantiate(prefab, _props.transform, false);
                    model.name = prop.name;
                    model.transform.localPosition = position;
                    model.transform.localRotation = _room.transform.localRotation;
                    continue;
                }
                var source = FindNamed(_room.transform, prop.material);
                var worn = source != null ? source.GetComponentInChildren<Renderer>(true) : null;
                if (worn == null)
                    Debug.LogError($"[set] '{prop.name}' wears the material of '{prop.material}', which is not in '{_loadedAsset}'");
                Vector3 size = ToVector3(prop.size, Vector3.one);
                var shape = prop.shape == "Cylinder" ? Shape.Cylinder(size.x * 0.5f, size.y)
                    : prop.shape == "Sphere" ? Shape.Sphere(size.x * 0.5f, size.y * 0.5f, size.z * 0.5f)
                    : Shape.Box(size);
                var go = new GameObject(prop.name);
                go.transform.SetParent(_props.transform, false);
                go.transform.localPosition = position;
                go.AddComponent<MeshFilter>().sharedMesh = _shapes.Get(shape, MeshVariant.Bevelled);
                go.AddComponent<MeshRenderer>().sharedMaterial = worn != null ? worn.sharedMaterial : null;
            }
        }

        void OnDestroy()
        {
            _materials.Dispose();
            _shapes.Dispose();
        }

        static Transform FindNamed(Transform root, string name)
        {
            if (root.name == name)
                return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindNamed(root.GetChild(i), name);
                if (found != null)
                    return found;
            }
            return null;
        }

        static void PlaceFill(Light light, float[] position, float[] color, float intensity, float range, Color fallback)
        {
            if (light == null)
                return;
            light.transform.position = ToVector3(position, light.transform.position);
            light.color = SetLookConfig.ToColor(color, fallback);
            light.intensity = intensity;
            light.range = range;
        }

        /// <summary>Screen positions stay in the view. Core only stores the numbers.</summary>
        static Vector3 ToVector3(float[] xyz, Vector3 fallback)
        {
            if (xyz == null || xyz.Length < 3)
                return fallback;
            return new Vector3(xyz[0], xyz[1], xyz[2]);
        }
    }
}
