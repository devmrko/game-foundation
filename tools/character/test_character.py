"""python -m unittest discover -s tools/character"""

import copy
import os
import unittest

import character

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


if __name__ == "__main__":
    unittest.main()
