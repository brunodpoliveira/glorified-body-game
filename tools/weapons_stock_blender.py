"""T51 stock weapons, the Blender step: tools/props_stock_blender.py's build() for each weapon, then the hold points.

Run (through tools/weapons_stock.sh, never alone):
  run_blender.sh -b --factory-startup -P tools/weapons_stock_blender.py -- <weapons_stock.json> <downloads dir> <assets dir> <work dir> [thing ...]

1. props_stock_blender.py's build() makes the mesh (after pre_turn, a turn of the source): keep, join, turn, scale, decimate, pivot at the floor centre, the
   materials and <work>/<thing>/maps.json (the same import as the stock props, no copy of its code).
2. Each hold point of the list (grip, muzzle, support, forearm) goes through the same turn, scale and pivot and becomes
   an empty under the mesh.
3. The FBX is written again with the empties: <assets>/<thing>/SM_Shared_<thing>.fbx. Unity (StockWeapons) puts the
   prefab's root at "grip".
Some models carry the Sketchfab NoAI mark (W6c): no file of this step goes to an AI tool.
"""
import json
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

ARGS = sys.argv[sys.argv.index("--") + 1:]
LIST, DOWNLOADS, ASSETS, WORK = ARGS[:4]
ONLY = set(ARGS[4:])
HERE = os.path.dirname(os.path.abspath(__file__))

# props_stock_blender.py without its last line (main()): build() and its helpers, on the same arguments.
source = open(os.path.join(HERE, "props_stock_blender.py")).read()
body, tail = source.rstrip().rsplit("\n", 1)
assert tail.strip() == "main()", "props_stock_blender.py must end with main()"
props = {"__name__": "props_stock_blender", "__file__": os.path.join(HERE, "props_stock_blender.py")}
exec(compile(body, props["__file__"], "exec"), props)

# The pivot of build(): its second call of bounds() is the box after the decimate, the one the pivot comes from.
calls = []
_bounds = props["bounds"]


def bounds(obj):
    mn, mx = _bounds(obj)
    calls.append((mn.copy(), mx.copy()))
    return mn, mx


props["bounds"] = bounds

# pre_turn: a turn of each source mesh in world space, before build() joins, turns and scales it.
pre = {"turn": Matrix.Identity(4)}
_world_mesh = props["world_mesh"]


def world_mesh(obj):
    made = _world_mesh(obj)
    made.data.transform(pre["turn"])
    made.data.update()
    return made


props["world_mesh"] = world_mesh


def log(*parts):
    print("[weapons_stock]", *parts, flush=True)


def build(weapon):
    thing = weapon["thing"]
    calls.clear()
    axis, degrees = weapon.get("pre_turn", ["x", 0])
    pre["turn"] = Matrix.Rotation(math.radians(degrees), 4, axis.upper())
    props["build"](dict(weapon, group=thing, mount="floor"))
    obj = bpy.data.objects["SM_Shared_" + thing]
    with open(os.path.join(WORK, thing, "maps.json")) as f:
        rec = json.load(f)
    factor, turn = rec["scale"], math.radians(weapon.get("turn", 0))
    mn, mx = calls[1]
    pivot = Vector(((mn.x + mx.x) / 2, (mn.y + mx.y) / 2, mn.z))
    place = Matrix.Translation(-pivot) @ Matrix.Rotation(turn, 4, "Z") @ Matrix.Scale(factor, 4) @ pre["turn"]
    points = {}
    for name, p in weapon.get("points", {}).items():
        empty = bpy.data.objects.new(name, None)
        bpy.context.scene.collection.objects.link(empty)
        empty.location = place @ Vector(p)
        empty.parent = obj
        points[name] = [round(c, 4) for c in empty.location]
    fbx = os.path.join(ASSETS, thing, "SM_Shared_" + thing + ".fbx")
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    for e in obj.children:
        e.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=fbx, use_selection=True, object_types={"MESH", "EMPTY"}, use_mesh_modifiers=True,
        mesh_smooth_type="OFF", use_tspace=False, path_mode="STRIP", embed_textures=False,
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y",
        bake_space_transform=True, bake_anim=False, add_leaf_bones=False)
    rec["points_m"] = points  # Blender metres after the turn, the scale and the pivot
    rec["roll"] = weapon.get("roll", 0)
    with open(os.path.join(WORK, thing, "maps.json"), "w") as f:
        json.dump(rec, f, indent=1)
    log(f"{thing}: points {points}")


def main():
    with open(LIST) as f:
        weapons = json.load(f)["weapons"]
    failed = []
    for w in weapons:
        if ONLY and w["thing"] not in ONLY:
            continue
        try:
            build(w)
        except Exception as e:  # one bad file must not stop the rest
            failed.append(w["thing"])
            log(f"FAILED {w['thing']} ({w['code']}): {e!r}")
    log("done, failed:", failed if failed else "none")


main()
