"""Pinned dependency checks must reject changes instead of silently updating hashes."""

import hashlib
import importlib.util
import json
from pathlib import Path
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[1]
SPEC = importlib.util.spec_from_file_location("studio_dependencies", ROOT / "scripts/verify-studio-dependencies.py")
DEPENDENCIES = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(DEPENDENCIES)


class StudioDependenciesTest(unittest.TestCase):
    def test_real_packaged_react_dependency_matches_recorded_hash(self):
        DEPENDENCIES.verify(ROOT, [])

    def test_changed_or_missing_package_and_maven_artifact_fail(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            (root / "studio").mkdir()
            package = root / "core.tgz"
            package.write_bytes(b"test package")
            checksum = hashlib.sha256(package.read_bytes()).hexdigest()
            manifest = root / "studio/dependencies.lock.json"
            manifest.write_text(json.dumps({"react": {"package": "core.tgz", "sha256": checksum}}))
            binary_lock = root / "studio/foundation.lock.json"
            binary_lock.write_text(json.dumps({"artifacts": {"foundation-core": {"version": "test", "sha256": checksum}}}))
            DEPENDENCIES.verify(root, [])
            package.write_bytes(b"changed")
            with self.assertRaisesRegex(ValueError, "dependency mismatch"):
                DEPENDENCIES.verify(root, [])
            package.unlink()
            with self.assertRaisesRegex(ValueError, "dependency mismatch"):
                DEPENDENCIES.verify(root, [])
            package.write_bytes(b"test package")
            repository = root / "maven"
            with self.assertRaisesRegex(ValueError, "dependency mismatch"):
                DEPENDENCIES.verify(root, [repository])
            jar = repository / "io/github/devmrko/foundation-core/test/foundation-core-test.jar"
            jar.parent.mkdir(parents=True)
            jar.write_bytes(b"test package")
            DEPENDENCIES.verify(root, [repository])
            jar.write_bytes(b"changed")
            with self.assertRaisesRegex(ValueError, "dependency mismatch"):
                DEPENDENCIES.verify(root, [repository])
            self.assertEqual(json.loads(manifest.read_text())["react"]["sha256"], checksum)


if __name__ == "__main__":
    unittest.main()
