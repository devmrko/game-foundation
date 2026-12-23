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
import sys
import time
import urllib.request
import uuid

TEMPLATE = "3d_pixal3d_trellis2_image_to_model.json"
SEED_CONTROLS = {"fixed", "randomize", "increment", "decrement"}
SKIP_TYPES = {"MarkdownNote", "Note", "Preview3DAdvanced", "Preview3D"}


def find_template(comfy_root):
    pattern = os.path.join(comfy_root, "python_embeded", "Lib", "site-packages", "comfyui_workflow_templates_json",
                           "templates", TEMPLATE)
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
    parser.add_argument("--trellis-only", action="store_true",
                        help="Pixal3D(카메라 추정) 없이 TRELLIS.2만 사용. pixal3d 모델 파일이 없어도 됨")
    parser.add_argument("--comfy", default="http://127.0.0.1:8188")
    parser.add_argument("--comfy-root", default=r"D:\devkit\ComfyUI_v048\ComfyUI_windows_portable")
    args = parser.parse_args(argv)
    comfy = Comfy(args.comfy)
    template = find_template(args.comfy_root)
    prompt = to_api(template, comfy.get_json("/object_info"), keep_outputs=[322])
    prompt["122"]["inputs"]["image"] = comfy.upload(args.image)
    if args.trellis_only:
        prompt["316"]["inputs"]["value"] = True
        for node_id in ("319", "298", "242", "56", "55"):
            prompt.pop(node_id, None)
        for switch in ("318", "314", "315"):
            prompt[switch]["inputs"].pop("on_false", None)
    for sampler in ("3", "18", "23", "12"):
        prompt[sampler]["inputs"]["seed"] = args.seed + int(sampler)
    prefix = "3d/character-%d" % int(time.time())
    prompt["322"]["inputs"]["filename_prefix"] = prefix
    began = time.monotonic()
    entry = comfy.run(prompt)
    seconds = time.monotonic() - began
    os.makedirs(args.out, exist_ok=True)
    with open(os.path.join(args.out, "prompt-api.json"), "w", encoding="utf-8") as handle:
        json.dump(prompt, handle, indent=1)
    print("완료 %.0f초" % seconds)
    print(json.dumps(entry.get("outputs", {}), ensure_ascii=False)[:1500])
    return 0


if __name__ == "__main__":
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
