using Aphae.Game;
using NUnit.Framework;
using UnityEngine;

namespace Aphae.Tests
{
    public class MeshLibraryTests
    {
        static readonly Shape[] Shapes =
        {
            Shape.Box(1.5f, 0.07f, 0.85f),
            Shape.Box(0.04f, 0.04f, 0.012f), // thinner than the bevel radius
            Shape.Cylinder(0.2f, 0.34f, 0.27f),
            Shape.Cylinder(0.015f, 0.3f),
            Shape.Sphere(0.34f, 0.3f, 0.34f),
            Shape.Capsule(0.12f, 0.5f),
        };

        static readonly MeshVariant[] Variants = { MeshVariant.Sharp, MeshVariant.SharpSmooth, MeshVariant.Bevelled, MeshVariant.Rounded };

        [Test]
        public void EveryShapeFillsItsExtentsInEveryVariant()
        {
            using var library = new MeshLibrary();
            foreach (var shape in Shapes)
            {
                foreach (var variant in Variants)
                {
                    Bounds bounds = library.Get(shape, variant).bounds;
                    Vector3 expected = shape.Extents;
                    string label = $"{shape.Kind} {shape.Size} {variant}";
                    Assert.Less(bounds.center.magnitude, 0.001f, label + " is centred");
                    Assert.LessOrEqual(bounds.size.x, expected.x + 0.001f, label);
                    Assert.LessOrEqual(bounds.size.z, expected.z + 0.001f, label);
                    Assert.AreEqual(expected.y, bounds.size.y, 0.001f, label + " height");
                    // Few-sided round shapes sit inside their circle, so allow for the flats.
                    Assert.GreaterOrEqual(bounds.size.x, expected.x * 0.9f, label);
                }
            }
        }

        [Test]
        public void NormalsAreUnitLengthAndFacesPointOutward()
        {
            using var library = new MeshLibrary();
            foreach (var shape in Shapes)
            {
                foreach (var variant in Variants)
                {
                    var mesh = library.Get(shape, variant);
                    var vertices = mesh.vertices;
                    var normals = mesh.normals;
                    var triangles = mesh.triangles;
                    string label = $"{shape.Kind} {shape.Size} {variant}";

                    Assert.Greater(triangles.Length, 0, label);
                    foreach (var normal in normals)
                        Assert.AreEqual(1f, normal.magnitude, 0.01f, label + " normal length");

                    for (int i = 0; i < triangles.Length; i += 3)
                    {
                        Vector3 a = vertices[triangles[i]], b = vertices[triangles[i + 1]], c = vertices[triangles[i + 2]];
                        Vector3 face = Vector3.Cross(b - a, c - a);
                        Assert.GreaterOrEqual(Vector3.Dot(face, (a + b + c) / 3f), 0f, label + " winding");
                        // A vertex normal never points into its own face.
                        Assert.Greater(Vector3.Dot(face, normals[triangles[i]]), 0f, label + " normal side");
                    }
                }
            }
        }

        [Test]
        public void VariantsDifferInDetailAndShading()
        {
            using var library = new MeshLibrary();
            var box = Shape.Box(1f, 1f, 1f);
            var sharp = library.Get(box, MeshVariant.Sharp);
            var bevelled = library.Get(box, MeshVariant.Bevelled);
            var rounded = library.Get(box, MeshVariant.Rounded);
            Assert.AreEqual(12, sharp.triangles.Length / 3);
            Assert.Greater(bevelled.triangles.Length, sharp.triangles.Length);
            Assert.Greater(rounded.triangles.Length, bevelled.triangles.Length);

            // Faceted: all three corners of a triangle share its face normal. Smooth: some do not.
            Assert.IsTrue(IsFaceted(sharp));
            Assert.IsTrue(IsFaceted(bevelled));
            Assert.IsFalse(IsFaceted(rounded));
        }

        [Test]
        public void RoundShapesAreOnlyFacetedInTheSharpVariant()
        {
            using var library = new MeshLibrary();
            var ball = Shape.Sphere(0.3f);
            Assert.IsTrue(IsFaceted(library.Get(ball, MeshVariant.Sharp)));
            Assert.IsFalse(IsFaceted(library.Get(ball, MeshVariant.SharpSmooth)));
            Assert.IsFalse(IsFaceted(library.Get(ball, MeshVariant.Bevelled)));
            // A smooth cylinder still keeps a hard rim between its side and its caps.
            var can = library.Get(Shape.Cylinder(0.2f, 0.4f), MeshVariant.SharpSmooth);
            bool sawCap = false, sawSide = false;
            foreach (var normal in can.normals)
            {
                if (Mathf.Abs(normal.y) > 0.99f) sawCap = true;
                if (Mathf.Abs(normal.y) < 0.01f) sawSide = true;
            }
            Assert.IsTrue(sawCap && sawSide);
        }

        [Test]
        public void MeshesAreCachedPerShapeAndVariant()
        {
            using var library = new MeshLibrary();
            var a = library.Get(Shape.Box(1f, 2f, 3f), MeshVariant.Sharp);
            Assert.AreSame(a, library.Get(Shape.Box(1f, 2f, 3f), MeshVariant.Sharp));
            Assert.AreNotSame(a, library.Get(Shape.Box(1f, 2f, 3f), MeshVariant.Rounded));
            Assert.AreNotSame(a, library.Get(Shape.Box(1f, 2f, 3.5f), MeshVariant.Sharp));
            Assert.AreEqual(3, library.Count);
        }

        static bool IsFaceted(Mesh mesh)
        {
            var normals = mesh.normals;
            var triangles = mesh.triangles;
            for (int i = 0; i < triangles.Length; i += 3)
            {
                if (Vector3.Angle(normals[triangles[i]], normals[triangles[i + 1]]) > 0.5f ||
                    Vector3.Angle(normals[triangles[i]], normals[triangles[i + 2]]) > 0.5f)
                    return false;
            }
            return true;
        }
    }
}
