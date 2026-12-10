using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TownPrototype.EditorTools
{
    /// <summary>
    /// Stylized smooth-rounded &amp; crisp unit meshes for the cute Chibi storybook art style.
    /// Every mesh fits a 1x1x1 box centred on the origin, so a transform's scale is its size in metres.
    /// Curved shapes (Sphere, Dome, Cylinder, Cone, Torus) use silky smooth vertex normals so chibi heads,
    /// rosy cheeks, plush trees, hats, and flowers look soft and refined instead of jagged low-poly facets.
    /// </summary>
    public static class LowPolyMesh
    {
        public static Mesh Box() => Convex("LP_Box", BoxPoints(), BoxTriangles());

        /// <summary>Silky smooth UV sphere, diameter 1 (balanced tessellation for crisp silhouettes &amp; high FPS).</summary>
        public static Mesh Sphere(int subdivisions, string name)
        {
            int segs = subdivisions >= 2 ? 14 : 10;
            int rings = subdivisions >= 2 ? 9 : 6;
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var tris = new List<int>();

            for (int r = 0; r <= rings; r++)
            {
                float v = (float)r / rings;
                float phi = v * Mathf.PI;
                float y = Mathf.Cos(phi) * 0.5f;
                float ringR = Mathf.Sin(phi) * 0.5f;
                for (int s = 0; s <= segs; s++)
                {
                    float theta = (float)s / segs * Mathf.PI * 2f;
                    var p = new Vector3(Mathf.Cos(theta) * ringR, y, Mathf.Sin(theta) * ringR);
                    verts.Add(p);
                    norms.Add(p.normalized);
                }
            }

            int stride = segs + 1;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < segs; s++)
                {
                    int a = r * stride + s;
                    int b = a + 1;
                    int c = a + stride;
                    int d = c + 1;
                    if (r > 0) { tris.Add(a); tris.Add(b); tris.Add(c); }
                    if (r < rings - 1) { tris.Add(b); tris.Add(d); tris.Add(c); }
                }
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Smooth-sided upright cylinder with crisp flat caps, diameter 1, height 1.</summary>
        public static Mesh Cylinder(int sides, string name)
        {
            int sCount = Mathf.Max(10, sides);
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var tris = new List<int>();

            // Smooth side wall
            int sideStart = verts.Count;
            for (int i = 0; i <= sCount; i++)
            {
                float a = i * Mathf.PI * 2f / sCount;
                float cx = Mathf.Cos(a), cz = Mathf.Sin(a);
                var n = new Vector3(cx, 0f, cz);
                verts.Add(new Vector3(cx * 0.5f, -0.5f, cz * 0.5f)); norms.Add(n);
                verts.Add(new Vector3(cx * 0.5f, 0.5f, cz * 0.5f)); norms.Add(n);
            }
            for (int i = 0; i < sCount; i++)
            {
                int b0 = sideStart + i * 2;
                int t0 = b0 + 1;
                int b1 = b0 + 2;
                int t1 = b0 + 3;
                tris.AddRange(new[] { b0, t0, t1, b0, t1, b1 });
            }

            // Top cap
            int topCenter = verts.Count;
            verts.Add(new Vector3(0f, 0.5f, 0f)); norms.Add(Vector3.up);
            int topRing = verts.Count;
            for (int i = 0; i < sCount; i++)
            {
                float a = i * Mathf.PI * 2f / sCount;
                verts.Add(new Vector3(Mathf.Cos(a) * 0.5f, 0.5f, Mathf.Sin(a) * 0.5f));
                norms.Add(Vector3.up);
            }
            for (int i = 0; i < sCount; i++)
            {
                int j = (i + 1) % sCount;
                tris.AddRange(new[] { topCenter, topRing + j, topRing + i });
            }

            // Bottom cap
            int botCenter = verts.Count;
            verts.Add(new Vector3(0f, -0.5f, 0f)); norms.Add(Vector3.down);
            int botRing = verts.Count;
            for (int i = 0; i < sCount; i++)
            {
                float a = i * Mathf.PI * 2f / sCount;
                verts.Add(new Vector3(Mathf.Cos(a) * 0.5f, -0.5f, Mathf.Sin(a) * 0.5f));
                norms.Add(Vector3.down);
            }
            for (int i = 0; i < sCount; i++)
            {
                int j = (i + 1) % sCount;
                tris.AddRange(new[] { botCenter, botRing + i, botRing + j });
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Smooth-sided cone, base diameter 1 at y=-0.5, apex at y=+0.5.</summary>
        public static Mesh Cone(int sides, string name)
        {
            int sCount = Mathf.Max(10, sides);
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var tris = new List<int>();

            float slopeY = 0.5f;
            for (int i = 0; i < sCount; i++)
            {
                float a0 = i * Mathf.PI * 2f / sCount;
                float a1 = (i + 1) * Mathf.PI * 2f / sCount;
                float am = (a0 + a1) * 0.5f;
                var p0 = new Vector3(Mathf.Cos(a0) * 0.5f, -0.5f, Mathf.Sin(a0) * 0.5f);
                var p1 = new Vector3(Mathf.Cos(a1) * 0.5f, -0.5f, Mathf.Sin(a1) * 0.5f);
                var apex = new Vector3(0f, 0.5f, 0f);
                var n0 = new Vector3(Mathf.Cos(a0), slopeY, Mathf.Sin(a0)).normalized;
                var n1 = new Vector3(Mathf.Cos(a1), slopeY, Mathf.Sin(a1)).normalized;
                var nm = new Vector3(Mathf.Cos(am), slopeY, Mathf.Sin(am)).normalized;

                int idx = verts.Count;
                verts.Add(p0); norms.Add(n0);
                verts.Add(apex); norms.Add(nm);
                verts.Add(p1); norms.Add(n1);
                tris.AddRange(new[] { idx, idx + 1, idx + 2 });
            }

            // Bottom cap
            int center = verts.Count;
            verts.Add(new Vector3(0f, -0.5f, 0f)); norms.Add(Vector3.down);
            int ringStart = verts.Count;
            for (int i = 0; i < sCount; i++)
            {
                float a = i * Mathf.PI * 2f / sCount;
                verts.Add(new Vector3(Mathf.Cos(a) * 0.5f, -0.5f, Mathf.Sin(a) * 0.5f));
                norms.Add(Vector3.down);
            }
            for (int i = 0; i < sCount; i++)
            {
                int j = (i + 1) % sCount;
                tris.AddRange(new[] { center, ringStart + i, ringStart + j });
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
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

        /// <summary>Smooth flat ring in the XZ plane (outer diameter 1, height 0.1): glasses frames, hat-brim edges.</summary>
        public static Mesh Torus(int segments, int tubeSides, string name)
        {
            int segs = Mathf.Max(16, segments);
            int tube = Mathf.Max(7, tubeSides);
            const float major = 0.45f, minor = 0.05f;
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var tris = new List<int>();

            for (int i = 0; i <= segs; i++)
            {
                float a = i * Mathf.PI * 2f / segs;
                float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                var center = new Vector3(ca * major, 0f, sa * major);
                for (int j = 0; j <= tube; j++)
                {
                    float b = j * Mathf.PI * 2f / tube;
                    float r = major + Mathf.Cos(b) * minor;
                    var p = new Vector3(ca * r, Mathf.Sin(b) * minor, sa * r);
                    verts.Add(p);
                    norms.Add((p - center).normalized);
                }
            }

            int stride = tube + 1;
            for (int i = 0; i < segs; i++)
            {
                for (int j = 0; j < tube; j++)
                {
                    int a = i * stride + j;
                    int b = a + stride;
                    int c = b + 1;
                    int d = a + 1;
                    tris.AddRange(new[] { a, c, b, a, d, c });
                }
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Silky smooth dome (half ellipsoid): flat base at y=-0.5, top at y=+0.5, diameter 1. Hair caps, hat crowns, skirts.</summary>
        public static Mesh Dome(int segments, int rings, string name)
        {
            int segs = Mathf.Max(14, segments);
            int rCount = Mathf.Max(6, rings);
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var tris = new List<int>();

            for (int r = 0; r <= rCount; r++)
            {
                float lat = (float)r / rCount * (Mathf.PI * 0.5f);
                float y = -0.5f + Mathf.Sin(lat);
                float rad = Mathf.Cos(lat) * 0.5f;
                for (int i = 0; i <= segs; i++)
                {
                    float a = i * Mathf.PI * 2f / segs;
                    float ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                    verts.Add(new Vector3(ca * rad, y, sa * rad));
                    norms.Add(new Vector3(ca * Mathf.Cos(lat), Mathf.Sin(lat), sa * Mathf.Cos(lat)).normalized);
                }
            }
            int stride = segs + 1;
            for (int r = 0; r < rCount; r++)
            {
                for (int i = 0; i < segs; i++)
                {
                    int a = r * stride + i;
                    int b = a + 1;
                    int c = a + stride;
                    int d = c + 1;
                    tris.AddRange(new[] { a, c, b, b, c, d });
                }
            }

            // Flat base cap
            int botCenter = verts.Count;
            verts.Add(new Vector3(0f, -0.5f, 0f)); norms.Add(Vector3.down);
            int botRing = verts.Count;
            for (int i = 0; i < segs; i++)
            {
                float a = i * Mathf.PI * 2f / segs;
                verts.Add(new Vector3(Mathf.Cos(a) * 0.5f, -0.5f, Mathf.Sin(a) * 0.5f));
                norms.Add(Vector3.down);
            }
            for (int i = 0; i < segs; i++)
            {
                int j = (i + 1) % segs;
                tris.AddRange(new[] { botCenter, botRing + i, botRing + j });
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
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

        /// <summary>Builds a crisp flat-shaded mesh, flipping any triangle that faces the centre.</summary>
        static Mesh Convex(string name, List<Vector3> points, List<int> tris)
        {
            var builder = new FlatMeshBuilder();
            for (int i = 0; i < tris.Count; i += 3)
                builder.AddConvexTriangle(points[tris[i]], points[tris[i + 1]], points[tris[i + 2]], Vector3.zero);
            return builder.ToMesh(name);
        }
    }

    /// <summary>Accumulates triangles for architectural boxes and merged cobblestone meshes.</summary>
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

        /// <summary>Adds a gentle rounded stepping stone at a position, for merged cobblestone meshes.</summary>
        public void AddStone(Vector3 position, float radius, float height, float rotationDegrees, int sides = 6)
        {
            var ring = new Vector3[sides];
            var top = new Vector3[sides];
            float rot = rotationDegrees * Mathf.Deg2Rad;
            for (int i = 0; i < sides; i++)
            {
                float a = rot + i * Mathf.PI * 2f / sides;
                float r = radius * (i % 2 == 0 ? 1f : 0.94f);
                ring[i] = position + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                top[i] = position + new Vector3(Mathf.Cos(a) * r * 0.86f, height, Mathf.Sin(a) * r * 0.86f);
            }
            Vector3 center = position + new Vector3(0f, height * 0.5f, 0f);
            Vector3 topCenter = position + new Vector3(0f, height * 1.12f, 0f);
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
