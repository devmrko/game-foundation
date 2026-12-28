"""Enlarged head sheet from an approved model sheet, for converting the head to 3D on its own.

    python tools/character/head_sheet.py <definition.json> <sheet-raw.png> --out <folder> [--redraw 0.3]

The four heads are cropped from the approved sheet and enlarged, so the conversion spends all its pixels on the
approved face. --redraw also makes image-to-image versions; in the first test they aged the face.
"""

import argparse
import datetime
import json
import os
import sys

import character
import comfy
import comfy3d
import imaging

CELL = (704, 896)
PROMPT = (
    "Character head model sheet: the SAME single head shown EXACTLY FOUR times in one row, evenly spaced: "
    "front view; strict side profile facing RIGHT; back of the head; strict side profile facing LEFT. "
    "Only head and neck, the neck ends in a clean horizontal cut, no shoulders. "
    "Eyes: crisp round irises with large solid black pupils and one small white highlight, looking straight ahead. "
    "%s Sharp clean facial features. Style: %s. Soft even light, no cast shadows. Plain flat light gray background, no text.")


def enlarge(image, boxes, head_ratio):
    """All heads at one scale, each centred in its cell, on the sheet's own background colour."""
    from PIL import Image

    cut = imaging.cut_out(image)
    heads = []
    for left, top, right, bottom in boxes:
        limit = top + round((bottom - top) * head_ratio)
        box = cut.crop((left, top, right, limit)).getbbox()
        # Cropped from the uncut picture: cut-out edges turn jagged when enlarged. The background is the same colour.
        heads.append(image.convert("RGB").crop((max(0, left + box[0] - 6), max(0, top - 6), left + box[2] + 6, limit)))
    scale = min((CELL[0] - 100) / float(max(h.width for h in heads)), (CELL[1] - 100) / float(max(h.height for h in heads)))
    sheet = Image.new("RGB", (CELL[0] * len(heads), CELL[1]), image.convert("RGB").getpixel((2, 2)))
    for i, head in enumerate(heads):
        head = head.resize((round(head.width * scale), round(head.height * scale)), Image.LANCZOS)
        sheet.paste(head, (i * CELL[0] + (CELL[0] - head.width) // 2, 50))
    return sheet


def main(argv=None):
    from PIL import Image

    parser = argparse.ArgumentParser(description="기준 시트에서 머리만 키워 다시 그린 4면 시트")
    parser.add_argument("definition")
    parser.add_argument("sheet")
    parser.add_argument("--out", required=True)
    parser.add_argument("--head-ratio", type=float, default=0.19, help="키에서 머리와 목이 차지하는 비율")
    parser.add_argument("--redraw", type=float, nargs="*", default=[], help="추가로 다시 그려 볼 정도(0~1). 시험에서 0.4도 수염 자국이 생겨 기본은 키우기만 함")
    parser.add_argument("--seed", type=int, default=7001)
    parser.add_argument("--comfy", default="http://127.0.0.1:8188")
    args = parser.parse_args(argv)
    definition = character.load(args.definition)
    image = Image.open(args.sheet)
    boxes = imaging.figures(imaging.cut_out(image))
    problems = imaging.sheet_problems(boxes, 4)
    if problems:
        raise SystemExit("기준 시트를 쓸 수 없습니다: " + " ".join(problems))
    os.makedirs(args.out, exist_ok=True)
    base = os.path.join(args.out, "%s-head-enlarged.png" % definition["id"])
    enlarge(image, boxes, args.head_ratio).save(base)
    uploaded = comfy3d.Comfy(args.comfy).upload(base) if args.redraw else None
    look = definition["look"]
    text = PROMPT % ("Face: %s. Hair: %s." % (look.get("body", ""), look.get("hair", "")), character.RENDER_STYLE)
    client = comfy.ComfyClient(args.comfy)
    records, paths = [], [base]
    for redraw in args.redraw:
        began = datetime.datetime.now()
        path = os.path.join(args.out, "%s-head-%d-r%02d-raw.png" % (definition["id"], args.seed, round(redraw * 100)))
        with open(path, "wb") as handle:
            handle.write(client.run(comfy.krea2_redraw_workflow(text, uploaded, args.seed, redraw)))
        found = imaging.sheet_problems(imaging.figures(imaging.cut_out(Image.open(path))), 4)
        seconds = round((datetime.datetime.now() - began).total_seconds(), 1)
        records.append({"raw": os.path.basename(path), "seed": args.seed, "redraw": redraw, "seconds": seconds, "problems": found})
        paths.append(path)
        print("%s %.0f초 %s" % (path, seconds, " ".join(found)))
    print("모아 보기: " + imaging.stacked_sheet(paths, ["enlarged only"] + ["redraw %.2f" % r for r in args.redraw],
                                             os.path.join(args.out, "%s-head-sheet.png" % definition["id"])))
    with open(os.path.join(args.out, "%s-head-provenance.json" % definition["id"]), "w", encoding="utf-8") as handle:
        json.dump({"created": datetime.date.today().isoformat(), "method": "crop + Krea 2 Turbo image to image",
                   "license": "Krea 2 Community License", "source": os.path.basename(args.sheet), "prompt": text,
                   "candidates": records, "chosen": None}, handle, ensure_ascii=False, indent=2)
    return 0


if __name__ == "__main__":
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
