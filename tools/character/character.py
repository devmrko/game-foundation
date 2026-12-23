"""Character definitions shared by Godot, Unity and Studio: check them and build image prompts.

    python tools/character/character.py check  <definition.json>
    python tools/character/character.py prompt <definition.json> [--pose standing]

A definition is engine-free JSON (see README.md). Generation refuses definitions whose look has not
been confirmed by a person ("confirmed": true), because unconfirmed looks were the main cause of
thrown-away images in earlier work (docs/design/0042-character-creation.md).
"""

import argparse
import json
import re
import sys

SCHEMA_VERSION = 1
KINDS = ("person", "animal", "creature", "object")
VIEWS = {
    "front": "front view, facing the viewer",
    "side": "strict side profile facing RIGHT",
    "three_quarter": "three-quarter view facing slightly right",
}
POSES = {
    "standing": "standing still in a relaxed neutral pose, arms at the sides",
    "running": "running mid-stride, one leg forward and the opposite arm forward",
    "portrait": "head and shoulders portrait",
    "apose": "standing straight in an A-pose, arms straight and angled 30 degrees away from the body, legs slightly apart",
}
# Source images for image-to-3D: outlines and flat paint get baked into the texture as stains, so the 3D
# source is drawn as a smooth render instead of the definition's 2D style.
RENDER_STYLE = ("stylized 3D game character render, smooth clean surfaces, soft even studio lighting, "
                "NO outlines, NO ink lines, NO hatching, NO painted texture strokes")
LOOK_FIELDS = ("body", "outfit", "hair")
ID_PATTERN = re.compile(r"^[a-z][a-z0-9_-]{0,39}$")
COLOR_PATTERN = re.compile(r"^#[0-9a-fA-F]{6}$")


def check(definition):
    """Returns a list of problems in Korean; empty means the definition is usable."""
    errors = []
    if not isinstance(definition, dict):
        return ["정의는 JSON 객체여야 합니다."]
    if definition.get("schema_version") != SCHEMA_VERSION:
        errors.append("schema_version은 %d이어야 합니다." % SCHEMA_VERSION)
    if not ID_PATTERN.match(str(definition.get("id", ""))):
        errors.append("id는 영문 소문자로 시작하는 40자 이하(소문자·숫자·_·-)여야 합니다.")
    if not str(definition.get("name", "")).strip():
        errors.append("name이 비어 있습니다.")
    if definition.get("kind") not in KINDS:
        errors.append("kind는 %s 중 하나여야 합니다." % ", ".join(KINDS))
    if definition.get("view", "front") not in VIEWS:
        errors.append("view는 %s 중 하나여야 합니다." % ", ".join(VIEWS))
    if not str(definition.get("style", "")).strip():
        errors.append("style(그림체 문장)이 비어 있습니다.")
    if not str(definition.get("summary_ko", "")).strip():
        errors.append("summary_ko(사람이 확인할 한국어 외형 설명)가 비어 있습니다.")
    look = definition.get("look")
    if not isinstance(look, dict):
        errors.append("look이 없습니다.")
        look = {}
    for field in LOOK_FIELDS:
        if field in look and not isinstance(look[field], str):
            errors.append("look.%s는 문장이어야 합니다." % field)
    if not any(str(look.get(f, "")).strip() for f in LOOK_FIELDS):
        errors.append("look에 body, outfit, hair 중 하나 이상은 있어야 합니다.")
    accessories = look.get("accessories", [])
    if not isinstance(accessories, list) or not all(isinstance(a, str) for a in accessories):
        errors.append("look.accessories는 문장 목록이어야 합니다(없으면 빈 목록).")
    palette = definition.get("palette", [])
    if not isinstance(palette, list) or not all(isinstance(c, str) and COLOR_PATTERN.match(c) for c in palette):
        errors.append("palette는 #RRGGBB 목록이어야 합니다.")
    if not isinstance(definition.get("confirmed", False), bool):
        errors.append("confirmed는 true 또는 false여야 합니다.")
    return errors


def prompt(definition, pose="standing"):
    """One image prompt for a single isolated figure on a plain background (easy to cut out)."""
    if pose not in POSES:
        raise ValueError("pose는 %s 중 하나여야 합니다." % ", ".join(POSES))
    look = definition.get("look", {})
    kind = definition["kind"]
    lines = [
        "EXACTLY ONE %s, full body, %s, %s. Never draw a second copy." % (
            kind, VIEWS[definition.get("view", "front")], POSES[pose]),
    ]
    if pose == "portrait":
        lines[0] = "EXACTLY ONE %s, %s, %s." % (kind, POSES[pose], VIEWS[definition.get("view", "front")])
    for field in LOOK_FIELDS:
        value = str(look.get(field, "")).strip()
        if value:
            lines.append("%s: %s." % (field.capitalize(), value.rstrip(".")))
    accessories = [a.strip() for a in look.get("accessories", []) if a.strip()]
    lines.append("Accessories: %s." % ", ".join(accessories) if accessories else "NO accessories, NO jewelry, NO headband.")
    palette = definition.get("palette", [])
    if palette:
        lines.append("Main colors: %s." % ", ".join(palette))
    lines.append("Style: %s." % str(definition["style"]).strip().rstrip("."))
    lines.append("Plain flat light gray background, no scenery, no text, no logo, no frame, whole figure inside the image.")
    return " ".join(lines)


def load(path):
    with open(path, encoding="utf-8") as handle:
        return json.load(handle)


SIZES = {"standing": (768, 1024), "running": (1024, 1024), "portrait": (1024, 1024), "apose": (768, 1024)}


def generate(definition, out_dir, pose="standing", count=3, seed=None, height=256,
             base_url="http://127.0.0.1:8188", view=None, style=None):
    """Makes count candidates with the local ComfyUI: raw image, cut-out sprite, contact sheet, provenance."""
    import datetime
    import os
    import random

    import comfy
    import imaging

    if not definition.get("confirmed"):
        raise ValueError("외형이 확인되지 않았습니다. summary_ko를 사람에게 확인받고 confirmed를 true로 바꾼 뒤 생성합니다.")
    client = comfy.ComfyClient(base_url)
    if not client.available():
        raise ValueError("ComfyUI(%s)가 응답하지 않습니다. run_nvidia_gpu.bat로 먼저 켭니다." % base_url)
    os.makedirs(out_dir, exist_ok=True)
    if view:
        definition = dict(definition, view=view)
    if style:
        definition = dict(definition, style=RENDER_STYLE if style == "render" else style)
    text = prompt(definition, pose)
    width, image_height = SIZES[pose]
    start = seed if seed is not None else random.randrange(1, 2 ** 31)
    records, sprites, labels = [], [], []
    for i in range(count):
        current = start + i
        stem = "%s-%s-%d" % (definition["id"], pose, current)
        raw_path = os.path.join(out_dir, stem + "-raw.png")
        sprite_path = os.path.join(out_dir, stem + ".png")
        began = datetime.datetime.now()
        with open(raw_path, "wb") as handle:
            handle.write(client.generate(text, width, image_height, current))
        seconds = (datetime.datetime.now() - began).total_seconds()
        from PIL import Image
        imaging.fit(imaging.cut_out(Image.open(raw_path)), height).save(sprite_path)
        records.append({"seed": current, "raw": os.path.basename(raw_path), "sprite": os.path.basename(sprite_path),
                        "seconds": round(seconds, 1)})
        sprites.append(sprite_path)
        labels.append("%d  seed %d" % (i + 1, current))
        print("후보 %d/%d: %s (%.1f초)" % (i + 1, count, sprite_path, seconds))
    sheet = imaging.contact_sheet(sprites, labels, os.path.join(out_dir, "%s-%s-sheet.png" % (definition["id"], pose)))
    provenance = {
        "created": datetime.date.today().isoformat(),
        "method": "local ComfyUI, Krea 2 Turbo (%s, 8 steps)" % comfy.MODEL,
        "license": "Krea 2 Community License",
        "character": definition["id"], "pose": pose, "prompt": text,
        "size": [width, image_height], "candidates": records, "chosen": None,
    }
    with open(os.path.join(out_dir, "%s-%s-provenance.json" % (definition["id"], pose)), "w", encoding="utf-8") as handle:
        json.dump(provenance, handle, ensure_ascii=False, indent=2)
    print("모아 보기: " + sheet)
    return provenance


def main(argv=None):
    parser = argparse.ArgumentParser(description="캐릭터 정의 검사와 이미지 지시문 만들기")
    sub = parser.add_subparsers(dest="command")
    for name in ("check", "prompt", "generate"):
        command = sub.add_parser(name)
        command.add_argument("definition")
        if name != "check":
            command.add_argument("--pose", default="standing", choices=sorted(POSES))
        if name == "generate":
            command.add_argument("--out", required=True)
            command.add_argument("--count", type=int, default=3)
            command.add_argument("--seed", type=int)
            command.add_argument("--height", type=int, default=256)
            command.add_argument("--comfy", default="http://127.0.0.1:8188")
            command.add_argument("--style", help="정의의 style 대신 쓸 문장. render는 3D 변환용 매끈한 렌더 그림체")
            command.add_argument("--view", choices=sorted(VIEWS), help="정의의 view 대신 쓸 시점(3D 원본은 front나 three_quarter)")
    args = parser.parse_args(argv)
    if not args.command:
        parser.print_help()
        return 2
    definition = load(args.definition)
    errors = check(definition)
    if errors:
        for error in errors:
            print("오류: " + error, file=sys.stderr)
        return 1
    if args.command == "check":
        print("통과: %s (%s), 외형 확인 %s" % (definition["name"], definition["id"],
                                         "됨" if definition.get("confirmed") else "안 됨"))
    elif args.command == "prompt":
        print(prompt(definition, args.pose))
    else:
        try:
            generate(definition, args.out, args.pose, args.count, args.seed, args.height, args.comfy, args.view, args.style)
        except Exception as error:
            print("오류: %s" % error, file=sys.stderr)
            return 1
    return 0


if __name__ == "__main__":
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
        sys.stderr.reconfigure(encoding="utf-8")
    sys.exit(main())
