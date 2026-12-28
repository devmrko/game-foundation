"""Game profiles: the technical limits a character must fit, decided before anything is drawn.

    python tools/character/game_profile.py <profile.json>

One JSON file per game (see profiles/ and README.md). Later steps read it: sprite height and frame count
for 2D; rest pose, triangle budgets, texture size and skeleton for 3D.
"""

import json
import math
import re
import sys

SCHEMA_VERSION = 1
ENGINES = ("godot", "unity")
KINDS = ("2d", "3d")
SKELETONS = ("none", "humanoid")
REST_POSES = ("apose",)
ID_PATTERN = re.compile(r"^[a-z][a-z0-9_-]{0,39}$")


def _number(value, low, high):
    return isinstance(value, (int, float)) and not isinstance(value, bool) and math.isfinite(value) and low <= value <= high


def _whole(value, low, high):
    return isinstance(value, int) and not isinstance(value, bool) and low <= value <= high


def on_screen_px(profile):
    """Tallest the character gets on the largest supported screen, in pixels."""
    screen = profile["screen"]
    if profile["kind"] == "2d":
        return profile["sprite"]["drawn_height"] * screen["max_height"] / float(screen["design_height"])
    camera = profile["model"]["camera"]
    visible = 2 * camera["nearest_m"] * math.tan(math.radians(camera["fov_deg"]) / 2)
    return profile["model"]["height_m"] / visible * screen["max_height"]


def check(profile):
    """Returns a list of problems in Korean; empty means the profile is usable."""
    if not isinstance(profile, dict):
        return ["프로필은 JSON 객체여야 합니다."]
    errors = []

    def need(ok, message):
        if not ok:
            errors.append(message)
        return ok

    need(profile.get("schema_version") == SCHEMA_VERSION, "schema_version은 %d이어야 합니다." % SCHEMA_VERSION)
    need(ID_PATTERN.match(str(profile.get("id", ""))), "id는 영문 소문자로 시작하는 40자 이하(소문자·숫자·_·-)여야 합니다.")
    need(str(profile.get("name", "")).strip(), "name이 비어 있습니다.")
    need(profile.get("engine") in ENGINES, "engine은 %s 중 하나여야 합니다." % ", ".join(ENGINES))
    need(profile.get("kind") in KINDS, "kind는 %s 중 하나여야 합니다." % ", ".join(KINDS))
    screen = profile.get("screen")
    screen = screen if isinstance(screen, dict) else {}
    need(_whole(screen.get("max_height"), 240, 4320), "screen.max_height(지원할 가장 큰 화면 높이)는 240~4320이어야 합니다.")
    if profile.get("kind") == "2d":
        need(_whole(screen.get("design_height"), 240, 4320), "screen.design_height(게임 기준 화면 높이)는 240~4320이어야 합니다.")
        _check_sprite(profile.get("sprite"), need)
    elif profile.get("kind") == "3d":
        _check_model(profile.get("model"), need)
    if errors:
        return errors
    # Cross checks need every value above to be valid.
    px = on_screen_px(profile)
    if profile["kind"] == "2d":
        figure = profile["sprite"]["frame_px"][1] - 2 * profile["sprite"]["padding_px"]
        need(figure >= px, "프레임 속 캐릭터 높이(%dpx)가 가장 큰 화면에서 보이는 높이(%dpx)보다 작아 흐려집니다." % (figure, math.ceil(px)))
    else:
        texture = profile["model"]["texture_px"]
        need(texture >= 2 * px, "텍스처(%dpx)가 화면 속 키(%dpx)의 2배보다 작아 흐려집니다." % (texture, math.ceil(px)))
    return errors


def _check_sprite(sprite, need):
    if not need(isinstance(sprite, dict), "2d 프로필에는 sprite가 있어야 합니다."):
        return
    need(_number(sprite.get("drawn_height"), 8, 2048), "sprite.drawn_height(게임에서 그리는 높이)는 8~2048이어야 합니다.")
    frame = sprite.get("frame_px")
    need(isinstance(frame, list) and len(frame) == 2 and all(_whole(v, 16, 2048) for v in frame),
         "sprite.frame_px는 [너비, 높이](16~2048)여야 합니다.")
    need(_whole(sprite.get("padding_px"), 0, 128), "sprite.padding_px는 0~128이어야 합니다.")
    animations = sprite.get("animations")
    need(isinstance(animations, dict) and animations and all(_whole(v, 1, 64) for v in animations.values()),
         "sprite.animations는 동작 이름과 프레임 수(1~64)여야 합니다.")
    need(_number(sprite.get("max_mb"), 0.01, 100), "sprite.max_mb(캐릭터 하나의 그림 용량)는 0.01~100이어야 합니다.")


def _check_model(model, need):
    if not need(isinstance(model, dict), "3d 프로필에는 model이 있어야 합니다."):
        return
    need(_number(model.get("height_m"), 0.01, 100), "model.height_m(캐릭터 키)은 0.01~100이어야 합니다.")
    camera = model.get("camera")
    camera = camera if isinstance(camera, dict) else {}
    need(_number(camera.get("fov_deg"), 5, 150), "model.camera.fov_deg(세로 시야각)는 5~150이어야 합니다.")
    need(_number(camera.get("nearest_m"), 0.1, 10000), "model.camera.nearest_m(가장 가까운 거리)은 0.1~10000이어야 합니다.")
    need(model.get("skeleton") in SKELETONS, "model.skeleton은 %s 중 하나여야 합니다." % ", ".join(SKELETONS))
    need(model.get("rest_pose") in REST_POSES, "model.rest_pose는 %s여야 합니다." % ", ".join(REST_POSES))
    need(_whole(model.get("max_on_screen"), 1, 10000), "model.max_on_screen(동시에 보이는 수)은 1~10000이어야 합니다.")
    texture = model.get("texture_px")
    need(_whole(texture, 64, 8192) and texture & (texture - 1) == 0, "model.texture_px는 64~8192의 2의 거듭제곱이어야 합니다.")
    need(_number(model.get("max_mb"), 0.01, 1000), "model.max_mb(GLB 용량)는 0.01~1000이어야 합니다.")
    lods = model.get("lods")
    ok = isinstance(lods, list) and 1 <= len(lods) <= 8 and all(
        isinstance(l, dict) and _whole(l.get("triangles"), 4, 5000000) and _number(l.get("from_m"), 0, 10000) for l in lods)
    if need(ok, "model.lods는 {triangles, from_m} 목록(1~8개)이어야 합니다."):
        need(lods[0]["from_m"] == 0, "model.lods의 첫 단계는 from_m이 0이어야 합니다.")
        need(all(a["from_m"] < b["from_m"] and a["triangles"] > b["triangles"] for a, b in zip(lods, lods[1:])),
             "model.lods는 멀어질수록 면 수가 줄어야 합니다.")


def load(path):
    """Reads and checks a profile; raises ValueError listing every problem."""
    with open(path, encoding="utf-8") as handle:
        profile = json.load(handle)
    errors = check(profile)
    if errors:
        raise ValueError("\n".join(errors))
    return profile


def describe(profile):
    lines = ["%s (%s, %s)" % (profile["name"], profile["engine"], profile["kind"]),
             "화면 속 최대 키: %dpx (화면 높이 %d 기준)" % (math.ceil(on_screen_px(profile)), profile["screen"]["max_height"])]
    if profile["kind"] == "2d":
        sprite = profile["sprite"]
        lines.append("프레임: %dx%d, %s, 최대 %gMB" % (sprite["frame_px"][0], sprite["frame_px"][1], ", ".join(
            "%s %d장" % item for item in sprite["animations"].items()), sprite["max_mb"]))
    else:
        model = profile["model"]
        lines.append("면 수: " + ", ".join("%gm부터 %d" % (l["from_m"], l["triangles"]) for l in model["lods"]))
        lines.append("동시에 %d명일 때 최대 면 수: %d" % (model["max_on_screen"], model["max_on_screen"] * model["lods"][0]["triangles"]))
        lines.append("텍스처 %dpx, 뼈대 %s, 쉬는 자세 %s, 최대 %gMB" % (
            model["texture_px"], model["skeleton"], model["rest_pose"], model["max_mb"]))
    return "\n".join(lines)


def main(argv=None):
    args = sys.argv[1:] if argv is None else argv
    if len(args) != 1:
        print("사용법: game_profile.py <profile.json>", file=sys.stderr)
        return 2
    try:
        print(describe(load(args[0])))
    except (OSError, ValueError) as error:
        print("오류: %s" % error, file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
        sys.stderr.reconfigure(encoding="utf-8")
    sys.exit(main())
