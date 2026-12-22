using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Builds the game for the web (WebGL) into Builds/WebGL. The output works on any ordinary web host
/// (upload the whole folder, e.g. with FileZilla): files are gzip-compressed and the page can unpack
/// them itself, so the server needs no special settings.
///
/// Editor: menu CyberNet > Build Web.
/// Command line: Unity.exe -batchmode -quit -projectPath . -executeMethod WebBuild.Build
/// </summary>
public static class WebBuild
{
    public const string OutputFolder = "Builds/WebGL";

    [MenuItem("CyberNet/Build Web")]
    public static void BuildFromMenu()
    {
        if (Run()) EditorUtility.RevealInFinder(Path.GetFullPath(OutputFolder));
    }

    /// <summary>Entry point for -executeMethod. Exits with code 1 when the build fails.</summary>
    public static void Build()
    {
        bool ok = Run();
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }

    private static bool Run()
    {
        BuildScenes.Ensure();
        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0)
        {
            Debug.LogError("[WebBuild] No scenes in Build Settings.");
            return false;
        }

        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true; // works even if the server does not send gzip headers
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.WebGL.template = "PROJECT:CyberNet"; // Assets/WebGLTemplates/CyberNet: Unity's page, and one for phones

        if (Directory.Exists(OutputFolder)) Directory.Delete(OutputFolder, true);

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = OutputFolder,
            target = BuildTarget.WebGL,
            targetGroup = BuildTargetGroup.WebGL,
            options = BuildOptions.None,
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;
        Debug.Log($"[WebBuild] {summary.result}: {summary.totalErrors} errors, {summary.totalSize / (1024 * 1024)} MB, {summary.totalTime} -> {Path.GetFullPath(OutputFolder)}");
        return summary.result == BuildResult.Succeeded;
    }
}

/// <summary>
/// The game is played only from FightSpace: it must be the first scene in the build, and BattleTest (the fight
/// that FightSpace loads on top of itself) must be in the build too, or the built game shows only the HUD.
/// Kept that way whenever the editor loads or the scene list changes (e.g. a scene unticked in Build Profiles).
/// </summary>
[InitializeOnLoad]
public static class BuildScenes
{
    public const string EntryScene = "Assets/Scenes/FightSpace.unity";
    public const string BattleScene = "Assets/Scenes/BattleTest.unity";

    static BuildScenes()
    {
        EditorBuildSettings.sceneListChanged += Ensure;
        EditorApplication.delayCall += Ensure;
    }

    /// <summary>FightSpace first and on, BattleTest on. Other scenes are left as they are.</summary>
    public static void Ensure()
    {
        var scenes = EditorBuildSettings.scenes.ToList();
        bool changed = false;
        changed |= Put(scenes, EntryScene, 0);
        int battle = scenes.FindIndex(s => s.path == BattleScene);
        changed |= Put(scenes, BattleScene, battle < 0 ? scenes.Count : battle);
        if (!changed) return;
        EditorBuildSettings.scenes = scenes.ToArray();
        Debug.Log($"[CyberNet] Build scenes: {Path.GetFileNameWithoutExtension(EntryScene)} is the scene the game starts in, " +
                  $"and {Path.GetFileNameWithoutExtension(BattleScene)} (the fight it loads) stays in the build.");
    }

    private static bool Put(System.Collections.Generic.List<EditorBuildSettingsScene> scenes, string path, int index)
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) return false;
        int at = scenes.FindIndex(s => s.path == path);
        if (at == index && scenes[at].enabled) return false;
        if (at >= 0) scenes.RemoveAt(at);
        scenes.Insert(Mathf.Min(index, scenes.Count), new EditorBuildSettingsScene(path, true));
        return true;
    }
}
