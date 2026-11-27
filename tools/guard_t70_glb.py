"""T70 Guard: the game GLB again from the Guard's Blender file, for the game import (tools/characters.sh guard_soldier).

Run: production/kit/run_blender.sh -b --factory-startup -P tools/guard_t70_glb.py -- <guard_t70_radio.blend> <out.glb>

What it changes, and why:
1. The armature guard_rig and every mesh on it are shown and exported (in final_olive the armature was hidden, so the
   delivered GLB had no rig and no clips).
2. The copies of the clips that nothing uses (idle.001, walk.001, run.001) go: the import wants one idle, walk and run.
3. Each clip stands over its Root bone: the hips move so that the middle of the two feet, on the mean of the clip, is over
   the Root (left-right and front-back only). In the 3D Studio clips the run stood 0.52 of the height in front of the
   Root and the idle 0.13 to the side, so in the game the run body was about 1 m in front of the figure's root.
The meshes, the maps and the weights do not change (the pack and the hose are rigid on mixamorig:Spine2; the radio has
fixed weights on Spine1, LeftShoulder and Spine2).
"""
import os
import sys

import bpy
from mathutils import Vector

args = sys.argv[sys.argv.index("--") + 1:]
SRC, OUT = args[0], args[1]
HIPS, ROOT = "mixamorig:Hips", "Root"
FEET = ("mixamorig:LeftFoot", "mixamorig:RightFoot")

bpy.ops.wm.open_mainfile(filepath=SRC)
arm = bpy.data.objects["guard_rig"]
parts = [o for o in bpy.data.objects if o.type == "MESH" and any(m.type == "ARMATURE" and m.object == arm for m in o.modifiers)]
for obj in [arm] + parts:
    obj.hide_set(False)
    obj.hide_viewport = False
    obj.hide_select = False

for action in list(bpy.data.actions):
    if action.users == 0:
        print(f"[guard_t70_glb] drop the unused action {action.name}")
        bpy.data.actions.remove(action)


def fcurves(action):
    try:
        return list(action.fcurves)
    except AttributeError:
        return [c for layer in action.layers for strip in layer.strips for bag in strip.channelbags for c in bag.fcurves]


scene = bpy.context.scene
arm.data.pose_position = "POSE"
if arm.animation_data is None:
    arm.animation_data_create()
keep_action = arm.animation_data.action
hips_bone = arm.data.bones[HIPS]
to_local = (arm.matrix_world.to_3x3() @ hips_bone.matrix_local.to_3x3()).inverted()
for action in sorted(bpy.data.actions, key=lambda a: a.name):
    arm.animation_data.action = action
    if hasattr(arm.animation_data, "action_slot") and len(action.slots) > 0:
        arm.animation_data.action_slot = action.slots[0]
    f0, f1 = (int(round(x)) for x in action.frame_range)
    frames = range(f0, f1 + 1)
    off = Vector((0.0, 0.0, 0.0))
    for f in frames:
        scene.frame_set(f)
        feet = sum((arm.matrix_world @ arm.pose.bones[n].head for n in FEET), Vector()) / len(FEET)
        off += feet - arm.matrix_world @ arm.pose.bones[ROOT].head
    off /= len(frames)
    off.z = 0.0
    curves = {c.array_index: c for c in fcurves(action) if c.data_path == f'pose.bones["{HIPS}"].location'}
    if len(curves) != 3:
        raise SystemExit(f"[guard_t70_glb] {action.name}: the hips have {len(curves)} location curves, not 3")
    shift = to_local @ -off
    for i, c in curves.items():
        for k in c.keyframe_points:
            k.co.y += shift[i]
            k.handle_left.y += shift[i]
            k.handle_right.y += shift[i]
        c.update()
    print(f"[guard_t70_glb] {action.name}: frames {f0}..{f1}, the feet's middle stood {off.x:+.3f} forward, {off.y:+.3f} left of the Root "
          f"(of a 1.00 m figure): the hips moved by {(-off).x:+.3f}, {(-off).y:+.3f}")
arm.animation_data.action = keep_action

bpy.ops.object.select_all(action="DESELECT")
for obj in [arm] + parts:
    obj.select_set(True)
bpy.context.view_layer.objects.active = arm
selected = sorted(o.name for o in bpy.context.selected_objects)
if "guard_rig" not in selected:
    raise SystemExit(f"[guard_t70_glb] the armature is not selected: {selected}")

os.makedirs(os.path.dirname(OUT), exist_ok=True)
bpy.ops.export_scene.gltf(filepath=OUT, export_format="GLB", use_selection=True,
                          export_animations=True, export_animation_mode="ACTIONS", export_force_sampling=True)
print(f"[guard_t70_glb] wrote {OUT} ({os.path.getsize(OUT) // 1024} KB): {selected}, "
      f"clips {sorted(a.name for a in bpy.data.actions)}, bones {len(arm.data.bones)}")
