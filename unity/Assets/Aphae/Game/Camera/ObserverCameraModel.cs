using System;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// Where the observer camera is and wants to be: an orbit around a
    /// focus point on the office floor. Pure maths with no scene objects,
    /// so limits, panning, following and smoothing can be tested directly.
    /// Input moves the targets; Tick eases the current values toward them.
    /// </summary>
    public sealed class ObserverCameraModel
    {
        public const float MinPitch = 20f, MaxPitch = 75f;
        public const float MinDistance = 6f, MaxDistance = 34f;
        public const float DefaultPitch = 42f, DefaultDistance = 26f;
        public const float FollowDistance = 13f;
        public const float FocusHeight = 0.5f;

        /// <summary>How quickly the camera settles, per second.</summary>
        public float Smoothing = 9f;
        /// <summary>Degrees per second while idling in orbit (the title screen).</summary>
        public float IdleOrbitSpeed = 5f;
        public bool IdleOrbit;

        public float TargetYaw, TargetPitch = DefaultPitch, TargetDistance = DefaultDistance;
        public Vector3 TargetFocus = new Vector3(0f, FocusHeight, 0f);

        public float Yaw { get; private set; }
        public float Pitch { get; private set; } = DefaultPitch;
        public float Distance { get; private set; } = DefaultDistance;
        public Vector3 Focus { get; private set; } = new Vector3(0f, FocusHeight, 0f);

        Vector2 _halfExtents;
        float _minDistance = MinDistance, _maxDistance = MaxDistance;
        /// <summary>How close Follow pulls the camera. Sets can override the office default.</summary>
        public float FollowDistanceLimit = FollowDistance;
        Func<Vector3> _followTarget;
        /// <summary>Raised just before the view is steered: by the player, a selection or a saved view. Never by easing or following.</summary>
        public event Action Moving;
        float _distanceBeforeFollow;

        /// <param name="halfExtents">How far the focus may move from the room centre on X and Z.</param>
        public ObserverCameraModel(Vector2 halfExtents)
        {
            _halfExtents = halfExtents;
        }

        public bool IsFollowing => _followTarget != null;
        public Quaternion Rotation => Quaternion.Euler(Pitch, Yaw, 0f);
        public Vector3 Position => Focus + Rotation * new Vector3(0f, 0f, -Distance);

        public void Orbit(float yawDegrees, float pitchDegrees)
        {
            if (yawDegrees == 0f && pitchDegrees == 0f)
                return;
            Moving?.Invoke();
            TargetYaw = Mathf.Repeat(TargetYaw + yawDegrees + 180f, 360f) - 180f;
            TargetPitch = Mathf.Clamp(TargetPitch + pitchDegrees, MinPitch, MaxPitch);
        }

        /// <summary>Positive steps zoom in. Each step is ten percent of the distance.</summary>
        public void Zoom(float steps)
        {
            Moving?.Invoke();
            TargetDistance = Mathf.Clamp(TargetDistance * Mathf.Pow(0.9f, steps), _minDistance, _maxDistance);
        }

        /// <summary>
        /// Slide the focus across the floor, in the camera's own left/right
        /// and near/far directions. Panning lets go of a followed agent.
        /// </summary>
        public void Pan(Vector2 amount)
        {
            Moving?.Invoke();
            Release();
            Quaternion heading = Quaternion.Euler(0f, TargetYaw, 0f);
            Vector3 move = heading * new Vector3(amount.x, 0f, amount.y) * TargetDistance;
            TargetFocus = ClampFocus(TargetFocus + move);
        }

        public void Follow(Func<Vector3> target)
        {
            if (target == null)
            {
                Release();
                return;
            }
            Moving?.Invoke();
            if (!IsFollowing)
                _distanceBeforeFollow = TargetDistance;
            _followTarget = target;
            TargetDistance = Mathf.Min(TargetDistance, FollowDistanceLimit);
        }

        public void Release()
        {
            if (!IsFollowing)
                return;
            Moving?.Invoke();
            _followTarget = null;
            TargetDistance = Mathf.Max(TargetDistance, _distanceBeforeFollow);
        }

        /// <summary>Back to the whole-room view.</summary>
        public void Reframe()
        {
            Moving?.Invoke();
            _followTarget = null;
            TargetYaw = 0f;
            TargetPitch = DefaultPitch;
            TargetDistance = DefaultDistance;
            TargetFocus = new Vector3(0f, FocusHeight, 0f);
        }

        public void SetPanExtents(Vector2 halfExtents) => _halfExtents = halfExtents;

        /// <summary>Zoom limits from the set on screen. The office uses the built-in pair.</summary>
        public void SetDistanceLimits(float minDistance, float maxDistance)
        {
            _minDistance = minDistance > 0f ? minDistance : MinDistance;
            _maxDistance = maxDistance > _minDistance ? maxDistance : MaxDistance;
            TargetDistance = Mathf.Clamp(TargetDistance, _minDistance, _maxDistance);
        }

        public void SetView(float yaw, float pitch, float distance, Vector3 focus)
        {
            Moving?.Invoke();
            _followTarget = null;
            TargetYaw = Mathf.Repeat(yaw + 180f, 360f) - 180f;
            TargetPitch = Mathf.Clamp(pitch, MinPitch, MaxPitch);
            TargetDistance = Mathf.Clamp(distance, _minDistance, _maxDistance);
            TargetFocus = ClampFocus(focus);
        }

        /// <summary>Jump straight to the targets.</summary>
        public void Snap()
        {
            ApplyFollow();
            Yaw = TargetYaw;
            Pitch = TargetPitch;
            Distance = TargetDistance;
            Focus = TargetFocus;
        }

        public void Tick(float deltaTime)
        {
            if (IdleOrbit)
                TargetYaw = Mathf.Repeat(TargetYaw + IdleOrbitSpeed * deltaTime + 180f, 360f) - 180f;
            ApplyFollow();

            float t = 1f - Mathf.Exp(-Smoothing * Mathf.Max(deltaTime, 0f));
            Yaw = Mathf.Repeat(Yaw + Mathf.DeltaAngle(Yaw, TargetYaw) * t + 180f, 360f) - 180f;
            Pitch = Mathf.Lerp(Pitch, TargetPitch, t);
            Distance = Mathf.Lerp(Distance, TargetDistance, t);
            Focus = Vector3.Lerp(Focus, TargetFocus, t);
        }

        void ApplyFollow()
        {
            if (_followTarget != null)
                TargetFocus = ClampFocus(_followTarget());
        }

        Vector3 ClampFocus(Vector3 focus)
        {
            return new Vector3(
                Mathf.Clamp(focus.x, -_halfExtents.x, _halfExtents.x),
                Mathf.Max(focus.y, 0f),
                Mathf.Clamp(focus.z, -_halfExtents.y, _halfExtents.y));
        }
    }
}
