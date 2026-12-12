"""The H1 restraint frame v2 (T54, round 240) in parts for the break-free beat (round 283): the drain line tears out, the
straps let go one by one and the cage falls, so each is an object of its own. Reads
renders/tests/T54_hybrid_and_unique_props/props/restraint_frame_v2/restraint_frame.glb (only read) and writes
restraint_frame_parts.glb beside it: restraint_frame, filter_display, sign_plate (as built), restraint_cage (the half cage,
its stem top and the earth lead), restraint_drain (the braided drain line), restraint_strap_1..3 (the straps and their
buckles, from the top). The parts are the loose parts of the frame mesh, sorted by their bounds (Blender: z up, the front
at -Y). Run: production/kit/run_blender.sh -b --factory-startup -P tools/restraint_split.py
"""
import os

import bmesh
import bpy

SRC = os.path.expanduser('~/MEGA/glorified/renders/tests/T54_hybrid_and_unique_props/props/restraint_frame_v2/restraint_frame.glb')
OUT = SRC.replace('restraint_frame.glb', 'restraint_frame_parts.glb')
STRAPS = (1.40, 0.98, 0.48)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=SRC)
frame = bpy.data.objects['restraint_frame']
bpy.context.view_layer.objects.active = frame
for o in bpy.data.objects:
    o.select_set(o == frame)
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.mesh.separate(type='LOOSE')
bpy.ops.object.mode_set(mode='OBJECT')
parts = [o for o in bpy.data.objects if o.type == 'MESH' and o.name.startswith('restraint_frame')]


def bounds(o):
    vs = [o.matrix_world @ v.co for v in o.data.vertices]
    return [min(v[i] for v in vs) for i in range(3)], [max(v[i] for v in vs) for i in range(3)]


# The drain line's path (build_restraint.py): a braided tube, 11 mm, made of short loose segments.
DRAIN = [(0.20, -0.14, 1.56), (0.27, -0.06, 1.50), (0.29, -0.035, 1.30), (0.29, -0.035, 0.80), (0.29, -0.035, 0.40), (0.27, -0.08, 0.22), (0.20, -0.20, 0.205)]


def near_drain(c):
    best = 9.0
    for a, b in zip(DRAIN, DRAIN[1:]):
        ab = [b[i] - a[i] for i in range(3)]
        ac = [c[i] - a[i] for i in range(3)]
        t = max(0.0, min(1.0, sum(ab[i] * ac[i] for i in range(3)) / max(1e-9, sum(v * v for v in ab))))
        d = sum((ac[i] - ab[i] * t) ** 2 for i in range(3)) ** 0.5
        best = min(best, d)
    return best < 0.02


def kind(o):
    (x0, y0, z0), (x1, y1, z1) = bounds(o)
    cz = (z0 + z1) / 2
    flat = min(x1 - x0, y1 - y0, z1 - z0) < 0.002          # a single face: a post cap, a tile of the backboard mesh
    if z0 >= 1.695 and not (flat and abs((x0 + x1) / 2) > 0.2):
        return 'restraint_cage'
    centre = ((x0 + x1) / 2, (y0 + y1) / 2, cz)
    if max(x1 - x0, y1 - y0, z1 - z0) < 0.2 and near_drain(centre):
        return 'restraint_drain'
    if z1 - z0 < 0.15 and y1 < 0.0 and y0 < -0.0095:  # in front of the backboard mesh (its tiles lie at y -0.0077)
        for i, z in enumerate(STRAPS):
            if abs(cz - z) < 0.07:
                return f'restraint_strap_{i + 1}'
    return 'restraint_frame'


groups = {}
for p in parts:
    groups.setdefault(kind(p), []).append(p)
for name, objs in groups.items():
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1:
        bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    o.name = o.data.name = name
    o.data.calc_loop_triangles()
    print('[restraint_split]', name, len(objs), 'loose parts', len(o.data.loop_triangles), 'triangles', [round(v, 3) for v in bounds(o)[0] + bounds(o)[1]], flush=True)
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.gltf(filepath=OUT, export_format='GLB', use_selection=True)
print('[restraint_split] wrote', OUT, sorted(o.name for o in bpy.data.objects if o.type == 'MESH'), flush=True)
