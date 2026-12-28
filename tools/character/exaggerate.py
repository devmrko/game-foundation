"""Finds the ears or the belly of a finished model and makes them bigger.

Image models tone extreme proportions down, so the definition asks for the rest: "exaggerate": {"ears": 1.9, "belly": 1.4}.
"""

import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

import rig
from face_paint import ramp
from toon import face_parts


def ears(model, parts, face):
    """Per vertex 0..1 (how much it belongs to an ear) and {side: attachment point}; side is +1 for x > 0.

    An ear is the connected skin that sticks out sideways past the cheeks, so it is found again after it was enlarged.
    """
    points, faces = model.positions, model.faces
    centre = points[faces].mean(1)
    # Judge an ear by the place it grows from: once enlarged it leaves the range the definition gives for skin.
    centre[:, 0] = np.clip(centre[:, 0], -face["half_width"], face["half_width"])
    of_skin = face_parts(model, parts, centre) == list(parts).index("skin")
    # Split vertices share one value, so seams stay closed. A vertex is skin when most faces around it are.
    first, weld = np.unique(np.round(points, 5), axis=0, return_index=True, return_inverse=True)[1:]
    weld = weld.ravel()
    corner, spot = weld[faces], points[first]
    around = np.bincount(corner.ravel(), minlength=len(first))
    bare = np.bincount(corner.ravel(), np.repeat(of_skin, 3), len(first)) > .5 * around
    head = spot[:, 1] > face["chin"]
    out, roots = np.zeros(len(first)), {}
    for side in (1, -1):
        x = spot[:, 0] * side
        root = 1.25 * face["half_width"]
        past = bare & head & (x > root)
        level = past & (spot[:, 1] > face["mouth"]) & (spot[:, 1] < face["brow"])
        if not level.any():
            raise ValueError("귀를 찾지 못했습니다. 머리카락에 가렸거나 피부색과 다릅니다.")
        edges = np.r_[corner[:, [0, 1]], corner[:, [1, 2]], corner[:, [2, 0]]]
        edges = edges[past[edges].all(1)]
        label = connected_components(coo_matrix((np.ones(len(edges)), edges.T), (len(first),) * 2), False)[1]
        tip = np.where(level, x, -np.inf).argmax()
        ear = past & (label == label[tip])
        out[ear] = ramp(x[ear], root, root + .4 * (x[tip] - root))
        body = spot[ear & (x > root + .3 * (x[tip] - root))]
        roots[side] = np.r_[root * side, (body.min(0) + body.max(0))[1:] / 2]
    return out[weld], roots


def belly(skinned):
    """(share, middle, pivot, columns): how much every vertex swells with the belly (0..1), the belly's middle, the
    point near the spine it swells from, and the bones it is taken from.

    The share only depends on the place, so shirt, waistcoat and waistband swell together and do not cut through
    each other. It fades out all the way to the chest and the crotch: a slope, not a ball stuck on the front.
    """
    points, spot, weights = skinned.positions, skinned.world()[:, :3, 3], rig.dense(skinned)
    trunk = [skinned.at[n] for n in ("Hips", "Spine", "Spine1", "Spine2")]
    limbs = [i for i, n in enumerate(skinned.names) if "Arm" in n or "Hand" in n or n == "Head"]
    low, high = spot[skinned.at["LeftUpLeg"], 1], spot[skinned.at["Spine2"], 1]
    inside = (weights[:, trunk].sum(1) > .6) & (points[:, 1] > low) & (points[:, 1] < high)
    if not inside.any():
        raise ValueError("배를 찾지 못했습니다.")
    back, front = points[inside, 2].min(), points[inside, 2].max()
    middle = np.array([0, low + .4 * (high - low), (back + front) / 2])
    size = np.array([np.abs(points[inside, 0]).max() * 1.1, (high - low) * .7, (front - back) * .65])
    share = np.clip((1.35 - np.linalg.norm((points - middle) / size, axis=1)) / 1.05, 0, 1)
    share = share * share * (3 - 2 * share) * (1 - weights[:, limbs].sum(1))
    pivot = np.array([0, middle[1], back + .3 * (front - back)])
    share = share * np.clip((points[:, 2] - back) / (pivot[2] - back), 0, 1)     # the back stays straight
    return share, middle, pivot, [i for i in range(len(skinned.names)) if i not in limbs]


def apply(model, definition, face):
    """Changes the shape of a rigged model as the definition asks."""
    wanted = definition.get("exaggerate", {})
    if "ears" in wanted:
        _ears(model, definition["parts"], face, wanted["ears"])
    if "belly" in wanted:
        share, middle, _, _ = belly(rig.Skinned(model))
        points = model.positions
        away = points - middle
        # Forward and sideways more than up, and hardly backwards: a paunch, not a balloon.
        grow = np.stack([np.full(len(points), .8), np.full(len(points), .45), np.where(away[:, 2] > 0, 1.2, .15)], 1)
        model.move_vertices(points + away * grow * (wanted["belly"] - 1) * share[:, None])


def _ears(model, parts, face, factor):
    """Moves the ear vertices away from where the ear meets the head."""
    share, roots = ears(model, parts, face)
    points = model.positions.copy()
    for side, root in roots.items():
        mine = points[:, 0] * side > 0
        points[mine] += (points[mine] - root) * (factor - 1) * share[mine, None]
    model.move_vertices(points)
