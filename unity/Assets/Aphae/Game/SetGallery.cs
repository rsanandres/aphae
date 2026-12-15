using UnityEngine;
using UnityEngine.InputSystem;

namespace Aphae.Game
{
    // A sibling of GameRoot so the whole live office can sleep during a study.
    public sealed class SetGallery : MonoBehaviour
    {
        static readonly string[] Sets = { "Studio", "Velvet", "Arcade", "Pool", "Office" };
        GameRoot _office;
        StyleAssets _assets;
        Light _sun;
        Light _key, _warm, _cool;
        UnityEngine.Rendering.Volume _volume;
        Camera _camera;
        GameObject _stage;
        int _index = -1;
        bool _paper;

        public void Init(GameRoot office, StyleAssets assets, Light sun)
        {
            _office = office;
            _assets = assets;
            _sun = sun;
            _volume = FindFirstObjectByType<UnityEngine.Rendering.Volume>();
        }

        void Update()
        {
            var keys = Keyboard.current;
            if (keys == null) return;
            if (keys.gKey.wasPressedThisFrame && (_index >= 0 || _office.Loop.IsPlaying))
                Next();
            else if (_index >= 0 && keys.escapeKey.wasPressedThisFrame)
                ReturnToOffice();
            else if (_index >= 0 && keys.tabKey.wasPressedThisFrame)
                ToggleLook();

            if (_index >= 0)
                _camera.orthographicSize = Mathf.Max(6.55f, 11.65f / _camera.aspect);
        }

        void Next()
        {
            if (_index == Sets.Length - 1)
            {
                ReturnToOffice();
                return;
            }
            if (_index < 0)
            {
                _office.gameObject.SetActive(false);
                _office.CameraRig.Camera.enabled = false;
                _sun.enabled = false;
                _volume.enabled = false;
            }
            else RemoveStage();
            string set = Sets[++_index];
            _stage = new GameObject(set);
            _stage.transform.SetParent(transform, false);
            var room = Instantiate(Resources.Load<GameObject>("Gallery/" + set), _stage.transform);
            // glTFast mirrors X. Turn the Blender front toward the office camera.
            room.transform.rotation = Quaternion.Euler(0, 180, 0);
            if (set == "Velvet")
            {
                Cast("Pip", "Happy", new Vector3(-4.6f, .44f, 1.5f), -10);
                Cast("Mona", "Angry", new Vector3(.62f, 1.3f, 2.95f), -8);
                Cast("Dot", "Smug", new Vector3(-2.45f, 0, -.85f), -8);
                Cast("Peel", "Shocked", new Vector3(.9f, 0, -4.1f), 12);
                Cast("Boo", "Sad", new Vector3(-2.5f, 0, -4.1f), -36);
            }

            _camera = Child<Camera>("Gallery camera");
            _camera.orthographic = true;
            _camera.transform.rotation = Quaternion.Euler(32, -15, 0);
            _camera.transform.position = Vector3.up * 1.66f - _camera.transform.forward * 32;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _key = Child<Light>("Key");
            _key.type = LightType.Directional;
            _key.transform.rotation = Quaternion.Euler(48, 32, 0);
            _key.shadows = LightShadows.Soft;
            bool club = set == "Velvet" || set == "Arcade";
            _warm = Fill(new Vector3(-5, 4, 2), club ? new Color(1, .32f, .42f) : new Color(1, .86f, .7f));
            _cool = Fill(new Vector3(4, 5, 1), new Color(.52f, .73f, 1));
            ApplyLook();
        }

        Light Fill(Vector3 position, Color color)
        {
            var light = Child<Light>("Fill");
            light.type = LightType.Point;
            light.transform.position = position;
            light.color = color;
            light.range = 10;
            return light;
        }

        T Child<T>(string label) where T : Component
        {
            var go = new GameObject(label);
            go.transform.SetParent(_stage.transform, false);
            return go.AddComponent<T>();
        }

        void Cast(string id, string expression, Vector3 position, float yaw)
        {
            var actor = PrefabCharacter.Create(_stage.transform, Resources.Load<GameObject>("Gallery/" + id));
            actor.transform.SetPositionAndRotation(position, Quaternion.Euler(0, 180 + yaw, 0));
            foreach (var mesh in actor.GetComponentsInChildren<MeshRenderer>(true))
            {
                mesh.transform.localScale = Vector3.one;
                mesh.gameObject.SetActive(mesh.name == "Body" || mesh.name == expression);
                if (mesh.name == "Body")
                    actor.BubbleAnchor.position = position + Vector3.up * (mesh.bounds.max.y - position.y + .05f);
            }
        }

        void ToggleLook()
        {
            _paper = !_paper;
            ApplyLook();
        }

        void ApplyLook()
        {
            _assets.pipeline.renderScale = 1;
            _assets.pipeline.msaaSampleCount = 4;
            _assets.outlineFeature.SetActive(_paper);
            _assets.quantizeFeature.SetActive(false);
            _assets.ambientOcclusionFeature.SetActive(true);
            RenderSettings.fog = false;
            RenderSettings.ambientSkyColor = _paper ? Color.white : new Color(.64f, .68f, .95f);
            RenderSettings.ambientEquatorColor = _paper ? Color.gray : new Color(.44f, .37f, .55f);
            RenderSettings.ambientGroundColor = new Color(.32f, .21f, .26f);
            _camera.backgroundColor = _paper ? new Color(.92f, .83f, .73f) : new Color(.14f, .1f, .22f);
            Shader.SetGlobalFloat("_AphaeOutlineThickness", 1f);
            _warm.intensity = _paper ? 7 : 18;
            _cool.intensity = _paper ? 6 : 24;
            _key.shadowStrength = .65f;
            _key.color = new Color(1, .84f, .73f);
            _key.intensity = _paper ? 1.48f : .86f;
        }

        void RemoveStage()
        {
            _stage.SetActive(false);
            Destroy(_stage);
        }

        void ReturnToOffice()
        {
            RemoveStage();
            _index = -1;
            _sun.enabled = true;
            _volume.enabled = true;
            _office.CameraRig.Camera.enabled = true;
            _office.gameObject.SetActive(true);
            _office.Styles.Apply(_office.Styles.CurrentIndex);
        }
    }
}
