"""T51 stock props, the Blender step: one glTF/GLB download becomes one FBX for Unity, plus a list of its maps.

Run (through tools/props_stock.sh, never alone):
  run_blender.sh -b --factory-startup -P tools/props_stock_blender.py -- <props_stock.json> <downloads dir> <assets dir> <work dir> [thing ...]

For each prop of the list (or only the named things):
1. Import the download. Remove the importer's helper objects and every armature.
2. Keep the asked objects (keep) or loose parts (keep_parts), or drop loose parts (drop_parts), of a file with more
   than one item. Stand a leaning model upright (upright).
3. Put each mesh in world space, join them into one mesh named SM_Shared_<thing>.
4. Turn about Z (the front to Blender -Y, which is Unity +z), scale to the real size, decimate above the budget.
5. Move the pivot: floor centre, the floor centre of the back face (wall) or the top centre (ceiling).
6. Name each material M_Shared_<group>[_<part>] and write the source maps of each material to <work>/<thing>/
   with <work>/<thing>/maps.json (what feeds each input of the shader). tools/props_stock_maps.py makes the textures.
7. Export <assets>/<group>/SM_Shared_<thing>.fbx (metres, Y up, the axis turn baked into the mesh, no textures).
Every model is from Sketchfab or Poly Haven (CC-BY 4.0 or CC0). Some carry the NoAI mark: no file of this step goes to
an AI tool.
"""
import json
import math
import os
import re
import shutil
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

ARGS = sys.argv[sys.argv.index("--") + 1:]
LIST, DOWNLOADS, ASSETS, WORK = ARGS[:4]
ONLY = set(ARGS[4:])
DEFAULT_BUDGET = 8000


def log(*parts):
    print("[props_stock]", *parts, flush=True)


def source_file(prop):
    if prop.get("path"):  # a model of our own (a T54 unique prop), outside the downloads
        return os.path.expanduser(prop["path"])
    folder = os.path.join(DOWNLOADS, prop["code"])
    if prop.get("src"):
        return os.path.join(folder, prop["src"])
    glbs = [f for f in os.listdir(folder) if f.endswith(".glb")]
    if len(glbs) != 1:
        raise RuntimeError(f"{prop['code']}: expected one glb in {folder}, found {glbs}")
    return os.path.join(folder, glbs[0])


def clean_name(text):
    text = re.sub(r"[^a-z0-9]+", "_", text.lower()).strip("_")
    return text[:24].strip("_") or "part"


# ---------------------------------------------------------------- the node trace

def trace(socket):
    """Follows the link into a shader input back to its picture.
    Returns {image, channel, factor, ops} or None when the input is not linked. channel: RGB, Alpha, Red, Green, Blue.
    factor: the product of the multiply nodes on the way (a float or an RGBA list). ops: other nodes on the way."""
    if not socket.is_linked:
        return None
    out = {"image": None, "channel": "RGB", "factor": [1.0, 1.0, 1.0, 1.0], "ops": []}
    link = socket.links[0]
    for _ in range(16):
        node, from_socket = link.from_node, link.from_socket
        if node.type == "TEX_IMAGE":
            if out["channel"] == "RGB" and from_socket.name == "Alpha":
                out["channel"] = "Alpha"
            out["image"] = node.image
            # A texture transform (KHR_texture_transform: a Mapping node) and the UV set (a UV Map node) before the picture.
            vec = node.inputs.get("Vector")
            src = vec.links[0].from_node if vec is not None and vec.is_linked else None
            if src is not None and src.type == "MAPPING":
                sc = src.inputs["Scale"].default_value
                out["tiling"] = [round(sc[0], 4), round(sc[1], 4)]
                if any(abs(r) > 1e-4 for r in src.inputs["Rotation"].default_value):
                    out["ops"].append("ROTATED_UV")
                vin = src.inputs["Vector"]
                src = vin.links[0].from_node if vin.is_linked else None
            if src is not None and src.type == "UVMAP":
                out["uv_set"] = src.uv_map
            return out
        nxt = None
        if node.type in ("SEPARATE_COLOR", "SEPARATE_RGB"):
            out["channel"] = {"R": "Red", "G": "Green", "B": "Blue"}.get(from_socket.name[:1], from_socket.name)
            nxt = node.inputs[0]
        elif node.type == "NORMAL_MAP":
            out["strength"] = node.inputs["Strength"].default_value
            nxt = node.inputs["Color"]
        elif node.type == "MATH":
            linked = [i for i in node.inputs if i.is_linked]
            if node.operation == "MULTIPLY" and len(linked) == 1:
                k = next(i.default_value for i in node.inputs if not i.is_linked and i.enabled)
                out["factor"] = [f * k for f in out["factor"]]
            else:
                out["ops"].append("MATH_" + node.operation)
            nxt = linked[0] if linked else None
        elif node.type in ("MIX", "MIX_RGB"):
            colour_inputs = [i for i in node.inputs if i.type == "RGBA" and i.enabled]
            linked = [i for i in colour_inputs if i.is_linked]
            blend = getattr(node, "blend_type", "MIX")
            if blend == "MULTIPLY" and len(linked) == 1:
                k = next(i.default_value for i in colour_inputs if not i.is_linked)
                out["factor"] = [a * b for a, b in zip(out["factor"], list(k))]
            else:
                out["ops"].append("MIX_" + blend)
            nxt = linked[0] if linked else None
        elif node.type == "REROUTE":
            nxt = node.inputs[0]
        else:
            out["ops"].append(node.type)
            nxt = next((i for i in node.inputs if i.is_linked), None)
        if nxt is None or not nxt.is_linked:
            return out
        link = nxt.links[0]
    return out


def value(socket):
    v = socket.default_value
    try:
        return list(v)
    except TypeError:
        return float(v)


def save_image(image, folder, saved):
    """Writes the picture as delivered (the packed bytes or a copy of the file). Returns the file name."""
    if image is None:
        return None
    if image.name in saved:
        return saved[image.name]
    ext = {"PNG": ".png", "JPEG": ".jpg", "WEBP": ".webp", "TARGA": ".tga", "BMP": ".bmp"}.get(image.file_format, ".png")
    name = clean_name(image.name) + "_" + str(len(saved)) + ext
    path = os.path.join(folder, name)
    if image.packed_file is not None:
        with open(path, "wb") as f:
            f.write(image.packed_file.data)
    else:
        src = bpy.path.abspath(image.filepath)
        if not os.path.isfile(src):
            log("  WARNING: the picture", image.name, "is missing:", src)
            return None
        shutil.copyfile(src, path)
    saved[image.name] = name
    return name


def describe_material(mat, folder, saved):
    """What feeds each input of the material's Principled BSDF, with each picture saved to the work folder."""
    rec = {"warnings": []}
    bsdf = None
    if mat.use_nodes:
        bsdf = next((n for n in mat.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None)
    if bsdf is None:
        rec["warnings"].append("no Principled BSDF: a flat grey")
        rec["base"] = {"value": list(mat.diffuse_color)}
        return rec

    def slot(name, key):
        sock = bsdf.inputs.get(name)
        if sock is None:
            return
        t = trace(sock)
        if t is None:
            rec[key] = {"value": value(sock)}
            return
        if t["ops"]:
            rec["warnings"].append(f"{name}: nodes on the way {t['ops']}")
        rec[key] = {"image": save_image(t["image"], folder, saved), "channel": t["channel"], "factor": t["factor"],
                    "ops": t["ops"], "tiling": t.get("tiling", [1.0, 1.0]), "uv_set": t.get("uv_set", "")}
        if "strength" in t:
            rec[key]["strength"] = t["strength"]

    slot("Base Color", "base")
    slot("Alpha", "alpha")
    slot("Metallic", "metallic")
    slot("Roughness", "roughness")
    slot("Normal", "normal")
    slot("Emission Color", "emission")
    rec["emission_strength"] = float(bsdf.inputs["Emission Strength"].default_value) if "Emission Strength" in bsdf.inputs else 0.0
    tw = bsdf.inputs.get("Transmission Weight")
    rec["transmission"] = float(tw.default_value) if tw is not None and not tw.is_linked else 0.0
    # The glTF importer puts the occlusion into a group node ("glTF Material Output") with an Occlusion input.
    for node in mat.node_tree.nodes:
        if node.type == "GROUP" and "Occlusion" in node.inputs:
            t = trace(node.inputs["Occlusion"])
            if t and t["image"] is not None:
                rec["occlusion"] = {"image": save_image(t["image"], folder, saved), "channel": t["channel"],
                                    "tiling": t.get("tiling", [1.0, 1.0]), "uv_set": t.get("uv_set", "")}
    rec["blend_method"] = getattr(mat, "surface_render_method", "")
    return rec


# ---------------------------------------------------------------- the mesh

def world_mesh(obj):
    """The object's mesh in world space, as a new single-user object at identity, with no parent."""
    mesh = obj.data.copy()
    m = obj.matrix_world.copy()
    mesh.transform(m)
    if m.determinant() < 0:
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.reverse_faces(bm, faces=bm.faces)
        bm.to_mesh(mesh)
        bm.free()
    new = bpy.data.objects.new(obj.name, mesh)
    bpy.context.scene.collection.objects.link(new)
    return new


def drop_loose_parts(obj, rules):
    """Drops each loose part whose centre passes every rule [axis, op, limit]. The axis "r" is the distance from the
    vertical axis through the origin (x, y). The desktop tree P51a: its gifts are low and away from the pot."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    seen, drop = set(), []
    for v in bm.verts:
        if v in seen:
            continue
        part, stack = [], [v]
        seen.add(v)
        while stack:
            cur = stack.pop()
            part.append(cur)
            for e in cur.link_edges:
                o = e.other_vert(cur)
                if o not in seen:
                    seen.add(o)
                    stack.append(o)
        c = sum((p.co for p in part), Vector()) / len(part)
        values = {"x": c.x, "y": c.y, "z": c.z, "r": math.hypot(c.x, c.y)}
        if all((values[ax] < lim) if op == "<" else (values[ax] > lim) for ax, op, lim in rules):
            drop.extend(part)
    bmesh.ops.delete(bm, geom=drop, context="VERTS")
    bm.to_mesh(obj.data)
    bm.free()


def stand_upright(obj):
    """Turns the mesh so its long axis (the main axis of its vertices) points up (+Z): a model that leans in its source
    (the champagne bottle P71a, about 15 degrees). The axis keeps its sign toward the old +Z."""
    import numpy as np
    pts = np.array([v.co[:] for v in obj.data.vertices])
    w, vec = np.linalg.eigh(np.cov((pts - pts.mean(0)).T))
    axis = Vector(vec[:, -1].tolist())
    if axis.z < 0:
        axis = -axis
    rot = axis.rotation_difference(Vector((0.0, 0.0, 1.0))).to_matrix().to_4x4()
    obj.data.transform(rot)
    obj.data.update()


def keep_loose_parts(obj, axis, op, limit):
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.verts.ensure_lookup_table()
    seen, drop = set(), []
    i = "xyz".index(axis)
    for v in bm.verts:
        if v in seen:
            continue
        part, stack = [], [v]
        seen.add(v)
        while stack:
            cur = stack.pop()
            part.append(cur)
            for e in cur.link_edges:
                o = e.other_vert(cur)
                if o not in seen:
                    seen.add(o)
                    stack.append(o)
        centre = sum((p.co[i] for p in part)) / len(part)
        keep = centre < limit if op == "<" else centre > limit
        if not keep:
            drop.extend(part)
    bmesh.ops.delete(bm, geom=drop, context="VERTS")
    bm.to_mesh(obj.data)
    bm.free()


def bounds(obj):
    pts = [v.co for v in obj.data.vertices]
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return mn, mx


def uv_same(mesh, a, b):
    """True when two UV sets hold the same coordinates (Sketchfab files often carry copies)."""
    la, lb = mesh.uv_layers.get(a), mesh.uv_layers.get(b)
    if la is None or lb is None:
        return False
    return all((p.uv - q.uv).length < 1e-5 for p, q in zip(la.data, lb.data))


def triangles(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def build(prop):
    thing, code = prop["thing"], prop["code"]
    group = prop.get("group", thing)
    src = source_file(prop)
    folder = os.path.join(WORK, thing)
    shutil.rmtree(folder, ignore_errors=True)
    os.makedirs(folder)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=src)
    for c in bpy.data.collections:
        if c.name.startswith("glTF_not_exported"):
            for o in list(c.objects):
                bpy.data.objects.remove(o, do_unlink=True)
    bpy.context.view_layer.update()

    sources = [o for o in bpy.data.objects if o.type == "MESH"]
    if prop.get("keep"):
        sources = [o for o in sources if any(k in o.name for k in prop["keep"])]
    if not sources:
        raise RuntimeError(f"{thing}: no mesh to keep")
    # A skinned mesh is taken at rest: drop the armature modifier first.
    for o in sources:
        for m in list(o.modifiers):
            o.modifiers.remove(m)
    parts = [world_mesh(o) for o in sources]
    for o in list(bpy.data.objects):
        if o not in parts:
            bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.object.select_all(action="DESELECT")
    for o in parts:
        o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    if len(parts) > 1:
        bpy.ops.object.join()
    obj = bpy.context.view_layer.objects.active
    obj.name = obj.data.name = "SM_Shared_" + thing

    if prop.get("keep_parts"):
        keep_loose_parts(obj, *prop["keep_parts"])
    if prop.get("drop_parts"):
        drop_loose_parts(obj, prop["drop_parts"])
    if prop.get("upright"):
        stand_upright(obj)

    # The materials in use only.
    used = {p.material_index for p in obj.data.polygons}
    for i in reversed(range(len(obj.material_slots))):
        if i not in used:
            obj.active_material_index = i
            bpy.ops.object.material_slot_remove()

    mn, mx = bounds(obj)
    size_src = mx - mn
    scale = prop.get("scale", 1)
    if isinstance(scale, list):
        axis, metres = scale
        ref = max(size_src) if axis == "max" else size_src["xyz".index(axis)]
        factor = metres / ref
    else:
        factor = float(scale)
    turn = math.radians(prop.get("turn", 0))
    obj.data.transform(Matrix.Rotation(turn, 4, "Z") @ Matrix.Scale(factor, 4))
    obj.data.update()

    tris_in = triangles(obj)
    budget = prop.get("budget", DEFAULT_BUDGET)
    if tris_in > budget:
        mod = obj.modifiers.new("decimate", "DECIMATE")
        mod.decimate_type = "COLLAPSE"
        mod.ratio = budget / tris_in * 0.98
        bpy.ops.object.modifier_apply(modifier=mod.name)
    tris = triangles(obj)

    mn, mx = bounds(obj)
    mount = prop.get("mount", "floor")
    centre = (mn + mx) / 2
    if mount == "wall":
        pivot = Vector((centre.x, mx.y, mn.z))
    elif mount == "ceiling":
        pivot = Vector((centre.x, centre.y, mx.z))
    elif mount == "source":  # the source origin stays (the T54 key board and its DUTY KEY share one origin)
        pivot = Vector((0.0, 0.0, 0.0))
    else:
        pivot = Vector((centre.x, centre.y, mn.z))
    obj.data.transform(Matrix.Translation(-pivot))
    obj.data.update()
    mn, mx = bounds(obj)
    size = mx - mn

    # The materials: one name each, the source maps to the work folder.
    saved, mats = {}, []
    many = len(obj.material_slots) > 1
    taken = set()
    for i, s in enumerate(obj.material_slots):
        mat = s.material
        if mat is None:
            mat = bpy.data.materials.new("none")
            s.material = mat
        part = clean_name(mat.name) if many else ""
        for old, new in prop.get("rename_parts", {}).items():  # a real brand in a source material name goes
            part = part.replace(old, new).strip("_")
        while many and part in taken:
            part += "_" + str(i)
        taken.add(part)
        stem = group + ("_" + part if part else "")
        rec = describe_material(mat, folder, saved)
        first_uv = obj.data.uv_layers[0].name if obj.data.uv_layers else ""
        for key in ("base", "alpha", "metallic", "roughness", "normal", "emission", "occlusion"):
            uv = (rec.get(key) or {}).get("uv_set", "")
            if uv and uv != first_uv and not uv_same(obj.data, uv, first_uv):
                rec["warnings"].append(f"{key}: the map reads the UV set {uv}, Unity reads {first_uv}")
                rec[key]["uv_bad"] = True
            if (rec.get(key) or {}).get("tiling", [1, 1]) != [1.0, 1.0] and (rec.get(key) or {}).get("image"):
                rec["warnings"].append(f"{key}: tiled x{rec[key]['tiling'][0]:g}")
        rec["stem"] = stem
        rec["source_name"] = mat.name
        mat.name = "M_Shared_" + stem
        mats.append(rec)
    # A group shared by many props (the ferns, the cleaning set): the materials keep the group name.

    out_dir = os.path.join(ASSETS, group)
    os.makedirs(out_dir, exist_ok=True)
    fbx = os.path.join(out_dir, "SM_Shared_" + thing + ".fbx")
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=fbx, use_selection=True, object_types={"MESH"}, use_mesh_modifiers=True,
        mesh_smooth_type="OFF", use_tspace=False, path_mode="STRIP", embed_textures=False,
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y",
        bake_space_transform=True, bake_anim=False, add_leaf_bones=False)

    rec = {
        "thing": thing, "code": code, "group": group, "source": os.path.relpath(src, DOWNLOADS),
        "fbx": os.path.relpath(fbx, ASSETS), "mount": mount, "turn": prop.get("turn", 0),
        "scale": round(factor, 6), "tris_source": tris_in, "tris": tris, "budget": budget,
        "size_m": [round(size.x, 3), round(size.y, 3), round(size.z, 3)],
        "materials": mats, "note": prop.get("note", ""), "double_sided": bool(prop.get("double_sided")),
    }
    with open(os.path.join(folder, "maps.json"), "w") as f:
        json.dump(rec, f, indent=1)
    log(f"{thing} ({code}): {tris_in} -> {tris} tris, scale x{factor:.5f}, turn {prop.get('turn', 0)}, "
        f"size {size.x:.3f} x {size.y:.3f} x {size.z:.3f} m (Blender x y z), {len(mats)} materials, "
        f"{len(saved)} pictures" + ("".join(f"; {m['stem']}: {w}" for m in mats for w in m['warnings'])))


def main():
    with open(LIST) as f:
        props = json.load(f)["props"]
    failed = []
    for prop in props:
        if ONLY and prop["thing"] not in ONLY:
            continue
        if prop.get("skip"):
            log(f"SKIPPED {prop['thing']} ({prop['code']}): {prop['skip']}")
            shutil.rmtree(os.path.join(WORK, prop["thing"]), ignore_errors=True)
            continue
        try:
            build(prop)
        except Exception as e:  # one bad file must not stop the rest
            failed.append(prop["thing"])
            log(f"FAILED {prop['thing']} ({prop['code']}): {e!r}")
    log("done, failed:", failed if failed else "none")


main()
