"""A consumer may edit its game but must intentionally update a pristine SDK."""
import hashlib
import importlib.util
import json
from pathlib import Path
import tempfile
import unittest
import zipfile

ROOT = Path(__file__).resolve().parents[1]
SPEC = importlib.util.spec_from_file_location("installer", ROOT / "addons/game_foundation/install_dependency.py")
INSTALL = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(INSTALL)


class PackageInstallTest(unittest.TestCase):
    def package(self, path, version="1", extra=()):
        with zipfile.ZipFile(path, "w") as archive:
            archive.writestr("addons/game_foundation/manifest.json", json.dumps({"name": "game-foundation", "version": version}))
            archive.writestr("addons/game_foundation/verify_dependency.py", (ROOT / "addons/game_foundation/verify_dependency.py").read_bytes())
            archive.writestr("addons/game_foundation/runtime.gd", "extends Node\n")
            for name, data in extra:
                archive.writestr(name, data)
        return hashlib.sha256(path.read_bytes()).hexdigest()

    def test_update_preserves_game_and_refuses_modified_dependency(self):
        with tempfile.TemporaryDirectory() as temporary:
            base = Path(temporary); project = base / "game"; package = base / "sdk.zip"
            checksum = self.package(package)
            INSTALL.install_archive(project, package, checksum)
            own = project / "my-story.json"; own.write_text("my story")
            checksum = self.package(package, "2")
            with self.assertRaisesRegex(ValueError, "already exists"):
                INSTALL.install_archive(project, package, checksum)
            lock = INSTALL.install_archive(project, package, checksum, update=True)
            self.assertEqual(lock["package"], {"name": "game-foundation", "version": "2", "sha256": checksum})
            self.assertEqual(own.read_text(), "my story")
            source = project / "addons/game_foundation/runtime.gd"; source.write_text("my local change")
            before = (project / "foundation.lock.json").read_bytes()
            with self.assertRaisesRegex(ValueError, "modified"):
                INSTALL.install_archive(project, package, checksum, update=True)
            self.assertEqual(source.read_text(), "my local change")
            self.assertEqual((project / "foundation.lock.json").read_bytes(), before)

    def test_rejects_corrupt_hash_and_unsafe_archives_before_installing(self):
        with tempfile.TemporaryDirectory() as temporary:
            base = Path(temporary); package = base / "sdk.zip"
            for index, extra in enumerate([[("../escape", "bad")], [("addons/game_foundation/../escape", "bad")],
                                           [("addons//game_foundation/runtime.gd", "bad")],
                                           [("addons/game_foundation/runtime.gd", "duplicate")]]):
                checksum = self.package(package, extra=extra)
                project = base / str(index)
                with self.assertRaises(ValueError):
                    INSTALL.install_archive(project, package, checksum)
                self.assertFalse(project.exists())
            checksum = self.package(package)
            with self.assertRaisesRegex(ValueError, "Expected Foundation"):
                INSTALL.install_archive(base / "wrong-version", package, checksum, required_version="another")
            self.assertFalse((base / "wrong-version").exists())
            with self.assertRaisesRegex(ValueError, "SHA-256 mismatch"):
                INSTALL.install_archive(base / "bad-hash", package, "0" * 64)
            self.assertFalse((base / "bad-hash").exists())

    def test_shared_runtime_has_no_six_servants_dependency(self):
        addon = ROOT / "addons/game_foundation"
        for path in addon.rglob("*.gd"):
            source = path.read_text()
            self.assertNotIn("GFServants", source, path)
            self.assertNotIn("games/six_servants", source, path)
        self.assertFalse((addon / "racing").exists())


if __name__ == "__main__":
    unittest.main()
