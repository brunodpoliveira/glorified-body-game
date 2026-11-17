#!/usr/bin/env python3
"""T51 stock props, the contact sheet of the Unity check shots (GlorifiedBody.Editor.Props.StockProps.Sheet).

Usage: python3 -I tools/props_stock_sheet.py <shots dir> <props_manifest.json> <out.png>

Top: one cell for each prop, the FRONT view (the camera on +z: the front of the model) and a three-quarter view, with
the name, the T51 code, the size in metres (width x height x depth), the triangles and the maps.
Bottom: the line-up, every prop at its true size beside a 1.70 m figure, each with its name.
"""
import json
import os
import sys

from PIL import Image, ImageDraw, ImageFont

shots, manifest_path, out = sys.argv[1:4]
props = json.load(open(manifest_path))["props"]
try:
    F = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 15)
    FB = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 17)
    FL = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 22)
    FT = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 34)
except OSError:
    F = FB = FL = FT = ImageFont.load_default()

T, COLS, PAD, LAB = 300, 5, 10, 64
cw, ch = 2 * T + 4, T + LAB
rows = (len(props) + COLS - 1) // COLS
W = COLS * (cw + PAD) + PAD
lineup = os.path.join(shots, "lineup.png")
lu = Image.open(lineup).convert("RGB") if os.path.exists(lineup) else None
lu_h = 0
if lu is not None:
    scale = (W - 2 * PAD) / lu.width
    lu_h = round(lu.height * scale)
HEAD = 60
sheet = Image.new("RGB", (W, HEAD + rows * (ch + PAD) + PAD + (lu_h + 60 if lu else 0)), (22, 22, 24))
d = ImageDraw.Draw(sheet)
d.text((PAD, 12), f"T51 stock props in Unity: {len(props)} prefabs (Assets/_Game/Art/Shared/Props). FRONT (camera on +z) | THREE-QUARTER", font=FT, fill=(235, 200, 120))
missing = []
for i, p in enumerate(props):
    x, y = PAD + (i % COLS) * (cw + PAD), HEAD + PAD + (i // COLS) * (ch + PAD)
    for j, view in enumerate(("front", "three_quarter")):
        f = os.path.join(shots, f"{p['thing']}_{view}.png")
        if os.path.exists(f):
            im = Image.open(f).convert("RGB").resize((T, T), Image.LANCZOS)
            sheet.paste(im, (x + j * (T + 4), y))
        else:
            missing.append(f)
            d.rectangle((x + j * (T + 4), y, x + j * (T + 4) + T, y + T), outline=(200, 60, 60), width=3)
    s = p["size_m"]  # Blender x (width), y (depth), z (height)
    maps = sorted({k for m in p["materials"] for k in ("BaseColor", "Normal", "MetallicSmoothness", "Occlusion", "Emission") if m.get("maps", {}).get(k)})
    short = {"BaseColor": "C", "Normal": "N", "MetallicSmoothness": "MS", "Occlusion": "AO", "Emission": "E"}
    d.text((x, y + T + 4), f"{p['thing']}  {p['code']}", font=FB, fill=(235, 200, 120))
    d.text((x, y + T + 25), f"{s[0]:.2f} w x {s[2]:.2f} h x {s[1]:.2f} d m   {p['tris']:,} tris   {len(p['materials'])} mat   "
           f"{'+'.join(short[k] for k in ('BaseColor', 'Normal', 'MetallicSmoothness', 'Occlusion', 'Emission') if k in maps)}",
           font=F, fill=(220, 220, 220))
    extra = []
    if p["tris"] < p["tris_source"]:
        extra.append(f"decimated from {p['tris_source']:,}")
    if p["mount"] != "floor":
        extra.append(p["mount"] + " mount")
    if any(m.get("alpha_mode") != "opaque" for m in p["materials"]):
        extra.append("alpha: " + ", ".join(sorted({m['alpha_mode'] for m in p['materials'] if m.get('alpha_mode') != 'opaque'})))
    if extra:
        d.text((x, y + T + 44), "; ".join(extra), font=F, fill=(160, 190, 230))
if lu is not None:
    y0 = HEAD + rows * (ch + PAD) + PAD + 10
    d.text((PAD, y0), "THE LINE-UP: true sizes, front view, the red capsule is 1.70 m (Lucy's height)", font=FT, fill=(235, 200, 120))
    y0 += 48
    big = lu.resize((W - 2 * PAD, lu_h), Image.LANCZOS)
    sheet.paste(big, (PAD, y0))
    jl = os.path.join(shots, "lineup.json")
    if os.path.exists(jl):
        labels = json.load(open(jl))
        k = (W - 2 * PAD) / labels["width"]
        for n, lab in enumerate(labels["labels"]):
            u, v = PAD + lab["u"] * k, y0 + lab["v"] * k + 4 + (n % 2) * 20  # two lines, so small neighbours do not overlap
            text = lab["thing"]
            w = d.textlength(text, font=F)
            d.rectangle((u - w / 2 - 3, v, u + w / 2 + 3, v + 18), fill=(0, 0, 0))
            d.text((u - w / 2, v), text, font=F, fill=(255, 230, 150))
sheet.save(out, optimize=True)
print(f"[props_stock_sheet] {out}: {len(props)} props, {sheet.size[0]} x {sheet.size[1]} px, {len(missing)} missing shots")
