"""Verify consumer creation and dependency packaging, not rendering mocks."""

import os
import hashlib
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest
import zipfile
import re

ROOT = Path(__file__).resolve().parents[1]


class ConsumerToolsTest(unittest.TestCase):
    def generate(self, output, *extra):
        return subprocess.run(
            [sys.executable, str(ROOT / "scripts/new-game.py"), "--template", "arcade",
             "--id", "my-game", "--title", "나의 게임", "--output", str(output), *extra],
            capture_output=True, text=True, check=False,
        )

    def test_each_template_generates_a_self_contained_consumer(self):
        for template in ("arcade", "action", "simulation", "forest", "orbit", "sports", "sports3d", "gomoku", "adventure2d", "adventure3d", "servants"):
            with self.subTest(template=template), tempfile.TemporaryDirectory() as temporary:
                output = Path(temporary) / "game"
                result = self.generate(output, "--template", template)
                self.assertEqual(result.returncode, 0, result.stderr)
                content = json.loads((output / "content/game.json").read_text())
                self.assertEqual(content["id"], "my-game")
                self.assertEqual(content["title"], "나의 게임")
                lock = json.loads((output / "foundation.lock.json").read_text())
                for name, checksum in lock["files"].items():
                    self.assertEqual(hashlib.sha256((output / name).read_bytes()).hexdigest(), checksum)
                self.assertTrue((output / "addons/game_foundation/fonts/OFL.txt").is_file())
                self.assertEqual(lock["package"]["version"], lock["version"])
                self.assertRegex(lock["package"]["sha256"], r"^[0-9a-f]{64}$")
                self.assertFalse((output / "addons/game_foundation/racing").exists())
                self.assertEqual((output / "games/six_servants").exists(), template == "servants")
                if template == "servants":
                    self.assertTrue((output / "games/six_servants/servants_kit.gd").is_file())
                    self.assertTrue((output / "games/six_servants/server.gd").is_file())
                    self.assertEqual(content["story"], "res://content/story.json")
                    self.assertFalse((output / "games/six_servants/content").exists())
                    self.assertIn('const CONFIG_PATH = "res://content/game.json"', (output / "games/six_servants/servants_kit.gd").read_text())
                    self.assertTrue((output / "content/story.json").is_file())
                self.assertNotIn("res://examples", (output / "main.tscn").read_text())
                self.assertNotIn("res://examples", (output / "project.godot").read_text())
                self.assertFalse((output / ".godot").exists())
                if template == "sports3d":
                    self.assertEqual(content["dimension"], "3d")
                    self.assertIn("GFWorkbench3D", (output / "main.gd").read_text())
                    self.assertTrue((output / "addons/game_foundation/art/kaykit/Rogue.glb").is_file())
                if template.startswith("adventure"):
                    self.assertEqual(content["dimension"], template[-2:])
                    self.assertIn("GFCreationWorkbench", (output / "main.gd").read_text())
                    self.assertTrue((output / "content/story_brief.md").is_file())
                    self.assertTrue((output / "content/character_brief.md").is_file())
                    self.assertTrue((output / "content/world_brief.md").is_file())
                    for path in [*content["characters"].values(), *content["worlds"].values(), content["story"]]:
                        self.assertTrue((output / path.removeprefix("res://")).is_file())
                self.assertIn("CREATION_GUIDE.md", (output / "AGENTS.md").read_text())
                self.assertTrue((output / "addons/game_foundation/CREATION_GUIDE.md").is_file())
                self.assertTrue((output / "addons/game_foundation/QUALITY_GATES.md").is_file())
                self.assertIn("QUALITY_GATES.md", (output / "AGENTS.md").read_text())
                self.assertIn("GAME_UI_GUIDE.md", (output / "AGENTS.md").read_text())
                self.assertIn("CONSUMER_GUIDE.md", (output / "AGENTS.md").read_text())
                self.assertTrue((output / "addons/game_foundation/CONSUMER_GUIDE.md").is_file())
                self.assertTrue((output / "addons/game_foundation/MUSIC_GUIDE.md").is_file())
                self.assertTrue((output / "addons/game_foundation/LICENSE.txt").is_file())
                self.assertTrue((output / "addons/game_foundation/GAME_UI_GUIDE.md").is_file())
                self.assertTrue((output / "addons/game_foundation/ui/game_title_screen.gd").is_file())
                self.assertTrue((output / "addons/game_foundation/ui/mobile_foundation/tokens.json").is_file())
                self.assertTrue((output / "addons/game_foundation/ui/mobile_foundation/LICENSE.txt").is_file())
                self.assertTrue((output / "addons/game_foundation/REFERENCE_TEMPLATE.md").is_file())

    def test_example_music_requires_explicit_opt_in(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            default = root / "default"
            opted = root / "opted"
            self.assertEqual(self.generate(default, "--template", "servants").returncode, 0)
            self.assertEqual(json.loads((default / "content/game.json").read_text())["music"], {})
            self.assertFalse((default / "content/audio").exists())
            self.assertEqual(self.generate(opted, "--template", "servants", "--include-example-audio").returncode, 0)
            self.assertTrue((opted / "content/audio/race-theme.ogg").is_file())
            self.assertTrue((opted / "content/audio/NOTICE.md").is_file())
            self.assertEqual(json.loads((opted / "content/game.json").read_text())["music"]["stream"],
                             "res://content/audio/race-theme.ogg")
            invalid = root / "invalid"
            self.assertNotEqual(self.generate(invalid, "--include-example-audio").returncode, 0)
            self.assertFalse(invalid.exists())

    def test_engine_check_rejects_logged_errors_even_with_zero_exit(self):
        with tempfile.TemporaryDirectory() as temporary:
            fake_root = Path(temporary)
            (fake_root / "scripts").mkdir()
            runner = fake_root / "scripts/godot.sh"
            env = dict(os.environ, project_dir=str(fake_root), CHECK_SCRIPT_PATH=str(ROOT / "scripts/engine-check.sh"))
            for body, succeeds in [("printf 'clean engine output\\n'\nexit 0\n", True),
                                   ("printf 'SCRIPT ERROR: synthetic compiler failure\\n'\nexit 0\n", False),
                                   ("printf 'engine process failure\\n'\nexit 7\n", False)]:
                runner.write_text(body)
                result = subprocess.run(["bash", "-c", 'source "$CHECK_SCRIPT_PATH"; run_engine_check --headless'],
                                        env=env, capture_output=True, text=True)
                self.assertEqual(result.returncode == 0, succeeds, result.stdout + result.stderr)

    def test_existing_project_is_preserved(self):
        with tempfile.TemporaryDirectory() as temporary:
            output = Path(temporary)
            sentinel = output / "keep.txt"
            sentinel.write_text("preserve me")
            self.assertNotEqual(self.generate(output).returncode, 0)
            self.assertEqual(sentinel.read_text(), "preserve me")
            self.assertEqual(list(output.iterdir()), [sentinel])

    def test_invalid_identity_is_rejected_before_creating_files(self):
        with tempfile.TemporaryDirectory() as temporary:
            output = Path(temporary) / "new"
            self.assertNotEqual(self.generate(output, "--id", "../escape").returncode, 0)
            self.assertFalse(output.exists())
            self.assertNotEqual(self.generate(output, "--title", "").returncode, 0)
            self.assertFalse(output.exists())

    def test_archive_is_complete_and_reproducible(self):
        command = [sys.executable, str(ROOT / "scripts/package-addon.py")]
        subprocess.run(command, check=True, capture_output=True)
        version = json.loads((ROOT / "addons/game_foundation/manifest.json").read_text())["version"]
        archive_path = ROOT / f"build/game-foundation-{version}.zip"
        first = archive_path.read_bytes()
        subprocess.run(command, check=True, capture_output=True)
        self.assertEqual(first, archive_path.read_bytes())
        with zipfile.ZipFile(archive_path) as archive:
            names = archive.namelist()
            self.assertIn("addons/game_foundation/manifest.json", names)
            self.assertIn("addons/game_foundation/CREATION_GUIDE.md", names)
            self.assertIn("addons/game_foundation/REFERENCE_TEMPLATE.md", names)
            self.assertIn("addons/game_foundation/QUALITY_GATES.md", names)
            self.assertIn("addons/game_foundation/GAME_UI_GUIDE.md", names)
            self.assertIn("addons/game_foundation/CONSUMER_GUIDE.md", names)
            self.assertIn("addons/game_foundation/MUSIC_GUIDE.md", names)
            self.assertIn("addons/game_foundation/LICENSE.txt", names)
            self.assertIn("addons/game_foundation/ui/game_title_screen.gd", names)
            self.assertIn("addons/game_foundation/ui/game_menu_skin.gd", names)
            self.assertFalse(any(name.startswith("addons/game_foundation/racing/") for name in names))
            self.assertFalse(any("six_servants" in name for name in names))
            self.assertIn("addons/game_foundation/install_dependency.py", names)
            self.assertIn("addons/game_foundation/ui/mobile_foundation/tokens.json", names)
            self.assertIn("addons/game_foundation/ui/mobile_foundation/LICENSE.txt", names)
            self.assertIn("addons/game_foundation/fonts/OFL.txt", names)
            self.assertIn("addons/game_foundation/fonts/NotoSansKR.ttf", names)
            self.assertIn("addons/game_foundation/presentation/resources/meadow.tres", names)
            self.assertIn("addons/game_foundation/art/town/tiles.png", names)
            self.assertIn("addons/game_foundation/art/town/License.txt", names)
            for name in names:
                self.assertTrue(name.startswith("addons/game_foundation/"))
                self.assertFalse(name.endswith(".import"))
                self.assertNotIn(".godot/", name)
            self.assertIsNone(archive.testzip())

    def test_artwork_matches_recorded_source_hashes(self):
        art = ROOT / "addons/game_foundation/art"
        lock = json.loads((art / "assets.lock.json").read_text())
        self.assertEqual(lock["packs"]["dungeon"]["verified_git_blobs"], 376)
        for name, checksum in lock["sha256"].items():
            with self.subTest(name=name):
                self.assertEqual(hashlib.sha256((art / name).read_bytes()).hexdigest(), checksum)

    def test_native_resources_have_all_dependencies_in_the_addon(self):
        version = json.loads((ROOT / "addons/game_foundation/manifest.json").read_text())["version"]
        archive_path = ROOT / f"build/game-foundation-{version}.zip"
        with zipfile.ZipFile(archive_path) as archive:
            names = set(archive.namelist())
            for name in names:
                if name.endswith(".tres"):
                    for path in re.findall(r'path="res://([^\"]+)"', archive.read(name).decode()):
                        self.assertIn(path, names, f"{name} depends on {path}")


if __name__ == "__main__":
    unittest.main()
