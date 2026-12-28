"""Creates plain stand-ins for the generated template characters this repository does not contain.

The names and sizes match the originals, so the templates open and the checks run. A file that exists is never replaced.
How the originals were made: docs/generated-assets.md
"""
import json
import struct
import zlib
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
SHARED = "addons/game_foundation/art/"
CLEAR = (0, 0, 0, 0)

# folder: {name: (width, height, animation names in layout.json)}
ACTORS = {
    SHARED + "hero/": {"idle-source.png": (1983, 793, "idle"), "walk-source.png": (1024, 1536, "run"),
                       "kick-source.png": (1086, 1448, "kick")},
    SHARED + "guide/": {"idle-source.png": (1983, 793, "idle"), "walk-source.png": (1024, 1536, "run")},
}


def png(width, height, boxes, background=CLEAR):
    """boxes: (x, y, width, height, rgb). Rows without a change are reused, so large sheets stay quick."""
    edges = sorted({0, height, *(y for _, y, _, _, _ in boxes), *(y + h for _, y, _, h, _ in boxes)})
    rows = bytearray()
    for top, bottom in zip(edges, edges[1:]):
        row = bytearray(bytes(background) * width)
        for x, y, w, h, colour in boxes:
            if y <= top < y + h:
                row[x * 4:(x + w) * 4] = bytes((*colour, 255)) * w
        rows += (b"\0" + bytes(row)) * (bottom - top)

    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data))

    header = struct.pack(">IIBBBBB", width, height, 8, 6, 0, 0, 0)
    return b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", header) + chunk(b"IDAT", zlib.compress(bytes(rows), 6)) + chunk(b"IEND", b"")


def main():
    made = []

    def save(name, build):
        target = ROOT / name
        if not target.exists():
            target.parent.mkdir(parents=True, exist_ok=True)
            target.write_bytes(build())
            made.append(name)

    for folder, sheets in ACTORS.items():
        frames = json.loads((ROOT / folder / "layout.json").read_text(encoding="utf-8"))["frames"]
        for name, (width, height, action) in sheets.items():
            boxes = [(*map(int, box), (110, 90, 70)) for key, group in frames.items() if key.startswith(action + "_") for box in group]
            save(folder + name, lambda: png(width, height, boxes))
    print(f"Stand-in files made: {len(made)}")


if __name__ == "__main__":
    main()
