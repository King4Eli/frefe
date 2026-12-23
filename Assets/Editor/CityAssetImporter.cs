using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Frefe.City;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

// Imports the downloaded Asset Store packs (NYC buildings, trees, cars), converts their HDRP / Built-in
// materials to URP Lit, and wraps the prefabs the city uses into Assets/City/Imported with clean pivots,
// no physics or scripts, and colliders. Results go into Assets/City/CityPrefabs.asset.
public static class CityAssetImporter
{
    static readonly string Store = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Unity", "Asset Store-5.x");
    static readonly string[] Packages =
    {
        "MARCINS ASSETS/3D ModelsEnvironmentsUrban/HDRP NYC-like City Buildings Set PBR.unitypackage",
        "MARCINS ASSETS/3D ModelsVegetationTrees/Trees Collection Asset PBR.unitypackage",
        "3DRedBox/3D ModelsVehiclesLand/HEAVY POLICE CAR.unitypackage",
        "Final Form Studio/3D ModelsVehiclesLand/Sedan car - 01.unitypackage",
        "Mena/3D ModelsVehiclesLand/ARCADE FREE Racing Car.unitypackage",
    };

    const string NycRoot = "Assets/(HDRP) NYC-Like City Buildings Set (PBR)";
    const string TreeRoot = "Assets/Trees Collection Asset PBR";
    static readonly string[] SourceRoots = { NycRoot, TreeRoot, "Assets/POLICE CAR BASE", "Assets/Final Form Studio", "Assets/ARCADE - FREE Racing Car" };

    // Demo scenes, HDRP settings and extras we never use.
    static readonly string[] Junk =
    {
        NycRoot + "/HDRPDefaultResources", NycRoot + "/Sample", NycRoot + "/Sample.unity", NycRoot + "/DefaultHDRISky.exr",
        NycRoot + "/Sky and Fog Settings Profile.asset", NycRoot + "/Prefabs/Decal Projector.prefab", NycRoot + "/Materials/Decals",
        "Assets/Final Form Studio/Cliff-scene",
        "Assets/POLICE CAR BASE/Demo",
        "Assets/ARCADE - FREE Racing Car/Scenes", "Assets/ARCADE - FREE Racing Car/Prefabs (With Colliders)",
    };

    const string OutDir = "Assets/City/Imported";

    [MenuItem("frefe/Import City Assets")]
    public static void Run()
    {
        // After pruning, only what the wrapped prefabs use is left; don't rebuild the set from partial sources.
        if (AssetDatabase.LoadAssetAtPath<CityPrefabs>("Assets/City/CityPrefabs.asset") is { buildings: { Length: > 0 } }
            && !AssetDatabase.IsValidFolder(NycRoot + "/Prefabs/Buildings"))
        {
            Debug.Log("City assets: already imported and pruned, skipping");
            return;
        }

        // ImportPackage only queues work in batch mode, so there the packs are imported beforehand with
        // `Unity -batchmode -importPackage <file>`; in the editor this pulls in any that are missing.
        if (!AssetDatabase.IsValidFolder(NycRoot) && !Application.isBatchMode)
            foreach (var rel in Packages)
            {
                var path = Path.Combine(Store, rel);
                if (File.Exists(path)) AssetDatabase.ImportPackage(path, false);
                else Debug.LogWarning("City assets: not downloaded: " + rel);
            }
        AssetDatabase.Refresh();
        foreach (var j in Junk) if (AssetDatabase.IsValidFolder(j) || File.Exists(j)) AssetDatabase.DeleteAsset(j);

        foreach (var guid in AssetDatabase.FindAssets("t:Material", SourceRoots.Where(AssetDatabase.IsValidFolder).ToArray()))
            ConvertToUrp(AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid)));
        // The birch leaf TIFF has no alpha, so Unity derives the cutout from brightness and the leaves come out pale; tint them.
        // Materials converted before the emission fix glow white; turn that off unless they have an emission map.
        foreach (var guid in AssetDatabase.FindAssets("t:Material", SourceRoots.Where(AssetDatabase.IsValidFolder).ToArray()))
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (mat && mat.IsKeywordEnabled("_EMISSION") && mat.HasProperty("_EmissionMap") && !mat.GetTexture("_EmissionMap"))
            {
                mat.DisableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.black);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                EditorUtility.SetDirty(mat);
            }
        }
        var leaves = AssetDatabase.LoadAssetAtPath<Material>(TreeRoot + "/Materials/Leaves.mat");
        if (leaves) { leaves.SetColor("_BaseColor", new Color(0.4f, 0.6f, 0.22f)); EditorUtility.SetDirty(leaves); }
        AssetDatabase.SaveAssets();

        Directory.CreateDirectory(OutDir + "/Buildings");
        Directory.CreateDirectory(OutDir + "/Trees");
        Directory.CreateDirectory(OutDir + "/Cars");

        var set = AssetDatabase.LoadAssetAtPath<CityPrefabs>("Assets/City/CityPrefabs.asset");
        if (!set) { set = ScriptableObject.CreateInstance<CityPrefabs>(); AssetDatabase.CreateAsset(set, "Assets/City/CityPrefabs.asset"); }

        set.buildings = Prefabs(NycRoot + "/Prefabs/Buildings", "building_")
            .Select(p => Wrap(p, "Buildings", out var size, building: true) is { } w ? new CityPrefabs.Building { prefab = w, size = size } : default)
            .Where(b => b.prefab).ToArray();
        set.trees = Prefabs(TreeRoot + "/Prefabs", "Tree_").Select(p => Wrap(p, "Trees", out _)).Where(p => p).ToArray();
        set.cars = new[]
            {
                "Assets/POLICE CAR BASE/PREFABS/POLICE CAR.prefab",
                "Assets/Final Form Studio/Cars/Sedan-car-01/prefab/sedan-car-01.prefab",
                "Assets/ARCADE - FREE Racing Car/Prefabs (Meshes Only)/Free Racing Car Blue Variant.prefab",
                "Assets/ARCADE - FREE Racing Car/Prefabs (Meshes Only)/Free Racing Car Red Variant.prefab",
                "Assets/ARCADE - FREE Racing Car/Prefabs (Meshes Only)/Free Racing Car Gray Variant.prefab",
            }
            .Select(AssetDatabase.LoadAssetAtPath<GameObject>).Where(p => p)
            .Select(p => WrapCar(p)).Where(p => p).ToArray();

        set.carChance = 0.8f;
        EditorUtility.SetDirty(set);
        AssetDatabase.SaveAssets();
        Debug.Log($"City assets: {set.buildings.Length} buildings, {set.trees.Length} trees, {set.cars.Length} cars");
    }

    static IEnumerable<GameObject> Prefabs(string folder, string prefix) =>
        AssetDatabase.IsValidFolder(folder)
            ? AssetDatabase.FindAssets("t:Prefab", new[] { folder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => Path.GetFileName(p).StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => p)
                .Select(AssetDatabase.LoadAssetAtPath<GameObject>)
            : Enumerable.Empty<GameObject>();

    // ---------------------------------------------------------------- prefab wrapping

    static GameObject Instance(GameObject source)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(source);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        foreach (var t in go.GetComponentsInChildren<Transform>(true).Reverse())
        {
            if (!t) continue;
            if (t.name.IndexOf("decal", StringComparison.OrdinalIgnoreCase) >= 0) { Object.DestroyImmediate(t.gameObject); continue; }
            GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
            foreach (var c in t.GetComponents<Component>())
                if (c is MonoBehaviour || c is Rigidbody || c is Joint || c is AudioSource || c is Light || c is Animator)
                    Object.DestroyImmediate(c);
        }
        foreach (var wc in go.GetComponentsInChildren<WheelCollider>(true)) Object.DestroyImmediate(wc);
        return go;
    }

    static Bounds RenderBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(Vector3.zero, Vector3.zero);
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    // Puts the source under a new root whose origin is the footprint centre at ground level.
    static GameObject Wrap(GameObject source, string kind, out Vector3 size, bool building = false)
    {
        var inst = Instance(source);
        var b = RenderBounds(inst);
        size = b.size;
        if (size == Vector3.zero) { Object.DestroyImmediate(inst); return null; }

        var root = new GameObject(source.name.Replace(" Variant", ""));
        inst.transform.SetParent(root.transform, true);
        inst.transform.position = new Vector3(-b.center.x, -b.min.y, -b.center.z);

        if (building)
        {
            // Keep any colliders the art shipped with; otherwise one box for the whole building.
            if (!root.GetComponentInChildren<Collider>())
            {
                var box = root.AddComponent<BoxCollider>();
                box.center = new Vector3(0, size.y / 2, 0);
                box.size = size;
            }
        }
        else
        {
            foreach (var c in root.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            var trunk = root.AddComponent<CapsuleCollider>();
            trunk.radius = 0.35f; trunk.height = 4f; trunk.center = new Vector3(0, 2f, 0);
        }
        return Save(root, $"{OutDir}/{kind}/{root.name}.prefab");
    }

    // Lays the car along +Z, ~4.6 m long, wheels on the ground, one box collider on the root.
    static GameObject WrapCar(GameObject source)
    {
        var inst = Instance(source);
        foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        var b = RenderBounds(inst);
        if (b.size == Vector3.zero) { Object.DestroyImmediate(inst); return null; }

        var root = new GameObject("Car_" + source.name.Replace(" Variant", "").Replace(" ", ""));
        var pivot = new GameObject("Model").transform;
        pivot.SetParent(root.transform, false);
        inst.transform.SetParent(pivot, true);
        inst.transform.position = -b.center;
        if (b.size.x > b.size.z) pivot.localRotation = Quaternion.Euler(0, 90, 0);
        float length = Mathf.Max(b.size.x, b.size.z);
        float scale = Mathf.Clamp(length, 4.2f, 5.4f) / length;
        pivot.localScale = Vector3.one * scale;
        pivot.localPosition = new Vector3(0, b.extents.y * scale, 0);

        var nb = RenderBounds(root);
        var box = root.AddComponent<BoxCollider>();
        box.center = nb.center;
        box.size = nb.size;
        return Save(root, $"{OutDir}/Cars/{root.name}.prefab");
    }

    static GameObject Save(GameObject root, string path)
    {
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // ---------------------------------------------------------------- materials

    static void ConvertToUrp(Material m)
    {
        if (!m || m.shader.name.StartsWith("Universal Render Pipeline")) return;
        var so = new SerializedObject(m);
        var tex = Saved(so, "m_TexEnvs", p => p.FindPropertyRelative("m_Texture").objectReferenceValue as Texture);
        var floats = Saved(so, "m_Floats", p => p.floatValue);
        var colors = Saved(so, "m_Colors", p => p.colorValue);
        T Get<T>(Dictionary<string, T> d, T fallback, params string[] keys)
        {
            foreach (var k in keys) if (d.TryGetValue(k, out var v) && v != null && !v.Equals(default(T))) return v;
            return fallback;
        }

        bool hdrp = floats.ContainsKey("_SurfaceType") || tex.ContainsKey("_BaseColorMap") || tex.ContainsKey("_MaskMap");
        var albedo = Get(tex, null, "_BaseColorMap", "_BaseMap", "_MainTex");
        var color = Get(colors, Color.white, "_BaseColor", "_Color");
        var normal = Get(tex, null, "_NormalMap", "_BumpMap");
        var mask = Get(tex, null, "_MaskMap");
        var metalGloss = Get(tex, null, "_MetallicGlossMap");
        var occlusion = Get(tex, null, "_OcclusionMap");
        var emissionMap = Get(tex, null, "_EmissiveColorMap", "_EmissionMap");
        // HDRP keeps a legacy _EmissionColor that defaults to white, so only trust _EmissiveColor there;
        // Built-in materials only glow if their _EMISSION keyword was on.
        var emission = hdrp ? Get(colors, Color.black, "_EmissiveColor")
            : m.IsKeywordEnabled("_EMISSION") ? Get(colors, Color.black, "_EmissionColor") : Color.black;
        float metallic = Get(floats, 0f, "_Metallic");
        float smooth = hdrp ? Get(floats, 0.5f, "_Smoothness") : Get(floats, 0.5f, "_Glossiness", "_Smoothness");
        bool cutout = Get(floats, 0f, "_AlphaCutoffEnable", "_AlphaClip") > 0.5f || (!hdrp && Mathf.Approximately(Get(floats, 0f, "_Mode"), 1f));
        float cutoff = Get(floats, 0.5f, "_AlphaCutoff", "_Cutoff");
        bool transparent = hdrp ? Get(floats, 0f, "_SurfaceType") > 0.5f : Get(floats, 0f, "_Mode", "_Surface") >= 1.5f;
        bool twoSided = Get(floats, 0f, "_DoubleSidedEnable") > 0.5f || Get(floats, 2f, "_Cull", "_CullMode") < 0.5f;

        m.shader = Shader.Find("Universal Render Pipeline/Lit");
        m.shaderKeywords = Array.Empty<string>();
        m.SetTexture("_BaseMap", albedo);
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smooth);
        if (normal) { m.SetTexture("_BumpMap", normal); m.SetFloat("_BumpScale", Get(floats, 1f, "_NormalScale", "_BumpScale")); m.EnableKeyword("_NORMALMAP"); }
        // HDRP mask map: R metallic, G occlusion, A smoothness — URP reads the same channels.
        var gloss = mask ? mask : metalGloss;
        if (gloss) { m.SetTexture("_MetallicGlossMap", gloss); m.EnableKeyword("_METALLICSPECGLOSSMAP"); if (mask) { m.SetFloat("_Metallic", 1f); m.SetFloat("_Smoothness", Get(floats, 1f, "_SmoothnessRemapMax")); } }
        var ao = mask ? mask : occlusion;
        if (ao) { m.SetTexture("_OcclusionMap", ao); m.EnableKeyword("_OCCLUSIONMAP"); }
        if (emissionMap || emission.maxColorComponent > 0.01f)
        {
            m.SetTexture("_EmissionMap", emissionMap);
            m.SetColor("_EmissionColor", emissionMap && emission.maxColorComponent < 0.01f ? Color.white : emission);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        m.SetFloat("_Cull", twoSided ? 0f : 2f);
        if (cutout)
        {
            m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", cutoff);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetOverrideTag("RenderType", "TransparentCutout");
            m.renderQueue = (int)RenderQueue.AlphaTest;
        }
        else if (transparent)
        {
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
        }
        else
        {
            m.SetFloat("_Surface", 0f);
            m.SetOverrideTag("RenderType", "Opaque");
            m.renderQueue = -1;
        }
        EditorUtility.SetDirty(m);
    }

    static Dictionary<string, T> Saved<T>(SerializedObject so, string list, Func<SerializedProperty, T> read)
    {
        var d = new Dictionary<string, T>();
        var arr = so.FindProperty("m_SavedProperties." + list);
        if (arr == null) return d;
        for (int i = 0; i < arr.arraySize; i++)
        {
            var e = arr.GetArrayElementAtIndex(i);
            d[e.FindPropertyRelative("first").stringValue] = read(e.FindPropertyRelative("second"));
        }
        return d;
    }
}
