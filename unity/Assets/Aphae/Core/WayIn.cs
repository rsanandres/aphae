using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// How someone gets from the floor to a place that is not on it, and back:
    /// the ladder and the water to a swim ring, or up onto the edge of a pool.
    /// It starts where they stand to use the thing and ends where they use it.
    /// The floor's own paths never cross one.
    /// </summary>
    public sealed class WayIn
    {
        readonly Vector2[] _points;
        readonly float[] _heights;
        readonly float[] _at;

        /// <summary>What it goes through. Only one person at a time is on the move on ways that go through the same thing. Empty: nobody has to wait.</summary>
        public string Through { get; }
        /// <summary>World pixels from one end to the other.</summary>
        public float Length => _at[_at.Length - 1];
        public Vector2 Floor => _points[0];

        /// <param name="points">On the floor plan, the first one where they stand to begin.</param>
        /// <param name="heights">How high above the floor each point is, in world units.</param>
        public WayIn(IReadOnlyList<Vector2> points, IReadOnlyList<float> heights, string through)
        {
            _points = new Vector2[points.Count];
            _heights = new float[points.Count];
            _at = new float[points.Count];
            for (int i = 0; i < points.Count; i++)
            {
                _points[i] = points[i];
                _heights[i] = heights[i];
                _at[i] = i == 0 ? 0f : _at[i - 1] + Vector2.Distance(points[i - 1], points[i]);
            }
            Through = through ?? "";
        }

        public Vector2 PointAt(float along)
        {
            int i = Leg(along, out float t);
            return _points[i] + (_points[i + 1] - _points[i]) * t;
        }

        public float HeightAt(float along)
        {
            int i = Leg(along, out float t);
            return Mathf.Lerp(_heights[i], _heights[i + 1], t);
        }

        /// <summary>Over the highest point and down the other side, as in the water. Never on a way that ends at the top.</summary>
        public bool OverTheTop(float along)
        {
            int top = 0;
            for (int i = 1; i < _heights.Length; i++)
                if (_heights[i] >= _heights[top])
                    top = i;
            return along > _at[top];
        }

        int Leg(float along, out float t)
        {
            int i = 0;
            while (i < _at.Length - 2 && along > _at[i + 1])
                i++;
            float span = _at[i + 1] - _at[i];
            t = span > 1e-4f ? Mathf.Clamp01((along - _at[i]) / span) : 1f;
            return i;
        }
    }
}
