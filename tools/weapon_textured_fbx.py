"""The game FBX of a textured weapon (rounds 451 to 453): the mesh of PREFIX_textured.blend (production/kit/texture_weapon.py)
with its "atlas" UVs and its hold points as empties, in the T51 weapon axes (the muzzle to Unity +z, the origin at the grip).

Run (through ~/MEGA/glorified/production/kit/run_blender.sh):
  blender -b --factory-startup -P tools/weapon_textured_fbx.py -- IN_textured.blend OUT.fbx OUT_record.json [LINK.glb LINK_OUT.fbx]

OUT_record.json: triangles, size_m (Blender x, y, z), the points (Blender metres, from the grip) and the materials
(name, linear colour, metallic, roughness, emission). LINK.glb (optional): a second model (the cable link of T66) to FBX
in the same axes.
"""
import bpy, json, os, sys

ARGS = sys.argv[sys.argv.index("--") + 1:]
IN, FBX, REC = ARGS[0], ARGS[1], ARGS[2]
LINK, LINK_FBX = (ARGS[3], ARGS[4]) if len(ARGS) > 4 else ("", "")


def export(path, objs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={"MESH", "EMPTY"}, use_mesh_modifiers=True,
        mesh_smooth_type="OFF", use_tspace=False, path_mode="STRIP", embed_textures=False,
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y",
        bake_space_transform=True, bake_anim=False, add_leaf_bones=False)


bpy.ops.wm.open_mainfile(filepath=IN)
meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
gun = max(meshes, key=lambda o: len(o.data.polygons))
uvs = [l.name for l in gun.data.uv_layers]
if uvs != ["atlas"]:
    print(f"[fbx] FAIL: the UV maps of {gun.name} are {uvs}, not ['atlas']")
    sys.exit(1)
points = {e.name: [round(c, 4) for c in e.location] for e in gun.children if e.type == "EMPTY"}
if "grip" not in points:
    print(f"[fbx] FAIL: no grip empty under {gun.name}")
    sys.exit(1)
mats = []
for m in gun.data.materials:
    b = m.node_tree.nodes.get("Principled BSDF")
    textured = any(n.type == "TEX_IMAGE" for n in m.node_tree.nodes)
    rec = {"name": m.name, "textured": textured}
    if b is not None:
        rec.update(color_linear=[round(c, 4) for c in b.inputs["Base Color"].default_value[:3]],
                   metallic=round(b.inputs["Metallic"].default_value, 3), roughness=round(b.inputs["Roughness"].default_value, 3),
                   emission_linear=[round(c, 4) for c in b.inputs["Emission Color"].default_value[:3]],
                   emission_strength=round(b.inputs["Emission Strength"].default_value, 3))
    mats.append(rec)
tris = sum(len(p.vertices) - 2 for p in gun.data.polygons)
dims = [round(d, 3) for d in gun.dimensions]
export(FBX, [gun] + [e for e in gun.children if e.type == "EMPTY"])
print(f"[fbx] weapon {gun.name}: {tris} triangles, size {dims}, points {sorted(points)}, materials {[m['name'] for m in mats]}")
out = {"object": gun.name, "triangles": tris, "size_m": dims, "points_m": points, "materials": mats}

if LINK:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=LINK)
    link = [o for o in bpy.context.scene.objects if o.type == "MESH"][0]
    link.parent = None
    bpy.context.view_layer.objects.active = link
    bpy.ops.object.select_all(action="DESELECT")
    link.select_set(True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    lt = sum(len(p.vertices) - 2 for p in link.data.polygons)
    ld = [round(d, 4) for d in link.dimensions]
    ys = [v.co.y for v in link.data.vertices]
    export(LINK_FBX, [link])
    out["link"] = {"object": link.name, "triangles": lt, "size_m": ld, "y_range": [round(min(ys), 4), round(max(ys), 4)],
                   "materials": [m.name for m in link.data.materials]}
    print(f"[fbx] link {link.name}: {lt} triangles, size {ld}, y {out['link']['y_range']}")

json.dump(out, open(REC, "w"), indent=1)
print("[fbx] done")
