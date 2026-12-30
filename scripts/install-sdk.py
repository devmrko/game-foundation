"""Copies the shared Godot SDK from this repository into a game's Godot project.

    python foundation/scripts/install-sdk.py <game's Godot folder>

Run after cloning and after every foundation update. The copy is not committed: change shared code in game-foundation.
For a pinned, hash-checked copy inside a build use install_dependency.py (scripts/godot_web.py does).
"""
import importlib.util
import shutil
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "addons/game_foundation"


def main():
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    project = Path(sys.argv[1]).resolve()
    if not (project / "project.godot").is_file():
        sys.exit(f"no project.godot in {project}")
    spec = importlib.util.spec_from_file_location("placeholders", ROOT / "scripts/make-placeholder-assets.py")
    placeholders = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(placeholders)
    placeholders.main()
    target = project / "addons/game_foundation"
    if target == SOURCE:
        sys.exit("that is the shared SDK itself")
    shutil.rmtree(target, ignore_errors=True)
    shutil.copytree(SOURCE, target)
    print("Shared SDK copied to", target)


if __name__ == "__main__":
    main()
