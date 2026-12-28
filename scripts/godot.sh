#!/usr/bin/env bash
set -euo pipefail
project_dir="$(cd "$(dirname "$0")/.." && pwd)"
if [[ -n "${GODOT_BIN:-}" ]]; then
  engine_path="$GODOT_BIN"
elif command -v godot >/dev/null 2>&1; then
  engine_path="$(command -v godot)"
elif [[ -x "$project_dir/.tools/Godot.app/Contents/MacOS/Godot" ]]; then
  engine_path="$project_dir/.tools/Godot.app/Contents/MacOS/Godot"
else
  echo "Godot 4.7.2가 필요합니다. GODOT_BIN을 지정하거나 bash scripts/setup-godot.sh를 실행하세요." >&2
  exit 1
fi
exec "$engine_path" --path "${GODOT_PROJECT_DIR:-$project_dir}" "$@"

