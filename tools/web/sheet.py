"""Puts screenshots side by side in one picture, to compare sizes or moments at a glance. Needs Pillow.

    python sheet.py <out.png> <in.png> ...
"""
import sys

from PIL import Image

HEIGHT, GAP = 900, 6


def main():
    if len(sys.argv) < 3:
        sys.exit(__doc__)
    pictures = [Image.open(name).convert("RGB") for name in sys.argv[2:]]
    pictures = [p.resize((max(1, p.width * HEIGHT // p.height), HEIGHT)) for p in pictures]
    sheet = Image.new("RGB", (sum(p.width + GAP for p in pictures) - GAP, HEIGHT), "white")
    left = 0
    for picture in pictures:
        sheet.paste(picture, (left, 0))
        left += picture.width + GAP
    sheet.save(sys.argv[1])


if __name__ == "__main__":
    main()
