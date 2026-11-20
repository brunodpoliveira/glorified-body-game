"""T55: new gloves with fingers on a character (Bruno, 2026-11-17: "New hands first", "Yes, rig them").

Run (through the kit wrapper):
  run_blender.sh -b --factory-startup -P tools/characters_hands.py -- <class glb> <glove glb> <out glb> [--scale S] [--weight W] [--keep-from D]
      the first fit and the rig, in one run
  ... -- <class glb> <glove glb> <out glb> [options] --setup <class>_hands_setup.blend
      the first fit only, saved as a .blend for a fit by hand (Bruno, 2026-11-17: "give me the intact removed glove worker
      + new gloved hand and i set it up for you manually"): glove_L and glove_R are plain objects, no bones
  ... -- <class glb> <glove glb> <out glb> --from <class>_hands_setup.blend
      the rig of the gloves as placed in that .blend (move, turn, scale or edit glove_L and glove_R freely; the right
      glove's mesh is the mirror of the left one, so its object turn is a plain turn). The file opens on the clip idle,
      so a glove is read as fitted to the POSED hand and moved to the rest hand.
      --mirror-right: the left glove is the mirror of the right one. --save-fit F: write each glove's fit on its hand
      bone (the glove frame in the bone's rest frame) and stop. --copy-fit F: put the gloves by such a fit (the soldier
      takes the guard's, Bruno 2026-11-18). --fit-side Right: both hands take the right hand's fit (the mirror). --snap-cuff: the glove's open edge snaps onto the
      body's open edge next to it. --repaint r,g,b: one flat glove colour and a flat normal map.

The T53 gloves are one fused piece past the palm, so finger bones cannot curl them. This step swaps them:
1. Import the class (the rig, the meshes, the clips). Delete the old glove: every vertex weighted over half to a hand bone.
2. The glove (a T55 3D Studio model): one left hand in its own frame, the fingers to +Z, the back of the hand to +X, the
   thumb to +Y. Welded by distance. For each side it is fitted to the hand bone: the fingers along the bone, the thumb
   forward (the figure faces +X in the file, the palms to the thighs), the back of the hand outward. The right hand is
   the mirror. The scale: the new palm as wide as the mean of the two old ones. The place: the glove's wrist (its
   narrowest row) on the wrist joint, centred across the arm as the old glove was.
   The old glove: the vertices over half on the hand bone. With --keep-from D, a welded piece of them that starts more
   than D metres from the wrist stays: a thing he holds (the lab worker's hose, 5.3 cm out; his glove starts at 1.3).
3. 15 finger bones a hand, with mixamo names (mixamorig:RightHandIndex1 ... RightHandThumb3), so Unity's Humanoid maps
   them. Each finger's joints come from its piece of the glove: the knuckle a quarter of the finger below the web, then
   45 % and 75 % of the way to the tip.
   The cuff: the automatic fits of the cuff (a squeeze, a stretch, a cut) all left a step or a gap at the wrist. The
   cuff is now fitted by hand (--setup, then --from).
3. 15 finger bones a hand, with mixamo names (mixamorig:RightHandIndex1 ... RightHandThumb3), so Unity's Humanoid maps
   them. Each finger's joints come from its piece of the glove: the knuckle a quarter of the finger below the web, then
   45 % and 75 % of the way to the tip.
   The cuff: the old sleeve or cuff stays (the lab worker's green cuff, the soldier's brown cuff). The new glove is cut
   at its own wrist (its narrowest row): its flared opening and inner rim go. The plain tube left reaches 1 cm inside
   the old surface (stretched if short), comes in to 95 % of the arm's radius there, takes the old radius where the old
   surface ends, and blends to its own shape over 2.5 cm. (Two tries were dropped: a stretch of the whole new cuff up
   the arm crumpled its rim, and a squeeze of the uncut opening made a neck.)
4. The weights: each glove vertex belongs to one region (the palm, one finger or the thumb). Inside a finger it blends
   along that finger's own three bones (soft at the joints) and into the palm at the knuckle. The cuff past the wrist is
   half on the forearm. (The first try took the two nearest bones of any finger: the curl tore the web between them.)
5. Export one GLB with every clip. tools/characters.sh reads it as the class file (ONE_FILE).
--scale: the glove's scale, in place of the old palms' width (the power armour: its old hand was small and blocky; it
takes the soldier's scale times the ratio of the forearms, 0.252). --weight: the cut for the old glove (default 0.5;
the armour 0.3, so the scraps of its old hand go).
"""
import math
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.kdtree import KDTree

ARGS = sys.argv[sys.argv.index("--") + 1:]
CLASS_GLB, GLOVE_GLB, OUT_GLB = ARGS[:3]


def option(name, default):
    return float(ARGS[ARGS.index(name) + 1]) if name in ARGS else default


SCALE = option("--scale", 0.0)  # the glove's scale; 0 = the old palms' mean width (the power armour: its old hand was small)
CUT = option("--weight", 0.5)   # the old glove: the vertices over this weight on a hand bone
KEEP_FROM = option("--keep-from", 0.0)  # metres: a welded piece over the cut that starts farther from the wrist stays
SETUP = ARGS[ARGS.index("--setup") + 1] if "--setup" in ARGS else ""  # write a .blend for the hand fit by hand, no rig
FROM = ARGS[ARGS.index("--from") + 1] if "--from" in ARGS else ""     # rig the gloves of a .blend fitted by hand
MIRROR_RIGHT = "--mirror-right" in ARGS  # with --from: the left glove is the mirror of Bruno's right one
SNAP_CUFF = "--snap-cuff" in ARGS        # with --from: the glove's open edge snaps onto the old cuff's open edge
REPAINT = ARGS[ARGS.index("--repaint") + 1] if "--repaint" in ARGS else ""  # with --from: r,g,b: one flat glove colour
SAVE_FIT = ARGS[ARGS.index("--save-fit") + 1] if "--save-fit" in ARGS else ""  # with --from: write each glove's fit on its hand bone (JSON), then stop
COPY_FIT = ARGS[ARGS.index("--copy-fit") + 1] if "--copy-fit" in ARGS else ""  # with --from: put the gloves by a saved fit (another class's)
FIT_SIDE = ARGS[ARGS.index("--fit-side") + 1] if "--fit-side" in ARGS else ""  # with --copy-fit: both hands take this side's fit
FINGERS = ("Index", "Middle", "Ring", "Pinky")  # from the thumb side
FORWARD = Vector((1.0, 0.0, 0.0))  # the figure's front in the class file


def log(*parts):
    print("[characters_hands]", *parts, flush=True)


# ---------------------------------------------------------------- 1. the class

if FROM:
    bpy.ops.wm.open_mainfile(filepath=FROM)
else:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=CLASS_GLB)
    for c in bpy.data.collections:
        if c.name.startswith("glTF_not_exported"):
            for o in list(c.objects):
                bpy.data.objects.remove(o, do_unlink=True)
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
meshes = [o for o in bpy.data.objects if o.type == "MESH" and any(m.type == "ARMATURE" for m in o.modifiers)
          and not o.name.startswith("glove_")]
AW = arm.matrix_world


def bone_world(name):
    b = arm.data.bones[name]
    return AW @ b.head_local, AW @ b.tail_local


def pieces(o, ids):
    """The connected pieces of some vertices of a mesh, welded by place (the glTF import splits them at UV seams)."""
    W = o.matrix_world
    P = {i: W @ o.data.vertices[i].co for i in ids}
    kd = KDTree(len(ids))
    for k, i in enumerate(ids):
        kd.insert(P[i], k)
    kd.balance()
    s = set(ids)
    adj = {i: set() for i in ids}
    for e in o.data.edges:
        a, b = e.vertices
        if a in s and b in s:
            adj[a].add(b)
            adj[b].add(a)
    for i in ids:
        for _, k, _ in kd.find_range(P[i], 0.0005):
            adj[i].add(ids[k])
    seen, out = set(), []
    for i in ids:
        if i in seen:
            continue
        stack, comp = [i], []
        while stack:
            j = stack.pop()
            if j in seen:
                continue
            seen.add(j)
            comp.append(j)
            stack.extend(adj[j])
        out.append(comp)
    return out, P


old = {"Right": [], "Left": []}  # side -> the old glove's world points (none in a .blend fitted by hand: already gone)
for side in ("Right", "Left") if not FROM else ():
    hand = f"mixamorig:{side}Hand"
    wrist = bone_world(hand)[0]
    pts = []
    for o in meshes:
        if hand not in o.vertex_groups:
            continue
        gi = o.vertex_groups[hand].index
        over = [v.index for v in o.data.vertices if any(g.group == gi and g.weight > CUT for g in v.groups)]
        doomed = []
        if over:
            comps, P = pieces(o, over)
            for comp in comps:
                start = min((P[i] - wrist).length for i in comp)
                if KEEP_FROM and start > KEEP_FROM:
                    log(f"{side}: kept a piece of {len(comp)} vertices on the hand bone, from {start * 100:.1f} cm past the wrist (a thing he holds)")
                    continue
                doomed += comp
        pts += [o.matrix_world @ o.data.vertices[i].co for i in doomed]
        bm = bmesh.new()
        bm.from_mesh(o.data)
        bm.verts.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[bm.verts[i] for i in doomed], context="VERTS")
        bm.to_mesh(o.data)
        bm.free()
        o.data.update()
        if doomed:
            log(f"{side}: {len(doomed)} old glove vertices deleted from {o.name}")
    old[side] = pts

# ---------------------------------------------------------------- 2. the glove: its fingers and weights


def analyse(bm, cuff_z=None):
    """The glove's fingers, joints and weights, from its mesh in the glove frame (a LEFT hand: the fingers to +Z, the
    back of the hand to +X, the thumb to +Y). Returns a dict: chains (joint points), gweights (one dict a vertex),
    palm_c, glove_width."""
    bm.verts.ensure_lookup_table()
    G = [v.co.copy() for v in bm.verts]
    cz = min(p.z for p in G) if cuff_z is None else cuff_z

    def islands(ids):
        ids = set(ids)
        seen, out = set(), []
        for i in ids:
            if i in seen:
                continue
            stack, comp = [i], []
            while stack:
                j = stack.pop()
                if j in seen:
                    continue
                seen.add(j)
                comp.append(j)
                stack.extend(e.other_vert(bm.verts[j]).index for e in bm.verts[j].link_edges if e.other_vert(bm.verts[j]).index in ids)
            out.append(comp)
        return sorted(out, key=len, reverse=True)

    def centre(ids):
        return sum((G[i] for i in ids), Vector()) / max(1, len(ids))

    fingers = None
    for cut in [0.12 + 0.02 * k for k in range(12)]:  # the highest cut that still gives four pieces over 8 vertices
        isl = [c for c in islands(i for i, p in enumerate(G) if p.z > cut) if len(c) >= 8]
        if len(isl) == 4:
            fingers = sorted(isl, key=lambda c: -centre(c).y)  # from the thumb side (+Y): index first
            break
    if fingers is None:
        raise SystemExit("the glove does not give four separate fingers")
    thumb = next(c for c in islands(i for i, p in enumerate(G) if p.z > -0.05) if centre(c).y > 0.15)
    web = [min(G[i].z for i in c) for c in fingers]
    tips = [max(G[i].z for i in c) for c in fingers]
    lanes = [centre(c).y for c in fingers]
    palm_c = centre([i for i, p in enumerate(G) if -0.15 < p.z < min(web) - 0.05 and p.y < 0.2])
    band = [p for p in G if min(web) - 0.12 < p.z < min(web) - 0.02 and p.y < max(lanes) + 0.08]
    glove_width = max(p.y for p in band) - min(p.y for p in band)
    spacing = min(abs(lanes[a] - lanes[a + 1]) for a in range(3))

    def column(k, z0, z1):
        sel = [p for p in G if z0 <= p.z <= z1 and abs(p.y - lanes[k]) < 0.5 * spacing]
        return sum(sel, Vector()) / len(sel) if sel else Vector((palm_c.x, lanes[k], 0.5 * (z0 + z1)))

    chains = {}
    for k, name in enumerate(FINGERS):
        zs = [web[k] - 0.25 * (tips[k] - web[k])]
        zs += [zs[0] + f * (tips[k] - zs[0]) for f in (0.45, 0.75, 1.0)]
        pts = [column(k, z - 0.03, z + 0.03) for z in zs]
        pts[-1] = Vector((pts[-2].x, pts[-2].y, tips[k]))
        chains[name] = pts
    t_tip = max((G[i] for i in thumb), key=lambda p: (p - palm_c).length)
    t_base = Vector((palm_c.x, palm_c.y + 0.45 * (max(lanes) - palm_c.y + 0.15), cz + 0.45 * (min(web) - cz)))
    chains["Thumb"] = [t_base.lerp(t_tip, f) for f in (0.0, 0.4, 0.72, 1.0)]

    # One region a vertex (the palm, one finger or the thumb): a vertex between two fingers never pulls on both (the
    # first try did, and the curl tore the web).
    thumb_ids = set(thumb)
    gweights = []
    along_finger = [-9.0] * len(G)  # where a vertex lies along its finger (chain_param), -9 on the palm
    finger_of = {i: k for k, piece in enumerate(fingers) for i in piece}
    for i, p in enumerate(G):
        if i in thumb_ids or (p.y > lanes[0] + 0.5 * spacing and p.z > cz + 0.3 * (min(web) - cz)):
            region = "Thumb"
        elif i in finger_of:
            region = FINGERS[finger_of[i]]  # above the web: the finger of its own piece (a slanted finger's side
            # crossed into the next lane, so its faces tore and the face rule cut them on the soldier's glove)
        else:
            k = min(range(4), key=lambda k: abs(p.y - lanes[k]))
            region = FINGERS[k] if p.z > chains[FINGERS[k]][0].z - 0.1 else None
        if region is None:
            gweights.append({"": 1.0})
            continue
        u = chain_param(p, chains[region])
        along_finger[i] = u
        w = chain_weights(u)
        gweights.append({(region + k if k else ""): v for k, v in w.items()})
    # Smooth the weights in two passes over the edges, between the palm and a finger and along a finger, never between
    # two fingers (the armour's thumb base had a vertex all on Thumb2 next to one all on the hand: a x10 stretch).
    regions = []
    for i, p in enumerate(G):
        keys = {k.rstrip("123") for k in gweights[i] if k}
        regions.append(keys.pop() if len(keys) == 1 else ("" if not keys else "mixed"))
    nbrs = [[e.other_vert(bm.verts[i]).index for e in bm.verts[i].link_edges] for i in range(len(G))]

    def joins(a, b):
        return regions[a] == regions[b] or "" in (regions[a], regions[b])

    for _ in range(2):
        new = []
        for i in range(len(G)):
            ns = [n for n in nbrs[i] if joins(i, n)]
            if not ns:
                new.append(gweights[i])
                continue
            acc = {}
            for k, v in gweights[i].items():
                acc[k] = acc.get(k, 0.0) + 0.5 * v
            for n in ns:
                for k, v in gweights[n].items():
                    acc[k] = acc.get(k, 0.0) + 0.5 * v / len(ns)
            new.append(acc)
        gweights = new
    # The faces that join two different fingers (the armour's thumb tip touches its index finger): they tear when the
    # two curl apart, so they go.
    # Only past 60 % of the first bone on every corner: the webs between the fingers and the palm stay whole (the first
    # rule took 72 web faces of the soldier's glove).
    split_faces = [f.index for f in bm.faces if len({regions[v.index] for v in f.verts} - {""}) > 1
                   and min(along_finger[v.index] for v in f.verts) > 0.6]

    # The glove's wrist: its narrowest row between the cuff and the palm (the first fit puts it on the wrist joint).
    rows = []
    for k in range(8):
        z0 = -0.45 + 0.025 * k
        sel = [p for p in G if z0 <= p.z < z0 + 0.025 and p.y < 0.2]
        if len(sel) >= 20:
            rows.append((max(p.y for p in sel) - min(p.y for p in sel), z0 + 0.0125))
    wrist_z = min(rows)[1] if rows else -0.375
    log(f"glove: palm width {glove_width:.3f}, web {[round(w, 3) for w in web]}, tips {[round(t, 3) for t in tips]}, wrist z {wrist_z:+.3f}")
    return {"chains": chains, "gweights": gweights, "palm_c": palm_c, "glove_width": glove_width, "wrist_z": wrist_z,
            "split_faces": split_faces}


def chain_param(p, pts):
    """Where p lies along a chain of three bones: 0 at the knuckle, 1 and 2 at the next joints, 3 at the tip. Under 0
    below the knuckle (toward the palm), along the first bone's line."""
    best, u = None, 0.0
    for j in range(3):
        a, b = pts[j], pts[j + 1]
        ab = b - a
        t = (p - a).dot(ab) / max(1e-9, ab.length_squared)
        tc = max(0.0 if j else -1.0, min(1.0, t))
        d = (p - (a + ab * tc)).length
        if best is None or d < best:
            best, u = d, j + tc
    return u


def chain_weights(u):
    """The weights along one finger: the palm ("") under the knuckle, the three bones above, soft blends at the
    knuckle (0.3 of a bone each side) and at the two joints (0.15 each side)."""
    s = max(0.0, min(1.0, (u + 0.3) / 0.6))
    w = {}
    if s < 1.0:
        w[""] = 1.0 - s
    if s > 0.0:
        for j, lo, hi in ((1, -9.0, 0.85), (2, 1.15, 1.85), (3, 2.15, 9.0)):
            if lo <= u <= hi:
                w[str(j)] = w.get(str(j), 0.0) + s
        for j in (1, 2):
            if j - 0.15 < u < j + 0.15:
                a = (u - (j - 0.15)) / 0.3
                w[str(j)] = w.get(str(j), 0.0) + s * (1.0 - a)
                w[str(j + 1)] = w.get(str(j + 1), 0.0) + s * a
    return w


MIRROR = Matrix.Diagonal((1.0, -1.0, 1.0, 1.0))  # the left glove's frame to the right glove's (the thumb side flips)


def hand_frame(side):
    head, tail = bone_world(f"mixamorig:{side}Hand")
    up = (tail - head).normalized()
    thumb_dir = (FORWARD - up * FORWARD.dot(up)).normalized()
    back = up.cross(thumb_dir) if side == "Right" else thumb_dir.cross(up)
    return head, up, thumb_dir, back


def rig_glove(side, obj, info, place, overrides=None):
    """The glove object (its mesh in its own frame, `place` = the glove frame to the world) becomes a skinned glove:
    15 finger bones from its fingers, the weights, the mesh in the world, parented to the armature."""
    hand, fore = f"mixamorig:{side}Hand", f"mixamorig:{side}ForeArm"
    head, up, _, back = hand_frame(side)
    me = obj.data
    if obj.data.users > 1:  # a copy that shares its mesh with another glove: its own copy of the mesh
        obj.data = me = obj.data.copy()
    if info.get("split_faces"):
        bm = bmesh.new()
        bm.from_mesh(me)
        bm.faces.ensure_lookup_table()
        bmesh.ops.delete(bm, geom=[bm.faces[i] for i in info["split_faces"]], context="FACES_ONLY")
        bm.to_mesh(me)
        bm.free()
        log(f"{side}: {len(info['split_faces'])} faces between two fingers removed")
    me.transform(obj.matrix_world)
    if obj.matrix_world.determinant() < 0:
        me.flip_normals()  # a negative scale (a mirror made in Blender) turns the faces inside out
    obj.matrix_world = Matrix.Identity(4)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm.data.edit_bones
    inv = AW.inverted()
    names = []
    for finger, jp in info["chains"].items():
        parent = eb[hand]
        for j in range(3):
            b = eb.new(f"mixamorig:{side}Hand{finger}{j + 1}")
            b.head, b.tail = inv @ (place @ jp[j]), inv @ (place @ jp[j + 1])
            b.parent = parent
            b.use_connect = j > 0
            b.align_roll(inv.to_3x3() @ back)
            parent = b
            names.append(b.name)
    bpy.ops.object.mode_set(mode="OBJECT")
    obj.vertex_groups.clear()
    for n in [hand, fore] + names:
        obj.vertex_groups.new(name=n)
    for v in me.vertices:
        along = (v.co - head).dot(up)
        cuff = max(0.0, min(0.5, -along / 0.06)) if along < 0 else 0.0  # past the wrist: half on the forearm
        for key, wi in info["gweights"][v.index].items():
            group = hand if key == "" else f"mixamorig:{side}Hand{key}"
            obj.vertex_groups[group].add([v.index], wi * (1.0 - cuff), "ADD")
        if cuff > 0:
            obj.vertex_groups[fore].add([v.index], cuff, "ADD")
    for i, groups in (overrides or {}).items():  # a snapped seam vertex moves as the cuff vertex it sits on
        for g in obj.vertex_groups:
            g.remove([i])
        for name, w in groups:
            g = obj.vertex_groups.get(name) or obj.vertex_groups.new(name=name)
            g.add([i], w, "REPLACE")
    for poly in me.polygons:
        poly.use_smooth = True
    obj.parent = arm
    mod = obj.modifiers.new("Armature", "ARMATURE")
    mod.object = arm
    log(f"{side}: glove {len(me.vertices)} vertices, {len(names)} finger bones")


def export(objs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        # A .blend fitted by hand may hide the armature (Bruno hid it to work on the gloves): a hidden object is not
        # selected, so the export dropped the rig and the clips. Show every object the export needs.
        for c in o.users_collection:
            c.hide_viewport = False
            lc = bpy.context.view_layer.layer_collection.children.get(c.name)
            if lc is not None:
                lc.exclude = False
                lc.hide_viewport = False
        o.hide_viewport = False
        o.hide_select = False
        o.hide_set(False)
        o.select_set(True)
    missing = [o.name for o in objs if not o.select_get()]
    if missing:
        raise SystemExit(f"not selectable, not exported: {missing}")
    # The glTF export samples each clip through the pose. unpose_gloves() sets the armature to the rest position for the
    # rig: in that position every sample is the rest pose, and every clip came out frozen (2 keys, no travel: the walk
    # and the run of the six T55 classes measured 0 in tools/characters_clips.py). The export uses the pose position.
    arm.data.pose_position = "POSE"
    bpy.context.view_layer.update()
    bpy.ops.export_scene.gltf(filepath=OUT_GLB, export_format="GLB", use_selection=True, export_animations=True,
                              export_animation_mode="ACTIONS", export_skins=True, export_yup=True)
    log("wrote", OUT_GLB, "bones", len(arm.data.bones), "actions", [a.name for a in bpy.data.actions])


def mirror_right_to_left():
    """The left glove from Bruno's right one (Bruno, 2026-11-17: "i only did the right hand on the correct position for
    each model. i trust you can replicate it on the left hand"): his mesh, mirrored, and his place, mirrored through the
    two hand bones (the wrist to the wrist, the right hand's line to the left one's), so an uneven rest pose still fits."""
    right = bpy.data.objects["glove_R"]
    old_left = bpy.data.objects.get("glove_L")
    mats = list(right.data.materials)
    if old_left is not None:
        bpy.data.objects.remove(old_left, do_unlink=True)
    me = right.data.copy()
    me.name = "glove_L"
    me.transform(MIRROR)
    me.flip_normals()
    left = bpy.data.objects.new("glove_L", me)
    bpy.context.scene.collection.objects.link(left)
    hr, ur = hand_frame("Right")[:2]
    hl, ul = hand_frame("Left")[:2]
    S = Matrix.Diagonal((1.0, -1.0, 1.0, 1.0))  # the figure's mirror (its left and right are -Y and +Y)
    turn = (S.to_3x3() @ ur).rotation_difference(ul).to_matrix().to_4x4()
    A = Matrix.Translation(hl) @ turn @ S @ Matrix.Translation(-hr)
    left.matrix_world = A @ right.matrix_world @ MIRROR
    log(f"Left: the mirror of the right glove ({len(me.vertices)} vertices), turned {math.degrees((S.to_3x3() @ ur).angle(ul)):.1f} degrees to the left hand's line")


def repaint(obj, rgb):
    """One flat colour on the glove's base colour picture and a flat normal map (Bruno, 2026-11-17: "lab worker needs a
    texture repaint": the guessed palm side carried smears and their relief)."""
    import numpy as np
    col = np.array([float(c) for c in rgb.split(",")], dtype=np.float32)
    for m in obj.data.materials:
        if m is None or not m.node_tree:
            continue
        for n in m.node_tree.nodes:
            if n.type != "TEX_IMAGE" or n.image is None:
                continue
            img = n.image
            w, h = img.size
            px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
            linked = [l.to_socket.name for l in n.outputs["Color"].links]
            if any("Base" in t for t in linked):
                px[..., :3] = col
            elif any(l.to_node.type == "NORMAL_MAP" for l in n.outputs["Color"].links):
                px[..., :3] = (0.5, 0.5, 1.0)
            else:
                continue
            img.pixels[:] = px.ravel()
            img.pack()
            log(f"repaint: {img.name} {'flat colour ' + rgb if any('Base' in t for t in linked) else 'flat normal'}")


def snap_seam(side, obj):
    """The glove's open edge onto the body's open edge next to it (Bruno, 2026-11-17: the lab worker's "vertices
    connect-the-dots"; he cut the glove's base and set its opening at the sleeve's band). Each open-edge vertex of the
    glove moves to the nearest point of the body's open edges within 4 cm of the glove's opening, and takes the weights
    of the nearer body vertex of that edge. Returns the weight overrides."""
    gm = obj.data
    W = obj.matrix_world
    use = {}
    for poly in gm.polygons:
        for k in poly.edge_keys:
            use[k] = use.get(k, 0) + 1
    glove_open = sorted({i for k, n in use.items() if n == 1 for i in k})
    if not glove_open:
        log(f"{side}: the glove has no open edge: no seam to snap")
        return {}
    gp = {i: W @ gm.vertices[i].co for i in glove_open}
    segs = []  # (a, b, groups at a, groups at b) of the body's open edges near the glove's opening
    for o in meshes:
        bu = {}
        for poly in o.data.polygons:
            for k in poly.edge_keys:
                bu[k] = bu.get(k, 0) + 1
        ow = o.matrix_world
        for (i, j), n in bu.items():
            if n != 1:
                continue
            a, b = ow @ o.data.vertices[i].co, ow @ o.data.vertices[j].co
            if min(min((a - q).length, (b - q).length) for q in gp.values()) > 0.04:
                continue
            ga = [(o.vertex_groups[g.group].name, g.weight) for g in o.data.vertices[i].groups]
            gb = [(o.vertex_groups[g.group].name, g.weight) for g in o.data.vertices[j].groups]
            segs.append((a, b, ga, gb))
    if not segs:
        log(f"{side}: no body edge within 4 cm of the glove's opening: no seam to snap")
        return {}
    inv = W.inverted()
    overrides, worst = {}, 0.0
    for i, p in gp.items():
        best = None
        for a, b, ga, gb in segs:
            ab = b - a
            t = max(0.0, min(1.0, (p - a).dot(ab) / max(1e-12, ab.length_squared)))
            q = a + ab * t
            d = (q - p).length
            if best is None or d < best[0]:
                best = (d, q, ga if t < 0.5 else gb)
        worst = max(worst, best[0])
        gm.vertices[i].co = inv @ best[1]
        overrides[i] = best[2]
    log(f"{side}: seam snapped: {len(glove_open)} glove edge vertices onto {len(segs)} body edges, the farthest moved {worst * 100:.1f} cm")
    return overrides


def glove_objects():
    """Bruno's gloves by place, not by name (he made the lab worker's left glove as a copy, "glove_R.001"): each side
    takes the glove mesh nearest its hand, in the pose the file opens on."""
    bpy.context.view_layer.update()
    found = {}
    cands = [o for o in bpy.data.objects if o.type == "MESH" and o.name.startswith("glove")]
    for side in ("Right", "Left"):
        hand = (AW @ arm.pose.bones[f"mixamorig:{side}Hand"].matrix).translation
        def dist(o):
            pts = [o.matrix_world @ v.co for v in o.data.vertices]
            return (sum(pts, Vector()) / max(1, len(pts)) - hand).length
        free = [o for o in cands if o not in found.values()]
        if free:
            found[side] = min(free, key=dist)
    return found


def unpose_gloves(gloves):
    """The .blend opens on the clip "idle" at its first frame, so Bruno fitted each glove to the POSED hand (the right
    hand of the soldier sits 24.7 cm and 33 degrees from its rest place there). The rig and the export work in the rest
    pose: each glove moves from its posed hand bone to the same bone at rest."""
    for side, obj in gloves.items():
        pb = arm.pose.bones[f"mixamorig:{side}Hand"]
        posed = AW @ pb.matrix
        rest = AW @ pb.bone.matrix_local
        obj.matrix_world = rest @ posed.inverted() @ obj.matrix_world
        obj.name = f"glove_{side[0]}"
        log(f"{side}: the glove moved from the posed hand to the rest hand ({(posed.translation - rest.translation).length * 100:.1f} cm)")
    arm.data.pose_position = "REST"
    bpy.context.view_layer.update()


def to_glove_frame(obj):
    """The matrix from the glove frame (a LEFT hand: fingers +Z, back +X, thumb +Y) to the object's local mesh: the
    identity, or the mirror when the local mesh is a right hand (the thumb row at -Y)."""
    side = [v.co.y for v in obj.data.vertices if -0.05 < v.co.z < 0.12 and abs(v.co.y) > 0.2]
    return MIRROR if side and sum(side) / len(side) < 0 else Matrix.Identity(4)


def check_alignment(side, place):
    """How the glove sits on its hand bone at rest: the finger line against the bone, the back of the hand against the
    back of the bone's hand frame, and the glove's wrist against the joint."""
    head, up, thumb_dir, back = hand_frame(side)
    R = place.to_3x3()
    fingers = (R @ Vector((0, 0, 1))).normalized()
    gback = (R @ Vector((1, 0, 0))).normalized()
    return (math.degrees(fingers.angle(up)), math.degrees(gback.angle(back)))


if FROM:
    # ------------------------------------------------------------ the hand fit of Bruno: rig what he placed
    gloves = glove_objects()
    if MIRROR_RIGHT:
        gloves.pop("Left", None)
    unpose_gloves(gloves)
    if MIRROR_RIGHT:
        mirror_right_to_left()
        gloves["Left"] = bpy.data.objects["glove_L"]
    if SAVE_FIT or COPY_FIT:
        import json
        fit = json.load(open(COPY_FIT)) if COPY_FIT else {}
        for side in ("Right", "Left"):
            obj = gloves[side]
            # The hand's own frame (the back of the hand, the thumb line, the hand's line; the wrist joint), not the
            # bone's local axes: the soldier's and the guard's hand bones have different rolls (the first copy turned
            # the soldier's gloves 45 degrees about the hand).
            head, up, thumb_dir, back = hand_frame(side)
            rest = Matrix.Translation(head) @ Matrix((back, thumb_dir, up)).transposed().to_4x4()
            tf = to_glove_frame(obj)
            if SAVE_FIT:
                # the glove frame to the hand bone's rest frame (Bruno's fit of this class, after the unpose)
                fit[side] = [list(r) for r in rest.inverted() @ obj.matrix_world @ tf]
            else:
                # Bruno, 2026-11-18: "Copy the guard's fit" (the soldier's hand bone sits off his visual hand, and his own
                # fit put the gun 4-5 cm under the glove's palm): the same glove on the same place of the hand bone.
                # --fit-side: both hands take one side's fit. In each hand's own frame that is the exact mirror (Bruno,
                # 2026-11-18: the soldier's left glove, on the guard's left fit, stood out of his brown cuff with a hole).
                obj.matrix_world = rest @ Matrix(fit[FIT_SIDE or side]) @ tf.inverted()
                log(f"{side}: the glove put by the fit of {COPY_FIT}")
        if SAVE_FIT:
            json.dump(fit, open(SAVE_FIT, "w"), indent=1)
            log("wrote the fit", SAVE_FIT)
            raise SystemExit(0)
    built = []
    for side in ("Right", "Left"):
        obj = gloves.get(side)
        if obj is None:
            raise SystemExit(f"no glove for the {side.lower()} hand in {FROM}")
        shared = bpy.data.materials.get("glove")
        if shared is not None:  # one glove material for both hands (a copy in Blender made "glove.001")
            for k, m in enumerate(obj.data.materials):
                if m is not None and m.name.startswith("glove") and m is not shared:
                    obj.data.materials[k] = shared
        if REPAINT:
            repaint(obj, REPAINT)
        to_frame = to_glove_frame(obj)
        info = None
        for frame in (to_frame, MIRROR if to_frame is not MIRROR else Matrix.Identity(4)):
            bm = bmesh.new()
            bm.from_mesh(obj.data)
            bm.transform(frame)
            try:
                info = analyse(bm)  # no thumb at +Y: the other hand's frame
                to_frame = frame
                break
            except (StopIteration, SystemExit):
                pass
            finally:
                bm.free()
        if info is None:
            raise SystemExit(f"{side}: no fingers and thumb found in {obj.name}")
        place = obj.matrix_world @ to_frame  # the glove frame to the world (det -1 for a right hand)
        fing, bk = check_alignment(side, place)
        log(f"{side}: alignment on the hand bone: finger line {fing:.1f} deg off the bone, back of the hand {bk:.1f} deg off, "
            f"object det {obj.matrix_world.determinant():+.3f}, local mesh {'right' if to_frame == MIRROR else 'left'}")
        overrides = snap_seam(side, obj) if SNAP_CUFF else None
        rig_glove(side, obj, info, place, overrides)
        built.append(obj)
    export([arm] + meshes + built)
else:
    # ------------------------------------------------------------ the first fit, then the rig (or the .blend for Bruno)
    bpy.ops.import_scene.gltf(filepath=GLOVE_GLB)
    glove_src = next(o for o in bpy.context.selected_objects if o.type == "MESH")
    for m in glove_src.data.materials:
        if m is not None:
            m.name = "glove"  # the map set <class>_glove (tools/characters_basecolor.py --maps)
    gbm = bmesh.new()
    gbm.from_mesh(glove_src.data)
    gbm.transform(glove_src.matrix_world)
    bmesh.ops.remove_doubles(gbm, verts=gbm.verts, dist=0.0005)
    info = analyse(gbm)
    width = {}
    for side in ("Right", "Left"):
        head, up, thumb_dir, back = hand_frame(side)
        c = sum(old[side], Vector()) / max(1, len(old[side]))
        across = [(p - c).dot(thumb_dir) for p in old[side]] or [0.0]
        width[side] = max(across) - min(across)
    built = []
    for side in ("Right", "Left"):
        head, up, thumb_dir, back = hand_frame(side)
        basis = Matrix((back, thumb_dir, up)).transposed()  # det -1 for the right hand: the mirror of the left glove
        if not old[side]:
            raise SystemExit(f"{side}: no old glove to measure")
        old_c = sum(old[side], Vector()) / len(old[side])
        scale = SCALE or sum(width.values()) / len(width) / info["glove_width"]
        # The glove's wrist (its narrowest row, on the palm's line) goes on the wrist joint (the hand bone's head),
        # centred across the arm as the old glove was. The first try met the palm centres, but an old glove is a
        # half-fist whose centre sits near the knuckles: every new glove sat too far toward the fingertips.
        target = head + ((old_c - head) - up * (old_c - head).dot(up))
        source = Vector((info["palm_c"].x, info["palm_c"].y, info["wrist_z"]))
        place = Matrix.Translation(target) @ (basis.to_4x4() @ Matrix.Diagonal((scale, scale, scale, 1.0))) @ Matrix.Translation(-source)
        log(f"{side}: old palm width {width[side]:.3f} m, scale x{scale:.4f}, det {basis.determinant():+.2f}")
        me = bpy.data.meshes.new(f"glove_{side[0]}")
        gbm.to_mesh(me)
        for m in glove_src.data.materials:
            me.materials.append(m)
        for poly in me.polygons:
            poly.use_smooth = True
        obj = bpy.data.objects.new(f"glove_{side[0]}", me)
        bpy.context.scene.collection.objects.link(obj)
        if side == "Right":
            me.transform(MIRROR)  # the right glove's own mesh is the mirror, so its object turn is a plain turn
            me.flip_normals()
            obj.matrix_world = place @ MIRROR
        else:
            obj.matrix_world = place
        built.append((side, obj, place))
    bpy.data.objects.remove(glove_src, do_unlink=True)
    if SETUP:
        # The .blend for the hand fit by hand: the class with its old gloves gone, the two new gloves as plain objects.
        bpy.ops.wm.save_as_mainfile(filepath=SETUP)
        log("wrote the setup", SETUP)
    else:
        for side, obj, place in built:
            rig_glove(side, obj, info, place)
        export([arm] + meshes + [o for _, o, _ in built])
