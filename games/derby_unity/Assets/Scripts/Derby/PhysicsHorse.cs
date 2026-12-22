using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// Physics horse (active ragdoll). A hidden copy of the model plays the gallop clip; the visible copy has a
/// rigidbody and joint on each bone, and joint motors pull every joint toward the clip's angle. Legs push on the
/// ground, so knees fold and the body bounces from real contacts.
/// Helper forces, scaled by Assist (0 = none, the horse may fall): the trunk is pulled toward a target point,
/// speed and heading (the race decides where each horse is), and an upright torque keeps it on its feet.
/// </summary>
public sealed class PhysicsHorse
{
    private sealed class Part
    {
        public Transform Bone, Target, Parent, TargetParent;
        public Rigidbody Body;
        public ConfigurableJoint Joint;
        public Quaternion Start;
        // Bind pose relative to the horse frame, for resets.
        public Vector3 BindPos;
        public Quaternion BindRot;
    }

    public const float Scale = 0.47f;
    public const int Layer = 8;
    private const float Stride = 7.5f;

    /// <summary>Multiplier on every joint motor's strength.</summary>
    public static float DriveScale = 1.5f;

    public Transform Root { get; }
    /// <summary>Follows the horse's body: origin on the ground under the model origin, axes x right, y up, z forward.</summary>
    public Transform Frame { get; }
    public Transform Back => _trunk.transform;
    public float Assist;
    /// <summary>Where the trunk should be (ground point), how fast, and which way it should face.</summary>
    public Vector3 TargetPos;
    public Vector3 TargetFwd = Vector3.forward;
    public float TargetSpeed;
    /// <summary>When true the trunk is pulled to TargetPos; when false only speed and heading are helped (lab).</summary>
    public bool Track;
    /// <summary>Hold the standing pose instead of the gallop.</summary>
    public bool Stand;
    public bool Fallen { get; private set; }
    public float FallenFor { get; private set; }
    public Vector3 Position => _trunk.position;
    public float Speed => Vector3.Dot(_trunk.linearVelocity, Heading);
    public Vector3 Heading
    {
        get
        {
            var f = Vector3.ProjectOnPlane(Frame.forward, Vector3.up);
            return f.sqrMagnitude > 1e-4f ? f.normalized : TargetFwd;
        }
    }

    private readonly Transform _target;
    private readonly Rigidbody _trunk;
    private readonly Transform _bodyBone;
    private readonly List<(Transform bone, Transform anchor, Quaternion rot, Vector3 offset)> _followers = new List<(Transform, Transform, Quaternion, Vector3)>();
    private readonly Quaternion _bodyFromBack;
    private readonly Vector3 _bodyOffset;
    private readonly Quaternion _frameFromBack;
    private readonly Vector3 _frameOffset;
    private readonly float _total;
    private readonly List<Part> _parts = new List<Part>();
    private readonly PlayableGraph _graph;
    private readonly AnimationClipPlayable _gallop;
    private readonly float _clipLength;
    private float _phase;

    public PhysicsHorse(GameObject prefab, AnimationClip gallop, Vector3 at, Vector3 forward, float assist, Color coat, PhysicsMaterial hoofMaterial, Color? mane = null)
    {
        Assist = assist;
        _clipLength = gallop.length;
        TargetPos = at;
        TargetFwd = forward;
        Physics.IgnoreLayerCollision(Layer, Layer, true);

        // Hidden pose source playing the clip in place.
        _target = Object.Instantiate(prefab).transform;
        _target.name = "PoseSource";
        _target.localScale = Vector3.one * Scale;
        _target.position = new Vector3(0, -500f, 0);
        foreach (var r in _target.GetComponentsInChildren<Renderer>()) r.enabled = false;
        var animator = _target.GetComponentInChildren<Animator>();
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        _graph = PlayableGraph.Create("PhysicsHorsePose");
        _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
        var output = AnimationPlayableOutput.Create(_graph, "Anim", animator);
        _gallop = AnimationClipPlayable.Create(_graph, gallop);
        output.SetSourcePlayable(_gallop);
        _graph.Evaluate(0f);

        // Visible physics copy, standing in its bind pose, facing forward.
        Root = Object.Instantiate(prefab).transform;
        Root.name = "PhysicsHorse";
        Root.localScale = Vector3.one * Scale;
        Root.SetPositionAndRotation(at + Vector3.up * 0.03f, Quaternion.LookRotation(forward, Vector3.up));
        Kill(Root.GetComponentInChildren<Animator>());
        foreach (var r in Root.GetComponentsInChildren<Renderer>())
        {
            var mats = r.materials;
            foreach (var m in mats)
            {
                if (m.name.StartsWith("Main_Dark")) Tint(m, coat * 0.55f);
                else if (m.name.StartsWith("Main_Light")) Tint(m, Color.Lerp(coat, Color.white, 0.3f));
                else if (m.name.StartsWith("Main")) Tint(m, coat);
                else if (m.name.StartsWith("Hair")) Tint(m, mane ?? coat * 0.3f);
            }
            r.materials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
        }

        // The IK bones carry skin of the pasterns, so they follow their hoof (see FollowBody).
        foreach (var side in new[] { "L", "R" })
        {
            foreach (var pair in new[] { ("FF.", "FrontLowerLeg.", "IKFrontLeg."), ("FFB.", "BackLowerLeg.", "IKBackLeg.") })
            {
                var hoof = Find(Root, pair.Item1 + side);
                var ik = Find(Root, pair.Item3 + side);
                hoof.SetParent(Find(Root, pair.Item2 + side), true);
                _followers.Add((ik, hoof, Quaternion.Inverse(hoof.rotation) * ik.rotation, hoof.InverseTransformPoint(ik.position)));
            }
        }

        // Trunk: one heavy body for the barrel; the spine bones above it ride along rigidly. "Body" (the bone above
        // "Back") is lifted off so it can follow the trunk instead of dragging it.
        var back = Find(Root, "Back");
        _bodyBone = back.parent;
        back.SetParent(_bodyBone.parent, true);
        _bodyFromBack = Quaternion.Inverse(back.rotation) * _bodyBone.rotation;
        _bodyOffset = back.InverseTransformPoint(_bodyBone.position);
        Frame = new GameObject("HorseFrame").transform;
        Frame.SetPositionAndRotation(Root.position, Root.rotation);
        _frameFromBack = Quaternion.Inverse(back.rotation) * Root.rotation;
        _frameOffset = back.InverseTransformPoint(Root.position);

        _trunk = back.gameObject.AddComponent<Rigidbody>();
        Setup(_trunk, 120f);
        Box(back, Root.TransformPoint(new Vector3(0, 2.75f, -0.1f)), new Vector3(0.55f, 0.62f, 1.55f));
        _parts.Add(new Part { Bone = back, Body = _trunk });

        AddPart("Neck1", back, 15f, 0.13f, "Head");
        var head = Find(Root, "Head");
        Box(head, head.position + Root.forward * 0.25f, new Vector3(0.22f, 0.26f, 0.55f));
        foreach (var side in new[] { "L", "R" })
        {
            var upper = AddPart("FrontUpperLeg." + side, back, 10f, 0.08f, "FrontLowerLeg." + side);
            var lower = AddPart("FrontLowerLeg." + side, upper.transform, 6f, 0.05f, "FF." + side);
            Hoof(AddPart("FF." + side, lower.transform, 3f, 0f, null), hoofMaterial);
            var thigh = AddPart("BackLeg." + side, back, 12f, 0.11f, "BackUpperLeg." + side);
            var shin = AddPart("BackUpperLeg." + side, thigh.transform, 8f, 0.07f, "BackLowerLeg." + side);
            var cannon = AddPart("BackLowerLeg." + side, shin.transform, 5f, 0.05f, "FFB." + side);
            Hoof(AddPart("FFB." + side, cannon.transform, 3f, 0f, null), hoofMaterial);
        }

        var frameInv = Quaternion.Inverse(Root.rotation);
        foreach (var p in _parts)
        {
            _total += p.Body.mass;
            p.BindPos = frameInv * (p.Body.position - Root.position);
            p.BindRot = frameInv * p.Body.rotation;
        }
    }

    private static void Setup(Rigidbody body, float mass)
    {
        body.mass = mass;
        body.solverIterations = 20;
        body.interpolation = Application.isPlaying ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
    }

    private static void Tint(Material m, Color c)
    {
        c.a = 1f;
        if (m.HasProperty("baseColorFactor")) m.SetColor("baseColorFactor", c);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
    }

    private static void Kill(Object o)
    {
        if (o == null) return;
        if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
    }

    private static Transform Find(Transform root, string name)
    {
        if (root.name == name) return root;
        foreach (Transform c in root)
        {
            var f = Find(c, name);
            if (f != null) return f;
        }
        return null;
    }

    /// <summary>Child holder on the collision layer that cancels the bone's scale, so collider sizes are in metres.</summary>
    private static Transform Holder(Transform bone, Vector3 worldPos, Quaternion worldRot)
    {
        var h = new GameObject("Col") { layer = Layer }.transform;
        h.SetParent(bone, false);
        h.position = worldPos;
        h.rotation = worldRot;
        h.localScale = Vector3.one / bone.lossyScale.x;
        return h;
    }

    private void Box(Transform bone, Vector3 worldPos, Vector3 size)
    {
        var h = Holder(bone, worldPos, Root.rotation);
        h.gameObject.AddComponent<BoxCollider>().size = size;
    }

    private Rigidbody AddPart(string name, Transform parentBone, float mass, float radius, string child)
    {
        var bone = Find(Root, name);
        var parentBody = parentBone.GetComponent<Rigidbody>();
        var body = bone.gameObject.AddComponent<Rigidbody>();
        Setup(body, mass);
        if (radius > 0f && child != null)
        {
            var end = Find(Root, child).position;
            var len = Vector3.Distance(bone.position, end);
            var h = Holder(bone, (bone.position + end) * 0.5f, Quaternion.LookRotation(end - bone.position, Root.forward));
            var cap = h.gameObject.AddComponent<CapsuleCollider>();
            cap.direction = 2;
            cap.radius = radius;
            cap.height = len + radius;
        }

        var joint = bone.gameObject.AddComponent<ConfigurableJoint>();
        joint.connectedBody = parentBody;
        joint.xMotion = joint.yMotion = joint.zMotion = ConfigurableJointMotion.Locked;
        joint.angularXMotion = joint.angularYMotion = joint.angularZMotion = ConfigurableJointMotion.Free;
        joint.rotationDriveMode = RotationDriveMode.Slerp;
        // Legs carry the whole horse, so their motors are sized to the body, not to the segment.
        var k = (name.StartsWith("Neck") ? 6000f : name.StartsWith("FF") ? 9000f : 40000f) * DriveScale;
        joint.slerpDrive = new JointDrive { positionSpring = k, positionDamper = k * 0.02f, maximumForce = float.MaxValue };
        joint.enablePreprocessing = false;

        _parts.Add(new Part
        {
            Bone = bone, Body = body, Joint = joint, Parent = parentBone,
            Target = Find(_target, name), TargetParent = Find(_target, parentBone.name),
            Start = Quaternion.Inverse(parentBone.rotation) * bone.rotation
        });
        return body;
    }

    private void Hoof(Rigidbody hoof, PhysicsMaterial mat)
    {
        // Sphere at the hoof, its bottom on the ground in the bind pose.
        const float r = 0.07f;
        var p = hoof.position;
        var h = Holder(hoof.transform, new Vector3(p.x, Root.position.y + r, p.z), Root.rotation);
        var s = h.gameObject.AddComponent<SphereCollider>();
        s.radius = r;
        s.sharedMaterial = mat;
    }

    /// <summary>Puts the horse back in its standing pose at a ground point, facing forward, at rest.</summary>
    public void Reset(Vector3 at, Vector3 forward)
    {
        var rot = Quaternion.LookRotation(forward, Vector3.up);
        var origin = at + Vector3.up * 0.03f;
        foreach (var p in _parts)
        {
            p.Body.position = origin + rot * p.BindPos;
            p.Body.rotation = rot * p.BindRot;
            p.Body.transform.SetPositionAndRotation(p.Body.position, p.Body.rotation);
            p.Body.linearVelocity = Vector3.zero;
            p.Body.angularVelocity = Vector3.zero;
        }
        TargetPos = at;
        TargetFwd = forward;
        Fallen = false;
        FallenFor = 0f;
        FollowBody();
    }

    /// <summary>Advances the clip by distance run, sets each joint motor's target and applies the helper forces.</summary>
    public void Step(float dt)
    {
        if (!_graph.IsValid()) return;
        FollowBody();
        var stand = Stand || TargetSpeed < 0.5f;
        _phase = (_phase + Mathf.Max(2f, TargetSpeed) * dt / Stride) % 1f;
        _gallop.SetTime(_phase * _clipLength);
        _graph.Evaluate(0f);

        foreach (var p in _parts)
        {
            if (p.Joint == null) continue;
            var want = stand ? p.Start : Quaternion.Inverse(p.TargetParent.rotation) * p.Target.rotation;
            // ConfigurableJoint targets are in joint space, relative to the starting local rotation.
            var right = p.Joint.axis;
            var forward = Vector3.Cross(p.Joint.axis, p.Joint.secondaryAxis).normalized;
            var up = Vector3.Cross(forward, right).normalized;
            var toJoint = Quaternion.LookRotation(forward, up);
            p.Joint.targetRotation = Quaternion.Inverse(toJoint) * (Quaternion.Inverse(want) * p.Start) * toJoint;
        }

        var bodyUp = Frame.up;
        Fallen = Vector3.Dot(bodyUp, Vector3.up) < 0.35f || _trunk.position.y < 0.6f;
        FallenFor = Fallen ? FallenFor + dt : 0f;
        if (Fallen) return;

        var v = _trunk.linearVelocity;
        var flatV = Vector3.ProjectOnPlane(v, Vector3.up);
        var fwd = TargetFwd.normalized;
        Vector3 force;
        if (Track)
        {
            // Spring to the race position plus damping to the race velocity, on the ground plane.
            var error = Vector3.ProjectOnPlane(TargetPos - Frame.position, Vector3.up);
            var verr = fwd * TargetSpeed - flatV;
            // Position: carry the whole body along the ground toward the race position (time constant ~0.12 s).
            // Pulling the trunk with a big force instead flips the horse over its planted hooves, and a weak force
            // lets it fall behind. Velocity: a moderate force, so the legs and the bounce stay physical.
            var carry = error * Mathf.Min(1f, dt * 8f * Assist);
            foreach (var p in _parts) p.Body.position += carry;
            force = Vector3.ClampMagnitude(verr * 6f * _total, _total * 15f);
        }
        else
        {
            var push = Mathf.Clamp(TargetSpeed - Vector3.Dot(flatV, fwd), -4f, 4f) * _total * 2.5f;
            var side = Vector3.Cross(Vector3.up, fwd);
            var drift = Vector3.Dot(TargetPos - Frame.position, side);
            force = fwd * push * Mathf.Lerp(0.6f, 1f, Assist) + side * drift * 400f;
        }
        _trunk.AddForce(force * Assist);
        var upright = Vector3.Cross(bodyUp, Vector3.up) * 9000f - _trunk.angularVelocity * 600f;
        var heading = Vector3.Cross(Heading, fwd) * 6000f;
        _trunk.AddTorque((upright + heading) * Assist);
    }

    /// <summary>Sudden change of the trunk's velocity (m/s) and spin (rad/s), for stumbles, bumps and falls.</summary>
    public void Impulse(Vector3 velocity, Vector3 spin)
    {
        _trunk.AddForce(velocity, ForceMode.VelocityChange);
        _trunk.AddTorque(spin, ForceMode.VelocityChange);
    }

    /// <summary>Moves the bones without bodies ("Body", IK bones) and the frame onto the physics bones.</summary>
    public void FollowBody()
    {
        var back = _trunk.transform;
        _bodyBone.SetPositionAndRotation(back.TransformPoint(_bodyOffset), back.rotation * _bodyFromBack);
        foreach (var f in _followers) f.bone.SetPositionAndRotation(f.anchor.TransformPoint(f.offset), f.anchor.rotation * f.rot);
        Frame.SetPositionAndRotation(back.TransformPoint(_frameOffset), back.rotation * _frameFromBack);
    }

    /// <summary>Test: angle between each joint's actual and wanted local rotation, in degrees.</summary>
    public string Errors()
    {
        var sb = new System.Text.StringBuilder();
        foreach (var p in _parts)
        {
            if (p.Joint == null) continue;
            var want = Stand ? p.Start : Quaternion.Inverse(p.TargetParent.rotation) * p.Target.rotation;
            var have = Quaternion.Inverse(p.Parent.rotation) * p.Bone.rotation;
            sb.Append(p.Bone.name).Append('=').Append(Quaternion.Angle(want, have).ToString("0")).Append(' ');
        }
        return sb.ToString();
    }

    public void Dispose()
    {
        if (_graph.IsValid()) _graph.Destroy();
        if (_target != null) Kill(_target.gameObject);
        if (Frame != null) Kill(Frame.gameObject);
        if (Root != null) Kill(Root.gameObject);
    }
}
