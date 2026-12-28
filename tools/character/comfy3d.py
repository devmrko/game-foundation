"""Image -> textured 3D model (GLB) with the local ComfyUI's TRELLIS.2 / Pixal3D template.

    python tools/character/comfy3d.py <image.png> --out <folder> [--seed 42]

The graph is ComfyUI's bundled template "3d_pixal3d_trellis2_image_to_model" (comfyui_workflow_templates
0.11.130). Templates are saved in the editor format (nodes + links); to_api() turns any such template into the
API format using /object_info for input names, so other templates can be run the same way.
Model files (models/...): background_removal/birefnet, geometry_estimation/moge_2_vitl_normal_fp16,
vae/trellis_2_{shape,texture}_vae_bf16, clip_vision/dino_v3_L_naf_fp32,
diffusion_models/trellis_2_int8_convrot and pixal3d_int8_convrot (huggingface.co/Comfy-Org).
"""

import argparse
import glob
import json
import os
import shutil
import sys
import time
import urllib.request
import uuid

from comfy import comfy_root

TEMPLATE = "3d_pixal3d_trellis2_image_to_model.json"
SHEET_TEMPLATE = "3d_pixal3d_multi_views.json"  # needs diffusion_models/pixal3d_multiview_int8_convrot
# Crop node for each cell of character.SHEET_VIEWS (front, faces_right, back, faces_left). The node's "left"
# input (341) takes the side that faces the LEFT edge; the other way round, the front gets painted on the back.
SHEET_CROPS = ("338", "345", "342", "341")
SEED_CONTROLS = {"fixed", "randomize", "increment", "decrement"}
SKIP_TYPES = {"MarkdownNote", "Note", "Preview3DAdvanced", "Preview3D"}


def find_template(root, name=TEMPLATE):
    pattern = os.path.join(root, "python_embeded", "Lib", "site-packages", "comfyui_workflow_templates_json",
                           "templates", name)
    found = glob.glob(pattern)
    if not found:
        raise FileNotFoundError("템플릿을 찾지 못했습니다: " + pattern)
    with open(found[0], encoding="utf-8") as handle:
        return json.load(handle)


def to_api(template, object_info, keep_outputs):
    """Editor-format template -> API prompt, keeping only the ancestors of the node ids in keep_outputs."""
    nodes = {n["id"]: n for n in template["nodes"] if n["type"] not in SKIP_TYPES}
    links = {l[0]: l for l in template["links"]}
    needed, stack = set(), list(keep_outputs)
    while stack:
        node_id = stack.pop()
        if node_id in needed or node_id not in nodes:
            continue
        needed.add(node_id)
        for slot in nodes[node_id].get("inputs", []):
            if slot.get("link") is not None:
                stack.append(links[slot["link"]][1])
    prompt = {}
    for node_id in sorted(needed):
        node = nodes[node_id]
        info = object_info.get(node["type"])
        if info is None:
            raise KeyError("ComfyUI에 없는 노드입니다: " + node["type"])
        linked = {}
        for slot in node.get("inputs", []):
            if slot.get("link") is not None:
                link = links[slot["link"]]
                linked[slot["name"]] = [str(link[1]), link[2]]
        inputs = dict(linked)
        values = list(node.get("widgets_values") or [])
        # Inputs listed on the node without a "widget" key are sockets only; every other input is a widget
        # and takes the next value in widgets_values (a widget turned into a socket keeps its slot).
        sockets = {s["name"] for s in node.get("inputs", []) if not s.get("widget")}
        spec = dict(info["input"].get("required", {}))
        spec.update(info["input"].get("optional", {}))
        state = {"index": 0}

        def take():
            value = values[state["index"]]
            state["index"] += 1
            if state["index"] < len(values) and values[state["index"]] in SEED_CONTROLS:
                state["index"] += 1
            return value

        def fill(entries, prefix):
            for name, definition in entries:
                full = prefix + name
                if full in sockets or state["index"] >= len(values):
                    continue
                value = take()
                if full not in linked:
                    inputs[full] = value
                if definition and definition[0] == "COMFY_DYNAMICCOMBO_V3":
                    # The chosen option's own widgets follow right after it, named "<input>.<sub>".
                    for option in definition[1].get("options", []):
                        if option["key"] == value:
                            sub = dict(option["inputs"].get("required", {}))
                            sub.update(option["inputs"].get("optional", {}))
                            fill(sub.items(), full + ".")

        fill(spec.items(), "")
        prompt[str(node_id)] = {"class_type": node["type"], "inputs": inputs}
    return prompt


def sheet_cells(boxes, width, height):
    """Crop region per figure: full height, cut in the middle of the gaps between figures."""
    edges = [0] + [(a[2] + b[0]) // 2 for a, b in zip(boxes, boxes[1:])] + [width]
    return [{"x": a, "y": 0, "width": b - a, "height": height} for a, b in zip(edges, edges[1:])]


def sheet_prompt(template, object_info, image_path):
    """API prompt of the multi-view template with the crops fitted to this model sheet."""
    from PIL import Image

    import imaging

    image = Image.open(image_path)
    boxes = imaging.figures(imaging.cut_out(image))
    problems = imaging.sheet_problems(boxes, len(SHEET_CROPS))
    if problems:
        raise ValueError("기준 시트를 쓸 수 없습니다: " + " ".join(problems))
    cells = sheet_cells(boxes, *image.size)
    prompt = to_api(template, object_info, keep_outputs=[372])
    for node_id, cell in zip(SHEET_CROPS, cells):
        prompt[node_id]["inputs"]["crop_region"] = cell
    return prompt


def set_budget(prompt, triangles, texture):
    """Triangle count after decimation and the size of every baked texture (both templates share these nodes)."""
    prompt["186"]["inputs"]["target_face_count"] = triangles
    if texture:
        prompt["288"]["inputs"]["value"] = texture
        prompt["224"]["inputs"]["resolution"] = texture
        prompt["233"]["inputs"]["resolution"] = texture


class Comfy:
    def __init__(self, base_url):
        self.base_url = base_url.rstrip("/")

    def get_json(self, path):
        with urllib.request.urlopen(self.base_url + path, timeout=60) as response:
            return json.loads(response.read())

    def upload(self, path):
        boundary = uuid.uuid4().hex
        with open(path, "rb") as handle:
            data = handle.read()
        name = os.path.basename(path)
        body = (("--%s\r\nContent-Disposition: form-data; name=\"image\"; filename=\"%s\"\r\n"
                 "Content-Type: image/png\r\n\r\n" % (boundary, name)).encode() + data +
                ("\r\n--%s\r\nContent-Disposition: form-data; name=\"overwrite\"\r\n\r\ntrue\r\n--%s--\r\n"
                 % (boundary, boundary)).encode())
        request = urllib.request.Request(self.base_url + "/upload/image", data=body,
                                         headers={"Content-Type": "multipart/form-data; boundary=" + boundary})
        with urllib.request.urlopen(request, timeout=60) as response:
            return json.loads(response.read())["name"]

    def run(self, prompt, timeout_seconds=1800):
        body = json.dumps({"prompt": prompt, "client_id": uuid.uuid4().hex}).encode()
        request = urllib.request.Request(self.base_url + "/prompt", data=body, headers={"Content-Type": "application/json"})
        try:
            with urllib.request.urlopen(request, timeout=60) as response:
                prompt_id = json.loads(response.read())["prompt_id"]
        except urllib.error.HTTPError as error:
            raise RuntimeError("ComfyUI가 작업을 거절했습니다: %s" % error.read()[:1500].decode("utf-8", "replace"))
        deadline = time.monotonic() + timeout_seconds
        while time.monotonic() < deadline:
            entry = self.get_json("/history/" + prompt_id).get(prompt_id)
            if entry:
                status = entry.get("status", {})
                if status.get("status_str") == "error":
                    raise RuntimeError("ComfyUI 실행 실패: %s" % json.dumps(status.get("messages", []))[-1500:])
                if status.get("completed"):
                    return entry
            time.sleep(2)
        raise RuntimeError("제한 시간 안에 끝나지 않았습니다.")


def main(argv=None):
    parser = argparse.ArgumentParser(description="그림 한 장으로 색 입힌 3D 모델(GLB) 만들기")
    parser.add_argument("image")
    parser.add_argument("--out", required=True)
    parser.add_argument("--seed", type=int, default=42)
    parser.add_argument("--sheet", action="store_true", help="그림이 4면 기준 시트(generate --pose sheet의 raw)일 때")
    parser.add_argument("--triangles", type=int, nargs="+", help="줄일 면 수. 여러 개면 같은 모양으로 하나씩 만듦(기본 70만)")
    parser.add_argument("--texture", type=int, help="텍스처 크기(px)")
    parser.add_argument("--profile", help="3D 게임 프로필. lods의 면 수와 texture_px를 씀")
    parser.add_argument("--trellis-only", action="store_true",
                        help="Pixal3D(카메라 추정) 없이 TRELLIS.2만 사용. pixal3d 모델 파일이 없어도 됨")
    parser.add_argument("--comfy", default="http://127.0.0.1:8188")
    parser.add_argument("--comfy-root", default=comfy_root())
    args = parser.parse_args(argv)
    comfy = Comfy(args.comfy)
    if args.sheet and args.trellis_only:
        parser.error("--sheet와 --trellis-only는 함께 쓸 수 없습니다.")
    template = find_template(args.comfy_root, SHEET_TEMPLATE if args.sheet else TEMPLATE)
    if args.sheet:
        prompt = sheet_prompt(template, comfy.get_json("/object_info"), args.image)
        load_id, save_id = "364", "372"
    else:
        prompt = to_api(template, comfy.get_json("/object_info"), keep_outputs=[322])
        load_id, save_id = "122", "322"
    prompt[load_id]["inputs"]["image"] = comfy.upload(args.image)
    if args.trellis_only:
        prompt["316"]["inputs"]["value"] = True
        for node_id in ("319", "298", "242", "56", "55"):
            prompt.pop(node_id, None)
        for switch in ("318", "314", "315"):
            prompt[switch]["inputs"].pop("on_false", None)
    for sampler in ("3", "18", "23", "12"):
        prompt[sampler]["inputs"]["seed"] = args.seed + int(sampler)
    counts, texture = args.triangles or [None], args.texture
    if args.profile:
        import game_profile
        profile = game_profile.load(args.profile)
        if profile["kind"] != "3d":
            parser.error("3d 프로필이 필요합니다.")
        counts = args.triangles or [lod["triangles"] for lod in profile["model"]["lods"]]
        texture = args.texture or profile["model"]["texture_px"]
    os.makedirs(args.out, exist_ok=True)
    for count in counts:
        # ComfyUI keeps the unchanged steps of the previous run, so later counts only redo decimation and baking.
        set_budget(prompt, count or 700000, texture)
        prefix = "character-%d" % int(time.time())
        prompt[save_id]["inputs"]["filename_prefix"] = "3d/" + prefix
        began = time.monotonic()
        comfy.run(prompt)
        name = "model-%s.glb" % (count or "full")
        made = glob.glob(os.path.join(args.comfy_root, "ComfyUI", "output", "3d", prefix + "*.glb"))
        if not made:
            raise RuntimeError("결과 GLB를 찾지 못했습니다: " + prefix)
        shutil.copy(made[0], os.path.join(args.out, name))
        with open(os.path.join(args.out, name[:-4] + "-prompt.json"), "w", encoding="utf-8") as handle:
            json.dump(prompt, handle, indent=1)
        print("%s 완료 %.0f초, %.2fMB" % (name, time.monotonic() - began, os.path.getsize(made[0]) / 1e6), flush=True)
    return 0


if __name__ == "__main__":
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
