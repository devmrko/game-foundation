#!/usr/bin/env bash
set -euo pipefail
project_dir="$(cd "$(dirname "$0")/.." && pwd)"
export FOUNDATION_REPOSITORY="${FOUNDATION_REPOSITORY:-$project_dir/.tools/pinned-maven}"
FOUNDATION_REPOSITORY="$(python3 -c 'from pathlib import Path; import sys; print(Path(sys.argv[1]).resolve())' "$FOUNDATION_REPOSITORY")"
python3 "$project_dir/scripts/verify-studio-dependencies.py"
python3 - "$project_dir" "$FOUNDATION_REPOSITORY" <<'PYTHON'
import json
from pathlib import Path
import sys
from zipfile import ZipFile
root, repository = map(Path, sys.argv[1:])
lock = json.loads((root / "studio/dependencies.lock.json").read_text())["spring"]
repository.mkdir(parents=True, exist_ok=True)
with ZipFile(root / lock["bundle"]) as archive:
    for name in archive.namelist():
        if not (repository / name).resolve().is_relative_to(repository.resolve()):
            raise SystemExit("Invalid artifact bundle path")
    archive.extractall(repository)
PYTHON
python3 "$project_dir/scripts/verify-studio-dependencies.py" --repository "$FOUNDATION_REPOSITORY"
