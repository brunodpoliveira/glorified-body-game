"""One atlas material for a stock weapon with many materials (round 481: the grenade launcher W4b had 11 materials,
33 maps, 11 draws in each pass).

Run (through tools/weapon_atlas.sh and ~/MEGA/glorified/production/kit/run_blender.sh, never alone):
  blender -b --factory-startup -P tools/weapon_atlas.py -- STOCK_DIR THING SIZE OUT.fbx OUT_DIR

STOCK_DIR holds the record of the stock import: SM_Shared_THING.fbx (the mesh, its UVs per material, the hold points
as empties), entry.json (its weapons_manifest.json entry) and the maps T_Shared_<stem>_<map>.png of each material.

1. The FBX goes in, its import transform applied: the mesh and the points are in the Blender metres of the stock step
   again (checked against entry.json: points to 1 mm, size to 2 mm).
2. A new UV map "atlas": a copy of the stock UVs, the islands packed into one square. No turn of an island and one scale
   for all, so the texel density stays even and each island keeps its tangent frame (the normal map values stay valid).
   The seams do not change, so the vertex count stays.
3. Cycles copies each map (an emission bake, no light, Non-Color in and out): BaseColor, MetallicSmoothness (RGB and
   alpha), Normal. The empty texels get a neutral value (the mean colour, a flat normal); the bake margin (4 px, a gap of 8 px between islands)
   stops the mips from bleeding at the island edges.
4. The old UV map goes, one material slot (M_Shared_THING_atlas) on every face, and the FBX is written with the same
   export settings as tools/weapons_stock_blender.py.
OUT_DIR/: T_Shared_THING_atlas_BaseColor.png, _MetallicSmoothness.png, _Normal.png, atlas_record.json.
"""
import json, math, os, sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

ARGS = sys.argv[sys.argv.index("--") + 1:]
STOCK, THING, SIZE, OUT_FBX, OUT = ARGS[0], ARGS[1], int(ARGS[2]), ARGS[3], ARGS[4]
os.makedirs(OUT, exist_ok=True)
MAPS = ("BaseColor", "MetallicSmoothness", "Normal")
MARGIN_PX = 4


def log(*parts):
    print("[atlas]", *parts, flush=True)


def fail(msg):
    log("FAIL:", msg)
    sys.exit(1)


entry = json.load(open(os.path.join(STOCK, "entry.json")))
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=os.path.join(STOCK, f"SM_Shared_{THING}.fbx"))
scene = bpy.context.scene
meshes = [o for o in scene.objects if o.type == "MESH"]
if len(meshes) != 1:
    fail(f"{len(meshes)} meshes in the FBX, not 1")
gun = meshes[0]
empties = [o for o in scene.objects if o.type == "EMPTY"]

# ---------------------------------------------------------------- 1. back to the Blender metres of the stock step
world = {e.name: e.matrix_world.copy() for e in empties}
for e in empties:
    e.parent = None
    e.matrix_world = world[e.name]
bpy.ops.object.select_all(action="DESELECT")
gun.select_set(True)
bpy.context.view_layer.objects.active = gun
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
for e in empties:
    e.rotation_euler = (0, 0, 0)
    e.scale = (1, 1, 1)
    e.parent = gun
    e.matrix_parent_inverse = Matrix.Identity(4)
    e.location = world[e.name].to_translation()
points = {e.name: [round(c, 4) for c in e.location] for e in empties}
for name, want in entry["points_m"].items():
    if name not in points:
        fail(f"no point {name} in the FBX")
    d = (Vector(points[name]) - Vector(want)).length
    if d > 0.001:
        fail(f"the point {name} is at {points[name]}, the manifest has {want} ({d * 1000:.1f} mm)")
dims = [round(d, 4) for d in gun.dimensions]
if (Vector(dims) - Vector(entry["size_m"])).length > 0.002:
    fail(f"the size {dims} is not the manifest size {entry['size_m']}")
me = gun.data
tris = sum(len(p.vertices) - 2 for p in me.polygons)
log(f"{gun.name}: {len(me.vertices)} verts, {tris} triangles, size {dims}, points {points}")
if len(me.uv_layers) != 1:
    fail(f"the UV maps are {[l.name for l in me.uv_layers]}, not one")
stock_uv = me.uv_layers[0].name


def uv_keys(mesh, layer):
    """The vertex count a game engine sees: one vertex per (position, UV) pair."""
    data = mesh.uv_layers[layer].data
    return len({(l.vertex_index, round(data[l.index].uv[0], 5), round(data[l.index].uv[1], 5)) for l in mesh.loops})


def uv_area(mesh, layer):
    data = mesh.uv_layers[layer].data
    a = 0.0
    for p in mesh.polygons:
        uv = [data[i].uv for i in p.loop_indices]
        for i in range(1, len(uv) - 1):
            a += abs((uv[i].x - uv[0].x) * (uv[i + 1].y - uv[0].y) - (uv[i + 1].x - uv[0].x) * (uv[i].y - uv[0].y)) / 2
    return a


data = me.uv_layers[stock_uv].data
lo = min(min(d.uv[0], d.uv[1]) for d in data)
hi = max(max(d.uv[0], d.uv[1]) for d in data)
if lo < -0.001 or hi > 1.001:
    fail(f"the stock UVs go out of 0..1 ({lo:.3f} to {hi:.3f}): a tiled map, the copy bake cannot keep it")
keys_before = uv_keys(me, stock_uv)
area_before = uv_area(me, stock_uv)

# ---------------------------------------------------------------- 2. the atlas UVs
atlas = me.uv_layers.new(name="atlas", do_init=True)
me.uv_layers.active = atlas
atlas.active_render = True


def islands(mesh, layer):
    """The UV islands: faces joined where they share a vertex with the same UV. Each: its faces, material, UV box."""
    data = mesh.uv_layers[layer].data
    parent = {}

    def find(x):
        while parent[x] != x:
            parent[x] = parent[parent[x]]
            x = parent[x]
        return x

    def key(li):
        return (mesh.loops[li].vertex_index, round(data[li].uv[0], 5), round(data[li].uv[1], 5))

    for p in mesh.polygons:
        ks = [key(i) for i in p.loop_indices]
        for k in ks:
            parent.setdefault(k, k)
        r = find(ks[0])
        for k in ks[1:]:
            parent[find(k)] = r
    out = {}
    for p in mesh.polygons:
        r = find(key(p.loop_indices[0]))
        isl = out.setdefault(r, {"faces": [], "mats": set(), "box": [1e9, 1e9, -1e9, -1e9]})
        isl["faces"].append(p.index)
        isl["mats"].add(p.material_index)
        b = isl["box"]
        for i in p.loop_indices:
            u, v = data[i].uv
            b[0], b[1], b[2], b[3] = min(b[0], u), min(b[1], v), max(b[2], u), max(b[3], v)
    return list(out.values())


def skyline(rects, side):
    """Bottom-left skyline packing of (w, h) boxes, tallest first, no turn. The places, or None when they do not fit."""
    order = sorted(range(len(rects)), key=lambda i: (-rects[i][1], -rects[i][0]))
    sky = [(0.0, 0.0, side)]  # (x, y, width) segments
    places = [None] * len(rects)
    for i in order:
        w, h = rects[i]
        best = None
        for s0 in range(len(sky)):
            x = sky[s0][0]
            if x + w > side + 1e-9:
                break
            y, width, s1 = 0.0, 0.0, s0
            while width < w - 1e-12:
                if s1 >= len(sky):
                    y = None
                    break
                y = max(y, sky[s1][1])
                width += sky[s1][2]
                s1 += 1
            if y is None or y + h > side + 1e-9:
                continue
            if best is None or y < best[1] - 1e-12 or (abs(y - best[1]) < 1e-12 and x < best[0]):
                best = (x, y)
        if best is None:
            return None
        x, y = best
        places[i] = best
        # The new skyline: the segment [x, x + w] at y + h, the rest cut around it.
        new = []
        for sx, sy, sw in sky:
            if sx + sw <= x + 1e-12 or sx >= x + w - 1e-12:
                new.append((sx, sy, sw))
                continue
            if sx < x:
                new.append((sx, sy, x - sx))
            if sx + sw > x + w:
                new.append((x + w, sy, sx + sw - (x + w)))
        new.append((x, y + h, w))
        new.sort()
        merged = []
        for seg in new:
            if merged and abs(merged[-1][1] - seg[1]) < 1e-12 and abs(merged[-1][0] + merged[-1][2] - seg[0]) < 1e-9:
                merged[-1] = (merged[-1][0], seg[1], merged[-1][2] + seg[2])
            else:
                merged.append(seg)
        sky = merged
    return places


# Islands of one material with the same UV box and the same face count share texels in the stock maps (a mirrored or
# repeated part): they keep one shared place in the atlas, as in the stock maps.
isls = islands(me, stock_uv)
if any(len(i["mats"]) != 1 for i in isls):
    fail("a UV island with two materials")
groups = {}
for isl in isls:
    k = (next(iter(isl["mats"])), len(isl["faces"])) + tuple(round(c, 4) for c in isl["box"])
    groups.setdefault(k, []).append(isl)
boxes = [g[0]["box"] for g in groups.values()]
gap = 2.0 * MARGIN_PX / SIZE  # the space between two islands in the atlas: each one gets MARGIN_PX of bleed
lo_s, hi_s, fit = 0.2, 2.0, None
for _ in range(30):
    mid = (lo_s + hi_s) / 2
    rects = [((b[2] - b[0]) * mid + gap, (b[3] - b[1]) * mid + gap) for b in boxes]
    places = skyline(rects, 1.0)
    if places is None:
        hi_s = mid
    else:
        lo_s, fit = mid, (mid, places)
if fit is None:
    fail("the islands do not fit in one map")
scale_fit, places = fit
data = me.uv_layers["atlas"].data
src = me.uv_layers[stock_uv].data
for (k, members), b, (px, py) in zip(groups.items(), boxes, places):
    for isl in members:
        for f in isl["faces"]:
            for li in me.polygons[f].loop_indices:
                u, v = src[li].uv
                data[li].uv = (px + gap / 2 + (u - b[0]) * scale_fit, py + gap / 2 + (v - b[1]) * scale_fit)
log(f"{len(isls)} UV islands, {len(groups)} places in the atlas ({len(isls) - len(groups)} share a place), a gap of {2 * MARGIN_PX} px")
area_after = uv_area(me, "atlas")
scale = math.sqrt(area_after / area_before)
data = me.uv_layers["atlas"].data
lo = min(min(d.uv[0], d.uv[1]) for d in data)
hi = max(max(d.uv[0], d.uv[1]) for d in data)
if lo < -0.0001 or hi > 1.0001:
    fail(f"the packed UVs go out of 0..1 ({lo:.4f} to {hi:.4f})")
log(f"atlas UVs: the stock UV area {area_before:.4f} (in 1 map), packed {area_after:.4f}, the island scale {scale:.3f} "
    f"(1.0 = the texel density of the old {SIZE} maps), the UV box {lo:.4f} to {hi:.4f}")

# ---------------------------------------------------------------- 3. the copy bake
scene.render.engine = "CYCLES"
scene.cycles.device = "CPU"
scene.cycles.samples = 4
scene.cycles.use_denoising = False
scene.render.bake.margin = MARGIN_PX
scene.render.bake.margin_type = "EXTEND"
scene.render.bake.use_clear = False
scene.render.bake.target = "IMAGE_TEXTURES"
scene.view_settings.view_transform = "Standard"

stock_mats = {m["name"]: m for m in entry["materials"]}
target = bpy.data.images.new("atlas_target", SIZE, SIZE, alpha=True, float_buffer=True)
target.colorspace_settings.name = "Non-Color"
sources = {}  # (material, map) -> image
for slot, mat in enumerate(me.materials):
    name = mat.name
    if name not in stock_mats:
        # Blender may add a .001 to a name; the manifest has the plain one.
        base = name.rsplit(".", 1)[0]
        if base not in stock_mats:
            fail(f"the material {name} is not in entry.json")
        name = base
    m = stock_mats[name]
    for k in MAPS:
        f = m["maps"].get(k)
        if not f:
            fail(f"{name} has no {k} map")
        img = bpy.data.images.load(os.path.join(STOCK, f))
        img.colorspace_settings.name = "Non-Color"
        img.alpha_mode = "CHANNEL_PACKED"
        sources[(slot, k)] = img
    if m.get("color", [1, 1, 1, 1])[:3] != [1, 1, 1] or m.get("bump_scale", 1.0) != 1.0 or m.get("tiling", [1, 1]) != [1.0, 1.0]:
        fail(f"{name}: a tint, a bump scale or a tiling, the copy bake does not keep it")


def setup(pass_name):
    """Each material: its map on the stock UVs into an emission; the target image on the atlas UVs, active."""
    for slot, mat in enumerate(me.materials):
        mat.use_nodes = True
        nt = mat.node_tree
        nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        em = nt.nodes.new("ShaderNodeEmission")
        em.inputs["Strength"].default_value = 1.0
        uvn = nt.nodes.new("ShaderNodeUVMap")
        uvn.uv_map = stock_uv
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.interpolation = "Linear"
        tex.extension = "EXTEND"
        mp = {"color": "BaseColor", "ms_rgb": "MetallicSmoothness", "ms_a": "MetallicSmoothness", "normal": "Normal"}[pass_name]
        tex.image = sources[(slot, mp)]
        nt.links.new(uvn.outputs["UV"], tex.inputs["Vector"])
        nt.links.new(tex.outputs["Alpha" if pass_name == "ms_a" else "Color"], em.inputs["Color"])
        nt.links.new(em.outputs["Emission"], out.inputs["Surface"])
        auv = nt.nodes.new("ShaderNodeUVMap")
        auv.uv_map = "atlas"
        tgt = nt.nodes.new("ShaderNodeTexImage")
        tgt.image = target
        nt.links.new(auv.outputs["UV"], tgt.inputs["Vector"])
        for n in nt.nodes:
            n.select = False
        tgt.select = True
        nt.nodes.active = tgt


def mean_of(slot_map):
    """The mean colour of a map over all materials, by face area (the fill of the empty texels)."""
    acc, wsum = np.zeros(4), 0.0
    areas = np.zeros(len(me.materials))
    for p in me.polygons:
        areas[p.material_index] += p.area
    for slot in range(len(me.materials)):
        img = sources[(slot, slot_map)]
        px = np.array(img.pixels[:], dtype=np.float32).reshape(-1, 4)
        acc += px.mean(axis=0) * areas[slot]
        wsum += areas[slot]
    return acc / max(wsum, 1e-9)


def bake(pass_name, fill):
    target.pixels.foreach_set(np.tile(np.asarray(fill, dtype=np.float32), SIZE * SIZE))
    setup(pass_name)
    bpy.ops.object.bake(type="EMIT", margin=MARGIN_PX, margin_type="EXTEND", use_clear=False, target="IMAGE_TEXTURES")
    px = np.empty(SIZE * SIZE * 4, dtype=np.float32)
    target.pixels.foreach_get(px)
    log(f"baked {pass_name}")
    return px.reshape(SIZE, SIZE, 4)


mean_bc = mean_of("BaseColor")
mean_ms = mean_of("MetallicSmoothness")
bc = bake("color", [mean_bc[0], mean_bc[1], mean_bc[2], 1.0])
ms = bake("ms_rgb", [mean_ms[0], mean_ms[1], mean_ms[2], 1.0])
ms_a = bake("ms_a", [mean_ms[3]] * 3 + [1.0])
nm = bake("normal", [0.5, 0.5, 1.0, 1.0])


def save(arr, path):
    img = bpy.data.images.new(os.path.basename(path), SIZE, SIZE, alpha=True, float_buffer=False)
    img.colorspace_settings.name = "Non-Color"
    img.pixels.foreach_set(np.clip(arr, 0.0, 1.0).astype(np.float32).ravel())
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    log(f"wrote {path}")


prefix = os.path.join(OUT, f"T_Shared_{THING}_atlas")
bc[..., 3] = 1.0
save(bc, prefix + "_BaseColor.png")
ms_out = ms.copy()
ms_out[..., 3] = ms_a[..., 0]
save(ms_out, prefix + "_MetallicSmoothness.png")
nm[..., 3] = 1.0
save(nm, prefix + "_Normal.png")

# ---------------------------------------------------------------- 4. one material, the atlas UVs only, the FBX
me.uv_layers.remove(me.uv_layers[stock_uv])
keys_after = uv_keys(me, "atlas")
mat_name = f"M_Shared_{THING}_atlas"
mat = bpy.data.materials.new(mat_name)
me.materials.clear()
me.materials.append(mat)
for p in me.polygons:
    p.material_index = 0
me.update()
bpy.ops.object.select_all(action="DESELECT")
gun.select_set(True)
for e in empties:
    e.select_set(True)
bpy.context.view_layer.objects.active = gun
os.makedirs(os.path.dirname(OUT_FBX), exist_ok=True)
bpy.ops.export_scene.fbx(
    filepath=OUT_FBX, use_selection=True, object_types={"MESH", "EMPTY"}, use_mesh_modifiers=True,
    mesh_smooth_type="OFF", use_tspace=False, path_mode="STRIP", embed_textures=False,
    apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE", axis_forward="-Z", axis_up="Y",
    bake_space_transform=True, bake_anim=False, add_leaf_bones=False)
rec = {"thing": THING, "object": gun.name, "triangles": tris, "size_m": dims, "points_m": points, "material": mat_name,
       "from_materials": [m["name"] for m in entry["materials"]],
       "size": SIZE, "island_scale": round(scale, 4), "uv_area_stock": round(area_before, 4), "uv_area_atlas": round(area_after, 4),
       "uv_vertices_stock": keys_before, "uv_vertices_atlas": keys_after,
       "maps": {k: f"T_Shared_{THING}_atlas_{k}.png" for k in MAPS}}
json.dump(rec, open(os.path.join(OUT, "atlas_record.json"), "w"), indent=1)
log(f"{THING}: 1 material ({mat_name}), {SIZE} maps, island scale {scale:.3f}, UV vertices {keys_before} -> {keys_after}")
log("done")
