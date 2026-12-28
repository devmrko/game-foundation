"""Motion step: moves Mixamo FBX clips onto a rigged character and measures the matching travel speed."""

import struct
import zlib

import numpy as np

import rig

TICKS = 46186158000  # FBX time units per second
CHAINS = {"LeftArm": "LeftForeArm", "LeftForeArm": "LeftHand", "RightArm": "RightForeArm", "RightForeArm": "RightHand",
          "LeftUpLeg": "LeftLeg", "LeftLeg": "LeftFoot", "RightUpLeg": "RightLeg", "RightLeg": "RightFoot"}


def parse_fbx(path):
    with open(path, "rb") as handle:
        data = handle.read()
    if data[:18] != b"Kaydara FBX Binary":
        raise ValueError("이진 FBX 파일이 아닙니다: %s" % path)
    wide = struct.unpack("<I", data[23:27])[0] >= 7500
    head = 24 if wide else 12
    plain = {"Y": "<h", "C": "<?", "I": "<i", "F": "<f", "D": "<d", "L": "<q"}
    arrays = {"f": "<f4", "d": "<f8", "l": "<i8", "i": "<i4", "b": "i1"}

    def value(at):
        kind = chr(data[at])
        at += 1
        if kind in plain:
            size = struct.calcsize(plain[kind])
            return struct.unpack(plain[kind], data[at:at + size])[0], at + size
        if kind in "SR":
            size = struct.unpack("<I", data[at:at + 4])[0]
            return data[at + 4:at + 4 + size], at + 4 + size
        count, packed, size = struct.unpack("<III", data[at:at + 12])
        raw = data[at + 12:at + 12 + size]
        return np.frombuffer(zlib.decompress(raw) if packed else raw, arrays[kind], count), at + 12 + size

    def node(at):
        end, count, _ = struct.unpack("<QQQ" if wide else "<III", data[at:at + head])
        at += head
        if end == 0:
            return None, at + 1
        name = data[at + 1:at + 1 + data[at]].decode()
        at += 1 + data[at]
        values, children = [], []
        for _ in range(count):
            item, at = value(at)
            values.append(item)
        while at < end:
            child, at = node(at)
            if child is None:
                break
            children.append(child)
        return (name, values, children), end

    at, top = 27, {}
    while at < len(data):
        item, at = node(at)
        if item is None:
            break
        top[item[0]] = item
    return top


def _child(node, name):
    return next(c for c in node[2] if c[0] == name)


def load_clip(path, fps=30):
    """(times, rest matrices by bone, [matrices by bone per frame]) of one FBX clip."""
    top = parse_fbx(path)
    models, tracks, curves = {}, {}, {}
    for item in top["Objects"][2]:
        key = item[1][0]
        name = item[1][1].split(b"\0")[0].decode() if len(item[1]) > 1 else ""
        if item[0] == "Model":
            entry = {p[1][0].decode(): p[1][4:] for p in _child(item, "Properties70")[2]}
            entry["name"] = rig.short(name)
            models[key] = entry
        elif item[0] == "AnimationCurveNode":
            tracks[key] = name
        elif item[0] == "AnimationCurve":
            curves[key] = (_child(item, "KeyTime")[1][0] / float(TICKS), _child(item, "KeyValueFloat")[1][0])
    if not curves:
        raise ValueError("동작이 없는 FBX입니다: %s" % path)
    links = [c[1] for c in top["Connections"][2]]
    owner = {l[1]: (l[2], l[3].decode()) for l in links if l[1] in tracks and l[2] in models}
    parent = {l[1]: l[2] for l in links if l[1] in models and l[2] in models}
    channel = {(owner[l[2]][0], owner[l[2]][1], l[3].decode()[-1]): curves[l[1]]
               for l in links if l[1] in curves and l[2] in owner}
    length = max(c[0][-1] for c in channel.values())
    times = np.linspace(0, length, int(round(length * fps)) + 1)

    def euler(v):
        return rig.rotation("z", float(v[2])) @ rig.rotation("y", float(v[1])) @ rig.rotation("x", float(v[0]))

    def sample(key, prop, t):
        still = models[key].get(prop, (0, 0, 0))
        return np.array([np.interp(t, *channel[(key, prop, a)]) if (key, prop, a) in channel else float(still[i])
                         for i, a in enumerate("XYZ")])

    def pose(t):
        done = {}

        def solve(key):
            if key not in done:
                m = np.eye(4)
                m[:3, :3] = euler(models[key].get("PreRotation", (0, 0, 0)))
                if t is None:
                    m[:3, 3] = [float(x) for x in models[key].get("Lcl Translation", (0, 0, 0))[:3]]
                else:
                    m[:3, :3] = m[:3, :3] @ euler(sample(key, "Lcl Rotation", t))
                    m[:3, 3] = sample(key, "Lcl Translation", t)
                done[key] = solve(parent[key]) @ m if key in parent else m
            return done[key]
        return {models[k]["name"]: solve(k) for k in models}
    return times, pose(None), [pose(t) for t in times]


def arc(a, b):
    """Shortest rotation taking direction a to direction b."""
    a, b = a / np.linalg.norm(a), b / np.linalg.norm(b)
    v = np.cross(a, b)
    k = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    return np.eye(3) + k + k @ k / (1 + a @ b)


def retarget(skinned, path, arms_out=0):
    """Clip on this body: {times, rotations (frames, bones, 4), hips (frames, 3)}; the lowest frame touches the ground.

    arms_out: degrees the arms are swung away from the body, for bodies wider than the one the clip was made on."""
    rest = skinned.world()
    if not all(np.allclose(m[:3, :3], np.eye(3), atol=1e-4) for m in rest):
        raise ValueError("뼈의 기본 방향이 돌아가 있는 뼈대는 다루지 않습니다.")
    times, source_rest, frames = load_clip(path)
    absent = [n for n in rig.REQUIRED if n not in source_rest]
    if absent:
        raise ValueError("동작 파일에 필요한 뼈가 없습니다: " + ", ".join(absent))
    at, names, spot = skinned.at, skinned.names, rest[:, :3, 3]
    ground = skinned.positions[:, 1].min()
    # The body rests in an A-pose, the clip in a T-pose: turn each limb by the difference first.
    fix = {n: np.eye(3) for n in names}
    for bone, child in CHAINS.items():
        fix[bone] = arc(spot[at[child]] - spot[at[bone]], source_rest[child][:3, 3] - source_rest[bone][:3, 3])
    for side in ("Left", "Right"):
        for n in names:
            if n.startswith(side + "Hand"):
                fix[n] = fix[side + "ForeArm"]
    scale = (spot[at["Hips"], 1] - ground) / source_rest["Hips"][1, 3]
    rotations = np.zeros((len(times), len(names), 4))
    hips = np.zeros((len(times), 3))
    lowest = []
    for f, frame in enumerate(frames):
        turned = [frame[n][:3, :3] @ source_rest[n][:3, :3].T @ fix[n] if n in frame else None for n in names]
        for i, n in enumerate(names):
            if arms_out and turned[i] is not None and n.startswith(("LeftArm", "LeftForeArm", "LeftHand", "RightArm", "RightForeArm", "RightHand")):
                turned[i] = rig.rotation("z", arms_out if n.startswith("Left") else -arms_out) @ turned[i]
        pose = {}
        for i, n in enumerate(names):
            up = skinned.parent[i]
            if turned[i] is None:
                turned[i] = turned[up] if up >= 0 else np.eye(3)
            pose[n] = turned[up].T @ turned[i] if up >= 0 else turned[i]
            q = rig.quaternion(pose[n])
            rotations[f, i] = -q if f and rotations[f - 1, i] @ q < 0 else q
        hips[f] = spot[at["Hips"]] + scale * (frame["Hips"][:3, 3] - source_rest["Hips"][:3, 3])
        lowest.append(skinned.deform(pose, hips[f])[:, 1].min() - ground)
    hips[:, 1] -= min(lowest)
    return {"times": times, "rotations": rotations, "hips": hips}


def pose_at(skinned, clip, time):
    """(pose, hips, moves, scales) of a clip at any time, blended like an engine does."""
    times = clip["times"]
    f = min(int(np.searchsorted(times, time, "right")) - 1, len(times) - 2)
    u = (time - times[f]) / (times[f + 1] - times[f])
    q = clip["rotations"][f] * (1 - u) + clip["rotations"][f + 1] * u
    q /= np.linalg.norm(q, axis=1)[:, None]
    return ({n: rig.quat_matrix(turn) for n, turn in zip(skinned.names, q)},
            clip["hips"][f] * (1 - u) + clip["hips"][f + 1] * u,
            *({n: v[f] * (1 - u) + v[f + 1] * u for n, v in clip.get(kind, {}).items()} for kind in ("moves", "scales")))


def measure(skinned, clip, steps=90):
    """Travel speed that keeps the soles still, leftover sliding, sole height range and loop gap (model units)."""
    ground = skinned.positions[:, 1].min()
    height = np.ptp(skinned.positions[:, 1])
    touch = height * .0055
    length = clip["times"][-1]
    speeds, low, last = [], [], None
    for i in range(steps + 1):
        now = skinned.deform(*pose_at(skinned, clip, length * i / steps))
        low.append(now[:, 1].min() - ground)
        if last is not None:
            both = (now[:, 1] - ground < touch) & (last[:, 1] - ground < touch)
            speeds.append(-(now[both, 2] - last[both, 2]) / (length / steps))
        last = now
    speeds = np.concatenate(speeds)
    if not len(speeds):
        raise ValueError("동작에서 발이 땅에 닿는 순간을 찾지 못했습니다.")
    speed = float(np.median(speeds))
    gap = 2 * np.arccos(np.clip(np.abs((clip["rotations"][0] * clip["rotations"][-1]).sum(1)), 0, 1))
    return {"speed": speed, "slide": float(np.median(np.abs(speeds - speed))), "sole_low": float(min(low)),
            "sole_high": float(max(low)), "loop_gap_deg": float(np.degrees(gap.max())), "seconds": float(length)}


def steady(skinned, clip, steps=120, rounds=3):
    """Moves the hips a little forward and back so that the sole on the ground travels at one speed.

    Short legs and big shoes change the stride of a clip; without this the soles skate although the average speed fits.
    Keeps the best round, and only when the travel speed stays what it was.
    """
    first = best = measure(skinned, clip)
    if abs(first["speed"]) < .2 * np.ptp(skinned.positions[:, 1]):
        return clip
    ground, touch = skinned.positions[:, 1].min(), np.ptp(skinned.positions[:, 1]) * .0055
    length, found, now_clip = clip["times"][-1], clip, clip
    for _ in range(rounds):
        off, last = np.zeros(steps), None
        for i in range(steps + 1):
            now = skinned.deform(*pose_at(skinned, now_clip, length * i / steps))
            if last is not None:
                both = (now[:, 1] - ground < touch) & (last[:, 1] - ground < touch)
                if both.any():
                    off[i - 1] = -np.median(now[both, 2] - last[both, 2]) * steps / length - first["speed"]
            last = now
        # Whatever would drift the body away over a whole loop is spread evenly.
        path = np.r_[0, np.cumsum(off - off.mean())] * length / steps
        now_clip = dict(now_clip, hips=now_clip["hips"].copy())
        now_clip["hips"][:, 2] += np.interp(clip["times"], np.arange(steps + 1) * length / steps, path - path.mean())
        got = measure(skinned, now_clip)
        if got["slide"] < best["slide"] and abs(got["speed"] / first["speed"] - 1) < .1:
            best, found = got, now_clip
    return found


def attach(skinned, clips):
    """Writes the clips into the model as glTF animations."""
    model = skinned.model
    model.json["animations"] = []
    for name, clip in clips.items():
        times = model.add_accessor(clip["times"].reshape(-1, 1), "SCALAR")
        samplers = [{"input": times, "output": model.add_accessor(clip["hips"], "VEC3"), "interpolation": "LINEAR"}]
        channels = [{"sampler": 0, "target": {"node": skinned.joints[skinned.at["Hips"]], "path": "translation"}}]
        # Helper bones added later (rig.add_bones) come last and never turn.
        for i, joint in enumerate(skinned.joints[:clip["rotations"].shape[1]]):
            samplers.append({"input": times, "output": model.add_accessor(clip["rotations"][:, i], "VEC4"), "interpolation": "LINEAR"})
            channels.append({"sampler": len(samplers) - 1, "target": {"node": joint, "path": "rotation"}})
        for kind, path in (("moves", "translation"), ("scales", "scale")):
            for bone, values in clip.get(kind, {}).items():
                samplers.append({"input": times, "output": model.add_accessor(values, "VEC3"), "interpolation": "LINEAR"})
                channels.append({"sampler": len(samplers) - 1, "target": {"node": skinned.joints[skinned.at[bone]], "path": path}})
        model.json["animations"].append({"name": name, "samplers": samplers, "channels": channels})
