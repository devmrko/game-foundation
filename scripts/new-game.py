"""Create a standalone consumer project with a versioned Godot addon dependency."""

import argparse
import json
from pathlib import Path
import re
import shutil
import tempfile

import importlib.util

ROOT = Path(__file__).resolve().parents[1]
SPEC = importlib.util.spec_from_file_location("packager", ROOT / "scripts/package-addon.py")
PACKAGER = importlib.util.module_from_spec(SPEC)
SPEC.loader.exec_module(PACKAGER)
TEMPLATES = ("arcade", "action", "simulation", "forest", "orbit", "sports", "sports3d", "gomoku", "adventure2d", "adventure3d", "servants")


def main():
    parser = argparse.ArgumentParser(description="장르 예제에서 독립적인 Godot 게임 프로젝트 생성")
    parser.add_argument("--template", choices=TEMPLATES, required=True)
    parser.add_argument("--id", required=True)
    parser.add_argument("--title", required=True)
    parser.add_argument("--output", type=Path, required=True)
    parser.add_argument("--include-example-audio", action="store_true",
                        help="Copy the servants example music only after checking its separate usage rights")
    parser.add_argument("--foundation-archive", type=Path, help="Install this reviewed Foundation ZIP instead of packaging the checkout")
    parser.add_argument("--foundation-sha256", help="Required SHA-256 with --foundation-archive")
    args = parser.parse_args()
    if bool(args.foundation_archive) != bool(args.foundation_sha256):
        parser.error("--foundation-archive와 --foundation-sha256은 함께 지정하세요.")
    if args.include_example_audio and args.template != "servants":
        parser.error("--include-example-audio는 servants 템플릿에서만 사용할 수 있습니다.")
    if not re.fullmatch(r"[a-z0-9][a-z0-9_-]{0,63}", args.id):
        parser.error("--id는 영문 소문자·숫자·_·-로 된 1~64글자여야 합니다.")
    if not args.title.strip() or len(args.title) > 80:
        parser.error("--title은 비어 있지 않은 80글자 이내 문자열이어야 합니다.")
    destination = args.output.resolve()
    if destination.exists():
        parser.error("--output이 이미 있습니다. 새 폴더를 지정하세요.")
    is_3d = args.template == "sports3d"
    is_creation = args.template in {"adventure2d", "adventure3d"}
    is_board = args.template == "gomoku"
    is_race = args.template == "servants"
    source_pack = "examples/three_d/sports.json" if is_3d else f"examples/packs/{args.template}.json"
    if is_creation:
        source_pack = "addons/game_foundation/creation/samples/adventure_" + args.template[-2:] + ".json"
    elif is_board:
        source_pack = "examples/kits/gomoku.json"
    elif is_race:
        source_pack = "games/six_servants/content/game.json"
    data = json.loads((ROOT / source_pack).read_text())
    data.update(id=args.id, title=args.title)
    installer_spec = importlib.util.spec_from_file_location("foundation_installer", ROOT / "addons/game_foundation/install_dependency.py")
    installer = importlib.util.module_from_spec(installer_spec)
    installer_spec.loader.exec_module(installer)
    # All consumers install a package, never a live sibling source or symlink.
    with tempfile.TemporaryDirectory(prefix="gf-package-") as temporary:
        archive = args.foundation_archive or Path(temporary) / f"game-foundation-{PACKAGER.VERSION}.zip"
        checksum = args.foundation_sha256 or PACKAGER.package_addon(archive)
        try:
            required = json.loads((ROOT / "games/six_servants/foundation.json").read_text())["version"] if is_race else PACKAGER.VERSION
            lock = installer.install_archive(destination, archive, checksum, required_version=required)
        except (OSError, ValueError, KeyError, installer.zipfile.BadZipFile) as error:
            parser.error(str(error))
    if is_race:
        game_source = ROOT / "games/six_servants"
        shutil.copytree(game_source, destination / "games/six_servants",
                        ignore=shutil.ignore_patterns("audio", "content", "*.import", "__pycache__"))
        for script in (destination / "games/six_servants").glob("*.gd"):
            script.write_text(script.read_text().replace("res://games/six_servants/content/game.json", "res://content/game.json").replace("res://games/six_servants/content/story.json", "res://content/story.json"))
        data["story"] = "res://content/story.json"
    (destination / "content").mkdir()
    if is_creation:
        dimension = args.template[-2:]
        for category in ("characters", "worlds"):
            for key, original in data[category].items():
                definition = json.loads((ROOT / original.removeprefix("res://")).read_text())
                resource_key = "profile" if category == "characters" else "scene"
                original_resource = ROOT / definition[resource_key].removeprefix("res://")
                resource_name = f"{category}-{key}" + original_resource.suffix
                shutil.copyfile(original_resource, destination / "content" / resource_name)
                definition[resource_key] = "res://content/" + resource_name
                name = f"{category}-{key}.json"
                (destination / "content" / name).write_text(json.dumps(definition, ensure_ascii=False, indent=2) + "\n")
                data[category][key] = "res://content/" + name
        story = json.loads((ROOT / "addons/game_foundation/creation/samples/story.json").read_text())
        story.update(id=args.id, title=args.title)
        (destination / "content/story.json").write_text(json.dumps(story, ensure_ascii=False, indent=2) + "\n")
        shutil.copyfile(ROOT / "addons/game_foundation/creation/templates/story_brief.md", destination / "content/story_brief.md")
        for kind in ("character", "world"):
            shutil.copyfile(ROOT / f"addons/game_foundation/creation/templates/{kind}_{dimension}_brief.md", destination / f"content/{kind}_brief.md")
        data["story"] = "res://content/story.json"
    if is_race:
        shutil.copyfile(ROOT / "games/six_servants/content/story.json", destination / "content/story.json")
    if is_race and data.get("music", {}).get("stream"):
        if args.include_example_audio:
            shutil.copytree(ROOT / "games/six_servants/audio", destination / "content/audio", ignore=shutil.ignore_patterns("*.import"))
            data["music"]["stream"] = "res://content/audio/race-theme.ogg"
        else:
            data["music"] = {}
    (destination / "content/game.json").write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n")
    config = (ROOT / "project.godot").read_text()
    config = config.replace('config/name="Game Foundation · 조합 실험실"', "config/name=" + json.dumps(args.title, ensure_ascii=False))
    config = re.sub(r'run/main_scene="[^"]+"', 'run/main_scene="res://main.tscn"', config)
    (destination / "project.godot").write_text(config)
    script = 'extends GFWorkbench3D\n\nfunc _ready() -> void:\n\tcontent_path = "res://content/game.json"\n\tsuper._ready()\n' if is_3d else 'extends GFWorkbench\n\nfunc _ready() -> void:\n\tpack_paths.assign(["res://content/game.json"])\n\tsuper._ready()\n'
    if is_creation or is_board or is_race:
        base = "GFServantsWorkbench" if is_race else "GFCreationWorkbench" if is_creation else "GFGomokuWorkbench"
        script = f'extends {base}\n\nfunc _ready() -> void:\n\tcontent_path = "res://content/game.json"\n\tsuper._ready()\n'
    (destination / "main.gd").write_text(script)
    scene_source = "examples/three_d/launcher" if is_3d else "examples/launcher"
    if is_creation: scene_source = "examples/creation/launcher"
    elif is_board: scene_source = "examples/kits/launcher"
    scene = (ROOT / (scene_source + ".tscn")).read_text().replace("res://" + scene_source + ".gd", "res://main.gd")
    (destination / "main.tscn").write_text(scene)
    (destination / ".gitignore").write_text(".godot/\nbuild/\n.DS_Store\n")
    (destination / "AGENTS.md").write_text(
        "# Game project development\n\n"
        "- Follow addons/game_foundation/DEVELOPMENT.md for reuse decisions, feature changes and completion evidence.\n"
        "- Start with addons/game_foundation/CONSUMER_GUIDE.md and its genre-specific checklist.\n"
        "- Before visual, input, or UI changes, read addons/game_foundation/CREATION_GUIDE.md.\n"
        "- Also read addons/game_foundation/QUALITY_GATES.md; reproduce failures and fix reusable behavior upstream.\n"
        "- Reuse title, theme, and input components from addons/game_foundation/GAME_UI_GUIDE.md.\n"
        "- Inspect web references, validate a small sample at game size, then expand.\n"
        "- Run python3 addons/game_foundation/verify_dependency.py before testing; do not edit installed addon files.\n"
        "- Then import and run this project with Godot; dependency hashes do not verify input, visuals or gameplay.\n"
        "- Modify content/ and game-owned scripts; new genre rules require a kit, not only a genre label.\n"
        "- Game content lives in content/game.json; shared code is a versioned Foundation dependency.\n"
        "- Fix reusable behavior in the upstream Foundation, then update this dependency.\n"
        "- Distinguish automated checks, rendered previews, real input checks, and user design review.\n"
    )
    (destination / "README.md").write_text(
        f"# {args.title}\n\nGodot 4.7.2에서 project.godot을 열고 실행하세요.\n\n"
        f"생성 템플릿: `{args.template}`. 먼저 [소비 프로젝트 안내](addons/game_foundation/CONSUMER_GUIDE.md)를 읽으세요.\n\n"
        "기능 추가는 [개발 절차](addons/game_foundation/DEVELOPMENT.md)의 재사용 지도와 검증 흐름을 따릅니다.\n\n"
        "콘텐츠는 content/game.json, 공통 의존성은 addons/game_foundation입니다.\n"
        "공통 코드는 원본 Foundation에서 수정하고 새 버전으로 갱신합니다.\n"
        "foundation.lock.json에 설치한 공통 파일의 SHA-256을 기록했습니다.\n"
        "[제작 원칙](addons/game_foundation/CREATION_GUIDE.md)과 "
        "[공통 화면 제작](addons/game_foundation/GAME_UI_GUIDE.md), "
        "[반복하지 않을 기준](addons/game_foundation/QUALITY_GATES.md)을 먼저 읽고, "
        "[참조 기록 양식](addons/game_foundation/REFERENCE_TEMPLATE.md)으로 작업을 시작하세요.\n"
        "공통 의존성 검사: `python3 addons/game_foundation/verify_dependency.py`. 게임 실행·입력·시각 검증은 별도입니다.\n"
        "Foundation 자체 코드·직접 작성 문서는 addon의 LICENSE.txt(MIT), 외부 자산은 THIRD_PARTY_NOTICES.md와 개별 고지를 따릅니다.\n"
        "예제 음악은 기본 제외합니다. 경주에서 직접 사용 가능한 음악을 content/에 넣고 content/game.json의 music.stream으로 연결할 수 있습니다.\n"
        "이 프로젝트에는 웹 내보내기 템플릿과 서버를 포함하지 않습니다.\n"
    )
    print(f"생성했습니다: {destination}\nGodot에서 {destination / 'project.godot'}을 열어 실행하세요.")


if __name__ == "__main__":
    main()
