"""Build the independent Web-only chess game against the released SDK ZIP."""
import argparse
import hashlib
import importlib.util
import json
import os
from pathlib import Path
import re
import shutil
import subprocess

ROOT = Path(__file__).resolve().parents[1]
GAME = ROOT / "games/chess_coach"


def run(command, **kwargs):
    result = subprocess.run(command, text=True, capture_output=True, **kwargs)
    if result.returncode or re.search(r"SCRIPT ERROR:|^ERROR:", result.stdout + result.stderr, re.M):
        raise RuntimeError(" ".join(map(str, command)) + "\n" + (result.stdout + result.stderr)[-5000:])
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", type=Path, default=ROOT / "build/chess-coach")
    parser.add_argument("--foundation-archive", type=Path)
    args = parser.parse_args()
    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=True)
    project, web = output / "project", output / "web"
    reference = json.loads((GAME / "foundation.json").read_text())
    archive = args.foundation_archive
    if archive is None:
        pinned = ROOT / "build/separation-pinned-source/build/game-foundation-0.8.0-alpha.1.zip"
        cache = ROOT / "build/dependencies"
        archive = pinned if pinned.is_file() else cache / "game-foundation-0.8.0-alpha.1.zip"
        if not archive.is_file():
            cache.mkdir(exist_ok=True)
            run(["gh", "release", "download", reference["release"]["tag"], "--repo", "devmrko/game-foundation",
                 "--pattern", archive.name, "--dir", str(cache)])
    spec = importlib.util.spec_from_file_location("sdk_install", ROOT / "addons/game_foundation/install_dependency.py")
    installer = importlib.util.module_from_spec(spec); spec.loader.exec_module(installer)
    installer.install_archive(project, archive, reference["release"]["sha256"], update=(project / "foundation.lock.json").exists(), required_version=reference["version"])
    shutil.copytree(GAME, project / "games/chess_coach", dirs_exist_ok=True,
                    ignore=shutil.ignore_patterns("node_modules", "*.import", "*.test.mjs"))
    config = (ROOT / "project.godot").read_text().replace('config/name="Game Foundation · 조합 실험실"','config/name="한수씩 체스"')
    config = re.sub(r'run/main_scene="[^"]+"','run/main_scene="res://main.tscn"',config)
    (project / "project.godot").write_text(config)
    (project / "main.gd").write_text('extends GFChessCoachWorkbench\n')
    (project / "main.tscn").write_text('[gd_scene load_steps=2 format=3]\n[ext_resource type="Script" path="res://main.gd" id="1"]\n[node name="ChessCoach" type="Control"]\nlayout_mode=3\nanchors_preset=15\nanchor_right=1.0\nanchor_bottom=1.0\ngrow_horizontal=2\ngrow_vertical=2\nscript=ExtResource("1")\n')
    presets = (ROOT / "export_presets.cfg").read_text()
    presets = re.sub(r'export_path="[^"]+"', 'export_path="'+str(web / "index.html")+'"',presets)
    presets = presets.replace('".tools/templates/', '"'+str(ROOT / '.tools/templates')+'/')
    presets = presets.replace('include_filter="','include_filter="games/chess_coach/content/*.json,')
    (project / "export_presets.cfg").write_text(presets)
    engine = os.environ.get("GODOT_BIN") or str(ROOT / ".tools/Godot.app/Contents/MacOS/Godot")
    web.mkdir(exist_ok=True)
    run([engine,"--headless","--editor","--path",str(project),"--import","--quit"])
    run([engine,"--headless","--path",str(project),"--export-release","Web",str(web / "index.html")])
    run(["python3",str(project / "addons/game_foundation/verify_dependency.py"),str(project)])
    modules = GAME / "node_modules"
    if not (modules / "chess.js").exists() or not (modules / "stockfish").exists():
        raise RuntimeError("Run npm ci --prefix games/chess_coach before building")
    for path in (GAME / "web").glob("*.mjs"):
        if not path.name.endswith(".test.mjs"): shutil.copyfile(path,web / path.name)
    vendor = web / "vendor"; vendor.mkdir(exist_ok=True)
    shutil.copyfile(modules / "chess.js/dist/esm/chess.js",vendor / "chess.js")
    for name in ["stockfish-19-lite-single.js","stockfish-19-lite-single.wasm"]:
        shutil.copyfile(modules / "stockfish/bin" / name,vendor / name)
    license_dir = web / "licenses"; license_dir.mkdir(exist_ok=True)
    shutil.copyfile(modules / "chess.js/LICENSE",license_dir / "chess-js-LICENSE.txt")
    shutil.copyfile(modules / "stockfish/Copying.txt",license_dir / "stockfish-GPL-3.0.txt")
    shutil.copyfile(GAME / "THIRD_PARTY_NOTICES.md",license_dir / "NOTICE.md")
    for name in ["LICENSE.txt", "COPYRIGHT.txt", "sources.json"]:
        shutil.copyfile(GAME / "art" / name, license_dir / ("chessnut-" + name))
    shutil.copyfile(project / "addons/game_foundation/fonts/OFL.txt", license_dir / "font-OFL.txt")
    shutil.copyfile(ROOT / "LICENSE", license_dir / "foundation-MIT.txt")
    for name in ["CC0-1.0.txt", "source-lock.json"]:
        shutil.copyfile(GAME / "art/polyhaven_chess" / name, license_dir / ("polyhaven-"+name))
    shutil.copyfile(GAME / "art/looking_glass/sources.json",license_dir / "looking-glass-sources.json")
    html = (web / "index.html").read_text()
    html = re.sub(r'(<meta name="viewport" content=")[^"]*(")',r'\1width=device-width, initial-scale=1, viewport-fit=cover\2',html)
    html = html.replace('<script src="index.js">','<script type="importmap">{"imports":{"chess.js":"./vendor/chess.js"}}</script>\n<script type="module" src="bridge.mjs"></script>\n<script src="index.js">')
    (web / "index.html").write_text(html)
    hashes = {str(p.relative_to(web)):hashlib.sha256(p.read_bytes()).hexdigest() for p in web.rglob('*') if p.is_file()}
    (output / "build-manifest.json").write_text(json.dumps({"foundation":reference,"files":hashes},indent=2)+'\n')
    print(f"Chess Web build: {web}\nServe with: python3 -m http.server 8897 --bind 127.0.0.1 --directory {web}")


if __name__ == "__main__":
    main()
