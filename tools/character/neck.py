"""Joins a head to a body through the bare neck: both are cut by the same slanted plane, the head's neck is bent to the
body's cross-section and a thin strip closes the gap, so the surface stays one piece without a visible step.

The plane is lower in front because the chin hangs below the hairline of the nape. Heights here are "levels":
y - slope * z, which turns the slanted plane into a constant.
"""

from collections import namedtuple

import numpy as np

SLOPES = (0, -.2, -.4, -.6, -.8, -1.0)
BAND = .03          # share of the height over which shape, weights and colour blend
GAP = .004

Surface = namedtuple("Surface", "points uvs weights faces")     # weights: one column per bone


def weld(positions):
    return np.unique(np.round(positions, 5), axis=0, return_inverse=True)[1].ravel()


def level(points, slope):
    return points[:, 1] - slope * points[:, 2]


def clip(surface, slope, height, above):
    """The part of the surface on one side of the plane; crossing triangles are cut exactly on it."""
    side = (level(surface.points, slope) - height) * (1 if above else -1)
    faces, inside = surface.faces, side[surface.faces] > 0
    count = inside.sum(1)
    out, made = [faces[count == 3]], {}
    fields = [list(f) for f in surface[:3]]
    keys = weld(surface.points)

    def middle(a, b):
        # The same edge must give the same point on both of its sides, whichever texture chart it belongs to.
        if (a, b) not in made:
            i, j = (a, b) if keys[a] < keys[b] else (b, a)
            t = side[i] / (side[i] - side[j])
            for field in fields:
                field.append(field[i] * (1 - t) + field[j] * t)
            made[a, b] = made[b, a] = len(fields[0]) - 1
        return made[a, b]
    for face, flags in zip(faces[(count == 1) | (count == 2)], inside[(count == 1) | (count == 2)]):
        lone = int(np.flatnonzero(flags == (flags.sum() == 1))[0])
        a, b, c = np.roll(face, -lone)
        ab, ac = middle(a, b), middle(a, c)
        out.append(np.array([[a, ab, ac]] if flags.sum() == 1 else [[ab, b, c], [ab, c, ac]]))
    faces = np.concatenate(out)
    used, back = np.unique(faces, return_inverse=True)
    return Surface(*(np.array(f)[used] for f in fields), back.reshape(-1, 3))


def section(points, faces, skin, slope, height, reach):
    """Where the plane crosses the middle of the body: (all skin and one closed loop, perimeter, centre)."""
    at = level(points, slope)[faces] - height
    crossing = (at.min(1) < 0) & (at.max(1) >= 0) & (np.abs(points[faces][:, :, 0]).mean(1) < reach)
    if crossing.sum() < 8 or not skin[crossing].all():
        return None
    ends = []
    for triangle, value in zip(points[faces[crossing]], at[crossing]):
        ends.append([triangle[i] + (triangle[j] - triangle[i]) * value[i] / (value[i] - value[j])
                     for i, j in ((0, 1), (1, 2), (2, 0)) if (value[i] < 0) != (value[j] < 0)])
    ends = np.array(ends)
    ids = weld(ends.reshape(-1, 3)).reshape(-1, 2)
    follow = {}
    for a, b in ids[ids[:, 0] != ids[:, 1]]:
        follow.setdefault(a, set()).add(b)
        follow.setdefault(b, set()).add(a)
    if any(len(v) != 2 for v in follow.values()):
        return None
    seen, todo = set(), [ids[0, 0]]
    while todo:
        i = todo.pop()
        if i not in seen:
            seen.add(i)
            todo += follow.get(i, ())
    if len(seen) != len(follow):
        return None
    flat = ends.reshape(-1, 3)
    return np.linalg.norm(ends[:, 0] - ends[:, 1], axis=1).sum(), (flat.min(0) + flat.max(0)) / 2


def choose(body, head, tall):
    """The slope and the two levels with the thinnest all-skin sections; body and head are (points, faces, skin, neck y)."""
    best = None
    for slope in SLOPES:
        found = []
        for points, faces, skin, start in (body, head):
            options = [(section(points, faces, skin, slope, h, .1 * tall), h)
                       for h in np.arange(start - .03 * tall, start + .08 * tall, .004 * tall)]
            found.append([(s, h) for s, h in options if s])
        if all(found):
            pair = [min(f, key=lambda o: o[0][0]) for f in found]
            total = sum(p[0][0] for p in pair)
            if best is None or total < best[0]:
                best = total, slope, pair
    if best is None:
        raise ValueError("맨살만 지나는 목 단면을 찾지 못했습니다. 머리카락이나 옷깃이 목을 다 덮으면 목도리 방식(swap에 덮는 부위)을 씁니다.")
    (body_cut, body_level), (head_cut, head_level) = best[2]
    return best[1], body_level, head_level, body_cut[1], head_cut[1]


def rim(surface, slope, height, tolerance):
    """Open edges lying on the cut, as vertex pairs in face order."""
    ids = weld(surface.points)
    directed = np.concatenate([surface.faces[:, [0, 1]], surface.faces[:, [1, 2]], surface.faces[:, [2, 0]]])
    known = {(ids[a], ids[b]) for a, b in directed}
    near = np.abs(level(surface.points, slope) - height) < tolerance
    return np.array([(a, b) for a, b in directed if near[a] and near[b] and ids[a] != ids[b] and (ids[b], ids[a]) not in known])


def angles(points, centre):
    return np.arctan2(points[:, 2] - centre[2], points[:, 0] - centre[0])


def around(at, known, values):
    """Periodic interpolation over the angle."""
    order = np.argsort(known)
    return np.interp(at, known[order], values[order], period=2 * np.pi)


def join(body, head, slope, height, centre, tall, turn):
    """body, head: surfaces already placed so that both sections share centre and level. turn: weight row of the head bone.

    Returns the closed body (with the strip) and the bent head.
    """
    gap, band = GAP * tall, BAND * tall
    body, head = clip(body, slope, height, False), clip(head, slope, height + gap, True)
    low, high = rim(body, slope, height, 1e-4 * tall), rim(head, slope, height + gap, 1e-4 * tall)
    if len(low) < 8 or len(high) < 8:
        raise ValueError("목 단면이 닫힌 고리가 아닙니다.")
    radius = lambda p: np.hypot(p[:, 0] - centre[0], p[:, 2] - centre[2])
    low_points, high_points = body.points[low[:, 0]], head.points[high[:, 0]]
    low_angle = angles(low_points, centre)
    angle = angles(head.points, centre)
    ratio = around(angle, low_angle, radius(low_points)) / around(angle, angles(high_points, centre), radius(high_points))
    t = np.clip((level(head.points, slope) - height - gap) / band, 0, 1)
    t = t * t * (3 - 2 * t)
    points = head.points.copy()
    points[:, [0, 2]] = centre[[0, 2]] + (points[:, [0, 2]] - centre[[0, 2]]) * (1 + (ratio - 1) * (1 - t))[:, None]
    # Moving a point inwards or outwards must not take it off the slanted plane.
    points[:, 1] += slope * (points[:, 2] - head.points[:, 2])
    near = np.abs(((angle[:, None] - low_angle + np.pi) % (2 * np.pi)) - np.pi).argmin(1)
    weights = body.weights[low[near, 0]] * (1 - t)[:, None] + turn * t[:, None]
    head = Surface(points, head.uvs, weights, head.faces)

    # The strip: walk both rims by angle. Its texture coordinates repeat the body's rim, so it takes that colour.
    # A rim edge runs opposite to the neighbour it is missing, so the strip uses it reversed.
    high_loop = high[:, 0][np.unique(weld(points)[high[:, 0]], return_index=True)[1]]
    high_angle = angles(points[high_loop], centre)
    extra_points, extra_uv, extra_weights, extra_faces = [], [], [], []
    count = len(body.points)

    def add(point, uv, weight):
        extra_points.append(point), extra_uv.append(uv), extra_weights.append(weight)
        return count + len(extra_points) - 1
    nearest = lambda value: int(np.abs((high_angle - value + np.pi) % (2 * np.pi) - np.pi).argmin())
    order = np.argsort(high_angle)
    place = np.empty(len(order), int)
    place[order] = np.arange(len(order))
    for a, b in low:
        first, last = (nearest(angles(body.points[[v]], centre)[0]) for v in (a, b))
        steps = (place[last] - place[first] + len(order) // 2) % len(order) - len(order) // 2
        walk = [order[(place[first] + k * np.sign(steps)) % len(order)] for k in range(abs(steps) + 1)]
        top = [add(points[high_loop[i]], body.uvs[a], weights[high_loop[i]]) for i in walk]
        for i, j in zip(top, top[1:]):
            extra_faces.append([a, i, j])
        extra_faces.append([b, a, top[-1]])
    body = Surface(np.r_[body.points, extra_points], np.r_[body.uvs, extra_uv], np.r_[body.weights, extra_weights],
                   np.r_[body.faces, extra_faces])
    return body, head
