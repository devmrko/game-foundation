"""python -m unittest discover -s tools/character"""

import copy
import os
import unittest

import character
import comfy3d
import game_profile
import imaging

EXAMPLE = os.path.join(os.path.dirname(__file__), "examples", "stretch.json")


class CharacterDefinitionTest(unittest.TestCase):
    def setUp(self):
        self.base = character.load(EXAMPLE)

    def test_example_passes(self):
        self.assertEqual(character.check(self.base), [])

    def test_missing_fields_are_reported(self):
        broken = copy.deepcopy(self.base)
        broken["id"] = "Bad Id"
        broken["kind"] = "robot"
        broken["palette"] = ["teal"]
        broken["look"] = {"accessories": "hat"}
        del broken["summary_ko"]
        errors = character.check(broken)
        self.assertEqual(len(errors), 6, errors)

    def test_prompt_keeps_one_figure_and_no_accessories(self):
        plain = copy.deepcopy(self.base)
        plain["look"]["accessories"] = []
        text = character.prompt(plain)
        self.assertIn("EXACTLY ONE person", text)
        self.assertIn("strict side profile facing RIGHT", text)
        self.assertIn("NO accessories", text)
        self.assertIn("#298e91", text)

    def test_prompt_lists_accessories(self):
        other = copy.deepcopy(self.base)
        other["look"]["accessories"] = ["round glasses", "red tie"]
        self.assertIn("Accessories: round glasses, red tie.", character.prompt(other, "portrait"))

    def test_unknown_pose_is_rejected(self):
        with self.assertRaises(ValueError):
            character.prompt(self.base, "flying")

    def test_sheet_prompt_asks_for_four_views(self):
        text = character.prompt(self.base, "sheet")
        self.assertIn("EXACTLY FOUR times", text)
        self.assertNotIn("EXACTLY ONE", text)
        self.assertLess(text.index("RIGHT edge"), text.index("back view"))


class GameProfileTest(unittest.TestCase):
    def load(self, name):
        return game_profile.load(os.path.join(os.path.dirname(EXAMPLE), "..", "profiles", name + ".json"))

    def test_bundled_profiles_pass(self):
        self.assertAlmostEqual(game_profile.on_screen_px(self.load("six-servants")), 224)
        self.assertAlmostEqual(game_profile.on_screen_px(self.load("derby")), 285.3, places=1)

    def test_frame_smaller_than_the_screen_is_rejected(self):
        small = self.load("six-servants")
        small["sprite"]["frame_px"] = [128, 128]
        self.assertEqual(len(game_profile.check(small)), 1)

    def test_lods_must_shrink_with_distance(self):
        wrong = self.load("derby")
        wrong["model"]["lods"][2]["triangles"] = 9000
        self.assertEqual(len(game_profile.check(wrong)), 1)

    def test_broken_values_are_reported_not_raised(self):
        self.assertTrue(game_profile.check([]))
        self.assertTrue(game_profile.check({"kind": "3d", "model": {"lods": [1]}, "screen": 3}))
        self.assertTrue(game_profile.check({"kind": "2d", "sprite": {"frame_px": ["a", 1]}}))


class SheetCheckTest(unittest.TestCase):
    def test_figures_are_split_and_counted(self):
        from PIL import Image
        image = Image.new("RGBA", (400, 100), (0, 0, 0, 0))
        for x, top in ((10, 10), (110, 10), (210, 10), (310, 40)):
            image.paste((255, 0, 0, 255), (x, top, x + 50, 90))
        boxes = imaging.figures(image)
        self.assertEqual(boxes[0], [10, 10, 60, 90])
        self.assertEqual(len(boxes), 4)
        self.assertEqual(len(imaging.sheet_problems(boxes, 4)), 1)
        self.assertEqual(imaging.sheet_problems(boxes[:3], 3), [])

    def test_sheet_cells_cut_between_figures(self):
        cells = comfy3d.sheet_cells([[10, 0, 60, 9], [100, 0, 150, 9]], 200, 90)
        self.assertEqual(cells, [{"x": 0, "y": 0, "width": 80, "height": 90}, {"x": 80, "y": 0, "width": 120, "height": 90}])

    def test_two_touching_figures_are_not_one(self):
        # Measured boxes of seeds 6001 (good) and 6002 (five people, two joined at the arms).
        good = [[31, 12, 666, 1010], [778, 14, 963, 1012], [1053, 16, 1679, 1009], [1731, 16, 1914, 1012]]
        joined = [[48, 18, 631, 1007], [671, 19, 868, 1007], [870, 23, 1748, 1006], [1755, 21, 1964, 1006]]
        self.assertEqual(imaging.sheet_problems(good, 4), [])
        self.assertEqual(len(imaging.sheet_problems(joined, 4)), 1)


if __name__ == "__main__":
    unittest.main()
