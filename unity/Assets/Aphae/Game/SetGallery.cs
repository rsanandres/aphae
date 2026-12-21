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
        GameObject _room;
        bool IsVelvet => _index >= 0 && Sets[_index] == "Velvet";
        int _index = -1;
        bool _paper;
        int _titleDismissedFrame = -1;

        public void Init(GameRoot office, StyleAssets assets, Light sun)
        {
            _office = office;
            // ShellUi and this component can see the same G press in either order.
            office.Loop.StateChanged += (from, _) =>
            {
                if (from == RunState.Title)
                    _titleDismissedFrame = Time.frameCount;
            };
            _assets = assets;
            _sun = sun;
            _volume = FindFirstObjectByType<UnityEngine.Rendering.Volume>();
        }

        void Update()
        {
            var keys = Keyboard.current;
            if (keys == null) return;
            if (keys.gKey.wasPressedThisFrame && Time.frameCount != _titleDismissedFrame &&
                (_index >= 0 || (_office.Loop.IsPlaying && !_office.Episode.Running)))
                Next();
            else if (_index >= 0 && keys.escapeKey.wasPressedThisFrame)
                ReturnToOffice();
            else if (_index >= 0 && keys.tabKey.wasPressedThisFrame)
                ToggleLook();

            if (_index >= 0)
                _camera.orthographicSize = IsVelvet
                    ? Mathf.Max(4.95f, 8.8f / _camera.aspect)
                    : Mathf.Max(6.55f, 11.65f / _camera.aspect);
        }

        internal void Next()
        {
            if (_index == Sets.Length - 1)
            {
                ReturnToOffice();
                return;
            }
            if (_index < 0)
            {
                // Deactivation stops coroutines, including unfinished menu fades.
                _office.Drag.Cancel();
                _office.CloseUp.Leave();
                _office.Shell.Refresh(instant: true);
                _office.gameObject.SetActive(false);
                _office.CameraRig.Camera.enabled = false;
                _sun.enabled = false;
                _volume.enabled = false;
            }
            else RemoveStage();
            string set = Sets[++_index];
            _stage = new GameObject(set);
            _stage.transform.SetParent(transform, false);
            LoadRoom();

            _camera = Child<Camera>("Gallery camera");
            _camera.orthographic = true;
            _camera.transform.rotation = Quaternion.Euler(32, -15, 0);
            _camera.transform.position = Vector3.up * 1.66f - _camera.transform.forward * 32;
            if (IsVelvet)
            {
                // The cast studies use a tighter 17.6-wide orthographic shot.
                _camera.transform.SetPositionAndRotation(new Vector3(3, 16, -31), Quaternion.Euler(24.414f, -9.254f, 0));
            }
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

        void LoadRoom()
        {
            // Velvet has separate Blender palettes with the same posed cast.
            string asset = IsVelvet && _paper ? "VelvetPaper" : Sets[_index];
            _room = Instantiate(Resources.Load<GameObject>("Gallery/" + asset), _stage.transform);
            _room.transform.rotation = Quaternion.Euler(0, 180, 0);
        }

        internal void ToggleLook()
        {
            _paper = !_paper;
            if (IsVelvet)
            {
                _room.SetActive(false);
                Destroy(_room);
                LoadRoom();
            }
            ApplyLook();
        }

        void ApplyLook()
        {
            _assets.pipeline.renderScale = 1;
            _assets.pipeline.upscalingFilter = UnityEngine.Rendering.Universal.UpscalingFilterSelection.Auto;
            _assets.pipeline.msaaSampleCount = 4;
            // The office depth outline catches floor gaps and small facial features.
            _assets.outlineFeature.SetActive(false);
            _assets.quantizeFeature.SetActive(false);
            _assets.ambientOcclusionFeature.SetActive(true);
            RenderSettings.fog = false;
            RenderSettings.ambientSkyColor = _paper ? Color.white : new Color(.64f, .68f, .95f);
            RenderSettings.ambientEquatorColor = _paper ? Color.gray : new Color(.44f, .37f, .55f);
            RenderSettings.ambientGroundColor = new Color(.32f, .21f, .26f);
            _camera.backgroundColor = _paper ? new Color(.92f, .83f, .73f) : new Color(.14f, .1f, .22f);
            _warm.intensity = _paper ? 7 : 18;
            _cool.intensity = _paper ? 6 : 24;
            _key.shadowStrength = _paper ? .28f : .65f;
            _key.color = new Color(1, .84f, .73f);
            _key.intensity = _paper ? 1.18f : .86f;

            if (IsVelvet)
            {
                _camera.backgroundColor = new Color(.41f, .39f, .53f);
                // The Paper materials already emit about half their base color.
                // Keep the front fill clear of the singer's eyes.
                _warm.transform.position = new Vector3(-4.7f, 5.6f, -.6f);
                _cool.transform.position = new Vector3(2, 5.5f, 1.2f);
                _key.intensity = _paper ? .45f : .64f;
                _warm.intensity = _paper ? 1 : 8;
                _cool.intensity = _paper ? 1 : 12;
                RenderSettings.ambientSkyColor = _paper ? Color.gray : new Color(.48f, .53f, .74f);
            }
        }

        void RemoveStage()
        {
            _stage.SetActive(false);
            Destroy(_stage);
        }

        internal void ReturnToOffice()
        {
            RemoveStage();
            _index = -1;
            _office.CameraRig.Camera.enabled = true;
            _office.gameObject.SetActive(true);
            _office.Audio.ResumeAmbience();
            _office.RestorePresentation();
        }
    }
}
