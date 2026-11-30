using UnityEngine;

namespace Aphae.Game
{
    /// <summary>Shorthand for assembling props from styled primitives.</summary>
    public static class Build
    {
        public static Transform Group(string name, Transform parent, Vector3 localPosition)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            return go.transform;
        }

        public static StyledRenderer Box(StyleManager styles, Transform parent, string name, Vector3 size, Vector3 at,
            Color color, SurfaceKind kind = SurfaceKind.Opaque, float glow = 1f, bool shadows = true, bool flat = false)
        {
            return Place(styles.AddPart(parent, name, Shape.Box(size), color, kind, glow, shadows, flat), at);
        }

        /// <summary>An upright cylinder, optionally tapering to a different top radius.</summary>
        public static StyledRenderer Cylinder(StyleManager styles, Transform parent, string name, float radius, float height,
            Vector3 at, Color color, float topRadius = -1f, SurfaceKind kind = SurfaceKind.Opaque, float glow = 1f,
            bool shadows = true)
        {
            var shape = Shape.Cylinder(radius, height, topRadius < 0f ? radius : topRadius);
            return Place(styles.AddPart(parent, name, shape, color, kind, glow, shadows), at);
        }

        public static StyledRenderer Sphere(StyleManager styles, Transform parent, string name, Vector3 radii, Vector3 at,
            Color color, SurfaceKind kind = SurfaceKind.Opaque, float glow = 1f, bool shadows = true)
        {
            return Place(styles.AddPart(parent, name, Shape.Sphere(radii.x, radii.y, radii.z), color, kind, glow, shadows), at);
        }

        public static StyledRenderer Capsule(StyleManager styles, Transform parent, string name, float radius, float height,
            Vector3 at, Color color, bool shadows = true)
        {
            return Place(styles.AddPart(parent, name, Shape.Capsule(radius, height), color, SurfaceKind.Opaque, 1f, shadows), at);
        }

        static StyledRenderer Place(StyledRenderer part, Vector3 at)
        {
            part.transform.localPosition = at;
            return part;
        }
    }
}
