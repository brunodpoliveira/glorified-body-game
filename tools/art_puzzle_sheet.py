#!/usr/bin/env python3
"""The tall frame sheets of a before/after still set, for Bruno's phone (no GIFs: one tall labelled JPG a sheet).

Usage: python3 -I tools/art_puzzle_sheet.py <folder> <title> [<before> <after>] [--per N]
  <folder>/<before>_<view>.png and <folder>/<after>_<view>.png: one row a view, the two states side by side.
  The defaults are a_built and b_solved (Act1ArtPuzzleLock.Stills). A view with one state only gets one picture.
Writes <folder>/sheet_1.jpg, sheet_2.jpg, ... with N rows each (default 6).
"""
import glob
import os
import sys

from PIL import Image, ImageDraw, ImageFont

W = 720            # the width of one picture on the sheet
PAD, HEAD, LABEL = 16, 70, 34


def font(size):
    for path in ("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", "/usr/share/fonts/TTF/DejaVuSans-Bold.ttf"):
        if os.path.exists(path):
            return ImageFont.truetype(path, size)
    return ImageFont.load_default()


def main():
    args = [a for a in sys.argv[1:]]
    per = 6
    if '--per' in args:
        i = args.index('--per')
        per = int(args[i + 1])
        del args[i:i + 2]
    folder, title = args[0], args[1]
    before, after = (args[2], args[3]) if len(args) >= 4 else ('a_built', 'b_solved')
    views = sorted({os.path.basename(p)[len(s) + 1:-4] for s in (before, after)
                    for p in glob.glob(os.path.join(folder, s + '_*.png'))})
    if not views:
        sys.exit(f'no stills in {folder}')
    rows = []
    for v in views:
        pics = [(s, os.path.join(folder, f'{s}_{v}.png')) for s in (before, after)]
        rows.append((v, [(s, Image.open(p).convert('RGB')) for s, p in pics if os.path.exists(p)]))
    f_head, f_label = font(30), font(20)
    for n in range(0, len(rows), per):
        chunk = rows[n:n + per]
        sized = []
        for v, pics in chunk:
            scaled = [(s, im.resize((W, round(im.height * W / im.width)))) for s, im in pics]
            sized.append((v, scaled, max(im.height for _, im in scaled)))
        width = PAD + 2 * (W + PAD)
        height = HEAD + sum(LABEL + h + PAD for _, _, h in sized)
        sheet = Image.new('RGB', (width, height), (18, 18, 20))
        d = ImageDraw.Draw(sheet)
        d.text((PAD, 18), f'{title} ({n // per + 1})', fill='white', font=f_head)
        y = HEAD
        for v, scaled, h in sized:
            for i, (s, im) in enumerate(scaled):
                x = PAD + i * (W + PAD)
                d.text((x, y + 6), f'{v}: {s.split("_", 1)[-1]}', fill=(255, 220, 140), font=f_label)
                sheet.paste(im, (x, y + LABEL))
            y += LABEL + h + PAD
        out = os.path.join(folder, f'sheet_{n // per + 1}.jpg')
        sheet.save(out, quality=88)
        print(out)


if __name__ == '__main__':
    main()
