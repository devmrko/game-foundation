using UnityEngine;

/// <summary>
/// Poses the CC0 Quaternius "Animated Human" as a jockey: standing in the stirrups, body low and forward,
/// hands on the reins. Each frame the bones are reset to the bind pose and each limb segment is turned so its
/// child points along a direction given in horse space (x right, y up, z forward). Silks and a helmet in the
/// stable colour are added on the chest and head bones.
/// </summary>
public sealed class JockeyRig
{
    private struct Seg
    {
        public Transform Bone, Child;
        public Vector3 Dir;
    }

    private readonly Transform _root, _horse, _back, _hips;
    private readonly Transform[] _bones;
    private readonly Quaternion[] _rest;
    private readonly Seg[] _segs;
    private readonly Vector3 _seatFromBack;
    private float _t;

    // Thrown off a falling horse: the hips fly on a simple arc (no physics, so rooms stay in step), tumble, bounce,
    // slide to a stop and the rider ends up on their back, still crouched as if riding.
    private bool _thrown, _landed;
    private Vector3 _hipPos, _vel, _spinAxis, _slideDir;
    private Quaternion _rot;
    private float _spin;
    private const float Gravity = 9.8f, HipRest = 0.14f;

    public bool Thrown => _thrown;

    // Seat above the saddle in horse space: jockeys stand in short stirrups, so the hips sit well above the back.
    public static Vector3 Seat = new Vector3(0f, 1.78f, -0.12f);

    public JockeyRig(GameObject model, float scale, Color silk, Transform back, Transform horse)
    {
        _root = model.transform;
        _root.name = "Jockey";
        _root.localScale = Vector3.one * scale;
        _root.localRotation = Quaternion.identity;
        _horse = horse;
        _back = back;
        var animator = model.GetComponentInChildren<Animator>();
        if (animator != null) animator.enabled = false;
        foreach (var r in model.GetComponentsInChildren<SkinnedMeshRenderer>()) r.updateWhenOffscreen = true;

        _hips = Find("Hips");
        _bones = model.GetComponentsInChildren<Transform>();
        _rest = new Quaternion[_bones.Length];
        for (var i = 0; i < _bones.Length; i++) _rest[i] = _bones[i].localRotation;

        _segs = new[]
        {
            S("Hips", "Spine", 0f, 0.55f, 1f),
            S("Spine", "Spine1", 0f, 0.45f, 1f),
            S("Spine1", "Spine2", 0f, 0.4f, 1f),
            S("Spine2", "Neck", 0f, 0.8f, 1f),
            S("Neck", "Head", 0f, 1f, 0.35f),
            S("LeftUpLeg", "LeftLeg", -0.35f, -0.45f, 0.75f),
            S("LeftLeg", "LeftFoot", -0.1f, -0.85f, -0.45f),
            S("LeftFoot", "LeftToeBase", 0f, -0.2f, 1f),
            S("RightUpLeg", "RightLeg", 0.35f, -0.45f, 0.75f),
            S("RightLeg", "RightFoot", 0.1f, -0.85f, -0.45f),
            S("RightFoot", "RightToeBase", 0f, -0.2f, 1f),
            S("LeftArm", "LeftForeArm", -0.2f, -0.55f, 0.8f),
            S("LeftForeArm", "LeftHand", 0.25f, -0.35f, 1f),
            S("RightArm", "RightForeArm", 0.2f, -0.55f, 0.8f),
            S("RightForeArm", "RightHand", -0.25f, -0.35f, 1f)
        };

        // Remember where the seat is relative to the back bone, so the rider moves with the gallop.
        _seatFromBack = _back.InverseTransformPoint(_horse.TransformPoint(Seat));

        var silkMat = DerbyTrack.Mat(silk, 0.5f);
        var chest = Find("Spine1");
        if (chest != null) Attach(PrimitiveType.Capsule, chest, new Vector3(0, 0.06f, 0.01f), new Vector3(0.32f, 0.17f, 0.24f), silkMat);
        var chest2 = Find("Spine2");
        if (chest2 != null) Attach(PrimitiveType.Sphere, chest2, new Vector3(0, 0.05f, 0.01f), new Vector3(0.36f, 0.24f, 0.26f), silkMat);
        foreach (var arm in new[] { "LeftArm", "RightArm" })
        {
            var a = Find(arm);
            if (a != null) Attach(PrimitiveType.Capsule, a, new Vector3(0, 0.12f, 0), new Vector3(0.10f, 0.13f, 0.10f), silkMat);
        }
        var head = Find("Head");
        if (head != null)
        {
            Attach(PrimitiveType.Sphere, head, new Vector3(0, 0.12f, 0.0f), new Vector3(0.24f, 0.2f, 0.26f), silkMat);
            Attach(PrimitiveType.Cube, head, new Vector3(0, 0.08f, 0.13f), new Vector3(0.17f, 0.015f, 0.08f), silkMat);
        }
        Apply(0f);
    }

    /// <summary>Turns each limb segment to its riding direction, given in the space of <paramref name="frame"/>.</summary>
    private void Pose(Transform frame, float crouch)
    {
        foreach (var s in _segs)
        {
            if (s.Bone == null || s.Child == null) continue;
            var want = frame.TransformDirection(new Vector3(s.Dir.x, s.Dir.y - (s.Bone == _hips ? crouch : 0f), s.Dir.z).normalized);
            var have = s.Child.position - s.Bone.position;
            if (have.sqrMagnitude < 1e-8f) continue;
            s.Bone.rotation = Quaternion.FromToRotation(have, want) * s.Bone.rotation;
        }
    }

    private Seg S(string bone, string child, float x, float y, float z)
    {
        return new Seg { Bone = Find(bone), Child = Find(child), Dir = new Vector3(x, y, z).normalized };
    }

    private Transform Find(string name) => DerbyHorse.FindDeep(_root, name);

    /// <summary>Adds a silk piece to a bone, sized in metres in horse space whatever the bone's scale.</summary>
    private void Attach(PrimitiveType type, Transform bone, Vector3 localMetres, Vector3 sizeMetres, Material mat)
    {
        var holder = new GameObject("Silk").transform;
        holder.SetParent(bone, false);
        var s = Mathf.Max(1e-4f, bone.lossyScale.x);
        holder.localScale = Vector3.one / s;
        var piece = DerbyTrack.Prim(type, holder, Vector3.zero, sizeMetres, mat);
        piece.transform.localPosition = localMetres;
        piece.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
    }

    /// <summary>Sends the rider off the horse with the horse's velocity plus a hop up and a little sideways.</summary>
    public void Throw(Vector3 horseVelocity)
    {
        if (_thrown || _hips == null) return;
        _thrown = true;
        _root.SetParent(null, true);
        _hipPos = _hips.position;
        _rot = _root.rotation;
        var side = Random.value < 0.5f ? -1f : 1f;
        _vel = horseVelocity * 0.9f + Vector3.up * 4.5f + _horse.right * side * 1.2f;
        _spinAxis = (_horse.right + _horse.forward * 0.3f * side).normalized;
        _spin = 540f + Random.value * 180f;
    }

    /// <summary>Removes the rider when it no longer rides under the horse's hierarchy.</summary>
    public void Dispose()
    {
        if (_thrown && _root != null) Object.Destroy(_root.gameObject);
    }

    private void Fly(float dt)
    {
        if (!_landed)
        {
            _vel.y -= Gravity * dt;
            _hipPos += _vel * dt;
            _rot = Quaternion.AngleAxis(_spin * dt, _spinAxis) * _rot;
            if (_hipPos.y <= HipRest && _vel.y < 0f)
            {
                _hipPos.y = HipRest;
                if (-_vel.y > 3f) { _vel.y = -_vel.y * 0.3f; _vel.x *= 0.6f; _vel.z *= 0.6f; _spin *= 0.4f; }
                else
                {
                    _landed = true;
                    _vel.y = 0f;
                    var flat = Vector3.ProjectOnPlane(_vel, Vector3.up);
                    _slideDir = flat.sqrMagnitude > 1e-3f ? flat.normalized : Vector3.ProjectOnPlane(_horse.forward, Vector3.up).normalized;
                }
            }
            return;
        }
        // On the ground: slide to a stop and settle on the back, head pointing the way it slid, face to the sky.
        var speed = Mathf.MoveTowards(_vel.magnitude, 0f, 7f * dt);
        _vel = _slideDir * speed;
        _hipPos += _vel * dt;
        var lying = Quaternion.LookRotation(Vector3.up, _slideDir);
        _rot = Quaternion.Slerp(_rot, lying, 1f - Mathf.Exp(-dt * 8f));
    }

    public void Apply(float run)
    {
        if (_hips == null) return;
        for (var i = 0; i < _bones.Length; i++) _bones[i].localRotation = _rest[i];
        if (_thrown)
        {
            Fly(Mathf.Min(Time.deltaTime, 0.05f));
            _root.rotation = _rot;
            Pose(_root, 0.12f);
            _root.position += _hipPos - _hips.position;
            return;
        }
        _root.rotation = _horse.rotation;

        // Riders absorb the gallop: a small extra crouch at speed.
        _t += Time.deltaTime;
        Pose(_horse, Mathf.Lerp(0f, 0.12f, run));

        var seat = _back.TransformPoint(_seatFromBack);
        _root.position += seat - _hips.position;
    }
}
