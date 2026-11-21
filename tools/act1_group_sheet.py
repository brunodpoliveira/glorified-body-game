#!/usr/bin/env python3
"""Round 295 shots: the walk bot's true-size shots of a group of rooms, copied to the renders folder with a contact sheet.

Usage: python3 -I tools/act1_group_sheet.py <run-dir> <group> <room> [<room> ...]
  <run-dir>/shots/true_size/<room>_*.png  one shot per camera, Lucy beside the main prop
Writes ~/MEGA/glorified/renders/game/act1_slice/r295/<group>/: the shots of those rooms (true size) and <group>_sheet.jpg.
The env ACT1_SHEET_ROUND names another round folder (r300: the frame rule).
"""
import os
import shutil
import sys

from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.expanduser("~/MEGA/glorified/renders/game/act1_slice/" + os.environ.get("ACT1_SHEET_ROUND", "r295"))


def font(size):
    for path in ("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", "/usr/share/fonts/TTF/DejaVuSans-Bold.ttf"):
        if os.path.exists(path):
            return ImageFont.truetype(path, size)
    return ImageFont.load_default()


def main():
    run, group, rooms = sys.argv[1], sys.argv[2], sys.argv[3:]
    src = os.path.join(run, "shots", "true_size")
    out = os.path.join(ROOT, group)
    os.makedirs(out, exist_ok=True)
    picked = []
    for name in sorted(os.listdir(src)):
        if not name.endswith(".png"):
            continue
        room = name.split("_Cam_")[0] if "_Cam_" in name else name.split("_")[0]
        if room in rooms:
            shutil.copy2(os.path.join(src, name), os.path.join(out, name))
            picked.append(name)
    if not picked:
        sys.exit(f"no shots of {rooms} in {src}")
    cols, tw, th = 5, 384, 216
    rows = (len(picked) + cols - 1) // cols
    sheet = Image.new("RGB", (cols * tw, rows * (th + 22)), (12, 12, 14))
    d = ImageDraw.Draw(sheet)
    f = font(14)
    for i, name in enumerate(picked):
        img = Image.open(os.path.join(out, name)).convert("RGB").resize((tw, th))
        x, y = (i % cols) * tw, (i // cols) * (th + 22)
        sheet.paste(img, (x, y + 22))
        d.text((x + 4, y + 3), name[:-4], fill=(230, 230, 230), font=f)
    path = os.path.join(out, f"{group}_sheet.jpg")
    sheet.save(path, quality=88)
    print(f"{len(picked)} shots -> {out}; sheet {path}")


if __name__ == "__main__":
    main()
