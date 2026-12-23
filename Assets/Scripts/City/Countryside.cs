using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Frefe.City
{
    // The island around the city: a Unity Terrain with sea all round, beaches, rolling farmland,
    // forests, mountains in the north-west, a dirt-road network out of the city, farms with barns,
    // and the baked map texture the minimap and pause-menu map draw from.
    public class Countryside
    {
        public const float Size = 4096f;           // terrain is Size x Size, centred on the city
        public const float BaseY = -60f;           // lowest seabed
        public const float HeightRange = 440f;
        const int HeightRes = 1025, SplatRes = 1024, DetailRes = 1024, MapRes = 2048;
        const float RoadHalfWidth = 4f;

        // Terrain layer order in CityMaterials.terrainLayers.
        const int Grass = 0, Dry = 1, Rock = 2, Sand = 3, Dirt = 4, Farm = 5, LayerCount = 6;

        static readonly string[] FarmRoadNames = { "Barn Ln", "Orchard Ln", "Mill Rd", "Cedar Ln", "Haystack Rd", "Willow Ln", "Granary Rd", "Meadow Ln", "Clover Rd", "Silo Ln" };

        public Texture2D MapTexture { get; private set; }

        readonly CityGenerator city;
        readonly CityMaterials m;
        readonly CityPrefabs prefabs;
        readonly System.Random rng;
        readonly float half;

        float[,] heights;      // world metres, [z, x] at HeightRes
        float[,,] splat;       // [z, x, layer] at SplatRes
        readonly List<(List<Vector2> pts, string name)> roads = new();
        readonly List<(Rect area, Vector2 barn)> farms = new();

        public Countryside(CityGenerator city, CityMaterials materials, CityPrefabs prefabs, int seed)
        {
            this.city = city;
            m = materials;
            this.prefabs = prefabs;
            rng = new System.Random(seed * 7919 + 17);
            half = city.Half;
        }

        float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        // ---------------------------------------------------------------- shape of the island

        static float Fbm(float x, float z, int octaves)
        {
            float sum = 0, amp = 0.5f, norm = 0, f = 1;
            for (int o = 0; o < octaves; o++)
            {
                sum += Mathf.PerlinNoise(x * f + o * 31.7f, z * f + o * 17.3f) * amp;
                norm += amp; amp *= 0.5f; f *= 2.03f;
            }
            return sum / norm;
        }

        static float Ridged(float x, float z, int octaves)
        {
            float sum = 0, amp = 0.5f, norm = 0, f = 1;
            for (int o = 0; o < octaves; o++)
            {
                float n = 1f - Mathf.Abs(Mathf.PerlinNoise(x * f + o * 13.1f, z * f + o * 7.9f) * 2f - 1f);
                sum += n * n * amp;
                norm += amp; amp *= 0.5f; f *= 2.1f;
            }
            return sum / norm;
        }

        float CityDistance(float x, float z)
        {
            float dx = Mathf.Max(0, Mathf.Abs(x) - half), dz = Mathf.Max(0, Mathf.Abs(z) - half);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        public static float MountainMask(float x, float z)
        {
            float a = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(950f, 150f, Vector2.Distance(new Vector2(x, z), new Vector2(-1050f, 950f))));
            float b = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(700f, 150f, Vector2.Distance(new Vector2(x, z), new Vector2(750f, 1250f)))) * 0.55f;
            return Mathf.Max(a, b);
        }

        public static float ForestDensity(float x, float z) =>
            Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.5f, 0.68f, Fbm(x * 0.0032f + 100f, z * 0.0032f + 200f, 3)));

        float Coast(float angle)
        {
            float c = Mathf.Cos(angle), s = Mathf.Sin(angle);
            return 1650f - 720f * Mathf.Pow(Mathf.Max(0, c), 4) + (Fbm(c * 1.4f + 5f, s * 1.4f + 9f, 4) - 0.5f) * 520f;
        }

        // Height in world metres before roads are cut in.
        float RawHeight(float x, float z)
        {
            if (Mathf.Abs(x) < half && Mathf.Abs(z) < half) return -0.3f;

            float wx = x + (Mathf.PerlinNoise(x * 0.0007f + 11f, z * 0.0007f + 3f) - 0.5f) * 500f;
            float wz = z + (Mathf.PerlinNoise(x * 0.0007f + 41f, z * 0.0007f + 23f) - 0.5f) * 500f;
            float r = Mathf.Sqrt(wx * wx + wz * wz);
            float land = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Coast(Mathf.Atan2(wz, wx)) + 140f, Coast(Mathf.Atan2(wz, wx)) - 180f, r));

            float rolling = 2f + Fbm(x * 0.0016f, z * 0.0016f, 4) * 30f;
            float mountains = Mathf.Pow(Ridged(x * 0.0011f + 40f, z * 0.0011f + 40f, 5), 1.6f) * 340f * MountainMask(x, z);
            float h = (rolling + mountains) * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(30f, 420f, CityDistance(x, z)));

            // Land drops to a beach band just above sea level, then to the seabed.
            if (land > 0.5f) return Mathf.Lerp(0.6f, h + 0.6f, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.5f, 0.92f, land)));
            return Mathf.Lerp(-38f, 0.6f, Mathf.SmoothStep(0, 1, land * 2f));
        }

        public float HeightAt(float x, float z)
        {
            if (heights == null) return RawHeight(x, z);
            float fx = Mathf.Clamp((x + Size / 2) / Size * (HeightRes - 1), 0, HeightRes - 1.001f);
            float fz = Mathf.Clamp((z + Size / 2) / Size * (HeightRes - 1), 0, HeightRes - 1.001f);
            int ix = (int)fx, iz = (int)fz;
            float tx = fx - ix, tz = fz - iz;
            return Mathf.Lerp(Mathf.Lerp(heights[iz, ix], heights[iz, ix + 1], tx), Mathf.Lerp(heights[iz + 1, ix], heights[iz + 1, ix + 1], tx), tz);
        }

        Vector3 NormalAt(float x, float z)
        {
            const float e = 4f;
            return new Vector3(HeightAt(x - e, z) - HeightAt(x + e, z), 2 * e, HeightAt(x, z - e) - HeightAt(x, z + e)).normalized;
        }

        // ---------------------------------------------------------------- build

        public void Build(Transform parent, ChunkedMeshes mapMeshes, float mapY, List<(Rect r, Color c)> cityMap)
        {
            heights = new float[HeightRes, HeightRes];
            for (int z = 0; z < HeightRes; z++)
            for (int x = 0; x < HeightRes; x++)
                heights[z, x] = RawHeight(-Size / 2 + x * Size / (HeightRes - 1), -Size / 2 + z * Size / (HeightRes - 1));

            PlanRoads();
            PlanFarms();
            CutRoads();
            PaintSplat();

            var terrain = CreateTerrain(parent);
            BuildFarms(parent);
            BuildOcean(parent);
            BakeMap(cityMap);
            BuildMapOverlay(mapMeshes, mapY);
            terrain.Flush();
        }

        // ---------------------------------------------------------------- roads

        List<Vector2> Path(Vector2 from, Vector2 to, float wobble)
        {
            var pts = new List<Vector2>();
            float len = Vector2.Distance(from, to);
            int n = Mathf.Max(2, Mathf.CeilToInt(len / 24f));
            var dir = (to - from).normalized;
            var perp = new Vector2(-dir.y, dir.x);
            float seed = Rand(0, 1000);
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                float off = (Mathf.PerlinNoise(t * len * 0.004f + seed, seed) - 0.5f) * 2f * wobble * Mathf.Sin(t * Mathf.PI);
                pts.Add(Vector2.Lerp(from, to, t) + perp * off);
            }
            return pts;
        }

        float CoastDistance(float angle)
        {
            var d = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            for (float r = half + 50f; r < Size / 2; r += 20f)
                if (RawHeight(d.x * r, d.y * r) < 1.5f) return r;
            return Size / 2;
        }

        void PlanRoads()
        {
            // A loop road around the city, inside the coast.
            const int ringPts = 96;
            var ring = new List<Vector2>();
            float wobbleSeed = Rand(0, 100);
            for (int i = 0; i <= ringPts; i++)
            {
                float a = i % ringPts / (float)ringPts * Mathf.PI * 2f;
                float r = Mathf.Clamp(CoastDistance(a) - 240f, half + 260f, 1100f);
                r += (Mathf.PerlinNoise(Mathf.Cos(a) * 2f + wobbleSeed, Mathf.Sin(a) * 2f) - 0.5f) * 80f;
                ring.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
            }
            roads.Add((ring, "County Loop"));

            Vector2 RingAt(float angle)
            {
                int i = Mathf.RoundToInt(Mathf.Repeat(angle, Mathf.PI * 2f) / (Mathf.PI * 2f) * ringPts) % ringPts;
                return ring[i];
            }

            // Exits from the middle of each side of the city out to the loop.
            roads.Add((Path(new Vector2(half, 0), RingAt(0f), 40f), "Harbor Rd"));
            roads.Add((Path(new Vector2(0, half), RingAt(Mathf.PI / 2), 40f), "Northgate Rd"));
            roads.Add((Path(new Vector2(-half, 0), RingAt(Mathf.PI), 40f), "West End Rd"));
            roads.Add((Path(new Vector2(0, -half), RingAt(Mathf.PI * 1.5f), 40f), "Southside Rd"));

            // Up into the mountains, and down to the beach.
            var summitFrom = RingAt(Mathf.Atan2(950f, -1050f));
            var summit = new Vector2(-1050f, 950f);
            var trail = Path(summitFrom, Vector2.Lerp(summitFrom, summit, 0.85f), 120f);
            trail.RemoveAll(p => RawHeight(p.x, p.y) > 220f);
            if (trail.Count > 2) roads.Add((trail, "Summit Trail"));
            var beachFrom = RingAt(0.35f);
            var beach = beachFrom + beachFrom.normalized * (CoastDistance(0.35f) - beachFrom.magnitude - 25f);
            roads.Add((Path(beachFrom, beach, 30f), "Beach Track"));
        }

        void PlanFarms()
        {
            var ring = roads[0].pts;
            int count = 9;
            for (int k = 0; k < count; k++)
            {
                for (int attempt = 0; attempt < 12; attempt++)
                {
                    var p = ring[rng.Next(ring.Count - 1)];
                    var outward = p.normalized;
                    var site = p + outward * Rand(-170f, 220f);
                    float h = RawHeight(site.x, site.y);
                    if (h < 4f || h > 60f || MountainMask(site.x, site.y) > 0.25f || CityDistance(site.x, site.y) < 200f) continue;
                    var size = new Vector2(Rand(110f, 190f), Rand(110f, 190f));
                    var area = new Rect(site - size / 2, size);
                    bool overlaps = farms.Exists(f => f.area.Overlaps(new Rect(area.position - Vector2.one * 30f, area.size + Vector2.one * 60f)));
                    if (overlaps) continue;
                    var barn = area.center + new Vector2(Rand(-0.25f, 0.25f) * size.x, Rand(-0.25f, 0.25f) * size.y);
                    farms.Add((area, barn));
                    roads.Add((Path(p, barn, 25f), FarmRoadNames[k % FarmRoadNames.Length]));
                    break;
                }
            }
        }

        // Visits every texel of a res x res grid within `radius` of segment a-b, passing its distance.
        static void Raster(Vector2 a, Vector2 b, float radius, int res, bool centered, Action<int, int, float> visit)
        {
            float step = centered ? Size / res : Size / (res - 1);
            float off = centered ? 0.5f : 0f;
            int x0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.x, b.x) - radius + Size / 2) / step - off));
            int x1 = Mathf.Min(res - 1, Mathf.CeilToInt((Mathf.Max(a.x, b.x) + radius + Size / 2) / step - off));
            int z0 = Mathf.Max(0, Mathf.FloorToInt((Mathf.Min(a.y, b.y) - radius + Size / 2) / step - off));
            int z1 = Mathf.Min(res - 1, Mathf.CeilToInt((Mathf.Max(a.y, b.y) + radius + Size / 2) / step - off));
            var ab = b - a;
            float len2 = Mathf.Max(ab.sqrMagnitude, 1e-4f);
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++)
            {
                var p = new Vector2(-Size / 2 + (x + off) * step, -Size / 2 + (z + off) * step);
                float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                float d = Vector2.Distance(p, a + ab * t);
                if (d <= radius) visit(x, z, d);
            }
        }

        void CutRoads()
        {
            // Roads follow a smoothed version of the ground so they don't climb every bump.
            foreach (var (pts, _) in roads)
            {
                var raw = pts.ConvertAll(p => Mathf.Max(0.8f, HeightAt(p.x, p.y)));
                var level = new float[raw.Count];
                for (int i = 0; i < raw.Count; i++)
                {
                    float sum = 0; int n = 0;
                    for (int k = -3; k <= 3; k++) { int j = Mathf.Clamp(i + k, 0, raw.Count - 1); sum += raw[j]; n++; }
                    level[i] = sum / n;
                }
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    var a = pts[i]; var b = pts[i + 1];
                    float ha = level[i], hb = level[i + 1];
                    Raster(a, b, RoadHalfWidth + 9f, HeightRes, false, (x, z, d) =>
                    {
                        var p = new Vector2(-Size / 2 + x * Size / (HeightRes - 1), -Size / 2 + z * Size / (HeightRes - 1));
                        if (Mathf.Abs(p.x) < half + 4f && Mathf.Abs(p.y) < half + 4f) return;
                        float t = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / Mathf.Max((b - a).sqrMagnitude, 1e-4f));
                        float w = 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(RoadHalfWidth + 1f, RoadHalfWidth + 9f, d));
                        heights[z, x] = Mathf.Lerp(heights[z, x], Mathf.Lerp(ha, hb, t), w);
                    });
                }
            }
        }

        // ---------------------------------------------------------------- texturing

        void PaintSplat()
        {
            splat = new float[SplatRes, SplatRes, LayerCount];
            float step = Size / SplatRes;
            for (int z = 0; z < SplatRes; z++)
            for (int x = 0; x < SplatRes; x++)
            {
                float wx = -Size / 2 + (x + 0.5f) * step, wz = -Size / 2 + (z + 0.5f) * step;
                float h = HeightAt(wx, wz);
                float slope = Vector3.Angle(NormalAt(wx, wz), Vector3.up);
                float n = Mathf.PerlinNoise(wx * 0.01f + 3f, wz * 0.01f + 7f);

                // Low ground near the city is flattened, not coast, so only call it beach well away from town.
                float sand = (1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.6f, 3.2f + n, h))) * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(380f, 470f, CityDistance(wx, wz)));
                float rock = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(26f, 38f, slope)) + Mathf.SmoothStep(0, 1, Mathf.InverseLerp(190f, 260f, h));
                float dry = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.45f, 0.7f, n)) * 0.7f + Mathf.SmoothStep(0, 1, Mathf.InverseLerp(60f, 140f, h));
                rock = Mathf.Clamp01(rock); dry = Mathf.Clamp01(dry) * (1 - rock);
                float grass = Mathf.Clamp01(1f - rock - dry);
                splat[z, x, Grass] = grass * (1 - sand);
                splat[z, x, Dry] = dry * (1 - sand);
                splat[z, x, Rock] = rock * (1 - sand);
                splat[z, x, Sand] = sand;
            }

            foreach (var (area, _) in farms)
            {
                int x0 = Mathf.FloorToInt((area.xMin + Size / 2) / step), x1 = Mathf.CeilToInt((area.xMax + Size / 2) / step);
                int z0 = Mathf.FloorToInt((area.yMin + Size / 2) / step), z1 = Mathf.CeilToInt((area.yMax + Size / 2) / step);
                for (int z = Mathf.Max(0, z0); z < Mathf.Min(SplatRes, z1); z++)
                for (int x = Mathf.Max(0, x0); x < Mathf.Min(SplatRes, x1); x++)
                    SetLayer(x, z, Farm, 1f);
            }

            foreach (var (pts, _) in roads)
                for (int i = 0; i + 1 < pts.Count; i++)
                    Raster(pts[i], pts[i + 1], RoadHalfWidth + 2f, SplatRes, true, (x, z, d) =>
                        SetLayer(x, z, Dirt, 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(RoadHalfWidth - 1f, RoadHalfWidth + 2f, d))));
        }

        void SetLayer(int x, int z, int layer, float w)
        {
            if (w <= splat[z, x, layer]) return;
            float rest = 0;
            for (int l = 0; l < LayerCount; l++) if (l != layer) rest += splat[z, x, l];
            float scale = rest > 0 ? (1 - w) / rest : 0;
            for (int l = 0; l < LayerCount; l++) splat[z, x, l] = l == layer ? w : splat[z, x, l] * scale;
        }

        float Layer(float wx, float wz, int layer)
        {
            int x = Mathf.Clamp((int)((wx + Size / 2) / Size * SplatRes), 0, SplatRes - 1);
            int z = Mathf.Clamp((int)((wz + Size / 2) / Size * SplatRes), 0, SplatRes - 1);
            return splat[z, x, layer];
        }

        // ---------------------------------------------------------------- terrain object

        Terrain CreateTerrain(Transform parent)
        {
            var td = new TerrainData { heightmapResolution = HeightRes };
            td.size = new Vector3(Size, HeightRange, Size);
            var norm = new float[HeightRes, HeightRes];
            for (int z = 0; z < HeightRes; z++)
            for (int x = 0; x < HeightRes; x++)
                norm[z, x] = Mathf.Clamp01((heights[z, x] - BaseY) / HeightRange);
            td.SetHeights(0, 0, norm);

            td.alphamapResolution = SplatRes;
            td.terrainLayers = m.terrainLayers;
            td.SetAlphamaps(0, 0, splat);

            PlantTrees(td);
            PlantGrass(td);

            var go = Terrain.CreateTerrainGameObject(td);
            go.name = "Island";
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(-Size / 2, BaseY, -Size / 2);
            var t = go.GetComponent<Terrain>();
            t.materialTemplate = m.terrainMaterial;
            // Not instanced: the build strips the instanced terrain variants because no terrain exists at build time.
            t.drawInstanced = false;
            t.heightmapPixelError = 3f;
            t.basemapDistance = 1500f;
            t.treeDistance = 1600f;
            t.treeBillboardDistance = 5000f;
            t.detailObjectDistance = 140f;
            t.detailObjectDensity = 1f;
            t.shadowCastingMode = ShadowCastingMode.On;
            t.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            return t;
        }

        void PlantTrees(TerrainData td)
        {
            var trees = m.forestTrees;
            if (trees == null || trees.Length == 0) return;
            td.treePrototypes = Array.ConvertAll(trees, p => new TreePrototype { prefab = p });
            var list = new List<TreeInstance>();
            const float step = 9f;
            for (float z = -Size / 2 + step; z < Size / 2; z += step)
            for (float x = -Size / 2 + step; x < Size / 2; x += step)
            {
                float px = x + Rand(-step, step) * 0.45f, pz = z + Rand(-step, step) * 0.45f;
                float h = HeightAt(px, pz);
                if (h < 3f || CityDistance(px, pz) < 60f) continue;
                float density = ForestDensity(px, pz) * 0.75f + MountainMask(px, pz) * 0.25f * (h < 230f ? 1 : 0) + 0.012f;
                if (rng.NextDouble() > density) continue;
                if (Vector3.Angle(NormalAt(px, pz), Vector3.up) > 38f) continue;
                if (Layer(px, pz, Dirt) > 0.05f || Layer(px, pz, Farm) > 0.05f) continue;
                // Pines up high and in dense forest, round trees in the lowlands.
                int proto = h > 70f || ForestDensity(px, pz) > 0.8f ? rng.Next(Mathf.Min(2, trees.Length)) : trees.Length - 1;
                float s = Rand(0.75f, 1.35f);
                list.Add(new TreeInstance
                {
                    position = new Vector3((px + Size / 2) / Size, 0, (pz + Size / 2) / Size),
                    prototypeIndex = proto,
                    widthScale = s, heightScale = s * Rand(0.9f, 1.15f),
                    rotation = Rand(0, Mathf.PI * 2f),
                    color = Color.Lerp(Color.white, new Color(0.85f, 0.9f, 0.8f), Rand(0, 1)),
                    lightmapColor = Color.white,
                });
            }
            td.SetTreeInstances(list.ToArray(), true);
        }

        void PlantGrass(TerrainData td)
        {
            if (!m.grassTuft) return;
            td.SetDetailResolution(DetailRes, 32);
            td.detailPrototypes = new[]
            {
                new DetailPrototype
                {
                    usePrototypeMesh = true, prototype = m.grassTuft, useInstancing = true,
                    renderMode = DetailRenderMode.VertexLit,
                    minWidth = 0.7f, maxWidth = 1.1f, minHeight = 0.45f, maxHeight = 0.95f, noiseSpread = 0.2f,
                },
            };
            var layer = new int[DetailRes, DetailRes];
            float step = Size / DetailRes;
            for (int z = 0; z < DetailRes; z++)
            for (int x = 0; x < DetailRes; x++)
            {
                float wx = -Size / 2 + (x + 0.5f) * step, wz = -Size / 2 + (z + 0.5f) * step;
                if (CityDistance(wx, wz) < 20f) continue;
                float g = Layer(wx, wz, Grass) + Layer(wx, wz, Dry) * 0.6f - Layer(wx, wz, Dirt) * 2f;
                float n = Mathf.PerlinNoise(wx * 0.05f, wz * 0.05f);
                layer[z, x] = Mathf.Clamp(Mathf.RoundToInt(g * (0.5f + n * 4f)), 0, 5);
            }
            td.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);   // values are tufts per cell, not coverage
            td.SetDetailLayer(0, 0, 0, layer);
        }

        // ---------------------------------------------------------------- farms and sea

        void BuildFarms(Transform parent)
        {
            var props = new ChunkedMeshes(800f);
            var root = new GameObject("Farms").transform;
            root.SetParent(parent, false);
            foreach (var (_, barn) in farms)
            {
                float y = HeightAt(barn.x, barn.y) - 0.2f;
                float yaw = Rand(0, 4) * 90f;
                var rot = Quaternion.Euler(0, yaw, 0);
                var pos = new Vector3(barn.x, y, barn.y);
                var m4 = Matrix4x4.TRS(pos, rot, Vector3.one);
                const float w = 12f, len = 20f, wall = 6f, ridge = 4.5f;
                props.Get(m.barnRed, pos).Box(m4, new Vector3(0, wall / 2, 0), new Vector3(w, wall, len), 3f);
                var roof = props.Get(m.barnRoof, pos);
                // Two roof slopes and the gable ends.
                // Each slope runs from its eave up to the ridge; the run direction is picked so the face points out.
                const float eave = 0.4f;
                var leftUp = new Vector3(w / 2 + eave, ridge, 0);
                roof.Face(m4, new Vector3(-w / 2 - eave, wall, len / 2 + eave), new Vector3(0, 0, -len - 2 * eave), leftUp, Vector2.zero, new Vector2(len / 3f, 2f));
                var rightUp = new Vector3(-w / 2 - eave, ridge, 0);
                roof.Face(m4, new Vector3(w / 2 + eave, wall, -len / 2 - eave), new Vector3(0, 0, len + 2 * eave), rightUp, Vector2.zero, new Vector2(len / 3f, 2f));
                var red = props.Get(m.barnRed, pos);
                foreach (var zEnd in new[] { -len / 2, len / 2 })
                {
                    var a = m4.MultiplyPoint3x4(new Vector3(-w / 2, wall, zEnd));
                    var b = m4.MultiplyPoint3x4(new Vector3(w / 2, wall, zEnd));
                    var c = m4.MultiplyPoint3x4(new Vector3(0, wall + ridge, zEnd));
                    if (zEnd < 0) red.Triangle(a, c, b, Vector2.zero, new Vector2(0.5f, 1), Vector2.right);
                    else red.Triangle(b, c, a, Vector2.zero, new Vector2(0.5f, 1), Vector2.right);
                }
                var silo = pos + rot * new Vector3(w / 2 + 5f, 0, -len / 4);
                props.Get(m.silo, pos).Cylinder(Matrix4x4.Translate(silo), 3f, 3f, 14f, 16, 4f);
                props.Get(m.barnRoof, pos).Cylinder(Matrix4x4.Translate(silo + Vector3.up * 14f), 3.1f, 0.2f, 2.5f, 16, 4f);

                var col = new GameObject("Barn").AddComponent<BoxCollider>();
                col.transform.SetParent(root, false);
                col.transform.SetPositionAndRotation(pos + Vector3.up * (wall + ridge) / 2, rot);
                col.size = new Vector3(w, wall + ridge, len);
                var sc = new GameObject("Silo").AddComponent<CapsuleCollider>();
                sc.transform.SetParent(root, false);
                sc.transform.position = silo + Vector3.up * 8f;
                sc.radius = 3f; sc.height = 16f;
            }
            props.Build(root, 0, false);
        }

        void BuildOcean(Transform parent)
        {
            // Big ring of water around the island; skips the city so it can't flicker through the streets.
            const float far = 9000f;
            float c = half + 60f;
            var b = new MeshBuilder();
            b.Flat(-far, far, c, far, 0f, 1f);
            b.Flat(-far, far, -far, -c, 0f, 1f);
            b.Flat(-far, -c, -c, c, 0f, 1f);
            b.Flat(c, far, -c, c, 0f, 1f);
            var go = new GameObject("Ocean");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = b.ToMesh("Ocean");
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m.water;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ---------------------------------------------------------------- maps

        static readonly Color Deep = new(0.16f, 0.3f, 0.43f), Shallow = new(0.3f, 0.52f, 0.6f);
        static readonly Color SandCol = new(0.82f, 0.76f, 0.58f), Low = new(0.45f, 0.56f, 0.36f), High = new(0.58f, 0.55f, 0.43f), Peak = new(0.68f, 0.66f, 0.63f);
        static readonly Color ForestCol = new(0.26f, 0.4f, 0.25f), FieldCol = new(0.66f, 0.63f, 0.4f), DirtCol = new(0.78f, 0.66f, 0.47f);

        void BakeMap(List<(Rect r, Color c)> cityMap)
        {
            var px = new Color32[MapRes * MapRes];
            float step = Size / MapRes;
            var sun = new Vector3(-0.6f, 0.7f, 0.4f).normalized;
            for (int z = 0; z < MapRes; z++)
            for (int x = 0; x < MapRes; x++)
            {
                float wx = -Size / 2 + (x + 0.5f) * step, wz = -Size / 2 + (z + 0.5f) * step;
                float h = HeightAt(wx, wz);
                Color c;
                if (h < 0.2f) c = Color.Lerp(Shallow, Deep, Mathf.InverseLerp(0f, 25f, -h));
                else
                {
                    if (h < 2.4f && CityDistance(wx, wz) > 430f) c = SandCol;
                    else c = h < 120f ? Color.Lerp(Low, High, h / 120f) : Color.Lerp(High, Peak, Mathf.InverseLerp(120f, 300f, h));
                    if (c != SandCol) c = Color.Lerp(c, ForestCol, ForestDensity(wx, wz) * 0.8f);
                    float farm = Layer(wx, wz, Farm);
                    if (farm > 0.5f) c = Color.Lerp(FieldCol, FieldCol * 0.85f, Mathf.Repeat(wx / 8f, 1f) < 0.5f ? 0 : 1);
                    // Hill shading
                    float shade = Vector3.Dot(NormalAt(wx, wz), sun);
                    c *= Mathf.Lerp(0.75f, 1.15f, shade);
                    if (Layer(wx, wz, Dirt) > 0.4f) c = DirtCol;
                }
                c.a = 1;
                px[z * MapRes + x] = c;
            }
            // City on top, in the order it was drawn.
            foreach (var (r, col) in cityMap)
            {
                int x0 = Mathf.Max(0, Mathf.FloorToInt((r.xMin + Size / 2) / step)), x1 = Mathf.Min(MapRes - 1, Mathf.CeilToInt((r.xMax + Size / 2) / step));
                int z0 = Mathf.Max(0, Mathf.FloorToInt((r.yMin + Size / 2) / step)), z1 = Mathf.Min(MapRes - 1, Mathf.CeilToInt((r.yMax + Size / 2) / step));
                for (int z = z0; z < z1; z++)
                for (int x = x0; x < x1; x++)
                    px[z * MapRes + x] = col;
            }
            MapTexture = new Texture2D(MapRes, MapRes, TextureFormat.RGBA32, true) { name = "WorldMap", wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            MapTexture.SetPixels32(px);
            MapTexture.Apply(true, true);
        }

        void BuildMapOverlay(ChunkedMeshes map, float y)
        {
            var terrainMat = new Material(m.mapLand) { name = "MapTerrain" };
            terrainMat.SetTexture("_BaseMap", MapTexture);
            terrainMat.SetColor("_BaseColor", Color.white);
            var b = map.Get(terrainMat, Vector3.zero);
            b.Face(new Vector3(-Size / 2, y - 0.05f, -Size / 2), new Vector3(Size, 0, 0), new Vector3(0, 0, Size), Vector2.zero, Vector2.one);
            // Dirt roads as crisp strips on top of the texture.
            var dirt = new Material(m.mapLand) { name = "MapDirt" };
            dirt.SetColor("_BaseColor", DirtCol);
            foreach (var (pts, _) in roads)
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    var a = pts[i]; var bb = pts[i + 1];
                    var d = (bb - a).normalized; var n = new Vector2(-d.y, d.x) * RoadHalfWidth;
                    var o = new Vector3(a.x - n.x, y + 0.02f, a.y - n.y);
                    var right = new Vector3(2 * n.x, 0, 2 * n.y);
                    var fwd = new Vector3(bb.x - a.x + d.x * 2f, 0, bb.y - a.y + d.y * 2f);
                    // Up-facing quad: choose order so the normal points up.
                    if (Vector3.Cross(fwd, right).y > 0) map.Get(dirt, Vector3.zero).Face(o, right, fwd, Vector2.zero, Vector2.one);
                    else map.Get(dirt, Vector3.zero).Face(o + right, -right, fwd, Vector2.zero, Vector2.one);
                }
        }

        // ---------------------------------------------------------------- HUD info

        public void Describe(Vector3 p, out string street, out string area)
        {
            float h = HeightAt(p.x, p.z);
            var q = new Vector2(p.x, p.z);
            if (h < 0.2f) area = "Frefe Bay";
            else if (h < 2.6f && CityDistance(p.x, p.z) > 430f) area = "Frefe Beach";
            else if (MountainMask(p.x, p.z) > 0.35f && h > 60f) area = "Mount Frefe";
            else if (farms.Exists(f => f.area.Contains(q))) area = "Harvest Farms";
            else if (ForestDensity(p.x, p.z) > 0.6f) area = "Pine Forest";
            else area = "Countryside";

            street = null;
            float best = 18f;
            foreach (var (pts, name) in roads)
                for (int i = 0; i + 1 < pts.Count; i++)
                {
                    var a = pts[i]; var ab = pts[i + 1] - a;
                    float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                    float d = Vector2.Distance(q, a + ab * t);
                    if (d < best) { best = d; street = name; }
                }
            if (street == null) { street = area; area = "San Frefe County"; }
        }
    }
}
