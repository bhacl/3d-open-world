using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TownPrototype.EditorTools
{
    /// <summary>
    /// Flat-shaded low-poly unit meshes. Every mesh fits a 1x1x1 box centred on the origin, so a transform's
    /// scale is its size in metres. Triangles are oriented outward automatically (all shapes are convex).
    /// </summary>
    public static class LowPolyMesh
    {
        public static Mesh Box() => Convex("LP_Box", BoxPoints(), BoxTriangles());

        /// <summary>Icosphere, diameter 1.</summary>
        public static Mesh Sphere(int subdivisions, string name)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            float t = (1f + Mathf.Sqrt(5f)) / 2f;
            void V(float x, float y, float z) => verts.Add(new Vector3(x, y, z).normalized * 0.5f);
            V(-1, t, 0); V(1, t, 0); V(-1, -t, 0); V(1, -t, 0);
            V(0, -1, t); V(0, 1, t); V(0, -1, -t); V(0, 1, -t);
            V(t, 0, -1); V(t, 0, 1); V(-t, 0, -1); V(-t, 0, 1);
            int[] faces =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
                1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
                4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
            };
            tris.AddRange(faces);
            for (int s = 0; s < subdivisions; s++)
            {
                var next = new List<int>();
                var cache = new Dictionary<long, int>();
                int Mid(int a, int b)
                {
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (cache.TryGetValue(key, out int idx)) return idx;
                    verts.Add(((verts[a] + verts[b]) * 0.5f).normalized * 0.5f);
                    idx = verts.Count - 1;
                    cache[key] = idx;
                    return idx;
                }
                for (int i = 0; i < tris.Count; i += 3)
                {
                    int a = tris[i], b = tris[i + 1], c = tris[i + 2];
                    int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                    next.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                tris = next;
            }
            return Convex(name, verts, tris);
        }

        /// <summary>Upright n-sided cylinder, diameter 1, height 1.</summary>
        public static Mesh Cylinder(int sides, string name)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                verts.Add(new Vector3(Mathf.Cos(a) * 0.5f, -0.5f, Mathf.Sin(a) * 0.5f));
                verts.Add(new Vector3(Mathf.Cos(a) * 0.5f, 0.5f, Mathf.Sin(a) * 0.5f));
            }
            int bottomCenter = verts.Count; verts.Add(new Vector3(0f, -0.5f, 0f));
            int topCenter = verts.Count; verts.Add(new Vector3(0f, 0.5f, 0f));
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                int b0 = i * 2, t0 = i * 2 + 1, b1 = j * 2, t1 = j * 2 + 1;
                tris.AddRange(new[] { b0, t0, t1, b0, t1, b1 });
                tris.AddRange(new[] { topCenter, t1, t0 });
                tris.AddRange(new[] { bottomCenter, b0, b1 });
            }
            return Convex(name, verts, tris);
        }

        /// <summary>n-sided cone, base diameter 1 at y=-0.5, apex at y=+0.5.</summary>
        public static Mesh Cone(int sides, string name)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                verts.Add(new Vector3(Mathf.Cos(a) * 0.5f, -0.5f, Mathf.Sin(a) * 0.5f));
            }
            int apex = verts.Count; verts.Add(new Vector3(0f, 0.5f, 0f));
            int center = verts.Count; verts.Add(new Vector3(0f, -0.5f, 0f));
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                tris.AddRange(new[] { i, apex, j, center, i, j });
            }
            return Convex(name, verts, tris);
        }

        /// <summary>Triangular prism for gables: triangle in the YZ plane (base z=-0.5..0.5 at y=-0.5, apex y=+0.5), extruded along X.</summary>
        public static Mesh Prism()
        {
            var verts = new List<Vector3>
            {
                new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(-0.5f, -0.5f, 0.5f), new Vector3(-0.5f, 0.5f, 0f),
                new Vector3(0.5f, -0.5f, -0.5f), new Vector3(0.5f, -0.5f, 0.5f), new Vector3(0.5f, 0.5f, 0f),
            };
            var tris = new List<int>
            {
                0, 1, 2, 3, 4, 5,
                0, 3, 5, 0, 5, 2,
                1, 2, 5, 1, 5, 4,
                0, 1, 4, 0, 4, 3,
            };
            return Convex("LP_Prism", verts, tris);
        }

        /// <summary>Flat ring in the XZ plane (outer diameter 1, height 0.1): glasses frames, hat-brim edges.</summary>
        public static Mesh Torus(int segments, int tubeSides, string name)
        {
            const float major = 0.45f, minor = 0.05f;
            var builder = new FlatMeshBuilder();
            Vector3 P(int i, int j)
            {
                float a = i * Mathf.PI * 2f / segments;
                float b = j * Mathf.PI * 2f / tubeSides;
                float r = major + Mathf.Cos(b) * minor;
                return new Vector3(Mathf.Cos(a) * r, Mathf.Sin(b) * minor, Mathf.Sin(a) * r);
            }
            for (int i = 0; i < segments; i++)
            {
                float am = (i + 0.5f) * Mathf.PI * 2f / segments;
                var center = new Vector3(Mathf.Cos(am) * major, 0f, Mathf.Sin(am) * major);
                for (int j = 0; j < tubeSides; j++)
                {
                    var a = P(i, j); var b = P(i + 1, j); var c = P(i + 1, j + 1); var d = P(i, j + 1);
                    builder.AddConvexTriangle(a, b, c, center);
                    builder.AddConvexTriangle(a, c, d, center);
                }
            }
            return builder.ToMesh(name);
        }

        /// <summary>Dome (half ellipsoid): flat base at y=-0.5, top at y=+0.5, diameter 1. Hair caps, hat crowns.</summary>
        public static Mesh Dome(int segments, int rings, string name)
        {
            var points = new List<Vector3>();
            var tris = new List<int>();
            for (int r = 0; r <= rings; r++)
            {
                float lat = r * Mathf.PI * 0.5f / (rings + 1);
                for (int i = 0; i < segments; i++)
                {
                    float a = i * Mathf.PI * 2f / segments + (r % 2) * Mathf.PI / segments;
                    points.Add(new Vector3(Mathf.Cos(a) * Mathf.Cos(lat) * 0.5f, -0.5f + Mathf.Sin(lat), Mathf.Sin(a) * Mathf.Cos(lat) * 0.5f));
                }
            }
            int top = points.Count; points.Add(new Vector3(0f, 0.5f, 0f));
            int bottom = points.Count; points.Add(new Vector3(0f, -0.5f, 0f));
            for (int r = 0; r < rings; r++)
            {
                for (int i = 0; i < segments; i++)
                {
                    int j = (i + 1) % segments;
                    int a = r * segments + i, b = r * segments + j, c = (r + 1) * segments + i, d = (r + 1) * segments + j;
                    if (r % 2 == 0) tris.AddRange(new[] { a, b, c, b, d, c });
                    else tris.AddRange(new[] { a, b, d, a, d, c });
                }
            }
            for (int i = 0; i < segments; i++)
            {
                int j = (i + 1) % segments;
                tris.AddRange(new[] { rings * segments + i, rings * segments + j, top });
                tris.AddRange(new[] { i, j, bottom });
            }
            // The centre used to orient triangles must be inside the dome, not at the base.
            var builder = new FlatMeshBuilder();
            var inside = new Vector3(0f, -0.25f, 0f);
            for (int k = 0; k < tris.Count; k += 3)
                builder.AddConvexTriangle(points[tris[k]], points[tris[k + 1]], points[tris[k + 2]], inside);
            return builder.ToMesh(name);
        }

        static List<Vector3> BoxPoints() => new List<Vector3>
        {
            new Vector3(-0.5f, -0.5f, -0.5f), new Vector3(0.5f, -0.5f, -0.5f), new Vector3(0.5f, 0.5f, -0.5f), new Vector3(-0.5f, 0.5f, -0.5f),
            new Vector3(-0.5f, -0.5f, 0.5f), new Vector3(0.5f, -0.5f, 0.5f), new Vector3(0.5f, 0.5f, 0.5f), new Vector3(-0.5f, 0.5f, 0.5f),
        };

        static List<int> BoxTriangles() => new List<int>
        {
            0, 2, 1, 0, 3, 2, 4, 5, 6, 4, 6, 7,
            0, 1, 5, 0, 5, 4, 3, 7, 6, 3, 6, 2,
            0, 4, 7, 0, 7, 3, 1, 2, 6, 1, 6, 5,
        };

        /// <summary>Builds a flat-shaded mesh, flipping any triangle that faces the centre.</summary>
        static Mesh Convex(string name, List<Vector3> points, List<int> tris)
        {
            var builder = new FlatMeshBuilder();
            for (int i = 0; i < tris.Count; i += 3)
                builder.AddConvexTriangle(points[tris[i]], points[tris[i + 1]], points[tris[i + 2]], Vector3.zero);
            return builder.ToMesh(name);
        }
    }

    /// <summary>Accumulates flat-shaded triangles; used for unit meshes and for merged meshes such as cobblestones.</summary>
    public sealed class FlatMeshBuilder
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<Vector3> normals = new List<Vector3>();
        readonly List<int> indices = new List<int>();

        public int VertexCount => vertices.Count;

        public void AddConvexTriangle(Vector3 a, Vector3 b, Vector3 c, Vector3 center)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-12f) return;
            Vector3 centroid = (a + b + c) / 3f;
            if (Vector3.Dot(n, centroid - center) < 0f)
            {
                var tmp = b; b = c; c = tmp;
                n = -n;
            }
            n.Normalize();
            int start = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c);
            normals.Add(n); normals.Add(n); normals.Add(n);
            indices.Add(start); indices.Add(start + 1); indices.Add(start + 2);
        }

        /// <summary>Adds a hexagonal stone (top and sides) at a position, for merged cobblestone meshes.</summary>
        public void AddStone(Vector3 position, float radius, float height, float rotationDegrees, int sides = 6)
        {
            var ring = new Vector3[sides];
            var top = new Vector3[sides];
            float rot = rotationDegrees * Mathf.Deg2Rad;
            for (int i = 0; i < sides; i++)
            {
                float a = rot + i * Mathf.PI * 2f / sides;
                float r = radius * (i % 2 == 0 ? 1f : 0.9f);
                ring[i] = position + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                top[i] = position + new Vector3(Mathf.Cos(a) * r * 0.82f, height, Mathf.Sin(a) * r * 0.82f);
            }
            Vector3 center = position + new Vector3(0f, height * 0.5f, 0f);
            Vector3 topCenter = position + new Vector3(0f, height * 1.08f, 0f);
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                AddConvexTriangle(top[i], top[j], topCenter, center);
                AddConvexTriangle(ring[i], ring[j], top[j], center);
                AddConvexTriangle(ring[i], top[j], top[i], center);
            }
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
