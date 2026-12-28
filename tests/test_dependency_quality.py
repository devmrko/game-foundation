"""Generated consumers detect edits to their installed Foundation dependency."""

import importlib.util
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[1]
SPEC = importlib.util.spec_from_file_location('dependency_quality', ROOT / 'addons/game_foundation/verify_dependency.py')
QUALITY = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(QUALITY)


class DependencyQualityTest(unittest.TestCase):
    def test_generated_consumer_checks_its_own_installed_tool_and_detects_damage(self):
        with tempfile.TemporaryDirectory() as temporary:
            project = Path(temporary) / 'game'
            subprocess.run([sys.executable, str(ROOT / 'scripts/new-game.py'), '--template', 'arcade',
                            '--id', 'quality-test', '--title', '품질 검사', '--output', str(project)],
                           check=True, capture_output=True)
            tool = project / 'addons/game_foundation/verify_dependency.py'
            def run():
                return subprocess.run([sys.executable, str(tool)], cwd=project, capture_output=True, text=True)
            self.assertEqual(run().returncode, 0)
            content = project / 'content/game.json'
            data = json.loads(content.read_text())
            data['title'] = '게임 소유 콘텐츠 수정'
            content.write_text(json.dumps(data))
            self.assertEqual(run().returncode, 0)
            addition = project / 'addons/game_foundation/local_override.gd'
            addition.write_text('extends Node\n')
            self.assertIn('Unexpected addon file', run().stdout)
            addition.unlink()
            metadata = project / 'addons/game_foundation/test.png.import'
            metadata.write_text('engine import metadata')
            self.assertEqual(run().returncode, 0)
            source = project / 'addons/game_foundation/storage.gd'
            original = source.read_bytes()
            source.write_bytes(original + b'\n# local edit\n')
            self.assertEqual(run().returncode, 1)
            self.assertIn('Modified addon file', run().stdout)
            source.unlink()
            self.assertIn('Missing/unreadable addon file', run().stdout)

    def test_invalid_or_escaping_lock_is_rejected(self):
        with tempfile.TemporaryDirectory() as temporary:
            root = Path(temporary)
            lock = root / 'foundation.lock.json'
            for data in ({}, {'version': '1', 'files': {}},
                         {'version': '1', 'files': {'addons/game_foundation/../../../outside': '0' * 64}}):
                lock.write_text(json.dumps(data))
                self.assertTrue(QUALITY.verify(root))
