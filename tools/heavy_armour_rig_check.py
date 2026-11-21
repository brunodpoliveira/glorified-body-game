"""A check of the heavy armour rig in Blender (round 369): the bone of each vertex as a colour, and a hard test pose.

Run: kit/run_blender.sh -b <out_dir>/heavy_armour_rigged.blend -P tools/heavy_armour_rig_check.py -- <shots_dir>
Writes rig_weights_{front,side,back}.png (one flat colour for each bone; the slabs in grey) and
rig_pose_{front,side}.png (the arms forward 70 degrees, the left elbow 80, the right knee 90, the left hip forward 45,
the torso turned 25: every joint far past a walk).
"""
import colorsys
import math
import os
import sys

import bpy
from mathutils import Euler

out = sys.argv[sys.argv.index("--") + 1]
os.makedirs(out, exist_ok=True)
base = bpy.data.objects["heavy_armour_base"]
arm = bpy.data.objects["Armature"]
me = base.data
names = [g.name for g in base.vertex_groups]
colour = {}
for i, n in enumerate(sorted(names)):
    r, g, b = colorsys.hsv_to_rgb((i * 0.618) % 1.0, 0.75, 0.95)
    colour[base.vertex_groups[n].index] = (r, g, b, 1.0)
attr = me.color_attributes.new("bone", "BYTE_COLOR", "POINT")
for v in me.vertices:
    gi = max(v.groups, key=lambda g: g.weight).group if v.groups else None
    attr.data[v.index].color = colour.get(gi, (1, 1, 1, 1))
me.color_attributes.active_color = attr

sc = bpy.context.scene
sc.render.engine = "BLENDER_WORKBENCH"
sc.display.shading.light = "STUDIO"
sc.render.resolution_x = 900
sc.render.resolution_y = 1000
cam_data = bpy.data.cameras.new("check")
cam_data.type = "ORTHO"
cam_data.ortho_scale = 2.9
cam = bpy.data.objects.new("check", cam_data)
sc.collection.objects.link(cam)
sc.camera = cam
VIEWS = {"front": ((0, -6, 1.4), (90, 0, 0)), "side": ((6, 0, 1.4), (90, 0, 90)), "back": ((0, 6, 1.4), (90, 0, 180))}


def shoot(prefix, views, mode):
    sc.display.shading.color_type = mode
    for name in views:
        loc, rot = VIEWS[name]
        cam.location = loc
        cam.rotation_euler = Euler([math.radians(a) for a in rot])
        sc.render.filepath = os.path.join(out, f"{prefix}_{name}.png")
        bpy.ops.render.render(write_still=True)


# The slabs and the pack show their own grey in the vertex mode (no colour attribute): grey plates over the colours.
shoot("rig_weights", ["front", "side", "back"], "VERTEX")


def turn(bone, x=0.0, y=0.0, z=0.0):
    pb = arm.pose.bones[bone]
    pb.rotation_mode = "XYZ"
    pb.rotation_euler = Euler((math.radians(x), math.radians(y), math.radians(z)))


turn("mixamorig:LeftArm", x=70)
turn("mixamorig:RightArm", x=70)
turn("mixamorig:LeftForeArm", x=80)
turn("mixamorig:RightLeg", x=-90)
turn("mixamorig:LeftUpLeg", x=45)
turn("mixamorig:Spine1", y=25)
bpy.context.view_layer.update()
shoot("rig_pose", ["front", "side"], "TEXTURE")
print("[rig_check] done", out)
