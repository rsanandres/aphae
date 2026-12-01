using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Game
{
    /// <summary>
    /// Builds and caches the primitive meshes, one per shape and variant.
    /// Every mesh is convex and centred on its origin. An instance owns its
    /// meshes and destroys them on Dispose (no statics: domain reload is off).
    /// </summary>
    public sealed class MeshLibrary : IDisposable
    {
        readonly Dictionary<(Shape, MeshVariant), Mesh> _cache = new Dictionary<(Shape, MeshVariant), Mesh>();

        public int Count => _cache.Count;

        public Mesh Get(Shape shape, MeshVariant variant)
        {
            var key = (shape, variant);
            if (_cache.TryGetValue(key, out var mesh) && mesh != null)
                return mesh;
            mesh = Build(shape, variant);
            _cache[key] = mesh;
            return mesh;
        }

        public void Dispose()
        {
            foreach (var mesh in _cache.Values)
            {
                if (mesh == null)
                    continue;
                if (Application.isPlaying)
                    UnityEngine.Object.Destroy(mesh);
                else
                    UnityEngine.Object.DestroyImmediate(mesh);
            }
            _cache.Clear();
        }

        // --- Building ---

        static Mesh Build(Shape shape, MeshVariant variant)
        {
            var triangles = new List<Vector3>();
            // Round shapes are smooth-shaded in every variant but Sharp: flat facets on a
            // curve read as low-poly, and under the outline pass each facet would be inked.
            bool box = shape.Kind == ShapeKind.Box;
            float smoothAngle = box ? (variant == MeshVariant.Rounded ? 62f : 0f)
                : (variant == MeshVariant.Sharp ? 0f : 62f);

            switch (shape.Kind)
            {
                case ShapeKind.Box:
                {
                    float least = Mathf.Min(shape.Size.x, Mathf.Min(shape.Size.y, shape.Size.z));
                    float radius = variant == MeshVariant.Bevelled ? Mathf.Min(0.04f, least * 0.22f)
                        : variant == MeshVariant.Rounded ? Mathf.Min(0.11f, least * 0.42f) : 0f;
                    int segments = variant == MeshVariant.Bevelled ? 1 : variant == MeshVariant.Rounded ? 3 : 0;
                    AddRoundedBox(triangles, shape.Size, radius, segments);
                    break;
                }
                case ShapeKind.Cylinder:
                    AddLathe(triangles, CylinderProfile(shape.Size.x, shape.Size.y, shape.Size.z, variant), Sides(variant));
                    break;
                case ShapeKind.Sphere:
                    AddLathe(triangles, CapsuleProfile(1f, 2f, variant), Sides(variant));
                    for (int i = 0; i < triangles.Count; i++)
                        triangles[i] = Vector3.Scale(triangles[i], shape.Size);
                    break;
                default:
                    AddLathe(triangles, CapsuleProfile(shape.Size.x, shape.Size.y, variant), Sides(variant));
                    break;
            }

            OrientOutward(triangles);
            return ToMesh(triangles, smoothAngle, $"{shape.Kind} {shape.Size} {variant}");
        }

        static int Sides(MeshVariant variant)
        {
            switch (variant)
            {
                case MeshVariant.Sharp: return 8;
                case MeshVariant.SharpSmooth: return 12;
                case MeshVariant.Bevelled: return 16;
                default: return 20;
            }
        }

        /// <summary>
        /// A box whose edges and corners are rounded with the given radius:
        /// each face is a grid on the cube surface pushed onto the rounded
        /// shape. Zero segments gives a plain box.
        /// </summary>
        static void AddRoundedBox(List<Vector3> triangles, Vector3 size, float radius, int segments)
        {
            Vector3 half = size * 0.5f;
            if (segments <= 0)
                radius = 0f;
            Vector3 inner = new Vector3(Mathf.Max(half.x - radius, 0f), Mathf.Max(half.y - radius, 0f), Mathf.Max(half.z - radius, 0f));

            // (normal axis, u axis, v axis) for the six faces, with u x v = normal.
            int[,] faces = { { 0, 1, 2 }, { 0, 2, 1 }, { 1, 2, 0 }, { 1, 0, 2 }, { 2, 0, 1 }, { 2, 1, 0 } };
            float[] signs = { 1f, -1f, 1f, -1f, 1f, -1f };

            for (int f = 0; f < 6; f++)
            {
                int n = faces[f, 0], u = faces[f, 1], v = faces[f, 2];
                float[] us = Samples(half[u], radius, segments);
                float[] vs = Samples(half[v], radius, segments);
                for (int i = 0; i < us.Length - 1; i++)
                {
                    for (int j = 0; j < vs.Length - 1; j++)
                    {
                        Vector3 a = Project(n, u, v, signs[f] * half[n], us[i], vs[j], inner, radius);
                        Vector3 b = Project(n, u, v, signs[f] * half[n], us[i + 1], vs[j], inner, radius);
                        Vector3 c = Project(n, u, v, signs[f] * half[n], us[i + 1], vs[j + 1], inner, radius);
                        Vector3 d = Project(n, u, v, signs[f] * half[n], us[i], vs[j + 1], inner, radius);
                        AddTriangle(triangles, a, b, c);
                        AddTriangle(triangles, a, c, d);
                    }
                }
            }
        }

        static float[] Samples(float half, float radius, int segments)
        {
            if (segments <= 0 || radius <= 0f)
                return new[] { -half, half };
            var list = new List<float>();
            for (int i = 0; i <= segments; i++)
                list.Add(-half + radius * i / segments);
            for (int i = 0; i <= segments; i++)
                list.Add(half - radius + radius * i / segments);
            return list.ToArray();
        }

        static Vector3 Project(int n, int u, int v, float nValue, float uValue, float vValue, Vector3 inner, float radius)
        {
            Vector3 p = Vector3.zero;
            p[n] = nValue;
            p[u] = uValue;
            p[v] = vValue;
            if (radius <= 0f)
                return p;
            Vector3 core = new Vector3(Mathf.Clamp(p.x, -inner.x, inner.x), Mathf.Clamp(p.y, -inner.y, inner.y), Mathf.Clamp(p.z, -inner.z, inner.z));
            Vector3 offset = p - core;
            return offset.sqrMagnitude < 1e-10f ? p : core + Unit(offset) * radius;
        }

        /// <summary>Profile of (radius, height) points from bottom to top.</summary>
        static List<Vector2> CylinderProfile(float bottom, float height, float top, MeshVariant variant)
        {
            float h = height * 0.5f;
            var profile = new List<Vector2>();
            if (variant == MeshVariant.Sharp || variant == MeshVariant.SharpSmooth)
            {
                profile.Add(new Vector2(bottom, -h));
                profile.Add(new Vector2(top, h));
                return profile;
            }

            float least = Mathf.Min(Mathf.Min(bottom, top), h);
            float rim = variant == MeshVariant.Bevelled ? Mathf.Min(0.03f, least * 0.3f) : Mathf.Min(0.08f, least * 0.6f);
            int steps = variant == MeshVariant.Bevelled ? 1 : 3;
            for (int i = 0; i <= steps; i++) // bottom rim, from the cap edge out to the side
            {
                float a = Mathf.PI * 0.5f * i / steps;
                profile.Add(new Vector2(bottom - rim + rim * Mathf.Sin(a), -h + rim - rim * Mathf.Cos(a)));
            }
            for (int i = 0; i <= steps; i++) // top rim, from the side in to the cap edge
            {
                float a = Mathf.PI * 0.5f * i / steps;
                profile.Add(new Vector2(top - rim + rim * Mathf.Cos(a), h - rim + rim * Mathf.Sin(a)));
            }
            return profile;
        }

        static List<Vector2> CapsuleProfile(float radius, float height, MeshVariant variant)
        {
            int steps = variant == MeshVariant.Sharp ? 2 : variant == MeshVariant.SharpSmooth ? 3
                : variant == MeshVariant.Bevelled ? 4 : 6;
            float straight = Mathf.Max(height * 0.5f - radius, 0f);
            var profile = new List<Vector2>();
            for (int i = 0; i <= steps; i++) // bottom cap, pole to equator
            {
                float a = Mathf.PI * 0.5f * i / steps;
                profile.Add(new Vector2(radius * Mathf.Sin(a), -straight - radius * Mathf.Cos(a)));
            }
            for (int i = 0; i <= steps; i++) // top cap, equator to pole
            {
                float a = Mathf.PI * 0.5f * i / steps;
                profile.Add(new Vector2(radius * Mathf.Cos(a), straight + radius * Mathf.Sin(a)));
            }
            return profile;
        }

        /// <summary>Spin a profile around the Y axis and cap any open end.</summary>
        static void AddLathe(List<Vector3> triangles, List<Vector2> profile, int sides)
        {
            Vector3 At(Vector2 p, int side)
            {
                float a = Mathf.PI * 2f * side / sides;
                return new Vector3(p.x * Mathf.Cos(a), p.y, p.x * Mathf.Sin(a));
            }

            for (int k = 0; k < profile.Count - 1; k++)
            {
                for (int s = 0; s < sides; s++)
                {
                    Vector3 a = At(profile[k], s), b = At(profile[k], s + 1);
                    Vector3 c = At(profile[k + 1], s + 1), d = At(profile[k + 1], s);
                    AddTriangle(triangles, a, b, c);
                    AddTriangle(triangles, a, c, d);
                }
            }

            foreach (var end in new[] { profile[0], profile[profile.Count - 1] })
            {
                if (end.x <= 1e-5f)
                    continue;
                Vector3 centre = new Vector3(0f, end.y, 0f);
                for (int s = 0; s < sides; s++)
                    AddTriangle(triangles, centre, At(end, s), At(end, s + 1));
            }
        }

        /// <summary>
        /// Normalize without Unity's small-vector cutoff: Vector3.normalized
        /// returns zero below 1e-5, which thin parts' face normals fall under.
        /// </summary>
        static Vector3 Unit(Vector3 v)
        {
            float magnitude = v.magnitude;
            return magnitude > 1e-20f ? v / magnitude : Vector3.zero;
        }

        static void AddTriangle(List<Vector3> triangles, Vector3 a, Vector3 b, Vector3 c)
        {
            if (Vector3.Cross(b - a, c - a).magnitude < 1e-9f)
                return; // degenerate (a pole, or a collapsed bevel)
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }

        /// <summary>Wind every triangle so it faces away from the centre (shapes are convex).</summary>
        static void OrientOutward(List<Vector3> triangles)
        {
            for (int i = 0; i < triangles.Count; i += 3)
            {
                Vector3 a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), (a + b + c) / 3f) < 0f)
                {
                    triangles[i + 1] = c;
                    triangles[i + 2] = b;
                }
            }
        }

        /// <summary>
        /// Vertices are not shared between triangles; a corner's normal is
        /// the average of the faces meeting there that lie within the smooth
        /// angle of its own face (zero gives flat shading).
        /// </summary>
        static Mesh ToMesh(List<Vector3> triangles, float smoothAngle, string name)
        {
            int count = triangles.Count;
            var faceNormals = new Vector3[count / 3];
            var faceAreas = new float[count / 3];
            for (int t = 0; t < faceNormals.Length; t++)
            {
                Vector3 cross = Vector3.Cross(triangles[t * 3 + 1] - triangles[t * 3], triangles[t * 3 + 2] - triangles[t * 3]);
                faceAreas[t] = cross.magnitude;
                faceNormals[t] = Unit(cross);
            }

            var normals = new Vector3[count];
            if (smoothAngle <= 0f)
            {
                for (int i = 0; i < count; i++)
                    normals[i] = faceNormals[i / 3];
            }
            else
            {
                var byPosition = new Dictionary<Vector3Int, List<int>>();
                for (int i = 0; i < count; i++)
                {
                    var key = Vector3Int.RoundToInt(triangles[i] * 10000f);
                    if (!byPosition.TryGetValue(key, out var faces))
                        byPosition[key] = faces = new List<int>();
                    faces.Add(i / 3);
                }

                float limit = Mathf.Cos(smoothAngle * Mathf.Deg2Rad);
                for (int i = 0; i < count; i++)
                {
                    Vector3 own = faceNormals[i / 3];
                    Vector3 sum = Vector3.zero;
                    foreach (int face in byPosition[Vector3Int.RoundToInt(triangles[i] * 10000f)])
                    {
                        if (Vector3.Dot(own, faceNormals[face]) >= limit)
                            sum += faceNormals[face] * (faceAreas[face] / faceAreas[i / 3]);
                    }
                    Vector3 unit = Unit(sum);
                    normals[i] = unit == Vector3.zero ? own : unit;
                }
            }

            var indices = new int[count];
            for (int i = 0; i < count; i++)
                indices[i] = i;

            var mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            mesh.SetVertices(triangles);
            mesh.SetNormals(normals);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
