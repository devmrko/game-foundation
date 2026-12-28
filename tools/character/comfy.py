"""Local ComfyUI text-to-image (Krea 2 Turbo) over its HTTP API, standard library only.

The node graph is copied from an earlier video tool of the same author, which mirrors ComfyUI's
"Text to Image (Krea-2 Turbo)" blueprint (v0.48.0) without prompt expansion and LoRA branches.
Model files: diffusion_models/krea2_turbo_fp8_scaled, text_encoders/qwen3vl_4b_fp8_scaled, vae/qwen_image_vae.
"""

import os
import json
import time
import urllib.parse
import urllib.request
import uuid

MODEL = "krea2_turbo_fp8_scaled.safetensors"
CLIP = "qwen3vl_4b_fp8_scaled.safetensors"
VAE = "qwen_image_vae.safetensors"


def comfy_root():
    """Folder of the local ComfyUI install: COMFY_ROOT, or the first line of tools/comfy-root.txt (not committed)."""
    note = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "comfy-root.txt")
    if not os.environ.get("COMFY_ROOT") and os.path.exists(note):
        with open(note, encoding="utf-8") as handle:
            return handle.readline().strip()
    return os.environ.get("COMFY_ROOT", "")


class GenerationFailed(Exception):
    pass


def krea2_workflow(prompt, width, height, seed, prefix="character"):
    return {
        "1": {"class_type": "UNETLoader", "inputs": {"unet_name": MODEL, "weight_dtype": "default"}},
        "2": {"class_type": "CLIPLoader", "inputs": {"clip_name": CLIP, "type": "krea2", "device": "default"}},
        "3": {"class_type": "VAELoader", "inputs": {"vae_name": VAE}},
        "4": {"class_type": "CLIPTextEncode", "inputs": {"text": prompt, "clip": ["2", 0]}},
        "5": {"class_type": "ConditioningZeroOut", "inputs": {"conditioning": ["4", 0]}},
        "6": {"class_type": "EmptyLatentImage", "inputs": {"width": width, "height": height, "batch_size": 1}},
        "7": {"class_type": "KSampler", "inputs": {
            "model": ["1", 0], "positive": ["4", 0], "negative": ["5", 0], "latent_image": ["6", 0],
            "seed": seed, "steps": 8, "cfg": 1.0, "sampler_name": "euler", "scheduler": "simple", "denoise": 1.0}},
        "8": {"class_type": "VAEDecode", "inputs": {"samples": ["7", 0], "vae": ["3", 0]}},
        "9": {"class_type": "SaveImage", "inputs": {"images": ["8", 0], "filename_prefix": prefix}},
    }


def krea2_redraw_workflow(prompt, image_name, seed, denoise, prefix="character"):
    """Image to image: starts from an uploaded picture instead of noise."""
    graph = krea2_workflow(prompt, 16, 16, seed, prefix)
    graph["10"] = {"class_type": "LoadImage", "inputs": {"image": image_name}}
    graph["6"] = {"class_type": "VAEEncode", "inputs": {"pixels": ["10", 0], "vae": ["3", 0]}}
    graph["7"]["inputs"]["denoise"] = denoise
    return graph


class ComfyClient:
    def __init__(self, base_url="http://127.0.0.1:8188", timeout_seconds=300, poll_seconds=1.0):
        self.base_url = base_url.rstrip("/")
        self.timeout_seconds = timeout_seconds
        self.poll_seconds = poll_seconds

    def _get(self, path, params=None):
        url = self.base_url + path + ("?" + urllib.parse.urlencode(params) if params else "")
        with urllib.request.urlopen(url, timeout=30) as response:
            return response.read()

    def available(self):
        try:
            self._get("/system_stats")
            return True
        except OSError:
            return False

    def generate(self, prompt, width, height, seed):
        return self.run(krea2_workflow(prompt, width, height, seed))

    def run(self, workflow):
        body = json.dumps({"prompt": workflow, "client_id": str(uuid.uuid4())})
        request = urllib.request.Request(self.base_url + "/prompt", data=body.encode("utf-8"),
                                         headers={"Content-Type": "application/json"})
        try:
            with urllib.request.urlopen(request, timeout=30) as response:
                prompt_id = json.loads(response.read())["prompt_id"]
        except urllib.error.HTTPError as error:
            raise GenerationFailed("ComfyUI가 작업을 거절했습니다: %s" % error.read()[:500])
        deadline = time.monotonic() + self.timeout_seconds
        while time.monotonic() < deadline:
            entry = json.loads(self._get("/history/" + prompt_id)).get(prompt_id)
            if entry:
                status = entry.get("status", {})
                if status.get("status_str") == "error":
                    raise GenerationFailed("ComfyUI 실행 실패: %s" % json.dumps(status.get("messages", []))[:500])
                if status.get("completed"):
                    return self._download(entry)
            time.sleep(self.poll_seconds)
        raise GenerationFailed("ComfyUI가 제한 시간 안에 끝내지 못했습니다.")

    def _download(self, entry):
        for output in entry.get("outputs", {}).values():
            for image in output.get("images", []):
                return self._get("/view", {"filename": image["filename"], "subfolder": image["subfolder"],
                                           "type": image["type"]})
        raise GenerationFailed("ComfyUI가 그림을 돌려주지 않았습니다.")
