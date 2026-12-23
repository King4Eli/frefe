using UnityEngine;

namespace Frefe.City
{
    public enum Signal { Green, Yellow, Red }

    // One global light cycle: traffic along X, then traffic along Z, with an all-red gap between.
    public static class TrafficLights
    {
        const float Period = 28f;

        public static Signal State(int axis)
        {
            float t = Time.time % Period;
            if (axis == 1) t = (t + Period - 14f) % Period;
            return t < 10f ? Signal.Green : t < 13f ? Signal.Yellow : Signal.Red;
        }
    }

    // Low-poly sedan / van meshes. Submeshes: paint, glass, tyres, tail lights, head lights.
    public static class CarFactory
    {
        static Mesh sedan, van;

        public static Mesh Get(bool isVan) => isVan ? (van ??= Build(true)) : (sedan ??= Build(false));

        static Mesh Build(bool isVan)
        {
            var paint = new MeshBuilder(); var glass = new MeshBuilder(); var tyre = new MeshBuilder();
            var tail = new MeshBuilder(); var head = new MeshBuilder();
            float L = isVan ? 4.8f : 4.4f, W = 1.85f;
            float bodyTop = isVan ? 1.25f : 0.95f, cabTop = isVan ? 2.0f : 1.48f;

            paint.Box(new Vector3(0, (0.32f + bodyTop) / 2, 0), new Vector3(W, bodyTop - 0.32f, L), 1f, true);
            float cabLen = isVan ? L * 0.78f : L * 0.5f, cabZ = isVan ? -L * 0.08f : -L * 0.06f;
            glass.Box(new Vector3(0, (bodyTop + cabTop - 0.07f) / 2, cabZ), new Vector3(W * 0.88f, cabTop - 0.07f - bodyTop, cabLen), 1f);
            paint.Box(new Vector3(0, cabTop - 0.035f, cabZ), new Vector3(W * 0.9f, 0.07f, cabLen * 0.96f), 1f);

            foreach (var x in new[] { -1f, 1f })
            foreach (var z in new[] { -1f, 1f })
            {
                var m = Matrix4x4.TRS(new Vector3(x * (W / 2 - 0.12f), 0.36f, z * (L / 2 - 0.85f)), Quaternion.Euler(0, 0, 90), Vector3.one);
                tyre.Cylinder(m * Matrix4x4.Translate(new Vector3(0, -0.13f, 0)), 0.36f, 0.36f, 0.26f, 10, 1f);
                tail.Box(new Vector3(x * (W / 2 - 0.3f), bodyTop - 0.18f, -L / 2 - 0.01f), new Vector3(0.38f, 0.14f, 0.04f), 1f);
                head.Box(new Vector3(x * (W / 2 - 0.3f), bodyTop - 0.2f, L / 2 + 0.01f), new Vector3(0.36f, 0.14f, 0.04f), 1f);
            }

            var parts = new[] { paint.ToMesh("p"), glass.ToMesh("g"), tyre.ToMesh("t"), tail.ToMesh("l"), head.ToMesh("h") };
            var combine = new CombineInstance[parts.Length];
            for (int i = 0; i < parts.Length; i++) combine[i] = new CombineInstance { mesh = parts[i], transform = Matrix4x4.identity };
            var mesh = new Mesh { name = isVan ? "Van" : "Sedan" };
            mesh.CombineMeshes(combine, false);
            return mesh;
        }

        public static GameObject Spawn(CityMaterials mats, System.Random rng, Transform parent)
        {
            bool isVan = rng.NextDouble() < 0.2;
            var go = new GameObject(isVan ? "Van" : "Car");
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = Get(isVan);
            go.AddComponent<MeshRenderer>().sharedMaterials = new[]
            {
                mats.carPaints[rng.Next(mats.carPaints.Length)], mats.carGlass, mats.tire, mats.taillight, mats.lampHead,
            };
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0, isVan ? 1.05f : 0.85f, 0);
            col.size = new Vector3(1.85f, isVan ? 1.7f : 1.1f, isVan ? 4.8f : 4.4f);
            return go;
        }
    }
}
