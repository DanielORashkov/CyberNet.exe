using System.IO;
using System.Linq;
using CyberNetExamples;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Makes the scenes of the examples and builds them as a program of their own, beside the game: the game's scene list, its web
/// build and its page stay as they are.
///
/// Editor: menu CyberNet > Examples.
/// Command line: Unity.exe -batchmode -quit -projectPath . -executeMethod ExamplesBuild.Windows (or .Web, or .MakeScenes)
/// </summary>
public static class ExamplesBuild
{
    private const string Folder = "Assets/Examples/Scenes", MenuPath = Folder + "/" + ExampleDirector.MenuScene + ".unity", FlashPath = "Assets/Examples/Art/Flash.mat";
    private const string GameScene = "Assets/Scenes/FightSpace.unity", BattleScene = "Assets/Scenes/BattleTest.unity";
    public const string WindowsFolder = "Builds/Examples", WebFolder = "Builds/ExamplesWeb";

    private static readonly (string file, ExampleKind kind)[] Scenes =
    {
        ("1 Training room", ExampleKind.Training), ("2 Parry", ExampleKind.Parry), ("3 Boss in three phases", ExampleKind.Boss),
        ("4 More impact", ExampleKind.Show), ("5 All together", ExampleKind.Everything),
    };

    /// <summary>One scene for each example, with a camera and its ExampleStart, and the menu. Makes only what is not there yet.</summary>
    [MenuItem("CyberNet/Examples/Make the scenes")]
    public static void MakeScenes()
    {
        Material flash = AssetDatabase.LoadAssetAtPath<Material>(FlashPath);
        if (flash == null)
        {
            flash = new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Examples/Art/Flash.shader"));
            AssetDatabase.CreateAsset(flash, FlashPath);
        }
        foreach ((string file, ExampleKind kind) in Scenes) Make<ExampleStart>($"{Folder}/{file}.unity", flash, (int)kind);
        Make<ExampleMenu>(MenuPath, flash, -1);
        AssetDatabase.SaveAssets();
    }

    private static void Make<T>(string path, Material flash, int kind) where T : Component
    {
        if (File.Exists(path)) return;
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Camera camera = new GameObject("Camera").AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.03f, 0.02f, 0.08f);
        camera.orthographic = true;
        var fields = new SerializedObject(new GameObject(typeof(T).Name).AddComponent<T>());
        fields.FindProperty("_flash").objectReferenceValue = flash;
        if (kind >= 0) fields.FindProperty("_example").enumValueIndex = kind;
        fields.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.SaveScene(scene, path);
        Debug.Log($"[Examples] {path}");
    }

    [MenuItem("CyberNet/Examples/Build for Windows")]
    public static void Windows() => Build(BuildTarget.StandaloneWindows64, BuildTargetGroup.Standalone, WindowsFolder, WindowsFolder + "/CyberNet examples.exe");

    [MenuItem("CyberNet/Examples/Build for the web")]
    public static void Web() => Build(BuildTarget.WebGL, BuildTargetGroup.WebGL, WebFolder, WebFolder);

    private static void Build(BuildTarget target, BuildTargetGroup group, string folder, string output)
    {
        MakeScenes();
        if (target == BuildTarget.WebGL)
        {
            // As WebBuild has them.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.template = "PROJECT:CyberNet";
        }
        string name = PlayerSettings.productName;
        FullScreenMode screen = PlayerSettings.fullScreenMode;
        bool ok;
        try
        {
            PlayerSettings.productName = "CyberNet examples"; // its own window title, and its own place for settings
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { MenuPath, GameScene, BattleScene }.Concat(Scenes.Select(s => $"{Folder}/{s.file}.unity")).ToArray(),
                locationPathName = output,
                target = target,
                targetGroup = group,
                options = BuildOptions.None,
            });
            ok = report.summary.result == BuildResult.Succeeded;
            Debug.Log($"[Examples] {report.summary.result}: {report.summary.totalErrors} errors, {report.summary.totalSize / (1024 * 1024)} MB, {report.summary.totalTime} -> {Path.GetFullPath(output)}");
        }
        finally
        {
            PlayerSettings.productName = name;
            PlayerSettings.fullScreenMode = screen;
            AssetDatabase.SaveAssets(); // the build has written the settings to disk with the examples' name in them
        }
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        else if (ok) EditorUtility.RevealInFinder(Path.GetFullPath(output));
    }
}
