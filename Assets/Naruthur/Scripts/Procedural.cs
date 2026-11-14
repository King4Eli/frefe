using System.Collections.Generic;
using UnityEngine;

namespace Naruthur
{
    /// <summary>Surface types with generated, seamlessly tiling textures.</summary>
    public enum Surf { Plaster, Wood, Stone, Rock, Roof, Bark, Leaves, Metal, Cloth }

    /// <summary>Procedural, tileable textures (no imported assets needed).</summary>
    public static class Tex
    {
        const int N = 256;
        static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

        public static void Clear() => cache.Clear();

        // ---------------- tileable value noise

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 1442695041;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }

        static float VNoise(float x, float y, int px, int py, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int xa = ((x0 % px) + px) % px, xb = ((x0 + 1) % px + px) % px;
            int ya = ((y0 % py) + py) % py, yb = ((y0 + 1) % py + py) % py;
            float a = Hash(xa, ya, seed), b = Hash(xb, ya, seed), c = Hash(xa, yb, seed), d = Hash(xb, yb, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        /// <summary>Tileable fBm over u,v in [0,1) with separate base frequencies per axis.</summary>
        public static float Fbm(float u, float v, int fu, int fv, int oct, int seed)
        {
            float sum = 0f, amp = 1f, norm = 0f;
            for (int i = 0; i < oct; i++)
            {
                sum += VNoise(u * fu, v * fv, fu, fv, seed + i * 31) * amp;
                norm += amp;
                amp *= 0.5f;
                fu *= 2; fv *= 2;
            }
            return sum / norm;
        }

        static float Frac(float x) => x - Mathf.Floor(x);

        static Texture2D Make(string key, System.Func<float, float, Color> f, int size = N)
        {
            if (cache.TryGetValue(key, out var t) && t != null) return t;
            t = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = key, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = f(x / (float)size, y / (float)size);
            t.SetPixels(px);
            t.Apply(true);
            cache[key] = t;
            return t;
        }

        static Color G(float v) => new Color(v, v, v, 1f);

        // Textures are greyscale-ish detail maps multiplied by the material tint.

        public static Texture2D Get(Surf s)
        {
            switch (s)
            {
                case Surf.Plaster: return Make("plaster", (u, v) =>
                {
                    float n = Fbm(u, v, 6, 6, 5, 11);
                    float speck = Hash((int)(u * N), (int)(v * N), 3) * 0.06f;
                    float stain = Fbm(u, v, 2, 3, 3, 12);
                    return G(0.82f + n * 0.18f + speck - Mathf.Max(0f, 0.5f - stain) * 0.15f);
                });
                case Surf.Wood: return Make("wood", (u, v) =>
                {
                    float plank = Mathf.Floor(v * 8f), lv = Frac(v * 8f);
                    float off = Hash((int)plank, 0, 5);
                    float joint = Frac(u * 2f + off);
                    float grain = Mathf.Sin((u * 60f + Fbm(u, v, 4, 16, 3, 7) * 8f) * 2f) * 0.5f + 0.5f;
                    float tone = 0.7f + Hash((int)plank, 1, 9) * 0.25f;
                    float c = tone * (0.85f + grain * 0.15f);
                    if (lv < 0.06f || joint < 0.008f) c *= 0.45f;
                    return G(c);
                });
                case Surf.Stone: return Make("stone", (u, v) =>
                {
                    float row = Mathf.Floor(v * 8f), lv = Frac(v * 8f);
                    float bu = u * 4f + (row % 2f) * 0.5f;
                    float lu = Frac(bu), bi = Mathf.Floor(bu);
                    float n = Fbm(u, v, 16, 16, 3, 21);
                    if (lv < 0.08f || lu < 0.04f) return G(0.85f + n * 0.1f);
                    float tone = 0.6f + Hash((int)bi, (int)row, 4) * 0.25f;
                    return G(tone * (0.85f + n * 0.25f));
                });
                case Surf.Rock: return Make("rock", (u, v) =>
                {
                    float n = Fbm(u, v, 4, 4, 6, 31);
                    float crack = Mathf.Abs(Fbm(u, v, 3, 5, 4, 33) - 0.5f);
                    float c = 0.62f + (n - 0.5f) * 0.6f;
                    if (crack < 0.02f) c *= 0.6f;
                    return G(c);
                });
                case Surf.Roof: return Make("roof", (u, v) =>
                {
                    float row = Mathf.Floor(v * 8f), lv = Frac(v * 8f);
                    float tu = Frac(u * 8f + (row % 2f) * 0.5f);
                    float n = Fbm(u, v, 16, 16, 3, 41);
                    float c = Mathf.Lerp(0.55f, 1.05f, lv) * (0.9f + n * 0.15f);
                    float edge = Mathf.Min(tu, 1f - tu);
                    if (edge < 0.05f) c *= 0.55f;
                    return G(c);
                });
                case Surf.Bark: return Make("bark", (u, v) =>
                {
                    float n = Fbm(u, v, 24, 3, 4, 51);
                    float c = 0.55f + n * 0.5f;
                    if (n < 0.35f) c *= 0.6f;
                    return G(c);
                });
                case Surf.Leaves: return Make("leaves", (u, v) =>
                {
                    float n = Fbm(u, v, 12, 12, 4, 61);
                    float spot = Fbm(u, v, 32, 32, 2, 62);
                    float c = 0.6f + n * 0.5f + (spot > 0.7f ? 0.2f : 0f);
                    return new Color(c * 0.95f, c, c * 0.85f, 1f);
                });
                case Surf.Metal: return Make("metal", (u, v) =>
                {
                    float n = Fbm(u, v, 2, 24, 3, 71);
                    float band = Frac(v * 4f) < 0.04f ? 0.7f : 1f;
                    return G((0.8f + n * 0.2f) * band);
                });
                default: return Make("cloth", (u, v) =>
                {
                    float w = (Mathf.Sin(u * N * 0.8f) * Mathf.Sin(v * N * 0.8f)) * 0.04f;
                    float n = Fbm(u, v, 8, 8, 3, 81);
                    return G(0.9f + w + n * 0.1f);
                }, 128);
            }
        }

        /// <summary>Full-colour terrain layer texture.</summary>
        public static Texture2D Terrain(string kind)
        {
            switch (kind)
            {
                case "grass": return Make("t_grass", (u, v) =>
                {
                    float n = Fbm(u, v, 8, 8, 5, 101);
                    float blade = Hash((int)(u * N), (int)(v * N), 102);
                    float k = (n - 0.5f) * 0.25f + (blade - 0.5f) * 0.12f;
                    return new Color(0.34f + k, 0.54f + k * 1.2f, 0.2f + k * 0.5f, 1f);
                });
                case "forest": return Make("t_forest", (u, v) =>
                {
                    float n = Fbm(u, v, 8, 8, 5, 111);
                    float leaf = Fbm(u, v, 32, 32, 2, 112);
                    float k = (n - 0.5f) * 0.2f;
                    if (leaf > 0.68f) return new Color(0.4f + k, 0.3f + k, 0.15f, 1f);
                    return new Color(0.2f + k, 0.38f + k, 0.14f + k * 0.5f, 1f);
                });
                case "dirt": return Make("t_dirt", (u, v) =>
                {
                    float n = Fbm(u, v, 8, 8, 5, 121);
                    float pebble = Fbm(u, v, 48, 48, 1, 122);
                    float k = (n - 0.5f) * 0.25f + (pebble > 0.75f ? 0.12f : 0f);
                    return new Color(0.56f + k, 0.44f + k, 0.31f + k * 0.8f, 1f);
                });
                case "sand": return Make("t_sand", (u, v) =>
                {
                    float n = Fbm(u, v, 6, 6, 4, 131);
                    float rip = Mathf.Sin((v * 12f + n * 2f) * Mathf.PI * 2f) * 0.03f;
                    float k = (n - 0.5f) * 0.1f + rip + (Hash((int)(u * N), (int)(v * N), 132) - 0.5f) * 0.05f;
                    return new Color(0.86f + k, 0.76f + k, 0.52f + k, 1f);
                });
                default: return Make("t_rock", (u, v) =>
                {
                    float n = Fbm(u, v, 4, 4, 6, 141);
                    float strata = Mathf.Sin((v * 10f + n * 3f) * Mathf.PI * 2f) * 0.04f;
                    float k = (n - 0.5f) * 0.35f + strata;
                    return new Color(0.47f + k, 0.45f + k, 0.42f + k, 1f);
                });
            }
        }

        /// <summary>Grass tuft billboard with alpha for terrain details.</summary>
        public static Texture2D GrassBlades()
        {
            if (cache.TryGetValue("blades", out var t) && t != null) return t;
            const int S = 128;
            t = new Texture2D(S, S, TextureFormat.RGBA32, true) { name = "blades", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[S * S];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(0.3f, 0.5f, 0.2f, 0f);
            var r = new System.Random(5);
            for (int b = 0; b < 18; b++)
            {
                float x0 = 16 + (float)r.NextDouble() * (S - 32);
                float lean = ((float)r.NextDouble() - 0.5f) * 40f;
                float h = S * (0.5f + (float)r.NextDouble() * 0.48f);
                float w = 3f + (float)r.NextDouble() * 3f;
                for (int y = 0; y < h; y++)
                {
                    float k = y / h;
                    float cx = x0 + lean * k * k;
                    float hw = w * (1f - k);
                    for (int x = Mathf.FloorToInt(cx - hw); x <= Mathf.CeilToInt(cx + hw); x++)
                    {
                        if (x < 0 || x >= S) continue;
                        float shade = 0.55f + k * 0.45f;
                        px[y * S + x] = new Color(0.3f * shade, 0.62f * shade, 0.2f * shade, 1f);
                    }
                }
            }
            t.SetPixels(px);
            t.Apply(true);
            cache["blades"] = t;
            return t;
        }
    }

    /// <summary>Procedural meshes with real-world-scaled UVs so textures never stretch.</summary>
    public static class MeshGen
    {
        static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

        public static void Clear() => cache.Clear();

        static string K(string kind, params float[] v)
        {
            var sb = new System.Text.StringBuilder(kind);
            foreach (var f in v) sb.Append('_').Append(f.ToString("0.0#"));
            return sb.ToString();
        }

        static float Q(float v) => Mathf.Round(v * 20f) / 20f;

        static void Tri(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 center)
        {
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

        /// <summary>Flat-shaded mesh from unshared triangles with per-face planar UVs in metres / uvScale.</summary>
        static Mesh Planar(string name, List<Vector3> v, List<int> t, float uvScale)
        {
            var uv = new Vector2[v.Count];
            for (int i = 0; i + 2 < t.Count; i += 3)
            {
                Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a).normalized;
                Vector3 tu = Mathf.Abs(n.y) > 0.95f ? Vector3.right : Vector3.Cross(Vector3.up, n).normalized;
                Vector3 tv = Vector3.Cross(n, tu);
                for (int k = 0; k < 3; k++)
                {
                    var p = v[t[i + k]];
                    uv[t[i + k]] = new Vector2(Vector3.Dot(p, tu), Vector3.Dot(p, tv)) / uvScale;
                }
            }
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.uv = uv;
            m.RecalculateNormals();
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        public static Mesh Box(Vector3 size, float uvScale = 2f)
        {
            size = new Vector3(Q(size.x), Q(size.y), Q(size.z));
            string key = K("box", size.x, size.y, size.z, uvScale);
            if (cache.TryGetValue(key, out var m)) return m;
            var v = new List<Vector3>(); var t = new List<int>();
            Vector3 h = size / 2f;
            Vector3[] c =
            {
                new Vector3(-h.x, -h.y, -h.z), new Vector3(h.x, -h.y, -h.z), new Vector3(h.x, h.y, -h.z), new Vector3(-h.x, h.y, -h.z),
                new Vector3(-h.x, -h.y, h.z), new Vector3(h.x, -h.y, h.z), new Vector3(h.x, h.y, h.z), new Vector3(-h.x, h.y, h.z),
            };
            Quad(v, t, c[0], c[1], c[2], c[3], Vector3.zero);
            Quad(v, t, c[5], c[4], c[7], c[6], Vector3.zero);
            Quad(v, t, c[4], c[0], c[3], c[7], Vector3.zero);
            Quad(v, t, c[1], c[5], c[6], c[2], Vector3.zero);
            Quad(v, t, c[3], c[2], c[6], c[7], Vector3.zero);
            Quad(v, t, c[4], c[5], c[1], c[0], Vector3.zero);
            m = Planar(key, v, t, uvScale);
            cache[key] = m;
            return m;
        }

        /// <summary>Gable roof prism: base centred at y=0, ridge along Z at y=size.y.</summary>
        public static Mesh Prism(Vector3 size, float uvScale = 2f)
        {
            size = new Vector3(Q(size.x), Q(size.y), Q(size.z));
            string key = K("prism", size.x, size.y, size.z, uvScale);
            if (cache.TryGetValue(key, out var m)) return m;
            var v = new List<Vector3>(); var t = new List<int>();
            float x = size.x / 2f, z = size.z / 2f, y = size.y;
            Vector3 cen = new Vector3(0, y * 0.33f, 0);
            Vector3 a = new Vector3(-x, 0, -z), b = new Vector3(x, 0, -z), c = new Vector3(x, 0, z), d = new Vector3(-x, 0, z);
            Vector3 e = new Vector3(0, y, -z), f = new Vector3(0, y, z);
            Tri(v, t, a, b, e, cen);
            Tri(v, t, d, c, f, cen);
            Quad(v, t, a, e, f, d, cen);
            Quad(v, t, b, c, f, e, cen);
            Quad(v, t, a, b, c, d, cen);
            m = Planar(key, v, t, uvScale);
            cache[key] = m;
            return m;
        }

        /// <summary>Smooth cylinder (optionally tapered) with base at y=0.</summary>
        public static Mesh Cylinder(float r, float h, float topScale = 1f, int seg = 20, float uvScale = 2f)
        {
            r = Q(r); h = Q(h);
            string key = K("cyl", r, h, topScale, seg, uvScale);
            if (cache.TryGetValue(key, out var m)) return m;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            float circ = Mathf.PI * 2f * r;
            for (int i = 0; i <= seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v.Add(dir * r); v.Add(dir * r * topScale + Vector3.up * h);
                var nn = (dir + Vector3.up * (r - r * topScale) / Mathf.Max(0.01f, h)).normalized;
                n.Add(nn); n.Add(nn);
                float u = i / (float)seg * circ / uvScale;
                uv.Add(new Vector2(u, 0)); uv.Add(new Vector2(u, h / uvScale));
            }
            for (int i = 0; i < seg; i++)
            {
                int b0 = i * 2, b1 = i * 2 + 1, c0 = i * 2 + 2, c1 = i * 2 + 3;
                t.Add(b0); t.Add(b1); t.Add(c0);
                t.Add(c0); t.Add(b1); t.Add(c1);
            }
            foreach (var top in new[] { false, true })
            {
                int center = v.Count;
                float y = top ? h : 0f, rr = top ? r * topScale : r;
                v.Add(new Vector3(0, y, 0)); n.Add(top ? Vector3.up : Vector3.down); uv.Add(Vector2.zero);
                for (int i = 0; i <= seg; i++)
                {
                    float a = i / (float)seg * Mathf.PI * 2f;
                    var p = new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr);
                    v.Add(p); n.Add(top ? Vector3.up : Vector3.down); uv.Add(new Vector2(p.x, p.z) / uvScale);
                }
                for (int i = 0; i < seg; i++)
                {
                    if (top) { t.Add(center); t.Add(center + i + 2); t.Add(center + i + 1); }
                    else { t.Add(center); t.Add(center + i + 1); t.Add(center + i + 2); }
                }
            }
            m = new Mesh { name = key };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            FixWinding(m);
            m.RecalculateTangents();
            m.RecalculateBounds();
            cache[key] = m;
            return m;
        }

        /// <summary>Hemisphere dome with base at y=0.</summary>
        public static Mesh Dome(float r, float heightScale = 1f, int seg = 20, float uvScale = 2f)
        {
            r = Q(r);
            string key = K("dome", r, heightScale, seg, uvScale);
            if (cache.TryGetValue(key, out var m)) return m;
            int rings = seg / 2;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int j = 0; j <= rings; j++)
            {
                float lat = j / (float)rings * Mathf.PI * 0.5f;
                for (int i = 0; i <= seg; i++)
                {
                    float lon = i / (float)seg * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Cos(lon) * Mathf.Cos(lat), Mathf.Sin(lat), Mathf.Sin(lon) * Mathf.Cos(lat));
                    v.Add(new Vector3(dir.x * r, dir.y * r * heightScale, dir.z * r));
                    n.Add(new Vector3(dir.x, dir.y / Mathf.Max(0.1f, heightScale), dir.z).normalized);
                    uv.Add(new Vector2(lon * r, lat * r) / uvScale);
                }
            }
            int row = seg + 1;
            for (int j = 0; j < rings; j++)
                for (int i = 0; i < seg; i++)
                {
                    int a = j * row + i, b = a + 1, c = a + row, d = c + 1;
                    t.Add(a); t.Add(c); t.Add(b);
                    t.Add(b); t.Add(c); t.Add(d);
                }
            m = new Mesh { name = key };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            FixWinding(m);
            m.RecalculateTangents();
            m.RecalculateBounds();
            cache[key] = m;
            return m;
        }

        /// <summary>Faceted cone, base radius r at y=0, apex at y=h.</summary>
        public static Mesh Cone(float r, float h, int seg = 12, float uvScale = 2f)
        {
            r = Q(r); h = Q(h);
            string key = K("cone", r, h, seg, uvScale);
            if (cache.TryGetValue(key, out var m)) return m;
            var v = new List<Vector3>(); var t = new List<int>();
            Vector3 cen = new Vector3(0, h * 0.3f, 0), apex = Vector3.up * h;
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                var p0 = new Vector3(Mathf.Cos(a0) * r, 0, Mathf.Sin(a0) * r);
                var p1 = new Vector3(Mathf.Cos(a1) * r, 0, Mathf.Sin(a1) * r);
                Tri(v, t, p0, p1, apex, cen);
                Tri(v, t, Vector3.zero, p0, p1, cen);
            }
            m = Planar(key, v, t, uvScale);
            cache[key] = m;
            return m;
        }

        /// <summary>Lumpy low-poly sphere (radius ~1) for foliage and boulders.</summary>
        public static Mesh Blob(int variant, float lumpiness)
        {
            string key = K("blob", variant, lumpiness);
            if (cache.TryGetValue(key, out var m)) return m;
            float p = (1f + Mathf.Sqrt(5f)) / 2f;
            var verts = new List<Vector3>
            {
                new Vector3(-1, p, 0), new Vector3(1, p, 0), new Vector3(-1, -p, 0), new Vector3(1, -p, 0),
                new Vector3(0, -1, p), new Vector3(0, 1, p), new Vector3(0, -1, -p), new Vector3(0, 1, -p),
                new Vector3(p, 0, -1), new Vector3(p, 0, 1), new Vector3(-p, 0, -1), new Vector3(-p, 0, 1),
            };
            int[] f =
            {
                0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
                3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1,
            };
            var faces = new List<int>(f);
            var mid = new Dictionary<long, int>();
            for (int s = 0; s < 2; s++)
            {
                var nf = new List<int>();
                for (int i = 0; i < faces.Count; i += 3)
                {
                    int a = faces[i], b = faces[i + 1], c = faces[i + 2];
                    int ab = Mid(verts, mid, a, b), bc = Mid(verts, mid, b, c), ca = Mid(verts, mid, c, a);
                    nf.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
                }
                faces = nf;
                mid.Clear();
            }
            float seed = variant * 13.7f;
            for (int i = 0; i < verts.Count; i++)
            {
                var d = verts[i].normalized;
                float nz = Mathf.PerlinNoise(d.x * 1.7f + seed, d.y * 1.7f + d.z * 0.9f + seed * 0.5f);
                verts[i] = d * (1f + (nz - 0.5f) * 2f * lumpiness);
            }
            var v = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i < faces.Count; i += 3)
                Tri(v, t, verts[faces[i]], verts[faces[i + 1]], verts[faces[i + 2]], Vector3.zero);
            m = Planar(key, v, t, 1.5f);
            cache[key] = m;
            return m;
        }

        static int Mid(List<Vector3> verts, Dictionary<long, int> mid, int a, int b)
        {
            long k = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
            if (mid.TryGetValue(k, out int i)) return i;
            verts.Add(((verts[a] + verts[b]) * 0.5f).normalized * verts[a].magnitude);
            mid[k] = verts.Count - 1;
            return verts.Count - 1;
        }

        /// <summary>Ensures triangles face along their supplied normals.</summary>
        static void FixWinding(Mesh m)
        {
            var v = m.vertices; var n = m.normals; var t = m.triangles;
            for (int i = 0; i + 2 < t.Length; i += 3)
            {
                Vector3 fn = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                if (Vector3.Dot(fn, n[t[i]] + n[t[i + 1]] + n[t[i + 2]]) < 0f) { int tmp = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = tmp; }
            }
            m.triangles = t;
        }
    }
}
