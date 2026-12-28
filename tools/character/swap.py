"""Shared body: puts the head (and scarf) of one finished character on the rigged, animated body of another.

    python tools/character/swap.py <definition.json> --head <head run>/04-toon.glb --body <body run>/04-toon.glb
        --body-definition <body.json> --profile <profile.json> --out <folder>

The definition's "swap" section says which parts come from the head model and where ({part: [boxes]}, fractions of the
height). The body keeps its skeleton, weights and clips; its clothes and hands are recoloured to the definition. Both
models must be in the same rest pose. When "swap" names a scarf or collar, it hides the seam; with only hair and skin the
bare necks are matched and closed (neck.py).
"""

import argparse
import json
import os
import sys
from collections import namedtuple

import numpy as np

import character
import game_profile
import glb
import model as steps
import neck
import rig
from face_paint import SIZE, Parts, bilinear
from toon import _allowed

HEAD_DETAIL = 1.7   # the face gets this much more texture per centimetre than the clothes
GAP = 5             # texels between charts


def charts(uvs, faces):
    """Chart number per face: faces sharing a texture vertex position belong together."""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components

    _, weld = np.unique(np.round(uvs, 6), axis=0, return_inverse=True)
    corner = weld.ravel()[faces]
    edges = np.r_[corner[:, [0, 1]], corner[:, [1, 2]]]
    n = weld.max() + 1
    _, label = connected_components(coo_matrix((np.ones(len(edges)), edges.T), (n, n)), False)
    return np.unique(label[corner[:, 0]], return_inverse=True)[1].ravel()


def pack(sizes, side, gap):
    """Shelf packing at the largest common scale that fits; returns that scale and each chart's corner."""
    order = np.argsort(-sizes[:, 1])

    def place(scale):
        at, x, y, shelf = np.zeros_like(sizes), gap, gap, 0
        for i in order:
            w, h = sizes[i] * scale
            if x + w + gap > side:
                x, y, shelf = gap, y + shelf + gap, 0
            if x + w + gap > side or y + h + gap > side:
                return None
            at[i] = x, y
            x, shelf = x + w + gap, max(shelf, h)
        return at
    low, high = 0., side / sizes.max()
    for _ in range(30):
        middle = (low + high) / 2
        low, high = (middle, high) if place(middle) is not None else (low, middle)
    return low, place(low)


def tuck(positions, faces, centre, depth, inwards):
    """Extends the open lower edge down and towards the neck axis, so no gap shows. Returns points, faces, source vertex."""
    _, weld = np.unique(np.round(positions, 5), axis=0, return_inverse=True)
    weld = weld.ravel()
    directed = np.concatenate([faces[:, [0, 1]], faces[:, [1, 2]], faces[:, [2, 0]]])
    key = {(weld[a], weld[b]) for a, b in directed}
    rim = [(a, b) for a, b in directed if (weld[b], weld[a]) not in key]
    points, extra, source = list(positions), [], list(range(len(positions)))
    low = {}
    for a, b in rim:
        for v in (a, b):
            if v not in low:
                p = positions[v].copy()
                p[[0, 2]] += (centre[[0, 2]] - p[[0, 2]]) * inwards
                p[1] -= depth
                low[v] = len(points)
                points.append(p)
                source.append(v)
        extra += [[b, a, low[a]], [b, low[a], low[b]]]
    return np.array(points), np.r_[faces, np.array(extra, int).reshape(-1, 3)], np.array(source)


def kinds_of_faces(model, parts, boxes):
    """Part name index of every face, from its colour, limited to where that part may be."""
    names = Parts({n: p["colour"] for n, p in parts.items()})
    middle = model.positions[model.faces].mean(1)
    texture = model.texture(SIZE)
    colour = np.mean([bilinear(texture, (model.uvs[model.faces] * w[None, :, None]).sum(1) * SIZE)
                      for w in np.array([[.34, .33, .33], [.6, .2, .2], [.2, .6, .2], [.2, .2, .6]])], 0)
    ends = np.array([[0, model.positions[:, 1].min(), 0], [0, model.positions[:, 1].max(), 0]])
    allow = np.stack([_allowed(boxes(n), np.r_[middle, ends])[:-2] for n in names.names], 1)
    return names, (names.weights(colour) * allow + 1e-9 * allow).argmax(1), allow


Join = namedtuple("Join", "body head covers paint facts")     # surfaces, faces of the cover, colour hook


def _by_cover(head, body, placed, rigs, parts, take, budget):
    """A scarf or collar hides the seam: the body stops underneath it and the scarf's edge is tucked in."""
    names, kind, _ = kinds_of_faces(head, parts, lambda n: parts[n].get("where", [{}]))
    middle = head.positions[head.faces].mean(1)
    ends = np.array([[0, head.positions[:, 1].min(), 0], [0, head.positions[:, 1].max(), 0]])
    wanted = np.zeros(len(kind), bool)
    for name, boxes in take.items():
        wanted |= (kind == names.names.index(name)) & _allowed(boxes, np.r_[middle, ends])[:-2]
    wanted = largest(head.positions, head.faces, wanted)
    cover = wanted & np.isin(kind, [i for i, n in enumerate(names.names) if n in take and n not in ("hair", "skin")])
    if not cover.any():
        raise ValueError("swap에 적은 덮는 부위를 머리 모델에서 찾지 못했습니다.")
    # A red nose has the colour of a red scarf: only the connected piece around the neck counts.
    cover = largest(head.positions, head.faces, cover)
    tall, joint = np.ptp(body.positions[:, 1]), lambda n: rigs[1].world()[rigs[1].at[n]][:3, 3]
    ring = placed[head.faces[cover]].reshape(-1, 3)
    centre = np.array([np.median(ring[:, 0]), 0, (ring[:, 2].min() + ring[:, 2].max()) / 2])
    # A scarf end may hang down in front, so the height of the ring itself is read at the back of the neck.
    nape = ring[ring[:, 2] < centre[2], 1]
    cut = nape.min() + .25 * np.ptp(nape)
    covering = np.unique(head.faces[cover])
    placed[covering] += (placed[covering] - centre) * [.04, 0, .04]

    used, back = np.unique(head.faces[wanted], return_inverse=True)
    points, faces, source = tuck(placed[used], back.reshape(-1, 3), centre, .012 * tall, .3)
    source = used[source]
    covers = np.r_[cover[wanted], np.ones(len(faces) - wanted.sum(), bool)]
    keep = body.positions[body.faces][:, :, 1].mean(1) < cut
    keep |= np.abs(body.positions[body.faces][:, :, 0]).mean(1) > .13 * tall
    kept = thin(body.positions, body.faces[keep], budget - len(faces)) if budget else body.faces[keep]
    used, back = np.unique(kept, return_inverse=True)

    # Weights: the head turns with Head; the scarf follows the neck and settles on the chest below.
    level = (points[:, 1] - joint("Neck")[1]) / (joint("Head")[1] - joint("Neck")[1])
    chest = max((n for n in rigs[1].names if n.startswith("Spine")), key=lambda n: joint(n)[1])
    blend = np.stack([np.clip(-level + .5, 0, 1), np.zeros(len(level)), np.clip(level, 0, 1)], 1)
    blend[:, 1] = 1 - blend.sum(1).clip(0, 1)
    blend /= blend.sum(1, keepdims=True)
    blend[np.isin(source, np.unique(head.faces[wanted & ~cover]))] = 0, 0, 1
    weights = np.zeros((len(points), len(rigs[1].joints)))
    weights[:, [rigs[1].at[n] for n in (chest, "Neck", "Head")]] = blend

    def paint(colour, spot, of_head, of_cover):
        # Triangles along the scarf's edge still carry specks of the old jacket.
        for name in take:
            if name not in ("hair", "skin"):
                pure = np.clip(names.of(names.weights(colour[of_cover]), name) * 2, 0, 1)[:, None]
                colour[of_cover] = colour[of_cover] * pure + np.array(parts[name]["colour"]) * .85 * (1 - pure)
        return colour
    return Join(neck.Surface(body.positions[used], body.uvs[used], rig.dense(rigs[1])[used], back.reshape(-1, 3)),
                neck.Surface(points, head.uvs[source], weights, faces), covers, paint, {"cut": float(cut)})


def _by_neck(head, body, placed, rigs, parts, body_parts, budget):
    """Bare skin: the two necks are cut alike, matched and closed."""
    tall = np.ptp(body.positions[:, 1])
    sides = []
    for model, points, known, joints in ((body, body.positions, body_parts, rigs[1]), (head, placed, parts, rigs[1])):
        names, kind, _ = kinds_of_faces(model, known, lambda n: known[n].get("where", [{}]))
        sides.append((points, model.faces, kind == names.names.index("skin"), joints.world()[joints.at["Neck"]][1, 3]))
    slope, height, head_height, centre, head_centre = neck.choose(sides[0], sides[1], tall)
    move = np.array([centre[0] - head_centre[0], 0, centre[2] - head_centre[2]])
    move[1] = height - head_height + slope * move[2]
    turn = np.eye(len(rigs[1].joints))[rigs[1].at["Head"]]
    top = neck.Surface(placed + move, head.uvs, np.zeros((len(placed), len(turn))), head.faces)
    low, top = neck.join(neck.Surface(body.positions, body.uvs, rig.dense(rigs[1]), body.faces), top, slope, height, centre, tall, turn)
    # The other model's hands and lapels can also lie above the plane.
    top = neck.Surface(*top[:3], top.faces[largest(top.points, top.faces, np.ones(len(top.faces), bool))])
    low = neck.Surface(*low[:3], low.faces[largest(low.points, low.faces, np.ones(len(low.faces), bool))])
    if budget:
        low = neck.Surface(*low[:3], thin(low.points, low.faces, budget - len(top.faces)))
    skin = Parts({n: p["colour"] for n, p in {**body_parts, **parts}.items()})
    band = neck.BAND * tall

    def paint(colour, spot, of_head, of_cover):
        away = neck.level(spot, slope) - height
        is_skin = skin.of(skin.weights(colour), "skin")
        middle = np.abs(spot[:, 0] - centre[0]) < .1 * tall
        rims = [np.median(colour[side & middle & (is_skin > .8) & (np.abs(away) < band / 2)], 0) for side in (of_head, ~of_head)]
        below = ~of_head & middle & (away > -.12 * tall)
        colour[below] *= 1 + (rims[0] / np.maximum(rims[1], 1) - 1) * is_skin[below, None]
        near = middle * np.clip(1 - np.abs(away) / band, 0, 1) * is_skin   # not the hair of the nape
        return colour * (1 - near[:, None]) + rims[0] * near[:, None]
    return Join(low, top, np.zeros(len(top.faces), bool), paint,
                {"slope": slope, "cut": float(height), "neck_shift": move.tolist()})


def swap(head, body, definition, body_parts, out_path, budget=None):
    """head, body: rigged toon-step models. Returns facts about the join."""
    parts, take = definition["parts"], definition["swap"]
    rigs = rig.Skinned(head), rig.Skinned(body)

    # Same proportions: scale by body height below the neck, then neck joint on neck joint.
    joint = lambda r, n: r.world()[r.at[n]][:3, 3]
    sole = lambda m: m.positions[:, 1].min()
    scale = (joint(rigs[1], "Neck")[1] - sole(body)) / (joint(rigs[0], "Neck")[1] - sole(head))
    placed = (head.positions - joint(rigs[0], "Neck")) * scale + joint(rigs[1], "Neck")
    if set(take) <= {"hair", "skin"}:
        made = _by_neck(head, body, placed, rigs, parts, body_parts, budget)
    else:
        made = _by_cover(head, body, placed, rigs, parts, take, budget)
    low, top = made.body, made.head

    # One texture for both: repack every chart and copy its colours.
    points, weights = np.r_[low.points, top.points], np.r_[low.weights, top.weights]
    faces, old_uv = np.r_[low.faces, top.faces + len(low.points)], np.r_[low.uvs, top.uvs]
    from_head = np.arange(len(faces)) >= len(low.faces)
    chart = np.r_[charts(low.uvs, low.faces), charts(top.uvs, top.faces)]
    chart[from_head] += chart[~from_head].max() + 1
    vertices, uv, new_faces = repack(points, faces, old_uv, chart, from_head)
    index, bary, _ = glb.raster(uv * SIZE, new_faces, SIZE, SIZE)
    ty, tx = np.where(index >= 0)
    face, bary = index[ty, tx], bary[ty, tx][..., None]
    where = (old_uv[vertices][new_faces[face]] * bary).sum(1) * SIZE
    spot = (points[vertices][new_faces[face]] * bary).sum(1)
    of_head = from_head[face]
    colour = np.empty((len(ty), 3))
    colour[of_head] = bilinear(head.texture(SIZE), where[of_head])
    colour[~of_head] = bilinear(recolour(body, body_parts, parts), where[~of_head])
    atlas = np.zeros((SIZE, SIZE, 3))
    atlas[ty, tx] = made.paint(colour, spot, of_head, np.r_[np.zeros(len(low.faces), bool), made.covers][face])
    atlas = glb.pad_seams(atlas, index >= 0)

    joints, strongest = rig.strongest(weights)
    body.set_mesh(points[vertices], uv, new_faces, joints[vertices], strongest[vertices])
    body.set_texture(atlas, quality=95)
    body.save(out_path)
    return dict(made.facts, scale=float(scale), necks=[float(joint(r, "Neck")[1]) for r in rigs], head_faces=len(top.faces), body_faces=len(low.faces),
                texture_used=float((index >= 0).mean()))


def repack(points, faces, old_uv, chart, from_head):
    """New texture layout: every chart at an even density, the head finer. Returns source vertex, uv and faces."""
    boxes, zoom = [], []
    for c in range(chart.max() + 1):
        mine = faces[chart == c]
        low, high = old_uv[mine].min((0, 1)), old_uv[mine].max((0, 1))
        a, b = points[mine[:, 1]] - points[mine[:, 0]], points[mine[:, 2]] - points[mine[:, 0]]
        p, q = old_uv[mine[:, 1]] - old_uv[mine[:, 0]], old_uv[mine[:, 2]] - old_uv[mine[:, 0]]
        flat = np.abs(p[:, 0] * q[:, 1] - p[:, 1] * q[:, 0])
        real = np.linalg.norm(np.cross(a, b), axis=1)
        density = np.sqrt(real[flat > 1e-12].sum() / max(flat.sum(), 1e-12))
        zoom.append(min(density, 50) * (HEAD_DETAIL if from_head[chart == c][0] else 1))
        boxes.append((low, high))
    zoom = np.array(zoom)
    size = np.array([h - l for l, h in boxes]) * zoom[:, None]
    packed, at = pack(np.maximum(size, 1e-6), SIZE, GAP)
    new_faces, vertices, uv, count = np.empty_like(faces), [], [], 0
    for c in range(len(boxes)):
        chosen = chart == c
        ids, back = np.unique(faces[chosen], return_inverse=True)
        new_faces[chosen] = back.reshape(-1, 3) + count
        count += len(ids)
        vertices.append(ids)
        uv.append(((old_uv[ids] - boxes[c][0]) * zoom[c] * packed + at[c]) / SIZE)
    return np.concatenate(vertices), np.concatenate(uv), new_faces


def thin(positions, faces, limit):
    """Collapses the shortest edges away from borders and texture seams until at most `limit` faces are left."""
    faces = faces.copy()
    while len(faces) > limit:
        directed = np.concatenate([faces[:, [0, 1]], faces[:, [1, 2]], faces[:, [2, 0]]])
        n = len(positions)
        forward, reverse = directed[:, 0] * n + directed[:, 1], directed[:, 1] * n + directed[:, 0]
        rim = np.zeros(n, bool)
        rim[directed[~np.isin(reverse, forward)].ravel()] = True
        free = ~rim[directed[:, 0]]
        length = np.linalg.norm(positions[directed[:, 0]] - positions[directed[:, 1]], axis=1)
        busy, done = np.zeros(n, bool), 0
        for i in np.argsort(np.where(free, length, np.inf)):
            if not free[i] or 2 * done >= len(faces) - limit:
                break
            a, b = directed[i]
            touching = (faces == a).any(1)
            around = np.unique(faces[touching])
            shared = np.intersect1d(around, faces[(faces == b).any(1)])
            if busy[around].any() or len(shared) != 4:
                continue
            old = faces[touching & ~(faces == b).any(1)]
            new = np.where(old == a, b, old)
            before, after = (np.cross(positions[f[:, 1]] - positions[f[:, 0]], positions[f[:, 2]] - positions[f[:, 0]]) for f in (old, new))
            if ((before * after).sum(1) < .7 * np.linalg.norm(before, axis=1) * np.linalg.norm(after, axis=1)).any():
                continue
            busy[around] = True
            faces[faces == a] = b
            done += 1
        if not done:
            break
        faces = faces[(faces[:, 0] != faces[:, 1]) & (faces[:, 1] != faces[:, 2]) & (faces[:, 2] != faces[:, 0])]
    return faces


def largest(positions, faces, wanted):
    """Only the biggest connected piece, without specks that happen to have the right colour."""
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components

    _, weld = np.unique(np.round(positions, 5), axis=0, return_inverse=True)
    corner = weld.ravel()[faces]
    edges = np.r_[corner[wanted][:, [0, 1]], corner[wanted][:, [1, 2]]]
    n = weld.max() + 1
    _, label = connected_components(coo_matrix((np.ones(len(edges)), edges.T), (n, n)), False)
    of = label[corner[:, 0]]
    return wanted & (of == np.bincount(of[wanted]).argmax())


def recolour(body, old, new):
    """Body texture with every shared part moved from the old definition's colour to the new one, shading kept."""
    names = Parts({n: p["colour"] for n, p in old.items()})
    texture = body.texture(SIZE)
    index, weights, _ = glb.raster(body.uvs * SIZE, body.faces, SIZE, SIZE)
    ty, tx = np.where(index >= 0)
    spot = (body.positions[body.faces[index[ty, tx]]] * weights[ty, tx][..., None]).sum(1)
    ends = np.array([[0, body.positions[:, 1].min(), 0], [0, body.positions[:, 1].max(), 0]])
    allow = np.stack([_allowed(old[n].get("where", [{}]), np.r_[spot, ends])[:-2] for n in names.names], 1)
    part = names.weights(texture[ty, tx]) * allow + 1e-9 * allow + 1e-15
    part /= part.sum(1, keepdims=True)
    target = np.array([new[n]["colour"] if n in new else old[n]["colour"] for n in names.names], float)
    before = part @ names.palette
    texture[ty, tx] = np.clip(texture[ty, tx] / np.maximum(before, 1) * (part @ target), 0, 255)
    return glb.pad_seams(texture, index >= 0)


def main(argv=None):
    parser = argparse.ArgumentParser(description="완성한 캐릭터의 머리를 공통 몸에 붙이기")
    parser.add_argument("definition")
    parser.add_argument("--head", required=True, help="머리를 가져올 캐릭터의 04-toon.glb")
    parser.add_argument("--body", required=True, help="공통 몸의 04-toon.glb. 같은 폴더의 facts.json도 씀")
    parser.add_argument("--body-definition", required=True)
    parser.add_argument("--profile", required=True)
    parser.add_argument("--out", required=True)
    args = parser.parse_args(argv)
    try:
        definition, base = character.load(args.definition), character.load(args.body_definition)
        errors = character.check(definition) + character.check(base)
        if errors or not definition.get("swap"):
            raise ValueError("\n".join(errors) or "정의에 swap(머리 모델에서 가져올 부위)이 없습니다.")
        os.makedirs(args.out, exist_ok=True)
        profile = game_profile.load(args.profile)
        facts = swap(glb.Glb(args.head), glb.Glb(args.body), definition, base["parts"], os.path.join(args.out, "04-toon.glb"),
                     profile["model"]["lods"][0]["triangles"])
        print("붙이기: " + json.dumps(facts))
        # Legs are unchanged, so the body's measured clips still hold.
        kept = character.load(os.path.join(os.path.dirname(args.body), "facts.json"))
        kept["paint"] = character.load(os.path.join(os.path.dirname(args.head), "facts.json"))["paint"]
        face = kept["paint"]["face"]
        for name in face:       # the face moved with the head
            face[name] = face[name] * facts["scale"] if name == "half_width" else \
                (face[name] - facts["necks"][0]) * facts["scale"] + facts["necks"][1]
        with open(os.path.join(args.out, "facts.json"), "w", encoding="utf-8") as handle:
            json.dump(kept, handle, ensure_ascii=False, indent=1)
        final, metres, problems = steps.build(definition, profile, None, None, {}, args.out, "finish")
    except (OSError, ValueError, RuntimeError) as error:
        print("오류: %s" % error, file=sys.stderr)
        return 1
    print("완성: %s (%.2fMB)" % (final, os.path.getsize(final) / 1e6))
    for problem in problems:
        print("점검: " + problem)
    print("검사 통과" if not problems else "문제 %d건" % len(problems))
    return 1 if problems else 0


if __name__ == "__main__":
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
        sys.stderr.reconfigure(encoding="utf-8")
    sys.exit(main())
