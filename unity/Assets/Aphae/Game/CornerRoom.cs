#if (UNITY_STANDALONE_OSX || UNITY_STANDALONE_WIN) && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Aphae.Game
{
    // The regular player runs offscreen for the native panel. No shell, input,
    // episode, audio director or SaveKeeper lives in this scene.
    public sealed class CornerRoom : MonoBehaviour
    {
        CornerLife _life;
        bool _hidden;
        Camera _camera;
        RenderTexture _room;
        Texture2D _pixels;
        byte[] _rgba;

        public void Open(GameRoot root, StyleAssets assets, VisualLibrary visuals, Light sun)
        {
#if UNITY_STANDALONE_WIN
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "--corner-pipes");
            if (i < 0 || i + 2 >= args.Length || !long.TryParse(args[i+1], out long input) ||
                !long.TryParse(args[i+2], out long output))
            {
                enabled = false;
                Application.Quit();
                return;
            }
            _input = new IntPtr(input);
            _output = new IntPtr(output);
#endif
            Application.runInBackground = true;
            AudioListener.pause = true;
            sun.enabled = false;
            FindFirstObjectByType<Volume>().enabled = false;
            _camera = Camera.main;
            _life = new CornerLife(root, assets, visuals, _camera);

            // Black foot shadows darken the deck without punching holes in it
            // or casting stray pixels through the gaps in the railing.
            root.Styles.MaterialFor(Palette.Shadow, SurfaceKind.Transparent)
                .SetFloat("_ColorMask", (float)(ColorWriteMask.All & ~ColorWriteMask.Alpha));

            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 12;
            assets.ambientOcclusionFeature?.SetActive(false);
            assets.pipeline.msaaSampleCount = 1;
            var data = _camera.GetUniversalAdditionalCameraData();
            data.renderShadows = false;
            data.renderPostProcessing = false;
            _camera.allowHDR = false;
            _camera.backgroundColor = Color.clear;
            const int width = 640;
            _camera.enabled = false;
            _camera.targetTexture = _room = new RenderTexture(width, width * 5 / 8, 24, RenderTextureFormat.ARGB32);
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

#if UNITY_STANDALONE_WIN
        // Inherited anonymous pipes, separate from the player's own stdio.
        IntPtr _input, _output;
        [DllImport("kernel32.dll")]
        static extern bool PeekNamedPipe(IntPtr pipe, IntPtr buffer, int size,
            IntPtr read, out int available, IntPtr remaining);
        [DllImport("kernel32.dll")]
        static extern bool ReadFile(IntPtr pipe, [Out] byte[] data, int count, out int read, IntPtr asyncInfo);
        [DllImport("kernel32.dll")]
        static extern bool WriteFile(IntPtr pipe, IntPtr data, int count, out int sent, IntPtr asyncInfo);
#else
        // The launcher passes a private duplex Unix socket as standard input.
        // EOF also stops the player if the host is killed.
        const int Interrupted = 4, WouldBlock = 35; // Darwin EINTR and EAGAIN
        [DllImport("libSystem", SetLastError = true)]
        static extern IntPtr recv(int fd, [Out] byte[] data, UIntPtr count, int flags);
        [DllImport("libSystem", SetLastError = true)]
        static extern IntPtr send(int fd, IntPtr data, UIntPtr count, int flags);
#endif
        readonly byte[] _controls = new byte[3072], _caption = new byte[256];

        int _received;
        bool ReadControls()
        {
            // Read a burst at once. Even a fast mouse can otherwise leave
            // the release seconds behind at twelve frames per second.
            int n;
#if UNITY_STANDALONE_WIN
            if (!PeekNamedPipe(_input, IntPtr.Zero, 0, IntPtr.Zero, out int available, IntPtr.Zero)) return false;
            if (available == 0) return true;
            if (!ReadFile(_input, _controls, Math.Min(available, _controls.Length), out n, IntPtr.Zero)) return false;
#else
            do
            {
                n = recv(0, _controls, (UIntPtr)_controls.Length, 0x80).ToInt32(); // MSG_DONTWAIT
            } while (n < 0 && Marshal.GetLastWin32Error() == Interrupted);
            if (n < 0) return Marshal.GetLastWin32Error() == WouldBlock;
#endif
            if (n == 0) return false;
            for (int i = 0; i < n; i++)
            {
                _command[_received++] = _controls[i];
                if (_received < 3) continue;
                _received = 0;
                char action = (char)_command[0];
                if (action == 'v') _life.Speech.Enable(_command[1] != 0);
                else if (action == 'h') { _hidden = true; _life.Speech.Stop(); }
                else if (action == 's') _hidden = false;
                else _life.Input(action, new Vector2(_command[1], _command[2]) / 255f, _command[1]);
            }
            return true;
        }
        readonly byte[] _command = new byte[3];

        bool Write(IntPtr data, int bytes)
        {
            while (bytes > 0)
            {
#if UNITY_STANDALONE_WIN
                if (!WriteFile(_output, data, bytes, out int sent, IntPtr.Zero)) return false;
#else
                int sent = send(0, data, (UIntPtr)bytes, 0).ToInt32();
                if (sent < 0 && Marshal.GetLastWin32Error() == Interrupted) continue;
#endif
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

        // Length in bytes, then signed little-endian 32 kHz mono after any photos.
        bool WriteVoice(short[] samples)
        {
            var length = GCHandle.Alloc(BitConverter.GetBytes(samples.Length * 2), GCHandleType.Pinned);
            var audio = GCHandle.Alloc(samples, GCHandleType.Pinned);
            try
            {
                return Write(length.AddrOfPinnedObject(), 4) && Write(audio.AddrOfPinnedObject(), samples.Length * 2);
            }
            finally { audio.Free(); length.Free(); }
        }

        void Present()
        {
            var old = RenderTexture.active;
            RenderTexture.active = _room;
            _pixels.ReadPixels(new Rect(0, 0, _room.width, _room.height), 0, 0, false);
            RenderTexture.active = old;
            Array.Clear(_caption, 0, _caption.Length);
            string line = _life.Line ?? "";
            Encoding.UTF8.GetBytes(line, 0, Math.Min(79, line.Length), _caption, 0);
            // UTF-8 needs at most 237 bytes. Byte 240 counts appended prints.
            // Then count, radius in frame heights and five normalized chest centres.
            _caption[238] = _life.Speech.Present(line, out var samples);
            _caption[239] = _life.Listener; // cast name to ignore when addressed directly
            _caption[241] = (byte)_life.CastCount;
            _caption[242] = (byte)Mathf.RoundToInt(255 * CornerLife.HitRadius / (2 * _camera.orthographicSize));
            for (int i = 0; i < _life.CastCount; i++)
            {
                var centre = _life.HitCentre(i);
                _caption[243 + 2 * i] = (byte)Mathf.RoundToInt(Mathf.Clamp01(centre.x) * 255);
                _caption[244 + 2 * i] = (byte)Mathf.RoundToInt(Mathf.Clamp01(centre.y) * 255);
            }
            // A nonzero id marks a two-row offer. Ignore stale clicks on the previous frame.
            _caption[253] = _life.ChoiceId;
            // The last two bytes use the same bottom-left coordinates as clicks.
            if (line.Length > 0)
            {
                var speaker = _life.Speaker;
                _caption[254] = (byte)Mathf.RoundToInt(Mathf.Clamp01(speaker.x) * 255);
                _caption[255] = (byte)Mathf.RoundToInt(Mathf.Clamp01(speaker.y) * 255);
            }
            _pixels.GetRawTextureData<byte>().CopyTo(_rgba);
            _life.Photograph(_rgba, !_hidden);
            var prints = _life.NewPrints();
            if (prints != null) _caption[240] = (byte)(prints.Length / (CornerPicture.Bytes + 64));
            var extra = prints == null ? default : GCHandle.Alloc(prints, GCHandleType.Pinned);
            var pixels = GCHandle.Alloc(_rgba, GCHandleType.Pinned);
            var pin = GCHandle.Alloc(_caption, GCHandleType.Pinned);
            try
            {
                if (!Write(pin.AddrOfPinnedObject(), _caption.Length) ||
                    !Write(pixels.AddrOfPinnedObject(), _room.width * _room.height * 4) ||
                    prints != null && !Write(extra.AddrOfPinnedObject(), prints.Length) ||
                    _caption[238] == 2 && !WriteVoice(samples))
                    Application.Quit();
            }
            finally
            {
                if (extra.IsAllocated) extra.Free();
                pin.Free();
                pixels.Free();
            }
        }
    }
}
#endif
