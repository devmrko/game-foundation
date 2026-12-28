"""Model sheet + generated GLB -> game-ready GLB, in steps that can be rerun one at a time.

    python tools/character/model.py build <definition.json> --profile <profile.json> --sheet <sheet raw.png>
        --model <model-8000.glb> --clip Idle=Idle.fbx --clip Walk=Walking.fbx --out <folder>
    python tools/character/model.py check <character.glb> --profile <profile.json>

Steps: paint (colours and face from the sheet) -> rig -> motion -> toon -> finish. Each writes NN-step.glb in --out;
--from STEP restarts there. finish puts the soles at the origin, scales to metres and writes <id>.json with the travel
speed of every clip, so engines need no per-character numbers.
"""

import argparse
import json
import os
import sys

import numpy as np

import character
import comfy
import game_profile
import glb
import rig

STEPS = ("paint", "rig", "motion", "toon", "finish")
COMFY_ROOT = comfy.comfy_root()
TEST_POSES = {
    "팔 내리기": {"LeftArm": ("z", -38), "RightArm": ("z", 38)},
    "팔꿈치 130도": {"LeftForeArm": ("x", -130), "RightForeArm": ("x", -130)},
    "무릎 130도": {"LeftUpLeg": ("x", -90), "LeftLeg": ("x", 130)},
}


def ground(model, height_m):
    """Soles at the origin, height in metres: one node above everything, so skinned parts move with it."""
    low, tall = model.positions[:, 1].min(), np.ptp(model.positions[:, 1])
    scale = height_m / tall
    scene = model.json["scenes"][model.json.get("scene", 0)]
    model.json["nodes"].append({"name": "character", "children": scene["nodes"], "scale": [scale] * 3,
                                "translation": [0, -low * scale, 0]})
    scene["nodes"] = [len(model.json["nodes"]) - 1]
    return scale


def root_transform(model):
    scene = model.json["scenes"][model.json.get("scene", 0)]
    node = model.json["nodes"][scene["nodes"][0]]
    if len(scene["nodes"]) != 1 or node.get("name") != "character":
        return None
    return node["scale"][0], node["translation"][1]


def check(path, profile):
    """Problems that reached the game before, found without opening an engine. Empty means usable."""
    problems = []
    limits = profile["model"]
    model = glb.Glb(path)
    size = os.path.getsize(path) / 1e6
    if size > limits["max_mb"]:
        problems.append("파일이 %.2fMB로 한도 %gMB를 넘습니다." % (size, limits["max_mb"]))
    if len(model.faces) > limits["lods"][0]["triangles"]:
        problems.append("면이 %d개로 한도 %d개를 넘습니다." % (len(model.faces), limits["lods"][0]["triangles"]))
    side = max(model.texture().shape[:2])
    if side > limits["texture_px"]:
        problems.append("텍스처가 %dpx로 한도 %dpx를 넘습니다. 게임 안 용량이 커집니다." % (side, limits["texture_px"]))
    if len(model.json["images"]) > 1:
        problems.append("쓰지 않는 표면 그림이 %d장 들어 있습니다." % (len(model.json["images"]) - 1))
    placed = root_transform(model)
    if not placed:
        problems.append("원점과 크기를 맞추지 않았습니다(finish 단계). 게임에서 땅에 묻힙니다.")
    else:
        scale, lift = placed
        sole, tall = model.positions[:, 1].min() * scale + lift, np.ptp(model.positions[:, 1]) * scale
        if abs(sole) > .005:
            problems.append("발바닥이 땅에서 %.1fcm 떨어져 있습니다." % (sole * 100))
        if abs(tall - limits["height_m"]) > .01:
            problems.append("키가 %.2fm로 프로필의 %.2fm와 다릅니다." % (tall, limits["height_m"]))
    if limits["skeleton"] == "none":
        return problems
    if not model.json.get("skins"):
        return problems + ["뼈대가 없습니다."]
    try:
        skinned = rig.Skinned(model)
    except ValueError as error:
        return problems + [str(error)]
    if np.abs(skinned.weight.sum(1) - 1).max() > .02:
        problems.append("뼈 영향의 합이 1이 아닌 점이 있습니다.")
    if np.abs(skinned.deform() - model.positions).max() > .002 * np.ptp(model.positions[:, 1]):
        problems.append("쉬는 자세에서 모양이 어긋납니다.")
    for name, turns in TEST_POSES.items():
        most, count = rig.stretch(skinned, {b: rig.rotation(*t) for b, t in turns.items()})
        if most > 6 or count > len(model.faces) * .01:
            problems.append("%s 자세에서 표면이 찢어집니다(최대 %.1f배, %d곳)." % (name, most, count))
    if not model.json.get("animations"):
        problems.append("동작이 없습니다.")
    return problems


def check_clips(measured, height_m):
    """Problems of measured clips; speeds are metres per second."""
    problems = []
    for name, m in measured.items():
        if m["loop_gap_deg"] > 5:
            problems.append("%s: 반복할 때 %.0f도 튑니다." % (name, m["loop_gap_deg"]))
        # A walk may slip a little; at high speed 3% of the speed is not visible.
        if m["slide"] > max(.1 * height_m, .03 * abs(m["speed"])):
            problems.append("%s: 발이 초당 %.2fm 미끄러집니다." % (name, m["slide"]))
        if abs(m["sole_low"]) > .005 * height_m:
            problems.append("%s: 가장 낮은 순간에도 발이 땅에서 %.1fcm 떨어집니다." % (name, m["sole_low"] * 100))
    return problems


def build(definition, profile, sheet_path, model_path, clips, out, start="paint", comfy_root=COMFY_ROOT,
          base_url="http://127.0.0.1:8188", report=print):
    from PIL import Image

    import exaggerate
    import face_paint
    import motion
    import toon

    if not definition.get("confirmed"):
        raise ValueError("외형이 확인되지 않았습니다(confirmed).")
    if not definition.get("parts"):
        raise ValueError("정의에 parts(부위별 색과 위치)가 없습니다.")
    os.makedirs(out, exist_ok=True)
    paths = {s: os.path.join(out, "%02d-%s.glb" % (i + 1, s)) for i, s in enumerate(STEPS)}
    facts_path = os.path.join(out, "facts.json")
    facts = character.load(facts_path) if os.path.exists(facts_path) else {}
    todo = STEPS[STEPS.index(start):]

    def keep():
        with open(facts_path, "w", encoding="utf-8") as handle:
            json.dump(facts, handle, ensure_ascii=False, indent=1)

    if "paint" in todo:
        report("1/5 원화의 색과 얼굴 입히기")
        sheet = Image.open(sheet_path).convert("RGB")
        model = glb.Glb(model_path)
        before = model.texture(face_paint.SIZE)
        colours = face_paint.Parts({n: p["colour"] for n, p in definition["parts"].items()})
        texture, found = face_paint.repaint(model, sheet, colours, comfy_root, report,
                                            {n: p.get("where") for n, p in definition["parts"].items()})
        facts["paint"] = found
        face_paint.compare((model, before), texture, sheet, os.path.join(out, "face-compare.png"))
        model.set_texture(texture)
        model.save(paths["paint"])
        keep()
    if "rig" in todo:
        report("2/5 뼈대 넣기")
        rig.make(paths["paint"], paths["rig"], comfy_root, base_url)
        held = [i for i, p in enumerate(definition["parts"].values()) if p.get("trunk")]
        if held:
            model = glb.Glb(paths["rig"])
            mine = np.zeros(len(model.positions), bool)
            mine[model.faces[np.isin(toon.face_parts(model, definition["parts"]), held)]] = True
            rig.hold_to_trunk(rig.Skinned(model), mine).model.save(paths["rig"])
    if "motion" in todo:
        report("3/5 동작 옮기기")
        skinned = rig.Skinned(glb.Glb(paths["rig"]))
        moved = {name: motion.steady(skinned, motion.retarget(skinned, path, definition.get("arms_out", 0)))
                 for name, path in clips.items()}
        facts["clips"] = {name: motion.measure(skinned, clip) for name, clip in moved.items()}
        motion.attach(skinned, moved)
        skinned.model.save(paths["motion"])
        keep()
    if "toon" in todo:
        report("4/5 만화풍 표면")
        model = glb.Glb(paths["motion"])
        model.set_texture(toon.clean(model, definition["parts"], facts["paint"]["face"], definition.get("detail", 0)), quality=95)
        exaggerate.apply(model, definition, facts["paint"]["face"])
        model.save(paths["toon"])
    report("5/5 크기와 원점 맞추기, 검사")
    model = glb.Glb(paths["toon"])
    limit = profile["model"]["texture_px"]
    if model.texture().shape[0] > limit:
        model.set_texture(model.texture(limit))
    scale = ground(model, profile["model"]["height_m"])
    final = os.path.join(out, definition["id"] + ".glb")
    model.save(final)
    metres = {name: dict(m, **{k: m[k] * scale for k in ("speed", "slide", "sole_low", "sole_high")})
              for name, m in facts["clips"].items()}
    problems = check(final, profile) + check_clips(metres, profile["model"]["height_m"])
    with open(os.path.join(out, definition["id"] + ".json"), "w", encoding="utf-8") as handle:
        json.dump({"id": definition["id"], "profile": profile["id"], "height_m": profile["model"]["height_m"],
                   "clips": {n: {"travel_speed": round(m["speed"], 3), "seconds": round(m["seconds"], 3)} for n, m in metres.items()},
                   "problems": problems}, handle, ensure_ascii=False, indent=2)
    return final, metres, problems


def main(argv=None):
    parser = argparse.ArgumentParser(description="승인된 시트와 3D 모델로 게임용 캐릭터 만들기")
    sub = parser.add_subparsers(dest="command", required=True)
    make = sub.add_parser("build")
    make.add_argument("definition")
    make.add_argument("--profile", required=True)
    make.add_argument("--sheet", required=True, help="승인된 시트의 raw.png")
    make.add_argument("--model", required=True, help="comfy3d.py가 만든 GLB")
    make.add_argument("--clip", action="append", default=[], help="이름=동작.fbx (Mixamo, T자세). 여러 번 씀")
    make.add_argument("--out", required=True)
    make.add_argument("--from", dest="start", choices=STEPS, default="paint")
    make.add_argument("--comfy-root", default=COMFY_ROOT)
    make.add_argument("--comfy", default="http://127.0.0.1:8188")
    look = sub.add_parser("check")
    look.add_argument("model")
    look.add_argument("--profile", required=True)
    args = parser.parse_args(argv)
    try:
        profile = game_profile.load(args.profile)
        if profile["kind"] != "3d":
            raise ValueError("3d 프로필이 필요합니다.")
        if args.command == "check":
            problems = check(args.model, profile)
        else:
            definition = character.load(args.definition)
            errors = character.check(definition)
            if errors:
                raise ValueError("\n".join(errors))
            clips = dict(c.split("=", 1) for c in args.clip)
            if not clips:
                raise ValueError("--clip 이름=파일.fbx가 하나 이상 필요합니다.")
            final, metres, problems = build(definition, profile, args.sheet, args.model, clips, args.out, args.start,
                                            args.comfy_root, args.comfy)
            print("완성: %s (%.2fMB)" % (final, os.path.getsize(final) / 1e6))
            for name, m in metres.items():
                print("  %s: 이동 속도 %.2fm/s, 미끄러짐 %.2fm/s" % (name, m["speed"], m["slide"]))
    except (OSError, ValueError, RuntimeError) as error:
        print("오류: %s" % error, file=sys.stderr)
        return 1
    for problem in problems:
        print("점검: " + problem)
    print("검사 통과" if not problems else "문제 %d건" % len(problems))
    return 1 if problems else 0


if __name__ == "__main__":
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
        sys.stderr.reconfigure(encoding="utf-8")
    sys.exit(main())
