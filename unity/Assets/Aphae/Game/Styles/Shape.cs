using System;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>How a look wants its primitives cut.</summary>
    public enum MeshVariant
    {
        Sharp,       // hard boxes; round shapes low-poly and faceted
        SharpSmooth, // hard boxes; round shapes smooth (clean under an outline)
        Bevelled,    // chamfered boxes; round shapes smooth
        Rounded,     // rounded boxes, everything smooth, most segments
    }

    public enum ShapeKind
    {
        Box,
        Cylinder,
        Sphere,
        Capsule,
    }

    /// <summary>
    /// A primitive described by its real dimensions, so each look can cut
    /// its own mesh for it (bevels and rounding are not stretched by scale).
    /// All shapes are centred on their origin.
    /// </summary>
    [Serializable]
    public struct Shape : IEquatable<Shape>
    {
        public ShapeKind Kind;
        /// <summary>Box: full size. Cylinder: (bottom radius, height, top radius). Sphere: radii. Capsule: (radius, height, unused).</summary>
        public Vector3 Size;

        public static Shape Box(float x, float y, float z) => new Shape { Kind = ShapeKind.Box, Size = new Vector3(x, y, z) };
        public static Shape Box(Vector3 size) => new Shape { Kind = ShapeKind.Box, Size = size };

        public static Shape Cylinder(float radius, float height) => Cylinder(radius, height, radius);

        /// <summary>A cylinder that tapers from the bottom radius to the top radius.</summary>
        public static Shape Cylinder(float bottomRadius, float height, float topRadius) =>
            new Shape { Kind = ShapeKind.Cylinder, Size = new Vector3(bottomRadius, height, topRadius) };

        public static Shape Sphere(float radius) => new Shape { Kind = ShapeKind.Sphere, Size = Vector3.one * radius };

        /// <summary>An ellipsoid with its own radius on each axis.</summary>
        public static Shape Sphere(float rx, float ry, float rz) => new Shape { Kind = ShapeKind.Sphere, Size = new Vector3(rx, ry, rz) };

        /// <summary>An upright capsule; height includes both caps.</summary>
        public static Shape Capsule(float radius, float height) =>
            new Shape { Kind = ShapeKind.Capsule, Size = new Vector3(radius, Mathf.Max(height, radius * 2f), 0f) };

        /// <summary>The box this shape fits in.</summary>
        public Vector3 Extents
        {
            get
            {
                switch (Kind)
                {
                    case ShapeKind.Box: return Size;
                    case ShapeKind.Cylinder:
                        float r = Mathf.Max(Size.x, Size.z) * 2f;
                        return new Vector3(r, Size.y, r);
                    case ShapeKind.Sphere: return Size * 2f;
                    default: return new Vector3(Size.x * 2f, Size.y, Size.x * 2f);
                }
            }
        }

        public bool Equals(Shape other) => Kind == other.Kind && Size == other.Size;
        public override bool Equals(object obj) => obj is Shape other && Equals(other);
        public override int GetHashCode() => ((int)Kind * 397) ^ Size.GetHashCode();
    }
}
