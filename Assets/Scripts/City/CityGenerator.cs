using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Frefe.City
{
    // Builds a grid city at load time: downtown towers in the middle fading out to low-rise shops,
    // roads with markings and working lights, palm-lined avenues, parks, traffic, a beach to the east,
    // hills around the rest, and flat unlit copies of it all on `mapLayer` for the minimap.
    [DefaultExecutionOrder(-100)]
    public class CityGenerator : MonoBehaviour
    {
        public CityMaterials materials;
        public CityPrefabs prefabs;
        public int seed = 1337;
        [Min(2)] public int blocks = 8;
        public float blockSize = 64f;
        public float roadWidth = 16f;
        public float sidewalk = 4f;
        public float curb = 0.15f;
        public int mapLayer = 30;
        public float mapHeight = 1000f;
        [Range(0, 4)] public int carsPerLane = 1;

        static readonly string[] AvenueNames = { "Ocean Ave", "Palm Dr", "Sunset Blvd", "Harbor St", "Grand Ave", "Mission St", "Crown St", "Bayview Ave", "Coastline Rd", "Marina Way", "Vista Ave" };
        static readonly string[] StreetNames = { "Alameda St", "Figueroa St", "Vine St", "Main St", "Broadway", "Spring St", "Olive St", "Hope St", "Flower St", "Pier St", "Canyon Rd" };

        const float StopGap = 3.6f;   // stop line distance from the intersection edge
        const float LaneInner = 2f, LaneOuter = 6f;

        public float Pitch => blockSize + roadWidth;
        public float Half => blocks * 0.5f * Pitch + roadWidth * 0.5f;
        public float TrafficWrap => Half + 6f;
        public float ShoreX => Half + 40f;

        float[] lines;
        System.Random rng;
        ChunkedMeshes city, terrain, map;
        Transform colliders, buildingRoot;
        Material water;
        Material[,] bulbs;
        readonly HashSet<int> palmAvenues = new() { 2, 4, 6 };

        void Awake()
        {
            if (materials == null) { Debug.LogError("CityGenerator: no CityMaterials assigned"); return; }
            Generate();
        }

        void Generate()
        {
            rng = new System.Random(seed);
            lines = new float[blocks + 1];
            for (int i = 0; i <= blocks; i++) lines[i] = (i - blocks * 0.5f) * Pitch;
            palmAvenues.Add(blocks);

            city = new ChunkedMeshes(160f);
            terrain = new ChunkedMeshes(800f);
            map = new ChunkedMeshes(100000f);
            colliders = Child("Colliders");
            buildingRoot = Child("Props");

            water = new Material(materials.water);
            bulbs = new Material[2, 3];
            for (int a = 0; a < 2; a++)
            {
                bulbs[a, 0] = new Material(materials.bulbRed);
                bulbs[a, 1] = new Material(materials.bulbYellow);
                bulbs[a, 2] = new Material(materials.bulbGreen);
            }

            BuildTerrain();
            BuildRoads();
            for (int bx = 0; bx < blocks; bx++)
            for (int bz = 0; bz < blocks; bz++)
                BuildBlock(bx, bz);
            BuildSignals();
            BuildMap();

            city.Build(Child("City"), 0, false);
            terrain.Build(Child("Terrain"), 0, true);
            map.Build(Child("Minimap"), mapLayer, false, false);
            SpawnTraffic();
            AddReflectionProbe();
        }

        void Update()
        {
            water.SetTextureOffset("_BaseMap", new Vector2(Time.time * 0.004f, Time.time * 0.0025f));
            for (int a = 0; a < 2; a++)
            {
                var s = TrafficLights.State(a);
                SetBulb(bulbs[a, 0], s == Signal.Red, new Color(1f, 0.08f, 0.05f));
                SetBulb(bulbs[a, 1], s == Signal.Yellow, new Color(1f, 0.6f, 0.05f));
                SetBulb(bulbs[a, 2], s == Signal.Green, new Color(0.1f, 1f, 0.4f));
            }
        }

        static void SetBulb(Material m, bool on, Color c) =>
            m.SetColor("_EmissionColor", on ? c * 6f : c * 0.02f);

        Transform Child(string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(transform, false);
            return t;
        }

        float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        bool Chance(float p) => rng.NextDouble() < p;
        T Pick<T>(T[] arr) => arr[rng.Next(arr.Length)];

        void AddBoxCollider(Vector3 center, Vector3 size)
        {
            var go = new GameObject("Col");
            go.transform.SetParent(colliders, false);
            go.transform.position = center;
            go.AddComponent<BoxCollider>().size = size;
        }

        // ---------------------------------------------------------------- terrain, beach, ocean

        float Height(float x, float z)
        {
            // Tuck the ground under the city's own surface so the two never z-fight.
            if (Mathf.Abs(x) < Half && Mathf.Abs(z) < Half) return -0.3f;
            float dx = Mathf.Max(0, Mathf.Abs(x) - Half - 20f), dz = Mathf.Max(0, Mathf.Abs(z) - Half - 20f);
            float d = Mathf.Sqrt(dx * dx + dz * dz);
            float n = Mathf.PerlinNoise(x * 0.0018f + 31.7f, z * 0.0018f + 11.3f) * 0.7f
                    + Mathf.PerlinNoise(x * 0.006f + 5.1f, z * 0.006f + 77.2f) * 0.3f;
            float hills = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(120f, 1500f, d)) * (20f + 150f * n);
            float landMask = 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Half, ShoreX + 120f, x));
            float sea = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(ShoreX, ShoreX + 260f, x)) * -28f;
            return hills * landMask + sea;
        }

        void BuildTerrain()
        {
            const float size = 3600f, cell = 24f;
            int n = Mathf.CeilToInt(size / cell);
            float o = -size / 2;
            var m = materials;
            for (int i = 0; i < n; i++)
            for (int j = 0; j < n; j++)
            {
                float x0 = o + i * cell, z0 = o + j * cell, x1 = x0 + cell, z1 = z0 + cell;
                // The city sits on its own flat colliders, so skip the cells it fully covers.
                if (x0 > -Half && x1 < Half && z0 > -Half && z1 < Half) continue;
                var a = new Vector3(x0, Height(x0, z0), z0);
                var b = new Vector3(x0, Height(x0, z1), z1);
                var c = new Vector3(x1, Height(x1, z1), z1);
                var d = new Vector3(x1, Height(x1, z0), z0);
                Tri(a, b, c); Tri(a, c, d);
            }

            void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                var center = (a + b + c) / 3f;
                var up = Vector3.Cross(b - a, c - a).normalized.y;
                Material mat; float tile;
                if (center.x > Half + 8f && center.y < 2.5f) { mat = m.sand; tile = m.sandTile; }
                else if (up < 0.82f) { mat = m.rock; tile = m.rockTile; }
                else if (Mathf.Abs(center.x) < Half + 60f && Mathf.Abs(center.z) < Half + 60f) { mat = m.grass; tile = m.grassTile; }
                else { mat = m.hillGrass; tile = m.hillTile; }
                terrain.Get(mat, center).Triangle(a, b, c, Uv(a, tile), Uv(b, tile), Uv(c, tile));
            }
            static Vector2 Uv(Vector3 p, float t) => new Vector2(p.x, p.z) / t;

            // Ocean
            var wgo = new GameObject("Ocean");
            wgo.transform.SetParent(transform, false);
            var wb = new MeshBuilder();
            wb.Flat(Half, 6000f, -6000f, 6000f, -0.45f, m.waterTile);
            wgo.AddComponent<MeshFilter>().sharedMesh = wb.ToMesh("Ocean");
            var wr = wgo.AddComponent<MeshRenderer>();
            wr.sharedMaterial = water;
            wr.shadowCastingMode = ShadowCastingMode.Off;
        }

        // ---------------------------------------------------------------- roads

        void Strip(int axis, float line, float s0, float s1, float o0, float o1, float y, Material mat)
        {
            if (s0 > s1) (s0, s1) = (s1, s0);
            if (o0 > o1) (o0, o1) = (o1, o0);
            var mid = axis == 0 ? new Vector3((s0 + s1) / 2, 0, line) : new Vector3(line, 0, (s0 + s1) / 2);
            var b = city.Get(mat, mid);
            if (axis == 0) b.Flat(s0, s1, line + o0, line + o1, y, 1f);
            else b.Flat(line + o0, line + o1, s0, s1, y, 1f);
        }

        void BuildRoads()
        {
            var m = materials;
            float h = Half, rw = roadWidth / 2;
            for (float x = -h; x < h; x += 160f)
            for (float z = -h; z < h; z += 160f)
                city.Get(m.asphalt, new Vector3(x + 1, 0, z + 1)).Flat(x, Mathf.Min(x + 160f, h), z, Mathf.Min(z + 160f, h), 0.02f, m.asphaltTile);
            AddBoxCollider(new Vector3(0, -0.08f, 0), new Vector3(h * 2, 0.2f, h * 2));

            for (int axis = 0; axis < 2; axis++)
            for (int i = 0; i <= blocks; i++)
            {
                float line = lines[i];
                for (int j = 0; j < blocks; j++)
                {
                    float a = lines[j] + rw + StopGap, b = lines[j + 1] - rw - StopGap;
                    // double yellow centre line
                    Strip(axis, line, a, b, 0.1f, 0.22f, 0.035f, m.paintYellow);
                    Strip(axis, line, a, b, -0.22f, -0.1f, 0.035f, m.paintYellow);
                    // dashed lane dividers
                    for (float s = a + 2f; s + 3f < b; s += 9f)
                    {
                        Strip(axis, line, s, s + 3f, 3.94f, 4.06f, 0.035f, m.paintWhite);
                        Strip(axis, line, s, s + 3f, -4.06f, -3.94f, 0.035f, m.paintWhite);
                    }
                    // stop lines on the inbound half at each end (right-hand traffic)
                    float right = axis == 0 ? -1f : 1f;
                    Strip(axis, line, b - 0.45f, b, right * 0.3f, right * (rw - 0.3f), 0.035f, m.paintWhite);
                    Strip(axis, line, a, a + 0.45f, -right * 0.3f, -right * (rw - 0.3f), 0.035f, m.paintWhite);
                }
                // zebra crossings on every approach
                for (int j = 0; j <= blocks; j++)
                foreach (var side in new[] { -1f, 1f })
                {
                    float s0 = lines[j] + side * (rw + 0.6f), s1 = lines[j] + side * (rw + 3f);
                    if (Mathf.Abs(s0) > h || Mathf.Abs(s1) > h) continue;
                    for (float o = -rw + 0.6f; o + 0.6f < rw - 0.4f; o += 1.2f)
                        Strip(axis, line, s0, s1, o, o + 0.6f, 0.036f, m.paintWhite);
                }
            }
        }

        // ---------------------------------------------------------------- blocks

        void BuildBlock(int bx, int bz)
        {
            var m = materials;
            float x0 = lines[bx] + roadWidth / 2, x1 = lines[bx + 1] - roadWidth / 2;
            float z0 = lines[bz] + roadWidth / 2, z1 = lines[bz + 1] - roadWidth / 2;
            var center = new Vector3((x0 + x1) / 2, 0, (z0 + z1) / 2);

            // Raised sidewalk slab with a curb
            city.Get(m.sidewalk, center).Flat(x0, x1, z0, z1, curb, m.sidewalkTile);
            city.Get(m.concrete, center).Walls(new Vector3(x0, 0, z0), new Vector3(x1, curb, z1), 1f, 1f, 0);
            AddBoxCollider(center + Vector3.up * curb / 2, new Vector3(x1 - x0, curb, z1 - z0));

            float t = 1f - Mathf.Clamp01(new Vector2(center.x, center.z).magnitude / (Half * 0.8f));
            float ix0 = x0 + sidewalk, ix1 = x1 - sidewalk, iz0 = z0 + sidewalk, iz1 = z1 - sidewalk;

            if (t < 0.35f && Chance(0.18f)) Park(ix0, ix1, iz0, iz1);
            else if (t < 0.5f && Chance(0.12f)) ParkingLot(ix0, ix1, iz0, iz1);
            else Buildings(ix0, ix1, iz0, iz1, t);

            StreetProps(bx, bz, x0, x1, z0, z1);
        }

        void Buildings(float x0, float x1, float z0, float z1, float t)
        {
            // Imported NYC buildings are block-sized, so they take a whole block or half of one.
            if (prefabs && prefabs.buildings.Length > 0 && t > 0.15f && t < 0.8f && Chance(prefabs.buildingChance))
            {
                float maxH = Mathf.Lerp(30f, 150f, t);
                if (Chance(0.5f))
                {
                    if (PrefabBuilding(x0, x1, z0, z1, new[] { true, true, true, true }, maxH)) return;
                }
                else
                {
                    bool alongX = Chance(0.5f);
                    float mx = (x0 + x1) / 2, mz = (z0 + z1) / 2;
                    var halves = alongX
                        ? new[] { (x0, mx - 0.6f, z0, z1, new[] { true, true, false, true }), (mx + 0.6f, x1, z0, z1, new[] { true, true, true, false }) }
                        : new[] { (x0, x1, z0, mz - 0.6f, new[] { true, false, true, true }), (x0, x1, mz + 0.6f, z1, new[] { false, true, true, true }) };
                    foreach (var (hx0, hx1, hz0, hz1, street) in halves)
                        if (!PrefabBuilding(hx0, hx1, hz0, hz1, street, maxH))
                            Building(hx0, hx1, hz0, hz1, t, street);
                    return;
                }
            }

            int nx, nz;
            if (t > 0.6f) { nx = rng.Next(1, 3); nz = rng.Next(1, 3); }
            else if (t > 0.3f) { nx = 2; nz = rng.Next(2, 4); }
            else { nx = rng.Next(2, 4); nz = 3; }
            if (Chance(0.5f)) (nx, nz) = (nz, nx);

            float lw = (x1 - x0) / nx, ld = (z1 - z0) / nz;
            for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                const float alley = 1.2f;
                float lx0 = x0 + i * lw + (i > 0 ? alley : 0), lx1 = x0 + (i + 1) * lw - (i < nx - 1 ? alley : 0);
                float lz0 = z0 + j * ld + (j > 0 ? alley : 0), lz1 = z0 + (j + 1) * ld - (j < nz - 1 ? alley : 0);
                var street = new bool[] { j == 0, j == nz - 1, i == nx - 1, i == 0 }; // faces -z, +z, +x, -x touch the street
                Building(lx0, lx1, lz0, lz1, t, street);
            }
        }

        void Building(float x0, float x1, float z0, float z1, float t, bool[] street)
        {
            var m = materials;
            float baseY = curb;
            int style; float height; bool shops;
            if (t > 0.6f)
            {
                style = Pick(new[] { 0, 0, 1, 1, 2, 3 });
                height = Mathf.Lerp(45f, 200f, t) * Rand(0.5f, 1.1f);
                shops = Chance(0.6f);
            }
            else if (t > 0.3f)
            {
                style = Pick(new[] { 0, 2, 3, 3, 4, 4, 5 });
                height = Rand(12f, 48f) * Mathf.Lerp(0.7f, 1.2f, t);
                shops = Chance(0.7f);
            }
            else
            {
                style = Pick(new[] { 3, 4, 4, 5, 5, 6, 6 });
                height = Rand(4.5f, 13f);
                shops = Chance(0.75f);
            }
            height = Mathf.Max(4.5f, Mathf.Round(height / 3.5f) * 3.5f);

            float y = baseY;
            var facade = m.facades[style];
            var center = new Vector3((x0 + x1) / 2, 0, (z0 + z1) / 2);
            var cb = city;

            // Ground-floor shops
            if (shops && height > 6f)
            {
                cb.Get(m.storefront, center).Walls(new Vector3(x0, y, z0), new Vector3(x1, y + 4.5f, z1), m.storefrontTile.x, m.storefrontTile.y, 0);
                if (t <= 0.3f) Awnings(x0, x1, z0, z1, y + 3.3f, street);
                y += 4.5f;
            }

            // Tower body with setbacks for tall buildings
            float inset = t > 0.6f ? Rand(1.5f, 4f) : 0f;
            float bx0 = x0 + inset, bx1 = x1 - inset, bz0 = z0 + inset, bz1 = z1 - inset;
            float top = baseY + height;
            var sections = new List<float>();
            if (height > 70f && Chance(0.7f)) sections.Add(baseY + height * Rand(0.55f, 0.75f));
            if (height > 120f && Chance(0.6f)) sections.Add(baseY + height * Rand(0.8f, 0.9f));
            sections.Add(top);

            if (inset > 0 && y > baseY)
            {
                // podium roof between the shop floor and the inset tower
                cb.Get(m.roof, center).Flat(x0, x1, z0, z1, y, m.roofTile);
            }

            foreach (var sTop in sections)
            {
                if (sTop - y < 2f) continue;
                cb.Get(facade, center).Walls(new Vector3(bx0, y, bz0), new Vector3(bx1, sTop, bz1), m.facadeTile.x, m.facadeTile.y, y - baseY);
                cb.Get(m.roof, center).Flat(bx0, bx1, bz0, bz1, sTop, m.roofTile);
                Parapet(bx0, bx1, bz0, bz1, sTop, center);
                AddBoxCollider(new Vector3((bx0 + bx1) / 2, (y + sTop) / 2, (bz0 + bz1) / 2), new Vector3(bx1 - bx0, sTop - y, bz1 - bz0));
                y = sTop;
                float shrink = Mathf.Min(Rand(2f, 4f), (bx1 - bx0) * 0.2f, (bz1 - bz0) * 0.2f);
                bx0 += shrink; bx1 -= shrink; bz0 += shrink; bz1 -= shrink;
            }
            if (shops && height > 6f) AddBoxCollider(new Vector3(center.x, baseY + 2.25f, center.z), new Vector3(x1 - x0, 4.5f, z1 - z0));
            map.Get(m.mapBuilding, center).Flat(x0, x1, z0, z1, mapHeight + 0.25f, 1f);

            // Roof clutter
            float rx0 = bx0, rx1 = bx1, rz0 = bz0, rz1 = bz1;
            int ac = rng.Next(1, 5);
            for (int k = 0; k < ac; k++)
            {
                if (rx1 - rx0 < 4f || rz1 - rz0 < 4f) break;
                var p = new Vector3(Rand(rx0 + 1.5f, rx1 - 1.5f), top + 0.6f, Rand(rz0 + 1.5f, rz1 - 1.5f));
                cb.Get(m.concrete, center).Box(p, new Vector3(Rand(1.2f, 2.5f), 1.2f, Rand(1.2f, 2.5f)), 1f);
            }
            if (style == 4 && height < 50f && height > 10f && Chance(0.45f))
            {
                var p = new Vector3(Rand(rx0 + 2.5f, rx1 - 2.5f), top, Rand(rz0 + 2.5f, rz1 - 2.5f));
                cb.Get(m.metal, center).Box(p + Vector3.up * 0.9f, new Vector3(2.2f, 1.8f, 2.2f), 1f);
                cb.Get(m.palmTrunk, center).Cylinder(Matrix4x4.Translate(p + Vector3.up * 1.8f), 1.5f, 1.5f, 3f, 12, 2f);
                cb.Get(m.roof, center).Cylinder(Matrix4x4.Translate(p + Vector3.up * 4.8f), 1.6f, 0.1f, 1.1f, 12, 2f);
            }
            if (height > 130f && Chance(0.5f))
            {
                var p = new Vector3((rx0 + rx1) / 2, top, (rz0 + rz1) / 2);
                cb.Get(m.metal, center).Cylinder(Matrix4x4.Translate(p), 0.35f, 0.08f, Rand(14f, 30f), 6, 2f);
            }
        }

        // Drops an imported building into the lot, facing a street, scaled to fill it. False if none fits.
        bool PrefabBuilding(float x0, float x1, float z0, float z1, bool[] street, float maxHeight)
        {
            var set = prefabs.buildings;
            if (set.Length == 0) return false;
            // Facing yaw for each street side (prefab fronts face -Z): -z, +z, +x, -x
            float[] yaws = { 0f, 180f, -90f, 90f };
            float lw = x1 - x0, ld = z1 - z0;
            for (int attempt = 0; attempt < 16; attempt++)
            {
                var b = set[rng.Next(set.Length)];
                if (!b.prefab) continue;
                int side = rng.Next(4);
                for (int k = 0; k < 4 && !street[side]; k++) side = (side + 1) % 4;
                bool turned = side >= 2;
                float w = turned ? b.size.z : b.size.x, d = turned ? b.size.x : b.size.z;
                float s = Mathf.Min(lw / w, ld / d) * 0.97f;
                if (s < 0.4f || s > 1.6f || b.size.y * s > maxHeight) continue;
                var c = new Vector3((x0 + x1) / 2, curb, (z0 + z1) / 2);
                var go = Instantiate(b.prefab, c, Quaternion.Euler(0, yaws[side], 0), buildingRoot);
                go.transform.localScale = Vector3.one * s;
                map.Get(materials.mapBuilding, c).Flat(c.x - w * s / 2, c.x + w * s / 2, c.z - d * s / 2, c.z + d * s / 2, mapHeight + 0.25f, 1f);
                return true;
            }
            return false;
        }

        bool PrefabTree(Vector3 p)
        {
            if (!prefabs || prefabs.trees.Length == 0) return false;
            var go = Instantiate(prefabs.trees[rng.Next(prefabs.trees.Length)], p, Quaternion.Euler(0, Rand(0, 360), 0), buildingRoot);
            go.transform.localScale = Vector3.one * Rand(0.8f, 1.2f);
            return true;
        }

        GameObject SpawnCar(Transform parent)
        {
            if (prefabs && prefabs.cars.Length > 0 && Chance(prefabs.carChance))
                return Instantiate(prefabs.cars[rng.Next(prefabs.cars.Length)], parent);
            return CarFactory.Spawn(materials, rng, parent);
        }

        void Parapet(float x0, float x1, float z0, float z1, float y, Vector3 chunk)
        {
            var b = city.Get(materials.concrete, chunk);
            const float h = 0.8f, w = 0.3f;
            b.Box(new Vector3((x0 + x1) / 2, y + h / 2, z0 + w / 2), new Vector3(x1 - x0, h, w), 1f);
            b.Box(new Vector3((x0 + x1) / 2, y + h / 2, z1 - w / 2), new Vector3(x1 - x0, h, w), 1f);
            b.Box(new Vector3(x0 + w / 2, y + h / 2, (z0 + z1) / 2), new Vector3(w, h, z1 - z0 - 2 * w), 1f);
            b.Box(new Vector3(x1 - w / 2, y + h / 2, (z0 + z1) / 2), new Vector3(w, h, z1 - z0 - 2 * w), 1f);
        }

        void Awnings(float x0, float x1, float z0, float z1, float y, bool[] street)
        {
            var mat = Pick(materials.awnings);
            var c = new Vector3((x0 + x1) / 2, 0, (z0 + z1) / 2);
            var b = city.Get(mat, c);
            const float depth = 1.6f, th = 0.12f;
            var tilt = 12f;
            if (street[0]) b.Box(Matrix4x4.TRS(new Vector3(c.x, y, z0 - depth / 2), Quaternion.Euler(-tilt, 0, 0), Vector3.one), Vector3.zero, new Vector3((x1 - x0) * 0.8f, th, depth), 1f, true);
            if (street[1]) b.Box(Matrix4x4.TRS(new Vector3(c.x, y, z1 + depth / 2), Quaternion.Euler(tilt, 0, 0), Vector3.one), Vector3.zero, new Vector3((x1 - x0) * 0.8f, th, depth), 1f, true);
            if (street[2]) b.Box(Matrix4x4.TRS(new Vector3(x1 + depth / 2, y, c.z), Quaternion.Euler(0, 0, -tilt), Vector3.one), Vector3.zero, new Vector3(depth, th, (z1 - z0) * 0.8f), 1f, true);
            if (street[3]) b.Box(Matrix4x4.TRS(new Vector3(x0 - depth / 2, y, c.z), Quaternion.Euler(0, 0, tilt), Vector3.one), Vector3.zero, new Vector3(depth, th, (z1 - z0) * 0.8f), 1f, true);
        }

        void Park(float x0, float x1, float z0, float z1)
        {
            var m = materials;
            var c = new Vector3((x0 + x1) / 2, 0, (z0 + z1) / 2);
            city.Get(m.grass, c).Flat(x0, x1, z0, z1, curb + 0.01f, m.grassTile);
            city.Get(m.sidewalk, c).Flat(c.x - 1.5f, c.x + 1.5f, z0, z1, curb + 0.02f, m.sidewalkTile);
            city.Get(m.sidewalk, c).Flat(x0, x1, c.z - 1.5f, c.z + 1.5f, curb + 0.02f, m.sidewalkTile);
            int n = rng.Next(10, 18);
            for (int k = 0; k < n; k++)
            {
                var p = new Vector3(Rand(x0 + 3, x1 - 3), curb, Rand(z0 + 3, z1 - 3));
                if (Mathf.Abs(p.x - c.x) < 4f || Mathf.Abs(p.z - c.z) < 4f) continue;
                if (Chance(0.3f)) Palm(p); else if (!PrefabTree(p)) Tree(p);
            }
            map.Get(m.mapPark, c).Flat(x0, x1, z0, z1, mapHeight + 0.3f, 1f);
        }

        void ParkingLot(float x0, float x1, float z0, float z1)
        {
            var m = materials;
            var c = new Vector3((x0 + x1) / 2, 0, (z0 + z1) / 2);
            city.Get(m.asphalt, c).Flat(x0, x1, z0, z1, curb + 0.01f, m.asphaltTile);
            var parked = Child("ParkedCars");
            foreach (var row in new[] { z0 + 2.8f, z1 - 2.8f })
            {
                for (float x = x0 + 1f; x + 2.8f < x1; x += 2.8f)
                {
                    city.Get(m.paintWhite, c).Flat(x - 0.06f, x + 0.06f, row - 2.6f, row + 2.6f, curb + 0.025f, 1f);
                    if (!Chance(0.6f)) continue;
                    var car = SpawnCar(parked);
                    car.transform.SetPositionAndRotation(new Vector3(x + 1.4f, curb + 0.01f, row), Quaternion.Euler(0, row < c.z ? 0 : 180, 0));
                }
            }
        }

        // ---------------------------------------------------------------- props

        void StreetProps(int bx, int bz, float x0, float x1, float z0, float z1)
        {
            // Avenues (along Z) in palmAvenues and the main street (along X) are palm-lined.
            int mainStreet = blocks / 2;
            var edges = new (Vector3 from, Vector3 to, Vector3 outward, bool palms)[]
            {
                (new Vector3(x0, 0, z0), new Vector3(x1, 0, z0), Vector3.back, bz == mainStreet),
                (new Vector3(x0, 0, z1), new Vector3(x1, 0, z1), Vector3.forward, bz + 1 == mainStreet),
                (new Vector3(x1, 0, z0), new Vector3(x1, 0, z1), Vector3.right, palmAvenues.Contains(bx + 1)),
                (new Vector3(x0, 0, z0), new Vector3(x0, 0, z1), Vector3.left, palmAvenues.Contains(bx)),
            };
            foreach (var (from, to, outward, palms) in edges)
            {
                var dir = (to - from).normalized;
                float len = (to - from).magnitude;
                for (float s = 7f; s < len - 6f; s += 24f)
                    StreetLight(from + dir * s - outward * 0.6f + Vector3.up * curb, outward);
                if (palms)
                    for (float s = 12f; s < len - 8f; s += 12f)
                        Palm(from + dir * s - outward * 1.4f + Vector3.up * curb);
            }
        }

        void StreetLight(Vector3 p, Vector3 outward)
        {
            var m = materials;
            city.Get(m.metal, p).Cylinder(Matrix4x4.Translate(p), 0.12f, 0.08f, 7.5f, 6, 2f);
            var arm = p + Vector3.up * 7.3f + outward * 1.1f;
            var rot = Quaternion.LookRotation(outward);
            city.Get(m.metal, p).Box(Matrix4x4.TRS(arm, rot, Vector3.one), Vector3.zero, new Vector3(0.1f, 0.1f, 2.2f), 1f);
            city.Get(m.lampHead, p).Box(Matrix4x4.TRS(arm + outward * 1.1f - Vector3.up * 0.1f, rot, Vector3.one), Vector3.zero, new Vector3(0.35f, 0.15f, 0.8f), 1f, true);
            AddBoxCollider(p + Vector3.up * 1.5f, new Vector3(0.25f, 3f, 0.25f));
        }

        void Palm(Vector3 p)
        {
            var m = materials;
            float h = Rand(8f, 13f);
            var lean = new Vector3(Rand(-1f, 1f), 0, Rand(-1f, 1f)) * 0.06f;
            var pos = p;
            const int segs = 5;
            for (int k = 0; k < segs; k++)
            {
                float r0 = Mathf.Lerp(0.3f, 0.17f, k / (float)segs), r1 = Mathf.Lerp(0.3f, 0.17f, (k + 1) / (float)segs);
                var up = (Vector3.up + lean * (k + 1)).normalized;
                var rot = Quaternion.FromToRotation(Vector3.up, up);
                city.Get(m.palmTrunk, p).Cylinder(Matrix4x4.TRS(pos, rot, Vector3.one), r0, r1, h / segs + 0.05f, 7, 1.5f, false);
                pos += up * (h / segs);
            }
            var leaves = city.Get(m.palmLeaf, p);
            int fronds = rng.Next(8, 12);
            for (int f = 0; f < fronds; f++)
            {
                float yaw = f / (float)fronds * 360f + Rand(-12f, 12f);
                var dir = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
                var side = Vector3.Cross(Vector3.up, dir) * 0.55f;
                float len = Rand(3.5f, 4.8f), droop = Rand(0.35f, 0.6f), rise = Rand(0.2f, 0.6f);
                Vector3 prev = pos;
                for (int k = 1; k <= 4; k++)
                {
                    float u = k / 4f;
                    var next = pos + dir * (u * len) + Vector3.up * (rise * u * len - droop * u * u * len);
                    float w0 = Mathf.Sin((u - 0.25f) * Mathf.PI) * 0.8f + 0.25f, w1 = Mathf.Sin(u * Mathf.PI) * 0.8f + 0.2f;
                    Frond(leaves, prev, next, side * w0, side * w1, u - 0.25f, u);
                    prev = next;
                }
            }
            AddBoxCollider(p + Vector3.up * 1.5f, new Vector3(0.5f, 3f, 0.5f));
        }

        static void Frond(MeshBuilder b, Vector3 a, Vector3 c, Vector3 wa, Vector3 wc, float v0, float v1)
        {
            // Quad spanning [a - wa, a + wa] -> [c - wc, c + wc]; double-sided material.
            b.Triangle(a - wa, c - wc, c + wc, new Vector2(0, v0), new Vector2(0, v1), new Vector2(1, v1));
            b.Triangle(a - wa, c + wc, a + wa, new Vector2(0, v0), new Vector2(1, v1), new Vector2(1, v0));
        }

        void Tree(Vector3 p)
        {
            var m = materials;
            float s = Rand(0.8f, 1.3f);
            city.Get(m.palmTrunk, p).Cylinder(Matrix4x4.Translate(p), 0.25f * s, 0.18f * s, 3f * s, 6, 1.5f, false);
            var rot = Quaternion.Euler(0, Rand(0, 360), 0);
            city.Get(m.treeLeaf, p).Cylinder(Matrix4x4.TRS(p + Vector3.up * 2.2f * s, rot, Vector3.one * s), 0.9f, 2.6f, 1.4f, 7, 2f, false);
            city.Get(m.treeLeaf, p).Cylinder(Matrix4x4.TRS(p + Vector3.up * 3.6f * s, rot, Vector3.one * s), 2.6f, 0.4f, 2.8f, 7, 2f);
            AddBoxCollider(p + Vector3.up * 1.5f, new Vector3(0.5f, 3f, 0.5f));
        }

        void BuildSignals()
        {
            float rw = roadWidth / 2 + 0.8f;
            for (int i = 1; i < blocks; i++)
            for (int j = 1; j < blocks; j++)
            {
                var c = new Vector3(lines[i], curb, lines[j]);
                // corner offset, facing direction, axis served (right-hand traffic, far-side signals)
                TrafficSignal(c + new Vector3(rw, 0, rw), Vector3.back, 1);
                TrafficSignal(c + new Vector3(-rw, 0, -rw), Vector3.forward, 1);
                TrafficSignal(c + new Vector3(rw, 0, -rw), Vector3.left, 0);
                TrafficSignal(c + new Vector3(-rw, 0, rw), Vector3.right, 0);
            }
        }

        void TrafficSignal(Vector3 p, Vector3 facing, int axis)
        {
            var m = materials;
            city.Get(m.metal, p).Cylinder(Matrix4x4.Translate(p), 0.12f, 0.1f, 5.6f, 6, 2f);
            var head = p + Vector3.up * 4.6f + facing * 0.3f;
            var rot = Quaternion.LookRotation(-facing);
            city.Get(m.signalHousing, p).Box(Matrix4x4.TRS(head, rot, Vector3.one), Vector3.zero, new Vector3(0.45f, 1.2f, 0.4f), 1f, true);
            var right = Vector3.Cross(facing, Vector3.up) * 0.26f;
            for (int k = 0; k < 3; k++)
            {
                var bc = head + facing * 0.205f + Vector3.up * (0.36f - k * 0.36f);
                city.Get(bulbs[axis, k], p).Face(bc - right * 0.5f - Vector3.up * 0.13f, right, Vector3.up * 0.26f, Vector2.zero, Vector2.one);
            }
            AddBoxCollider(p + Vector3.up * 1.5f, new Vector3(0.25f, 3f, 0.25f));
        }

        // ---------------------------------------------------------------- minimap

        void BuildMap()
        {
            var m = materials;
            float y = mapHeight, h = Half;
            var c = Vector3.zero;
            map.Get(m.mapLand, c).Flat(-6000f, ShoreX + 80f, -6000f, 6000f, y, 1f);
            map.Get(m.mapBeach, c).Flat(h + 10f, ShoreX + 80f, -6000f, 6000f, y + 0.05f, 1f);
            map.Get(m.mapRoad, c).Flat(-h, h, -h, h, y + 0.1f, 1f);
            for (int bx = 0; bx < blocks; bx++)
            for (int bz = 0; bz < blocks; bz++)
                map.Get(m.mapBlock, c).Flat(lines[bx] + roadWidth / 2, lines[bx + 1] - roadWidth / 2,
                    lines[bz] + roadWidth / 2, lines[bz + 1] - roadWidth / 2, y + 0.2f, 1f);
        }

        // ---------------------------------------------------------------- traffic

        void SpawnTraffic()
        {
            if (carsPerLane <= 0) return;
            var parent = Child("Traffic");
            for (int axis = 0; axis < 2; axis++)
            for (int i = 0; i <= blocks; i++)
            foreach (var dir in new[] { -1, 1 })
            foreach (var laneOff in new[] { LaneInner, LaneOuter })
            {
                // Edge roads only get the inner lanes so cars stay on the asphalt.
                float right = axis == 0 ? -dir : dir;
                float lane = lines[i] + right * laneOff;
                if (Mathf.Abs(lane) > Half - 1.5f) continue;
                for (int k = 0; k < carsPerLane; k++)
                {
                    if (!Chance(0.75f)) continue;
                    var go = SpawnCar(parent);
                    var rb = go.AddComponent<Rigidbody>();
                    rb.isKinematic = true;
                    rb.interpolation = RigidbodyInterpolation.None;
                    var car = go.AddComponent<TrafficCar>();
                    car.city = this; car.axis = axis; car.dir = dir; car.lane = lane;
                    car.s = Rand(-TrafficWrap, TrafficWrap);
                    car.cruise = Rand(9f, 14f);
                    car.halfLength = go.GetComponent<BoxCollider>().size.z / 2;
                }
            }
        }

        // Stop line position ahead of `front` for a car on `axis` heading `dir`.
        public bool NextStopLine(int axis, int dir, float front, out float stop)
        {
            stop = 0;
            float best = float.MaxValue;
            float rw = roadWidth / 2;
            for (int j = 1; j < blocks; j++)
            {
                float s = lines[j] - dir * (rw + StopGap);
                float d = (s - front) * dir;
                if (d > -0.5f && d < best) { best = d; stop = s; }
            }
            return best < float.MaxValue;
        }

        void AddReflectionProbe()
        {
            var go = new GameObject("CityReflections");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(0, 60f, 0);
            var probe = go.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.size = new Vector3(Half * 2 + 400f, 600f, Half * 2 + 400f);
            probe.resolution = 256;
            probe.cullingMask = ~(1 << mapLayer);
            reflections = probe;
        }

        ReflectionProbe reflections;

        void Start()
        {
            if (reflections) reflections.RenderProbe();
        }

        // ---------------------------------------------------------------- HUD info

        public void Describe(Vector3 p, out string street, out string area)
        {
            int ix = Nearest(p.x, out float dx), iz = Nearest(p.z, out float dz);
            street = dx < dz ? AvenueNames[ix % AvenueNames.Length] : StreetNames[iz % StreetNames.Length];

            if (p.x > Half + 5f) area = "Ocean Beach";
            else if (Mathf.Abs(p.x) > Half + 30f || Mathf.Abs(p.z) > Half + 30f) area = "The Hills";
            else if (new Vector2(p.x, p.z).magnitude < Half * 0.35f) area = "Downtown";
            else if (p.x > Half * 0.5f) area = "Harbor District";
            else if (p.x < -Half * 0.5f) area = "West End";
            else area = p.z > 0 ? "Northgate" : "Southside";
        }

        int Nearest(float v, out float dist)
        {
            int best = 0; dist = float.MaxValue;
            for (int i = 0; i < lines.Length; i++)
            {
                float d = Mathf.Abs(v - lines[i]);
                if (d < dist) { dist = d; best = i; }
            }
            return best;
        }
    }
}
