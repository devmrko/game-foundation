"""Repaints a generated 3D model from its approved model sheet: part colours, front of the face, sides of the face.

The image-to-3D step gets the shape right but repaints the face and shifts the colours. Here the sheet's own pixels
are projected back. The front is aligned with MediaPipe landmarks found on both the sheet and the model. MediaPipe
fails on strict profiles, so the sides are aligned by the profile outline (bridge, nose tip, under the nose, chin).
"""

import os
import tempfile

import numpy as np
from PIL import Image

import face_landmarks
import glb
import imaging

SIZE = 2048
BROWS = (70, 63, 105, 66, 107, 46, 53, 52, 65, 55, 300, 293, 334, 296, 336, 276, 283, 282, 295, 285)
CHIN = 152
HEAD = .22          # share of the body height that surely contains the head
ZOOM = 5            # sheet pixels are enlarged this much for landmark search


def ramp(values, low, high):
    return np.clip((values - low) / float(high - low), 0, 1)


class Parts:
    """Soft classification of colours into the character's parts (jacket, hair, skin, ...)."""

    def __init__(self, colours):
        self.names = list(colours)
        self.palette = np.array([colours[n] for n in self.names], float)

    @staticmethod
    def _feature(colour):
        total = colour.sum(-1, keepdims=True) + 30
        return np.concatenate([colour / total * 3, total / 765 * .7], -1)

    def weights(self, colour):
        flat = colour.reshape(-1, 3)
        out = np.empty((len(flat), len(self.names)))
        target = self._feature(self.palette)
        for i in range(0, len(flat), 400000):
            distance = ((self._feature(flat[i:i + 400000])[:, None] - target) ** 2).sum(-1)
            out[i:i + 400000] = np.exp(-(distance - distance.min(-1, keepdims=True)) / .02)
        return (out / out.sum(-1, keepdims=True)).reshape(colour.shape[:-1] + (-1,))

    @property
    def cloth(self):
        return [n for n in self.names if n not in ("hair", "skin")]

    def of(self, weights, *names):
        return sum((weights[..., self.names.index(n)] for n in names if n in self.names), np.zeros(weights.shape[:-1]))


class View:
    """An orthographic view of the model laid over one figure of the sheet, in sheet pixels."""

    AXES = {"front": (0, 1, 2, 1), "faces_right": (2, 1, 0, -1), "faces_left": (2, -1, 0, 1)}

    def __init__(self, name, positions, box):
        across, self.sign, toward, facing = self.AXES[name]
        self.toward = positions[:, toward] * facing
        flat = positions[:, across] * self.sign
        self.scale = (box[3] - box[1]) / np.ptp(positions[:, 1])
        middle = (flat.min() + flat.max()) / 2
        self.points = np.stack([(flat - middle) * self.scale + (box[0] + box[2]) / 2.,
                                (positions[:, 1].max() - positions[:, 1]) * self.scale + box[1]], -1)
        self.box = box
        self.axis, self.facing = toward, facing


def bilinear(image, points):
    p = points - .5
    x = np.clip(np.floor(p[:, 0]).astype(int), 0, image.shape[1] - 2)
    y = np.clip(np.floor(p[:, 1]).astype(int), 0, image.shape[0] - 2)
    u, v = np.clip(p[:, 0] - x, 0, 1)[:, None], np.clip(p[:, 1] - y, 0, 1)[:, None]
    return (image[y, x] * (1 - u) + image[y, x + 1] * u) * (1 - v) + (image[y + 1, x] * (1 - u) + image[y + 1, x + 1] * u) * v


def thin_plate(source, target, smooth):
    """Smooth warp taking the source points to the target points."""
    def kernel(a, b):
        r = ((a[:, None] - b[None]) ** 2).sum(-1)
        return r * np.log(r + 1e-9) / 2
    n = len(source)
    affine = np.c_[np.ones(n), source]
    system = np.block([[kernel(source, source) + np.eye(n) * smooth, affine], [affine.T, np.zeros((3, 3))]])
    solved = np.linalg.solve(system, np.r_[target, np.zeros((3, 2))])

    def warp(points):
        return np.concatenate([kernel(p, source) @ solved[:n] + np.c_[np.ones(len(p)), p] @ solved[n:]
                               for p in np.array_split(points, max(1, len(points) // 20000))])
    return warp


def _render(points, depth, faces, uvs, texture, origin, size, zoom, background=(220, 220, 220)):
    index, weights, buffer = glb.raster((points - origin) * zoom, faces, size[0] * zoom, size[1] * zoom, depth)
    uv = (uvs[faces[index]] * weights[..., None]).sum(2)
    at = np.clip((uv * len(texture)).astype(int), 0, len(texture) - 1)
    image = texture[at[..., 1], at[..., 0]]
    image[index < 0] = background
    return image, index, buffer


def _landmarks(comfy_root, sheet, rendered, origin, size):
    """The same 478 points on the sheet's front view and on the model, in sheet pixels."""
    with tempfile.TemporaryDirectory() as folder:
        paths = [os.path.join(folder, n) for n in ("sheet.png", "model.png")]
        crop = Image.fromarray(sheet.astype("uint8")).crop((origin[0], origin[1], origin[0] + size[0], origin[1] + size[1]))
        crop.resize((size[0] * ZOOM, size[1] * ZOOM), Image.BICUBIC).save(paths[0])
        Image.fromarray(rendered.astype("uint8")).save(paths[1])
        found = face_landmarks.find(comfy_root, paths)
    for path, name in zip(paths, ("시트 정면", "3D 모델 정면")):
        if not found[path]:
            raise ValueError("%s에서 얼굴을 찾지 못했습니다. 얼굴이 가려졌거나 사람 얼굴 비율과 많이 다릅니다." % name)
    return [np.array(found[p])[:468] / ZOOM + origin for p in paths]


def outline(solid, rows, side):
    """Frontmost filled column per row; side is +1 when the figure faces right."""
    line = np.full(len(rows), np.nan)
    for i, y in enumerate(rows):
        filled = np.flatnonzero(solid[y])
        if len(filled):
            line[i] = filled[-1] if side > 0 else filled[0]
    return line


def profile_marks(line, side, brow, chin):
    """Rows of the bridge, nose tip, under-nose and chin edge on a profile outline (line indexed by row)."""
    x = line * side
    x = np.convolve(np.pad(x, 2, mode="edge"), np.ones(5) / 5, "valid")
    nose = brow + int(np.nanargmax(x[brow:chin]))
    bridge = brow + int(np.nanargmin(x[brow:nose])) if nose > brow + 1 else brow
    under = nose + int(np.nanargmin(x[nose:nose + max(3, (chin - nose) // 2)]))
    # The chin edge: the largest step back within a short distance around the landmark chin row.
    reach = max(4, (chin - nose) // 3)
    steps = [x[r] - x[min(r + 3, len(x) - 1)] for r in range(chin - reach, chin + reach)]
    return [bridge, nose, under, chin - reach + int(np.nanargmax(steps))]


def repaint(model, sheet_image, parts, comfy_root, report=print, where=None):
    """Returns the repainted texture (SIZE x SIZE) and a dict of measurements.

    where: {part: [boxes]} of the definition, so brown hair, buttons and shoes are not mistaken for each other.
    """
    from toon import _allowed
    sheet = np.array(sheet_image.convert("RGB")).astype(float)
    boxes = imaging.figures(imaging.cut_out(sheet_image))
    problems = imaging.sheet_problems(boxes, 4)
    if problems:
        raise ValueError(" ".join(problems))
    background = np.median(sheet[:20, :20].reshape(-1, 3), 0)
    solid = np.abs(sheet - background).max(-1) > 40
    positions, uvs, faces = model.positions, model.uvs, model.faces
    texture = model.texture(SIZE)
    original = texture.copy()
    views = {n: View(n, positions, boxes[i]) for i, n in ((0, "front"), (1, "faces_right"), (3, "faces_left"))}
    front = views["front"]
    height = front.box[3] - front.box[1]
    facts = {"colours": {}, "profile": {}}

    # 1. Part colours: median of each part seen from the front, model against sheet.
    shape = (sheet.shape[1], sheet.shape[0])
    seen, index, _ = _render(front.points, front.toward, faces, uvs, texture, np.zeros(2), shape, 1)
    both = (index >= 0) & solid
    gains = np.ones((len(parts.names), 3))
    sheet_parts, parts = parts, Parts(dict(zip(parts.names, parts.palette)))

    def placed(weights, points):
        """Weights with every part limited to its boxes; points are in body units, one per weight row."""
        if not where:
            return weights
        ends = np.array([[0, positions[:, 1].min(), 0], [0, positions[:, 1].max(), 0]])
        allow = np.stack([_allowed(where.get(n) or [{}], np.r_[points, ends])[:-2] for n in parts.names], 1)
        out = weights.reshape(-1, len(parts.names)) * allow + 1e-12
        return (out / out.sum(1, keepdims=True)).reshape(weights.shape)

    rows, columns = np.mgrid[:shape[1], :shape[0]]
    middle = (front.box[0] + front.box[2]) / 2.
    flat = np.stack([(columns.ravel() - middle) / front.scale, positions[:, 1].max() - (rows.ravel() - front.box[1]) / front.scale,
                     np.zeros(rows.size)], 1)
    # The surface point under every pixel of the front view; the drawing uses the same points.
    hit = np.where(both.ravel())[0]
    flat[hit, 2] = positions[faces[index.ravel()[hit]]].mean(1)[:, 2]

    def inner(weights):
        area = both & (weights > .9)
        for _ in range(3):
            area = area & np.roll(area, 1, 0) & np.roll(area, -1, 0) & np.roll(area, 1, 1) & np.roll(area, -1, 1)
        return area
    on_drawing = placed(sheet_parts.weights(sheet), flat)
    for i, name in enumerate(parts.names):
        area = inner(on_drawing[..., i])
        if area.sum() < 50:
            report("색 보정 건너뜀(정면에 보이는 넓이 부족): " + name)
            continue
        parts.palette[i] = np.median(seen[area], 0)
    classes = placed(parts.weights(seen), flat)
    for i, name in enumerate(parts.names):
        area = inner(classes[..., i])
        if area.sum() < 50:
            continue
        before, target = np.median(seen[area], 0), np.median(sheet[area], 0)
        gains[i] = np.clip(target / np.maximum(before, 1), .6, 2)
        facts["colours"][name] = {"model": before.round().tolist(), "sheet": target.round().tolist()}

    # Every texel's position, normal and part.
    uv_index, uv_weights, _ = glb.raster(uvs * SIZE, faces, SIZE, SIZE)
    ty, tx = np.where(uv_index >= 0)
    corner = faces[uv_index[ty, tx]]
    weight = uv_weights[ty, tx][..., None]
    normals = glb.smooth_normals(positions, faces)
    normal = (normals[corner] * weight).sum(1)
    normal /= np.linalg.norm(normal, axis=1)[:, None] + 1e-12
    part = placed(parts.weights(original[ty, tx]), (positions[corner] * weight).sum(1))
    texture[ty, tx] = np.clip(texture[ty, tx] * (part @ gains), 0, 255)
    hair, cloth = parts.of(part, "hair"), parts.of(part, *parts.cloth)
    colour = texture[ty, tx]

    def visible(view, points, buffer, origin, zoom):
        at = ((points - origin) * zoom).astype(int)
        ok = (at[:, 0] >= 0) & (at[:, 1] >= 0) & (at[:, 0] < buffer.shape[1]) & (at[:, 1] < buffer.shape[0])
        depth = (view.toward[corner] * weight[..., 0]).sum(1)
        out = np.zeros(len(points), bool)
        out[ok] = depth[ok] > buffer[at[ok, 1], at[ok, 0]] - .012
        return out

    # 2. Landmarks of the front view.
    centre = (front.box[0] + front.box[2]) // 2
    half = int(height * HEAD * .55)
    origin = np.array([centre - half, max(0, front.box[1] - 8)])
    size = (2 * half, int(height * HEAD) + 8)
    head, _, front_buffer = _render(front.points, front.toward, faces, uvs, texture, origin, size, ZOOM)
    on_sheet, on_model = _landmarks(comfy_root, sheet, head, origin, size)
    facts["landmark_shift_px"] = float(np.linalg.norm(on_sheet - on_model, axis=1).mean())
    lift = lambda row: float(positions[:, 1].max() - (row - front.box[1]) / front.scale)
    inside = np.concatenate([np.array(box) for box in _features(on_model)])
    facts["face"] = {"half_width": float(np.ptp(inside[:, 0]) / 2 / front.scale), "chin": lift(on_model[CHIN, 1]),
                     "mouth": lift(_features(on_model)[2][1][1]), "brow": lift(on_model[list(BROWS), 1].min())}
    low, high = on_model.min(0), on_model.max(0)
    middle, radius = (low + high) / 2, (high - low) / 2
    angle = np.linspace(0, 2 * np.pi, 16, endpoint=False)
    ring = middle + np.stack([np.cos(angle), np.sin(angle)], -1) * radius * 1.7
    warp = thin_plate(np.r_[on_model, ring], np.r_[on_sheet, ring], 30)
    at_front = (front.points[corner] * weight).sum(1)

    # 3. Sides first, so the front is laid over them.
    skin_tone = sheet_parts.palette[sheet_parts.names.index("skin")]
    mouth_row = _features(on_model)[2][1][1] + radius[1] * .06
    brow_row, chin_row = on_sheet[list(BROWS), 1].min(), on_sheet[CHIN, 1]
    model_brow, model_chin = on_model[list(BROWS), 1].min(), on_model[CHIN, 1]
    for name in ("faces_right", "faces_left"):
        view, side = views[name], 1 if name == "faces_right" else -1
        x0, x1 = view.box[0] - 6, view.box[2] + 6
        top = view.box[1] - 4
        view_origin, view_size = np.array([x0, top]), (x1 - x0, int(height * (HEAD + .06)))
        _, side_index, side_buffer = _render(view.points, view.toward, faces, uvs, texture, view_origin, view_size, 3)
        rows = np.arange(view_size[1])
        line_model = outline(side_index[1::3, 1::3] >= 0, rows, side)
        line_sheet = outline(solid[top:top + view_size[1], x0:x1], rows, side)
        # Figures of one sheet stand on slightly different lines; box tops are the common reference.
        marks_model = profile_marks(line_model, side, int(model_brow - front.box[1] + 4), int(model_chin - front.box[1] + 4))
        marks_sheet = profile_marks(line_sheet, side, int(brow_row - front.box[1] + 4), int(chin_row - front.box[1] + 4))
        facts["profile"][name] = {"model": marks_model, "sheet": marks_sheet}
        if any(b <= a for m in (marks_model, marks_sheet) for a, b in zip(m, m[1:])):
            report("옆얼굴 건너뜀(윤곽에서 코와 턱을 찾지 못함): " + name)
            continue
        points = (view.points[corner] * weight).sum(1)
        local = points - view_origin
        row_model = np.r_[0, marks_model, view_size[1] - 1]
        row_sheet = np.r_[0, marks_sheet, view_size[1] - 1]
        y = np.interp(local[:, 1], row_model, row_sheet)
        shifts = np.array([line_sheet[s] - line_model[m] for m, s in zip(marks_model, marks_sheet)])
        # The outline shift fades towards the ear, where the figure boxes already agree.
        front_line = np.interp(local[:, 1], marks_model, line_model[marks_model])
        fade = 1 - ramp(np.abs(front_line - local[:, 0]), 0, height * .085)
        x = local[:, 0] + np.interp(local[:, 1], marks_model, shifts) * fade
        target = np.stack([x, y], -1) + view_origin
        sample = bilinear(sheet, target)
        kind = sheet_parts.weights(sample)
        off = ramp(np.abs(sample - background).max(-1), 25, 45)
        # Near its own outline a drawing holds rim shade, half an eye and half a mouth: leave that strip to the front view.
        inner = ramp(np.abs(front_line - local[:, 0]), height * .01, height * .03)
        weight_side = (inner * ramp(normal[:, view.axis] * view.facing, .05, .3) * visible(view, points, side_buffer, view_origin, 3) *
                       ramp(local[:, 1], marks_model[0] - 14, marks_model[0] - 4) *
                       (1 - ramp(local[:, 1], marks_model[3] + height * .012, marks_model[3] + height * .03)) *
                       (1 - hair) * (1 - cloth) * (1 - parts.of(kind, "hair")) * (1 - parts.of(kind, *(n for n in parts.cloth if n not in ("trousers", "boots")))) * off *
                       _unshaded(sample, skin_tone, local[:, 1] > mouth_row - front.box[1] + 4))
        colour = colour * (1 - weight_side[:, None]) + sample * weight_side[:, None]

    # 4. Front of the face.
    # Landmarks stop just above the brows, so the oval reaches further up; hair is excluded separately.
    up = np.where(at_front[:, 1] < middle[1], 1.35, 1.0)
    r = (np.abs((at_front[:, 0] - middle[0]) / (radius[0] * 1.05)) ** 3 +
         np.abs((at_front[:, 1] - middle[1]) / (radius[1] * up)) ** 3) ** (1 / 3.)
    brows = on_model[list(BROWS)]
    pad = radius * np.array([.1, .16])
    in_brow = ((at_front > brows.min(0) - pad * [1, 2.2]) & (at_front < brows.max(0) + pad)).all(1)
    weight_front = (np.clip((1.02 - r) / .2, 0, 1) * np.where(in_brow, 1, 1 - hair) * ramp(normal[:, 2], .35, .75) *
                    visible(front, at_front, front_buffer, origin, ZOOM))
    # Eyes and mouth have no usable side drawing: the front view keeps them even where the surface turns away.
    for low, high in _features(on_model):
        gap = np.maximum(np.maximum(low - at_front, at_front - high), 0) / (radius * .12)
        near = 1 - np.clip(np.linalg.norm(gap, axis=1), 0, 1)
        # The white of the eye has the colour of white hair; nothing inside these boxes is hair.
        hair = np.where((gap == 0).all(1), 0, hair)
        weight_front = np.maximum(weight_front, near * (1 - hair) * ramp(normal[:, 2], .1, .3) *
                                  visible(front, at_front, front_buffer, origin, ZOOM))
    use = weight_front > 0
    sample = bilinear(sheet, warp(at_front[use]))
    strength = (weight_front[use] * _unshaded(sample, skin_tone, at_front[use, 1] > mouth_row))[:, None]
    colour[use] = colour[use] * (1 - strength) + sample * strength
    texture[ty, tx] = colour
    return glb.pad_seams(texture, uv_index >= 0), facts


def _unshaded(sample, skin, below):
    """0 where the drawing is much darker than skin below the mouth: shade cast by a scarf or collar, not the face."""
    return np.where(below, ramp(sample.mean(-1) / max(skin.mean(), 1), .45, .65), 1)


def _features(points):
    """Boxes of both eyes and the mouth on the front view."""
    eyes = ((33, 133, 159, 145), (263, 362, 386, 374), (61, 291, 0, 17))
    return [(points[list(ids)].min(0), points[list(ids)].max(0)) for ids in eyes]


def compare(before, after, sheet_image, out_path):
    """Sheet front/side beside the model at 0, 45 and 90 degrees, before and after, for a person to judge."""
    boxes = imaging.figures(imaging.cut_out(sheet_image))
    cell = 460
    page = Image.new("RGB", (cell * 5, cell * 2), "white")
    model, painted = before
    positions, uvs, faces = model.positions, model.uvs, model.faces
    span = np.ptp(positions[:, 1]) * .2
    for row, texture in enumerate((painted, after)):
        for column, yaw in ((1, 0), (2, 45), (3, 90)):
            a = np.radians(yaw)
            turned = positions @ np.array([[np.cos(a), 0, np.sin(a)], [0, 1, 0], [-np.sin(a), 0, np.cos(a)]]).T
            head = turned[turned[:, 1] > turned[:, 1].max() - span * .7]
            centre = (head[:, 0].min() + head[:, 0].max()) / 2
            points = np.stack([(turned[:, 0] - centre) / span * cell + cell / 2,
                               (turned[:, 1].max() - turned[:, 1]) / span * cell + 10], -1)
            image, _, _ = _render(points, turned[:, 2], faces, uvs, texture, np.zeros(2), (cell, cell), 1, (232, 236, 239))
            page.paste(Image.fromarray(image.astype("uint8")), (column * cell, row * cell))
        for column, box in ((0, boxes[0]), (4, boxes[1])):
            tall = int((box[3] - box[1]) * .2)
            alpha = np.array(imaging.cut_out(sheet_image).getchannel("A"))[box[1]:box[1] + int(tall * .7), box[0]:box[2]]
            columns = np.flatnonzero(alpha.any(0)) + box[0]
            middle = int(columns.min() + columns.max()) // 2
            crop = sheet_image.convert("RGB").crop((middle - tall // 2, box[1] - 4, middle + tall // 2, box[1] - 4 + tall))
            page.paste(crop.resize((cell, cell), Image.BICUBIC), (column * cell, row * cell))
    page.save(out_path)
