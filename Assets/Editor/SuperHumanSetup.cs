using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Imports Assets/Characters/SuperHuman/SuperHuman.fbx as a humanoid and swaps it in
// as the visible character of the third-person PlayerArmature prefab.
public static class SuperHumanSetup
{
    const string Dir = "Assets/Characters/SuperHuman";
    const string ModelPath = Dir + "/SuperHuman.fbx";
    const string PlayerPrefab = "Assets/Starter Assets/Runtime/ThirdPersonController/Prefabs/PlayerArmature.prefab";

    // Source material name in the .blend -> (asset name, colour). The original textures
    // were not packed in the .blend, so these are flat colours.
    static readonly Dictionary<string, (string name, Color color)> Materials = new()
    {
        { "Material",     ("SH_Body", new Color(0.08f, 0.22f, 0.75f)) },
        { "Material.001", ("SH_Head", new Color(0.87f, 0.67f, 0.55f)) },
        { "Material.002", ("SH_Hair", new Color(0.05f, 0.05f, 0.07f)) },
        { "Material.003", ("SH_Eyes", new Color(0.9f, 0.9f, 0.9f)) },
        { "Fabric 127",   ("SH_Cape", new Color(0.8f, 0.08f, 0.08f)) },
    };

    [MenuItem("frefe/Apply SuperHuman Skin")]
    public static void Apply()
    {
        var importer = (ModelImporter)AssetImporter.GetAtPath(ModelPath);
        importer.animationType = ModelImporterAnimationType.Human;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation = false;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        foreach (var (source, (name, color)) in Materials)
        {
            var path = $"{Dir}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(lit);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", 0.35f);
            EditorUtility.SetDirty(mat);
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), source), mat);
        }
        AssetDatabase.SaveAssets();
        importer.SaveAndReimport();

        var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        var avatar = AssetDatabase.LoadAllAssetsAtPath(ModelPath).OfType<Avatar>().FirstOrDefault();
        if (avatar == null || !avatar.isValid || !avatar.isHuman)
        {
            Debug.LogError("SuperHuman: humanoid avatar failed to build");
            return;
        }

        var root = PrefabUtility.LoadPrefabContents(PlayerPrefab);
        try
        {
            // Remove the old mannequin mesh and its skeleton.
            foreach (Transform child in root.transform.Cast<Transform>().ToList())
            {
                bool isSkeleton = child.GetComponentsInChildren<Transform>(true).Any(t => t.name == "Hips");
                if (child.name == "Geometry" || isSkeleton || child.name.StartsWith("SuperHuman") || child.name == "Armature" || child.name == "Superman" || child.name == "cape")
                    Object.DestroyImmediate(child.gameObject);
            }

            // Bones must sit directly under the Animator so the avatar's paths resolve.
            var instance = Object.Instantiate(model);
            foreach (Transform child in instance.transform.Cast<Transform>().ToList())
            {
                child.SetParent(root.transform, false);
                foreach (var t in child.GetComponentsInChildren<Transform>(true))
                    t.gameObject.layer = root.layer;
            }
            Object.DestroyImmediate(instance);

            root.GetComponent<Animator>().avatar = avatar;
            if (!root.TryGetComponent<SuperPowers>(out var powers))
                powers = root.AddComponent<SuperPowers>();
            powers.LaserMaterial = LaserMaterial(lit);
            if (!root.TryGetComponent<CharacterSwitcher>(out var switcher))
                switcher = root.AddComponent<CharacterSwitcher>();
            switcher.Characters = CharacterSwitcher.FindCharacters();
            PrefabUtility.SaveAsPrefabAsset(root, PlayerPrefab);
            Debug.Log("SuperHuman: skin applied to PlayerArmature");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // A saved material keeps the unlit shader in builds, where Shader.Find can't load stripped shaders.
    static Material LaserMaterial(Shader fallback)
    {
        var path = $"{Dir}/SH_Laser.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? fallback);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", new Color(1f, 0.1f, 0.05f) * 4f);
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        return mat;
    }

    // Batch-mode entry: apply the skin, then build the Windows player.
    public static void ApplyAndBuild()
    {
        Apply();
        FrefeStartup.BuildWindows();
    }
}
