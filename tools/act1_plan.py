#!/usr/bin/env python3
"""The top-down plan of the Act1 slice (round 276): every room of the stretched layout with its id and its size in
metres, the greybox outline under it, the doors. Reads Assets/_Game/Resources/Map/act1_layout.json (Act1World.BuildAll).
Run: python3 -I tools/act1_plan.py [layout.json] [out.png]"""
import json
import os
import sys

from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, '..', 'Assets', '_Game', 'Resources', 'Map', 'act1_layout.json')
OUT = sys.argv[2] if len(sys.argv) > 2 else os.path.expanduser('~/MEGA/glorified/renders/game/act1_slice/act1_slice_plan.png')
S = 12  # pixels per metre
F = '/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf'
FB = '/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf'

d = json.load(open(SRC))
rooms = d['rooms']
xs = [r['x0'] for r in rooms] + [r['x1'] for r in rooms]
zs = [r['z0'] for r in rooms] + [r['z1'] for r in rooms]
pad, top = 40, 110
x0, x1, z0, z1 = min(xs), max(xs), min(zs), max(zs)
W, H = max(1300, int((x1 - x0) * S) + 2 * pad), int((z1 - z0) * S) + pad + top
img = Image.new('RGB', (W, H), (14, 14, 16))
g = ImageDraw.Draw(img)
fid, fs, fh, ft = ImageFont.truetype(FB, 15), ImageFont.truetype(F, 11), ImageFont.truetype(FB, 24), ImageFont.truetype(F, 13)


def P(x, z):
    return pad + (x - x0) * S, top + (z1 - z) * S


g.text((pad, 20), 'THE ACT 1 SLICE: floor 2 stretched by the layout table (round 276)', font=fh, fill=(235, 235, 235))
g.text((pad, 54), 'Every room at its stretched size in metres (width x depth). The thin grey line: the greybox size, from the same corner. '
       'Rooms x1.5, corridors 3 to 4 m, the tube 2.4 m, W16 14 m deep for the pods.', font=ft, fill=(170, 170, 175))
g.text((pad, 74), 'Bands: ' + '; '.join(f"{b['axis']} {b['from']:g} to {b['to']:g} x{b['scale']:.3g}" for b in d['bands']) +
       f"; the rest x{d['default_scale']:g}. Source: {os.path.basename(SRC)}", font=fs, fill=(140, 140, 150))
hold = {'H1', 'H2', 'H2b', 'H3', 'H3b', 'H4', 'H5', 'HT', 'H6', 'H7', 'H8', 'H9'}
for r in rooms:
    a, b = P(r['x0'], r['z1']), P(r['x1'], r['z0'])
    fill = (46, 40, 60) if r['id'] in hold else (34, 46, 60)
    if r['id'] == 'S1':
        fill = (40, 40, 40)
    g.rectangle([a, b], fill=fill, outline=(160, 170, 185), width=2)
for r in rooms:
    if r.get('greybox'):
        gx0, gz0, gx1, gz1 = r['greybox']
        # the greybox outline, drawn at the room's stretched south-west corner, for the size compare
        a = P(r['x0'], r['z0'] + (gz1 - gz0))
        b = P(r['x0'] + (gx1 - gx0), r['z0'])
        g.rectangle([a, b], outline=(90, 90, 96), width=1)
for r in rooms:
    for dd in r['doors']:
        cx, cz = P(dd['x'], dd['z'])
        hw = dd['width'] * S / 2
        col = (240, 120, 60) if dd['fire'] else (230, 230, 230)
        if dd['side'] in 'NS':
            g.line([(cx - hw, cz), (cx + hw, cz)], fill=col, width=4)
        else:
            g.line([(cx, cz - hw), (cx, cz + hw)], fill=col, width=4)
for r in rooms:
    cx, cz = P((r['x0'] + r['x1']) / 2, (r['z0'] + r['z1']) / 2)
    label = f"{r['width']:.1f} x {r['depth']:.1f}"
    g.text((cx, cz - 9), r['id'], font=fid, fill=(255, 255, 255), anchor='mm')
    g.text((cx, cz + 8), label, font=fs, fill=(200, 205, 215), anchor='mm')
os.makedirs(os.path.dirname(OUT), exist_ok=True)
img.save(OUT)
print(OUT, img.size)
