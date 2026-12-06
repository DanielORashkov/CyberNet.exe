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
        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0)
        {
            Debug.LogError("[WebBuild] No scenes in Build Settings.");
            return false;
        }

        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true; // works even if the server does not send gzip headers
        PlayerSettings.WebGL.dataCaching = true;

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
