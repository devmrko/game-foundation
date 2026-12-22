#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Renders a horse and jockey from fixed angles to PNG files, for checking models without a full build.</summary>
public static class DerbyStudio
{
    public static void Render()
    {
        var args = Environment.GetCommandLineArgs();
        var at = Array.IndexOf(args, "-studio-out");
        var dir = at >= 0 ? args[at + 1] : "Logs/studio";
        Directory.CreateDirectory(dir);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        DerbyHorse.KoreanFont = Resources.Load<Font>("Derby/GameFoundationKR");
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional; sun.transform.rotation = Quaternion.Euler(45, -30, 0); sun.intensity = 1.2f; sun.shadows = LightShadows.Soft;
        RenderSettings.ambientLight = new Color(0.55f, 0.6f, 0.65f);
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane); ground.transform.localScale = Vector3.one * 5;
        ground.GetComponent<Renderer>().sharedMaterial = DerbyTrack.Mat(new Color(0.35f, 0.6f, 0.3f), 0.1f);
        var camGo = new GameObject("Cam"); var cam = camGo.AddComponent<Camera>(); cam.backgroundColor = new Color(0.7f, 0.82f, 0.95f); cam.clearFlags = CameraClearFlags.SolidColor; cam.fieldOfView = 35;
        var root = new GameObject("Root").transform;
        var horse = DerbyHorse.Create(root, 3, 2, true);
        horse.SetBettors("민트·도토리", true);
        float[] phases = { 0f, 0.25f, 0.5f };
        foreach (var ph in phases)
        {
            horse.Pose(0f, 0f, 20f, 1f);
            horse.Pose(0f, 0f, 20f, 7.5f * ph / 20f + 0.0001f);
            horse.ApplyRig();
            ground.transform.position = new Vector3(horse.transform.position.x, horse.transform.position.y - 0.01f, horse.transform.position.z);
            var h = horse.transform;
            Shot(cam, h, h.position + h.right * 6f + Vector3.up * 1.6f, h.position + Vector3.up * 1.3f, $"{dir}/side-{ph:0.00}.png");
        }
        var t = horse.transform;
        Shot(cam, t, t.position + t.forward * 5f + t.right * 3f + Vector3.up * 2.2f, t.position + Vector3.up * 1.5f, $"{dir}/front34.png");
        Shot(cam, t, t.position - t.forward * 6f + t.right * 3f + Vector3.up * 3f, t.position + Vector3.up * 1.5f, $"{dir}/back34.png");
        horse.Pose(0f, 0f, 0f, 0.5f); horse.ApplyRig();
        Shot(cam, t, t.position + t.right * 6f + Vector3.up * 1.6f, t.position + Vector3.up * 1.3f, $"{dir}/idle.png");
        Debug.Log("[Studio] done " + dir);
    }

    /// <summary>Each horse's costume from the side and front three-quarter (-executeMethod DerbyStudio.RenderCostumes).</summary>
    public static void RenderCostumes()
    {
        var args = Environment.GetCommandLineArgs();
        var at = Array.IndexOf(args, "-studio-out");
        var dir = at >= 0 ? args[at + 1] : "Logs/studio";
        Directory.CreateDirectory(dir);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        DerbyHorse.KoreanFont = Resources.Load<Font>("Derby/GameFoundationKR");
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional; sun.transform.rotation = Quaternion.Euler(40, -40, 0); sun.intensity = 1.2f;
        RenderSettings.ambientLight = new Color(0.6f, 0.62f, 0.66f);
        var camGo = new GameObject("Cam"); var cam = camGo.AddComponent<Camera>(); cam.backgroundColor = new Color(0.7f, 0.82f, 0.95f); cam.clearFlags = CameraClearFlags.SolidColor; cam.fieldOfView = 35;
        for (var n = 1; n <= 8; n++)
        {
            var root = new GameObject("Root" + n).transform;
            var horse = DerbyHorse.Create(root, n, n - 1, true);
            horse.Pose(0f, 0f, 0f, 0.5f); horse.ApplyRig();
            var t = horse.transform;
            Shot(cam, t, t.position + t.forward * 4.2f + t.right * 2.6f + Vector3.up * 2.4f, t.position + t.forward * 0.6f + Vector3.up * 1.7f, $"{dir}/costume-{n}-front.png");
            Shot(cam, t, t.position + t.right * 5.5f + Vector3.up * 1.8f, t.position + Vector3.up * 1.5f, $"{dir}/costume-{n}-side.png");
            // Physics horses live in their own root object; remove it too (OnDestroy does not run in edit mode).
            foreach (var tr in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (tr != null && tr.parent == null && tr.name.StartsWith("PhysicsHorse")) UnityEngine.Object.DestroyImmediate(tr.gameObject);
            UnityEngine.Object.DestroyImmediate(horse.gameObject);
            UnityEngine.Object.DestroyImmediate(root.gameObject);
        }
        Debug.Log("[Studio] costumes done " + dir);
    }

    private static void Shot(Camera cam, Transform h, Vector3 pos, Vector3 look, string file)
    {
        cam.transform.position = pos; cam.transform.LookAt(look);
        var rt = new RenderTexture(900, 600, 24); cam.targetTexture = rt; cam.Render();
        RenderTexture.active = rt; var tex = new Texture2D(900, 600, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 900, 600), 0, 0); tex.Apply();
        File.WriteAllBytes(file, tex.EncodeToPNG()); RenderTexture.active = null; cam.targetTexture = null;
    }
}
#endif
