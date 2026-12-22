#!/usr/bin/env bash
set -euo pipefail
project_dir="$(cd "$(dirname "$0")/.." && pwd)"
if [[ ! -f "$project_dir/.tools/templates/web_nothreads_release.zip" ]]; then
  echo "웹 템플릿이 필요합니다. bash scripts/setup-godot.sh --web을 실행하세요." >&2
  exit 1
fi
mkdir -p "$project_dir/build/web3d"
touch "$project_dir/build/.gdignore"
source "$project_dir/scripts/engine-check.sh"
run_engine_check --headless --editor --import --quit
run_engine_check --headless --export-release Web


# Preserve browser zoom and expose safe-area insets for the mobile UI adapter.
python3 - "$project_dir/build/web3d/index.html" <<'PYWEB'
from pathlib import Path
import sys, re
p = Path(sys.argv[1])
s = re.sub(r'(<meta name="viewport" content=")[^"]*(")', r'\1width=device-width, initial-scale=1, viewport-fit=cover\2', p.read_text())
p.write_text(s)
PYWEB
