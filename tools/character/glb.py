"""Minimal GLB reading/writing and an orthographic rasteriser (numpy + Pillow), shared by the model steps."""

import io
import json
import struct

import numpy as np
from PIL import Image

TYPES = {5126: "<f4", 5125: "<u4", 5123: "<u2", 5121: "u1"}
WIDTHS = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}


class Glb:
    """One mesh, one primitive, one material: what the generation steps produce."""

    def __init__(self, path):
        with open(path, "rb") as handle:
            data = handle.read()
        if data[:4] != b"glTF":
            raise ValueError("GLB 파일이 아닙니다: %s" % path)
        length = struct.unpack("<I", data[12:16])[0]
        self.json = json.loads(data[20:20 + length])
        blob = data[28 + length:]
        self.views = [blob[v.get("byteOffset", 0):v.get("byteOffset", 0) + v["byteLength"]] for v in self.json["bufferViews"]]
        if len(self.json["meshes"]) != 1 or len(self.json["meshes"][0]["primitives"]) != 1:
            raise ValueError("메시와 재질이 하나인 모델만 다룹니다: %s" % path)
        self.primitive = self.json["meshes"][0]["primitives"][0]

    def accessor(self, index):
        entry = self.json["accessors"][index]
        kind, width = TYPES[entry["componentType"]], WIDTHS[entry["type"]]
        stride = self.json["bufferViews"][entry["bufferView"]].get("byteStride")
        if stride not in (None, width * np.dtype(kind).itemsize):
            raise ValueError("끼워 넣은(interleaved) 정점 데이터는 다루지 않습니다.")
        return np.frombuffer(self.views[entry["bufferView"]], kind, entry["count"] * width,
                             entry.get("byteOffset", 0)).reshape(-1, width)

    def attribute(self, name):
        return self.accessor(self.primitive["attributes"][name])

    @property
    def positions(self):
        return self.attribute("POSITION").astype(float)

    @property
    def uvs(self):
        return self.attribute("TEXCOORD_0").astype(float)

    @property
    def faces(self):
        return self.accessor(self.primitive["indices"]).reshape(-1, 3).astype(int)

    def _colour_image(self):
        material = self.json["materials"][self.primitive.get("material", 0)]
        texture = material["pbrMetallicRoughness"]["baseColorTexture"]["index"]
        return self.json["images"][self.json["textures"][texture]["source"]]

    def texture(self, size=None):
        """Base colour as a float array (size x size when given)."""
        image = Image.open(io.BytesIO(self.views[self._colour_image()["bufferView"]])).convert("RGB")
        if size and image.size != (size, size):
            image = image.resize((size, size), Image.BICUBIC)
        return np.array(image).astype(float)

    def set_texture(self, pixels, quality=92):
        out = io.BytesIO()
        Image.fromarray(np.clip(pixels, 0, 255).astype("uint8")).save(out, "JPEG", quality=quality, subsampling=0)
        entry = self._colour_image()
        entry["mimeType"] = "image/jpeg"
        self.views[entry["bufferView"]] = out.getvalue()

    def set_mesh(self, positions, uvs, faces, joints, weights):
        """Replaces the whole surface; skeleton, clips and material stay."""
        old = set(self.primitive["attributes"].values()) | {self.primitive["indices"]}
        for index in old:
            entry = self.json["accessors"][index]
            shared = any(a["bufferView"] == entry["bufferView"] for i, a in enumerate(self.json["accessors"]) if i not in old)
            if not shared:
                self.views[entry["bufferView"]] = b"\0" * 64
                entry.update(count=1, byteOffset=0)
        corners = np.ascontiguousarray(faces, "<u4").ravel()
        self.primitive["indices"] = self.add_accessor(corners, "SCALAR", "<u4")
        at = self.add_accessor(positions, "VEC3")
        self.json["accessors"][at].update(min=np.min(positions, 0).tolist(), max=np.max(positions, 0).tolist())
        self.primitive["attributes"] = {
            "POSITION": at, "NORMAL": self.add_accessor(smooth_normals(positions, faces), "VEC3"),
            "TEXCOORD_0": self.add_accessor(uvs, "VEC2"), "JOINTS_0": self.add_accessor(joints, "VEC4", "<u2"),
            "WEIGHTS_0": self.add_accessor(weights, "VEC4")}

    def move_vertices(self, positions):
        """New positions for the same vertices; normals follow."""
        at = self.add_accessor(positions, "VEC3")
        self.json["accessors"][at].update(min=np.min(positions, 0).tolist(), max=np.max(positions, 0).tolist())
        self.primitive["attributes"]["POSITION"] = at
        self.primitive["attributes"]["NORMAL"] = self.add_accessor(smooth_normals(positions, self.faces), "VEC3")

    def add_accessor(self, values, kind, store="<f4"):
        values = np.ascontiguousarray(values, store)
        self.views.append(values.tobytes())
        self.json["bufferViews"].append({"buffer": 0})
        entry = {"bufferView": len(self.views) - 1, "componentType": {"<f4": 5126, "<u4": 5125, "<u2": 5123}[store],
                 "count": len(values), "type": kind}
        if kind == "SCALAR":
            entry.update(min=[values.min().item()], max=[values.max().item()])
        self.json["accessors"].append(entry)
        return len(self.json["accessors"]) - 1

    def save(self, path):
        data = b""
        for view, chunk in zip(self.json["bufferViews"], self.views):
            data += b"\0" * (-len(data) % 4)
            view.update(byteOffset=len(data), byteLength=len(chunk))
            data += chunk
        data += b"\0" * (-len(data) % 4)
        self.json["buffers"] = [{"byteLength": len(data)}]
        text = json.dumps(self.json).encode()
        text += b" " * (-len(text) % 4)
        with open(path, "wb") as handle:
            handle.write(b"glTF" + struct.pack("<II", 2, 28 + len(text) + len(data)) + struct.pack("<I", len(text)) +
                         b"JSON" + text + struct.pack("<I", len(data)) + b"BIN\0" + data)


def raster(points, faces, width, height, depth=None):
    """Per pixel: face index (-1 empty), barycentric weights, depth. The largest depth wins."""
    index = np.full((height, width), -1)
    weights = np.zeros((height, width, 3))
    buffer = np.full((height, width), -1e9)
    for k, face in enumerate(faces):
        a, b, c = points[face]
        area = (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
        if abs(area) < 1e-9:
            continue
        x0, y0 = np.maximum(np.floor(np.minimum(np.minimum(a, b), c)).astype(int), 0)
        x1, y1 = np.ceil(np.maximum(np.maximum(a, b), c)).astype(int) + 1
        x1, y1 = min(x1, width), min(y1, height)
        if x1 <= x0 or y1 <= y0:
            continue
        gx, gy = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5)
        w1 = ((gx - a[0]) * (c[1] - a[1]) - (gy - a[1]) * (c[0] - a[0])) / area
        w2 = ((b[0] - a[0]) * (gy - a[1]) - (b[1] - a[1]) * (gx - a[0])) / area
        w0 = 1 - w1 - w2
        z = w0 * depth[face[0]] + w1 * depth[face[1]] + w2 * depth[face[2]] if depth is not None else np.zeros_like(gx)
        box = np.s_[y0:y1, x0:x1]
        inside = (w0 >= -1e-6) & (w1 >= -1e-6) & (w2 >= -1e-6) & (z > buffer[box])
        buffer[box][inside] = z[inside]
        index[box][inside] = k
        weights[box][inside] = np.stack([w0, w1, w2], -1)[inside]
    return index, weights, buffer


def smooth_normals(positions, faces):
    """One normal per welded point, so split vertices do not crack an outline hull."""
    _, weld = np.unique(np.round(positions, 5), axis=0, return_inverse=True)
    weld = weld.ravel()
    flat = np.cross(positions[faces[:, 1]] - positions[faces[:, 0]], positions[faces[:, 2]] - positions[faces[:, 0]])
    total = np.zeros((weld.max() + 1, 3))
    for corner in range(3):
        np.add.at(total, weld[faces[:, corner]], flat)
    normals = total[weld]
    return normals / (np.linalg.norm(normals, axis=1)[:, None] + 1e-12)


def pad_seams(texture, filled, steps=8):
    """Grows painted texels over the empty gaps between UV islands."""
    filled = filled.copy()
    for _ in range(steps):
        for shift in ((0, 1), (0, -1), (1, 0), (-1, 0)):
            grow = np.roll(filled, shift, (0, 1)) & ~filled
            texture[grow] = np.roll(texture, shift, (0, 1))[grow]
            filled |= grow
    return texture
