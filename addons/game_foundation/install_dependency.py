"""Install a hash-pinned Foundation ZIP; never overwrite an edited dependency."""

import argparse
import hashlib
import importlib.util
import json
from pathlib import Path, PurePosixPath
import re
import shutil
import stat
import tempfile
import zipfile


def install_archive(project: Path, archive: Path, expected_sha256: str, *, update=False, required_version=None):
    project, archive = Path(project).resolve(), Path(archive).resolve()
    if not re.fullmatch(r"[0-9a-f]{64}", expected_sha256):
        raise ValueError("An explicit SHA-256 is required")
    if hashlib.sha256(archive.read_bytes()).hexdigest() != expected_sha256:
        raise ValueError("Archive SHA-256 mismatch")
    files = {}
    with zipfile.ZipFile(archive) as package:
        total = 0
        for item in package.infolist():
            path = PurePosixPath(item.filename)
            if (item.filename in files or "\\" in item.filename or path.is_absolute()
                    or ".." in path.parts or len(path.parts) < 3
                    or path.as_posix() != item.filename.rstrip("/")
                    or path.parts[:2] != ("addons", "game_foundation")
                    or stat.S_ISLNK(item.external_attr >> 16)):
                raise ValueError(f"Unsafe or duplicate archive entry: {item.filename}")
            if item.is_dir():
                continue
            total += item.file_size
            if total > 512 * 1024 * 1024:
                raise ValueError("Archive exceeds 512 MiB uncompressed")
            files[item.filename] = package.read(item)
    manifest = json.loads(files["addons/game_foundation/manifest.json"])
    if manifest.get("name") != "game-foundation" or not isinstance(manifest.get("version"), str) or not manifest["version"]:
        raise ValueError("Invalid Foundation manifest")
    if required_version is not None and manifest["version"] != required_version:
        raise ValueError(f"Expected Foundation {required_version}, got {manifest['version']}")
    if "addons/game_foundation/verify_dependency.py" not in files:
        raise ValueError("Package lacks dependency verifier")
    target, lock_path = project / "addons/game_foundation", project / "foundation.lock.json"
    if target.is_symlink() or (project / "addons").is_symlink() or lock_path.is_symlink():
        raise ValueError("Dependency installation paths must not be symlinks")
    if target.exists() or lock_path.exists():
        if not update:
            raise ValueError("Dependency already exists; use --update intentionally")
        spec = importlib.util.spec_from_file_location("foundation_verifier", Path(__file__).with_name("verify_dependency.py"))
        verifier = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(verifier)
        issues = verifier.verify(project)
        if issues:
            raise ValueError("Existing dependency is modified: " + "; ".join(issues[:3]))
    lock = {"version": manifest["version"],
            "package": {"name": "game-foundation", "version": manifest["version"], "sha256": expected_sha256},
            "files": {name: hashlib.sha256(data).hexdigest() for name, data in sorted(files.items())}}
    project.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix=".foundation-install-", dir=project) as temporary:
        stage = Path(temporary)
        for name, data in files.items():
            output = stage / name
            output.parent.mkdir(parents=True, exist_ok=True)
            output.write_bytes(data)
        staged_lock = stage / "foundation.lock.json"
        staged_lock.write_text(json.dumps(lock, indent=2) + "\n")
        target.parent.mkdir(parents=True, exist_ok=True)
        prior_lock = lock_path.read_bytes() if lock_path.exists() else None
        backup = stage / "prior-addon"
        if target.exists():
            target.rename(backup)
        try:
            (stage / "addons/game_foundation").rename(target)
            staged_lock.replace(lock_path)
        except OSError:
            if target.exists():
                shutil.rmtree(target)
            if backup.exists():
                backup.rename(target)
            if prior_lock is not None:
                lock_path.write_bytes(prior_lock)
            raise
    return lock


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--archive", type=Path, required=True)
    parser.add_argument("--sha256", required=True)
    parser.add_argument("--project", type=Path, default=Path.cwd())
    parser.add_argument("--update", action="store_true")
    parser.add_argument("--version", help="Require this exact manifest version")
    args = parser.parse_args()
    try:
        lock = install_archive(args.project, args.archive, args.sha256, update=args.update, required_version=args.version)
    except (OSError, ValueError, KeyError, zipfile.BadZipFile) as error:
        parser.exit(1, f"Foundation install failed: {error}\n")
    print(f"Installed game-foundation {lock['version']} sha256:{lock['package']['sha256']}")


if __name__ == "__main__":
    main()
