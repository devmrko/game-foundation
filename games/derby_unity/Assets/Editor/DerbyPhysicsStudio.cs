#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Steps the physics horses in the editor and renders side views, to tune them without a build.</summary>
public static class DerbyPhysicsStudio
{
    public static void Render()
    {
        var args = Environment.GetCommandLineArgs();
        var at = Array.IndexOf(args, "-studio-out");
        var dir = at >= 0 ? args[at + 1] : "Logs/pstudio";
        Directory.CreateDirectory(dir);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var previousMode = Physics.simulationMode;
        Physics.simulationMode = SimulationMode.Script;
        try { Run(dir); } finally { Physics.simulationMode = previousMode; }
    }

    private static void Run(string dir)
    {
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional; sun.transform.rotation = Quaternion.Euler(45, -30, 0); sun.shadows = LightShadows.Soft;
        RenderSettings.ambientLight = new Color(0.55f, 0.6f, 0.65f);
        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.transform.position = new Vector3(0, -0.5f, 200); ground.transform.localScale = new Vector3(60, 1, 600);
        ground.GetComponent<Renderer>().sharedMaterial = DerbyTrack.Mat(new Color(0.72f, 0.56f, 0.40f), 0.05f);
        for (var z = 0; z < 400; z += 10)
        {
            var m = GameObject.CreatePrimitive(PrimitiveType.Cube); m.transform.position = new Vector3(-3, 0.5f, z); m.transform.localScale = new Vector3(0.2f, 1, 0.2f);
        }
        var cam = new GameObject("Cam").AddComponent<Camera>(); cam.backgroundColor = new Color(0.7f, 0.82f, 0.95f); cam.clearFlags = CameraClearFlags.SolidColor; cam.fieldOfView = 40;

        var prefab = Resources.Load<GameObject>("Derby/Models/Horse");
        AnimationClip gallop = null;
        foreach (var c in Resources.LoadAll<AnimationClip>("Derby/Models/Horse")) if (c.name == "Gallop") gallop = c;
        var hoof = new PhysicsMaterial("Hoof") { dynamicFriction = 1.0f, staticFriction = 1.2f, frictionCombine = PhysicsMaterialCombine.Maximum };
        float[] assists = { 1f, 0.6f, 0.25f };
        PhysicsHorse.DriveScale = 1.5f;
        var horses = new PhysicsHorse[assists.Length];
        for (var i = 0; i < assists.Length; i++)
            horses[i] = new PhysicsHorse(prefab, gallop, new Vector3(i * 3f, 0, 0), Vector3.forward, assists[i], new Color(0.45f + i * 0.15f, 0.25f + i * 0.1f, 0.13f), hoof);

        const float dt = 0.01f;
        var shots = new[] { 0.3f, 1f, 1.5f, 2f, 2.6f, 3.2f, 4f, 5f, 6f };
        var next = 0;
        for (var step = 0; step <= 600 && next < shots.Length; step++)
        {
            var t = step * dt;
            foreach (var h in horses) { h.TargetSpeed = Mathf.Min(16f, t * 6f); h.Step(dt); }
            Physics.Simulate(dt);
            foreach (var h in horses) h.FollowBody();
            if (t + 1e-4f >= shots[next])
            {
                var c = (horses[0].Position + horses[1].Position + horses[2].Position) / 3f;
                Debug.Log($"[PStudio] t={t:0.00} " + string.Join(" | ", Array.ConvertAll(horses, h => $"a={h.Assist} z={h.Position.z:0.0} y={h.Position.y:0.00} v={h.Speed:0.0} fallen={h.Fallen}")));
                
                cam.transform.position = c + new Vector3(9f, 1.8f, 0); cam.transform.LookAt(c + Vector3.up * 0.8f);
                Shot(cam, $"{dir}/p-{shots[next]:0.0}.png");
                next++;
            }
        }
        Debug.Log("[PStudio] done");
    }

    private static void Shot(Camera cam, string file)
    {
        var rt = new RenderTexture(900, 500, 24); cam.targetTexture = rt; cam.Render(); cam.Render();
        RenderTexture.active = rt; var tex = new Texture2D(900, 500, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 900, 500), 0, 0); tex.Apply();
        File.WriteAllBytes(file, tex.EncodeToPNG()); RenderTexture.active = null; cam.targetTexture = null;
    }
}
#endif
