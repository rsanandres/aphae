using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace Aphae.Game
{
    /// <summary>A saved camera view, used for comparison shots and the scorecard.</summary>
    public readonly struct CameraBookmark
    {
        public readonly string Name;
        public readonly float Yaw, Pitch, Distance;
        public readonly Vector3 Focus;

        public CameraBookmark(string name, float yaw, float pitch, float distance, Vector3 focus)
        {
            Name = name;
            Yaw = yaw;
            Pitch = pitch;
            Distance = distance;
            Focus = focus;
        }
    }

    /// <summary>
    /// The observer camera in the scene: a Cinemachine orbit around a pivot
    /// on the floor, driven by ObserverCameraModel. The model does the
    /// smoothing, so Cinemachine runs undamped here (one layer of easing).
    /// Right-drag orbits, WASD/arrows/middle-drag pan, the wheel zooms,
    /// Home shows the whole room.
    /// </summary>
    public sealed class ObserverCameraRig : MonoBehaviour
    {
        public const float FieldOfView = 30f;
        /// <summary>The narrowest window the saved views are framed for. A narrower one sees more above and below, never less at the sides.</summary>
        public const float NarrowestAspect = 1.6f;
        const float OrbitSpeed = 0.25f, PanKeySpeed = 0.55f, PanDragSpeed = 0.0016f;

        Transform _pivot;
        CinemachineOrbitalFollow _orbit;
        StyleManager _styles;
        Vector2 _officeExtents;
        float _fieldOfView = FieldOfView;

        public ObserverCameraModel Model { get; private set; }
        /// <summary>Where Home returns. Empty uses the whole-office frame.</summary>
        public CameraBookmark? HomeBookmark { get; set; }
        public CinemachineCamera VirtualCamera { get; private set; }
        public Camera Camera { get; private set; }
        /// <summary>Set false to ignore mouse and keyboard (menus, comparison shots).</summary>
        public bool InputEnabled = true;
        internal bool HoldView;
        /// <summary>When the player last moved the camera by hand, in game-loop seconds.</summary>
        public float SteeredAt { get; private set; } = float.NegativeInfinity;
        bool _readingInput;

        public static readonly CameraBookmark Wide = new CameraBookmark("wide", 0f, 42f, 26f, new Vector3(0f, 0.5f, 0f));
        public static readonly CameraBookmark Close = new CameraBookmark("close", 28f, 30f, 9.5f, new Vector3(-4.6f, 0.7f, 1.6f));
        public static readonly CameraBookmark Lounge = new CameraBookmark("lounge", -32f, 34f, 12f, new Vector3(5.4f, 0.6f, -3.2f));
        public static readonly IReadOnlyList<CameraBookmark> Bookmarks = new[] { Wide, Close, Lounge };

        public static ObserverCameraRig Create(Transform parent, Camera camera, Room room, StyleManager styles)
        {
            var go = new GameObject("Observer Camera");
            go.transform.SetParent(parent, false);
            var rig = go.AddComponent<ObserverCameraRig>();
            rig.Init(camera, room, styles);
            return rig;
        }

        void Init(Camera camera, Room room, StyleManager styles)
        {
            Camera = camera;
            _styles = styles;
            _officeExtents = new Vector2(room.Width * 0.5f + 1f, room.Depth * 0.5f + 1f);
            Model = new ObserverCameraModel(_officeExtents);
            Model.Snap();
            Model.Moving += () =>
            {
                if (_readingInput)
                    SteeredAt = Time.time;
            };

            // Beside the virtual camera, never under it: Cinemachine moves this transform, and several times a
            // frame at a low frame rate, so a child pivot is dragged along and the camera chases its own target.
            _pivot = new GameObject("Camera Pivot").transform;
            _pivot.SetParent(transform.parent, false);

            if (camera.GetComponent<CinemachineBrain>() == null)
                camera.gameObject.AddComponent<CinemachineBrain>();
            camera.fieldOfView = FieldOfView;

            VirtualCamera = gameObject.AddComponent<CinemachineCamera>();
            VirtualCamera.Follow = _pivot;
            var lens = VirtualCamera.Lens;
            lens.FieldOfView = FieldOfView;
            lens.NearClipPlane = 0.3f;
            lens.FarClipPlane = 200f;
            VirtualCamera.Lens = lens;

            _orbit = gameObject.AddComponent<CinemachineOrbitalFollow>();
            _orbit.OrbitStyle = CinemachineOrbitalFollow.OrbitStyles.Sphere;
            _orbit.TrackerSettings.BindingMode = Unity.Cinemachine.TargetTracking.BindingMode.WorldSpace;
            _orbit.TrackerSettings.PositionDamping = Vector3.zero;
            _orbit.HorizontalAxis.Range = new Vector2(-180f, 180f);
            _orbit.HorizontalAxis.Wrap = true;
            _orbit.HorizontalAxis.Recentering.Enabled = false;
            _orbit.VerticalAxis.Range = new Vector2(ObserverCameraModel.MinPitch, ObserverCameraModel.MaxPitch);
            _orbit.VerticalAxis.Wrap = false;
            _orbit.VerticalAxis.Recentering.Enabled = false;
            gameObject.AddComponent<CinemachineHardLookAt>();
            Apply();
        }

        public void GoTo(CameraBookmark view, bool snap = false)
        {
            Model.SetView(view.Yaw, view.Pitch, view.Distance, view.Focus);
            if (snap)
            {
                Model.Snap();
                Apply();
            }
        }

        void Update()
        {
            _readingInput = true;
            if (InputEnabled)
                ReadInput();
            _readingInput = false;
            if (!HoldView)
                Model.Tick(Time.unscaledDeltaTime);
            Apply();
        }

        void Apply()
        {
            FitWindow();
            _pivot.position = Model.Focus;
            _orbit.Radius = Model.Distance;
            _orbit.HorizontalAxis.Value = Model.Yaw;
            _orbit.VerticalAxis.Value = Model.Pitch;
            if (_styles != null)
                _styles.FocusPoint = Model.Focus;
        }

        void ReadInput()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                Vector2 pan = Vector2.zero;
                if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) pan.x -= 1f;
                if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) pan.x += 1f;
                if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) pan.y -= 1f;
                if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) pan.y += 1f;
                if (pan != Vector2.zero)
                    Model.Pan(pan.normalized * PanKeySpeed * Time.unscaledDeltaTime);
                if (keyboard.homeKey.wasPressedThisFrame)
                {
                    if (HomeBookmark.HasValue)
                        GoTo(HomeBookmark.Value);
                    else
                        Model.Reframe();
                }
            }

            var mouse = Mouse.current;
            if (mouse == null)
                return;
            bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
            Vector2 delta = mouse.delta.ReadValue();
            if (mouse.rightButton.isPressed)
                Model.Orbit(delta.x * OrbitSpeed, -delta.y * OrbitSpeed);
            else if (mouse.middleButton.isPressed)
                Model.Pan(-delta * PanDragSpeed);

            float wheel = mouse.scroll.ReadValue().y;
            // One wheel notch reads as 1 and is one step, as before. A trackpad reports many small
            // values, which used to count as a full step each and sent the zoom straight to its limit.
            if (!overUi && Mathf.Abs(wheel) > 0.01f)
                Model.Zoom(Mathf.Clamp(wheel, -1f, 1f));
        }

        /// <summary>Frame a data set. Pan limits and the follow distance come from that set.</summary>
        public void ApplyFraming(float yaw, float pitch, float distance, Vector3 focus, float fieldOfView, Vector2 panExtents, float followDistance, float minDistance, float maxDistance, bool snap)
        {
            Model.SetDistanceLimits(minDistance, maxDistance);
            Model.SetPanExtents(panExtents);
            Model.FollowDistanceLimit = followDistance > 0f ? followDistance : ObserverCameraModel.FollowDistance;
            Model.SetView(yaw, pitch, distance, focus);
            SetFieldOfView(fieldOfView);
            if (snap)
            {
                Model.Snap();
                Apply();
            }
        }

        /// <summary>The original office frame: wide, and Home clears any set bookmark.</summary>
        public void FrameOffice(bool snap)
        {
            HomeBookmark = null;
            Model.SetDistanceLimits(ObserverCameraModel.MinDistance, ObserverCameraModel.MaxDistance);
            Model.SetPanExtents(_officeExtents);
            Model.FollowDistanceLimit = ObserverCameraModel.FollowDistance;
            Model.Reframe();
            SetFieldOfView(FieldOfView);
            if (snap)
            {
                Model.Snap();
                Apply();
            }
        }

        void SetFieldOfView(float fieldOfView)
        {
            _fieldOfView = fieldOfView;
            FitWindow();
            if (Camera != null && VirtualCamera != null)
                Camera.fieldOfView = VirtualCamera.Lens.FieldOfView;
        }

        // The window can change shape at any time, so this follows it.
        void FitWindow()
        {
            if (Camera == null || VirtualCamera == null)
                return;
            var lens = VirtualCamera.Lens;
            lens.FieldOfView = FieldOfViewFor(_fieldOfView, Camera.aspect);
            VirtualCamera.Lens = lens;
        }

        /// <summary>The same view in a wide window, and one just as wide across in a narrow one.</summary>
        public static float FieldOfViewFor(float fieldOfView, float aspect) => aspect >= NarrowestAspect || aspect <= 0f
            ? fieldOfView
            : 2f * Mathf.Rad2Deg * Mathf.Atan(Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad) * NarrowestAspect / aspect);
    }
}
