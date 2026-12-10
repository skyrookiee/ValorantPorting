r"""Build the labeled contact sheet from a preview set's manifest.

Usage:
  python tests/calibration/make_contact_sheet.py --folder <preview folder>
"""

import argparse
import json
import os

from PIL import Image, ImageDraw, ImageFont


def parse_args():
    parser = argparse.ArgumentParser()
    parser.add_argument("--folder", required=True)
    parser.add_argument("--columns", type=int, default=4)
    parser.add_argument("--width", type=int, default=400)
    return parser.parse_args()


def font(size):
    for name in ("segoeui.ttf", "arial.ttf", "DejaVuSans.ttf"):
        try:
            return ImageFont.truetype(name, size)
        except OSError:
            continue
    return ImageFont.load_default()


def main():
    args = parse_args()
    with open(os.path.join(args.folder, "manifest.json"), encoding="utf-8") as file:
        rows = [row for row in json.load(file) if os.path.exists(row["path"])]
    if not rows:
        raise SystemExit("no preview images in manifest")
    height = round(args.width * 9 / 16)
    label_height = 34
    columns = max(1, args.columns)
    lines = (len(rows) + columns - 1) // columns
    sheet = Image.new("RGB", (columns * args.width, lines * (height + label_height)), (18, 20, 24))
    draw = ImageDraw.Draw(sheet)
    title_font = font(15)
    for index, row in enumerate(rows):
        column, line = index % columns, index // columns
        x, y = column * args.width, line * (height + label_height)
        image = Image.open(row["path"]).convert("RGB")
        image.thumbnail((args.width, height))
        sheet.paste(image, (x + (args.width - image.width) // 2, y + (height - image.height) // 2))
        label = row["label"].replace("_", " ")
        draw.text((x + 8, y + height + 8), label, fill=(235, 238, 242), font=title_font)
    path = os.path.join(args.folder, "contact_sheet.png")
    sheet.save(path)
    print("CONTACT_SHEET", path, sheet.size, "images", len(rows))


if __name__ == "__main__":
    main()
