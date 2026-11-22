"""The UV atlas of the heavy armour's base (round 374, fault 5): the islands and the texel use, and a picture of the layout.

Run: kit/run_blender.sh -b <a .blend with heavy_armour_base> -P tools/heavy_armour_uv_report.py -- <out_prefix> [RES]
Writes <out_prefix>.json ({"islands", "small_islands" (under 8 triangles), "texel_use" (the share of the RES x RES
texels inside a triangle), "triangles"}) and <out_prefix>.png (each island in its own colour on black).
An island: the triangles joined by edges whose two sides have the same UVs.
"""
import colorsys
import json
import sys

import bmesh
import bpy
import numpy as np

args = sys.argv[sys.argv.index("--") + 1:]
OUT = args[0]
RES = int(args[1]) if len(args) > 1 else 1024

obj = bpy.data.objects["heavy_armour_base"]
bm = bmesh.new()
bm.from_mesh(obj.data)
bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
bm.faces.ensure_lookup_table()
bm.faces.index_update()
uv = bm.loops.layers.uv.active
parent = list(range(len(bm.faces)))


def find(i):
    while parent[i] != i:
        parent[i] = parent[parent[i]]
        i = parent[i]
    return i


def same(a, b):
    return (a - b).length < 1e-6


for e in bm.edges:
    if len(e.link_faces) != 2:
        continue
    f, g = e.link_faces
    lf = {l.vert: l[uv].uv for l in f.loops if l.vert in e.verts}
    lg = {l.vert: l[uv].uv for l in g.loops if l.vert in e.verts}
    if all(same(lf[v], lg[v]) for v in e.verts):
        parent[find(f.index)] = find(g.index)

islands = {}
for f in bm.faces:
    islands.setdefault(find(f.index), []).append(f.index)
sizes = sorted((len(v) for v in islands.values()), reverse=True)

img = np.zeros((RES, RES, 3), np.uint8)
covered = np.zeros((RES, RES), bool)
colour = {}
for k, root in enumerate(islands):
    r, g, b = colorsys.hsv_to_rgb((k * 0.618) % 1.0, 0.65, 0.95)
    colour[root] = (int(r * 255), int(g * 255), int(b * 255))
for f in bm.faces:
    p = np.array([[l[uv].uv.x * RES, l[uv].uv.y * RES] for l in f.loops])
    x0, y0 = np.floor(p.min(0)).astype(int)
    x1, y1 = np.ceil(p.max(0)).astype(int)
    x0, y0 = max(x0, 0), max(y0, 0)
    x1, y1 = min(x1, RES - 1), min(y1, RES - 1)
    if x1 < x0 or y1 < y0:
        continue
    xs, ys = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
    (ax, ay), (bx, by), (cx, cy) = p
    d = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy)
    if abs(d) < 1e-12:
        continue
    w0 = ((by - cy) * (xs - cx) + (cx - bx) * (ys - cy)) / d
    w1 = ((cy - ay) * (xs - cx) + (ax - cx) * (ys - cy)) / d
    inside = (w0 >= 0) & (w1 >= 0) & (w0 + w1 <= 1)
    sub = covered[y0:y1 + 1, x0:x1 + 1]
    sub |= inside
    img[y0:y1 + 1, x0:x1 + 1][inside] = colour[find(f.index)]

report = {"islands": len(islands), "small_islands": sum(1 for s in sizes if s < 8), "largest": sizes[:5],
          "texel_use": round(float(covered.mean()), 4), "triangles": len(bm.faces), "res": RES}
with open(OUT + ".json", "w") as fh:
    json.dump(report, fh, indent=1)
    fh.write("\n")
pic = bpy.data.images.new("uv_layout", RES, RES, alpha=False)
rgba = np.concatenate([img.astype(np.float32) / 255.0, np.ones((RES, RES, 1), np.float32)], axis=2)
pic.pixels.foreach_set(rgba.ravel())
pic.filepath_raw = OUT + ".png"
pic.file_format = "PNG"
pic.save()
print("[uv_report]", json.dumps(report))
