#!/usr/bin/env python3
"""Round 286 shots: the walk bot's true-size tour and Bruno's review frames again, to the renders folder.

Usage: python3 -I tools/act1_true_size_sheets.py <run-dir> [folder name under act1_slice/, default true_size]
  <run-dir>/shots/true_size/*.png    one shot per camera, Lucy beside the main prop (copied as they are)
  <run-dir>/shots/review_now/*.png   Bruno's 11 review frames again (same camera, her place)
Writes ~/MEGA/glorified/renders/game/act1_slice/true_size/: the camera shots, review_pairs/<file> (his frame | now),
and two contact sheets (true_size_hold_sheet.jpg, true_size_ward_sheet.jpg).
"""
import os
import shutil
import sys

from PIL import Image, ImageDraw, ImageFont

OUT = os.path.expanduser("~/MEGA/glorified/renders/game/act1_slice/true_size")
REVIEW = os.path.expanduser("~/MEGA/glorified/renders/game/act1_slice/review")


def font(size):
    for path in ("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", "/usr/share/fonts/TTF/DejaVuSans-Bold.ttf"):
        if os.path.exists(path):
            return ImageFont.truetype(path, size)
    return ImageFont.load_default()


def label(img, text, size=34):
    d = ImageDraw.Draw(img)
    f = font(size)
    d.rectangle((0, 0, img.width, size + 18), fill=(0, 0, 0))
    d.text((14, 8), text, fill=(255, 255, 255), font=f)


def pairs(run):
    src = os.path.join(run, "shots", "review_now")
    dst = os.path.join(OUT, "review_pairs")
    os.makedirs(dst, exist_ok=True)
    n = 0
    for name in sorted(os.listdir(src)):
        before = os.path.join(REVIEW, name)
        if not name.endswith(".png") or not os.path.exists(before):
            continue
        a = Image.open(before).convert("RGB").resize((1920, 1080))
        b = Image.open(os.path.join(src, name)).convert("RGB").resize((1920, 1080))
        out = Image.new("RGB", (3840, 1080))
        out.paste(a, (0, 0))
        out.paste(b, (1920, 0))
        cam = name.split("_2026")[0]
        la = Image.new("RGB", (1920, 52))
        label(la, f"BEFORE (Bruno's walk, 2026-11-19): {cam}")
        lb = Image.new("RGB", (1920, 52))
        label(lb, f"NOW ({os.path.basename(OUT)}): {cam}")
        out.paste(la.crop((0, 0, 1920, 52)), (0, 1028))
        out.paste(lb.crop((0, 0, 1920, 52)), (1920, 1028))
        out.save(os.path.join(dst, name.replace(".png", "_pair.jpg")), quality=88)
        n += 1
    print(f"review pairs: {n} in {dst}")


def tour(run):
    src = os.path.join(run, "shots", "true_size")
    os.makedirs(OUT, exist_ok=True)
    shots = sorted(f for f in os.listdir(src) if f.endswith(".png"))
    for f in shots:
        shutil.copy2(os.path.join(src, f), os.path.join(OUT, f))
    if os.path.exists(os.path.join(src, "index.tsv")):
        shutil.copy2(os.path.join(src, "index.tsv"), os.path.join(OUT, "index.tsv"))
    for part, keep in (("hold", lambda f: f.startswith("H")), ("ward", lambda f: not f.startswith("H"))):
        sel = [f for f in shots if keep(f)]
        if not sel:
            continue
        cols, w, h = 6, 640, 360
        rows = (len(sel) + cols - 1) // cols
        sheet = Image.new("RGB", (cols * w, rows * (h + 30)), (20, 20, 22))
        d = ImageDraw.Draw(sheet)
        f = font(20)
        for i, name in enumerate(sel):
            im = Image.open(os.path.join(src, name)).convert("RGB").resize((w, h))
            x, y = (i % cols) * w, (i // cols) * (h + 30)
            sheet.paste(im, (x, y + 30))
            d.text((x + 8, y + 4), name[:-4], fill=(240, 240, 240), font=f)
        sheet.save(os.path.join(OUT, f"{os.path.basename(OUT)}_{part}_sheet.jpg"), quality=85)
    print(f"tour: {len(shots)} shots to {OUT}")


if __name__ == "__main__":
    run = sys.argv[1]
    if len(sys.argv) > 2:
        OUT = os.path.expanduser("~/MEGA/glorified/renders/game/act1_slice/" + sys.argv[2])
    tour(run)
    pairs(run)
