"""Skeleton step: ComfyUI's SkinTokens node adds Mixamo-named bones; Skinned poses the result on the CPU."""

import json
import os
import shutil
import time

import numpy as np

import comfy3d
import glb

NODE = "SkinTokensRig"  # custom node ComfyUI-SkinTokens-NoBlender (needs diffusers 0.40.x)
REQUIRED = ("Hips", "Spine", "Neck", "Head", "LeftArm", "LeftForeArm", "LeftHand", "RightArm", "RightForeArm",
            "RightHand", "LeftUpLeg", "LeftLeg", "LeftFoot", "RightUpLeg", "RightLeg", "RightFoot")


def make(model_path, out_path, comfy_root, base_url="http://127.0.0.1:8188", beams=10):
    """Sends a GLB through SkinTokens and stores the rigged GLB at out_path."""
    client = comfy3d.Comfy(base_url)
    if NODE not in client.get_json("/object_info/" + NODE):
        raise ValueError("ComfyUI에 뼈대 노드(%s)가 없습니다. ComfyUI-SkinTokens-NoBlender를 설치하고 다시 켭니다." % NODE)
    outputs = client.get_json("/object_info/Load3DAdvanced")["Load3DAdvanced"]["output"]
    slot = next(i for i, kind in enumerate(outputs) if kind.startswith("FILE_3D"))
    stem = "character-rig-%d" % int(time.time())
    folder = os.path.join(comfy_root, "ComfyUI", "input", "3d")
    os.makedirs(folder, exist_ok=True)
    source = os.path.join(folder, stem + ".glb")
    shutil.copy(model_path, source)
    try:
        client.run({
            "1": {"class_type": "SkinTokensLoader", "inputs": {"model": "articulation (GRPO)"}},
            "2": {"class_type": "Load3DAdvanced", "inputs": {"model_file": "3d/%s.glb" % stem, "viewport_state": {},
                                                             "width": 512, "height": 512}},
            "3": {"class_type": NODE, "inputs": {
                "model": ["1", 0], "mesh": ["2", slot], "filename_prefix": stem, "relabel": True, "convention": "Mixamo",
                "relabel_fingers": True, "clean_weights": True, "use_transfer": True, "use_postprocess": True, "num_beams": beams}},
            "4": {"class_type": "Save3DAdvanced", "inputs": {"model_3d": ["3", 0], "filename_prefix": "3d/" + stem,
                                                             "viewport_state": {}, "width": 512, "height": 512}},
        }, timeout_seconds=600)
    finally:
        os.remove(source)
    folder = os.path.join(comfy_root, "ComfyUI", "output", "3d")
    made = [f for f in os.listdir(folder) if f.startswith(stem)]
    if not made:
        raise RuntimeError("뼈대가 들어간 GLB를 찾지 못했습니다: " + stem)
    shutil.copy(os.path.join(folder, made[0]), out_path)


def short(name):
    return (name or "").split(":")[-1]


def quat_matrix(q):
    x, y, z, w = q
    return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                     [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                     [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


def quaternion(m):
    w = np.sqrt(max(0, 1 + np.trace(m))) / 2
    if w > .05:
        q = np.array([(m[2, 1] - m[1, 2]) / (4 * w), (m[0, 2] - m[2, 0]) / (4 * w), (m[1, 0] - m[0, 1]) / (4 * w), w])
    else:
        i = int(np.argmax(np.diag(m)))
        a, b = (i + 1) % 3, (i + 2) % 3
        s = 2 * np.sqrt(1 + m[i, i] - m[a, a] - m[b, b])
        q = np.zeros(4)
        q[i], q[a], q[b], q[3] = s / 4, (m[a, i] + m[i, a]) / s, (m[b, i] + m[i, b]) / s, (m[b, a] - m[a, b]) / s
    return q / np.linalg.norm(q)


def rotation(axis, degrees):
    a = np.radians(degrees)
    c, s = np.cos(a), np.sin(a)
    return np.array({"x": [[1, 0, 0], [0, c, -s], [0, s, c]], "y": [[c, 0, s], [0, 1, 0], [-s, 0, c]],
                     "z": [[c, -s, 0], [s, c, 0], [0, 0, 1]]}[axis])


class Skinned:
    """A rigged model that can be posed: rotations are local, on top of the rest pose."""

    def __init__(self, model):
        self.model = model
        nodes, skin = model.json["nodes"], model.json["skins"][0]
        self.joints = skin["joints"]
        self.names = [short(nodes[j].get("name")) for j in self.joints]
        self.at = {n: i for i, n in enumerate(self.names)}
        parents = {c: i for i, n in enumerate(nodes) for c in n.get("children", [])}
        self.parent = [self.joints.index(parents[j]) if parents.get(j) in self.joints else -1 for j in self.joints]
        self.above = parents.get(self.joints[self.at["Hips"]]) if "Hips" in self.at else None
        self.inverse = model.accessor(skin["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1).astype(float)
        self.index = model.attribute("JOINTS_0").astype(int)
        self.weight = model.attribute("WEIGHTS_0").astype(float)
        self.positions, self.faces = model.positions, model.faces
        self.local = []
        for j in self.joints:
            m = np.eye(4)
            if "matrix" in nodes[j]:
                m = np.array(nodes[j]["matrix"], float).reshape(4, 4).T
            else:
                m[:3, :3] = quat_matrix(nodes[j].get("rotation", (0, 0, 0, 1))) * np.array(nodes[j].get("scale", (1, 1, 1)))
                m[:3, 3] = nodes[j].get("translation", (0, 0, 0))
            self.local.append(m)
        missing = [n for n in REQUIRED if n not in self.at]
        if missing:
            raise ValueError("뼈대에 필요한 뼈가 없습니다: " + ", ".join(missing))

    def world(self, pose=None, hips=None, moves=None, scales=None):
        """Joint matrices; pose maps bone names to local 3x3 rotations, hips replaces the hip position.

        moves and scales map bone names to a new local position and to a scale along the bone's own axes."""
        out = [None] * len(self.joints)

        def solve(i):
            if out[i] is None:
                m = self.local[i].copy()
                if hips is not None and self.names[i] == "Hips":
                    m[:3, 3] = hips
                turn = (pose or {}).get(self.names[i])
                if turn is not None:
                    m[:3, :3] = m[:3, :3] @ turn
                if moves and self.names[i] in moves:
                    m[:3, 3] = moves[self.names[i]]
                if scales and self.names[i] in scales:
                    m[:3, :3] = m[:3, :3] * scales[self.names[i]]
                out[i] = solve(self.parent[i]) @ m if self.parent[i] >= 0 else m
            return out[i]
        return np.array([solve(i) for i in range(len(self.joints))])

    def deform(self, pose=None, hips=None, moves=None, scales=None):
        turned = self.world(pose, hips, moves, scales) @ self.inverse
        blended = (turned[self.index] * self.weight[..., None, None]).sum(1)
        return (blended[:, :3, :3] @ self.positions[..., None])[..., 0] + blended[:, :3, 3]


def dense(skinned):
    """Weights as one column per bone."""
    out = np.zeros((len(skinned.positions), len(skinned.joints)))
    for column in range(4):
        np.add.at(out, (np.arange(len(out)), skinned.index[:, column]), skinned.weight[:, column])
    return out


def strongest(weights):
    """The four strongest bones of every vertex, which is what glTF keeps: (joints, weights)."""
    joints = np.argsort(-weights, 1)[:, :4]
    kept = np.take_along_axis(weights, joints, 1)
    kept /= kept.sum(1, keepdims=True)
    joints[kept == 0] = 0
    return joints, kept


def add_bones(skinned, bones):
    """Adds leaf bones that only scale their own skin: {name: (parent bone, world position, world axes 3x3, share)}.

    share is how much of the vertex's weight on the given columns goes to the new bone: (columns, 0..1 per vertex).
    A leaf has no children, so stretching it never skews the bones further down the limb.
    """
    model, weights = skinned.model, dense(skinned)
    nodes, skin = model.json["nodes"], model.json["skins"][0]
    rest, inverse = skinned.world(), list(skinned.inverse)
    for name, (parent, spot, axes, (columns, share)) in bones.items():
        at = np.eye(4)
        at[:3, :3], at[:3, 3] = axes, spot
        local = np.linalg.inv(rest[skinned.at[parent]]) @ at
        nodes.append({"name": name, "translation": local[:3, 3].tolist(), "rotation": quaternion(local[:3, :3]).tolist(),
                      "scale": [1, 1, 1]})
        nodes[skinned.joints[skinned.at[parent]]].setdefault("children", []).append(len(nodes) - 1)
        skin["joints"].append(len(nodes) - 1)
        inverse.append(np.linalg.inv(at))
        taken = weights[:, columns] * share[:, None]
        weights[:, columns] -= taken
        weights = np.c_[weights, taken.sum(1)]
    skin["inverseBindMatrices"] = model.add_accessor(np.array(inverse).transpose(0, 2, 1).reshape(-1, 16), "MAT4")
    joints, kept = strongest(weights)
    model.primitive["attributes"]["JOINTS_0"] = model.add_accessor(joints, "VEC4", "<u2")
    model.primitive["attributes"]["WEIGHTS_0"] = model.add_accessor(kept, "VEC4")
    return Skinned(model)


def hold_to_trunk(skinned, vertices):
    """Takes the pull of arms and legs off the given vertices (a waistcoat) and gives it to the trunk.

    Vertices below the knees are left alone, so a shoe buckle may share its colour with the waistcoat's trim.
    """
    weights, spot = dense(skinned), skinned.world()[:, :3, 3]
    vertices = vertices & (skinned.positions[:, 1] > spot[skinned.at["LeftLeg"], 1])
    limbs = [i for i, n in enumerate(skinned.names) if n.startswith(("Left", "Right")) and "Shoulder" not in n]
    trunk = [i for i, n in enumerate(skinned.names) if n in ("Hips", "Spine", "Spine1", "Spine2")]
    pull = weights[:, limbs].sum(1) * vertices
    near = 1 / (np.abs(skinned.positions[:, 1][:, None] - spot[trunk, 1]) + 1e-3) ** 2
    weights[np.ix_(vertices, limbs)] = 0
    weights[:, trunk] += near / near.sum(1, keepdims=True) * pull[:, None]
    joints, kept = strongest(weights)
    skinned.model.primitive["attributes"]["JOINTS_0"] = skinned.model.add_accessor(joints, "VEC4", "<u2")
    skinned.model.primitive["attributes"]["WEIGHTS_0"] = skinned.model.add_accessor(kept, "VEC4")
    return Skinned(skinned.model)


def stretch(skinned, pose):
    """Largest edge growth of a pose and how many edges grow more than three times."""
    faces, rest = skinned.faces, skinned.positions
    turned = skinned.deform(pose)
    before = np.maximum(np.linalg.norm(rest[faces] - rest[faces[:, [1, 2, 0]]], axis=2), .004)
    ratio = np.linalg.norm(turned[faces] - turned[faces[:, [1, 2, 0]]], axis=2) / before
    return float(ratio.max()), int((ratio > 3).sum())
