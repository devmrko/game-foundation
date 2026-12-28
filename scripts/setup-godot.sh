#!/usr/bin/env bash
# Optional portable engine download. Does not install into Applications.
set -euo pipefail
project_dir="$(cd "$(dirname "$0")/.." && pwd)"
version="4.7.2-stable"
if [[ "$(uname -s)" != Darwin ]]; then
  echo "이 보조 설치는 macOS용입니다. 다른 OS에서는 Godot 4.7.2를 설치하고 GODOT_BIN을 지정하세요." >&2
  exit 1
fi
mkdir -p "$project_dir/.tools"
if [[ ! -x "$project_dir/.tools/Godot.app/Contents/MacOS/Godot" ]]; then
  curl -fL --retry 2 "https://github.com/godotengine/godot/releases/download/$version/Godot_v${version}_macos.universal.zip" -o "$project_dir/.tools/godot.zip"
  unzip -qo "$project_dir/.tools/godot.zip" -d "$project_dir/.tools"
fi
if [[ "${1:-}" == "--web" && ! -f "$project_dir/.tools/templates/web_nothreads_release.zip" ]]; then
  echo "웹 내보내기 템플릿 약 1.3GB를 내려받습니다."
  curl -fL --retry 2 "https://github.com/godotengine/godot/releases/download/$version/Godot_v${version}_export_templates.tpz" -o "$project_dir/.tools/templates.tpz"
  unzip -qo "$project_dir/.tools/templates.tpz" 'templates/web_nothreads_debug.zip' 'templates/web_nothreads_release.zip' -d "$project_dir/.tools"
fi
python3 "$project_dir/scripts/make-placeholder-assets.py"
bash "$project_dir/scripts/godot.sh" --version

