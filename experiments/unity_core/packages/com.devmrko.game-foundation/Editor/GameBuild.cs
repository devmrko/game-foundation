using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace GameFoundation.Editor
{
    /// <summary>What a game may change on the shared web page.</summary>
    public sealed class WebPage
    {
        /// <summary>Keeps the downloaded data in the browser for the next visit.</summary>
        public bool KeepInBrowser;

        /// <summary>Most pixels drawn per page pixel. Phones report 2.6 to 3.5, which costs a lot and looks the same as 2. 0: no limit.</summary>
        public int PixelLimit = 2;

        /// <summary>The game object whose PageHidden(int) hears that the tab was hidden (1) or shown (0).</summary>
        public string HiddenListener = "";

        /// <summary>What the game is, for search.</summary>
        public string SearchText = "";
    }

    /// <summary>
    /// Builds a game whose screens are made by code from one small scene. A game's own build class says what is different
    /// (name, template, first scene) and calls these from a menu item or from -executeMethod.
    /// </summary>
    public static class GameBuild
    {
        private const string Template = "GameFoundation";
        public const string MainScene = "Assets/Scenes/Main.unity";
        public const string WebFolder = "Builds/WebGL";

        public static void Describe(string productName, string version, bool runInBackground)
        {
            PlayerSettings.companyName = "devmrko";
            PlayerSettings.productName = productName;
            PlayerSettings.bundleVersion = version;
            PlayerSettings.runInBackground = runInBackground;
        }

        /// <summary>Makes the scene on the first build; <paramref name="create"/> returns the new scene to save.</summary>
        public static void EnsureScene(Func<Scene> create)
        {
            if (!File.Exists(MainScene))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(MainScene));
                EditorSceneManager.SaveScene(create(), MainScene);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainScene, true) };
            AssetDatabase.SaveAssets();
        }

        /// <summary>The web build, in the page every game shares (WebGLTemplates~/GameFoundation).</summary>
        public static void Web(WebPage page)
        {
            CopyTemplate();
            PlayerSettings.WebGL.template = "PROJECT:" + Template;
            PlayerSettings.SetTemplateCustomValue("PIXEL_LIMIT", page.PixelLimit > 0 ? page.PixelLimit.ToString() : "");
            PlayerSettings.SetTemplateCustomValue("HIDDEN_LISTENER", page.HiddenListener);
            PlayerSettings.SetTemplateCustomValue("SEARCH_TEXT", page.SearchText.Replace("\"", "&quot;"));
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = page.KeepInBrowser;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.WebGL.linkerTarget = WebGLLinkerTarget.Wasm;
            PlayerSettings.WebGL.threadsSupport = false;
            Player(WebFolder, BuildTargetGroup.WebGL, BuildTarget.WebGL, BuildOptions.None);
        }

        /// <summary>Unity reads page templates only from Assets, so the shared one is copied there. The copy is not committed.</summary>
        private static void CopyTemplate()
        {
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(GameBuild).Assembly);
            var target = "Assets/WebGLTemplates/" + Template;
            Directory.CreateDirectory(target);
            foreach (var file in Directory.GetFiles(Path.Combine(package.resolvedPath, "WebGLTemplates~", Template)))
                File.Copy(file, Path.Combine(target, Path.GetFileName(file)), true);
            AssetDatabase.Refresh();
        }

        /// <summary>
        /// Builds into an emptied folder. For a web build <paramref name="path"/> is that folder, otherwise the program in it.
        /// In batch mode a failed build ends Unity with exit code 1.
        /// </summary>
        public static void Player(string path, BuildTargetGroup group, BuildTarget target, BuildOptions options)
        {
            if (EditorUserBuildSettings.activeBuildTarget != target) EditorUserBuildSettings.SwitchActiveBuildTarget(group, target);
            var output = Path.GetFullPath(path);
            var folder = target == BuildTarget.WebGL ? output : Path.GetDirectoryName(output);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.CreateDirectory(folder);

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { MainScene },
                locationPathName = output,
                target = target,
                options = options,
            });
            var summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
            {
                Debug.LogError($"[GameBuild] {target} build failed: {summary.result} errors={summary.totalErrors}");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            Debug.Log($"[GameBuild] {target} build succeeded -> {output} ({summary.totalSize / (1024f * 1024f):0.0} MB)");
        }

        /// <summary>Materials made while the game runs need their shaders in the build.</summary>
        public static void IncludeShaders(params string[] names)
        {
            var settings = new SerializedObject(GraphicsSettings.GetGraphicsSettings());
            var list = settings.FindProperty("m_AlwaysIncludedShaders");
            foreach (var name in names)
            {
                var shader = Shader.Find(name);
                if (shader == null) Debug.LogWarning("[GameBuild] missing shader " + name);
                else if (!Contains(list, shader))
                {
                    list.InsertArrayElementAtIndex(list.arraySize);
                    list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = shader;
                }
            }
            settings.ApplyModifiedProperties();
        }

        private static bool Contains(SerializedProperty list, UnityEngine.Object wanted)
        {
            for (var i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == wanted) return true;
            return false;
        }
    }
}
