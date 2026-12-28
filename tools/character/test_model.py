"""Regressions of problems that once reached the game. python -m unittest discover -s tools/character"""

import copy
import io
import json
import os
import struct
import tempfile
import unittest

import numpy as np
from PIL import Image

import character
import face_paint
import game_profile
import glb
import imaging
import model
import motion
import neck
import rig
import swap
import toon

HERE = os.path.dirname(os.path.abspath(__file__))


def write_box(path, texture=64):
    """A 0.4 x 1 x 0.2 box centred on the origin, like the generator delivers: not standing on the ground."""
    corners = np.array([[x, y, z] for x in (-.2, .2) for y in (-.5, .5) for z in (-.1, .1)], "<f4")
    faces = np.array([[0, 1, 3], [0, 3, 2], [4, 6, 7], [4, 7, 5], [0, 4, 5], [0, 5, 1], [2, 3, 7], [2, 7, 6],
                      [0, 2, 6], [0, 6, 4], [1, 5, 7], [1, 7, 3]], "<u4")
    uvs = np.random.RandomState(1).rand(8, 2).astype("<f4")
    picture = io.BytesIO()
    Image.new("RGB", (texture, texture), (200, 120, 60)).save(picture, "PNG")
    chunks = [corners.tobytes(), uvs.tobytes(), faces.tobytes(), picture.getvalue()]
    data, views = b"", []
    for chunk in chunks:
        data += b"\0" * (-len(data) % 4)
        views.append({"buffer": 0, "byteOffset": len(data), "byteLength": len(chunk)})
        data += chunk
    data += b"\0" * (-len(data) % 4)
    info = {"asset": {"version": "2.0"}, "scene": 0, "scenes": [{"nodes": [0]}], "nodes": [{"mesh": 0}],
            "buffers": [{"byteLength": len(data)}], "bufferViews": views,
            "accessors": [{"bufferView": 0, "componentType": 5126, "count": 8, "type": "VEC3"},
                          {"bufferView": 1, "componentType": 5126, "count": 8, "type": "VEC2"},
                          {"bufferView": 2, "componentType": 5125, "count": 36, "type": "SCALAR"}],
            "images": [{"bufferView": 3, "mimeType": "image/png"}], "textures": [{"source": 0}],
            "materials": [{"pbrMetallicRoughness": {"baseColorTexture": {"index": 0}}}],
            "meshes": [{"primitives": [{"attributes": {"POSITION": 0, "TEXCOORD_0": 1}, "indices": 2, "material": 0}]}]}
    text = json.dumps(info).encode()
    text += b" " * (-len(text) % 4)
    with open(path, "wb") as handle:
        handle.write(b"glTF" + struct.pack("<II", 2, 28 + len(text) + len(data)) + struct.pack("<I", len(text)) + b"JSON" +
                     text + struct.pack("<I", len(data)) + b"BIN\0" + data)


class ModelCheckTest(unittest.TestCase):
    def setUp(self):
        self.folder = tempfile.TemporaryDirectory()
        self.addCleanup(self.folder.cleanup)
        self.path = os.path.join(self.folder.name, "box.glb")
        self.profile = game_profile.load(os.path.join(HERE, "profiles", "derby.json"))
        self.profile["model"]["skeleton"] = "none"

    def test_model_centred_on_the_origin_is_caught_and_fixed(self):
        write_box(self.path)
        self.assertTrue(any("원점" in p for p in model.check(self.path, self.profile)))
        box = glb.Glb(self.path)
        model.ground(box, 1.7)
        box.save(self.path)
        self.assertEqual(model.check(self.path, self.profile), [])
        scale, lift = model.root_transform(glb.Glb(self.path))
        self.assertAlmostEqual(-.5 * scale + lift, 0)
        self.assertAlmostEqual(scale, 1.7)

    def test_wrong_height_and_oversized_texture_are_caught(self):
        write_box(self.path, 2048)
        box = glb.Glb(self.path)
        model.ground(box, 1.2)
        box.save(self.path)
        text = " ".join(model.check(self.path, self.profile))
        self.assertIn("키가 1.20m", text)
        self.assertIn("텍스처가 2048px", text)

    def test_missing_skeleton_is_caught(self):
        write_box(self.path)
        self.profile["model"]["skeleton"] = "humanoid"
        self.assertTrue(any("뼈대가 없습니다" in p for p in model.check(self.path, self.profile)))

    def test_sliding_floating_and_jumping_clips_are_caught(self):
        good = {"speed": 1.9, "slide": .05, "sole_low": 0.0, "loop_gap_deg": 0.0}
        self.assertEqual(model.check_clips({"Walk": good}, 1.7), [])
        bad = {"speed": 1.9, "slide": .5, "sole_low": .08, "loop_gap_deg": 40.0}
        self.assertEqual(len(model.check_clips({"Walk": bad}, 1.7)), 3)

    def test_saved_file_reads_back_the_same(self):
        write_box(self.path)
        box = glb.Glb(self.path)
        before = box.positions
        box.set_texture(np.full((32, 32, 3), 90.0))
        box.save(self.path)
        again = glb.Glb(self.path)
        np.testing.assert_array_equal(again.positions, before)
        self.assertLess(abs(again.texture() - 90).max(), 3)


class FacePaintTest(unittest.TestCase):
    def test_profile_marks_find_nose_and_chin_on_both_sides(self):
        # Rows: brow 10, bridge 14, nose tip 24, under the nose 30, chin edge 44.
        line = np.interp(np.arange(60), [0, 10, 14, 24, 30, 44, 46, 59], [40, 50, 46, 64, 50, 52, 30, 30])
        for side in (1, -1):
            bridge, nose, under, chin = face_paint.profile_marks(line * side, side, 10, 44)
            self.assertLessEqual(abs(nose - 24), 1)
            self.assertLessEqual(abs(chin - 44), 2)
            self.assertTrue(10 <= bridge < nose < under < chin)

    def test_side_views_look_from_the_correct_side(self):
        # x > 0 is the figure's left: the drawing facing left shows it, the one facing right shows x < 0.
        spots = np.array([[1, 0, 0], [-1, 0, 0], [0, 1, 1.0]])
        left, right = (face_paint.View(n, spots, [0, 0, 10, 10]) for n in ("faces_left", "faces_right"))
        self.assertGreater(left.toward[0], left.toward[1])
        self.assertGreater(right.toward[1], right.toward[0])
        self.assertGreater(right.points[2, 0], right.points[0, 0])
        self.assertLess(left.points[2, 0], left.points[0, 0])

    def test_parts_separate_close_colours(self):
        parts = face_paint.Parts({"jacket": [57, 140, 137], "hair": [202, 133, 62], "skin": [230, 156, 130]})
        found = parts.weights(np.array([[50, 120, 118], [180, 120, 55], [240, 165, 140]], float)).argmax(1)
        self.assertEqual(found.tolist(), [0, 1, 2])


class BackdropTest(unittest.TestCase):
    def test_dark_backdrop_keeps_shadows(self):
        picture = Image.new("RGB", (60, 60), (30, 29, 30))
        picture.paste((230, 225, 225), (20, 10, 40, 30))
        picture.paste((48, 34, 32), (20, 30, 40, 50))
        alpha = np.array(imaging.cut_out(picture))[..., 3]
        self.assertEqual((alpha > 0).sum(), 20 * 40)

    def test_middle_backdrop_keeps_white_and_black(self):
        picture = Image.new("RGB", (60, 60), (128, 128, 128))
        picture.paste((225, 224, 226), (20, 10, 40, 30))
        picture.paste((24, 22, 23), (20, 30, 40, 50))
        alpha = np.array(imaging.cut_out(picture))[..., 3]
        self.assertEqual((alpha > 0).sum(), 20 * 40)

    def test_white_hair_needs_the_dark_backdrop(self):
        definition = character.load(os.path.join(HERE, "examples", "frost-mid.json"))
        self.assertEqual(character.check(definition), [])
        definition["backdrop"] = "light"
        self.assertEqual(len(character.check(definition)), 1)


class MotionTest(unittest.TestCase):
    def test_rotation_round_trip(self):
        for axis, angle in (("x", 170), ("y", -95), ("z", 35)):
            turn = rig.rotation(axis, angle)
            np.testing.assert_allclose(rig.quat_matrix(rig.quaternion(turn)), turn, atol=1e-9)

    def test_other_files_are_refused(self):
        with tempfile.NamedTemporaryFile(delete=False) as handle:
            handle.write(b"; FBX 7.4.0 project file")
        self.addCleanup(os.remove, handle.name)
        with self.assertRaises(ValueError):
            motion.parse_fbx(handle.name)


class SwapTest(unittest.TestCase):
    def test_packed_charts_do_not_overlap(self):
        sizes = np.random.RandomState(2).uniform(.1, 2, (60, 2))
        scale, at = swap.pack(sizes, 1000, 5)
        ends = at + sizes * scale
        self.assertLessEqual(ends.max(), 1000)
        for i in range(60):
            apart = (at[i] >= ends + 4.9).any(1) | (at >= ends[i] + 4.9).any(1)
            self.assertEqual(apart.sum(), 59)

    def test_thinning_keeps_the_border_and_reaches_the_limit(self):
        n = 12
        grid = np.array([[x, y, 0.] for y in range(n) for x in range(n)])
        faces = np.array([f for y in range(n - 1) for x in range(n - 1) for a in [y * n + x]
                          for f in ([a, a + 1, a + n], [a + 1, a + n + 1, a + n])])
        less = swap.thin(grid, faces, 200)
        self.assertLessEqual(len(less), 200)
        area = np.cross(grid[less[:, 1]] - grid[less[:, 0]], grid[less[:, 2]] - grid[less[:, 0]])[:, 2]
        self.assertTrue((area > 0).all())
        self.assertAlmostEqual(area.sum() / 2, (n - 1) ** 2)

    def test_only_the_connected_piece_counts_as_scarf(self):
        points = np.array([[0, 0, 0], [1, 0, 0], [0, 1, 0], [1, 1, 0], [9, 0, 0], [9, 1, 0], [8, 0, 0]], float)
        faces = np.array([[0, 1, 2], [1, 3, 2], [4, 5, 6]])
        self.assertEqual(swap.largest(points, faces, np.ones(3, bool)).tolist(), [True, True, False])


def tube(radius, low, high, count, rings=9):
    """An open cylinder around y, outward facing."""
    angle = np.linspace(0, 2 * np.pi, count, endpoint=False)
    points = np.array([[radius * np.cos(a), y, radius * np.sin(a)] for y in np.linspace(low, high, rings) for a in angle])
    faces = [f for r in range(rings - 1) for i in range(count) for j in [(i + 1) % count] for f in
             ([r * count + i, (r + 1) * count + i, r * count + j], [r * count + j, (r + 1) * count + i, (r + 1) * count + j])]
    return neck.Surface(points, np.zeros((len(points), 2)), np.tile([1., 0], (len(points), 1)), np.array(faces))


class NeckTest(unittest.TestCase):
    def test_different_necks_become_one_closed_surface(self):
        body, head = tube(.05, 0, .5, 14), tube(.04, .3, 1, 17)
        low, top = neck.join(body, head, -.3, .41, np.array([0, .41, 0]), 1., np.array([0., 1]))
        points = np.r_[low.points, top.points]
        faces = neck.weld(points)[np.r_[low.faces, top.faces + len(low.points)]]
        faces = faces[(faces[:, 0] != faces[:, 1]) & (faces[:, 1] != faces[:, 2]) & (faces[:, 2] != faces[:, 0])]
        directed = np.concatenate([faces[:, [0, 1]], faces[:, [1, 2]], faces[:, [2, 0]]])
        have = set(map(tuple, directed))
        heights = np.zeros(neck.weld(points).max() + 1)
        heights[neck.weld(points)] = points[:, 1]
        open_edges = [e for e in have if e[::-1] not in have]
        self.assertEqual(len(have), len(directed))
        self.assertFalse([e for e in open_edges if .01 < heights[e[0]] < .99])
        self.assertAlmostEqual(np.hypot(*top.points[top.points[:, 1].argmax()][[0, 2]]), .04)

    def test_covered_neck_is_refused(self):
        body = tube(.05, 0, 1, 14)
        side = body.points, body.faces, np.zeros(len(body.faces), bool), .5
        with self.assertRaises(ValueError):
            neck.choose(side, side, 1.)


class PartsTest(unittest.TestCase):
    def setUp(self):
        self.base = character.load(os.path.join(HERE, "examples", "stretch-mid.json"))

    def test_example_passes(self):
        self.assertEqual(character.check(self.base), [])

    def test_bad_parts_are_reported(self):
        broken = copy.deepcopy(self.base)
        broken["parts"]["jacket"]["colour"] = [300, 0, 0]
        broken["parts"]["boots"]["where"] = [{"y": [0.5, 0.1]}]
        del broken["parts"]["hair"]
        self.assertEqual(len(character.check(broken)), 3)

    def test_boxes_are_fractions_of_the_height(self):
        body = np.array([[0, -.5, 0], [0, .5, 0], [.3, 0, 0]])
        self.assertEqual(toon._allowed([{"y": [0.9, 1]}, {"x": [0.25, 9]}], body).tolist(), [False, True, True])


if __name__ == "__main__":
    unittest.main()
