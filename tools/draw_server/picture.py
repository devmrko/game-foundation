"""Draws pictures, or redraws a given one. The original is always kept as drawn; a cut-out and a smaller copy are extra files.

    python tools/draw_server/picture.py <spec.json> <out folder> --comfy http://127.0.0.1:8188

spec: {"name", "prompt", "w", "h", "seed", "count", "cutout", "size"}. To redraw, instead of w and h:
"image" (path), "strength", and for a part of it "region" (boxes) or "mask" (path).
Files: <name>-<seed>.png (original), -cutout.png (clear background, trimmed), -<size>.png (longest side in pixels).
"""

import argparse
import json
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "character"))
import imaging  # noqa: E402
from comfy import ComfyClient  # noqa: E402
from PIL import Image  # noqa: E402


def soften_edge(cut, original):
    """Edge pixels are a mix of subject and backdrop: take the backdrop's share out, so no pale line remains."""
    import numpy as np
    from scipy.ndimage import distance_transform_edt

    colour, clear = np.array(original.convert("RGB")).astype(float), np.array(cut.getchannel("A")) == 0
    if not clear.any() or clear.all():
        return cut
    backdrop = np.median(colour[clear], 0)
    depth = distance_transform_edt(~clear)
    far, near = distance_transform_edt(depth < 3, return_indices=True)
    edge = (depth > 0) & (depth < 3) & (far < 5)  # thin lines without an inside keep their own colour
    inside = colour[near[0][edge], near[1][edge]]
    span = inside - backdrop
    share = (((colour[edge] - backdrop) * span).sum(1) / np.maximum((span ** 2).sum(1), 1)).clip(0, 1)
    out = np.array(cut)
    out[edge] = np.c_[inside, share * 255].round().astype("uint8")
    return Image.fromarray(out, "RGBA")


def extras(path, cutout, size):
    """Writes the extra files beside the original; returns what a person should check."""
    problems, stem = [], path[:-len(".png")]
    image = Image.open(path).convert("RGB")
    if cutout:
        cut = imaging.cut_out(image)
        alpha = cut.getchannel("A")
        rim = [alpha.crop(b).histogram() for b in ((0, 0, alpha.width, 1), (0, alpha.height - 1, alpha.width, alpha.height),
                                                   (0, 0, 1, alpha.height), (alpha.width - 1, 0, alpha.width, alpha.height))]
        kept = sum(sum(h[1:]) for h in rim) / float(2 * (alpha.width + alpha.height))
        if kept > .3 or not alpha.getbbox():
            problems.append("배경이 제대로 지워지지 않았습니다. 배경이 단색이 아니거나 그림과 색이 비슷합니다.")
        image = soften_edge(cut, image)
        image = image.crop(image.getbbox()) if image.getbbox() else image
        image.save(stem + "-cutout.png")
    if size:
        image.thumbnail((size, size), Image.LANCZOS)
        image.save("%s-%d.png" % (stem, size))
    return problems


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("spec")
    parser.add_argument("out")
    parser.add_argument("--comfy", default="http://127.0.0.1:8188")
    args = parser.parse_args()
    with open(args.spec, encoding="utf-8") as handle:
        spec = json.load(handle)
    client = ComfyClient(args.comfy)
    if not client.available():
        raise SystemExit("ComfyUI가 응답하지 않습니다. 서버 PC에서 켭니다.")
    given = mask = None
    if spec.get("image"):
        import redraw
        given = redraw.opened(spec["image"])
        if spec.get("region") or spec.get("mask"):
            mask = redraw.marked(given.size, spec.get("region"), spec.get("mask"))
    for seed in range(spec["seed"], spec["seed"] + spec["count"]):
        path = os.path.join(args.out, "%s-%d.png" % (spec["name"], seed))
        if given:
            redraw.redraw(args.comfy, given, spec["prompt"], seed, spec["strength"], mask).save(path)
        else:
            with open(path, "wb") as handle:
                handle.write(client.generate(spec["prompt"], spec["w"], spec["h"], seed))
        for problem in extras(path, spec["cutout"], spec["size"]):
            print("점검 %d: %s" % (seed, problem))
        print("그림: seed %d" % seed, flush=True)


if __name__ == "__main__":
    main()
