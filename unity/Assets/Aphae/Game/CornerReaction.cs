using UnityEngine;

namespace Aphae.Game
{
    // The view still owns the walk and the seat. Play a flourish about the
    // middle of the model and return it to its exact local pose each frame.
    internal sealed class CornerReaction
    {
        enum Move { Pounce, Hiss, Flip, Skid, Hover, Vanish, Spin, Bow, Flap, Tumble, Snap }

        readonly Transform _model, _rays;
        readonly Vector3 _rest, _size;
        readonly Quaternion _rotation;
        readonly AgentView _view;
        readonly Camera _camera;
        Move _move;
        float _age = 10;
        int _streak;
        bool _again;
        const float Duration = 2.3f;

        public CornerReaction(AgentView view, StyleManager styles, Transform parent, Quaternion turn, Camera camera)
        {
            _view = view;
            _camera = camera;
            _model = view.Visual.Root;
            _rest = _model.localPosition;
            _rotation = _model.localRotation;
            _size = _model.localScale;
            _rays = Build.Group("Startle", parent, Vector3.zero);
            _rays.rotation = turn;
            for (int i = 0; i < 8; i++)
            {
                var direction = Quaternion.Euler(0, 0, 45 * i + 22);
                Build.Box(styles, _rays, "Ray", new Vector3(.14f, .55f, .12f), direction * Vector3.up * 1.52f,
                    i % 2 == 0 ? Palette.White : Palette.WarmYellow, SurfaceKind.Glow).transform.localRotation = direction;
            }
            _rays.gameObject.SetActive(false);
        }

        internal bool Active => _age < Duration;
        public Vector3 Offset { get; private set; }

        public void Stop() => _age = Duration;

        // Use the same chest pivot and hit offset as pokes. Step restores
        // the artist's original local transform before the next pose.
        public void Carry(Vector3 centre, float roll, float scale)
        {
            Vector3 pivot = _view.transform.position + Vector3.up;
            var turn = Quaternion.AngleAxis(roll, Vector3.forward);
            // Keep an ongoing poke relative to the staged position.
            Offset = centre - pivot + turn * Offset * scale;
            if (_rays.gameObject.activeSelf) _rays.position += centre - pivot;
            _model.position = centre + turn * (_model.position - pivot) * scale;
            _model.rotation = turn * _model.rotation;
            _model.localScale *= scale;
        }

        public bool Hit()
        {
            _streak = _age < .85f ? _streak + 1 : 1;
            _age = 0;
            _again = !_again;
            bool cross = (_view.Visual as VelvetCharacter)?.Mood is VelvetMood.Annoyed or VelvetMood.Sad;
            bool big = cross != _again;
            _move = _streak >= 3 ? Move.Snap : _view.Agent.Id switch
            {
                "dave" => big ? Move.Pounce : Move.Hiss,
                "emma" => big ? Move.Flip : Move.Skid,
                "alice" => big ? Move.Hover : Move.Vanish,
                "bob" => big ? Move.Spin : Move.Bow,
                _ => big ? Move.Flap : Move.Tumble
            };
            return _move == Move.Snap;
        }

        public void Step(float delta, float walkRate)
        {
            _model.SetLocalPositionAndRotation(_rest, _rotation);
            _model.localScale = _size;
            Offset = Vector3.zero;
            _rays.gameObject.SetActive(_age < .48f);
            if (Active && _view.Visual is VelvetCharacter actor)
            {
                actor.Face = _view.FocusPoint + Vector3.back;
                actor.Beat = _age;
                actor.GestureNow = _move is Move.Snap or Move.Hiss ? Gesture.Refuse : Gesture.Reach;
            }
            _view.Step(delta, walkRate);
            if (!Active) return;

            float t = _age;
            _age += delta;
            float k = Mathf.SmoothStep(1, 0, Mathf.InverseLerp(1.65f, Duration, t));
            float hop = Mathf.Abs(Mathf.Sin(6 * t));
            float rise = .4f + .25f * hop, side = 0, scale = 1;
            Vector3 turn = default;
            switch (_move)
            {
                case Move.Pounce: rise += 1.4f * hop; turn.z = 30 * Mathf.Cos(6 * t); break;
                case Move.Hiss: scale = 1.4f; turn.z = 26 * Mathf.Cos(15 * t); break;
                case Move.Flip: rise += 1.15f; turn.z = 360 * Mathf.SmoothStep(0, 1, Mathf.Repeat(t + .18f, 1)); break;
                case Move.Skid: side = 1.18f * Mathf.Sin(5 * t); turn.z = -55 * Mathf.Cos(5 * t); break;
                case Move.Hover: rise += 1.3f + .35f * Mathf.Sin(t * 7); turn.x = 25; turn.z = 28 * Mathf.Cos(t * 4); break;
                case Move.Vanish: scale = .28f + .55f * hop; turn.y = 180; break;
                case Move.Spin: turn.y = 720 * t + 60; rise += hop; break;
                case Move.Bow: turn.x = 60 * Mathf.Cos(t * 6); turn.z = 25; break;
                case Move.Flap: rise += .85f; turn.z = 45 * Mathf.Cos(t * 13); break;
                case Move.Tumble: turn.x = 360 * t + 60; rise += hop; break;
                case Move.Snap: turn.z = 22 * Mathf.Cos(18 * t); scale = 1.5f; rise += hop; break;
            }

            var pivot = _view.FocusPoint + Vector3.up * .36f;
            var rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(turn), k);
            float ratio = Mathf.Lerp(1, scale, k);
            Offset = new Vector3(side, rise, 0) * k;
            _model.position = pivot + rotation * (_model.position - pivot) * ratio + Offset;
            _model.rotation = rotation * _model.rotation;
            _model.localScale = _size * ratio;
            _rays.position = pivot + Vector3.up * rise;
            // Grow a little less near the side rails.
            float halfWidth = _camera.orthographicSize * _camera.aspect;
            float room = Mathf.Max(0, halfWidth - Mathf.Abs(_rays.position.x) - .08f);
            _rays.localScale = Vector3.one * Mathf.Min(1 + Mathf.Min(t, .48f), room / 1.8f);
        }
    }
}
