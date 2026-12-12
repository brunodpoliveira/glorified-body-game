"""The heavy armour of Lucy (T63, round 368) into a game model: Blender step of tools/heavy_armour.sh.

Run: kit/run_blender.sh -b <work copy>.blend -P tools/heavy_armour_blender.py -- <out_dir> [BASE_TRIS] [SLAB_RATIO] [RES]

The input is a COPY of ~/MEGA/glorified/renders/tests/T63_heavy_armour/model/heavy_armour_slabs_detail.blend (Bruno's file,
never saved here). The method of the T27 bake (production/tests/T27_baked_characters/guard_bake.py): the full mesh stays
the source, the game mesh is a decimated copy with new UVs, Cycles bakes the maps from the full mesh onto it.
1. The 21 slabs get their own names (slab_01 ... slab_21, the fall-off order, PROPOSED). The rotation and the scale go
   into the mesh (the origin stays at the centre of the slab); a mirrored copy gets its faces flipped back.
2. The base (TRELLIS.2, 991,000 faces): a bake source of BAKE_TRIS, a game mesh of BASE_TRIS, new UVs, maps at RES from
   the source: base colour, metal-rough (glTF channels: G rough, B metal), normal.
3. The slabs (decimated to SLAB_RATIO) and the power pack share one atlas ("plates"): the procedural steel of Blender
   baked to the same three maps at RES.
4. Out: <out_dir>/heavy_armour_game.glb (the maps, read by tools/characters_basecolor.py --maps), heavy_armour.fbx
   (static: 23 meshes, the base, the pack and the slabs, each slab with its origin at its centre) and
   heavy_armour.slabs.json (the order, the names, the source names, the triangles). heavy_armour_game.blend is the record.
"""
import bmesh
import json
import math
import os
import sys
import time

import bpy
import numpy as np
from mathutils import Vector

args = sys.argv[sys.argv.index("--") + 1:]
OUT = args[0]
BASE_TRIS = int(args[1]) if len(args) > 1 else 9000
SLAB_RATIO = float(args[2]) if len(args) > 2 else 0.13
RES = int(args[3]) if len(args) > 3 else 1024
BAKE_TRIS = 300000
os.makedirs(OUT, exist_ok=True)
t0 = time.time()


def log(*x):
    print("[heavy_armour %5.0fs]" % (time.time() - t0), *x, flush=True)


# The new names of Bruno's seven copies (round 367): numbers after the 14 canon slabs, the place in the name.
COPIES = {
    "slab_02_belly.001": "slab_15_upper_back_L",
    "slab_02_belly.002": "slab_16_shoulder_top_L",
    "slab_02_belly.003": "slab_17_shoulder_top_R",
    "slab_02_belly.004": "slab_18_upper_back_R",
    "slab_07_thigh_L.001": "slab_19_collar_L",
    "slab_07_thigh_L.002": "slab_20_collar_R",
    "slab_07_thigh_L.003": "slab_21_back_strap_R",
}


def select_only(objs, active=None):
    bpy.context.view_layer.update()
    for o in bpy.context.scene.objects:
        o.select_set(o in objs)
    bpy.context.view_layer.objects.active = active or objs[0]


def tris(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def signed_volume(me):
    bm = bmesh.new()
    bm.from_mesh(me)
    v = bm.calc_volume(signed=True)
    bm.free()
    return v


def decimate(obj, target_ratio):
    m = obj.modifiers.new("dec", "DECIMATE")
    m.decimate_type = "COLLAPSE"
    m.ratio = max(0.0001, min(1.0, target_ratio))
    m.use_collapse_triangulate = True
    select_only([obj])
    bpy.ops.object.modifier_apply(modifier="dec")


def smooth_by_angle(obj, degrees):
    """Smooth faces, sharp edges over the angle (a version-proof smooth by angle)."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    limit = math.radians(degrees)
    for f in bm.faces:
        f.smooth = True
    for e in bm.edges:
        e.smooth = e.is_manifold and e.calc_face_angle(0.0) <= limit
    bm.to_mesh(obj.data)
    bm.free()


def copy_of(obj, name):
    c = obj.copy()
    c.data = obj.data.copy()
    c.name = name
    c.data.name = name
    bpy.context.scene.collection.objects.link(c)
    for m in list(c.modifiers):
        c.modifiers.remove(m)
    return c


# --- 1. the slabs: names, transforms, normals
slabs = sorted([o for o in bpy.data.objects if o.type == "MESH" and o.get("slab")], key=lambda o: o.name)
records = []
for o in slabs:
    source = o.name
    mirrored = o.matrix_world.to_3x3().determinant() < 0
    vol_before = signed_volume(o.data)
    select_only([o])
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    flipped = False
    if signed_volume(o.data) < 0:
        bm = bmesh.new()
        bm.from_mesh(o.data)
        bmesh.ops.reverse_faces(bm, faces=bm.faces)
        bm.to_mesh(o.data)
        bm.free()
        flipped = True
    o.name = COPIES.get(source, source)
    o.data.name = o.name
    records.append({"name": o.name, "source": source, "mirrored": mirrored, "flipped": flipped,
                    "center_blender": [round(c, 4) for c in o.location]})
    log("slab", source, "->", o.name, "mirrored", mirrored, "volume", round(vol_before, 5), "->", round(signed_volume(o.data), 5),
        "flipped" if flipped else "")
records.sort(key=lambda r: r["name"])
for i, r in enumerate(records):
    r["order"] = i + 1
    assert r["name"].startswith("slab_%02d_" % (i + 1)), r["name"]

pack = bpy.data.objects["power_pack"]
select_only([pack])
bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
base_src = bpy.data.objects["heavy_armour_base"]

# --- 2. the base: the bake source and the game mesh
base_high = copy_of(base_src, "base_high")
decimate(base_high, BAKE_TRIS / tris(base_high))
log("base bake source", tris(base_src), "->", tris(base_high))
base = copy_of(base_high, "heavy_armour_base_game")
while base.data.uv_layers:
    base.data.uv_layers.remove(base.data.uv_layers[0])
base.data.uv_layers.new(name="UVMap")
# The TRELLIS.2 mesh has 9,615 non-manifold edges and 748 shells: a collapse pass stops at about 87,000 triangles. A
# voxel remesh (8 mm) gives one closed shell first, then the collapse reaches the budget. Many panels are open single
# sheets (the back of the torso, the calves): a remesh alone turned them into bars and holes (the first Unity shots,
# 2026-11-21). A 12 mm solidify inward first gives every sheet a body, and the outer surface stays where it was. The
# bake reads base_high, the original surface, so these steps change only the game mesh.
so = base.modifiers.new("solidify", "SOLIDIFY")
so.thickness = 0.012
so.offset = -1.0
rm = base.modifiers.new("remesh", "REMESH")
rm.mode = "VOXEL"
rm.voxel_size = 0.008
rm.adaptivity = 0.0
select_only([base])
bpy.ops.object.modifier_apply(modifier="solidify")
bpy.ops.object.modifier_apply(modifier="remesh")
log("base remesh", tris(base))
for _ in range(6):
    if tris(base) <= BASE_TRIS * 1.03:
        break
    decimate(base, BASE_TRIS / tris(base))
    log("base pass", tris(base))
for p in base.data.polygons:
    p.use_smooth = True
while base.data.uv_layers:
    base.data.uv_layers.remove(base.data.uv_layers[0])
base.data.uv_layers.new(name="UVMap")
log("base game", tris(base))

# --- 3. the plates: the slabs and the pack
plates = []  # (high, low)
for o in slabs + [pack]:
    low = copy_of(o, o.name + "__low")
    if o is not pack:
        decimate(low, SLAB_RATIO)
    smooth_by_angle(low, 40.0)
    while low.data.uv_layers:
        low.data.uv_layers.remove(low.data.uv_layers[0])
    low.data.uv_layers.new(name="UVMap")
    plates.append((o, low))
log("plates", sum(tris(h) for h, _ in plates), "->", sum(tris(l) for _, l in plates), "tris")


def unwrap(objs, margin):
    select_only(objs)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=margin, area_weight=0.0, correct_aspect=True,
                             scale_to_bounds=False)
    try:
        bpy.ops.uv.pack_islands(margin=margin, rotate=True)
    except Exception as e:  # the pack is a refinement only
        log("pack_islands", e)
    bpy.ops.object.mode_set(mode="OBJECT")


def unwrap_by_axis(obj, margin, min_faces=30, passes=3):
    """Round 374, fault 5: Smart UV on the decimated base gave 1,482 islands (1,244 of them under 8 triangles) and used
    33 % of the atlas. Here each triangle takes the nearest of the six axis directions of its normal, three passes of a
    majority vote over its neighbours smooth the groups, a group piece under min_faces triangles joins the group around it,
    and each piece is one island, projected flat along its axis (the suit is boxy: the projection is near true size).
    The cuts between the pieces are the seams."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    bm.faces.ensure_lookup_table()
    bm.faces.index_update()
    axes = [Vector(v) for v in ((1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1))]
    lab = [max(range(6), key=lambda k: f.normal.dot(axes[k])) for f in bm.faces]
    nb = [[g.index for e in f.edges for g in e.link_faces if g.index != f.index] for f in bm.faces]
    for _ in range(passes):
        new = list(lab)
        for i, ns in enumerate(nb):
            if not ns:
                continue
            votes = {}
            for j in ns:
                votes[lab[j]] = votes.get(lab[j], 0) + 1
            best = max(votes, key=votes.get)
            if votes[best] * 2 > len(ns):
                new[i] = best
        lab = new

    def pieces():
        comp = [-1] * len(lab)
        n = 0
        for i in range(len(lab)):
            if comp[i] >= 0:
                continue
            stack = [i]
            comp[i] = n
            while stack:
                k = stack.pop()
                for j in nb[k]:
                    if comp[j] < 0 and lab[j] == lab[k]:
                        comp[j] = n
                        stack.append(j)
            n += 1
        return comp, n

    for _ in range(10):
        comp, n = pieces()
        size = [0] * n
        for c in comp:
            size[c] += 1
        small = {}
        for i, c in enumerate(comp):
            if size[c] < min_faces:
                small.setdefault(c, []).append(i)
        changed = 0
        for c, faces in small.items():
            votes = {}
            for i in faces:
                for j in nb[i]:
                    if comp[j] != c:
                        votes[lab[j]] = votes.get(lab[j], 0) + 1
            if votes:
                best = max(votes, key=votes.get)
                for i in faces:
                    lab[i] = best
                changed += 1
        if not changed:
            break
    comp, n = pieces()
    uv = bm.loops.layers.uv.verify()
    for f in bm.faces:
        k = lab[f.index]
        for loop in f.loops:
            c = loop.vert.co
            if k // 2 == 0:
                loop[uv].uv = (c.y if k == 0 else -c.y, c.z)
            elif k // 2 == 1:
                loop[uv].uv = (-c.x if k == 2 else c.x, c.z)
            else:
                loop[uv].uv = (c.x, c.y if k == 4 else -c.y)
    for e in bm.edges:
        e.seam = len(e.link_faces) != 2 or comp[e.link_faces[0].index] != comp[e.link_faces[1].index]
    bm.to_mesh(obj.data)
    bm.free()
    select_only([obj])
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(margin=margin, rotate=True)
    bpy.ops.object.mode_set(mode="OBJECT")
    log("base unwrap by axis:", n, "islands")


unwrap_by_axis(base, 0.003)
# Small margins: the decimated bolts give thousands of small islands, and a wide margin took most of the atlas.
unwrap([low for _, low in plates], 0.002)
log("uv done")

# --- 4. the bakes
sc = bpy.context.scene
sc.render.engine = "CYCLES"
sc.cycles.device = "CPU"
sc.cycles.samples = 1
sc.render.threads_mode = "FIXED"
sc.render.threads = 4
bk = sc.render.bake
bk.use_selected_to_active = True
bk.use_cage = False
bk.margin = 4
bk.margin_type = "EXTEND"
bk.use_clear = False


def game_material(name):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    return mat


def add_target(mat, img):
    nt = mat.node_tree
    n = nt.nodes.new("ShaderNodeTexImage")
    n.image = img
    for x in nt.nodes:
        x.select = False
    n.select = True
    nt.nodes.active = n
    return n


def new_image(name, noncolor):
    # RGBA, cleared to alpha 0: a texel the bake writes gets alpha 1, so dilate() can find the texels no bake reached.
    img = bpy.data.images.new(name, RES, RES, alpha=True, float_buffer=False)
    img.generated_color = (0.0, 0.0, 0.0, 0.0)
    if noncolor:
        img.colorspace_settings.name = "Non-Color"
    return img


def dilate(img, steps=32):
    """Round 374, fault 4 (white specks on the plates): every texel the bake did not reach (alpha 0: a gap between the
    islands, or a ray that missed inside one) takes the mean of its baked neighbours, step by step, up to 32 texels out.
    A baked texel never changes. Then the whole image is opaque. Returns the share of texels the bake reached."""
    w, h = img.size
    px = np.empty(w * h * 4, np.float32)
    img.pixels.foreach_get(px)
    px = px.reshape(h, w, 4)
    known = px[..., 3] > 0.5
    reached = float(known.mean())
    if reached < 0.01:
        raise SystemExit(f"{img.name}: the bake wrote no alpha ({reached:.4f}): dilate cannot find the baked texels")
    rgb = px[..., :3] * known[..., None]
    for _ in range(steps):
        if known.all():
            break
        acc = np.zeros_like(rgb)
        cnt = np.zeros(known.shape, np.float32)
        for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1)):
            k = np.roll(np.roll(known, dy, 0), dx, 1)
            acc += np.roll(np.roll(rgb, dy, 0), dx, 1) * k[..., None]
            cnt += k
        grow = (~known) & (cnt > 0)
        rgb[grow] = acc[grow] / cnt[grow][:, None]
        known = known | grow
    px[..., :3] = rgb
    px[..., 3] = 1.0
    img.pixels.foreach_set(px.ravel())
    return reached


def socket_or_constant(nt, bsdf, name):
    inp = bsdf.inputs[name]
    if inp.is_linked:
        return inp.links[0].from_socket
    if name == "Base Color":
        n = nt.nodes.new("ShaderNodeRGB")
        n.outputs[0].default_value = inp.default_value
        return n.outputs[0]
    n = nt.nodes.new("ShaderNodeValue")
    n.outputs[0].default_value = inp.default_value
    return n.outputs[0]


def route(mat, mode):
    """The surface of a source material as emission: 'base' the base colour, 'mr' (0, roughness, metallic), 'bsdf' back."""
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
    if mode == "bsdf":
        nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
        return
    emit = nt.nodes.get("__bake_emit") or nt.nodes.new("ShaderNodeEmission")
    emit.name = "__bake_emit"
    if mode == "base":
        nt.links.new(socket_or_constant(nt, bsdf, "Base Color"), emit.inputs["Color"])
    else:
        comb = nt.nodes.get("__bake_mr") or nt.nodes.new("ShaderNodeCombineColor")
        comb.name = "__bake_mr"
        comb.inputs[0].default_value = 0.0
        nt.links.new(socket_or_constant(nt, bsdf, "Roughness"), comb.inputs[1])
        nt.links.new(socket_or_constant(nt, bsdf, "Metallic"), comb.inputs[2])
        nt.links.new(comb.outputs[0], emit.inputs["Color"])
    nt.links.new(emit.outputs["Emission"], out.inputs["Surface"])


def bake_set(pairs, mat, stem, extrusion, ray, margin):
    """Bakes the three maps of one game material from each (high, low) pair into one image set."""
    images = {}
    bk.margin = margin
    for kind, noncolor in (("basecolor", False), ("metalrough", True), ("normal", True)):
        img = new_image(f"{stem}_{kind}", noncolor)
        target = add_target(mat, img)
        for high, low in pairs:
            for slot in high.material_slots:
                if slot.material:
                    route(slot.material, {"basecolor": "base", "metalrough": "mr", "normal": "bsdf"}[kind])
            bk.cage_extrusion = extrusion
            bk.max_ray_distance = ray
            select_only([high, low], active=low)
            if kind == "normal":
                bpy.ops.object.bake(type="NORMAL", normal_space="TANGENT")
            else:
                bpy.ops.object.bake(type="EMIT")
        reached = dilate(img)
        img.filepath_raw = os.path.join(OUT, f"{stem}_{kind}.png")
        img.file_format = "PNG"
        img.save()
        log("dilated", stem, kind, "the bake reached %.1f %% of the texels" % (reached * 100))
        mat.node_tree.nodes.remove(target)
        images[kind] = img
        log("baked", stem, kind)
    for high, _ in pairs:
        for slot in high.material_slots:
            if slot.material:
                route(slot.material, "bsdf")
    # The game material: the maps on a Principled BSDF, so the glTF export writes them as a PBR set.
    nt = mat.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    tb = nt.nodes.new("ShaderNodeTexImage")
    tb.image = images["basecolor"]
    nt.links.new(tb.outputs["Color"], bsdf.inputs["Base Color"])
    tm = nt.nodes.new("ShaderNodeTexImage")
    tm.image = images["metalrough"]
    sep = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(tm.outputs["Color"], sep.inputs["Color"])
    nt.links.new(sep.outputs["Green"], bsdf.inputs["Roughness"])
    nt.links.new(sep.outputs["Blue"], bsdf.inputs["Metallic"])
    tn = nt.nodes.new("ShaderNodeTexImage")
    tn.image = images["normal"]
    nm = nt.nodes.new("ShaderNodeNormalMap")
    nt.links.new(tn.outputs["Color"], nm.inputs["Color"])
    nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])


base_mat = game_material("heavy_armour")
base.data.materials.clear()
base.data.materials.append(base_mat)
plates_mat = game_material("plates")
for _, low in plates:
    low.data.materials.clear()
    low.data.materials.append(plates_mat)
# The cage push and the ray: guard_bake's 0.006 and 0.02 on a 1.0 m figure, times 2.7 m. The plates are thin: 5 mm, 2 cm.
bake_set([(base_high, base)], base_mat, "heavy_armour", 0.016, 0.054, 4)
# One pair at a time into the same images: a margin of 1 px stays inside the 2 px gaps.
bake_set(plates, plates_mat, "plates", 0.005, 0.02, 1)

# --- 5. the game objects: the sources go, the game meshes take the names
for high, low in plates:
    name = high.name
    bpy.data.objects.remove(high, do_unlink=True)
    low.name = name
    low.data.name = name
bpy.data.objects.remove(base_high, do_unlink=True)
bpy.data.objects.remove(base_src, do_unlink=True)
base.name = "heavy_armour_base"
base.data.name = "heavy_armour_base"
for o in list(bpy.data.objects):
    if o.type != "MESH":
        bpy.data.objects.remove(o, do_unlink=True)
game = [o for o in bpy.data.objects]
for o in game:
    o.parent = None
by_name = {o.name: o for o in game}
for r in records:
    r["tris"] = tris(by_name[r["name"]])
summary = {
    "source": "renders/tests/T63_heavy_armour/model/heavy_armour_slabs_detail.blend (round 367 slabs, round 368 pack)",
    "note": "order = the fall-off order (PROPOSED). center_blender: the origin of the slab in Blender (z up, the front at -y).",
    "base": {"name": "heavy_armour_base", "tris": tris(base)},
    "pack": {"name": "power_pack", "tris": tris(by_name["power_pack"])},
    "slabs": records,
}
with open(os.path.join(OUT, "heavy_armour.slabs.json"), "w") as f:
    json.dump(summary, f, indent=1)
    f.write("\n")
z = [(o.matrix_world @ v.co).z for o in game for v in o.data.vertices]
log("GAME", {o.name: tris(o) for o in game})
log("TOTAL tris", sum(tris(o) for o in game), "height", round(max(z) - min(z), 3), "feet", round(min(z), 4))

bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "heavy_armour_game.blend"))
select_only(game)
bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, "heavy_armour_game.glb"), export_format="GLB", use_selection=True,
                          export_animations=False)
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, "heavy_armour.fbx"), use_selection=True, object_types={"MESH"},
                         use_mesh_modifiers=True, mesh_smooth_type="OFF", use_tspace=False, path_mode="STRIP",
                         embed_textures=False, apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE",
                         axis_forward="-Z", axis_up="Y")
log("DONE", OUT)
