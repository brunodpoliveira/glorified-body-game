#!/usr/bin/env python3
"""The sheet of the T59 sign stills (Act1Stills.Signs): for each sign, the close view over the crop of the camera that shows it best.

Run: python3 -I tools/t59_signs_sheet.py <stills dir (runs/stills/signs)> <out.jpg>
Reads signs.tsv in the stills dir. A tile: the close view, then the crop of the camera frame around the sign (its box x 2.2, 16:9),
then the room, the name, the plate and the capital height in px at 1080p (red under 14 px).
"""
import csv
import os
import sys
from PIL import Image, ImageDraw, ImageFont

TW, TH, LABEL, COLS = 400, 225, 34, 6


def font(size):
    for p in ("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", "/usr/share/fonts/TTF/DejaVuSans.ttf"):
        if os.path.exists(p):
            return ImageFont.truetype(p, size)
    return ImageFont.load_default()


def crop(img, row):
    try:
        x0, y0, x1, y1 = (float(row[k]) for k in ("x0", "y0", "x1", "y1"))
    except (KeyError, ValueError):
        return None
    cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
    w = max((x1 - x0) * 2.2, (y1 - y0) * 2.2 * 16 / 9, 240)
    h = w * 9 / 16
    w, h = min(w, img.width), min(h, img.height)
    left = min(max(0, cx - w / 2), img.width - w)
    top = min(max(0, cy - h / 2), img.height - h)
    return img.crop((int(left), int(top), int(left + w), int(top + h)))


def main():
    src, out = sys.argv[1], sys.argv[2]
    rows = list(csv.DictReader(open(os.path.join(src, "signs.tsv")), delimiter="\t"))
    n = len(rows)
    lines = (n + COLS - 1) // COLS
    sheet = Image.new("RGB", (COLS * TW, lines * (2 * TH + LABEL)), (24, 24, 26))
    d = ImageDraw.Draw(sheet)
    f1, f2 = font(14), font(12)
    for i, r in enumerate(rows):
        x, y = (i % COLS) * TW, (i // COLS) * (2 * TH + LABEL)
        close = os.path.join(src, r["file"] + "_close.png")
        if os.path.exists(close):
            sheet.paste(Image.open(close).convert("RGB").resize((TW, TH), Image.LANCZOS), (x, y))
        cam = os.path.join(src, r["file"] + "_cam.png")
        c = crop(Image.open(cam).convert("RGB"), r) if os.path.exists(cam) else None
        if c is not None:
            sheet.paste(c.resize((TW, TH), Image.LANCZOS), (x, y + TH))
        else:
            d.text((x + 8, y + TH + 8), "no camera shows it", fill=(200, 80, 80), font=f1)
        px = float(r["cap_px"] or 0)
        own = r["plate"] == "own"
        tag = "own texture" if own else f"cap {px:.1f} px"
        col = (230, 230, 230) if own or px >= 13.95 or px == 0 else (255, 90, 80)
        d.text((x + 4, y + 2 * TH + 2), f"{r['room']} {r['sign']}"[:48], fill=(255, 220, 90), font=f1)
        d.text((x + 4, y + 2 * TH + 18), f"{r['plate']}  {tag}  {r['camera']}"[:60], fill=col, font=f2)
        d.rectangle((x, y, x + TW - 1, y + 2 * TH + LABEL - 1), outline=(60, 60, 64))
    os.makedirs(os.path.dirname(out), exist_ok=True)
    sheet.save(out, quality=88)
    print(f"{n} signs -> {out} ({sheet.width} x {sheet.height})")


if __name__ == "__main__":
    main()
