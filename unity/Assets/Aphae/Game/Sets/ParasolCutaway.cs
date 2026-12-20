using UnityEngine;
using UnityEngine.Rendering;

namespace Aphae.Game
{
    /// <summary>Keep the shade but cut away the parasol while it covers a person or name.</summary>
    [DefaultExecutionOrder(100)] // after the camera and name tags
    public sealed class ParasolCutaway : MonoBehaviour
    {
        Camera _camera;
        WorldLabels _labels;
        Renderer[] _parts;
        Bounds _bounds;
        bool _cut;

        public void Init(Camera camera, WorldLabels labels)
        {
            _camera = camera;
            _labels = labels;
            _parts = GetComponentsInChildren<Renderer>();
            _bounds = new Bounds(transform.position, Vector3.zero);
            foreach (var part in _parts)
                _bounds.Encapsulate(part.bounds);
        }

        void LateUpdate()
        {
            if (_labels == null || !_labels.isActiveAndEnabled)
                return;
            Vector2 low = Vector2.positiveInfinity, high = Vector2.negativeInfinity;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3((i & 1) == 0 ? _bounds.min.x : _bounds.max.x,
                    (i & 2) == 0 ? _bounds.min.y : _bounds.max.y, (i & 4) == 0 ? _bounds.min.z : _bounds.max.z);
                Vector3 screen = _camera.WorldToScreenPoint(corner);
                if (screen.z <= 0f)
                    continue;
                low = Vector2.Min(low, screen);
                high = Vector2.Max(high, screen);
            }
            // Leave a little extra room before returning, so a bobbing head cannot make it flicker.
            float pad = _cut ? 10f : 2f;
            bool cut = low.x <= high.x && _labels.CastOverlaps(Rect.MinMaxRect(low.x - pad, low.y - pad, high.x + pad, high.y + pad));
            if (cut == _cut)
                return;
            _cut = cut;
            foreach (var part in _parts)
                part.shadowCastingMode = cut ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        }
    }
}
