using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Pressing Play always starts from the first enabled scene in Build Settings,
// and Build/Run builds the standalone player from the same scene list.
[InitializeOnLoad]
public static class FrefeStartup
{
    static FrefeStartup()
    {
        EditorApplication.delayCall += SetPlayModeStartScene;
    }

    static void SetPlayModeStartScene()
    {
        var first = EditorBuildSettings.scenes.FirstOrDefault(s => s.enabled);
        EditorSceneManager.playModeStartScene = first != null
            ? AssetDatabase.LoadAssetAtPath<SceneAsset>(first.path)
            : null;
    }

    [MenuItem("frefe/Build Windows Player")]
    public static void BuildWindows()
    {
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = "Builds/Windows/frefe.exe",
            target = BuildTarget.StandaloneWindows64,
        });
        Debug.Log($"frefe build: {report.summary.result}, {report.summary.totalErrors} errors");
        if (Application.isBatchMode)
            EditorApplication.Exit(report.summary.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
    }
}
