"""Toon surface: one soft colour per part, clean part borders, smooth normals, and only the colour map kept.

The outline and the two light steps belong to the engine shader (engines/unity/CharacterToon.shader); a GLB cannot carry them.
"""

import numpy as np

import glb
from face_paint import SIZE, Parts, bilinear, ramp

VOXEL = .0025


def _allowed(boxes, positions):
    """True where a part may appear. Boxes are fractions of the body height: y from the feet, x from the middle."""
    low, height = positions[:, 1].min(), np.ptp(positions[:, 1])
    y, x, z = (positions[:, 1] - low) / height, np.abs(positions[:, 0]) / height, positions[:, 2] / height
    out = np.zeros(len(positions), bool)
    for box in boxes:
        out |= ((y >= box.get("y", (0, 1))[0]) & (y <= box.get("y", (0, 1))[1]) & (x >= box.get("x", (0, 9))[0]) &
                (x <= box.get("x", (0, 9))[1]) & (z >= box.get("z", (-9, 9))[0]) & (z <= box.get("z", (-9, 9))[1]))
    return out


def face_parts(model, parts, centre=None):
    """Index of the definition's part for every face, by the colour and the place of its middle."""
    points, faces = model.positions, model.faces
    names = Parts({n: p["colour"] for n, p in parts.items()})
    centre = points[faces].mean(1) if centre is None else centre
    ends = np.array([[0, points[:, 1].min(), 0], [0, points[:, 1].max(), 0]])
    allow = np.stack([_allowed(parts[n].get("where", [{}]), np.r_[centre, ends])[:-2] for n in names.names], 1)
    colour = bilinear(model.texture(SIZE), model.uvs[faces].mean(1) * SIZE)
    return (names.weights(colour) * allow + 1e-9 * allow).argmax(1)


def clean(model, parts, face, detail_kept=0.):
    """detail_kept: 0 paints every garment in one flat colour, 1 keeps the painted buttons, trims and embroidery.
    parts: {name: {"colour": sheet colour, "where": [boxes]}}; face: measurements from face_paint.repaint."""
    from scipy.ndimage import gaussian_filter, map_coordinates

    positions, uvs, faces = model.positions, model.uvs, model.faces
    texture = model.texture(SIZE)
    kinds = Parts({n: p["colour"] for n, p in parts.items()})
    index, weights, _ = glb.raster(uvs * SIZE, faces, SIZE, SIZE)
    ty, tx = np.where(index >= 0)
    spot = (positions[faces[index[ty, tx]]] * weights[ty, tx][..., None]).sum(1)
    colour = texture[ty, tx]
    height = np.ptp(positions[:, 1])
    across, y = np.abs(spot[:, 0]), spot[:, 1]
    part = kinds.weights(colour)
    # Fractions are of the whole body, so measure texels against the body's own extent.
    ends = np.array([[0, positions[:, 1].min(), 0], [0, positions[:, 1].max(), 0]])
    allow = np.stack([_allowed(parts[n].get("where", [{}]), np.r_[spot, ends])[:-2] for n in kinds.names], 1)
    part = part * allow + 1e-9 * allow + 1e-15
    part /= part.sum(1, keepdims=True)

    # Smoothing works in space, not on the texture, so it crosses UV seams.
    low = positions.min(0) - .02
    shape = np.ceil((positions.max(0) + .02 - low) / VOXEL).astype(int)
    grid = (spot - low) / VOXEL
    cell = np.ravel_multi_index(np.round(grid).astype(int).T, shape)

    def smooth(values, spread, weight=None):
        weight = np.ones(len(spot)) if weight is None else weight
        total = gaussian_filter(np.bincount(cell, weight, int(np.prod(shape))).reshape(shape), spread) + 1e-9
        return np.stack([map_coordinates(gaussian_filter(np.bincount(cell, weight * values[:, c], int(np.prod(shape))).reshape(shape),
                                                         spread) / total, grid.T, order=1) for c in range(values.shape[1])], 1)

    borders = smooth(part, 1.5) ** 6
    borders /= borders.sum(1, keepdims=True)
    light = (colour.mean(1) / np.maximum((part @ kinds.palette).mean(1), 1)).clip(.4, 1.5)
    shade = 1 + (smooth(light[:, None], 4)[:, 0].clip(.75, 1.15) - 1) * .45
    flat = (borders @ kinds.palette) * shade[:, None]
    flat = flat * (1 - detail_kept) + smooth(colour, .6) * detail_kept if detail_kept else flat

    # The painted face and the hair strands stay; the cheeks' far side, jaw and neck become one soft skin colour.
    cloth = ramp(smooth(kinds.of(part, *kinds.cloth)[:, None], 2.5)[:, 0], .35, .6)
    hair = kinds.of(borders, "hair")
    detail = colour * (1 - .5 * hair[:, None]) + smooth(colour, .8) * .5 * hair[:, None]
    grey = (colour.min(1) > 185) & (colour.max(1) - colour.min(1) < 45)
    skin = smooth(colour, 4, kinds.of(part, "skin") * ~grey * (y > face["chin"] - .06 * height) + 1e-6)
    side = (np.maximum(ramp(across, face["half_width"] * 1.05, face["half_width"] * 1.4),
                       1 - ramp(y, face["mouth"] - .02 * height, face["mouth"] - .01 * height)) *
            ramp(y, face["chin"] - .05 * height, face["chin"] - .04 * height) *
            (1 - np.maximum(hair, kinds.of(part, "hair"))) * (1 - cloth))
    detail = detail * (1 - side[:, None]) + skin * side[:, None]
    head = ramp(y, face["chin"] - .062 * height, face["chin"] - .042 * height) * ((across < .13 * height) | (y > face["chin"]))
    head = head * (1 - cloth * (y < face["chin"] - .01 * height))
    texture[ty, tx] = flat * (1 - head[:, None]) + detail * head[:, None]
    texture = glb.pad_seams(texture, index >= 0)

    material = model.json["materials"][model.primitive.get("material", 0)]
    image = dict(model._colour_image())
    old = model.json["textures"][material["pbrMetallicRoughness"]["baseColorTexture"]["index"]]
    keep = {"source": 0}
    if "sampler" in old:
        keep["sampler"] = old["sampler"]
    unused = {i["bufferView"] for i in model.json["images"]} - {image["bufferView"]}
    for i in unused:
        model.views[i] = b"\0\0\0\0"
    model.json["images"], model.json["textures"] = [image], [keep]
    model.json["materials"] = [{"name": "toon", "pbrMetallicRoughness": {
        "baseColorTexture": {"index": 0}, "metallicFactor": 0, "roughnessFactor": .95}}]
    model.primitive["material"] = 0
    model.primitive["attributes"]["NORMAL"] = model.add_accessor(glb.smooth_normals(positions, faces), "VEC3")
    model.primitive["attributes"].pop("TANGENT", None)
    return texture
