#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Batch builds: WebGL for play, Windows development player for automated screenshots.</summary>
public static class DerbyBuild
{
    private const string Scene = "Assets/Scenes/Main.unity";

    [MenuItem("Derby/Build WebGL")]
    public static void WebGL()
    {
        Prepare();
        PlayerSettings.WebGL.template = "PROJECT:Derby";
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.dataCaching = false;
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
        PlayerSettings.WebGL.linkerTarget = WebGLLinkerTarget.Wasm;
        PlayerSettings.WebGL.threadsSupport = false;
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL);
        Build("Builds/WebGL", BuildTarget.WebGL, BuildOptions.None);
    }

    [MenuItem("Derby/Build Windows capture player")]
    public static void WindowsCapture()
    {
        Prepare();
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.resizableWindow = true;
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);
        Build("Builds/Win/Derby.exe", BuildTarget.StandaloneWindows64, BuildOptions.Development);
    }

    /// <summary>Run once in its own editor session: saves scene and shader settings before any build.</summary>
    public static void PrepareProject()
    {
        Prepare();
        AssetDatabase.SaveAssets();
        Debug.Log("[DerbyBuild] project prepared");
    }

    private static void Build(string path, BuildTarget target, BuildOptions options)
    {
        var full = Path.GetFullPath(path);
        var dir = target == BuildTarget.WebGL ? full : Path.GetDirectoryName(full);
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.CreateDirectory(dir);
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { Scene }, locationPathName = full, target = target, options = options });
        if (report.summary.result != BuildResult.Succeeded)
        {
            Debug.LogError($"[DerbyBuild] {target} build failed: {report.summary.result} errors={report.summary.totalErrors}");
            if (Application.isBatchMode) EditorApplication.Exit(1);
            return;
        }
        Debug.Log($"[DerbyBuild] {target} build succeeded -> {full} ({report.summary.totalSize / (1024f * 1024f):0.0} MB)");
    }

    private static void Prepare()
    {
        PlayerSettings.companyName = "devmrko";
        PlayerSettings.productName = "사계 마장";
        PlayerSettings.bundleVersion = "0.1.0";
        PlayerSettings.runInBackground = true;
        if (!File.Exists(Scene))
        {
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, Scene);
        }
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Scene, true) };
        IncludeShaders("Standard", "Unlit/Color");
        AssetDatabase.SaveAssets();
    }

    /// <summary>Materials are created at runtime, so their shaders must be in the build.</summary>
    private static void IncludeShaders(params string[] names)
    {
        var settings = new SerializedObject(GraphicsSettings.GetGraphicsSettings());
        var list = settings.FindProperty("m_AlwaysIncludedShaders");
        foreach (var name in names)
        {
            var shader = Shader.Find(name);
            if (shader == null) { Debug.LogWarning("[DerbyBuild] missing shader " + name); continue; }
            var found = false;
            for (var i = 0; i < list.arraySize; i++) if (list.GetArrayElementAtIndex(i).objectReferenceValue == shader) found = true;
            if (found) continue;
            list.InsertArrayElementAtIndex(list.arraySize);
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
        }
        settings.ApplyModifiedProperties();
    }
}
#endif
