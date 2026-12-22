#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;
using System.Text;
using Aphae.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Aphae.Game
{
    // The regular player runs offscreen for the Mac panel. No shell, input,
    // episode, audio director or SaveKeeper lives in this scene.
    public sealed class CornerRoom : MonoBehaviour
    {
        CornerPreview _life;
        bool _hidden;
        Camera _camera;
        RenderTexture _room;
        Texture2D _pixels;
        byte[] _rgba;

        public void Open(GameRoot root, StyleAssets assets, VisualLibrary visuals, Light sun)
        {
            Application.runInBackground = true;
            AudioListener.pause = true;
            sun.enabled = false;
            FindFirstObjectByType<Volume>().enabled = false;
            _camera = Camera.main;
            _life = new CornerPreview(root, assets, visuals, _camera);

            QualitySettings.vSyncCount = 0;
            bool baseline = Environment.GetEnvironmentVariable("APHAE_BASELINE") == "1";
            Application.targetFrameRate = baseline ? 60 : 12;
            if (!baseline)
            {
                assets.ambientOcclusionFeature?.SetActive(false);
                assets.pipeline.msaaSampleCount = 1;
                _camera.GetUniversalAdditionalCameraData().renderShadows = false;
            }
            int width = baseline ? 960 : 640;
            _camera.enabled = false;
            _camera.fieldOfView = 32;
            _camera.targetTexture = _room = new RenderTexture(width, width * 5 / 8, 24);
            _pixels = new Texture2D(width, _room.height, TextureFormat.RGBA32, false);
            _rgba = new byte[width * _room.height * 4];
            Debug.Log($"Corner {_room.width}x{_room.height} {GraphicsSettings.currentRenderPipeline}");
        }

        void Update()
        {
            if (!ReadControls()) { Application.Quit(); return; }
            _life.Tick(Time.deltaTime);
        }

        void LateUpdate()
        {
            if (!_hidden)
            {
                // In batch mode the player does not draw the camera automatically.
                _camera.Render();
                Present();
            }
        }

        // The launcher passes a private duplex Unix socket as standard input.
        // EOF also stops the player if the host is killed.
        const int Interrupted = 4, WouldBlock = 35; // Darwin EINTR and EAGAIN
        [DllImport("libSystem", SetLastError = true)]
        static extern IntPtr recv(int fd, [Out] byte[] data, UIntPtr count, int flags);
        [DllImport("libSystem", SetLastError = true)]
        static extern IntPtr send(int fd, IntPtr data, UIntPtr count, int flags);
        readonly byte[] _controls = new byte[3], _caption = new byte[256];

        int _received;
        bool ReadControls()
        {
            // One three-byte command per frame. A short read may split a click.
            int n;
            do
            {
                n = recv(0, _controls, (UIntPtr)(3 - _received), 0x80).ToInt32(); // MSG_DONTWAIT
            } while (n < 0 && Marshal.GetLastWin32Error() == Interrupted);
            if (n < 0) return Marshal.GetLastWin32Error() == WouldBlock;
            if (n == 0) return false;
            for (int i = 0; i < n; i++) _command[_received++] = _controls[i];
            if (_received < 3) return true;
            _received = 0;
            switch ((char)_command[0])
            {
                case 'h': _hidden = true; break;
                case 's': _hidden = false; break;
                case 'c': _life.Poke(new Vector2(_command[1], _command[2]) / 255f); break;
            }
            return true;
        }
        readonly byte[] _command = new byte[3];

        static bool Write(IntPtr data, int bytes)
        {
            while (bytes > 0)
            {
                int sent = send(0, data, (UIntPtr)bytes, 0).ToInt32();
                if (sent < 0 && Marshal.GetLastWin32Error() == Interrupted) continue;
                if (sent <= 0) return false;
                data += sent;
                bytes -= sent;
            }
            return true;
        }

        void OnApplicationQuit() => _life?.Save();

        void OnDestroy()
        {
            if (_room != null) _room.Release();
            Destroy(_pixels);
            Destroy(_room);
        }

        void Present()
        {
            var old = RenderTexture.active;
            RenderTexture.active = _room;
            _pixels.ReadPixels(new Rect(0, 0, _room.width, _room.height), 0, 0, false);
            RenderTexture.active = old;
            Array.Clear(_caption, 0, _caption.Length);
            string line = _life.Line ?? "";
            Encoding.UTF8.GetBytes(line, 0, Math.Min(80, line.Length), _caption, 0);
            _pixels.GetRawTextureData<byte>().CopyTo(_rgba);
            var pixels = GCHandle.Alloc(_rgba, GCHandleType.Pinned);
            var pin = GCHandle.Alloc(_caption, GCHandleType.Pinned);
            try
            {
                if (!Write(pin.AddrOfPinnedObject(), _caption.Length) ||
                    !Write(pixels.AddrOfPinnedObject(), _room.width * _room.height * 4))
                    Application.Quit();
            }
            finally { pin.Free(); pixels.Free(); }
        }
    }

    // The basic free-play room can be replaced without touching the Mac transport.
    sealed class CornerPreview
    {
        const string StartingRoom = PlayableSetController.PoolSetId;
        readonly Simulation _sim;
        readonly AgentView[] _cast;
        readonly Camera _camera;
        int _watch;
        float _distance = 15f, _pitch = 36f;
        Vector3 _focus;
        string _line = "";
        float _until;
        bool _close;

        public string Line => Time.time < _until ? _line : "";

        public CornerPreview(GameRoot root, StyleAssets assets, VisualLibrary visuals, Camera camera)
        {
            _camera = camera;
            var def = PlayableSetDefinition.Load(StartingRoom);
            _sim = PlayableSetBuilder.CreateSimulation(def, root.RunSeed);
            var stage = PlayableSetStage.Create(root.transform, def, _camera, assets);
            _cast = new AgentView[_sim.Agents.Count];
            for (int i = 0; i < _cast.Length; i++)
            {
                var view = AgentView.Create(root.transform, root.Styles, _sim, null, _sim.Agents[i], visuals);
                view.ApplySetPlacement(stage, def.primitiveCharacterScale);
                _cast[i] = view;
            }
            stage.SetLook(def.defaultLook, _cast);
            // The regular cutaway needs HUD labels, which do not exist here.
            foreach (var parasol in stage.GetComponentsInChildren<ParasolCutaway>())
                parasol.gameObject.SetActive(false);
            _focus = GroupCenter(out _distance);
            _sim.Conversations.LineSpoken += (_, speaker, listener, _, _, _) =>
            {
                Array.Find(_cast, v => v.Agent == listener)?.SetSpeaking(false);
                Array.Find(_cast, v => v.Agent == speaker)?.SetSpeaking(true);
            };
            _sim.Conversations.Ended += (talk, _, _) =>
            {
                foreach (var view in _cast)
                    if (view.Agent == talk.A || view.Agent == talk.B)
                        view.SetSpeaking(false);
            };
            _sim.Secrets.Whispered += (speaker, _, line) => Say(speaker, line);
        }

        public void Save() { } // Free-play preview has no save.

        void Say(AgentSim speaker, string line)
        {
            if (_close && _cast[_watch].Agent != speaker) return;
            _line = CastNames.Of(speaker) + "  " + line.Replace('—', ',');
            _until = Time.time + 4;
        }

        Vector3 GroupCenter(out float distance)
        {
            var bounds = new Bounds(_cast[0].FocusPoint, Vector3.zero);
            foreach (var view in _cast) bounds.Encapsulate(view.FocusPoint);
            distance = Mathf.Clamp(6 + bounds.size.x * 1.3f + bounds.size.z * .4f, 15, 26);
            // Keep the water and deck in frame even when everyone is on one side.
            float pan = Mathf.Max(0, 9.5f - distance * .44f);
            return new Vector3(Mathf.Clamp(bounds.center.x, -pan, pan), bounds.center.y,
                Mathf.Clamp(bounds.center.z, -1, 1));
        }

        // Unit coordinates from the bottom left. A drag never reaches this method.
        public void Poke(Vector2 point)
        {
            _close = !_close;
            if (!_close) return;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < _cast.Length; i++)
            {
                Vector2 delta = (Vector2)_camera.WorldToViewportPoint(_cast[i].FocusPoint) - point;
                delta.x *= 1.6f;
                if (delta.sqrMagnitude >= nearest) continue;
                nearest = delta.sqrMagnitude;
                _watch = i;
            }
        }

        public void Tick(float delta)
        {
            _sim.Advance(delta);
            float t = 1 - Mathf.Exp(-3f * delta);
            var group = GroupCenter(out float distance);
            _focus = Vector3.Lerp(_focus, _close ? _cast[_watch].FocusPoint : group, t);
            _distance = Mathf.Lerp(_distance, _close ? 7 : distance, t);
            _pitch = Mathf.Lerp(_pitch, _close ? 24 : 36, t);
            var rotation = Quaternion.Euler(_pitch, 0, 0);
            _camera.transform.SetPositionAndRotation(_focus + Vector3.up * .6f - rotation * Vector3.forward * _distance, rotation);
        }
    }
}
#endif
