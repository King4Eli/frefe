using System;
using System.IO;
using System.Linq;
using Frefe.City;
using Frefe.UI;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Generates the city's textures, materials and post-processing, then builds Assets/Scenes/City.unity
// with the SuperHuman player, camera rig, city generator and minimap HUD.
public static class CitySceneBuilder
{
    const string Root = "Assets/City";
    const string TexDir = Root + "/Textures";
    const string MatDir = Root + "/Materials";
    const string ScenePath = "Assets/Scenes/City.unity";
    const string Prefabs = "Assets/Starter Assets/Runtime/ThirdPersonController/Prefabs/";
    const string OldSample = "Assets/Starter Assets/Sample";
    const int MapLayer = 30;

    [MenuItem("frefe/Build City Scene")]
    public static void Build()
    {
        Directory.CreateDirectory(TexDir);
        Directory.CreateDirectory(MatDir);
        Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
        NameLayer(MapLayer, "Minimap");

        var mats = CreateMaterials();
        var post = CreatePostProfile();
        var sky = Mat("Sky", Shader.Find("Skybox/Procedural"), m =>
        {
            m.SetFloat("_SunSize", 0.035f);
            m.SetFloat("_SunSizeConvergence", 6f);
            m.SetFloat("_AtmosphereThickness", 0.85f);
            m.SetColor("_SkyTint", new Color(0.46f, 0.55f, 0.68f));
            m.SetColor("_GroundColor", new Color(0.42f, 0.4f, 0.38f));
            m.SetFloat("_Exposure", 1.25f);
        });

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Sun: warm mid-afternoon light from the south so north-facing views are front-lit.
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.92f, 0.8f);
        sun.intensity = 1.9f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.85f;
        sun.transform.rotation = Quaternion.Euler(40f, 25f, 0f);

        var volume = new GameObject("PostFX").AddComponent<Volume>();
        volume.isGlobal = true;
        volume.sharedProfile = post;

        var city = new GameObject("City").AddComponent<CityGenerator>();
        city.materials = mats;
        city.prefabs = AssetDatabase.LoadAssetAtPath<CityPrefabs>(Root + "/CityPrefabs.asset");
        city.mapLayer = MapLayer;

        // Player on the sidewalk next to the central intersection, looking up the avenue.
        var player = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "PlayerArmature.prefab"));
        player.transform.SetPositionAndRotation(new Vector3(10f, 0.2f, 14f), Quaternion.identity);

        var mainCam = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "MainCamera.prefab"));
        var cam = mainCam.GetComponent<Camera>();
        cam.cullingMask &= ~(1 << MapLayer);
        cam.farClipPlane = 3000f;
        if (!mainCam.TryGetComponent<UniversalAdditionalCameraData>(out var camData))
            camData = mainCam.AddComponent<UniversalAdditionalCameraData>();
        camData.renderPostProcessing = true;
        camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;

        var followGo = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "PlayerFollowCamera.prefab"));
        var follow = followGo.GetComponent<CinemachineCamera>();
        follow.Follow = player.GetComponentsInChildren<Transform>().First(t => t.name == "PlayerCameraRoot");
        var lens = follow.Lens;
        lens.FarClipPlane = 3000f;
        lens.FieldOfView = 50f;
        follow.Lens = lens;

        var hud = new GameObject("HUD").AddComponent<Minimap>();
        hud.player = player.transform;
        hud.city = city;

        RenderSettings.skybox = sky;
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.62f, 0.7f, 0.82f);
        RenderSettings.ambientEquatorColor = new Color(0.58f, 0.56f, 0.52f);
        RenderSettings.ambientGroundColor = new Color(0.3f, 0.27f, 0.24f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.74f, 0.8f, 0.86f);
        RenderSettings.fogStartDistance = 140f;
        RenderSettings.fogEndDistance = 1500f;
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;

        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

        // Longer shadows so towers shade the street.
        foreach (var guid in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset", new[] { "Assets/Settings" }))
        {
            var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(guid));
            rp.shadowDistance = 220f;
            EditorUtility.SetDirty(rp);
        }

        if (AssetDatabase.IsValidFolder(OldSample)) AssetDatabase.DeleteAsset(OldSample);
        AssetDatabase.SaveAssets();
        Debug.Log("City scene built: " + ScenePath);
    }

    public static void ImportBuildAndPlayer()
    {
        CityAssetImporter.Run();
        BuildAndPlayer();
    }

    public static void BuildAndPlayer()
    {
        Build();
        FrefeStartup.BuildWindows();
    }

    // ---------------------------------------------------------------- materials

    static CityMaterials CreateMaterials()
    {
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        var unlit = Shader.Find("Universal Render Pipeline/Unlit");
        var path = Root + "/CityMaterials.asset";
        var m = AssetDatabase.LoadAssetAtPath<CityMaterials>(path);
        if (m == null) { m = ScriptableObject.CreateInstance<CityMaterials>(); AssetDatabase.CreateAsset(m, path); }

        m.hillTile = 45f;
        m.asphalt = Surface("Asphalt", 512, CityTextures.Asphalt, 0.3f);
        m.sidewalk = Surface("Sidewalk", 256, CityTextures.Sidewalk, 0.18f);
        m.concrete = Surface("Concrete", 256, CityTextures.Concrete, 0.15f);
        m.grass = Surface("Grass", 256, CityTextures.Grass, 0.08f);
        m.hillGrass = Surface("HillGrass", 256, CityTextures.HillGrass, 0.05f);
        m.rock = Surface("Rock", 256, CityTextures.Rock, 0.12f);
        m.sand = Surface("Sand", 256, CityTextures.Sand, 0.1f);
        m.roof = Surface("Roof", 256, CityTextures.Roof, 0.1f);
        m.treeLeaf = Surface("TreeLeaf", 128, CityTextures.TreeLeaf, 0.15f);
        m.palmTrunk = Surface("PalmTrunk", 128, CityTextures.PalmTrunk, 0.1f);
        m.paintWhite = Plain("PaintWhite", new Color(0.92f, 0.92f, 0.9f), 0.3f);
        m.paintYellow = Plain("PaintYellow", new Color(0.95f, 0.75f, 0.15f), 0.3f);
        m.metal = Plain("Metal", new Color(0.24f, 0.25f, 0.26f), 0.55f, 0.7f);
        m.signalHousing = Plain("SignalHousing", new Color(0.12f, 0.12f, 0.1f), 0.4f);
        m.lampHead = Emissive("LampHead", new Color(0.85f, 0.85f, 0.8f), new Color(1f, 0.95f, 0.8f) * 0.4f);
        m.bulbRed = Emissive("BulbRed", new Color(0.25f, 0.03f, 0.02f), new Color(0.02f, 0, 0));
        m.bulbYellow = Emissive("BulbYellow", new Color(0.25f, 0.16f, 0.02f), new Color(0.02f, 0.01f, 0));
        m.bulbGreen = Emissive("BulbGreen", new Color(0.03f, 0.25f, 0.1f), new Color(0, 0.02f, 0.01f));
        m.taillight = Emissive("Taillight", new Color(0.5f, 0.02f, 0.02f), new Color(1f, 0.05f, 0.03f) * 1.5f);
        m.carGlass = Plain("CarGlass", new Color(0.05f, 0.07f, 0.09f), 0.95f, 0.3f);
        m.tire = Plain("Tire", new Color(0.06f, 0.06f, 0.06f), 0.2f);

        // Water: smooth, tinted, with a tiling ripple normal map that the generator scrolls.
        var waterN = SaveTexture("WaterNormal", 256, 256, CityTextures.NormalMap(256, CityTextures.WaterHeight, 6f), TexKind.Normal);
        m.water = Mat("Water", lit, x =>
        {
            x.SetColor("_BaseColor", new Color(0.08f, 0.3f, 0.4f));
            x.SetFloat("_Smoothness", 0.93f);
            x.SetFloat("_Metallic", 0.1f);
            x.SetTexture("_BumpMap", waterN);
            x.SetFloat("_BumpScale", 0.6f);
            x.EnableKeyword("_NORMALMAP");
        });

        // Palm fronds: alpha-tested and double-sided.
        var frond = SaveTexture("PalmFrond", 128, 256, CityTextures.Fill(128, 256, CityTextures.PalmFrond), TexKind.Alpha);
        m.palmLeaf = Mat("PalmLeaf", lit, x =>
        {
            x.SetTexture("_BaseMap", frond);
            x.SetColor("_BaseColor", Color.white);
            x.SetFloat("_Smoothness", 0.2f);
            x.SetFloat("_AlphaClip", 1f);
            x.SetFloat("_Cutoff", 0.5f);
            x.SetFloat("_Cull", 0f);
            x.EnableKeyword("_ALPHATEST_ON");
            x.renderQueue = (int)RenderQueue.AlphaTest;
            x.SetOverrideTag("RenderType", "TransparentCutout");
            x.doubleSidedGI = true;
        });

        string[] names = { "GlassBlue", "GlassDark", "WhiteModern", "Concrete", "Brick", "StuccoPeach", "StuccoMint" };
        m.facades = new Material[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            CityTextures.Facade(CityTextures.Styles[i], 128, i * 31 + 7, out var albedo, out var mask);
            var a = SaveTexture("Facade" + names[i], 512, 512, albedo, TexKind.Color);
            var k = SaveTexture("Facade" + names[i] + "_Mask", 512, 512, mask, TexKind.Mask);
            m.facades[i] = Textured("Facade" + names[i], a, k);
        }
        CityTextures.Storefront(128, out var sa, out var sm, out int sw);
        m.storefront = Textured("Storefront", SaveTexture("Storefront", sw, 128, sa, TexKind.Color), SaveTexture("Storefront_Mask", sw, 128, sm, TexKind.Mask));

        m.awnings = new[]
        {
            Plain("AwningRed", new Color(0.7f, 0.12f, 0.1f), 0.2f),
            Plain("AwningGreen", new Color(0.1f, 0.4f, 0.25f), 0.2f),
            Plain("AwningNavy", new Color(0.1f, 0.15f, 0.35f), 0.2f),
            Plain("AwningCream", new Color(0.9f, 0.85f, 0.7f), 0.2f),
        };
        var paints = new (string, Color)[]
        {
            ("White", new Color(0.9f, 0.9f, 0.9f)), ("Black", new Color(0.04f, 0.04f, 0.05f)), ("Silver", new Color(0.6f, 0.62f, 0.64f)),
            ("Red", new Color(0.6f, 0.05f, 0.04f)), ("Blue", new Color(0.06f, 0.18f, 0.5f)), ("Yellow", new Color(0.9f, 0.7f, 0.1f)),
            ("Green", new Color(0.1f, 0.3f, 0.2f)),
        };
        m.carPaints = paints.Select(p => Plain("CarPaint" + p.Item1, p.Item2, 0.85f, 0.5f)).ToArray();

        m.mapLand = Flat("MapLand", unlit, new Color(0.27f, 0.3f, 0.27f));
        m.mapBeach = Flat("MapBeach", unlit, new Color(0.55f, 0.52f, 0.4f));
        m.mapRoad = Flat("MapRoad", unlit, new Color(0.72f, 0.74f, 0.76f));
        m.mapBlock = Flat("MapBlock", unlit, new Color(0.33f, 0.36f, 0.35f));
        m.mapBuilding = Flat("MapBuilding", unlit, new Color(0.42f, 0.45f, 0.44f));
        m.mapPark = Flat("MapPark", unlit, new Color(0.28f, 0.45f, 0.3f));

        EditorUtility.SetDirty(m);
        AssetDatabase.SaveAssets();
        return m;

        Material Surface(string name, int size, Func<float, float, Color> f, float smooth)
        {
            var tex = SaveTexture(name, size, size, CityTextures.Fill(size, size, f), TexKind.Color);
            return Mat(name, lit, x => { x.SetTexture("_BaseMap", tex); x.SetColor("_BaseColor", Color.white); x.SetFloat("_Smoothness", smooth); x.SetFloat("_Metallic", 0); });
        }
        Material Plain(string name, Color c, float smooth, float metal = 0f) =>
            Mat(name, lit, x => { x.SetColor("_BaseColor", c); x.SetFloat("_Smoothness", smooth); x.SetFloat("_Metallic", metal); });
        Material Emissive(string name, Color c, Color e) => Mat(name, lit, x =>
        {
            x.SetColor("_BaseColor", c);
            x.SetFloat("_Smoothness", 0.6f);
            x.SetColor("_EmissionColor", e);
            x.EnableKeyword("_EMISSION");
            x.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        });
        Material Textured(string name, Texture2D albedo, Texture2D mask) => Mat(name, lit, x =>
        {
            x.SetTexture("_BaseMap", albedo);
            x.SetColor("_BaseColor", Color.white);
            x.SetTexture("_MetallicGlossMap", mask);
            x.SetFloat("_Smoothness", 1f);
            x.SetFloat("_Metallic", 1f);
            x.EnableKeyword("_METALLICSPECGLOSSMAP");
        });
        static Material Flat(string name, Shader s, Color c) => Mat(name, s, x => x.SetColor("_BaseColor", c));
    }

    static Material Mat(string name, Shader shader, Action<Material> setup)
    {
        var path = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(shader) { name = name };
            AssetDatabase.CreateAsset(m, path);
        }
        else m.shader = shader;
        setup(m);
        EditorUtility.SetDirty(m);
        return m;
    }

    enum TexKind { Color, Mask, Normal, Alpha }

    static Texture2D SaveTexture(string name, int w, int h, Color32[] px, TexKind kind)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.SetPixels32(px);
        tex.Apply();
        var path = $"{TexDir}/{name}.png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);

        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.wrapMode = TextureWrapMode.Repeat;
        imp.mipmapEnabled = true;
        imp.anisoLevel = 8;
        imp.textureType = kind == TexKind.Normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        imp.sRGBTexture = kind is TexKind.Color or TexKind.Alpha;
        imp.alphaSource = kind is TexKind.Mask or TexKind.Alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
        imp.alphaIsTransparency = kind == TexKind.Alpha;
        imp.mipMapsPreserveCoverage = kind == TexKind.Alpha;
        imp.alphaTestReferenceValue = 0.5f;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ---------------------------------------------------------------- post-processing

    static VolumeProfile CreatePostProfile()
    {
        var path = Root + "/CityPostFX.asset";
        AssetDatabase.DeleteAsset(path);
        var p = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(p, path);

        var tone = p.Add<Tonemapping>(true);
        tone.mode.Override(TonemappingMode.ACES);
        var bloom = p.Add<Bloom>(true);
        bloom.threshold.Override(1.0f);
        bloom.intensity.Override(0.6f);
        bloom.scatter.Override(0.7f);
        var color = p.Add<ColorAdjustments>(true);
        color.postExposure.Override(0.35f);
        color.contrast.Override(14f);
        color.saturation.Override(18f);
        var wb = p.Add<WhiteBalance>(true);
        wb.temperature.Override(10f);
        wb.tint.Override(2f);
        var vignette = p.Add<Vignette>(true);
        vignette.intensity.Override(0.24f);
        vignette.smoothness.Override(0.45f);
        var smh = p.Add<ShadowsMidtonesHighlights>(true);
        smh.shadows.Override(new Vector4(0.95f, 0.98f, 1.08f, 0f));
        smh.highlights.Override(new Vector4(1.06f, 1.0f, 0.92f, 0f));

        foreach (var c in p.components) AssetDatabase.AddObjectToAsset(c, p);
        EditorUtility.SetDirty(p);
        AssetDatabase.SaveAssets();
        return p;
    }

    static void NameLayer(int index, string name)
    {
        var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var layers = tm.FindProperty("layers");
        var prop = layers.GetArrayElementAtIndex(index);
        if (string.IsNullOrEmpty(prop.stringValue)) { prop.stringValue = name; tm.ApplyModifiedProperties(); }
    }
}
