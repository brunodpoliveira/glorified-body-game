# The T62 statue copies into the game (Bruno, 2026-11-21: "put them in unity"). Blender step of tools/statues_import.sh.
# For each statue: import the game GLB (glTF, +Y up, the face to +Z of the file), keep the one mesh, name it, and write
#   <assets>/SM_Shared_statue_<thing>.fbx               the mesh, metres, Y up, the face to +z in Unity (as the stock props)
#   <assets>/T_Shared_statue_<thing>_Normal.png         the tangent normal map (OpenGL, green up, as glTF)
#   <assets>/T_Shared_statue_<thing>_Occlusion.png      the AO map (the glTF occlusion slot)
# The maps come from the GLB (Bruno's fixed export carries them). When the GLB has no map, the PNG next to it
# (<stem>_normal.png, <stem>_ao.png, as statue_bake.py writes them) is the fallback.
# Run: production/kit/run_blender.sh -b --factory-startup -P tools/statues_blender.py -- ASSETS thing=GLB [thing=GLB ...]
import bpy, os, sys, shutil

args = sys.argv[sys.argv.index('--') + 1:]
ASSETS = args[0]
JOBS = [a.split('=', 1) for a in args[1:]]
failed = []


def log(*a):
    print('[statues]', *a, flush=True)


def save_image(img, path):
    """Write a Blender image to a PNG file (a packed image or one on disk)."""
    if img is None:
        return False
    src = bpy.path.abspath(img.filepath_raw or img.filepath or '')
    if not img.packed_file and src and os.path.isfile(src) and src.lower().endswith('.png'):
        shutil.copyfile(src, path)
        return True
    img.filepath_raw = path
    img.file_format = 'PNG'
    img.save()
    return True


def map_images(mat):
    """The normal map and the occlusion image of a glTF-imported material."""
    normal = ao = None
    if mat is None or not mat.use_nodes:
        return normal, ao
    for node in mat.node_tree.nodes:
        if node.type == 'NORMAL_MAP':
            for link in node.inputs['Color'].links:
                if link.from_node.type == 'TEX_IMAGE':
                    normal = link.from_node.image
        # the glTF occlusion slot: a group node ("glTF Material Output" or "glTF Settings") with an Occlusion input
        if node.type == 'GROUP' and 'Occlusion' in node.inputs:
            for link in node.inputs['Occlusion'].links:
                n = link.from_node
                while n is not None and n.type != 'TEX_IMAGE':  # through a Separate Color node
                    ins = [l.from_node for i in n.inputs for l in i.links]
                    n = ins[0] if ins else None
                if n is not None:
                    ao = n.image
    return normal, ao


for thing, glb in JOBS:
    try:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.gltf(filepath=glb)
        meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
        if len(meshes) != 1:
            raise RuntimeError(f'{len(meshes)} meshes in {glb}, the game wants one')
        ob = meshes[0]
        # Keep only the mesh: no parent empty, the transform applied (the pivot stays at the floor centre).
        bpy.ops.object.select_all(action='DESELECT')
        ob.select_set(True)
        bpy.context.view_layer.objects.active = ob
        if ob.parent is not None:
            bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        for o in [o for o in bpy.context.scene.objects if o is not ob]:
            bpy.data.objects.remove(o, do_unlink=True)
        name = 'statue_' + thing
        ob.name = ob.data.name = name
        mat = ob.active_material
        normal, ao = map_images(mat)
        if mat is not None:
            mat.name = 'M_Shared_' + name  # the Unity importer maps every material of the folder to the statue's own
        stem = os.path.splitext(glb)[0]
        stem = stem[:-5] if stem.endswith('_game') else stem
        for img, key, fallback in ((normal, 'Normal', stem + '_normal.png'), (ao, 'Occlusion', stem + '_ao.png')):
            out = os.path.join(ASSETS, f'T_Shared_{name}_{key}.png')
            if save_image(img, out):
                log(thing, key, 'from the GLB', img.size[0], 'x', img.size[1])
            elif os.path.isfile(fallback):
                shutil.copyfile(fallback, out)
                log(thing, key, 'from', fallback)
            else:
                raise RuntimeError(f'no {key} map in {glb} and no {fallback}')
        d = ob.dimensions
        lo = [min(v.co[i] for v in ob.data.vertices) for i in range(3)]
        hi = [max(v.co[i] for v in ob.data.vertices) for i in range(3)]
        tris = sum(len(p.vertices) - 2 for p in ob.data.polygons)
        # Blender axes: x width, -y the face side, z up.
        log(thing, f'size x {d.x:.3f} y {d.y:.3f} z {d.z:.3f} m, x {lo[0]:.3f}..{hi[0]:.3f} y {lo[1]:.3f}..{hi[1]:.3f} z {lo[2]:.3f}..{hi[2]:.3f}, {tris} triangles, material {mat.name if mat else None}')
        fbx = os.path.join(ASSETS, f'SM_Shared_{name}.fbx')
        bpy.ops.export_scene.fbx(
            filepath=fbx, use_selection=True, object_types={'MESH'}, use_mesh_modifiers=True,
            mesh_smooth_type='OFF', use_tspace=False, path_mode='STRIP', embed_textures=False,
            apply_unit_scale=True, apply_scale_options='FBX_SCALE_NONE', axis_forward='-Z', axis_up='Y',
            bake_space_transform=True, bake_anim=False, add_leaf_bones=False)
        log(thing, 'wrote', fbx)
    except Exception as e:  # one bad statue does not stop the others
        log(thing, 'FAILED', e)
        failed.append(thing)
log('failed:', ' '.join(failed) if failed else 'none')
