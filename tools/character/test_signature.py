"""Checks of exaggerated shapes and signature moves. python -m unittest discover -s tools/character"""

import copy
import os
import tempfile
import types
import unittest
from unittest import mock

import numpy as np

import character
import exaggerate
import glb
import motion
import rig
import signature
from test_model import write_box

HERE = os.path.dirname(os.path.abspath(__file__))


def boxed(folder):
    """The box of test_model with every required bone in one chain; the upper half follows the last bone."""
    path = os.path.join(folder, "box.glb")
    write_box(path)
    box = glb.Glb(path)
    names = list(rig.REQUIRED)
    first = len(box.json["nodes"])
    for i, name in enumerate(names):
        box.json["nodes"].append({"name": name, "translation": [0, -.4 if i == 0 else .02, 0],
                                  "children": [first + i + 1] if i + 1 < len(names) else []})
    inverse = np.repeat(np.eye(4)[None], len(names), 0)
    inverse[:, 1, 3] = .4 - .02 * np.arange(len(names))
    box.json["skins"] = [{"joints": list(range(first, first + len(names))),
                          "inverseBindMatrices": box.add_accessor(inverse.transpose(0, 2, 1).reshape(-1, 16), "MAT4")}]
    box.json["scenes"][0]["nodes"].append(first)
    joints, weights = np.zeros((8, 4)), np.zeros((8, 4))
    joints[box.positions[:, 1] > 0, 0] = len(names) - 1
    weights[:, 0] = 1
    box.primitive["attributes"]["JOINTS_0"] = box.add_accessor(joints, "VEC4", "<u2")
    box.primitive["attributes"]["WEIGHTS_0"] = box.add_accessor(weights, "VEC4")
    return rig.Skinned(box)


class HelperBoneTest(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.folder = folder.name
        self.skinned = boxed(self.folder)
        last = len(self.skinned.names) - 1
        self.more = rig.add_bones(self.skinned, {"Swell": (self.skinned.names[last], np.array([0, .5, 0]), rig.rotation("z", 40),
                                                           ([last], np.ones(8)))})

    def test_a_resting_helper_bone_changes_nothing(self):
        np.testing.assert_allclose(self.more.deform(), self.skinned.positions, atol=1e-5)

    def test_scaling_moves_only_its_own_skin(self):
        big = self.more.deform(scales={"Swell": np.array([2, 2, 2.])})
        top = self.more.positions[:, 1] > 0
        np.testing.assert_allclose(big[~top], self.more.positions[~top], atol=1e-5)
        np.testing.assert_allclose(big[top], self.more.positions[top] * [2, 1, 2], atol=1e-5)

    def test_sizes_are_written_to_the_file(self):
        turns = np.tile([0, 0, 0, 1.], (2, len(self.skinned.names), 1))
        clip = {"times": np.array([0, 1.]), "rotations": turns, "hips": np.zeros((2, 3)),
                "scales": {"Swell": np.array([[1, 1, 1], [2, 1, 2.]])}, "moves": {}}
        motion.attach(self.more, {"Inflate": clip})
        path = os.path.join(self.folder, "out.glb")
        self.more.model.save(path)
        again = glb.Glb(path)
        track = again.json["animations"][0]
        scale = [c for c in track["channels"] if c["target"]["path"] == "scale"]
        self.assertEqual(len(scale), 1)
        self.assertEqual(again.json["nodes"][scale[0]["target"]["node"]]["name"], "Swell")
        np.testing.assert_allclose(again.accessor(track["samplers"][scale[0]["sampler"]]["output"]), clip["scales"]["Swell"])
        self.assertTrue(all(np.allclose(v, clip["scales"]["Swell"][0] * .5 + clip["scales"]["Swell"][1] * .5)
                            for v in motion.pose_at(self.more, clip, .5)[3].values()))


class TrunkTest(unittest.TestCase):
    def test_a_waistcoat_stops_following_the_arm_and_shoes_stay(self):
        with tempfile.TemporaryDirectory() as folder:
            skinned = boxed(folder)
            arm = next(i for i, n in enumerate(skinned.names) if n.startswith("Left") and "Arm" in n)
            weights = np.zeros((8, 4))
            weights[:, 0] = 1
            skinned.model.primitive["attributes"]["JOINTS_0"] = skinned.model.add_accessor(np.full((8, 4), arm), "VEC4", "<u2")
            skinned.model.primitive["attributes"]["WEIGHTS_0"] = skinned.model.add_accessor(weights, "VEC4")
            skinned = rig.Skinned(skinned.model)
            held = rig.dense(rig.hold_to_trunk(skinned, np.ones(8, bool)))
            above = skinned.positions[:, 1] > skinned.world()[skinned.at["LeftLeg"], 1, 3]
            self.assertTrue(above.any() and not above.all())
            np.testing.assert_allclose(held[above, arm], 0)
            np.testing.assert_allclose(held[~above, arm], 1)
            np.testing.assert_allclose(held.sum(1), 1, atol=1e-5)


class SteadyTest(unittest.TestCase):
    def test_a_correction_that_changes_the_speed_is_refused(self):
        clip = {"times": np.array([0, 1.]), "hips": np.zeros((2, 3))}
        skinned = types.SimpleNamespace(positions=np.array([[0, 0, 0], [0, 1, 0.]]), deform=lambda *a: np.array([[0, 0, 0], [0, 1, 0.]]))
        for speed, kept in ((1., True), (.4, False)):
            results = iter([{"speed": 1., "slide": .3}] + [{"speed": speed, "slide": .1}] * 3)
            with mock.patch.object(motion, "measure", lambda *a: next(results)), \
                    mock.patch.object(motion, "pose_at", lambda *a: ()):
                self.assertEqual(motion.steady(skinned, clip) is not clip, kept)


class EarTest(unittest.TestCase):
    def setUp(self):
        x, y = np.meshgrid(np.linspace(-.09, .09, 37), np.linspace(0, 1, 101))
        points = np.stack([x.ravel(), y.ravel(), np.zeros(x.size)], 1)
        at = np.arange(x.size).reshape(x.shape)
        a, b, c, d = at[:-1, :-1].ravel(), at[:-1, 1:].ravel(), at[1:, :-1].ravel(), at[1:, 1:].ravel()
        faces = np.r_[np.stack([a, b, c], 1), np.stack([b, d, c], 1)]
        middle = points[faces].mean(1)
        head = (np.abs(middle[:, 0]) < .055) & (middle[:, 1] > .7)
        ear = (middle[:, 1] > .84) & (middle[:, 1] < .92)
        self.model = types.SimpleNamespace(positions=points, faces=faces[head | ear], uvs=np.full((len(points), 2), .5),
                                           texture=lambda size=None: np.tile([224., 151, 126], (64, 64, 1)))
        self.model.move_vertices = lambda p: setattr(self.model, "positions", p)
        # As in the real definitions, skin ends at x = 0.1 of the height: an enlarged ear leaves that range.
        self.parts = {"skin": {"colour": [224, 151, 126], "where": [{"x": [0, .1]}]}, "hair": {"colour": [60, 30, 30]}}
        self.face = {"half_width": .04, "chin": .75, "mouth": .8, "brow": .9}

    def test_only_the_ears_grow_and_they_are_found_again(self):
        before = self.model.positions.copy()
        exaggerate._ears(self.model, self.parts, self.face, 2.)
        moved = np.abs(self.model.positions - before).max(1) > 1e-9
        self.assertTrue(moved.any())
        self.assertGreater(np.abs(before[moved, 0]).min(), .05)
        self.assertAlmostEqual(np.abs(self.model.positions[:, 0]).max(), .05 + .04 * 2)
        share, roots = exaggerate.ears(self.model, self.parts, self.face)
        self.assertEqual(share[np.abs(self.model.positions[:, 0]) > .12].min(), 1)
        self.assertEqual(sorted(roots), [-1, 1])


class SignatureTest(unittest.TestCase):
    def test_curve_passes_its_keys_and_stays_between_them(self):
        keys = [(0, 1), (.3, .7), (.6, 2.5), (1, 1)]
        for at, value in keys:
            self.assertAlmostEqual(signature.curve(at, keys), value)
        self.assertTrue(.7 <= signature.curve(.45, keys) <= 2.5)

    def test_examples_name_known_moves_and_bad_ones_are_reported(self):
        for name in ("stretch", "frost", "ears", "stout"):
            definition = character.load(os.path.join(HERE, "examples", name + "-mid.json"))
            self.assertEqual(character.check(definition), [])
            self.assertIn(definition["signature"]["move"], signature.MOVES)
        self.assertEqual(set(signature.MOVES), set(character.MOVES))
        broken = copy.deepcopy(definition)
        broken["signature"] = {"move": "fly"}
        broken["exaggerate"] = {"nose": 2, "belly": 9}
        self.assertEqual(len(character.check(broken)), 3)
        broken = copy.deepcopy(definition)
        broken.update(detail=2, arms_out="wide")
        broken["parts"]["vest"]["trunk"] = "yes"
        self.assertEqual(len(character.check(broken)), 3)


if __name__ == "__main__":
    unittest.main()
