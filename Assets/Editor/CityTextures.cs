using System;
using UnityEngine;

// Procedural, seamlessly tiling textures for the city. Each returns albedo, plus an optional
// metallic(R)/smoothness(A) mask in URP Lit's layout.
public static class CityTextures
{
    static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            int h = x * 374761393 + y * 668265263 + seed * 982451653;
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0xffffff) / (float)0xffffff;
        }
    }

    // Tileable value noise with `period` cells across the texture.
    static float Noise(float u, float v, int period, int seed)
    {
        float x = u * period, y = v * period;
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
        int Wrap(int i) => ((i % period) + period) % period;
        float a = Hash(Wrap(x0), Wrap(y0), seed), b = Hash(Wrap(x0 + 1), Wrap(y0), seed);
        float c = Hash(Wrap(x0), Wrap(y0 + 1), seed), d = Hash(Wrap(x0 + 1), Wrap(y0 + 1), seed);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }

    public static float Fbm(float u, float v, int period, int octaves, int seed)
    {
        float sum = 0, amp = 0.5f, norm = 0;
        for (int o = 0; o < octaves; o++)
        {
            sum += Noise(u, v, period << o, seed + o * 17) * amp;
            norm += amp; amp *= 0.5f;
        }
        return sum / norm;
    }

    public static Color32[] Fill(int w, int h, Func<float, float, Color> f)
    {
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
            px[y * w + x] = f((x + 0.5f) / w, (y + 0.5f) / h);
        return px;
    }

    static Color Mask(float metallic, float smooth) => new(metallic, 0, 0, smooth);

    // ------------------------------------------------------------ ground

    public static Color Asphalt(float u, float v)
    {
        float n = Fbm(u, v, 16, 5, 1);
        float speck = Hash((int)(u * 512), (int)(v * 512), 9) > 0.985f ? 0.08f : 0f;
        float g = 0.21f + (n - 0.5f) * 0.07f + speck;
        return new Color(g, g, g * 1.03f);
    }

    public static Color Sidewalk(float u, float v)
    {
        float n = Fbm(u, v, 8, 4, 2);
        float seam = (u < 0.012f || u > 0.988f || v < 0.012f || v > 0.988f) ? 0.7f : 1f;
        float g = (0.6f + (n - 0.5f) * 0.08f) * seam;
        return new Color(g, g * 0.98f, g * 0.95f);
    }

    public static Color Concrete(float u, float v)
    {
        float g = 0.58f + (Fbm(u, v, 8, 4, 3) - 0.5f) * 0.12f;
        return new Color(g, g * 0.98f, g * 0.94f);
    }

    public static Color Grass(float u, float v)
    {
        float n = Fbm(u, v, 8, 5, 4), m = Fbm(u, v, 32, 2, 5);
        return Color.Lerp(new Color(0.2f, 0.28f, 0.11f), new Color(0.36f, 0.43f, 0.2f), n * 0.7f + m * 0.3f);
    }

    public static Color HillGrass(float u, float v)
    {
        float n = Fbm(u, v, 2, 6, 6), m = Fbm(u, v, 8, 4, 7);
        var dry = Color.Lerp(new Color(0.47f, 0.43f, 0.29f), new Color(0.56f, 0.5f, 0.35f), m);
        var scrub = new Color(0.26f, 0.3f, 0.16f);
        return Color.Lerp(dry, scrub, Mathf.SmoothStep(0, 1, (n - 0.4f) * 2f) * 0.6f);
    }

    public static Color Rock(float u, float v)
    {
        float n = Fbm(u, v, 6, 6, 8);
        float strata = Mathf.Sin((v + n * 0.15f) * Mathf.PI * 12f) * 0.05f;
        float g = 0.4f + (n - 0.5f) * 0.3f + strata;
        return new Color(g * 1.05f, g * 0.95f, g * 0.85f);
    }

    public static Color Sand(float u, float v)
    {
        float n = Fbm(u, v, 16, 4, 9), r = Fbm(u, v, 4, 2, 10);
        return Color.Lerp(new Color(0.78f, 0.7f, 0.52f), new Color(0.9f, 0.83f, 0.66f), n * 0.6f + r * 0.4f);
    }

    public static Color Roof(float u, float v)
    {
        float n = Fbm(u, v, 32, 3, 11);
        float speck = Hash((int)(u * 256), (int)(v * 256), 12) * 0.08f;
        float g = 0.28f + (n - 0.5f) * 0.1f + speck;
        return new Color(g, g, g * 1.02f);
    }

    public static Color TreeLeaf(float u, float v)
    {
        float n = Fbm(u, v, 8, 4, 13);
        return Color.Lerp(new Color(0.12f, 0.26f, 0.08f), new Color(0.3f, 0.48f, 0.15f), n);
    }

    public static Color PalmTrunk(float u, float v)
    {
        float ring = Mathf.Abs(Mathf.Sin(v * Mathf.PI * 8f));
        float n = Fbm(u, v, 8, 3, 14);
        var c = Color.Lerp(new Color(0.33f, 0.25f, 0.17f), new Color(0.52f, 0.42f, 0.3f), ring * 0.6f + n * 0.4f);
        return c;
    }

    // u across the frond, v along it (stem at u = 0.5).
    public static Color PalmFrond(float u, float v)
    {
        float x = Mathf.Abs(u - 0.5f) * 2f;
        float width = Mathf.Pow(Mathf.Sin(Mathf.Clamp01(v) * Mathf.PI), 0.5f);
        // leaflets: diagonal slits
        float slit = Mathf.Repeat(v * 18f + x * 2.5f, 1f);
        bool leaf = x < width && (slit < 0.78f || x < 0.08f);
        var green = Color.Lerp(new Color(0.18f, 0.36f, 0.1f), new Color(0.36f, 0.52f, 0.16f), Fbm(u, v, 8, 3, 15));
        if (x < 0.06f) green = new Color(0.45f, 0.45f, 0.2f);
        green.a = leaf ? 1f : 0f;
        return green;
    }

    public static Color Dirt(float u, float v)
    {
        float n = Fbm(u, v, 8, 5, 21), pebble = Hash((int)(u * 256), (int)(v * 256), 22);
        var c = Color.Lerp(new Color(0.42f, 0.33f, 0.23f), new Color(0.6f, 0.5f, 0.37f), n);
        if (pebble > 0.97f) c = Color.Lerp(c, new Color(0.7f, 0.67f, 0.6f), 0.7f);
        return c;
    }

    // Crop rows running along v, alternating green and soil.
    public static Color Farmland(float u, float v)
    {
        float n = Fbm(u, v, 8, 4, 23);
        float row = Mathf.Repeat(u * 10f + (n - 0.5f) * 0.3f, 1f);
        var crop = Color.Lerp(new Color(0.3f, 0.45f, 0.14f), new Color(0.55f, 0.6f, 0.2f), Fbm(u, v, 4, 3, 24));
        var soil = Color.Lerp(new Color(0.36f, 0.27f, 0.18f), new Color(0.48f, 0.38f, 0.26f), n);
        return row < 0.58f ? crop : soil;
    }

    public static Color PineNeedles(float u, float v)
    {
        float n = Fbm(u, v, 16, 4, 25);
        return Color.Lerp(new Color(0.07f, 0.17f, 0.09f), new Color(0.16f, 0.3f, 0.14f), n);
    }

    // A clump of tapering blades; alpha cut out, darker at the base.
    public static Color GrassBlade(float u, float v)
    {
        float a = 0;
        for (int i = 0; i < 9; i++)
        {
            float x = 0.08f + i * 0.105f + (Hash(i, 0, 26) - 0.5f) * 0.05f;
            float tall = 0.6f + Hash(i, 1, 26) * 0.4f;
            float lean = (Hash(i, 2, 26) - 0.5f) * 0.25f;
            float w = 0.045f * (1f - v / tall);
            if (v < tall && Mathf.Abs(u - x - lean * v * v) < w) a = 1;
        }
        var c = Color.Lerp(new Color(0.12f, 0.24f, 0.06f), new Color(0.45f, 0.6f, 0.22f), v);
        c.a = a;
        return c;
    }

    public static Color CloudNoise(float u, float v)
    {
        float n = Fbm(u, v, 4, 6, 27);
        n = Mathf.Clamp01((n - 0.25f) * 1.6f);
        return new Color(n, n, n, 1);
    }

    public static Color WaterHeight(float u, float v)
    {
        const float TAU = Mathf.PI * 2;
        float h = Mathf.Sin((u * 3 + v * 2) * TAU) * 0.3f + Mathf.Sin((u * -5 + v * 4) * TAU) * 0.2f
                + Mathf.Sin((u * 7 - v * 9) * TAU) * 0.1f + (Fbm(u, v, 16, 3, 16) - 0.5f) * 0.6f;
        return new Color(h, h, h);
    }

    // Converts a height function into a tangent-space normal map.
    public static Color32[] NormalMap(int size, Func<float, float, Color> height, float strength)
    {
        var h = new float[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
            h[y * size + x] = height((x + 0.5f) / size, (y + 0.5f) / size).r;
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float l = h[y * size + (x + size - 1) % size], r = h[y * size + (x + 1) % size];
            float d = h[((y + size - 1) % size) * size + x], u = h[((y + 1) % size) * size + x];
            var n = new Vector3((l - r) * strength, (d - u) * strength, 1f).normalized;
            px[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
        }
        return px;
    }

    // ------------------------------------------------------------ facades

    public struct FacadeStyle
    {
        public Color wall, glassTop, glassBottom, frame;
        public Rect window;           // in cell 0..1 space
        public int frameWidth;        // px
        public float glassMetal, glassSmooth, wallMetal, wallSmooth, wallNoise;
        public bool brick, blinds, mullion;
    }

    public static readonly FacadeStyle[] Styles =
    {
        // 0 blue glass curtain wall
        new() { wall = new Color(0.25f, 0.3f, 0.33f), glassTop = new Color(0.5f, 0.68f, 0.78f), glassBottom = new Color(0.16f, 0.28f, 0.38f),
                frame = new Color(0.22f, 0.26f, 0.3f), window = new Rect(0.03f, 0.1f, 0.94f, 0.88f), frameWidth = 1,
                glassMetal = 0.6f, glassSmooth = 0.95f, wallMetal = 0.8f, wallSmooth = 0.6f, wallNoise = 0.02f, mullion = true },
        // 1 dark bronze glass
        new() { wall = new Color(0.3f, 0.26f, 0.2f), glassTop = new Color(0.4f, 0.4f, 0.42f), glassBottom = new Color(0.14f, 0.15f, 0.17f),
                frame = new Color(0.45f, 0.36f, 0.24f), window = new Rect(0.05f, 0.12f, 0.9f, 0.84f), frameWidth = 2,
                glassMetal = 0.7f, glassSmooth = 0.96f, wallMetal = 0.6f, wallSmooth = 0.5f, wallNoise = 0.02f },
        // 2 white modern with ribbon windows
        new() { wall = new Color(0.86f, 0.86f, 0.84f), glassTop = new Color(0.42f, 0.55f, 0.62f), glassBottom = new Color(0.14f, 0.2f, 0.26f),
                frame = new Color(0.3f, 0.32f, 0.34f), window = new Rect(0f, 0.36f, 1f, 0.5f), frameWidth = 2,
                glassMetal = 0.4f, glassSmooth = 0.92f, wallMetal = 0f, wallSmooth = 0.35f, wallNoise = 0.03f, mullion = true },
        // 3 beige concrete
        new() { wall = new Color(0.74f, 0.69f, 0.6f), glassTop = new Color(0.36f, 0.42f, 0.46f), glassBottom = new Color(0.1f, 0.13f, 0.16f),
                frame = new Color(0.5f, 0.48f, 0.45f), window = new Rect(0.24f, 0.28f, 0.52f, 0.52f), frameWidth = 3,
                glassMetal = 0.2f, glassSmooth = 0.88f, wallMetal = 0f, wallSmooth = 0.15f, wallNoise = 0.08f, blinds = true },
        // 4 brick
        new() { wall = new Color(0.55f, 0.27f, 0.2f), glassTop = new Color(0.3f, 0.34f, 0.38f), glassBottom = new Color(0.08f, 0.1f, 0.12f),
                frame = new Color(0.9f, 0.88f, 0.84f), window = new Rect(0.28f, 0.24f, 0.44f, 0.56f), frameWidth = 4,
                glassMetal = 0.1f, glassSmooth = 0.85f, wallMetal = 0f, wallSmooth = 0.1f, wallNoise = 0.1f, brick = true, blinds = true },
        // 5 peach stucco
        new() { wall = new Color(0.93f, 0.76f, 0.62f), glassTop = new Color(0.34f, 0.42f, 0.48f), glassBottom = new Color(0.12f, 0.15f, 0.18f),
                frame = new Color(0.96f, 0.95f, 0.92f), window = new Rect(0.3f, 0.32f, 0.4f, 0.46f), frameWidth = 3,
                glassMetal = 0.1f, glassSmooth = 0.85f, wallMetal = 0f, wallSmooth = 0.12f, wallNoise = 0.06f, blinds = true },
        // 6 mint stucco
        new() { wall = new Color(0.66f, 0.83f, 0.76f), glassTop = new Color(0.34f, 0.42f, 0.48f), glassBottom = new Color(0.12f, 0.15f, 0.18f),
                frame = new Color(0.96f, 0.95f, 0.92f), window = new Rect(0.3f, 0.32f, 0.4f, 0.46f), frameWidth = 3,
                glassMetal = 0.1f, glassSmooth = 0.85f, wallMetal = 0f, wallSmooth = 0.12f, wallNoise = 0.06f, blinds = true },
    };

    // 4 x 4 window cells per texture so the repetition is less obvious.
    public static void Facade(FacadeStyle s, int cell, int seed, out Color32[] albedo, out Color32[] mask)
    {
        int size = cell * 4;
        albedo = new Color32[size * size];
        mask = new Color32[size * size];
        for (int cy = 0; cy < 4; cy++)
        for (int cx = 0; cx < 4; cx++)
        {
            float tint = (Hash(cx, cy, seed) - 0.5f) * 0.12f;
            bool blinds = s.blinds && Hash(cx, cy, seed + 1) < 0.35f;
            float blindLevel = Mathf.Lerp(0.45f, 0.9f, Hash(cx, cy, seed + 2));
            for (int py = 0; py < cell; py++)
            for (int px = 0; px < cell; px++)
            {
                float u = (px + 0.5f) / cell, v = (py + 0.5f) / cell;
                int x = cx * cell + px, y = cy * cell + py;
                float gu = (float)x / size, gv = (float)y / size;
                Color c; Color mk;
                var w = s.window;
                bool inWin = u >= w.xMin && u <= w.xMax && v >= w.yMin && v <= w.yMax;
                float fw = s.frameWidth / (float)cell;
                bool onFrame = inWin && (u < w.xMin + fw || u > w.xMax - fw || v < w.yMin + fw || v > w.yMax - fw);
                if (s.mullion && inWin && Mathf.Abs(u - 0.5f) < fw * 0.6f) onFrame = true;

                if (onFrame) { c = s.frame; mk = Mask(s.wallMetal, 0.5f); }
                else if (inWin)
                {
                    float t = Mathf.InverseLerp(w.yMin, w.yMax, v);
                    c = Color.Lerp(s.glassBottom, s.glassTop, t * t);
                    c *= 1f + tint;
                    // diagonal sheen
                    c += Color.white * Mathf.Max(0, Mathf.Sin((u * 0.6f + v) * 9f + cx) - 0.85f) * 0.5f;
                    mk = Mask(s.glassMetal, s.glassSmooth);
                    if (blinds && t > blindLevel)
                    {
                        float slat = Mathf.Repeat(v * cell / 3f, 1f) < 0.7f ? 1f : 0.85f;
                        c = new Color(0.82f, 0.79f, 0.72f) * slat;
                        mk = Mask(0, 0.3f);
                    }
                }
                else
                {
                    float n = (Fbm(gu, gv, 16, 4, seed + 5) - 0.5f) * s.wallNoise * 2f;
                    c = s.wall * (1f + n);
                    if (s.brick)
                    {
                        int row = (int)(gv * size / 3f);
                        float off = (row % 2) * 4f;
                        bool mortar = (y % 3 == 0) || (((int)(x + off)) % 8 == 0);
                        float bv = (Hash((int)((x + off) / 8), row, seed + 7) - 0.5f) * 0.15f;
                        c = mortar ? new Color(0.68f, 0.64f, 0.58f) : s.wall * (1f + bv + n);
                    }
                    // sill under punched windows
                    if (w.width < 0.9f && u >= w.xMin - 0.03f && u <= w.xMax + 0.03f && v < w.yMin && v > w.yMin - 0.05f)
                        c = Color.Lerp(c, new Color(0.85f, 0.83f, 0.78f), 0.8f);
                    // dark band at the floor line
                    if (v < 0.03f) c *= 0.85f;
                    mk = Mask(s.wallMetal, s.wallSmooth);
                }
                c.a = 1;
                albedo[y * size + x] = c;
                mask[y * size + x] = mk;
            }
        }
    }

    // 4 shop fronts side by side, each cell `cell` px square (6 m x 4.5 m in the world).
    public static void Storefront(int cell, out Color32[] albedo, out Color32[] mask, out int width)
    {
        width = cell * 4;
        albedo = new Color32[width * cell];
        mask = new Color32[width * cell];
        var signs = new[] { new Color(0.75f, 0.15f, 0.12f), new Color(0.1f, 0.45f, 0.5f), new Color(0.12f, 0.16f, 0.35f), new Color(0.85f, 0.62f, 0.12f) };
        for (int s = 0; s < 4; s++)
        for (int py = 0; py < cell; py++)
        for (int px = 0; px < cell; px++)
        {
            float u = (px + 0.5f) / cell, v = (py + 0.5f) / cell;
            Color c; Color mk = Mask(0, 0.2f);
            var frame = new Color(0.22f, 0.22f, 0.23f);
            if (v > 0.8f)
            {
                c = signs[s];
                // faux lettering
                bool letter = v > 0.85f && v < 0.95f && u > 0.2f && u < 0.8f && Mathf.Repeat(u * 14f, 1f) < 0.6f
                              && Hash((int)(u * 14f), s, 3) > 0.25f;
                if (letter) c = new Color(0.97f, 0.95f, 0.9f);
                mk = Mask(0, 0.5f);
            }
            else if (v > 0.76f || v < 0.04f || u < 0.04f || u > 0.96f) c = frame;
            else
            {
                bool door = u > 0.7f && u < 0.9f;
                bool doorFrame = door && (u < 0.715f || u > 0.885f || v > 0.6f && v < 0.62f);
                bool mull = Mathf.Abs(u - 0.36f) < 0.01f || (!door && v < 0.12f);
                if (doorFrame || mull) c = frame;
                else
                {
                    float t = v / 0.76f;
                    c = Color.Lerp(new Color(0.08f, 0.1f, 0.12f), new Color(0.32f, 0.38f, 0.42f), t);
                    c += Color.white * Mathf.Max(0, Mathf.Sin((u + v * 0.5f) * 11f + s) - 0.8f) * 0.6f;
                    mk = Mask(0.2f, 0.92f);
                }
            }
            c.a = 1;
            int idx = py * width + s * cell + px;
            albedo[idx] = c;
            mask[idx] = mk;
        }
    }
}
