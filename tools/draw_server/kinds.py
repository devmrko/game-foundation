"""What the drawing server can make: checks one request and turns it into tool commands.

Every kind returns a list of steps, (label, command, timeout seconds). A command may be a function that is
called when the step starts, for steps that need the files of the step before. Tools run as separate
programs with argument lists, never through a shell.
"""

import json
import os
import random
import re
import sys

from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
TOOLS = os.path.dirname(HERE)
CHARACTER = os.path.join(TOOLS, "character")
if CHARACTER not in sys.path:
    sys.path.insert(0, CHARACTER)
import character  # noqa: E402
import game_profile  # noqa: E402

NAME = re.compile(r"^[a-z][a-z0-9_-]{0,39}$")
CLIPS = {"Idle": "Idle.fbx", "Walk": "Walking.fbx", "Run": "Running.fbx"}


class BadRequest(Exception):
    pass


def need(ok, message):
    if not ok:
        raise BadRequest(message)


def whole(request, key, low, high, default=None):
    value = request.get(key, default)
    if value is None:
        return None
    need(isinstance(value, int) and not isinstance(value, bool) and low <= value <= high,
         "%s는 %d~%d 사이의 정수여야 합니다." % (key, low, high))
    return value


def only(request, *allowed):
    extra = sorted(set(request) - set(allowed) - {"kind"})
    need(not extra, "모르는 항목입니다: %s. 쓸 수 있는 항목: %s" % (", ".join(extra), ", ".join(allowed)))


def store(folder, name, value):
    path = os.path.join(folder, name)
    with open(path, "w", encoding="utf-8") as handle:
        json.dump(value, handle, ensure_ascii=False, indent=1)
    return path


class Job:
    """Folders of one job and the settings shared by all of them."""

    def __init__(self, folder, settings, find_file):
        self.inputs = os.path.join(folder, "in")
        self.out = os.path.join(folder, "out")
        self.work = os.path.join(folder, "work")
        self.settings = settings
        self.find_file = find_file  # "upload:ID" or "job:ID/name" -> path, or None

    def tool(self, *parts):
        return [self.settings["python"]] + list(parts)

    def file(self, request, key, suffix):
        ref = request.get(key)
        need(isinstance(ref, str), "%s에는 upload:번호 또는 job:번호/파일이름을 적습니다." % key)
        path = self.find_file(ref)
        need(path, "%s 파일을 찾을 수 없습니다: %s" % (key, ref[:100]))
        need(path.lower().endswith(suffix), "%s는 %s 파일이어야 합니다." % (key, suffix))
        return path


def definition(job, request, need_parts=False):
    value = request.get("definition")
    errors = character.check(value)
    need(not errors, "\n".join(errors))
    need(value.get("confirmed"), "외형이 확인되지 않았습니다. summary_ko를 사람이 확인한 뒤 confirmed를 true로 보냅니다.")
    need(not need_parts or value.get("parts"), "3D 완성에는 정의에 parts(부위별 색과 위치)가 있어야 합니다.")
    return store(job.inputs, "definition.json", value)


def profile(job, request, kind=None, default=None):
    value = request.get("profile", default)
    if value is None:
        return None, None
    if isinstance(value, str):
        need(NAME.match(value), "profile 이름이 올바르지 않습니다.")
        path = os.path.join(CHARACTER, "profiles", value + ".json")
        need(os.path.exists(path), "없는 profile입니다: %s" % value)
        value = character.load(path)
    errors = game_profile.check(value)
    need(not errors, "\n".join(errors))
    need(kind is None or value["kind"] == kind, "%s 프로필이 필요합니다." % kind)
    return store(job.inputs, "profile.json", value), value


def _picture(job, request, name, prompt, cutout, **more):
    cutout = request.get("cutout", cutout)
    need(isinstance(cutout, bool), "cutout은 true 또는 false여야 합니다.")
    spec = store(job.inputs, "picture.json", {
        **more, "name": name, "prompt": prompt, "cutout": cutout,
        "size": whole(request, "size", 16, 2048), "count": whole(request, "count", 1, 4, 1),
        "seed": whole(request, "seed", 0, 2 ** 31 - 10, random.randrange(1, 2 ** 31 - 10))})
    return [("그림", job.tool(os.path.join(HERE, "picture.py"), spec, job.out, "--comfy", job.settings["comfy"]), 1800)]


def _words(request, name):
    text, name = request.get("prompt"), request.get("name", name)
    need(isinstance(text, str) and 0 < len(text.strip()) <= 8000, "prompt(그림 설명)가 필요합니다. 8000자까지 됩니다.")
    need(isinstance(name, str) and NAME.match(name), "name은 영문 소문자로 시작하는 40자 이하의 이름입니다.")
    return text, name


def draw_image(job, request):
    """Default. Any picture from a prompt: the original, and on request a cut-out and a smaller copy."""
    only(request, "prompt", "name", "w", "h", "count", "seed", "cutout", "size", "backdrop")
    text, name = _words(request, "image")
    width, height = whole(request, "w", 256, 2048, 1024), whole(request, "h", 256, 2048, 1024)
    need(width % 16 == 0 and height % 16 == 0, "w와 h는 16의 배수여야 합니다.")
    backdrop = request.get("backdrop", "light")
    need(isinstance(backdrop, str) and backdrop in character.BACKDROPS, "backdrop은 light 또는 dark여야 합니다.")
    if request.get("cutout") is True:  # the cut-out removes one flat colour, so ask for one
        text += " Plain flat %s background, no scenery, no shadows, whole subject inside the image." % character.BACKDROPS[backdrop]
    return _picture(job, request, name, text, False, w=width, h=height)


def _picture_size(path, key):
    try:
        with Image.open(path) as image:
            size = image.size
    except Exception:
        raise BadRequest("%s 그림을 읽을 수 없습니다." % key)
    need(64 <= min(size) and max(size) <= 4096, "%s는 한 변이 64~4096픽셀이어야 합니다." % key)
    return size


def edit_image(job, request):
    """Redraws a given picture: all of it, or only the marked part (every other pixel stays the same)."""
    only(request, "image", "prompt", "strength", "region", "mask", "name", "count", "seed", "cutout", "size")
    text, name = _words(request, "edit")
    path = job.file(request, "image", ".png")
    width, height = _picture_size(path, "image")
    region, mask = request.get("region"), None
    need(region is None or request.get("mask") is None, "region과 mask 중 하나만 적습니다.")
    if region is not None:
        need(isinstance(region, list) and 1 <= len(region) <= 20, "region은 [왼쪽, 위, 너비, 높이] 칸의 목록입니다(1~20개).")
        for box in region:
            need(isinstance(box, list) and len(box) == 4 and all(type(n) is int for n in box), "region의 칸은 정수 4개 [왼쪽, 위, 너비, 높이]입니다.")
            x, y, w, h = box
            need(x >= 0 and y >= 0 and w >= 8 and h >= 8 and x + w <= width and y + h <= height,
                 "region의 칸은 8픽셀 이상이고 그림(%dx%d) 안에 있어야 합니다: %s" % (width, height, box))
    if request.get("mask") is not None:
        mask = job.file(request, "mask", ".png")
        need(_picture_size(mask, "mask") == (width, height), "mask는 그림과 같은 크기(%dx%d)여야 합니다." % (width, height))
    strength = request.get("strength", .55 if region or mask else .5)
    need(type(strength) in (int, float) and .1 <= strength <= 1, "strength는 0.1~1 사이의 수입니다.")
    return _picture(job, request, name, text, False, image=path, strength=strength, region=region, mask=mask)


def draw_character(job, request):
    """Pictures of one defined character (a pose or the four-view sheet): the original and a cut-out."""
    only(request, "definition", "pose", "count", "seed", "view", "style", "cutout", "size")
    pose = request.get("pose", "standing")
    need(pose == "sheet" or pose in character.POSES, "pose는 %s, sheet 중 하나여야 합니다." % ", ".join(character.POSES))
    definition(job, request)
    about = dict(request["definition"])
    if request.get("view") is not None:
        need(request["view"] in list(character.VIEWS), "view는 %s 중 하나여야 합니다." % ", ".join(character.VIEWS))
        about["view"] = request["view"]
    if request.get("style") is not None:
        need(isinstance(request["style"], str) and 0 < len(request["style"]) <= 1000, "style은 1000자 이하의 문장입니다.")
        about["style"] = character.RENDER_STYLE if request["style"] == "render" else request["style"]
    return _picture(job, request, "%s-%s" % (about["id"], pose), character.prompt(about, pose),
                    True, w=character.SIZES[pose][0], h=character.SIZES[pose][1])


def draw_scenery(job, request):
    """For games: seamless ground tiles, cut-out props, backgrounds."""
    only(request, "style", "items")
    items = request.get("items")
    need(isinstance(request.get("style"), str) and 0 < len(request["style"]) <= 1000, "style(그림체 문장)이 필요합니다.")
    need(isinstance(items, list) and 1 <= len(items) <= 12, "items는 1~12개여야 합니다.")
    seen = set()
    for item in items:
        need(isinstance(item, dict), "items에는 객체를 적습니다.")
        need(set(item) <= {"id", "kind", "size", "seed", "w", "h", "look"}, "items에 모르는 항목이 있습니다.")
        name = item.get("id")
        need(isinstance(name, str) and NAME.match(name) and name not in seen, "items의 id는 서로 다른 영문 소문자 이름이어야 합니다.")
        seen.add(name)
        need(item.get("kind") in ("tile", "prop", "cover"), "items의 kind는 tile, prop, cover 중 하나여야 합니다.")
        need(isinstance(item.get("look"), str) and 0 < len(item["look"]) <= 2000, "items의 look(영어 설명)이 필요합니다.")
        whole(item, "size", 16, 2048, 512)
        item.setdefault("size", 512)
        whole(item, "seed", 0, 2 ** 31 - 1, 1)
        for side in ("w", "h"):
            need(whole(item, side, 256, 2048, 1024) % 16 == 0, "w와 h는 16의 배수여야 합니다.")
    spec = store(job.inputs, "scenery.json", {"style": request["style"], "items": items})
    return [("배경 그림", job.tool(os.path.join(TOOLS, "scenery", "scenery.py"), spec, job.work, job.out,
                               "--comfy", job.settings["comfy"]), 1800)]


def _to_3d(job, sheet, single, triangles, texture, seed, out):
    command = job.tool(os.path.join(CHARACTER, "comfy3d.py"), sheet, "--out", out, "--seed", str(seed),
                       "--triangles", str(triangles), "--texture", str(texture),
                       "--comfy", job.settings["comfy"], "--comfy-root", job.settings["comfy_root"])
    return command + ([] if single else ["--sheet"])


def make_model(job, request):
    """For games: textured GLB (no skeleton) from a model sheet or one picture."""
    only(request, "image", "source", "triangles", "texture", "seed")
    source = request.get("source", "sheet")
    need(source in ("sheet", "single"), "source는 sheet 또는 single이어야 합니다.")
    texture = whole(request, "texture", 256, 4096, 1024)
    need(texture & (texture - 1) == 0, "texture는 2의 거듭제곱이어야 합니다.")
    return [("3D 모델", _to_3d(job, job.file(request, "image", ".png"), source == "single",
                             whole(request, "triangles", 500, 700000, 8000), texture,
                             whole(request, "seed", 0, 2 ** 31 - 100, 42), job.out), 2400)]


def _clips(job, request):
    names = request.get("clips", ["Idle", "Walk", "Run"])
    need(isinstance(names, list) and names and all(isinstance(n, str) and n in CLIPS for n in names),
         "clips는 %s 중에서 고릅니다." % ", ".join(CLIPS))
    found = []
    for name in names:
        path = os.path.join(job.settings["clips"], CLIPS[name])
        need(os.path.exists(path), "서버에 %s 동작 파일이 없습니다." % name)
        found += ["--clip", "%s=%s" % (name, path)]
    return found


def _finish(job, definition_path, profile_path, sheet, model, clips):
    return job.tool(os.path.join(CHARACTER, "model.py"), "build", definition_path, "--profile", profile_path,
                    "--sheet", sheet, "--model", model, "--out", job.out,
                    "--comfy", job.settings["comfy"], "--comfy-root", job.settings["comfy_root"]) + clips


def finish_model(job, request):
    """For games: face, skeleton, moves and cartoon surface on a model made before."""
    only(request, "definition", "profile", "sheet", "model", "clips")
    path, _ = profile(job, request, "3d", "derby")
    return [("얼굴·뼈대·동작", _finish(job, definition(job, request, True), path, job.file(request, "sheet", ".png"),
                                  job.file(request, "model", ".glb"), _clips(job, request)), 2400)]


def make_character_3d(job, request):
    """For games: everything from the definition to the animated GLB. Uses the first sheet that passes the automatic check."""
    only(request, "definition", "profile", "seed", "count", "clips")
    path, value = profile(job, request, "3d", "derby")
    about = definition(job, request, True)
    clips = _clips(job, request)
    name = request["definition"]["id"]
    count = whole(request, "count", 1, 4, 2)
    seed = whole(request, "seed", 0, 2 ** 31 - 100)
    sheets = job.tool(os.path.join(CHARACTER, "character.py"), "generate", about, "--out", job.out, "--pose", "sheet",
                      "--count", str(count), "--profile", path, "--comfy", job.settings["comfy"])
    sheets += ["--seed", str(seed)] if seed is not None else []
    triangles = value["model"]["lods"][0]["triangles"]

    def chosen():
        record = character.load(os.path.join(job.out, "%s-sheet-provenance.json" % name))
        good = [c for c in record["candidates"] if not c.get("problems")]
        need(good, "기준 시트가 자동 점검을 통과하지 못했습니다. seed를 바꾸거나 count를 늘려 다시 요청합니다.")
        return os.path.join(job.out, good[0]["raw"])

    return [("기준 시트", sheets, 1800),
            ("3D 모델", lambda: _to_3d(job, chosen(), False, triangles, value["model"]["texture_px"], 42, job.work), 2400),
            ("얼굴·뼈대·동작", lambda: _finish(job, about, path, chosen(),
                                         os.path.join(job.work, "model-%d.glb" % triangles), clips), 2400)]


KINDS = {"image": draw_image, "edit": edit_image, "character": draw_character, "scenery": draw_scenery, "model": make_model, "finish": finish_model,
         "character3d": make_character_3d}
