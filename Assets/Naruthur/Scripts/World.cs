using System.Collections.Generic;
using UnityEngine;

namespace Naruthur
{
    public class Region
    {
        public string name;
        public Vector3 center;
        public float radius;
        public int villagers;
        public bool showOnMap = true;
        public bool hostile;
    }

    public class CampDef
    {
        public string name;
        public Vector3 pos;
        public string[] roster;
    }

    public class World
    {
        public Terrain terrain;
        public float water, size;
        public Vector3 spawn, arena, previewPos;
        public List<Region> regions = new List<Region>();
        public List<CampDef> camps = new List<CampDef>();

        public float Ground(float x, float z) => terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y;
        public Vector3 G(float x, float z) => new Vector3(x, Ground(x, z), z);

        public Region RegionAt(Vector3 p)
        {
            Region best = null;
            float br = float.MaxValue;
            foreach (var r in regions)
            {
                float d = (p - r.center).Flat().magnitude;
                if (d < r.radius && r.radius < br) { br = r.radius; best = r; }
            }
            return best;
        }
    }

    public static class WorldBuilder
    {
        const float S = 1200f, H = 220f, Water = 10f;

        struct Flat { public Vector2 c; public float r, blend, h; }

        static List<Flat> flats;
        static List<Vector2[]> rivers, paths;
        static System.Random rng;
        static float konohaH;

        static readonly Vector2 KON = new Vector2(600, 430);
        static readonly Vector2 TRAIN = new Vector2(830, 420);
        static readonly Vector2 SUNA = new Vector2(230, 940);
        static readonly Vector2 KIRI = new Vector2(1040, 980);
        static readonly Vector2 TANZ = new Vector2(930, 230);
        static readonly Vector2 FARM = new Vector2(270, 280);
        static readonly Vector2 LAKE = new Vector2(870, 820);
        static readonly Vector2 VALLEY = new Vector2(600, 1080);
        const float LakeR = 120f;


        static float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        static T Pick<T>(T[] arr) => arr[rng.Next(arr.Length)];

        public static World Build()
        {
            rng = new System.Random(1337);
            var w = new World { water = Water, size = S };
            DefineLayout(w);

            var root = new GameObject("World").transform;
            var stat = new GameObject("Static").transform;
            stat.SetParent(root);

            BuildTerrain(w, root);
            BuildWater(root);
            BuildKonoha(w, stat);
            BuildTraining(w, stat);
            BuildSuna(w, stat);
            BuildKiri(w, stat);
            BuildTanzaku(w, stat);
            BuildFarm(w, stat);
            BuildValley(w, stat);
            BuildCamps(w, stat);
            BuildNature(w, stat);

            StaticBatchingUtility.Combine(stat.gameObject);

            w.spawn = w.G(600, 348);
            w.arena = w.G(TRAIN.x, TRAIN.y);
            w.previewPos = w.G(600, 366);
            return w;
        }

        // ------------------------------------------------------------------ layout

        static void DefineLayout(World w)
        {
            rivers = new List<Vector2[]>
            {
                new[] { new Vector2(600, 1210), new Vector2(600, 1080), new Vector2(650, 980), new Vector2(740, 905), new Vector2(820, 850) },
                new[] { new Vector2(930, 760), new Vector2(1010, 640), new Vector2(1000, 470), new Vector2(1070, 320), new Vector2(1140, 170), new Vector2(1210, 60) },
            };
            paths = new List<Vector2[]>
            {
                new[] { new Vector2(600, 325), new Vector2(600, 255), new Vector2(430, 245), new Vector2(325, 275) },
                new[] { new Vector2(600, 255), new Vector2(780, 245), new Vector2(865, 232) },
                new[] { new Vector2(612, 322), new Vector2(700, 330), new Vector2(795, 405) },
                new[] { new Vector2(300, 320), new Vector2(318, 480), new Vector2(330, 650), new Vector2(285, 850) },
                new[] { new Vector2(960, 280), new Vector2(1000, 420), new Vector2(1040, 570), new Vector2(1075, 730), new Vector2(1055, 895) },
                new[] { new Vector2(330, 650), new Vector2(190, 642) },
                new[] { new Vector2(600, 255), new Vector2(700, 170), new Vector2(745, 140) },
                new[] { new Vector2(830, 440), new Vector2(800, 580), new Vector2(765, 690) },
                new[] { new Vector2(330, 650), new Vector2(460, 790) },
                new[] { new Vector2(765, 690), new Vector2(700, 860), new Vector2(625, 1010) },
            };

            w.camps.Add(new CampDef { name = "Bandit Camp", pos = new Vector3(430, 0, 640), roster = new[] { "rogue", "rogue", "rogue" } });
            w.camps.Add(new CampDef { name = "Sound Ninja Outpost", pos = new Vector3(470, 0, 800), roster = new[] { "rogue", "rogue" } });
            w.camps.Add(new CampDef { name = "Rain Ninja Hideout", pos = new Vector3(1080, 0, 520), roster = new[] { "rogue", "rogue", "rogue" } });
            w.camps.Add(new CampDef { name = "Demon of the Mist", pos = new Vector3(760, 0, 700), roster = new[] { "zabuza", "rogue" } });
            w.camps.Add(new CampDef { name = "Akatsuki Lair", pos = new Vector3(170, 0, 640), roster = new[] { "itachi" } });
            w.camps.Add(new CampDef { name = "Southern Bandits", pos = new Vector3(745, 0, 130), roster = new[] { "rogue", "rogue" } });

            flats = new List<Flat>();
            AddFlat(KON, 112, 45);
            AddFlat(TRAIN, 36, 30);
            AddFlat(SUNA, 95, 50);
            AddFlat(KIRI, 85, 45);
            AddFlat(TANZ, 65, 40);
            AddFlat(FARM, 55, 40);
            foreach (var c in w.camps) AddFlat(new Vector2(c.pos.x, c.pos.z), 20, 22);
            konohaH = flats[0].h;

            Reg(w, "Hidden Leaf Village", KON, 115, 18);
            Reg(w, "Training Ground 3", TRAIN, 40, 0);
            Reg(w, "Hidden Sand Village", SUNA, 100, 9);
            Reg(w, "Hidden Mist Village", KIRI, 90, 9);
            Reg(w, "Tanzaku Town", TANZ, 70, 8);
            Reg(w, "Farming Village", FARM, 60, 5);
            Reg(w, "Valley of the End", VALLEY, 70, 0);
            Reg(w, "Great Lake", LAKE, LakeR, 0);
            foreach (var c in w.camps)
            {
                var r = Reg(w, c.name, new Vector2(c.pos.x, c.pos.z), 32, 0);
                r.hostile = true;
            }
        }

        static void AddFlat(Vector2 c, float r, float blend)
        {
            flats.Add(new Flat { c = c, r = r, blend = blend, h = Mathf.Max(HeightAt(c.x, c.y, false), Water + 4f) });
        }

        static Region Reg(World w, string name, Vector2 c, float r, int villagers)
        {
            var reg = new Region { name = name, center = new Vector3(c.x, 0, c.y), radius = r, villagers = villagers };
            w.regions.Add(reg);
            return reg;
        }

        // ------------------------------------------------------------------ terrain

        static float DesertMask(float x, float z) => 1f - Noise.SS(170f, 300f, Vector2.Distance(new Vector2(x, z), SUNA));
        static float ForestMask(float x, float z) => Noise.SS(0.45f, 0.6f, Mathf.PerlinNoise(x * 0.005f + 50.3f, z * 0.005f + 80.7f));

        static float SegDist(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        static float DistToLines(float x, float z, List<Vector2[]> lines)
        {
            var p = new Vector2(x, z);
            float best = float.MaxValue;
            foreach (var l in lines)
                for (int i = 0; i < l.Length - 1; i++)
                    best = Mathf.Min(best, SegDist(p, l[i], l[i + 1]));
            return best;
        }

        static float HeightAt(float x, float z, bool useFlats)
        {
            float n = Noise.Fbm(x, z, 5, 0.0035f, 11.7f);
            float h = 13f + n * 24f;
            float hill = Mathf.PerlinNoise(x * 0.0055f + 300.3f, z * 0.0055f + 900.7f);
            h += hill * hill * hill * 45f;

            float dm = DesertMask(x, z);
            if (dm > 0f)
            {
                float dune = 16f + Mathf.Sin(x * 0.045f + Mathf.PerlinNoise(x * 0.01f, z * 0.01f) * 6f) * 2.2f + Noise.Fbm(x, z, 3, 0.02f, 5f) * 3f;
                h = Mathf.Lerp(h, dune, dm);
            }

            float edge = Mathf.Min(Mathf.Min(x, z), Mathf.Min(S - x, S - z));
            float m = 1f - Noise.SS(0f, 170f, edge);
            h += m * m * (85f + 70f * Noise.Fbm(x, z, 4, 0.012f, 77.1f));

            float vd = Vector2.Distance(new Vector2(x, z), VALLEY);
            h += (1f - Noise.SS(25f, 110f, vd)) * 45f;

            float ld = Vector2.Distance(new Vector2(x, z), LAKE);
            h = Mathf.Lerp(h, Water - 5f, 1f - Noise.SS(LakeR * 0.6f, LakeR, ld));

            float rd = DistToLines(x, z, rivers);
            h = Mathf.Lerp(h, Water - 3f, 1f - Noise.SS(9f, 26f, rd));

            if (useFlats)
            {
                foreach (var f in flats)
                {
                    float d = Vector2.Distance(new Vector2(x, z), f.c);
                    float k = 1f - Noise.SS(f.r, f.r + f.blend, d);
                    if (k > 0f) h = Mathf.Lerp(h, f.h, k);
                }
                // Ground rising up behind the Hokage Rock.
                float wx = 1f - Noise.SS(105f, 135f, Mathf.Abs(x - KON.x));
                float rz = Noise.SS(KON.y + 118f, KON.y + 150f, z);
                h = Mathf.Max(h, konohaH + 46f * rz * wx);
            }
            return h;
        }

        static void BuildTerrain(World w, Transform root)
        {
            const int res = 513;
            var td = new TerrainData();
            td.heightmapResolution = res;
            td.size = new Vector3(S, H, S);
            var hts = new float[res, res];
            for (int zi = 0; zi < res; zi++)
                for (int xi = 0; xi < res; xi++)
                {
                    float x = xi * S / (res - 1), z = zi * S / (res - 1);
                    hts[zi, xi] = Mathf.Clamp01(HeightAt(x, z, true) / H);
                }
            td.SetHeights(0, 0, hts);

            td.terrainLayers = new[]
            {
                Layer("grass", 7f),
                Layer("forest", 6f),
                Layer("dirt", 5f),
                Layer("sand", 8f),
                Layer("rock", 12f),
            };

            const int ar = 512;
            td.alphamapResolution = ar;
            var al = new float[ar, ar, 5];
            for (int i = 0; i < ar; i++)
            {
                for (int j = 0; j < ar; j++)
                {
                    float x01 = j / (float)(ar - 1), z01 = i / (float)(ar - 1);
                    float x = x01 * S, z = z01 * S;
                    float h = td.GetInterpolatedHeight(x01, z01);
                    float st = td.GetSteepness(x01, z01);

                    float dark = ForestMask(x, z) * 0.9f;
                    float pd = DistToLines(x, z, paths) + (Mathf.PerlinNoise(x * 0.2f, z * 0.2f) - 0.5f) * 2f;
                    float dirt = 1f - Noise.SS(2.5f, 5.5f, pd);
                    float sand = Mathf.Max(DesertMask(x, z), 1f - Noise.SS(Water + 0.8f, Water + 2.5f, h));

                    for (int f = 0; f < 6; f++)
                    {
                        var fl = flats[f];
                        float d = Vector2.Distance(new Vector2(x, z), fl.c);
                        float inside = 1f - Noise.SS(fl.r - 25f, fl.r - 5f, d);
                        if (inside <= 0f) continue;
                        float patch = Mathf.PerlinNoise(x * 0.06f + f * 10f, z * 0.06f);
                        dirt = Mathf.Max(dirt, inside * Mathf.Lerp(0.35f, 0.95f, patch));
                    }

                    float rock = Mathf.Max(Noise.SS(30f, 42f, st), Noise.SS(75f, 100f, h) * 0.8f);
                    float rem = 1f - rock;
                    float wSand = rem * sand; rem -= wSand;
                    float wDirt = rem * dirt; rem -= wDirt;
                    float wDark = rem * dark; rem -= wDark;
                    al[i, j, 0] = rem;
                    al[i, j, 1] = wDark;
                    al[i, j, 2] = wDirt;
                    al[i, j, 3] = wSand;
                    al[i, j, 4] = rock;
                }
            }
            td.SetAlphamaps(0, 0, al);

            // Grass tufts painted wherever the ground is grassy.
            const int dr = 1024;
            td.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
            td.SetDetailResolution(dr, 32);
            td.detailPrototypes = new[]
            {
                new DetailPrototype
                {
                    prototypeTexture = Tex.GrassBlades(),
                    renderMode = DetailRenderMode.GrassBillboard,
                    usePrototypeMesh = false,
                    healthyColor = new Color(0.55f, 0.85f, 0.4f),
                    dryColor = new Color(0.75f, 0.75f, 0.4f),
                    minWidth = 0.7f, maxWidth = 1.2f,
                    minHeight = 0.5f, maxHeight = 1.0f,
                    noiseSpread = 0.4f,
                },
            };
            var dens = new int[dr, dr];
            for (int i = 0; i < dr; i++)
                for (int j = 0; j < dr; j++)
                {
                    int ai = i * (ar - 1) / (dr - 1), aj = j * (ar - 1) / (dr - 1);
                    float g = al[ai, aj, 0] + al[ai, aj, 1] * 0.5f;
                    float n = Mathf.PerlinNoise(j * 0.05f, i * 0.05f);
                    dens[i, j] = Mathf.RoundToInt(Mathf.Clamp01(g * 1.3f - 0.3f) * n * 6f);
                }
            td.SetDetailLayer(0, 0, 0, dens);

            var go = Terrain.CreateTerrainGameObject(td);
            go.name = "Terrain";
            go.transform.SetParent(root);
            var t = go.GetComponent<Terrain>();
            if (t.materialTemplate == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Terrain/Lit");
                if (sh != null) t.materialTemplate = new Material(sh);
            }
            t.heightmapPixelError = 5f;
            t.basemapDistance = 600f;
            t.drawInstanced = true;
            t.detailObjectDistance = 90f;
            t.detailObjectDensity = 1f;
            w.terrain = t;
        }

        static TerrainLayer Layer(string kind, float tile)
            => new TerrainLayer { diffuseTexture = Tex.Terrain(kind), tileSize = new Vector2(tile, tile) };

        static void BuildWater(Transform root)
        {
            var go = Shapes.Box(root, new Vector3(S / 2f, Water - 0.5f, S / 2f), new Vector3(S * 1.6f, 1f, S * 1.6f), Color.white, true);
            go.name = "Water (walkable - ninjas walk on water)";
            go.GetComponent<Renderer>().sharedMaterial = Mats.Transparent(new Color(0.18f, 0.45f, 0.65f, 0.72f), 0f, 0.92f);
            Shapes.NoShadow(go);
        }

        // ------------------------------------------------------------------ building helpers

        static readonly Color WoodTint = new Color(0.68f, 0.5f, 0.34f);
        static readonly Color DarkWoodTint = new Color(0.42f, 0.29f, 0.19f);
        static readonly Color StoneTint = new Color(0.74f, 0.72f, 0.68f);
        static readonly Color RockTint = new Color(0.72f, 0.67f, 0.6f);
        static readonly Color GlassTint = new Color(0.18f, 0.26f, 0.36f);
        static readonly Color MetalTint = new Color(0.62f, 0.66f, 0.7f);

        static Transform Group(string name, Transform parent)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static void Window(Transform t, Vector3 pos, Quaternion rot, float w = 1.1f, float h = 1.1f)
        {
            Shapes.SBox(t, pos, new Vector3(w + 0.24f, h + 0.24f, 0.12f), Surf.Wood, DarkWoodTint, false, rot, 1f);
            Shapes.Solid(MeshGen.Box(new Vector3(w, h, 0.16f)), t, pos, Mats.Get(GlassTint, 0.9f), false, rot);
            Shapes.SBox(t, pos, new Vector3(0.07f, h, 0.2f), Surf.Wood, DarkWoodTint, false, rot, 1f);
            Shapes.SBox(t, pos, new Vector3(w, 0.07f, 0.2f), Surf.Wood, DarkWoodTint, false, rot, 1f);
        }

        static void House(Transform root, Vector3 basePos, float yaw, float w, float d, float h, Color wall, Color roof, int roofType, Surf wallSurf = Surf.Plaster)
        {
            var t = Group("House", root);
            t.position = basePos;
            t.rotation = Quaternion.Euler(0, yaw, 0);

            Shapes.SBox(t, new Vector3(0, -0.4f, 0), new Vector3(w + 0.3f, 1.6f, d + 0.3f), Surf.Stone, StoneTint, true, null, 2.5f);
            Shapes.SBox(t, new Vector3(0, 0.4f + (h - 0.4f) / 2f, 0), new Vector3(w, h - 0.4f, d), wallSurf, wall, true, null, wallSurf == Surf.Wood ? 2f : 3f);

            // Timber frame
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    Shapes.SBox(t, new Vector3(sx * w / 2f, h / 2f, sz * d / 2f), new Vector3(0.34f, h, 0.34f), Surf.Wood, DarkWoodTint, false, null, 1f);
            int floors = Mathf.Max(1, Mathf.FloorToInt((h - 1f) / 3.2f));
            for (int f = 1; f < floors; f++)
                Shapes.SBox(t, new Vector3(0, f * 3.2f + 0.3f, 0), new Vector3(w + 0.12f, 0.24f, d + 0.12f), Surf.Wood, DarkWoodTint, false, null, 1f);
            Shapes.SBox(t, new Vector3(0, h - 0.12f, 0), new Vector3(w + 0.14f, 0.24f, d + 0.14f), Surf.Wood, DarkWoodTint, false, null, 1f);

            // Door and awning
            Shapes.SBox(t, new Vector3(0, 1.2f, d / 2f + 0.05f), new Vector3(1.3f, 2.3f, 0.12f), Surf.Wood, WoodTint * 0.85f, false, null, 1f);
            Shapes.SBox(t, new Vector3(0, 2.62f, d / 2f + 0.55f), new Vector3(2.4f, 0.12f, 1.1f), Surf.Roof, roof, false, null, 1f);

            int cols = Mathf.Max(1, Mathf.FloorToInt(w / 3.2f));
            int sideCols = Mathf.Max(1, Mathf.FloorToInt(d / 3.6f));
            for (int f = 0; f < floors; f++)
            {
                float y = 1.8f + f * 3.2f + (f == 0 ? 0f : 0.4f);
                for (int c = 0; c < cols; c++)
                {
                    float x = -w / 2f + (c + 0.5f) * (w / cols);
                    if (f == 0 && Mathf.Abs(x) < 1.3f) continue;
                    Window(t, new Vector3(x, y, d / 2f + 0.04f), Quaternion.identity);
                    Window(t, new Vector3(x, y, -d / 2f - 0.04f), Quaternion.identity);
                }
                for (int c = 0; c < sideCols; c++)
                {
                    float z = -d / 2f + (c + 0.5f) * (d / sideCols);
                    Window(t, new Vector3(w / 2f + 0.04f, y, z), Quaternion.Euler(0, 90, 0));
                    Window(t, new Vector3(-w / 2f - 0.04f, y, z), Quaternion.Euler(0, 90, 0));
                }
            }

            switch (roofType)
            {
                case 0: // flat roof with the classic Leaf water tank
                    Shapes.SBox(t, new Vector3(0, h + 0.2f, 0), new Vector3(w + 0.5f, 0.4f, d + 0.5f), Surf.Plaster, roof * 1.1f, true, null, 2f);
                    Shapes.SBox(t, new Vector3(0, h + 0.65f, d / 2f + 0.15f), new Vector3(w + 0.5f, 0.5f, 0.2f), Surf.Plaster, roof, false, null, 2f);
                    Shapes.SBox(t, new Vector3(0, h + 0.65f, -d / 2f - 0.15f), new Vector3(w + 0.5f, 0.5f, 0.2f), Surf.Plaster, roof, false, null, 2f);
                    if (rng.NextDouble() < 0.7)
                    {
                        Vector3 tp = new Vector3(R(-w * 0.25f, w * 0.25f), h + 0.4f, R(-d * 0.25f, d * 0.25f));
                        foreach (float lx in new[] { -0.6f, 0.6f })
                            Shapes.SBox(t, tp + new Vector3(lx, 0.4f, 0), new Vector3(0.15f, 0.8f, 0.15f), Surf.Metal, MetalTint * 0.7f, false, null, 1f);
                        Shapes.SCyl(t, tp + Vector3.up * 0.8f, 0.95f, 1.6f, Surf.Metal, MetalTint, true, 1f, 1.5f);
                        Shapes.SDome(t, tp + Vector3.up * 2.4f, 0.97f, 0.35f, Surf.Metal, MetalTint * 0.9f, false);
                    }
                    break;
                case 1: // gabled
                    Shapes.SRoof(t, new Vector3(0, h, 0), w + 1.3f, d + 1.3f, Mathf.Min(w, d) * 0.4f + 0.8f, roof);
                    break;
                default: // two-tier pagoda style
                    Shapes.SBox(t, new Vector3(0, h + 0.2f, 0), new Vector3(w + 1.6f, 0.35f, d + 1.6f), Surf.Roof, roof, true, null, 2f);
                    Shapes.SBox(t, new Vector3(0, h + 1f, 0), new Vector3(w * 0.6f, 1.4f, d * 0.6f), wallSurf, wall, false, null, 3f);
                    Shapes.SRoof(t, new Vector3(0, h + 1.7f, 0), w * 0.8f, d * 0.8f, 2f, roof);
                    break;
            }
        }

        static void DomeHouse(Transform root, Vector3 basePos, float r, float h, Color wall, Color dome)
        {
            var t = Group("DomeHouse", root);
            t.position = basePos;
            Shapes.SCyl(t, new Vector3(0, -1.5f, 0), r, h + 1.5f, Surf.Plaster, wall, true, 1f, 3f);
            Shapes.SDome(t, new Vector3(0, h - 0.05f, 0), r * 1.03f, 0.65f, Surf.Plaster, dome);
            Shapes.SCyl(t, new Vector3(0, h - 0.3f, 0), r * 1.06f, 0.3f, Surf.Plaster, wall * 0.85f, false, 1f, 3f);
            int nw = Mathf.Max(3, Mathf.RoundToInt(r * 1.2f));
            float a0 = R(0, 360);
            for (int i = 0; i < nw; i++)
            {
                float a = (a0 + i * 360f / nw) * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Window(t, dir * (r + 0.02f) + Vector3.up * (h * 0.6f), Quaternion.LookRotation(dir), 0.9f, 0.9f);
            }
            float da = (a0 + 180f / nw) * Mathf.Deg2Rad;
            var dd = new Vector3(Mathf.Cos(da), 0, Mathf.Sin(da));
            Shapes.SBox(t, dd * (r - 0.02f) + Vector3.up * 1.15f, new Vector3(1.3f, 2.3f, 0.3f), Surf.Wood, DarkWoodTint, false, Quaternion.LookRotation(dd), 1f);
        }

        static void RingWall(World w, Transform root, Vector2 c, float radius, float height, float thick, Surf surf, Color col, float gapAngle, float gapHalf, float skipFrom = -1f, float skipTo = -1f, Color? cap = null)
        {
            float step = Mathf.Rad2Deg * 8.5f / radius;
            for (float a = 0; a < 360f; a += step)
            {
                if (Mathf.Abs(Mathf.DeltaAngle(a, gapAngle)) < gapHalf) continue;
                if (skipFrom >= 0f && a > skipFrom && a < skipTo) continue;
                float rad = a * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(rad), 0, Mathf.Sin(rad));
                Vector3 p = new Vector3(c.x, 0, c.y) + dir * radius;
                p.y = w.Ground(p.x, p.z);
                var rot = Quaternion.LookRotation(dir);
                Shapes.SBox(root, p + Vector3.up * (height / 2f - 3f), new Vector3(9.2f, height, thick), surf, col, true, rot, 3f);
                if (cap.HasValue)
                    Shapes.SBox(root, p + Vector3.up * (height - 2.7f), new Vector3(9.4f, 0.6f, thick + 1f), Surf.Roof, cap.Value, false, rot, 2f);
            }
        }

        static void Tree(Transform root, Vector3 pos, float s, bool pine)
        {
            var t = Group("Tree", root);
            t.position = pos;
            t.rotation = Quaternion.Euler(0, R(0, 360), 0);
            float th = (pine ? 3f : 4f) * s;
            var trunk = Shapes.Solid(MeshGen.Cylinder(0.32f * s, th + 0.3f, 0.55f, 10, 2f), t, new Vector3(0, -0.3f, 0), Mats.Textured(Surf.Bark, new Color(0.6f, 0.46f, 0.35f)), false);
            var cap = trunk.AddComponent<CapsuleCollider>();
            cap.radius = 0.32f * s;
            cap.height = th + 0.3f;
            cap.center = new Vector3(0, (th + 0.3f) / 2f, 0);
            if (pine)
            {
                var c = Pick(new[] { new Color(0.25f, 0.45f, 0.28f), new Color(0.28f, 0.5f, 0.3f), new Color(0.22f, 0.4f, 0.26f) });
                Shapes.SCone(t, new Vector3(0, th - 0.5f * s, 0), 2.6f * s, 4.5f * s, Surf.Leaves, c);
                Shapes.SCone(t, new Vector3(0, th + 2.2f * s, 0), 2f * s, 3.8f * s, Surf.Leaves, c * 1.05f);
                Shapes.SCone(t, new Vector3(0, th + 4.5f * s, 0), 1.3f * s, 3f * s, Surf.Leaves, c * 1.1f);
            }
            else
            {
                var c = Pick(new[] { new Color(0.38f, 0.62f, 0.28f), new Color(0.44f, 0.66f, 0.3f), new Color(0.32f, 0.55f, 0.25f), new Color(0.48f, 0.68f, 0.32f) });
                Shapes.SBlob(t, new Vector3(0, th + 1.2f * s, 0), new Vector3(2.6f, 2.2f, 2.6f) * s, rng.Next(6), 0.22f, Surf.Leaves, c);
                Shapes.SBlob(t, new Vector3(1.5f * s, th + 0.4f * s, 0.6f * s), new Vector3(1.8f, 1.6f, 1.8f) * s, rng.Next(6), 0.22f, Surf.Leaves, c * 0.95f);
                Shapes.SBlob(t, new Vector3(-1.3f * s, th + 0.6f * s, -0.8f * s), new Vector3(1.7f, 1.5f, 1.7f) * s, rng.Next(6), 0.22f, Surf.Leaves, c * 1.05f);
                Shapes.SBlob(t, new Vector3(0.2f * s, th + 2.4f * s, -0.3f * s), new Vector3(1.6f, 1.3f, 1.6f) * s, rng.Next(6), 0.22f, Surf.Leaves, c * 1.1f);
            }
        }

        // ------------------------------------------------------------------ Hidden Leaf

        static void BuildKonoha(World w, Transform stat)
        {
            var k = Group("Hidden Leaf Village", stat);
            var wallCol = new Color(0.9f, 0.84f, 0.7f);
            var green = new Color(0.4f, 0.62f, 0.45f);
            var gateRed = new Color(0.78f, 0.35f, 0.25f);

            RingWall(w, k, KON, 100f, 13f, 2.5f, Surf.Plaster, wallCol, 270f, 7f, 38f, 142f, green);

            // Main gate (south)
            Vector3 g = w.G(600, 330);
            Shapes.SBox(k, g + new Vector3(-12f, 6f, 0), new Vector3(3f, 15f, 3f), Surf.Wood, gateRed);
            Shapes.SBox(k, g + new Vector3(12f, 6f, 0), new Vector3(3f, 15f, 3f), Surf.Wood, gateRed);
            Shapes.SBox(k, g + new Vector3(0, 14f, 0), new Vector3(29f, 2.4f, 3.6f), Surf.Wood, gateRed);
            Shapes.SRoof(k, g + new Vector3(0, 15.2f, 0), 5.5f, 31f, 2.6f, green, 90f);
            Shapes.SBox(k, g + new Vector3(-10f, 5.5f, 5f), new Vector3(0.5f, 11f, 9f), Surf.Wood, green);
            Shapes.SBox(k, g + new Vector3(10f, 5.5f, 5f), new Vector3(0.5f, 11f, 9f), Surf.Wood, green);
            Shapes.SBox(k, g + new Vector3(0, 14f, -1.85f), new Vector3(6f, 1.6f, 0.1f), Surf.Plaster, new Color(0.95f, 0.93f, 0.88f), false, null, 2f);

            BuildHokageTower(w, k);
            BuildHokageRock(k);
            BuildIchiraku(w, k);

            var walls = new[] { new Color(0.95f, 0.9f, 0.78f), new Color(0.93f, 0.83f, 0.66f), new Color(0.9f, 0.77f, 0.6f), new Color(0.84f, 0.87f, 0.78f), new Color(0.97f, 0.95f, 0.9f), new Color(0.92f, 0.75f, 0.65f) };
            var roofs = new[] { new Color(0.78f, 0.32f, 0.25f), new Color(0.4f, 0.6f, 0.45f), new Color(0.4f, 0.5f, 0.72f), new Color(0.65f, 0.48f, 0.36f), new Color(0.72f, 0.7f, 0.66f) };

            for (int gx = -96; gx <= 96; gx += 16)
            {
                for (int gz = -96; gz <= 96; gz += 16)
                {
                    var off = new Vector2(gx + R(-2, 2), gz + R(-2, 2));
                    if (off.magnitude > 86f) continue;
                    if (Mathf.Abs(off.x) < 13f) continue;                       // main street
                    if (Mathf.Abs(off.y + 30f) < 7f) continue;                  // cross street
                    if (Vector2.Distance(off, new Vector2(0, 52)) < 30f) continue; // Hokage tower plaza
                    Vector3 p = w.G(KON.x + off.x, KON.y + off.y);
                    if (rng.NextDouble() < 0.14)
                    {
                        Tree(k, p, R(1.2f, 1.8f), false);
                        continue;
                    }
                    bool tall = rng.NextDouble() < 0.25;
                    float hw = tall ? 10f : R(7f, 11f), hd = tall ? 10f : R(7f, 11f);
                    float hh = tall ? R(10f, 14f) : R(4.5f, 8.5f);
                    float yaw = Mathf.Abs(off.x) < 34f ? (off.x > 0 ? -90f : 90f) : (rng.NextDouble() < 0.5 ? 0f : 180f);
                    int roofType = tall ? 0 : rng.Next(3);
                    House(k, p, yaw, hw, hd, hh, Pick(walls), Pick(roofs), roofType);
                }
            }

            // Street lanterns
            for (int z = 340; z < 450; z += 18)
            {
                foreach (int sx in new[] { -10, 10 })
                {
                    var lp = w.G(600 + sx, z);
                    Shapes.SBox(k, lp + Vector3.up * 1.5f, new Vector3(0.2f, 3f, 0.2f), Surf.Wood, DarkWoodTint, false, null, 1f);
                    Shapes.Box(k, lp + Vector3.up * 3.2f, new Vector3(0.6f, 0.8f, 0.6f), new Color(1f, 0.85f, 0.6f), false, null, 1.2f);
                    Shapes.SRoof(k, lp + Vector3.up * 3.6f, 0.9f, 0.9f, 0.4f, DarkWoodTint, 0f, false);
                }
            }
        }

        static void BuildHokageTower(World w, Transform k)
        {
            Vector3 tw = w.G(600, 482);
            var red = new Color(0.85f, 0.38f, 0.28f);
            var dark = new Color(0.6f, 0.25f, 0.2f);
            var cream = new Color(0.96f, 0.93f, 0.86f);
            Shapes.SCyl(k, tw + Vector3.down * 2f, 14f, 20f, Surf.Plaster, red, true, 1f, 4f);
            Shapes.SCyl(k, tw + Vector3.up * 9.8f, 14.1f, 0.5f, Surf.Plaster, cream, false);
            Shapes.SCyl(k, tw + Vector3.up * 18f, 16.5f, 0.6f, Surf.Roof, dark, true);
            Shapes.SCyl(k, tw + Vector3.up * 18.5f, 10f, 5f, Surf.Plaster, red, true, 1f, 4f);
            Shapes.SCone(k, tw + Vector3.up * 23.4f, 13f, 7f, Surf.Roof, dark, true);
            for (int i = 0; i < 18; i++)
            {
                float a = i * 20f * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                foreach (float y in new[] { 5f, 13f })
                    Window(k, tw + dir * 14.03f + Vector3.up * y, Quaternion.LookRotation(dir), 1.8f, 1.6f);
            }
            // "Fire" emblem and entrance
            Shapes.Make(PrimitiveType.Cylinder, k, tw + new Vector3(0, 15f, -14.3f), new Vector3(5f, 0.1f, 5f), cream, false, Quaternion.Euler(90, 0, 0));
            Shapes.Box(k, tw + new Vector3(0, 15f, -14.45f), new Vector3(0.6f, 3f, 0.1f), red, false);
            Shapes.Box(k, tw + new Vector3(-1f, 14.5f, -14.45f), new Vector3(0.5f, 2f, 0.1f), red, false, Quaternion.Euler(0, 0, 30));
            Shapes.Box(k, tw + new Vector3(1f, 14.5f, -14.45f), new Vector3(0.5f, 2f, 0.1f), red, false, Quaternion.Euler(0, 0, -30));
            Shapes.SBox(k, tw + new Vector3(0, 1.5f, -14f), new Vector3(4f, 3f, 1f), Surf.Wood, DarkWoodTint, false, null, 1f);
        }

        static void BuildHokageRock(Transform k)
        {
            float kh = konohaH;
            var rock = RockTint;
            var rock2 = RockTint * 0.92f;
            Vector3 rc = new Vector3(600, kh, 570);
            Shapes.SBox(k, rc + new Vector3(0, 20f, 0), new Vector3(240f, 48f, 40f), Surf.Rock, rock, true, null, 8f);
            Shapes.SBox(k, rc + new Vector3(-80f, 46f, 5f), new Vector3(70f, 10f, 34f), Surf.Rock, rock2, true, null, 8f);
            Shapes.SBox(k, rc + new Vector3(40f, 47f, 8f), new Vector3(90f, 8f, 30f), Surf.Rock, rock2, true, null, 8f);
            Shapes.SBox(k, rc + new Vector3(100f, 44f, 0), new Vector3(50f, 12f, 36f), Surf.Rock, rock, true, null, 8f);
            Shapes.SBox(k, rc + new Vector3(-115f, 12f, -4f), new Vector3(30f, 30f, 40f), Surf.Rock, rock2, true, Quaternion.Euler(0, 20, 0), 8f);
            Shapes.SBox(k, rc + new Vector3(115f, 12f, -4f), new Vector3(30f, 30f, 40f), Surf.Rock, rock2, true, Quaternion.Euler(0, -20, 0), 8f);
            for (int i = 0; i < 14; i++)
            {
                var bp = rc + new Vector3(R(-120, 120), R(44, 50), R(-10, 15));
                Shapes.SBlob(k, bp, new Vector3(R(6, 12), R(3, 6), R(6, 12)), rng.Next(6), 0.3f, Surf.Rock, rock2);
            }

            float[] xs = { -60f, -20f, 20f, 60f };
            for (int i = 0; i < 4; i++) HokageFace(k, new Vector3(600 + xs[i], kh + 25f, 550f), i);
        }

        static void FB(Transform k, Vector3 pos, Vector3 size, Color c, bool col = true, Quaternion? rot = null)
            => Shapes.SBox(k, pos, size, Surf.Rock, c, col, rot, 6f);

        static void HokageFace(Transform k, Vector3 p, int i)
        {
            var face = new Color(0.8f, 0.74f, 0.65f);
            var hair = new Color(0.68f, 0.62f, 0.55f);
            var dark = new Color(0.35f, 0.32f, 0.28f);
            FB(k, p + new Vector3(0, 0, -2.5f), new Vector3(19f, 24f, 5f), face);
            Shapes.SBlob(k, p + new Vector3(0, -8f, -3.5f), new Vector3(8f, 4f, 3f), 1, 0.15f, Surf.Rock, face);
            FB(k, p + new Vector3(4.5f, 3f, -5.2f), new Vector3(4f, 1.6f, 0.8f), dark, false);
            FB(k, p + new Vector3(-4.5f, 3f, -5.2f), new Vector3(4f, 1.6f, 0.8f), dark, false);
            FB(k, p + new Vector3(4.5f, 5.3f, -5.4f), new Vector3(5f, 1.1f, 1.2f), hair, false);
            FB(k, p + new Vector3(-4.5f, 5.3f, -5.4f), new Vector3(5f, 1.1f, 1.2f), hair, false);
            FB(k, p + new Vector3(0, -1f, -6f), new Vector3(2.6f, 6f, 2.4f), face, false);
            FB(k, p + new Vector3(0, -7f, -5.3f), new Vector3(6.5f, 0.9f, 0.8f), dark, false);
            switch (i)
            {
                case 0:
                    FB(k, p + new Vector3(0, 12f, -2f), new Vector3(22f, 6f, 6f), hair);
                    FB(k, p + new Vector3(11f, -2f, -2f), new Vector3(3.5f, 26f, 5f), hair);
                    FB(k, p + new Vector3(-11f, -2f, -2f), new Vector3(3.5f, 26f, 5f), hair);
                    break;
                case 1:
                    FB(k, p + new Vector3(0, 12.5f, -2f), new Vector3(21f, 5f, 6f), hair);
                    for (int s = -2; s <= 2; s++)
                        FB(k, p + new Vector3(s * 4f, 15f, -2f), new Vector3(3f, 4f, 5f), hair, true, Quaternion.Euler(0, 0, s * 15f));
                    break;
                case 2:
                    FB(k, p + new Vector3(0, 13f, -2f), new Vector3(24f, 5f, 8f), hair);
                    FB(k, p + new Vector3(0, 16.5f, -2f), new Vector3(14f, 3f, 6f), hair);
                    break;
                default:
                    for (int s = -2; s <= 2; s++)
                        FB(k, p + new Vector3(s * 4.5f, 13f, -2f), new Vector3(4f, 9f, 5f), hair, true, Quaternion.Euler(0, 0, -s * 12f));
                    FB(k, p + new Vector3(10.5f, 0, -3f), new Vector3(2.5f, 16f, 4f), hair);
                    FB(k, p + new Vector3(-10.5f, 0, -3f), new Vector3(2.5f, 16f, 4f), hair);
                    break;
            }
        }

        static void BuildIchiraku(World w, Transform k)
        {
            var t = Group("Ichiraku Ramen", k);
            t.position = w.G(620, 397);
            t.rotation = Quaternion.Euler(0, -90, 0);
            Shapes.SBox(t, new Vector3(0, 1.5f, -1.5f), new Vector3(7f, 4f, 3f), Surf.Wood, WoodTint, true, null, 1.5f);
            Shapes.SBox(t, new Vector3(0, 0.55f, 0.6f), new Vector3(6.5f, 1.1f, 1.1f), Surf.Wood, DarkWoodTint, true, null, 1f);
            Shapes.SBox(t, new Vector3(0, 3.6f, 0.2f), new Vector3(7.6f, 0.25f, 4.6f), Surf.Roof, new Color(0.7f, 0.3f, 0.25f), false, Quaternion.Euler(-12, 0, 0), 1.5f);
            for (int i = 0; i < 5; i++)
                Shapes.SBox(t, new Vector3(-2.6f + i * 1.3f, 2.8f, 1.15f), new Vector3(1.15f, 1f, 0.05f), Surf.Cloth, new Color(0.97f, 0.97f, 0.94f), false, null, 1f);
            Shapes.Box(t, new Vector3(0, 4.3f, 1f), new Vector3(4f, 0.8f, 0.15f), new Color(0.8f, 0.15f, 0.1f), false, null, 0.4f);
            for (int i = 0; i < 4; i++)
                Shapes.SCyl(t, new Vector3(-2.2f + i * 1.45f, 0f, 1.8f), 0.3f, 0.8f, Surf.Cloth, new Color(0.85f, 0.25f, 0.2f), false, 1f, 1f);
        }

        // ------------------------------------------------------------------ other locations

        static void BuildTraining(World w, Transform stat)
        {
            var t = Group("Training Ground 3", stat);
            Vector3 c = w.G(TRAIN.x, TRAIN.y);
            for (int i = 0; i < 3; i++)
            {
                Vector3 p = c + new Vector3(-6f + i * 6f, 0, 22f);
                p.y = w.Ground(p.x, p.z);
                Shapes.SCyl(t, p + Vector3.down * 0.4f, 0.35f, 2.6f, Surf.Bark, WoodTint, true, 1f, 1f);
            }
            Vector3 m = c + new Vector3(14f, 0, 24f);
            m.y = w.Ground(m.x, m.z);
            Shapes.SBox(t, m + Vector3.up * 1.1f, new Vector3(1.4f, 2.6f, 0.7f), Surf.Stone, new Color(0.45f, 0.45f, 0.48f), true, null, 1f);
            for (int a = 0; a < 360; a += 12)
            {
                var dir = new Vector3(Mathf.Cos(a * Mathf.Deg2Rad), 0, Mathf.Sin(a * Mathf.Deg2Rad));
                Vector3 p = c + dir * 30f;
                p.y = w.Ground(p.x, p.z);
                Shapes.SBlob(t, p + Vector3.up * 0.2f, new Vector3(0.9f, 0.6f, 0.9f), rng.Next(6), 0.25f, Surf.Rock, RockTint, true);
            }
        }

        static void BuildSuna(World w, Transform stat)
        {
            var s = Group("Hidden Sand Village", stat);
            var sand = new Color(0.9f, 0.78f, 0.58f);
            var cliff = new Color(0.82f, 0.68f, 0.5f);
            float h = flats[2].h;
            RingWall(w, s, SUNA, 92f, 24f, 7f, Surf.Rock, cliff, 306f, 8f);

            Vector3 c = new Vector3(SUNA.x, h, SUNA.y);
            Shapes.SCyl(s, c + Vector3.down * 2f, 15f, 22f, Surf.Plaster, sand, true, 1f, 4f);
            Shapes.SDome(s, c + Vector3.up * 19.9f, 15.4f, 0.6f, Surf.Plaster, new Color(0.94f, 0.85f, 0.68f));
            Shapes.Make(PrimitiveType.Cylinder, s, c + new Vector3(0, 23f, -12.6f), new Vector3(4.5f, 0.1f, 4.5f), new Color(0.3f, 0.5f, 0.75f), false, Quaternion.Euler(70, 0, 0));
            for (int i = 0; i < 12; i++)
            {
                float a = i * 30f * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Window(s, c + dir * 15.03f + Vector3.up * 12f, Quaternion.LookRotation(dir), 1.5f, 1.5f);
            }

            var walls = new[] { sand, new Color(0.92f, 0.82f, 0.62f), new Color(0.85f, 0.73f, 0.55f), new Color(0.95f, 0.87f, 0.7f) };
            var placed = new List<Vector2>();
            for (int i = 0; i < 120 && placed.Count < 34; i++)
            {
                float a = R(0, 360) * Mathf.Deg2Rad, r = R(26f, 80f);
                var p2 = SUNA + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 306f)) < 9f) continue;
                if (TooClose(placed, p2, 13f)) continue;
                placed.Add(p2);
                Vector3 bp = w.G(p2.x, p2.y);
                if (rng.NextDouble() < 0.7) DomeHouse(s, bp, R(3.5f, 6f), R(4f, 8f), Pick(walls), Pick(walls) * 1.04f);
                else House(s, bp, R(0, 360), R(7, 10), R(7, 10), R(4, 7), Pick(walls), Pick(walls) * 0.9f, 0);
            }
        }

        static void BuildKiri(World w, Transform stat)
        {
            var k = Group("Hidden Mist Village", stat);
            var walls = new[] { new Color(0.68f, 0.74f, 0.8f), new Color(0.74f, 0.78f, 0.82f), new Color(0.62f, 0.68f, 0.72f), new Color(0.8f, 0.82f, 0.84f) };
            var domes = new[] { new Color(0.5f, 0.68f, 0.72f), new Color(0.45f, 0.62f, 0.56f), new Color(0.55f, 0.6f, 0.72f) };
            float h = flats[3].h;
            Vector3 c = new Vector3(KIRI.x, h, KIRI.y);
            Shapes.SCyl(k, c + Vector3.down * 2f, 13f, 18f, Surf.Plaster, new Color(0.9f, 0.9f, 0.88f), true, 1f, 4f);
            Shapes.SDome(k, c + Vector3.up * 15.9f, 13.4f, 0.55f, Surf.Roof, new Color(0.45f, 0.72f, 0.65f));
            Shapes.SCyl(k, c + Vector3.up * 22f, 1f, 3f, Surf.Metal, MetalTint);
            for (int i = 0; i < 12; i++)
            {
                float a = i * 30f * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                Window(k, c + dir * 13.03f + Vector3.up * 9f, Quaternion.LookRotation(dir), 1.6f, 1.4f);
            }

            var placed = new List<Vector2>();
            for (int i = 0; i < 120 && placed.Count < 30; i++)
            {
                float a = R(0, 360) * Mathf.Deg2Rad, r = R(24f, 76f);
                var p2 = KIRI + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                if (TooClose(placed, p2, 14f)) continue;
                placed.Add(p2);
                Vector3 bp = w.G(p2.x, p2.y);
                if (rng.NextDouble() < 0.5) DomeHouse(k, bp, R(4f, 6f), R(6f, 12f), Pick(walls), Pick(domes));
                else House(k, bp, R(0, 360), R(8, 11), R(8, 11), R(6, 12), Pick(walls), Pick(domes), 0);
            }
            for (int i = 0; i + 1 < placed.Count; i += 3)
            {
                Vector3 a = w.G(placed[i].x, placed[i].y) + Vector3.up * 5f;
                Vector3 b = w.G(placed[i + 1].x, placed[i + 1].y) + Vector3.up * 5f;
                float len = Vector3.Distance(a, b);
                if (len > 28f) continue;
                Shapes.Solid(MeshGen.Cylinder(0.22f, len, 1f, 10, 1.5f), k, a, Mats.Textured(Surf.Metal, MetalTint * 0.8f), false, Quaternion.FromToRotation(Vector3.up, b - a));
            }
        }

        static void BuildTanzaku(World w, Transform stat)
        {
            var t = Group("Tanzaku Town", stat);
            float h = flats[4].h;
            Vector3 c = new Vector3(TANZ.x, h, TANZ.y);
            var white = new Color(0.97f, 0.95f, 0.92f);
            var roof = new Color(0.38f, 0.45f, 0.58f);
            Shapes.SBox(t, c + Vector3.up * 3f, new Vector3(26f, 8f, 26f), Surf.Stone, StoneTint * 0.9f, true, null, 3f);
            float y = 7f;
            float[] sizes = { 18f, 13f, 8f };
            foreach (var sz in sizes)
            {
                Shapes.SBox(t, c + Vector3.up * (y + 3f), new Vector3(sz, 6f, sz), Surf.Plaster, white, true, null, 3f);
                for (int i = 0; i < 4; i++)
                {
                    var rot = Quaternion.Euler(0, i * 90, 0);
                    var dir = rot * Vector3.forward;
                    for (int wi = -1; wi <= 1; wi++)
                        Window(t, c + dir * (sz / 2f + 0.04f) + rot * Vector3.right * wi * sz * 0.28f + Vector3.up * (y + 3.5f), rot, 1.3f, 1.5f);
                }
                Shapes.SBox(t, c + Vector3.up * (y + 6.2f), new Vector3(sz + 4f, 0.4f, sz + 4f), Surf.Roof, roof, true, null, 2f);
                Shapes.SRoof(t, c + Vector3.up * (y + 6.4f), sz + 2f, sz * 0.8f, 3f, roof);
                y += 7.5f;
            }

            var walls = new[] { new Color(0.95f, 0.9f, 0.8f), new Color(0.88f, 0.78f, 0.66f), new Color(0.92f, 0.86f, 0.78f) };
            var roofs = new[] { new Color(0.42f, 0.42f, 0.48f), new Color(0.7f, 0.35f, 0.28f), new Color(0.42f, 0.55f, 0.42f) };
            var placed = new List<Vector2>();
            for (int i = 0; i < 100 && placed.Count < 24; i++)
            {
                float a = R(0, 360) * Mathf.Deg2Rad, r = R(24f, 58f);
                var p2 = TANZ + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                if (TooClose(placed, p2, 12f)) continue;
                placed.Add(p2);
                Vector3 to = new Vector3(TANZ.x - p2.x, 0, TANZ.y - p2.y);
                House(t, w.G(p2.x, p2.y), Quaternion.LookRotation(to).eulerAngles.y, R(7, 10), R(7, 10), R(4.5f, 7), Pick(walls), Pick(roofs), 1 + rng.Next(2));
            }
            for (int i = 0; i < 14; i++)
            {
                float a = i * (360f / 14f) * Mathf.Deg2Rad;
                Vector3 p = w.G(TANZ.x + Mathf.Cos(a) * 19f, TANZ.y + Mathf.Sin(a) * 19f);
                Shapes.SBox(t, p + Vector3.up * 1.2f, new Vector3(0.2f, 2.4f, 0.2f), Surf.Wood, DarkWoodTint, false, null, 1f);
                Shapes.Ball(t, p + Vector3.up * 2.7f, new Vector3(0.7f, 0.9f, 0.7f), new Color(1f, 0.25f, 0.15f), false, null, 1.5f);
            }
        }

        static void BuildFarm(World w, Transform stat)
        {
            var f = Group("Farming Village", stat);
            var thatch = new Color(0.85f, 0.74f, 0.45f);
            var walls = new[] { new Color(0.8f, 0.62f, 0.45f), new Color(0.75f, 0.58f, 0.42f), new Color(0.86f, 0.74f, 0.58f) };
            var placed = new List<Vector2>();
            for (int i = 0; i < 80 && placed.Count < 9; i++)
            {
                float a = R(0, 360) * Mathf.Deg2Rad, r = R(8f, 30f);
                var p2 = FARM + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                if (TooClose(placed, p2, 12f)) continue;
                placed.Add(p2);
                House(f, w.G(p2.x, p2.y), R(0, 360), R(6, 9), R(6, 9), R(3.5f, 5f), Pick(walls), thatch, 1, Surf.Wood);
            }
            for (int fi = 0; fi < 3; fi++)
            {
                Vector2 fc = FARM + new Vector2(-40f + fi * 30f, -38f);
                for (int row = 0; row < 7; row++)
                {
                    Vector3 p = w.G(fc.x, fc.y + row * 2.4f);
                    Shapes.SBox(f, p + Vector3.up * 0.3f, new Vector3(20f, 0.8f, 1f), Surf.Leaves, new Color(0.45f + fi * 0.12f, 0.68f, 0.3f), false, null, 1.5f);
                }
            }
        }

        static void BuildValley(World w, Transform stat)
        {
            var v = Group("Valley of the End", stat);
            var stone = RockTint * 0.95f;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 b = w.G(VALLEY.x + side * 38f, VALLEY.y);
                var t = Group("Statue", v);
                t.position = b;
                t.rotation = Quaternion.Euler(0, side < 0 ? 90f : -90f, 0);
                Shapes.SBox(t, new Vector3(0, 2f, 0), new Vector3(12f, 12f, 12f), Surf.Rock, stone, true, null, 6f);
                Shapes.SBox(t, new Vector3(-2f, 14f, 0), new Vector3(3.5f, 14f, 4f), Surf.Rock, stone, true, null, 6f);
                Shapes.SBox(t, new Vector3(2f, 14f, 0), new Vector3(3.5f, 14f, 4f), Surf.Rock, stone, true, null, 6f);
                Shapes.SBox(t, new Vector3(0, 27f, 0), new Vector3(10f, 14f, 6f), Surf.Rock, stone, true, null, 6f);
                Shapes.SBlob(t, new Vector3(0, 37f, 0), new Vector3(3.3f, 3.6f, 3.3f), 2, 0.08f, Surf.Rock, stone, true);
                Shapes.SBox(t, new Vector3(0, 40.5f, -0.5f), new Vector3(6.6f, 2f, 6.6f), Surf.Rock, stone * 0.9f, true, null, 6f);
                Shapes.SBox(t, new Vector3(0, 30f, 4.5f), new Vector3(2.2f, 9f, 2.2f), Surf.Rock, stone, true, Quaternion.Euler(-20, 0, 0), 6f);
                Shapes.SBox(t, new Vector3(-6f, 26f, 0), new Vector3(2.5f, 12f, 2.5f), Surf.Rock, stone, true, null, 6f);
            }
        }

        static void BuildCamps(World w, Transform stat)
        {
            var tentCols = new[] { new Color(0.62f, 0.56f, 0.42f), new Color(0.5f, 0.55f, 0.4f), new Color(0.68f, 0.5f, 0.36f) };
            foreach (var c in w.camps)
            {
                var g = Group(c.name, stat);
                Vector3 p = w.G(c.pos.x, c.pos.z);
                c.pos = p;
                bool akatsuki = c.name.Contains("Akatsuki");

                // Campfire
                for (int i = 0; i < 4; i++)
                    Shapes.Solid(MeshGen.Cylinder(0.15f, 1.8f, 1f, 8, 1f), g, p + Quaternion.Euler(0, i * 45f, 0) * new Vector3(-0.9f, 0.15f, 0), Mats.Textured(Surf.Bark, WoodTint * 0.7f), false, Quaternion.Euler(0, i * 45f, -90f));
                for (int i = 0; i < 8; i++)
                {
                    float a = i * 45f * Mathf.Deg2Rad;
                    Shapes.SBlob(g, p + new Vector3(Mathf.Cos(a), 0.1f, Mathf.Sin(a)) * 1.4f, Vector3.one * 0.35f, i % 6, 0.3f, Surf.Rock, RockTint * 0.8f);
                }
                Shapes.Ball(g, p + new Vector3(0, 0.6f, 0), new Vector3(0.9f, 1.1f, 0.9f), new Color(1f, 0.5f, 0.1f), false, null, 3f);
                var lgo = new GameObject("Fire Light");
                lgo.transform.SetParent(g);
                lgo.transform.position = p + Vector3.up * 1.5f;
                var l = lgo.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.6f, 0.3f);
                l.range = 14f;
                l.intensity = 3f;

                if (akatsuki)
                {
                    for (int i = 0; i < 9; i++)
                    {
                        float a = (i * 40f + 20f) * Mathf.Deg2Rad;
                        Vector3 rp = p + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 16f;
                        rp.y = w.Ground(rp.x, rp.z);
                        Shapes.SBlob(g, rp + Vector3.up * 4f, new Vector3(R(4, 6), R(7, 10), R(4, 6)), rng.Next(6), 0.3f, Surf.Rock, new Color(0.45f, 0.42f, 0.42f), true, Quaternion.Euler(0, R(0, 360), 0));
                    }
                    Shapes.SBox(g, p + new Vector3(0, 4f, 10f), new Vector3(5f, 7f, 0.2f), Surf.Cloth, new Color(0.1f, 0.1f, 0.12f), false, null, 1f);
                    Shapes.Ball(g, p + new Vector3(0, 4.5f, 9.85f), new Vector3(2.6f, 1.3f, 0.1f), new Color(0.85f, 0.1f, 0.1f), false);
                    continue;
                }

                for (int i = 0; i < 3; i++)
                {
                    float a = (i * 120f + R(-20, 20)) * Mathf.Deg2Rad;
                    Vector3 tp = p + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * 8f;
                    tp.y = w.Ground(tp.x, tp.z);
                    Shapes.Solid(MeshGen.Prism(new Vector3(4f, 3f, 5f), 1.5f), g, tp, Mats.Textured(Surf.Cloth, Pick(tentCols)), true, Quaternion.Euler(0, a * Mathf.Rad2Deg, 0));
                }
                for (int i = 0; i < 4; i++)
                {
                    Vector3 cp = p + new Vector3(R(-10, 10), 0, R(-10, 10));
                    if ((cp - p).Flat().magnitude < 3f) continue;
                    cp.y = w.Ground(cp.x, cp.z);
                    float s = R(0.8f, 1.2f);
                    Shapes.SBox(g, cp + Vector3.up * s / 2f, Vector3.one * s, Surf.Wood, WoodTint, true, Quaternion.Euler(0, R(0, 90), 0), 1f);
                }
            }
        }

        static void BuildNature(World w, Transform stat)
        {
            var trees = Group("Trees", stat);
            var rocks = Group("Rocks", stat);
            int placedTrees = 0;
            for (int i = 0; i < 12000 && placedTrees < 1300; i++)
            {
                float x = R(20, S - 20), z = R(20, S - 20);
                float forest = ForestMask(x, z);
                if (rng.NextDouble() > (0.06 + forest * 0.6)) continue;
                if (!Free(w, x, z, 8f)) continue;
                if (DesertMask(x, z) > 0.3f) continue;
                float h = w.Ground(x, z);
                bool pine = h > 50f || rng.NextDouble() < 0.25;
                Tree(trees, new Vector3(x, h - 0.2f, z), R(0.8f, 1.6f), pine);
                placedTrees++;
            }

            var rockCols = new[] { RockTint, new Color(0.62f, 0.6f, 0.56f), new Color(0.75f, 0.72f, 0.66f) };
            for (int i = 0; i < 260; i++)
            {
                float x = R(20, S - 20), z = R(20, S - 20);
                if (!Free(w, x, z, 4f)) continue;
                float s = R(0.8f, 3f);
                var col = DesertMask(x, z) > 0.4f ? new Color(0.85f, 0.7f, 0.5f) : Pick(rockCols);
                Shapes.SBlob(rocks, new Vector3(x, w.Ground(x, z) + s * 0.1f, z), new Vector3(s * R(0.9f, 1.4f), s * R(0.5f, 0.9f), s), rng.Next(6), 0.32f, Surf.Rock, col, true, Quaternion.Euler(R(0, 20), R(0, 360), 0));
            }

            var bushCols = new[] { new Color(0.4f, 0.62f, 0.3f), new Color(0.46f, 0.66f, 0.32f), new Color(0.34f, 0.55f, 0.26f) };
            for (int i = 0; i < 500; i++)
            {
                float x = R(20, S - 20), z = R(20, S - 20);
                if (!Free(w, x, z, 2f) || DesertMask(x, z) > 0.3f) continue;
                float s = R(0.5f, 1.1f);
                Shapes.SBlob(trees, new Vector3(x, w.Ground(x, z) + s * 0.25f, z), new Vector3(s * 1.4f, s, s * 1.4f), rng.Next(6), 0.25f, Surf.Leaves, Pick(bushCols));
            }
        }

        static bool Free(World w, float x, float z, float pathClear)
        {
            var p = new Vector2(x, z);
            foreach (var f in flats) if (Vector2.Distance(p, f.c) < f.r + 8f) return false;
            if (DistToLines(x, z, paths) < pathClear) return false;
            if (Mathf.Abs(x - KON.x) < 130f && z > KON.y + 100f && z < KON.y + 170f) return false;
            float h = w.Ground(x, z);
            if (h < Water + 1.2f) return false;
            float st = w.terrain.terrainData.GetSteepness(x / S, z / S);
            return st < 32f;
        }

        static bool TooClose(List<Vector2> placed, Vector2 p, float min)
        {
            foreach (var q in placed) if (Vector2.Distance(p, q) < min) return true;
            return false;
        }
    }
}
