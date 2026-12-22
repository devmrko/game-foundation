#!/usr/bin/env bash
set -euo pipefail
studio_root="$(cd "$(dirname "$0")/.." && pwd)"
export FOUNDATION_REPOSITORY="${FOUNDATION_REPOSITORY:-$studio_root/.tools/pinned-maven}"
FOUNDATION_REPOSITORY="$(python3 -c 'from pathlib import Path; import sys; print(Path(sys.argv[1]).resolve())' "$FOUNDATION_REPOSITORY")"
if [[ -z "${JAVA_HOME:-}" && -x /opt/homebrew/opt/openjdk@21/libexec/openjdk.jdk/Contents/Home/bin/java ]]; then
  export JAVA_HOME=/opt/homebrew/opt/openjdk@21/libexec/openjdk.jdk/Contents/Home
fi
studio_java="${JAVA_HOME:+$JAVA_HOME/bin/}java"
studio_maven="${MAVEN_BIN:-$studio_root/mvnw}"
studio_cache="$studio_root/.tools/maven-cache"
studio_godot="${GODOT_BIN:-$studio_root/.tools/Godot.app/Contents/MacOS/Godot}"
cd "$studio_root"
mkdir -p build/studio
touch build/.gdignore

prepare() {
  if [[ ! -f "$FOUNDATION_REPOSITORY/io/github/devmrko/foundation-starter/0.2.0/foundation-starter-0.2.0.jar" ]]; then
    echo "FOUNDATION_REPOSITORY에 설치된 Spring Foundation 0.2.0 저장소가 필요합니다." >&2; exit 1
  fi
  mkdir -p "$studio_cache"
  mkdir -p "$studio_cache/io/github"
  cp -R "$FOUNDATION_REPOSITORY/io/github/devmrko" "$studio_cache/io/github/"
  python3 scripts/verify-studio-dependencies.py --repository "$FOUNDATION_REPOSITORY" --repository "$studio_cache"
}

case "${1:-run}" in
  build)
    prepare
    (cd studio/web && npm ci --ignore-scripts --no-audit --no-fund --cache "$studio_root/.tools/npm-cache" && npm run build)
    "$studio_maven" -f studio/server/pom.xml "-Dmaven.repo.local=$studio_cache" package
    "$studio_godot" --headless --editor --path "$studio_root" --export-release Web build/web3d/index.html
    ;;
  test)
    prepare
    bash scripts/test.sh
    bash scripts/check-studio.sh
    ;;
  run)
    [[ -f studio/server/target/game-studio-0.7.0-alpha.2.jar && -f build/web3d/index.html ]] || { echo "먼저 bash scripts/studio.sh build를 실행하세요." >&2; exit 1; }
    python3 - <<'PY'
import socket
for port in (8877,8878,8880,8890,8891):
    with socket.socket() as connection:
        try: connection.bind(('127.0.0.1',port))
        except OSError: raise SystemExit(f'{port} 포트가 이미 사용 중입니다. 기존 Studio 실행 여부를 확인하세요.')
PY
    studio_pids=()
    cleanup() { for studio_pid in "${studio_pids[@]}"; do kill "$studio_pid" 2>/dev/null || true; done; }
    trap cleanup EXIT INT TERM
    "$studio_java" -jar studio/server/target/game-studio-0.7.0-alpha.2.jar > build/studio/server.log 2>&1 & studio_pids+=("$!")
    python3 -m http.server 8877 --bind 127.0.0.1 --directory build/web3d > build/studio/game.log 2>&1 & studio_pids+=("$!")
    "$studio_godot" --headless --path "$studio_root" --script res://scripts/serve-rooms.gd > build/studio/rooms.log 2>&1 & studio_pids+=("$!")
    "$studio_godot" --headless --path "$studio_root" --script res://scripts/serve-race-rooms.gd > build/studio/race-rooms.log 2>&1 & studio_pids+=("$!")
    (cd studio/web && exec node node_modules/vite/bin/vite.js --host 127.0.0.1 --port 8878 --strictPort) > build/studio/web.log 2>&1 & studio_pids+=("$!")
    python3 - <<'PY'
import time, urllib.request
for attempt in range(60):
    try:
        with urllib.request.urlopen('http://127.0.0.1:8878/api/capabilities', timeout=1) as response:
            if response.status == 200: break
    except OSError: pass
    time.sleep(.25)
else: raise SystemExit('Studio 시작 실패. build/studio의 로그를 확인하세요.')
PY
    echo "Studio: http://127.0.0.1:8878/  (로그: build/studio/)"
    wait
    ;;
  *) echo "사용법: bash scripts/studio.sh build|run|test" >&2; exit 1 ;;
esac
