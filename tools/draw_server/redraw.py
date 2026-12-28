"""Redraws an existing picture: all of it, or only a marked part.

Krea 2 is not an instruction editor. The prompt describes how the finished picture looks, and strength says how
far it may move away from the given one. For a marked part the surroundings are redrawn with it, because drawing
only inside a mask gave parts that did not fit their surroundings; then only the marked part is copied into the
given picture, so every other pixel stays exactly the same.
"""

import io
import os
import sys
import tempfile
import uuid

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "character"))
import comfy  # noqa: E402
import comfy3d  # noqa: E402
import numpy as np  # noqa: E402
from PIL import Image, ImageDraw  # noqa: E402
from scipy.ndimage import distance_transform_edt  # noqa: E402

PAPER = (211, 211, 211)  # clear parts of a given picture are drawn on the same grey the cut-out removes
LONGEST = 2048
CLOSE_UP = 1024


def opened(path):
    """The picture without transparency."""
    image = Image.open(path).convert("RGBA")
    paper = Image.new("RGBA", image.size, PAPER + (255,))
    return Image.alpha_composite(paper, image).convert("RGB")


def marked(size, boxes=None, mask_path=None):
    """White where the picture may change. Boxes are [x, y, width, height] in pixels."""
    if mask_path:
        mask = Image.open(mask_path).convert("L")
        if mask.size != size:
            raise SystemExit("mask 크기가 그림과 다릅니다: %s, 그림은 %s" % (mask.size, size))
        mask = mask.point(lambda v: 255 if v > 127 else 0)
    else:
        mask = Image.new("L", size, 0)
        for x, y, width, height in boxes:
            ImageDraw.Draw(mask).rectangle((x, y, x + width - 1, y + height - 1), fill=255)
    if not mask.getbbox():
        raise SystemExit("고칠 곳이 비어 있습니다. mask에서 고칠 곳은 흰색, 둘 곳은 검은색으로 칠합니다.")
    return mask


def window(box, size):
    """The marked part with its surroundings, so a small part is drawn large enough to have detail."""
    margin = max(64, max(box[2] - box[0], box[3] - box[1]) // 2)
    return (max(0, box[0] - margin), max(0, box[1] - margin), min(size[0], box[2] + margin), min(size[1], box[3] + margin))


def fitted(size, close_up):
    """Size to draw at: sides are multiples of 16, small windows are enlarged, large pictures reduced."""
    longest = max(size)
    scale = min(1.0, LONGEST / float(longest))
    if close_up and longest < CLOSE_UP:
        scale = CLOSE_UP / float(longest)
    return tuple(max(16, int(round(side * scale / 16)) * 16) for side in size)


def blend(original, drawn, mask):
    """Fades from the new part to the old one inside the mark; outside it nothing changes."""
    inside = np.array(mask) > 0
    if inside.all():
        return drawn
    box = mask.getbbox()
    fade = max(2.0, min(16.0, min(box[2] - box[0], box[3] - box[1]) / 8.0))
    share = (distance_transform_edt(inside) / fade).clip(0, 1)[..., None]
    old, new = np.array(original).astype(float), np.array(drawn).astype(float)
    return Image.fromarray((old + (new - old) * share).round().astype("uint8"), "RGB")


def _send(client, image):
    with tempfile.TemporaryDirectory() as folder:
        path = os.path.join(folder, "draw-server-%s.png" % uuid.uuid4().hex)
        image.save(path)
        return client.upload(path)


def redraw(base_url, original, prompt, seed, strength, mask=None):
    """Returns the finished picture in the size of the original."""
    area = window(mask.getbbox(), original.size) if mask else (0, 0) + original.size
    part = original.crop(area)
    size = fitted(part.size, bool(mask))
    client = comfy3d.Comfy(base_url)
    sent = _send(client, part.resize(size, Image.LANCZOS) if size != part.size else part)
    data = comfy.ComfyClient(base_url).run(comfy.krea2_redraw_workflow(prompt, sent, seed, strength, "edit"))
    drawn = Image.open(io.BytesIO(data)).convert("RGB")
    drawn = drawn.resize(part.size, Image.LANCZOS) if drawn.size != part.size else drawn
    if not mask:
        return drawn
    whole = original.copy()
    whole.paste(blend(part, drawn, mask.crop(area)), area[:2])
    return whole
