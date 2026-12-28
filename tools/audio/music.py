"""Instrumental game music from one JSON file, made by the local ComfyUI with ACE-Step 1.5 (MIT, commercial use allowed).

    python tools/audio/music.py <spec.json> <raw folder> [--only id,id] [--takes 3]

Model file: models/checkpoints/ace_step_1.5_turbo_aio.safetensors (huggingface.co/Comfy-Org/ace_step_1.5_ComfyUI_files).
The node graph and sampler values follow ComfyUI's own "ACE-Step 1.5 checkpoint" template. Every take is saved as
<id>-<seed>.flac; choose one, then cut and level it for the game.
"""

import argparse
import json
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "character"))
from comfy import ComfyClient, GenerationFailed  # noqa: E402

MODEL = "ace_step_1.5_turbo_aio.safetensors"


def workflow(item, seed):
    return {
        "1": {"class_type": "CheckpointLoaderSimple", "inputs": {"ckpt_name": MODEL}},
        "2": {"class_type": "ModelSamplingAuraFlow", "inputs": {"model": ["1", 0], "shift": 3.0}},
        "3": {"class_type": "TextEncodeAceStepAudio1.5", "inputs": {
            "clip": ["1", 1], "tags": item["tags"], "lyrics": item.get("lyrics", "[Instrumental]"), "seed": seed,
            "bpm": item["bpm"], "duration": float(item["seconds"]), "timesignature": str(item.get("beats", 4)),
            "language": "unknown", "keyscale": item["key"], "generate_audio_codes": True, "cfg_scale": 2.0,
            "temperature": 0.85, "top_p": 0.9, "top_k": 0, "min_p": 0.0}},
        "4": {"class_type": "ConditioningZeroOut", "inputs": {"conditioning": ["3", 0]}},
        "5": {"class_type": "EmptyAceStep1.5LatentAudio", "inputs": {"seconds": float(item["seconds"]), "batch_size": 1}},
        "6": {"class_type": "KSampler", "inputs": {
            "model": ["2", 0], "positive": ["3", 0], "negative": ["4", 0], "latent_image": ["5", 0], "seed": seed,
            "steps": 8, "cfg": 1.0, "sampler_name": "euler", "scheduler": "simple", "denoise": 1.0}},
        "7": {"class_type": "VAEDecodeAudio", "inputs": {"samples": ["6", 0], "vae": ["1", 2]}},
        "8": {"class_type": "SaveAudio", "inputs": {"audio": ["7", 0], "filename_prefix": "audio/game-music"}},
    }


class MusicClient(ComfyClient):
    def _download(self, entry):
        for output in entry.get("outputs", {}).values():
            for sound in output.get("audio", []):
                return self._get("/view", {"filename": sound["filename"], "subfolder": sound["subfolder"], "type": sound["type"]})
        raise GenerationFailed("ComfyUI가 음악을 돌려주지 않았습니다.")


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("spec")
    parser.add_argument("raw")
    parser.add_argument("--only", default="")
    parser.add_argument("--takes", type=int, default=1)
    parser.add_argument("--comfy", default="http://127.0.0.1:8188")
    parser.add_argument("--wait", type=int, default=600)
    args = parser.parse_args()
    with open(args.spec, encoding="utf-8") as handle:
        spec = json.load(handle)
    only = set(filter(None, args.only.split(",")))
    client = MusicClient(args.comfy, args.wait)
    os.makedirs(args.raw, exist_ok=True)
    for item in spec["music"]:
        if only and item["id"] not in only:
            continue
        for take in range(args.takes):
            seed = item["seed"] + take
            path = os.path.join(args.raw, "%s-%d.flac" % (item["id"], seed))
            data = client.run(workflow(item, seed))
            with open(path, "wb") as handle:
                handle.write(data)
            print(path, len(data) // 1024, "KB", flush=True)


if __name__ == "__main__":
    main()
