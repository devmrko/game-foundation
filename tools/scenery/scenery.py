"""Seasonal scenery from one JSON file: seamless ground tiles and cut-out props, drawn by the local ComfyUI.

    python tools/scenery/scenery.py <spec.json> <raw folder> <output folder> [--only id,id] [--reuse]

Tiles repeat in both directions without mirroring, so nothing appears upside down. A strip repeats
left to right only, for a horizon. Props are drawn on flat
magenta and keyed out, so they can stand anywhere in any order. --reuse skips drawing when the raw file exists.
"""

import argparse
import io
import json
import os
import sys

import numpy as np
from PIL import Image

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "character"))
from comfy import ComfyClient  # noqa: E402

TILE = "Seamless game ground texture seen from directly above, even lighting, no objects, no border, no vignette: "
PROP = ("One single game prop, centered, whole object visible with empty space around it, seen from a high "
        "three-quarter angle, on a perfectly flat solid pure magenta #FF00FF background, no cast shadow, no ground: ")


def seamless(image, band=0.18, axes=(0, 1)):
    """Hides the seams on the given axes (1 = left/right only, for a horizon strip): near the border the picture is replaced by itself shifted half a tile."""
    a = np.asarray(image.convert("RGB")).astype(np.float32)
    h, w = a.shape[:2]
    # Even out large light differences first; they show as a grid once the tile repeats.
    small = Image.fromarray(a.astype(np.uint8)).resize((8, 8), Image.BOX).resize((w, h), Image.BICUBIC)
    if len(axes) == 2:
        a = np.clip(a - (np.asarray(small).astype(np.float32) - a.mean((0, 1))) * 0.9, 0, 255)

    def blend(img, axis):
        n = img.shape[axis]
        d = np.minimum(np.arange(n), n - 1 - np.arange(n)) / float(n)
        t = np.clip(d / band, 0, 1)
        t = t * t * (3 - 2 * t)
        shape = [1, 1, 1]
        shape[axis] = n
        t = t.reshape(shape)
        return img * t + np.roll(img, n // 2, axis) * (1 - t)
    for axis in axes:
        a = blend(a, axis)
    return Image.fromarray(a.astype(np.uint8))


def key_out(image):
    """Removes the magenta backdrop, also inside gaps such as leaves, and its tint on the edges."""
    a = np.asarray(image.convert("RGB")).astype(np.float32)
    key = np.minimum(a[..., 0], a[..., 2]) - a[..., 1]
    # The model's "pure magenta" varies, so the backdrop is measured on the border instead of assumed.
    edge = np.concatenate([key[0], key[-1], key[:, 0], key[:, -1]])
    backdrop = max(40.0, float(np.percentile(edge, 15)))
    alpha = np.clip((backdrop * 0.72 - key) / (backdrop * 0.42), 0, 1)
    limit = a[..., 1] + 26
    for c in (0, 2):
        a[..., c] = np.where(key > 26, np.minimum(a[..., c], limit), a[..., c])
    out = Image.fromarray(np.dstack([a, alpha * 255]).astype(np.uint8), "RGBA")
    solid = Image.fromarray(((alpha > 0.5) * 255).astype(np.uint8))
    return out.crop(solid.getbbox()) if solid.getbbox() else out


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("spec")
    parser.add_argument("raw")
    parser.add_argument("out")
    parser.add_argument("--only", default="")
    parser.add_argument("--reuse", action="store_true")
    parser.add_argument("--comfy", default="http://127.0.0.1:8188")
    parser.add_argument("--wait", type=int, default=300, help="seconds to wait per picture, including other jobs in the queue")
    args = parser.parse_args()
    with open(args.spec, encoding="utf-8") as handle:
        spec = json.load(handle)
    only = set(filter(None, args.only.split(",")))
    client = ComfyClient(args.comfy, args.wait)
    os.makedirs(args.raw, exist_ok=True)
    os.makedirs(args.out, exist_ok=True)
    for item in spec["items"]:
        if only and item["id"] not in only:
            continue
        raw = os.path.join(args.raw, item["id"] + ".png")
        tile = item["kind"] == "tile"
        if not (args.reuse and os.path.exists(raw)):
            text = {"tile": TILE, "prop": PROP, "cover": "", "strip": ""}[item["kind"]] + item["look"] + ". Style: " + spec["style"]
            data = client.generate(text, item.get("w", 1024), item.get("h", 1024), item.get("seed", 1))
            Image.open(io.BytesIO(data)).save(raw)
        image = Image.open(raw)
        if item["kind"] == "strip":
            image = seamless(image, item.get("band", 0.08), (1,))
        elif item["kind"] != "cover":
            image = seamless(image) if tile else key_out(image)
        size = item["size"]
        image.thumbnail((size, size), Image.LANCZOS)
        image.save(os.path.join(args.out, item["id"] + ".png"), optimize=True)
        print(item["id"], image.size, flush=True)


if __name__ == "__main__":
    main()
