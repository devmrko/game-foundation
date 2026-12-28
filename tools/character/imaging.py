"""Image steps after generation: cut the plain background out, fit the figure, and make a contact sheet.

Needs Pillow. Background removal is a flood fill from the image border, which works because the
prompt asks for a plain flat background; a figure that touches the border keeps that edge.
"""

from collections import deque

from PIL import Image, ImageDraw, ImageFont


def _close(a, b, tolerance):
    return abs(a[0] - b[0]) <= tolerance and abs(a[1] - b[1]) <= tolerance and abs(a[2] - b[2]) <= tolerance


def cut_out(image, tolerance=None):
    """Transparent copy: pixels connected to the border and close to its average colour become clear.

    A dark backdrop gets a small tolerance: shadows under the jacket and the boot soles are nearly as dark as it.
    """
    rgba = image.convert("RGBA")
    width, height = rgba.size
    pixels = rgba.load()
    border = [pixels[x, y] for x in range(0, width, 8) for y in (0, height - 1)]
    border += [pixels[x, y] for y in range(0, height, 8) for x in (0, width - 1)]
    background = tuple(sorted(c[i] for c in border)[len(border) // 2] for i in range(3))
    if tolerance is None:
        tolerance = 28 if sum(background) > 384 else 10
    seen = bytearray(width * height)
    queue = deque()
    for x in range(width):
        queue.append((x, 0))
        queue.append((x, height - 1))
    for y in range(height):
        queue.append((0, y))
        queue.append((width - 1, y))
    while queue:
        x, y = queue.popleft()
        index = y * width + x
        if seen[index]:
            continue
        seen[index] = 1
        if not _close(pixels[x, y], background, tolerance):
            continue
        pixels[x, y] = (0, 0, 0, 0)
        if x > 0: queue.append((x - 1, y))
        if x < width - 1: queue.append((x + 1, y))
        if y > 0: queue.append((x, y - 1))
        if y < height - 1: queue.append((x, y + 1))
    return rgba


def fit(image, height, padding=8):
    """Crops to the visible figure and scales it to the given height (plus padding), keeping proportions."""
    box = image.getbbox()
    if box:
        image = image.crop(box)
    inner = max(1, height - padding * 2)
    scale = inner / float(image.height)
    resized = image.resize((max(1, round(image.width * scale)), inner), Image.LANCZOS)
    canvas = Image.new("RGBA", (resized.width + padding * 2, height), (0, 0, 0, 0))
    canvas.paste(resized, (padding, padding), resized)
    return canvas


def contact_sheet(paths, labels, out_path, cell=320):
    """One image with all candidates side by side on a checker background, labelled for picking."""
    sheet = Image.new("RGB", (cell * len(paths), cell + 36), (245, 245, 245))
    draw = ImageDraw.Draw(sheet)
    try:
        font = ImageFont.truetype("arial.ttf", 22)
    except OSError:
        font = ImageFont.load_default()
    for i, (path, label) in enumerate(zip(paths, labels)):
        image = Image.open(path).convert("RGBA")
        image.thumbnail((cell - 16, cell - 16))
        checker = Image.new("RGB", (cell, cell), (255, 255, 255))
        checker_draw = ImageDraw.Draw(checker)
        for y in range(0, cell, 16):
            for x in range(0, cell, 16):
                if (x // 16 + y // 16) % 2:
                    checker_draw.rectangle([x, y, x + 15, y + 15], fill=(225, 225, 225))
        checker.paste(image, ((cell - image.width) // 2, (cell - image.height) // 2), image)
        sheet.paste(checker, (i * cell, 0))
        draw.text((i * cell + 10, cell + 6), label, fill=(30, 30, 30), font=font)
    sheet.save(out_path)
    return out_path


def figures(cut, min_width=0.02):
    """Boxes [left, top, right, bottom] of the figures in a cut-out row, split at fully empty columns."""
    alpha = cut.getchannel("A")
    columns = alpha.resize((cut.width, 1), Image.BOX).tobytes()
    boxes, start = [], None
    for x in range(cut.width + 1):
        filled = x < cut.width and columns[x] > 0
        if filled and start is None:
            start = x
        elif not filled and start is not None:
            if x - start >= cut.width * min_width:
                box = alpha.crop((start, 0, x, cut.height)).getbbox()
                boxes.append([start + box[0], box[1], start + box[2], box[3]])
            start = None
    return boxes


def sheet_problems(boxes, expected, tolerance=0.03):
    """What a person should know before picking a model sheet: figure count and matching heights."""
    problems = []
    if len(boxes) != expected:
        problems.append("서로 떨어진 사람이 %d명입니다(필요 %d명)." % (len(boxes), expected))
    if boxes:
        heights = [b[3] - b[1] for b in boxes]
        if max(heights) - min(heights) > max(heights) * tolerance:
            problems.append("키 차이가 %d%%보다 큽니다: %s" % (tolerance * 100, ", ".join(map(str, heights))))
    if len(boxes) == expected == 4:
        # Cells are front, side, back, side: opposite views of one body have nearly the same width.
        widths = [b[2] - b[0] for b in boxes]
        for a, b, name in ((0, 2, "정면과 뒷면"), (1, 3, "두 옆면")):
            if abs(widths[a] - widths[b]) > max(widths[a], widths[b]) * 0.2:
                problems.append("%s의 폭이 다릅니다(%d, %d). 사람이 겹쳤거나 자세가 다릅니다." % (name, widths[a], widths[b]))
    return problems


def stacked_sheet(paths, labels, out_path, width=1400):
    """Wide candidates one under another, labelled for picking."""
    images = []
    for path in paths:
        image = Image.open(path).convert("RGBA")
        images.append(image.resize((width, round(image.height * width / float(image.width))), Image.LANCZOS))
    sheet = Image.new("RGB", (width, sum(i.height + 36 for i in images)), (245, 245, 245))
    draw = ImageDraw.Draw(sheet)
    try:
        font = ImageFont.truetype("arial.ttf", 22)
    except OSError:
        font = ImageFont.load_default()
    y = 0
    for image, label in zip(images, labels):
        draw.text((10, y + 6), label, fill=(30, 30, 30), font=font)
        sheet.paste(image, (0, y + 36), image)
        y += image.height + 36
    sheet.save(out_path)
    return out_path
