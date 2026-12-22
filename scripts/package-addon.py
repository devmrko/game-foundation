"""Create an installable Godot addon archive without editor caches."""

from pathlib import Path
import hashlib
import json
import zipfile

ROOT = Path(__file__).resolve().parents[1]
VERSION = json.loads((ROOT / "addons/game_foundation/manifest.json").read_text())["version"]


def addon_files():
    return sorted(
        path for path in (ROOT / "addons/game_foundation").rglob("*")
        if path.is_file() and (path.suffix in {".pyz", ".py", ".gd", ".uid", ".glb", ".tscn", ".ttf", ".txt", ".json", ".md", ".png", ".tres"} or path.name == "README")
    )


def package_addon(destination):
    destination = Path(destination)
    destination.parent.mkdir(parents=True, exist_ok=True)
    (destination.parent / ".gdignore").touch()
    with zipfile.ZipFile(destination, "w", zipfile.ZIP_DEFLATED) as archive:
        for path in addon_files():
            entry = zipfile.ZipInfo(str(path.relative_to(ROOT)), (2026, 1, 1, 0, 0, 0))
            entry.compress_type = zipfile.ZIP_DEFLATED
            entry.external_attr = 0o644 << 16
            archive.writestr(entry, path.read_bytes())
    checksum = hashlib.sha256(destination.read_bytes()).hexdigest()
    destination.with_suffix(".zip.sha256").write_text(f"{checksum}  {destination.name}\n")
    return checksum


def main():
    destination = ROOT / f"build/game-foundation-{VERSION}.zip"
    checksum = package_addon(destination)
    print(f"{destination}\nsha256: {checksum}")


if __name__ == "__main__":
    main()
