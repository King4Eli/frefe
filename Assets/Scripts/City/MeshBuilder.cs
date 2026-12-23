using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Frefe.City
{
    // Accumulates geometry for one material, then bakes it into a single Mesh.
    public class MeshBuilder
    {
        readonly List<Vector3> verts = new();
        readonly List<Vector3> normals = new();
        readonly List<Vector2> uvs = new();
        readonly List<int> tris = new();

        public bool IsEmpty => verts.Count == 0;

        // A quad seen from the front: origin is bottom-left, right/up span it. Normal = up x right.
        public void Face(Vector3 origin, Vector3 right, Vector3 up, Vector2 uv0, Vector2 uv1)
        {
            var n = Vector3.Cross(up, right).normalized;
            int i = verts.Count;
            verts.Add(origin); verts.Add(origin + up); verts.Add(origin + up + right); verts.Add(origin + right);
            for (int k = 0; k < 4; k++) normals.Add(n);
            uvs.Add(new Vector2(uv0.x, uv0.y)); uvs.Add(new Vector2(uv0.x, uv1.y));
            uvs.Add(new Vector2(uv1.x, uv1.y)); uvs.Add(new Vector2(uv1.x, uv0.y));
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
        }

        public void Face(Matrix4x4 m, Vector3 origin, Vector3 right, Vector3 up, Vector2 uv0, Vector2 uv1)
        {
            Face(m.MultiplyPoint3x4(origin), m.MultiplyVector(right), m.MultiplyVector(up), uv0, uv1);
        }

        // Horizontal, upward-facing rectangle with world-planar UVs.
        public void Flat(float x0, float x1, float z0, float z1, float y, float tile)
        {
            Face(new Vector3(x0, y, z0), new Vector3(x1 - x0, 0, 0), new Vector3(0, 0, z1 - z0),
                new Vector2(x0, z0) / tile, new Vector2(x1, z1) / tile);
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc)
        {
            var n = Vector3.Cross(b - a, c - a).normalized;
            int i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c);
            normals.Add(n); normals.Add(n); normals.Add(n);
            uvs.Add(ua); uvs.Add(ub); uvs.Add(uc);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
        }

        // Box with per-face UVs scaled so one UV unit = `tile` metres.
        public void Box(Matrix4x4 m, Vector3 center, Vector3 size, float tile, bool bottom = false)
        {
            var min = center - size * 0.5f;
            var s = size;
            var x = new Vector3(s.x, 0, 0); var y = new Vector3(0, s.y, 0); var z = new Vector3(0, 0, s.z);
            var uvX = new Vector2(s.x, s.y) / tile; var uvZ = new Vector2(s.z, s.y) / tile;
            Face(m, min, x, y, Vector2.zero, uvX);                                         // -z
            Face(m, min + x + z, -x, y, Vector2.zero, uvX);                                // +z
            Face(m, min + x, z, y, Vector2.zero, uvZ);                                     // +x
            Face(m, min + z, -z, y, Vector2.zero, uvZ);                                    // -x
            Face(m, min + y, x, z, Vector2.zero, new Vector2(s.x, s.z) / tile);            // +y
            if (bottom) Face(m, min + z, x, -z, Vector2.zero, new Vector2(s.x, s.z) / tile); // -y
        }

        public void Box(Vector3 center, Vector3 size, float tile, bool bottom = false) =>
            Box(Matrix4x4.identity, center, size, tile, bottom);

        // Side walls of an axis-aligned box; v starts at `v0` metres so floors line up between sections.
        public void Walls(Vector3 min, Vector3 max, float tileU, float tileV, float v0)
        {
            var s = max - min;
            var x = new Vector3(s.x, 0, 0); var y = new Vector3(0, s.y, 0); var z = new Vector3(0, 0, s.z);
            float va = v0 / tileV, vb = (v0 + s.y) / tileV;
            Face(min, x, y, new Vector2(0, va), new Vector2(s.x / tileU, vb));
            Face(min + x + z, -x, y, new Vector2(0, va), new Vector2(s.x / tileU, vb));
            Face(min + x, z, y, new Vector2(0, va), new Vector2(s.z / tileU, vb));
            Face(min + z, -z, y, new Vector2(0, va), new Vector2(s.z / tileU, vb));
        }

        // Tapered cylinder along local +y with smooth side normals.
        public void Cylinder(Matrix4x4 m, float r0, float r1, float h, int seg, float tileV, bool cap = true)
        {
            int start = verts.Count;
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var slope = (r0 - r1) / h;
                var n = m.MultiplyVector(new Vector3(d.x, slope, d.z)).normalized;
                verts.Add(m.MultiplyPoint3x4(d * r0)); normals.Add(n); uvs.Add(new Vector2(i / (float)seg, 0));
                verts.Add(m.MultiplyPoint3x4(d * r1 + Vector3.up * h)); normals.Add(n); uvs.Add(new Vector2(i / (float)seg, h / tileV));
            }
            for (int i = 0; i < seg; i++)
            {
                int a = start + i * 2;
                // Angles increase counter-clockwise seen from above; this winding faces outward.
                tris.Add(a); tris.Add(a + 1); tris.Add(a + 3);
                tris.Add(a); tris.Add(a + 3); tris.Add(a + 2);
            }
            if (cap && r1 > 0.001f)
            {
                int c = verts.Count;
                var up = m.MultiplyVector(Vector3.up).normalized;
                verts.Add(m.MultiplyPoint3x4(Vector3.up * h)); normals.Add(up); uvs.Add(new Vector2(0.5f, 0.5f));
                for (int i = 0; i <= seg; i++)
                {
                    float a = i / (float)seg * Mathf.PI * 2f;
                    verts.Add(m.MultiplyPoint3x4(new Vector3(Mathf.Cos(a) * r1, h, Mathf.Sin(a) * r1)));
                    normals.Add(up); uvs.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.5f + Vector2.one * 0.5f);
                }
                for (int i = 0; i < seg; i++) { tris.Add(c); tris.Add(c + i + 2); tris.Add(c + i + 1); }
            }
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }
    }

    // Groups builders by material and spatial chunk so the city is a few hundred draw calls with working culling.
    public class ChunkedMeshes
    {
        readonly float chunkSize;
        readonly Dictionary<(int, int, Material), MeshBuilder> builders = new();

        public ChunkedMeshes(float chunkSize) { this.chunkSize = chunkSize; }

        public MeshBuilder Get(Material mat, Vector3 at)
        {
            var key = (Mathf.FloorToInt(at.x / chunkSize), Mathf.FloorToInt(at.z / chunkSize), mat);
            if (!builders.TryGetValue(key, out var b)) builders[key] = b = new MeshBuilder();
            return b;
        }

        public void Build(Transform parent, int layer, bool colliders, bool shadows = true)
        {
            foreach (var ((cx, cz, mat), b) in builders)
            {
                if (b.IsEmpty) continue;
                var go = new GameObject($"{mat.name}_{cx}_{cz}") { layer = layer };
                go.transform.SetParent(parent, false);
                var mesh = b.ToMesh(go.name);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                if (!shadows) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
                if (colliders) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            }
            builders.Clear();
        }
    }
}
