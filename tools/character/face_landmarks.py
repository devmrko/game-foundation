"""Face landmarks of pictures, found with the MediaPipe model that ships as ComfyUI nodes.

Run with ComfyUI's own Python (it has torch), no server needed; normally called through find():

    <ComfyUI>/python_embeded/python.exe face_landmarks.py <ComfyUI root> <picture.png> ...

Prints one JSON object: {picture path: {"score", "points": [[x, y], ...]} or null}. Points are pixels.
Needs models/detection/mediapipe_face_fp32.safetensors (huggingface.co/Comfy-Org/mediapipe, Apache 2.0).
"""

import json
import os
import subprocess
import sys

MODEL = os.path.join("ComfyUI", "models", "detection", "mediapipe_face_fp32.safetensors")


def find(comfy_root, pictures):
    """{path: [[x, y], ...] or None} for every picture; None means no face was recognised."""
    if not os.path.exists(os.path.join(comfy_root, MODEL)):
        raise FileNotFoundError("얼굴 인식 모델이 없습니다: " + os.path.join(comfy_root, MODEL))
    python = os.path.join(comfy_root, "python_embeded", "python.exe")
    done = subprocess.run([python, os.path.abspath(__file__), comfy_root] + [os.path.abspath(p) for p in pictures],
                          stdout=subprocess.PIPE, stderr=subprocess.PIPE, timeout=300)
    if done.returncode:
        raise RuntimeError("얼굴 인식 실패: " + done.stderr.decode("utf-8", "replace")[-800:])
    found = json.loads(done.stdout.decode("utf-8").strip().splitlines()[-1])
    return {p: (found[os.path.abspath(p)] or {}).get("points") for p in pictures}


def _detect(comfy_root, pictures):
    sys.path.insert(0, os.path.join(comfy_root, "ComfyUI"))
    import numpy as np
    from PIL import Image

    import comfy.utils
    from comfy_extras.nodes_mediapipe import FaceLandmarkerModel

    model = FaceLandmarkerModel(comfy.utils.load_torch_file(os.path.join(comfy_root, MODEL), safe_load=True))
    result = {}
    for path in pictures:
        image = np.array(Image.open(path).convert("RGB"))
        faces = []
        for variant in ("short", "full"):
            faces = faces or model.detect_batch([image], 1, 0.3, variant)[0]
        result[path] = {"score": float(faces[0]["score"]), "points": faces[0]["landmarks_xy"].tolist()} if faces else None
    return result


if __name__ == "__main__":
    import torch
    with torch.inference_mode():
        found = _detect(sys.argv[1], sys.argv[2:])
    print(json.dumps(found))
