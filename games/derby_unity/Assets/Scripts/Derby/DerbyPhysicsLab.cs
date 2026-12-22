using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Experiment page (URL contains "derby-physics", or -derby-physics on desktop): four physics horses run down a
/// straight with different helper strength (100 %, 60 %, 30 %, 0 %). Restarts after 160 m or when all have stopped.
/// Space or click restarts. With "derby-capture" in the URL it logs screenshot markers for the capture driver.
/// </summary>
public sealed class DerbyPhysicsLab : MonoBehaviour
{
    private static readonly float[] Assists = { 1f, 0.6f, 0.3f, 0f };
    private static readonly Color[] Coats =
    {
        new Color(0.45f, 0.25f, 0.13f), new Color(0.78f, 0.76f, 0.72f), new Color(0.15f, 0.11f, 0.09f), new Color(0.68f, 0.42f, 0.20f)
    };

    private PhysicsHorse[] _horses;
    private TextMesh[] _labels;
    private Camera _cam;
    private GameObject _prefab;
    private AnimationClip _gallop;
    private PhysicsMaterial _hoof;
    private Font _font;
    private float _started;
    private Vector3 _camPos;

    public static bool Requested =>
        (Application.platform == RuntimePlatform.WebGLPlayer && Application.absoluteURL.Contains("derby-physics")) ||
        Array.IndexOf(Environment.GetCommandLineArgs(), "-derby-physics") >= 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (Requested) new GameObject("DerbyPhysicsLab").AddComponent<DerbyPhysicsLab>();
    }

    private void Start()
    {
        Time.fixedDeltaTime = 0.01f;
        Physics.simulationMode = SimulationMode.FixedUpdate;
        _font = Resources.Load<Font>("Derby/GameFoundationKR");
        _prefab = Resources.Load<GameObject>("Derby/Models/Horse");
        foreach (var c in Resources.LoadAll<AnimationClip>("Derby/Models/Horse")) if (c.name == "Gallop") _gallop = c;
        _hoof = new PhysicsMaterial("Hoof") { dynamicFriction = 1.0f, staticFriction = 1.2f, frictionCombine = PhysicsMaterialCombine.Maximum };
        PhysicsHorse.DriveScale = 1.5f;

        _cam = Camera.main;
        if (_cam == null) _cam = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
        _cam.clearFlags = CameraClearFlags.Skybox;
        _cam.fieldOfView = 45f;
        _cam.farClipPlane = 1500f;
        var sun = FindAnyObjectByType<Light>();
        if (sun == null) sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
        sun.shadows = LightShadows.Soft;
        QualitySettings.shadowDistance = 80f;

        BuildGround();
        Spawn();
        if (Application.platform == RuntimePlatform.WebGLPlayer && Application.absoluteURL.Contains("derby-capture")) StartCoroutine(Capture());
    }

    private void BuildGround()
    {
        var dirt = DerbyTrack.Mat(new Color(0.72f, 0.56f, 0.40f), 0.05f);
        var grass = DerbyTrack.Mat(new Color(0.36f, 0.58f, 0.30f), 0.05f);
        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.transform.position = new Vector3(4.5f, -0.5f, 120f);
        ground.transform.localScale = new Vector3(16f, 1f, 320f);
        ground.GetComponent<Renderer>().sharedMaterial = dirt;
        var field = GameObject.CreatePrimitive(PrimitiveType.Plane);
        Destroy(field.GetComponent<Collider>());
        field.transform.position = new Vector3(4.5f, -0.02f, 120f);
        field.transform.localScale = new Vector3(60f, 1f, 60f);
        field.GetComponent<Renderer>().sharedMaterial = grass;
        var white = new Material(Shader.Find("Unlit/Color")) { color = new Color(0.97f, 0.97f, 0.95f) };
        foreach (var x in new[] { -3.5f, 12.5f })
        {
            DerbyTrack.Prim(PrimitiveType.Cube, null, new Vector3(x, 1.0f, 120f), new Vector3(0.1f, 0.12f, 320f), white);
            for (var z = -40f; z < 280f; z += 5f) DerbyTrack.Prim(PrimitiveType.Cube, null, new Vector3(x, 0.5f, z), new Vector3(0.08f, 1f, 0.08f), white);
        }
        var yellow = DerbyTrack.Mat(new Color(0.95f, 0.75f, 0.15f), 0.3f);
        for (var z = 0; z <= 160; z += 40)
            DerbyTrack.Prim(PrimitiveType.Cylinder, null, new Vector3(-4.5f, 1.6f, z), new Vector3(0.14f, 1.6f, 0.14f), yellow);
    }

    private void Spawn()
    {
        if (_horses != null)
            foreach (var h in _horses) h.Dispose();
        if (_labels != null)
            foreach (var l in _labels) Destroy(l.gameObject);
        _horses = new PhysicsHorse[Assists.Length];
        _labels = new TextMesh[Assists.Length];
        for (var i = 0; i < Assists.Length; i++)
        {
            _horses[i] = new PhysicsHorse(_prefab, _gallop, new Vector3(i * 3f, 0, 0), Vector3.forward, Assists[i], Coats[i], _hoof);
            var go = new GameObject("Label");
            var tm = go.AddComponent<TextMesh>();
            tm.font = _font;
            go.GetComponent<MeshRenderer>().sharedMaterial = _font.material;
            tm.text = $"보조 {Assists[i] * 100:0}%";
            tm.fontSize = 64;
            tm.characterSize = 0.05f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.color = Color.white;
            _labels[i] = tm;
        }
        _started = Time.time;
        _camPos = new Vector3(18f, 4f, -6f);
    }

    private void FixedUpdate()
    {
        if (_horses == null) return;
        var t = Time.time - _started;
        foreach (var h in _horses)
        {
            h.TargetSpeed = Mathf.Min(16f, t * 6f);
            h.Step(Time.fixedDeltaTime);
        }
    }

    private void LateUpdate()
    {
        if (_horses == null) return;
        var lead = 0f;
        var mid = Vector3.zero;
        var moving = false;
        for (var i = 0; i < _horses.Length; i++)
        {
            var h = _horses[i];
            h.FollowBody();
            lead = Mathf.Max(lead, h.Position.z);
            mid += h.Position;
            if (!h.Fallen) moving = true;
            var l = _labels[i];
            l.text = $"보조 {Assists[i] * 100:0}%" + (h.Fallen ? " · 넘어짐" : string.Empty);
            l.color = h.Fallen ? new Color(1f, 0.55f, 0.45f) : Color.white;
            l.transform.position = h.Position + Vector3.up * 1.6f;
            l.transform.rotation = Quaternion.LookRotation(l.transform.position - _cam.transform.position);
        }
        mid /= _horses.Length;
        var focus = new Vector3(4.5f, 1f, Mathf.Lerp(mid.z, lead, 0.5f));
        var want = focus + new Vector3(16f, 3.5f, -5f);
        _camPos = Vector3.Lerp(_camPos, want, 1f - Mathf.Exp(-Time.deltaTime * 3f));
        _cam.transform.position = _camPos;
        _cam.transform.LookAt(focus);

        var t = Time.time - _started;
        if (lead > 160f || (!moving && t > 4f) || Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0)) Spawn();
    }

    private void OnGUI()
    {
        var style = new GUIStyle(GUI.skin.label) { font = _font, fontSize = 20 };
        style.normal.textColor = Color.white;
        GUI.Label(new Rect(16, 12, 900, 30), "물리 실험: 관절 모터가 질주 동작을 따라가고, 다리 접지·바운스는 물리 엔진이 계산합니다.", style);
        GUI.Label(new Rect(16, 40, 900, 30), "보조 = 전진·균형을 돕는 힘. 0%는 스스로 버티지 못하면 넘어집니다. 클릭/스페이스: 다시 시작", style);
    }

    private IEnumerator Capture()
    {
        foreach (var at in new[] { 1.5f, 3f, 4.5f, 6f, 8f })
        {
            while (Time.time - _started < at) yield return null;
            Debug.Log($"[DerbyCapture] shot lab-{at:0.0}s");
            yield return new WaitForSeconds(0.3f);
        }
        Debug.Log("[DerbyCapture] finished");
    }
}
