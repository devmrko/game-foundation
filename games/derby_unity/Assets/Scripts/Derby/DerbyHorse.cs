using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;

/// <summary>
/// One horse and jockey: the CC0 Quaternius horse with its gallop clip, coat tinted per runner,
/// a saddle cloth with the number, and a jockey posed in the stirrups (see JockeyRig).
/// The game sets the nose position (race distance) and lane each frame; this class only draws.
/// </summary>
public sealed class DerbyHorse : MonoBehaviour
{
    /// <summary>
    /// Each horse's colour everywhere in the game (number disc, silks, saddle cloth, badge, boards): the brand colour
    /// of the company its parody name points at (HorseCostume), so the list, the race and the horse all match.
    /// </summary>
    public static readonly Color[] Silk =
    {
        HorseCostume.Coat(1), HorseCostume.Coat(2), HorseCostume.Coat(3), HorseCostume.Coat(4),
        HorseCostume.Coat(5), HorseCostume.Coat(6), HorseCostume.Coat(7), HorseCostume.Coat(8)
    };

    /// <summary>Number colour on each disc: dark on light colours, white on dark ones.</summary>
    public static readonly Color[] SilkText = System.Array.ConvertAll(Silk,
        c => 0.299f * c.r + 0.587f * c.g + 0.114f * c.b > 0.55f ? new Color(0.07f, 0.07f, 0.07f) : Color.white);

    /// <summary>Physics horses (default); "derby-anim" in the URL or -derby-anim uses the plain gallop clip instead.</summary>
    public static readonly bool UsePhysics =
        !(Application.platform == RuntimePlatform.WebGLPlayer && Application.absoluteURL.Contains("derby-anim")) &&
        System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-derby-anim") < 0;

    /// <summary>Font with Hangul glyphs for bettor names (the built-in font has none on WebGL).</summary>
    public static Font KoreanFont;

    // The Quaternius horse is about 5 units tall; a real one is about 2.4 m to the top of the head.
    public const float HorseScale = 0.47f;
    public const float JockeyScale = 0.27f;
    // Stride of the gallop clip in metres, used to match leg speed to ground speed.
    private const float Stride = 7.5f;
    private const float NoseOffset = 1.55f;

    private static GameObject _horsePrefab, _jockeyPrefab;
    private static AnimationClip _gallop, _idle;

    public int Number { get; private set; }
    public float Distance { get; private set; }
    public float Lane { get; private set; }

    private Transform _model;
    private Transform _badge;
    private const float NumberSize = 0.6f;
    private const float TagY = -0.62f;
    private GameObject _ring;
    private TextMesh _bettors;
    private GameObject _bettorBack;
    private PlayableGraph _graph;
    private AnimationClipPlayable _gallopPlay, _idlePlay;
    private AnimationMixerPlayable _mixer;
    private JockeyRig _jockey;
    private PhysicsHorse _phys;
    private bool _fell;
    private Vector3 _trackPos;
    /// <summary>Where the race puts this horse (smooth); the camera follows this, not the physics body.</summary>
    public Vector3 TrackPos => _fell || _trackPos == Vector3.zero ? transform.position : _trackPos;
    private float _shakenUntil;
    private int _ci;
    private static PhysicsMaterial _hoofMaterial;
    private float _run;
    private float _phase;
    private float _idleTime;

    public static DerbyHorse Create(Transform parent, int number, int colorIndex, bool mine)
    {
        var go = new GameObject("Horse" + number);
        go.transform.SetParent(parent, false);
        var horse = go.AddComponent<DerbyHorse>();
        horse.Build(number, colorIndex, mine);
        return horse;
    }

    private static void LoadModels()
    {
        if (_horsePrefab != null) return;
        _horsePrefab = Resources.Load<GameObject>("Derby/Models/Horse");
        _jockeyPrefab = Resources.Load<GameObject>("Derby/Models/Jockey");
        foreach (var c in Resources.LoadAll<AnimationClip>("Derby/Models/Horse"))
        {
            if (c.name == "Gallop") _gallop = c;
            if (c.name == "Idle") _idle = c;
        }
    }

    private void Build(int number, int ci, bool mine)
    {
        Number = number;
        _ci = ci;
        LoadModels();
        _model = new GameObject("Model").transform;
        _model.SetParent(transform, false);
        if (!UsePhysics) BuildAnimated(ci);
        BuildBadge(number, ci, mine);
    }

    /// <summary>Gallop-clip horse (no physics), kept for comparison with "derby-anim".</summary>
    private void BuildAnimated(int ci)
    {
        var number = Number;

        var body = Instantiate(_horsePrefab, _model, false);
        body.name = "Body";
        body.transform.localScale = Vector3.one * HorseScale;
        var coat = HorseCostume.Coat(ci + 1);
        foreach (var r in body.GetComponentsInChildren<Renderer>())
        {
            var mats = r.materials;
            foreach (var m in mats)
            {
                if (m.name.StartsWith("Main_Dark")) Tint(m, coat * 0.55f);
                else if (m.name.StartsWith("Main_Light")) Tint(m, Color.Lerp(coat, Color.white, 0.3f));
                else if (m.name.StartsWith("Main")) Tint(m, coat);
                else if (m.name.StartsWith("Hair")) Tint(m, HorseCostume.Mane(ci + 1));
            }
            r.materials = mats;
            r.shadowCastingMode = ShadowCastingMode.On;
            if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
        }

        var animator = body.GetComponentInChildren<Animator>();
        if (animator != null && _gallop != null)
        {
            animator.applyRootMotion = false;
            _graph = PlayableGraph.Create("Horse" + number);
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(_graph, "Anim", animator);
            _mixer = AnimationMixerPlayable.Create(_graph, 2);
            _gallopPlay = AnimationClipPlayable.Create(_graph, _gallop);
            _idlePlay = AnimationClipPlayable.Create(_graph, _idle != null ? _idle : _gallop);
            _graph.Connect(_gallopPlay, 0, _mixer, 0);
            _graph.Connect(_idlePlay, 0, _mixer, 1);
            _mixer.SetInputWeight(1, 1f);
            output.SetSourcePlayable(_mixer);
            _phase = Random.value;
            _idleTime = Random.value * 3f;
            _graph.Evaluate(0f);
        }

        var torso = FindDeep(body.transform, "Torso");
        Dress(torso != null ? torso : _model, _model, _model, ci, body.transform);
    }

    /// <summary>Saddle cloth on the back bone and the jockey in the stirrups. frame = the horse's model frame.</summary>
    private void Dress(Transform torso, Transform frame, Transform jockeyParent, int ci, Transform rig)
    {
        HorseCostume.Build(ci + 1, frame, FindDeep(rig, "Head"), FindDeep(rig, "Neck1"), torso);
        var clothRoot = new GameObject("Cloth").transform;
        clothRoot.SetParent(torso, true);
        clothRoot.position = frame.TransformPoint(new Vector3(0, 1.36f, -0.05f));
        clothRoot.rotation = frame.rotation;
        clothRoot.localScale = Vector3.one / Mathf.Max(1e-4f, torso.lossyScale.x);
        DerbyTrack.Prim(PrimitiveType.Cube, clothRoot, Vector3.zero, new Vector3(0.62f, 0.30f, 0.62f), DerbyTrack.Mat(Silk[ci], 0.4f));
        // Gold trim on the cloth edge; numbers are on the badge (TextMesh draws through meshes, so none on the sides).
        DerbyTrack.Prim(PrimitiveType.Cube, clothRoot, new Vector3(0, -0.15f, 0), new Vector3(0.64f, 0.04f, 0.64f), DerbyTrack.Mat(new Color(0.95f, 0.8f, 0.35f), 0.5f));
        _jockey = new JockeyRig(Instantiate(_jockeyPrefab, jockeyParent, false), JockeyScale, Silk[ci], torso, frame);
    }

    /// <summary>Physics horse, created at its first position (the gate) and dressed there.</summary>
    private void SpawnPhysics(Vector3 at, Vector3 forward)
    {
        if (_hoofMaterial == null)
            _hoofMaterial = new PhysicsMaterial("Hoof") { dynamicFriction = 1.0f, staticFriction = 1.2f, frictionCombine = PhysicsMaterialCombine.Maximum };
        _phys = new PhysicsHorse(_horsePrefab, _gallop, at, forward, 1f, HorseCostume.Coat(_ci + 1), _hoofMaterial, HorseCostume.Mane(_ci + 1)) { Track = true };
        _phys.Root.name = "PhysicsHorse" + Number;
        var torso = FindDeep(_phys.Root, "Torso");
        Dress(torso, _phys.Frame, _phys.Frame, _ci, _phys.Root);
    }

    private void BuildBadge(int number, int ci, bool mine)
    {
        // Number plate is kept small (user: numbers too big); the name tag sits just under it.
        _badge = new GameObject("Badge").transform;
        _badge.SetParent(transform, false);
        _badge.localPosition = new Vector3(0, 3.1f, 0);
        var unlit = new Material(Shader.Find("Unlit/Color")) { color = Silk[ci] };
        var ring = new Material(Shader.Find("Unlit/Color")) { color = new Color(1f, 0.82f, 0.29f) };
        _ring = DerbyTrack.Prim(PrimitiveType.Quad, _badge, new Vector3(0, 0, 0.01f), Vector3.one * 1.12f * NumberSize, ring);
        _ring.SetActive(mine);
        DerbyTrack.Prim(PrimitiveType.Quad, _badge, Vector3.zero, Vector3.one * 0.85f * NumberSize, unlit);
        var text = Label(_badge, number.ToString(), SilkText[ci], 0.11f * NumberSize);
        text.transform.localPosition = new Vector3(0, 0, -0.01f);

        _bettorBack = DerbyTrack.Prim(PrimitiveType.Quad, _badge, new Vector3(0, TagY, 0.005f), new Vector3(1.6f, 0.46f, 1f),
            new Material(Shader.Find("Unlit/Color")) { color = new Color(0.04f, 0.12f, 0.08f) });
        _bettorBack.SetActive(false);
        _bettors = Label(_badge, string.Empty, Color.white, 0.055f, KoreanFont);
        _bettors.fontStyle = FontStyle.Normal;
        _bettors.transform.localPosition = new Vector3(0, TagY, -0.01f);
    }

    private static void Tint(Material m, Color c)
    {
        c.a = 1f;
        if (m.HasProperty("baseColorFactor")) m.SetColor("baseColorFactor", c);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
    }

    public static Transform FindDeep(Transform root, string name)
    {
        if (root.name == name) return root;
        foreach (Transform c in root)
        {
            var f = FindDeep(c, name);
            if (f != null) return f;
        }
        return null;
    }

    private static TextMesh Label(Transform parent, string text, Color color, float size, Font font = null)
    {
        var go = new GameObject("Num");
        go.transform.SetParent(parent, false);
        var tm = go.AddComponent<TextMesh>();
        tm.font = font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        go.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material;
        tm.text = text;
        tm.fontSize = 64;
        tm.characterSize = size;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.fontStyle = FontStyle.Bold;
        tm.color = color;
        return tm;
    }

    public void SetMine(bool mine)
    {
        if (_ring != null) _ring.SetActive(mine);
    }

    /// <summary>Tag under the number, "horse name(bettors)". Empty hides the tag.</summary>
    public void SetBettors(string names, bool mine)
    {
        if (_bettors == null) return;
        _bettors.text = names ?? string.Empty;
        _bettors.color = mine ? new Color(1f, 0.82f, 0.29f) : Color.white;
        var show = !string.IsNullOrEmpty(names);
        _tagText = show;
        _tagMine = mine;
        _bettorBack.SetActive(show);
        _tagWidth = show ? Mathf.Max(1.0f, names.Length * 0.34f + 0.4f) : 1f;
        if (show) _bettorBack.transform.localScale = new Vector3(_tagWidth, 0.46f, 1f);
        _tagScaleApplied = -1f;
    }

    /// <summary>Places the horse so its nose is at the race distance, and runs the gallop at ground speed.</summary>
    public void Pose(float distance, float lane, float speed, float dt)
    {
        Distance = distance;
        Lane = lane;
        var center = distance - NoseOffset;
        var at = DerbyTrackMath.Horse(center, lane);
        var forward = DerbyTrackMath.Forward(center);
        _run = Mathf.MoveTowards(_run, Mathf.Clamp01(speed / 6f), dt * 2f);
        _trackPos = at;
        if (UsePhysics)
        {
            // The race decides where the horse is; physics decides how its legs and body get there.
            if (_phys == null) SpawnPhysics(at, forward);
            else if (!_fell)
            {
                var err = Vector3.ProjectOnPlane(_phys.Frame.position - at, Vector3.up).magnitude;
                if (err > 12f || _phys.FallenFor > 1.5f)
                {
                    Debug.Log($"[DerbyPhys] reset {name} err={err:F1}m fallenFor={_phys.FallenFor:F1} t={Time.time:F1}");
                    _phys.Reset(at, forward);
                }
            }
            // Incidents loosen the helper forces for a moment (stumble, bump); a fall removes them for good.
            _phys.Assist = _fell ? 0f : Time.time < _shakenUntil ? 0.45f : 1f;
            _phys.TargetPos = at;
            _phys.TargetFwd = forward;
            _phys.TargetSpeed = speed;
            if (transform.position == Vector3.zero) transform.SetPositionAndRotation(at, Quaternion.LookRotation(forward, Vector3.up));
            return;
        }
        transform.position = at;
        transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
        if (!_graph.IsValid()) return;
        // One gallop loop per stride, so the legs keep pace with the ground at any playback speed.
        _phase = (_phase + speed * dt / Stride) % 1f;
        _gallopPlay.SetTime(_phase * _gallop.length);
        _idleTime += dt;
        _idlePlay.SetTime(_idleTime);
        _mixer.SetInputWeight(0, _run);
        _mixer.SetInputWeight(1, 1f - _run);
        _graph.Evaluate(0f);
    }

    /// <summary>Poses the jockey for the current gallop frame (LateUpdate; also called by the editor studio).</summary>
    public void ApplyRig() => _jockey?.Apply(_run);

    /// <summary>Stumble: the helpers let go for a second and the body pitches and rolls.</summary>
    public void Stumble()
    {
        if (_phys == null || _fell) return;
        _shakenUntil = Time.time + 0.8f;
        var side = Random.value < 0.5f ? -1f : 1f;
        _phys.Impulse(Vector3.down * 0.6f, _phys.Frame.right * 1.0f + _phys.Frame.forward * 0.7f * side);
    }

    /// <summary>Bump: pushed sideways away from the other horse.</summary>
    public void Bump(DerbyHorse other)
    {
        if (_phys == null || _fell) return;
        _shakenUntil = Time.time + 0.7f;
        var away = Vector3.ProjectOnPlane(transform.position - other.transform.position, Vector3.up);
        if (away.sqrMagnitude < 1e-4f) away = transform.right;
        away.Normalize();
        _phys.Impulse(away * 1.4f, _phys.Frame.forward * 0.8f * Mathf.Sign(Vector3.Dot(away, transform.right)));
    }

    /// <summary>Fall: no more help; the front buckles and the horse goes down.</summary>
    public void Fall()
    {
        if (_phys == null || _fell) return;
        _fell = true;
        _phys.Assist = 0f;
        var side = Random.value < 0.5f ? -1f : 1f;
        _phys.Impulse(Vector3.down * 3f + _phys.Frame.right * side * 1.5f, _phys.Frame.right * 4f + _phys.Frame.forward * 3f * side);
        _jockey?.Throw(_phys.Heading * _phys.TargetSpeed);
    }

    private void FixedUpdate()
    {
        _phys?.Step(Time.fixedDeltaTime);
    }

    private void LateUpdate()
    {
        if (_phys != null)
        {
            _phys.FollowBody();
            var p = _phys.Frame.position;
            transform.SetPositionAndRotation(new Vector3(p.x, 0f, p.z), Quaternion.LookRotation(_phys.Heading, Vector3.up));
        }
        ApplyRig();
        var cam = Camera.main;
        if (cam == null || _badge == null) return;
        _badge.rotation = Quaternion.LookRotation(_badge.position - cam.transform.position, Vector3.up);
        var dist = Vector3.Distance(cam.transform.position, _badge.position);
        // Keep the badge the same size on screen whatever the view angle; phones get bigger tags (names are small there).
        var portrait = cam.aspect < 1f;
        var view = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(25f * Mathf.Deg2Rad);
        _badge.localScale = Vector3.one * Mathf.Clamp(dist / 22f * view, 0.8f, 6f) * (portrait ? 1.3f : 1f);
        // Every horse always shows "name(bettors)"; far tags are drawn smaller so a pack overlaps less.
        var tag = _tagText && TagAllowed;
        var tagScale = _tagMine || dist < TagNear ? 1f : portrait ? 0.9f : 0.7f;
        if (_tagScaleApplied != tagScale)
        {
            _tagScaleApplied = tagScale;
            _bettors.transform.localScale = Vector3.one * tagScale;
            _bettorBack.transform.localScale = new Vector3(_tagWidth * tagScale, 0.46f * tagScale, 1f);
        }
        if (_bettors.gameObject.activeSelf != tag) _bettors.gameObject.SetActive(tag);
        if (_bettorBack.activeSelf != tag) _bettorBack.SetActive(tag);
    }

    /// <summary>Set each frame by the game: false when this tag would cover a more important one on screen.</summary>
    public bool TagAllowed = true;
    public bool HasTag => _tagText;
    public bool TagMine => _tagMine;

    /// <summary>Screen rectangle of the name tag (pixels), from its backing quad; works while the tag is hidden.</summary>
    public bool TagRect(Camera cam, out Rect rect)
    {
        rect = default;
        if (_bettorBack == null || !_tagText) return false;
        var t = _bettorBack.transform;
        var c = cam.WorldToScreenPoint(t.position);
        if (c.z <= 0f) return false;
        var half = t.lossyScale * 0.5f;
        var r = cam.WorldToScreenPoint(t.position + t.right * half.x);
        var u = cam.WorldToScreenPoint(t.position + t.up * half.y);
        var w = Mathf.Abs(r.x - c.x) * 2f;
        var h = Mathf.Abs(u.y - c.y) * 2f;
        rect = new Rect(c.x - w * 0.5f, c.y - h * 0.5f, w, h);
        return true;
    }

    /// <summary>Camera distance (m) within which every horse shows its name tag.</summary>
    private const float TagNear = 16f;
    private bool _tagText, _tagMine;
    private float _tagWidth = 1f, _tagScaleApplied = -1f;

    private void OnDestroy()
    {
        _phys?.Dispose();
        _jockey?.Dispose();
        if (_graph.IsValid()) _graph.Destroy();
    }
}
