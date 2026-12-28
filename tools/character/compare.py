"""Side-by-side picture of several GLBs from the same angles: large rows, then the size seen in the game.

    python tools/character/compare.py --out <picture.png> --height 286 label=model.glb [label=model.glb ...]

Uses viewer.html and experiments/unity_core/tools/web-capture (Chrome, node). The game-size row is the large capture
scaled down to the given character height, not a capture from the game.
"""

import argparse
import functools
import http.server
import os
import shutil
import subprocess
import sys
import tempfile
import threading

HERE = os.path.dirname(os.path.abspath(__file__))
CAPTURE = os.path.join(HERE, "..", "..", "experiments", "unity_core", "tools", "web-capture", "cdp-capture.mjs")
SHOTS = ("front", "quarter", "back")


class Quiet(http.server.SimpleHTTPRequestHandler):
    def log_message(self, *args):
        pass


def main(argv=None):
    from PIL import Image, ImageChops, ImageDraw, ImageFont

    parser = argparse.ArgumentParser(description="3D 모델 여러 개를 같은 각도와 게임 크기로 비교")
    parser.add_argument("models", nargs="+", help="이름=파일.glb")
    parser.add_argument("--out", required=True)
    parser.add_argument("--height", type=int, required=True, help="게임 화면 속 캐릭터 키(px). game_profile.py가 알려 줌")
    args = parser.parse_args(argv)
    pairs = [m.split("=", 1) for m in args.models]
    work = tempfile.mkdtemp(prefix="character-compare-")
    server = None
    try:
        shutil.copy(os.path.join(HERE, "viewer.html"), work)
        for i, (_, path) in enumerate(pairs):
            shutil.copy(path, os.path.join(work, "m%d.glb" % i))
        server = http.server.ThreadingHTTPServer(("127.0.0.1", 0), functools.partial(Quiet, directory=work))
        threading.Thread(target=server.serve_forever, daemon=True).start()
        columns = []
        for i in range(len(pairs)):
            shots = os.path.join(work, "shots%d" % i)
            url = "http://127.0.0.1:%d/viewer.html?src=m%d.glb&capture" % (server.server_port, i)
            subprocess.run(["node", CAPTURE, url, shots, "700", "1000"], check=True, timeout=120, stdout=subprocess.DEVNULL)
            figures = []
            for shot in SHOTS:
                image = Image.open(os.path.join(shots, "%s-700x1000.png" % shot)).convert("RGB")
                image = image.crop((0, 30, image.width, image.height))  # the viewer's hint text
                background = Image.new("RGB", image.size, image.getpixel((2, image.height // 2)))
                mask = ImageChops.difference(image, background).convert("L").point(lambda v: 255 if v > 40 else 0)
                figures.append(image.crop(mask.getbbox()))
            columns.append(figures)
        font = ImageFont.truetype("malgun.ttf", 24) if sys.platform == "win32" else ImageFont.load_default()
        big = 700
        rows = [("front", big, 0), ("quarter", big, 1), (None, args.height, None)]
        width = 620
        sheet = Image.new("RGB", (width * len(pairs), 50 + 2 * (big + 20) + args.height + 70), (233, 236, 239))
        draw = ImageDraw.Draw(sheet)
        for i, ((label, _), figures) in enumerate(zip(pairs, columns)):
            draw.text((i * width + 16, 10), label, fill=(20, 20, 20), font=font)
            y = 50
            for shot, height, index in rows:
                chosen = [figures[index]] if index is not None else [figures[0], figures[2]]
                if index is None:
                    draw.text((i * width + 16, y), "게임 크기 %dpx" % args.height, fill=(20, 20, 20), font=font)
                    y += 40
                scaled = [f.resize((round(f.width * height / float(f.height)), height), Image.LANCZOS) for f in chosen]
                x = i * width + (width - sum(f.width for f in scaled) - 20 * (len(scaled) - 1)) // 2
                for figure in scaled:
                    sheet.paste(figure, (x, y))
                    x += figure.width + 20
                y += height + 20
        sheet.save(args.out)
        print(args.out)
    finally:
        if server:
            server.shutdown()
        shutil.rmtree(work, ignore_errors=True)
    return 0


if __name__ == "__main__":
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())
