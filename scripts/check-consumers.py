"""Import and smoke-run generated games outside the Foundation checkout.

Uses the existing engine-check.sh error detector. This checks startup/resource
independence, not player input, graphics quality, or multiplayer behavior.
"""

import argparse
import importlib.util
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[1]
SPEC = importlib.util.spec_from_file_location("game_generator", ROOT / "scripts/new-game.py")
GENERATOR = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(GENERATOR)


def engine_path():
    configured = os.environ.get("GODOT_BIN")
    if configured:
        return shutil.which(configured) or str(Path(configured).resolve())
    return shutil.which("godot") or str(ROOT / ".tools/Godot.app/Contents/MacOS/Godot")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--template", action="append", choices=GENERATOR.TEMPLATES)
    args = parser.parse_args()
    engine = engine_path()
    if not Path(engine).is_file():
        parser.error("Godot 4.7.2가 필요합니다. GODOT_BIN을 지정하거나 scripts/setup-godot.sh를 실행하세요.")
    parent = ROOT / "build/consumer-checks"
    parent.mkdir(parents=True, exist_ok=True)
    log_dir = Path(tempfile.mkdtemp(prefix="run-", dir=parent))

    def run(label, command, cwd, env=None):
        result = subprocess.run(command, cwd=cwd, env=env, text=True,
                                capture_output=True, timeout=180)
        log = log_dir / f"{label}.log"
        log.write_text(result.stdout + result.stderr)
        if result.returncode:
            raise RuntimeError(f"{label}: exit {result.returncode}; {log}\n" + log.read_text()[-4000:])

    selected = args.template or GENERATOR.TEMPLATES
    try:
        with tempfile.TemporaryDirectory(prefix="gf-independent-") as temporary:
            base = Path(temporary)
            for template in selected:
                game = base / template
                run(f"{template}-generate", [sys.executable, str(ROOT / "scripts/new-game.py"),
                    "--template", template, "--id", f"check-{template}", "--title", template,
                    "--output", str(game)], base)
                maintenance = game / "addons/game_foundation/maintenance"
                run(f"{template}-maintenance", [sys.executable, str(maintenance / "maintenance.pyz"),
                    "export", str(game / "deploy/edge"), "--upstream", "http://127.0.0.1:8000",
                    "--lock", str(maintenance / "maintenance.lock.json")], game)
                verifier = game / "addons/game_foundation/verify_dependency.py"
                run(f"{template}-dependency-before", [sys.executable, str(verifier)], game)
                env = dict(os.environ, GODOT_BIN=engine, GODOT_PROJECT_DIR=str(game))
                # Reuse the upstream engine-error detector, including error+exit0.
                command = ["bash", "-c",
                    'project_dir="$1"; shift; source "$project_dir/scripts/engine-check.sh"; run_engine_check "$@"',
                    "consumer-check", str(ROOT)]
                run(f"{template}-import", command + ["--headless", "--editor", "--import", "--quit"], game, env)
                run(f"{template}-smoke", command + ["--headless", "--quit-after", "90"], game, env)
                if template == "servants":
                    # Prove game-owned changes work without editing the installed SDK.
                    story_path = game / "content/story.json"
                    story = json.loads(story_path.read_text())
                    story["title"] = "Independent consumer story"
                    story_path.write_text(json.dumps(story))
                    content_path = game / "content/game.json"
                    content = json.loads(content_path.read_text())
                    content["characters"]["stretch"]["name"] = "Independent runner"
                    content_path.write_text(json.dumps(content))
                    probe = game / "consumer_probe.gd"
                    shutil.copyfile(ROOT / "tests/run_separated_servants.gd", probe)
                    run(f"{template}-owned-content", command + ["--headless", "--script", "res://consumer_probe.gd"], game, env)
                    print("CONSUMER PASS servants: owned story/character edits reach practice and room authority", flush=True)
                run(f"{template}-dependency-after", [sys.executable, str(verifier)], game)
                print(f"CONSUMER PASS {template}: locked dependency, import, 90 frames, dependency unchanged", flush=True)
    except (RuntimeError, OSError, subprocess.TimeoutExpired) as error:
        print(f"CONSUMER FAIL {error}", file=sys.stderr)
        return 1
    print(f"CONSUMER CHECKS: {len(selected)} templates; startup plus servants ownership probe; no manual gameplay/visual claim. Logs: {log_dir}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
