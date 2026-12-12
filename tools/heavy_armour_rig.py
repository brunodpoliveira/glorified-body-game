"""The rig of Lucy's heavy armour (round 369, Bruno: "rig it next, with lucy's animations"): Blender step 2 of tools/heavy_armour.sh.

Run: kit/run_blender.sh -b <out_dir>/heavy_armour_game.blend -P tools/heavy_armour_rig.py -- <out_dir> <lucy GLB>

1. The skeleton: Lucy's 23 bones (Root and the 22 mixamorig bones of the T53 lucy_bare file), the same names and the same
   parents, so Unity's Humanoid maps it as it maps her and her clips retarget to the 2.7 m suit. The joints are placed on
   the suit: fixed heights from the orthographic views, the x and y of each joint from the centre of the mesh slice there.
2. The weights are rigid (a hard metal suit bends only at its joints): every vertex of the base follows ONE bone, chosen
   by region (legs below the hips, arms outside the torso, the torso by height). Only the triangles that cross a joint
   stretch.
3. The slabs and the power pack are not skinned: each one is parented to the bone of the part under it, with its origin
   at its centre, so a later script can detach it (round 355).
4. Out: <out_dir>/heavy_armour_rigged.fbx (no clips: the suit plays Lucy's controller), heavy_armour_rigged.blend (the
   record) and heavy_armour.rig.json (the joints, the bone of each slab, the vertices of each bone).
"""
import json
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

args = sys.argv[sys.argv.index("--") + 1:]
OUT, LUCY = args[0], args[1]


def log(*x):
    print("[heavy_armour_rig]", *x, flush=True)


base = bpy.data.objects["heavy_armour_base"]
verts = [base.matrix_world @ v.co for v in base.data.vertices]


def slice_centre(zlo, zhi, side, xmin, xmax=9.0, y=None):
    """The mean x and y of the base vertices in a band of height, on one side (+1 the suit's left, +x; -1 its right)."""
    pts = [v for v in verts if zlo <= v.z <= zhi and xmin <= v.x * side <= xmax and (y is None or y[0] <= v.y <= y[1])]
    if not pts:
        raise SystemExit(f"no vertices in z {zlo}..{zhi}, side {side}, x {xmin}..{xmax}")
    return Vector((sum(p.x for p in pts) / len(pts), sum(p.y for p in pts) / len(pts), (zlo + zhi) / 2)), len(pts)


# --- 1. the joints (Blender: z up, the suit faces -y, its left at +x). The heights from the orthographic views of
# renders/tests/T63_heavy_armour/unity_import (a 10 cm grid): the crotch at 1.05, the knee seam at 0.70, the ankle at 0.14,
# the waist ring at 1.50, the neck ring at 2.12, the shoulder cap at 1.93, the elbow ring at 1.52, the wrist at 1.00.
Z = {"hips": 1.12, "upleg": 1.06, "knee": 0.70, "ankle": 0.14, "spine": 1.28, "spine1": 1.50, "spine2": 1.74,
     "neck": 2.12, "head": 2.22, "head_top": 2.47, "clavicle": 1.93, "shoulder": 1.93, "elbow": 1.52, "wrist": 1.00,
     "hand_end": 0.74}
J = {}
J["Root"] = Vector((0.0, 0.0, 0.0))
J["mixamorig:Hips"] = Vector((0.0, 0.0, Z["hips"]))
J["mixamorig:Spine"] = Vector((0.0, 0.0, Z["spine"]))
J["mixamorig:Spine1"] = Vector((0.0, 0.0, Z["spine1"]))
J["mixamorig:Spine2"] = Vector((0.0, 0.0, Z["spine2"]))
J["mixamorig:Neck"] = Vector((0.0, 0.0, Z["neck"]))
J["mixamorig:Head"] = Vector((0.0, 0.0, Z["head"]))
for side, s in (("Left", 1), ("Right", -1)):
    knee, _ = slice_centre(Z["knee"] - 0.04, Z["knee"] + 0.04, s, 0.06, 0.6)
    ankle, _ = slice_centre(Z["ankle"] - 0.03, Z["ankle"] + 0.03, s, 0.06, 0.6)
    hip, _ = slice_centre(Z["upleg"] - 0.12, Z["upleg"] - 0.06, s, 0.06, 0.5)
    J[f"mixamorig:{side}UpLeg"] = Vector((hip.x, hip.y, Z["upleg"]))
    J[f"mixamorig:{side}Leg"] = Vector((knee.x, knee.y, Z["knee"]))
    J[f"mixamorig:{side}Foot"] = Vector((ankle.x, ankle.y, Z["ankle"]))
    J[f"mixamorig:{side}ToeBase"] = Vector((ankle.x, ankle.y - 0.17, 0.05))
    elbow, _ = slice_centre(Z["elbow"] - 0.04, Z["elbow"] + 0.04, s, 0.46, 1.0)
    wrist, _ = slice_centre(Z["wrist"] - 0.04, Z["wrist"] + 0.04, s, 0.46, 1.0)
    shoulder, _ = slice_centre(Z["shoulder"] - 0.05, Z["shoulder"] + 0.05, s, 0.48, 0.8)
    J[f"mixamorig:{side}Shoulder"] = Vector((s * 0.12, 0.0, Z["clavicle"]))
    J[f"mixamorig:{side}Arm"] = Vector((shoulder.x, shoulder.y, Z["shoulder"]))
    J[f"mixamorig:{side}ForeArm"] = Vector((elbow.x, elbow.y, Z["elbow"]))
    J[f"mixamorig:{side}Hand"] = Vector((wrist.x, wrist.y, Z["wrist"]))
for k, v in J.items():
    log("joint", k, tuple(round(c, 3) for c in v))

# The tails: toward the child (Lucy's chain), the ends along the last bone.
CHILD = {
    "Root": None, "mixamorig:Hips": "mixamorig:Spine", "mixamorig:Spine": "mixamorig:Spine1",
    "mixamorig:Spine1": "mixamorig:Spine2", "mixamorig:Spine2": "mixamorig:Neck", "mixamorig:Neck": "mixamorig:Head",
    "mixamorig:Head": None,
}
PARENT = {
    "Root": None, "mixamorig:Hips": "Root", "mixamorig:Spine": "mixamorig:Hips", "mixamorig:Spine1": "mixamorig:Spine",
    "mixamorig:Spine2": "mixamorig:Spine1", "mixamorig:Neck": "mixamorig:Spine2", "mixamorig:Head": "mixamorig:Neck",
}
for side in ("Left", "Right"):
    p = f"mixamorig:{side}"
    CHILD.update({p + "UpLeg": p + "Leg", p + "Leg": p + "Foot", p + "Foot": p + "ToeBase", p + "ToeBase": None,
                  p + "Shoulder": p + "Arm", p + "Arm": p + "ForeArm", p + "ForeArm": p + "Hand", p + "Hand": None})
    PARENT.update({p + "UpLeg": "mixamorig:Hips", p + "Leg": p + "UpLeg", p + "Foot": p + "Leg", p + "ToeBase": p + "Foot",
                   p + "Shoulder": "mixamorig:Spine2", p + "Arm": p + "Shoulder", p + "ForeArm": p + "Arm",
                   p + "Hand": p + "ForeArm"})


def tail_of(name):
    c = CHILD[name]
    if c:
        return J[c]
    if name == "Root":
        return Vector((0.0, 0.4, 0.0))  # Lucy's Root lies along the floor, to her back
    if name == "mixamorig:Head":
        return Vector((0.0, 0.0, Z["head_top"]))
    if name.endswith("ToeBase"):
        return J[name] + Vector((0.0, -0.12, 0.0))
    if name.endswith("Hand"):
        return Vector((J[name].x, J[name].y - 0.04, Z["hand_end"]))
    raise KeyError(name)


# Lucy's file gives the names and the order of the bones (a check: the same set).
bpy.ops.import_scene.gltf(filepath=LUCY)
lucy_arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
lucy_bones = [b.name for b in lucy_arm.data.bones]
assert set(lucy_bones) == set(J), f"Lucy's bones differ: {sorted(set(lucy_bones) ^ set(J))}"
lucy_parents = {b.name: (b.parent.name if b.parent else None) for b in lucy_arm.data.bones}
assert lucy_parents == PARENT, "Lucy's hierarchy differs"
for o in list(bpy.data.objects):
    if o.name not in ("heavy_armour_base",) and o.get("slab") is None and o.name != "power_pack" and not o.name.startswith("slab_"):
        bpy.data.objects.remove(o, do_unlink=True)
for a in list(bpy.data.actions):
    bpy.data.actions.remove(a)

arm_data = bpy.data.armatures.new("heavy_armour_rig")
arm = bpy.data.objects.new("Armature", arm_data)
bpy.context.scene.collection.objects.link(arm)
bpy.context.view_layer.objects.active = arm
for o in bpy.context.scene.objects:
    o.select_set(o == arm)
bpy.ops.object.mode_set(mode="EDIT")
eb = {}
for name in lucy_bones:  # Lucy's order
    b = arm_data.edit_bones.new(name)
    b.head = J[name]
    b.tail = tail_of(name)
    eb[name] = b
for name, b in eb.items():
    if PARENT[name]:
        b.parent = eb[PARENT[name]]
        b.use_connect = False
# The rolls: the z axis of each bone toward the suit's front (-y) for the chain bones, as a mixamo rig keeps them.
for name, b in eb.items():
    b.align_roll(Vector((0.0, -1.0, 0.0)) if abs(b.vector.normalized().y) < 0.9 else Vector((0.0, 0.0, 1.0)))
bpy.ops.object.mode_set(mode="OBJECT")
log("bones", len(arm_data.bones))

# --- 2. the rigid weights of the base: rigid pieces
# A hard metal suit bends only at its joints (round 369). Three steps:
# 1. The mesh is cut along the joint planes (the heights of the knee, the ankle, the hip, the waist, the neck, the elbow,
#    the wrist), so no triangle crosses a joint.
# 2. Each triangle goes to a part by its centre: the torso, an arm or a leg, by the nearest line, the distance divided by
#    the radius of the part (the torso about 0.42 m on each side, a limb 0.17 m), so a triangle on the forearm goes to the
#    arm and one on the hip to the torso. Then to a bone of that part by the same planes: the pelvis to the hips, the belly
#    band to Spine, the whole upper box from the waist ring to the neck ring to Spine2 (rigid; Spine1 bends it at the waist
#    ring), the shoulder caps above the cap plane to the clavicles with the pads (round 374). The toes take no vertices (the foot is one block).
#    Two passes of a majority vote over the neighbour triangles remove single stray triangles.
# 3. The mesh is cut along the edges between two bones. Every vertex then follows ONE bone (weight 1), so no triangle
#    stretches: at a bent joint the two pieces turn against each other, as metal parts do.
import bmesh  # noqa: E402

# "cap" (round 374, fault 3): the shoulder cap above it rides the clavicle with the shoulder pad (slabs 3 and 4), so the
# cap no longer pushes into the pad when the arm swings; the upper arm below it turns under the cap. The same height as
# HeavyArmourMeasure.CapHeight.
PLANES = {"ankle": Z["ankle"] + 0.03, "knee": Z["knee"], "hip": 1.03, "spine": Z["spine"], "waist": Z["spine1"],
          "elbow": Z["elbow"], "wrist": Z["wrist"], "neck": Z["neck"], "head": Z["head"] - 0.03, "cap": 1.86}
TORSO = (Vector((0.0, 0.0, 0.9)), Vector((0.0, 0.0, Z["head_top"])))
LIMBS = {}
for side in ("Left", "Right"):
    p = f"mixamorig:{side}"
    LIMBS[(side, "arm")] = ([p + "Arm", p + "ForeArm", p + "Hand"], 0.17)
    SHOULDERS = [f"mixamorig:{x}Shoulder" for x in ("Left", "Right")]
    LIMBS[(side, "leg")] = ([p + "UpLeg", p + "Leg", p + "Foot"], 0.18)
BONES = ["mixamorig:Hips", "mixamorig:Spine", "mixamorig:Spine2", "mixamorig:Neck", "mixamorig:Head"] + \
    [b for bones, _ in LIMBS.values() for b in bones] + SHOULDERS
groups = {name: base.vertex_groups.new(name=name) for name in BONES}
segments = {name: (J[name], tail_of(name)) for name in BONES if name not in SHOULDERS}


def seg_dist(v, a, b):
    ab = b - a
    t = max(0.0, min(1.0, (v - a).dot(ab) / ab.length_squared))
    return (v - (a + ab * t)).length


def part_of(v):
    if v.z >= Z["neck"] - 0.02 and v.y > 0.2 and abs(v.x) > 0.15:
        return "antenna"  # the antenna mast stands on the back of the torso
    part, score = "torso", seg_dist(v, *TORSO) / 0.42
    for key, (bones, radius) in LIMBS.items():
        d = min(seg_dist(v, *segments[b]) for b in bones) / radius
        if d < score:
            part, score = key, d
    # The hip joint is the plane: below it a leg, above it the torso.
    if part == "torso" and v.z < PLANES["hip"]:
        part = ("Left" if v.x > 0 else "Right", "leg")
    elif part != "torso" and part[1] == "leg" and v.z >= PLANES["hip"]:
        part = "torso"
    return part


def bone_in(part, v):
    if part == "antenna":
        return "mixamorig:Spine2"
    if part == "torso":
        if v.z < PLANES["spine"]:
            return "mixamorig:Hips"
        if v.z < PLANES["waist"]:
            return "mixamorig:Spine"
        if v.z < PLANES["neck"]:
            return "mixamorig:Spine2"
        return "mixamorig:Neck" if v.z < PLANES["head"] else "mixamorig:Head"
    side, kind = part
    p = f"mixamorig:{side}"
    if kind == "arm":
        if v.z >= PLANES["cap"] and not os.environ.get("HA_CAP_ON_ARM"):  # HA_CAP_ON_ARM=1: the round 369 rig, for a comparison
            return p + "Shoulder"
        return p + ("Arm" if v.z >= PLANES["elbow"] else "ForeArm" if v.z >= PLANES["wrist"] else "Hand")
    return p + ("UpLeg" if v.z >= PLANES["knee"] else "Leg" if v.z >= PLANES["ankle"] else "Foot")


bm = bmesh.new()
bm.from_mesh(base.data)
n0 = len(bm.faces)
for h in sorted(set(PLANES.values())):
    geom = list(bm.verts) + list(bm.edges) + list(bm.faces)
    bmesh.ops.bisect_plane(bm, geom=geom, dist=1e-5, plane_co=(0.0, 0.0, h), plane_no=(0.0, 0.0, 1.0))
bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
bm.faces.ensure_lookup_table()
bm.faces.index_update()
log("joint planes", {k: round(v, 3) for k, v in PLANES.items()}, "triangles", n0, "->", len(bm.faces))
centres = [base.matrix_world @ f.calc_center_median() for f in bm.faces]
parts = [part_of(c) for c in centres]
for _ in range(2):
    new = list(parts)
    for f in bm.faces:
        ns = {g.index for e in f.edges for g in e.link_faces if g.index != f.index}
        if not ns:
            continue
        votes = {}
        for j in ns:
            votes[parts[j]] = votes.get(parts[j], 0) + 1
        best = max(votes, key=votes.get)
        if votes.get(parts[f.index], 0) == 0 and votes[best] * 2 > len(ns):
            new[f.index] = best
    parts = new
bone_index = {name: i for i, name in enumerate(BONES)}
layer = bm.faces.layers.int.new("bone")
for f in bm.faces:
    f[layer] = bone_index[bone_in(parts[f.index], centres[f.index])]
cut = [e for e in bm.edges if len(e.link_faces) == 2 and e.link_faces[0][layer] != e.link_faces[1][layer]]
bmesh.ops.split_edges(bm, edges=cut)
# A vertex with no triangle (left by the remesh) would have no bone, and Unity skins it to the origin.
loose = [v for v in bm.verts if not v.link_faces]
bmesh.ops.delete(bm, geom=loose, context="VERTS")
bm.verts.ensure_lookup_table()
bm.verts.index_update()
vertex_bone = {}
for f in bm.faces:
    for v in f.verts:
        vertex_bone[v.index] = f[layer]
bm.faces.layers.int.remove(layer)
bm.to_mesh(base.data)
bm.free()
counts = {}
for i, b in vertex_bone.items():
    name = BONES[b]
    groups[name].add([i], 1.0, "REPLACE")
    counts[name] = counts.get(name, 0) + 1
log("loose vertices removed", len(loose), "cut edges", len(cut), "vertices", len(base.data.vertices), "triangles", len(base.data.polygons), "by bone", counts)
base.parent = arm
base.matrix_parent_inverse = Matrix.Identity(4)
mod = base.modifiers.new("Armature", "ARMATURE")
mod.object = arm

# --- 3. the slabs and the pack: each to the bone of the part under it
SLAB_BONE = {
    "slab_01_chest_blade": "mixamorig:Spine2", "slab_02_belly": "mixamorig:Spine",
    "slab_03_shoulder_L": "mixamorig:LeftShoulder", "slab_04_shoulder_R": "mixamorig:RightShoulder",
    "slab_05_forearm_L": "mixamorig:LeftForeArm", "slab_06_forearm_R": "mixamorig:RightForeArm",
    "slab_07_thigh_L": "mixamorig:LeftUpLeg", "slab_08_thigh_R": "mixamorig:RightUpLeg",
    "slab_09_knee_L": "mixamorig:LeftLeg", "slab_10_knee_R": "mixamorig:RightLeg",
    "slab_11_shin_L": "mixamorig:LeftLeg", "slab_12_shin_R": "mixamorig:RightLeg",
    "slab_13_visor": "mixamorig:Head", "slab_14_lower_back": "mixamorig:Spine",
    "slab_15_upper_back_L": "mixamorig:Spine2", "slab_16_shoulder_top_L": "mixamorig:Spine2",
    "slab_17_shoulder_top_R": "mixamorig:Spine2", "slab_18_upper_back_R": "mixamorig:Spine2",
    "slab_19_collar_L": "mixamorig:Spine2", "slab_20_collar_R": "mixamorig:Spine2",
    "slab_21_back_strap_R": "mixamorig:Spine2", "power_pack": "mixamorig:Spine2",
}
bpy.context.view_layer.update()
for name, bone in SLAB_BONE.items():
    o = bpy.data.objects[name]
    world = o.matrix_world.copy()
    o.parent = arm
    o.parent_type = "BONE"
    o.parent_bone = bone
    pb = arm.pose.bones[bone]
    # A bone child sits at the bone's tail: the inverse of that frame keeps the object where it was.
    tail_frame = arm.matrix_world @ pb.matrix @ Matrix.Translation(Vector((0.0, pb.bone.length, 0.0)))
    o.matrix_parent_inverse = tail_frame.inverted()
    o.matrix_world = world
    bpy.context.view_layer.update()
    moved = (o.matrix_world.translation - world.translation).length
    assert moved < 1e-4, f"{name} moved {moved}"

rig = {
    "note": "round 369: Lucy's 23 bones on the suit, rigid weights, the slabs and the pack parented to bones (PROPOSED)",
    "joints": {k: [round(c, 4) for c in v] for k, v in J.items()},
    "vertices_by_bone": counts,
    "slab_bone": SLAB_BONE,
}
with open(os.path.join(OUT, "heavy_armour.rig.json"), "w") as f:
    json.dump(rig, f, indent=1)
    f.write("\n")
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "heavy_armour_rigged.blend"))
for o in bpy.context.scene.objects:
    o.select_set(True)
bpy.ops.export_scene.fbx(
    filepath=os.path.join(OUT, "heavy_armour_rigged.fbx"), use_selection=True, object_types={"ARMATURE", "MESH"},
    use_mesh_modifiers=False, mesh_smooth_type="OFF", use_tspace=False, add_leaf_bones=False,
    use_armature_deform_only=False, armature_nodetype="NULL", bake_anim=False, path_mode="STRIP", embed_textures=False,
    apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y")
log("DONE", len(arm_data.bones), "bones")
