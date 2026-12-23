using System;
using System.IO;
using System.Linq;
using Frefe.City;
using UnityEditor;
using UnityEngine;

// Low-poly tree and grass prefabs for the island terrain. Terrain trees and detail meshes need a single
// renderer on the prefab root and instancing-enabled materials, so they're built here rather than imported.
public static class CountrysideAssets
{
    const string Dir = "Assets/City/Trees";

    // Pine, tall pine, then a round broadleaf tree (Countryside expects the round one last).
    public static GameObject[] Trees(Material trunk, Material needles, Material leaves)
    {
        Directory.CreateDirectory(Dir);
        return new[]
        {
            Tree("Pine", trunk, needles, 0.4f, (t, l) =>
            {
                t.Cylinder(Matrix4x4.identity, 0.35f, 0.18f, 4f, 7, 2f, false);
                for (int k = 0; k < 4; k++)
                    l.Cylinder(Matrix4x4.Translate(new Vector3(0, 2f + k * 2.3f, 0)), 3.3f - k * 0.7f, 0.05f, 3.8f - k * 0.3f, 9, 2f, false);
            }),
            Tree("PineTall", trunk, needles, 0.35f, (t, l) =>
            {
                t.Cylinder(Matrix4x4.identity, 0.3f, 0.15f, 6f, 7, 2f, false);
                for (int k = 0; k < 6; k++)
                    l.Cylinder(Matrix4x4.Translate(new Vector3(0, 3.5f + k * 2f, 0)), 2.4f - k * 0.35f, 0.05f, 3.2f, 8, 2f, false);
            }),
            Tree("RoundTree", trunk, leaves, 0.4f, (t, l) =>
            {
                t.Cylinder(Matrix4x4.identity, 0.32f, 0.22f, 3.4f, 7, 1.5f, false);
                l.Cylinder(Matrix4x4.Translate(new Vector3(0, 2.4f, 0)), 1f, 3.1f, 1.7f, 9, 2f, false);
                l.Cylinder(Matrix4x4.Translate(new Vector3(0, 4.1f, 0)), 3.1f, 0.6f, 3.2f, 9, 2f);
            }),
        };
    }

    static GameObject Tree(string name, Material trunkMat, Material leafMat, float radius, Action<MeshBuilder, MeshBuilder> build)
    {
        var t = new MeshBuilder();
        var l = new MeshBuilder();
        build(t, l);
        var mesh = new Mesh { name = name };
        mesh.CombineMeshes(new[] { new CombineInstance { mesh = t.ToMesh("t") }, new CombineInstance { mesh = l.ToMesh("l") } }, false, false);
        mesh.RecalculateBounds();
        mesh = SaveMesh(mesh, name);

        var go = new GameObject(name);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterials = new[] { trunkMat, leafMat };
        var cap = go.AddComponent<CapsuleCollider>();
        cap.radius = radius;
        cap.height = 5f;
        cap.center = new Vector3(0, 2.5f, 0);
        return SavePrefab(go, name);
    }

    // Three crossed quads with upward normals so the grass lights like the ground under it.
    public static GameObject GrassTuft(Material mat)
    {
        Directory.CreateDirectory(Dir);
        var b = new MeshBuilder();
        for (int k = 0; k < 3; k++)
        {
            var m = Matrix4x4.Rotate(Quaternion.Euler(0, k * 60f, 0));
            b.Face(m, new Vector3(-0.45f, 0, 0), new Vector3(0.9f, 0, 0), new Vector3(0, 0.7f, 0), Vector2.zero, Vector2.one);
        }
        var mesh = b.ToMesh("GrassTuft");
        mesh.normals = Enumerable.Repeat(Vector3.up, mesh.vertexCount).ToArray();
        mesh = SaveMesh(mesh, "GrassTuft");
        var go = new GameObject("GrassTuft");
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return SavePrefab(go, "GrassTuft");
    }

    static Mesh SaveMesh(Mesh mesh, string name)
    {
        var path = $"{Dir}/{name}.mesh";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
        return AssetDatabase.LoadAssetAtPath<Mesh>(path);
    }

    static GameObject SavePrefab(GameObject go, string name)
    {
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{Dir}/{name}.prefab");
        UnityEngine.Object.DestroyImmediate(go);
        return prefab;
    }
}
