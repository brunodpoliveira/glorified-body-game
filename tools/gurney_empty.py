"""Round 290, item 8 (Bruno: "the gurney is empty: no body on it"): the stock gurney P19a with no body.

The source sheet (Maca_Lencol_0) is draped over a body shape. This step removes it and puts a flat sheet on the
mattress: one top face and a short hem on the four sides, with the source sheet material. The frame and the mattress
stay as they are. The output is a new GLB in the renders folder; tools/props_stock.json reads it for the gurney.

Run: bash ~/MEGA/glorified/production/kit/run_blender.sh -b --factory-startup -P tools/gurney_empty.py -- <source.glb> <out.glb>
"""
import sys

import bmesh
import bpy

SRC, OUT = sys.argv[sys.argv.index("--") + 1:][:2]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=SRC)
sheet = next(o for o in bpy.context.scene.objects if o.type == "MESH" and "Lencol" in o.name)
mattress = next(o for o in bpy.context.scene.objects if o.type == "MESH" and "Colchao" in o.name)
material = sheet.data.materials[0]
parent = sheet.parent
# The mattress top in world space: the flat sheet lies on it.
ws = [mattress.matrix_world @ v.co for v in mattress.data.vertices]
x0, x1 = min(v.x for v in ws), max(v.x for v in ws)
y0, y1 = min(v.y for v in ws), max(v.y for v in ws)
top = max(v.z for v in ws)
bpy.data.objects.remove(sheet, do_unlink=True)
over, hem, lift = 1.5, 5.0, 0.6  # source units (about 1.2 cm, 4 cm, 0.5 cm)
x0, x1, y0, y1, z = x0 - over, x1 + over, y0 - over, y1 + over, top + lift
mesh = bpy.data.meshes.new("Maca_Lencol_flat")
bm = bmesh.new()
uv = bm.loops.layers.uv.new("UVMap")
corners = [(x0, y0), (x1, y0), (x1, y1), (x0, y1)]
def face(points):
    verts = [bm.verts.new(p) for p in points]
    f = bm.faces.new(verts)
    for loop in f.loops:
        co = loop.vert.co
        # One plain square of cloth in the source atlas (u 0.015 to 0.225, v 0.37 to 0.62): the atlas also holds the pieces of
        # the draped sheet, which showed as patches on a flat sheet.
        loop[uv].uv = (0.015 + 0.21 * (co.x - x0) / (x1 - x0), 0.37 + 0.25 * (co.y - y0) / (y1 - y0))
    return f
face([(x, y, z) for x, y in corners])
for i in range(4):
    (ax, ay), (bx, by) = corners[i], corners[(i + 1) % 4]
    face([(bx, by, z), (ax, ay, z), (ax, ay, z - hem), (bx, by, z - hem)])
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
bm.to_mesh(mesh)
bm.free()
mesh.materials.append(material)
flat = bpy.data.objects.new("Maca_Lencol_flat", mesh)
bpy.context.scene.collection.objects.link(flat)
# The flat sheet faces up: a top normal that points down would draw dark.
if mesh.polygons[0].normal.z < 0:
    for p in mesh.polygons: p.flip()
print(f"[gurney_empty] the body sheet removed; a flat sheet {x1 - x0:.1f} x {y1 - y0:.1f} at z {z:.1f} (mattress top {top:.1f})")
bpy.ops.export_scene.gltf(filepath=OUT, export_format="GLB")
print("[gurney_empty] wrote", OUT)
