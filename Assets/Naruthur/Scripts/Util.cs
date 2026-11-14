using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Naruthur
{
    /// <summary>Runtime material cache built from the render pipeline's default (URP Lit) material.</summary>
    public static class Mats
    {
        static Material baseMat;
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        public static void Clear() => cache.Clear();

        static Material Base
        {
            get
            {
                if (baseMat == null)
                {
                    var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    baseMat = tmp.GetComponent<Renderer>().sharedMaterial;
                    Object.DestroyImmediate(tmp);
                }
                return baseMat;
            }
        }

        public static Material Get(Color c, float smooth = 0.15f, float emission = 0f)
        {
            string key = ColorUtility.ToHtmlStringRGB(c) + "_" + smooth.ToString("0.00") + "_" + emission.ToString("0.0");
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            m = Create(c, smooth, emission);
            cache[key] = m;
            return m;
        }

        static Material Create(Color c, float smooth, float emission)
        {
            var m = new Material(Base);
            m.color = c;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
            if (emission > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * emission);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            m.enableInstancing = true;
            return m;
        }

        /// <summary>Material using a generated detail texture tinted by colour.</summary>
        public static Material Textured(Surf s, Color tint, float smooth = 0.1f)
        {
            string key = "S" + s + "_" + ColorUtility.ToHtmlStringRGB(tint) + "_" + smooth.ToString("0.00");
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            m = Create(tint, smooth, 0f);
            var tex = Tex.Get(s);
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            m.mainTexture = tex;
            cache[key] = m;
            return m;
        }

        public static Material Transparent(Color c, float emission = 0f, float smooth = 0.6f)
        {
            string key = "T" + ColorUtility.ToHtmlStringRGBA(c) + "_" + emission.ToString("0.0") + "_" + smooth.ToString("0.00");
            if (cache.TryGetValue(key, out var cached) && cached != null) return cached;
            var m = Create(c, smooth, emission);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetShaderPassEnabled("ShadowCaster", false);
            cache[key] = m;
            return m;
        }
    }

    /// <summary>Primitive and procedural-mesh helpers used to build everything in the world.</summary>
    public static class Shapes
    {
        static Mesh prism, cone;

        public static GameObject Make(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Color color,
            bool collider = true, Quaternion? rot = null, float smooth = 0.15f, float emission = 0f)
        {
            var go = GameObject.CreatePrimitive(type);
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localRotation = rot ?? Quaternion.identity;
            t.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = Mats.Get(color, smooth, emission);
            var col = go.GetComponent<Collider>();
            if (!collider)
            {
                Object.DestroyImmediate(col);
            }
            else if ((type == PrimitiveType.Cylinder && scale.y * 2f < Mathf.Max(scale.x, scale.z)) ||
                     (type == PrimitiveType.Sphere && !Uniform(scale)))
            {
                // Capsule/sphere colliders don't follow non-uniform scale, so swap to a convex hull.
                var mesh = go.GetComponent<MeshFilter>().sharedMesh;
                Object.DestroyImmediate(col);
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
                mc.convex = true;
            }
            return go;
        }

        static bool Uniform(Vector3 s) => Mathf.Abs(s.x - s.y) < 0.01f && Mathf.Abs(s.y - s.z) < 0.01f;

        public static GameObject Box(Transform p, Vector3 pos, Vector3 size, Color c, bool col = true, Quaternion? rot = null, float emission = 0f)
            => Make(PrimitiveType.Cube, p, pos, size, c, col, rot, 0.15f, emission);

        public static GameObject Ball(Transform p, Vector3 pos, Vector3 size, Color c, bool col = false, Quaternion? rot = null, float emission = 0f)
            => Make(PrimitiveType.Sphere, p, pos, size, c, col, rot, 0.2f, emission);

        public static GameObject Cyl(Transform p, Vector3 pos, Vector3 size, Color c, bool col = true, Quaternion? rot = null, float emission = 0f)
            => Make(PrimitiveType.Cylinder, p, pos, size, c, col, rot, 0.15f, emission);

        public static GameObject MeshObj(Mesh mesh, Transform parent, Vector3 pos, Vector3 scale, Color color, bool collider = false, Quaternion? rot = null)
        {
            var go = new GameObject(mesh.name);
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localRotation = rot ?? Quaternion.identity;
            t.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = Mats.Get(color);
            if (collider)
            {
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mesh;
                mc.convex = true;
            }
            return go;
        }

        /// <summary>Places a procedural mesh with the given material. Box-like meshes get a BoxCollider, others a convex hull.</summary>
        public static GameObject Solid(Mesh mesh, Transform parent, Vector3 pos, Material mat, bool collider = true,
            Quaternion? rot = null, Vector3? scale = null, bool boxCollider = false)
        {
            var go = new GameObject(mesh.name);
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localRotation = rot ?? Quaternion.identity;
            t.localScale = scale ?? Vector3.one;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (collider)
            {
                if (boxCollider) go.AddComponent<BoxCollider>();
                else
                {
                    var mc = go.AddComponent<MeshCollider>();
                    mc.sharedMesh = mesh;
                    mc.convex = true;
                }
            }
            return go;
        }

        /// <summary>Textured box with world-scaled UVs (texture repeats every <paramref name="uv"/> metres).</summary>
        public static GameObject SBox(Transform p, Vector3 pos, Vector3 size, Surf s, Color tint, bool col = true, Quaternion? rot = null, float uv = 2f)
            => Solid(MeshGen.Box(size, uv), p, pos, Mats.Textured(s, tint), col, rot, null, true);

        public static GameObject SCyl(Transform p, Vector3 basePos, float r, float h, Surf s, Color tint, bool col = true, float topScale = 1f, float uv = 2f)
            => Solid(MeshGen.Cylinder(r, h, topScale, 20, uv), p, basePos, Mats.Textured(s, tint), col);

        public static GameObject SDome(Transform p, Vector3 basePos, float r, float hScale, Surf s, Color tint, bool col = true)
            => Solid(MeshGen.Dome(r, hScale), p, basePos, Mats.Textured(s, tint, 0.15f), col);

        public static GameObject SCone(Transform p, Vector3 basePos, float r, float h, Surf s, Color tint, bool col = false)
            => Solid(MeshGen.Cone(r, h), p, basePos, Mats.Textured(s, tint), col);

        public static GameObject SRoof(Transform p, Vector3 basePos, float across, float along, float h, Color tint, float yaw = 0f, bool col = true)
            => Solid(MeshGen.Prism(new Vector3(across, h, along), 2f), p, basePos, Mats.Textured(Surf.Roof, tint, 0.25f), col, Quaternion.Euler(0, yaw, 0));

        public static GameObject SBlob(Transform p, Vector3 pos, Vector3 scale, int variant, float lump, Surf s, Color tint, bool col = false, Quaternion? rot = null)
            => Solid(MeshGen.Blob(variant, lump), p, pos, Mats.Textured(s, tint), col, rot, scale);

        public static void NoShadow(GameObject go)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        /// <summary>Gable roof: base 1x1 at y=0, ridge along local Z at y=1.</summary>
        public static Mesh Prism
        {
            get
            {
                if (prism != null) return prism;
                var v = new List<Vector3>(); var t = new List<int>();
                Vector3 c = new Vector3(0, 0.33f, 0);
                Vector3 a = new Vector3(-.5f, 0, -.5f), b = new Vector3(.5f, 0, -.5f), cc = new Vector3(.5f, 0, .5f), d = new Vector3(-.5f, 0, .5f);
                Vector3 e = new Vector3(0, 1, -.5f), f = new Vector3(0, 1, .5f);
                Tri(v, t, a, b, e, c);
                Tri(v, t, d, cc, f, c);
                Quad(v, t, a, e, f, d, c);
                Quad(v, t, b, cc, f, e, c);
                Quad(v, t, a, b, cc, d, c);
                prism = Finish("Prism", v, t);
                return prism;
            }
        }

        /// <summary>Cone: base radius 0.5 at y=0, apex at y=1.</summary>
        public static Mesh Cone
        {
            get
            {
                if (cone != null) return cone;
                var v = new List<Vector3>(); var t = new List<int>();
                Vector3 c = new Vector3(0, 0.3f, 0);
                const int seg = 12;
                Vector3 apex = Vector3.up;
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                    Vector3 p0 = new Vector3(Mathf.Cos(a0) * .5f, 0, Mathf.Sin(a0) * .5f);
                    Vector3 p1 = new Vector3(Mathf.Cos(a1) * .5f, 0, Mathf.Sin(a1) * .5f);
                    Tri(v, t, p0, p1, apex, c);
                    Tri(v, t, Vector3.zero, p0, p1, c);
                }
                cone = Finish("Cone", v, t);
                return cone;
            }
        }

        static void Tri(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 center)
        {
            // Wind so the face normal points away from the shape's center.
            var n = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(n, (a + b + c) / 3f - center) < 0f) { var tmp = b; b = c; c = tmp; }
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            t.Add(i); t.Add(i + 1); t.Add(i + 2);
        }

        static void Quad(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 center)
        {
            Tri(v, t, a, b, c, center);
            Tri(v, t, a, c, d, center);
        }

        static Mesh Finish(string name, List<Vector3> v, List<int> t)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }

    public static class Noise
    {
        public static float Fbm(float x, float z, int octaves, float freq, float seed = 0f)
        {
            float a = 1f, sum = 0f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += a * Mathf.PerlinNoise(x * freq + seed + i * 17.3f, z * freq + seed + i * 9.1f);
                norm += a;
                a *= 0.5f;
                freq *= 2f;
            }
            return sum / norm;
        }

        /// <summary>GLSL-style smoothstep (Mathf.SmoothStep is an interpolator, not this).</summary>
        public static float SS(float e0, float e1, float x)
        {
            float t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }
    }

    public static class Ext
    {
        public static Vector3 Flat(this Vector3 v) { v.y = 0f; return v; }
    }
}
