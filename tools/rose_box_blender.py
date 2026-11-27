"""The T69 box of roses (round 464) into the project: the GLB to one FBX (16 parts, their names and the lid hierarchy kept)
plus its 512 px atlas. Run: tools/rose_box.sh (Blender through the RFab kit wrapper).
   blender -b --factory-startup -P tools/rose_box_blender.py -- <rose_box.glb> <out folder>
"""
import os
import sys
import bpy

args = sys.argv[sys.argv.index("--") + 1:]
src, out = args[0], args[1]
os.makedirs(out, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
meshes = [o for o in bpy.data.objects if o.type == "MESH"]
for img in bpy.data.images:
    if img.size[0] == 0:
        continue
    img.filepath_raw = os.path.join(out, "T_rose_box_atlas.png")
    img.file_format = "PNG"
    img.save()
    print(f"[rose_box] atlas {img.name}: {img.size[0]} x {img.size[1]}")
    break
bpy.ops.object.select_all(action="DESELECT")
for o in meshes:
    o.select_set(True)
tris = 0
for o in meshes:
    o.data.calc_loop_triangles()
    tris += len(o.data.loop_triangles)
bpy.ops.export_scene.fbx(filepath=os.path.join(out, "SM_rose_box.fbx"), use_selection=True, object_types={"MESH"},
    mesh_smooth_type="FACE", use_tspace=False, path_mode="STRIP", embed_textures=False, apply_unit_scale=True,
    apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y", bake_space_transform=True, bake_anim=False,
    add_leaf_bones=False)
print(f"[rose_box] {len(meshes)} parts, {tris} tris: {', '.join(sorted(o.name for o in meshes))}")
print("[rose_box] done")
