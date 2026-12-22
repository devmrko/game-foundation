#!/usr/bin/env bash
set -euo pipefail
project_dir="$(cd "$(dirname "$0")/.." && pwd)"
export FOUNDATION_REPOSITORY="${FOUNDATION_REPOSITORY:-$project_dir/.tools/pinned-maven}"
FOUNDATION_REPOSITORY="$(python3 -c 'from pathlib import Path; import sys; print(Path(sys.argv[1]).resolve())' "$FOUNDATION_REPOSITORY")"
python3 "$project_dir/scripts/verify-studio-dependencies.py" --repository "$FOUNDATION_REPOSITORY"
# Build outside the source tree: no sibling Foundation sources, live DB or dist output.
temporary_dir="$(mktemp -d)"
trap 'rm -rf "$temporary_dir"' EXIT
python3 - "$project_dir" "$temporary_dir" <<'PY'
from pathlib import Path
import shutil
import sys
source, destination = map(Path, sys.argv[1:])
shutil.copytree(source / "studio", destination / "studio",
                ignore=shutil.ignore_patterns("node_modules", "target", "dist", "build"))
PY
cd "$temporary_dir"
"$project_dir/mvnw" -B -f studio/server/pom.xml -Dmaven.repo.local="$project_dir/.tools/studio-maven-cache" verify
python3 "$project_dir/scripts/verify-studio-dependencies.py" --repository "$project_dir/.tools/studio-maven-cache"
cd studio/web
npm ci --ignore-scripts --no-audit --no-fund --cache "$project_dir/.tools/npm-cache"
npm run build
