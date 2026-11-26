"""The built props of round 399 (no stock model exists). Metres, z up, the front to -y (Unity +z), the pivot at the floor centre
(a wall prop: its back at y 0; a ceiling prop: its top at z 0). Clean, bevelled, low-poly, early-2000s game look.
UVs: a box projection, 1 UV = 1 m. Usage (through tools/props_built.sh): blender -b -P this -- <props folder> <work folder> [thing ...]"""
import bpy, bmesh, math, os, sys
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:]
ASSETS, WORK, ONLY = argv[0], argv[1], argv[2:]
PARTS = []
MATS = {}

def log(m): print("[props_built] " + m, flush=True)

def mat(name):
    if name not in MATS: MATS[name] = bpy.data.materials.new(name)
    return MATS[name]

def finish(bm, name, material, loc=(0, 0, 0), rot=(0, 0, 0), bevel=0.0, seg=2, smooth=35):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    me.materials.append(mat(material))
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.matrix_world = Matrix.Translation(Vector(loc)) @ Matrix.Rotation(rot[2], 4, 'Z') @ Matrix.Rotation(rot[1], 4, 'Y') @ Matrix.Rotation(rot[0], 4, 'X')
    if bevel > 0:
        m = ob.modifiers.new("b", "BEVEL"); m.width = bevel; m.segments = seg; m.limit_method = 'ANGLE'; m.angle_limit = math.radians(40)
        bpy.context.view_layer.objects.active = ob; ob.select_set(True)
        bpy.ops.object.modifier_apply(modifier="b"); ob.select_set(False)
    me = ob.data
    for p in me.polygons: p.use_smooth = True
    me.set_sharp_from_angle(angle=math.radians(smooth))
    PARTS.append(ob)
    return ob

def box(size, at, material, bevel=0.0, rot=(0, 0, 0), seg=2, taper=None):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        s = 1.0
        if taper and v.co.z > 0: v.co.x *= taper[0]; v.co.y *= taper[1]
        v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
    return finish(bm, "box", material, at, rot, bevel, seg)

def cyl(r, h, at, material, n=20, r2=None, bevel=0.0, rot=(0, 0, 0), seg=2):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=n, radius1=r, radius2=r if r2 is None else r2, depth=h)
    return finish(bm, "cyl", material, at, rot, bevel, seg)

def ball(r, at, material, n=16, m=10, scale=(1, 1, 1), rot=(0, 0, 0)):
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=n, v_segments=m, radius=r)
    for v in bm.verts: v.co = Vector((v.co.x * scale[0], v.co.y * scale[1], v.co.z * scale[2]))
    return finish(bm, "ball", material, at, rot, smooth=80)

def lathe(profile, at, material, n=24, rot=(0, 0, 0), smooth=40):
    """profile: (radius, height) from the bottom to the top."""
    bm = bmesh.new(); rings = []
    for r, z in profile:
        if r < 1e-5: rings.append([bm.verts.new((0, 0, z))])
        else: rings.append([bm.verts.new((r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n), z)) for i in range(n)])
    for a, b in zip(rings, rings[1:]):
        for i in range(n):
            j = (i + 1) % n
            vs = []
            if len(a) == 1 and len(b) == 1: continue
            if len(a) == 1: vs = [a[0], b[j], b[i]]
            elif len(b) == 1: vs = [a[i], a[j], b[0]]
            else: vs = [a[i], a[j], b[j], b[i]]
            bm.faces.new(vs)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return finish(bm, "lathe", material, at, rot, smooth=smooth)

def tube(points, r, material, n=10, closed=False, cap=True, at=(0, 0, 0), rot=(0, 0, 0)):
    pts = [Vector(p) for p in points]; bm = bmesh.new(); rings = []
    k = len(pts)
    up = Vector((0, 0, 1))
    for i, p in enumerate(pts):
        a = pts[(i - 1) % k] if closed or i > 0 else p
        b = pts[(i + 1) % k] if closed or i < k - 1 else p
        t = (b - a).normalized()
        ref = up if abs(t.dot(up)) < 0.95 else Vector((1, 0, 0))
        s = t.cross(ref).normalized(); u = s.cross(t).normalized()
        rr = r[i] if isinstance(r, (list, tuple)) else r
        rings.append([bm.verts.new(p + s * rr * math.cos(2 * math.pi * q / n) + u * rr * math.sin(2 * math.pi * q / n)) for q in range(n)])
    pairs = list(zip(rings, rings[1:])) + ([(rings[-1], rings[0])] if closed else [])
    for a, b in pairs:
        for q in range(n): bm.faces.new((a[q], a[(q + 1) % n], b[(q + 1) % n], b[q]))
    if cap and not closed: bm.faces.new(rings[0][::-1]); bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return finish(bm, "tube", material, at, rot, smooth=50)

def arc(cx, cy, r, a0, a1, n, z=0.0, plane="xy"):
    out = []
    for i in range(n + 1):
        a = a0 + (a1 - a0) * i / n
        u, v = cx + r * math.cos(a), cy + r * math.sin(a)
        out.append((u, v, z) if plane == "xy" else (u, z, v) if plane == "xz" else (z, u, v))
    return out

def prism(outline, depth, at, material, bevel=0.0, rot=(0, 0, 0), seg=2):
    """outline in x y, extruded along z."""
    bm = bmesh.new()
    f = bm.faces.new([bm.verts.new((x, y, 0)) for x, y in outline])
    r = bmesh.ops.extrude_face_region(bm, geom=[f])
    bmesh.ops.translate(bm, verts=[v for v in r["geom"] if isinstance(v, bmesh.types.BMVert)], vec=(0, 0, depth))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return finish(bm, "prism", material, at, rot, bevel, seg)

def sheet(w, h, fn, material, nx=8, ny=8, at=(0, 0, 0)):
    """A thin page: fn(u, v) gives its height; two sides (a second skin 0.4 mm under)."""
    bm = bmesh.new()
    def skin(off):
        g = [[bm.verts.new(((u / nx - 0.5) * w, (v / ny - 0.5) * h, fn(u / nx, v / ny) + off)) for u in range(nx + 1)] for v in range(ny + 1)]
        fs = []
        for v in range(ny):
            for u in range(nx): fs.append(bm.faces.new((g[v][u], g[v][u + 1], g[v + 1][u + 1], g[v + 1][u])))
        return g, fs
    g0, f0 = skin(0.0); g1, f1 = skin(-0.0006)
    for f in f1: f.normal_flip()
    rim0 = [g0[0][u] for u in range(nx + 1)] + [g0[v][nx] for v in range(1, ny + 1)] + [g0[ny][u] for u in range(nx - 1, -1, -1)] + [g0[v][0] for v in range(ny - 1, 0, -1)]
    rim1 = [g1[0][u] for u in range(nx + 1)] + [g1[v][nx] for v in range(1, ny + 1)] + [g1[ny][u] for u in range(nx - 1, -1, -1)] + [g1[v][0] for v in range(ny - 1, 0, -1)]
    for i in range(len(rim0)):
        j = (i + 1) % len(rim0)
        bm.faces.new((rim0[j], rim0[i], rim1[i], rim1[j]))
    return finish(bm, "sheet", material, at, smooth=60)

def flame(at, s=1.0):
    lathe([(0, 0), (0.0055 * s, 0.004 * s), (0.0078 * s, 0.011 * s), (0.006 * s, 0.02 * s), (0.0025 * s, 0.032 * s), (0, 0.042 * s)], at, "candle_flame", 10, smooth=90)

def candle(x, y, z, h, r=0.011, flame_s=1.0, wax="wax"):
    lathe([(0, 0), (r, 0), (r, h - r * 0.25), (r * 0.82, h), (r * 0.45, h - r * 0.2), (0, h - r * 0.25)], (x, y, z), wax, 16)
    cyl(0.0012, 0.012, (x, y, z + h + 0.004), "wick", 6)
    flame((x, y, z + h + 0.006), flame_s)

# ------------------------------------------------------------------ the props

def tape_recorder():
    # A desk cassette recorder, keys to the front, 0.15 x 0.26 x 0.06
    box((0.150, 0.260, 0.044), (0, 0, 0.026), "plastic_dark", 0.006)
    box((0.146, 0.256, 0.008), (0, 0, 0.006), "plastic_black", 0.002)
    for x in (-0.06, 0.06):
        for y in (-0.11, 0.11): cyl(0.007, 0.004, (x, y, 0.002), "rubber", 10)
    box((0.112, 0.078, 0.006), (0, -0.012, 0.049), "plastic_black", 0.002)       # the cassette lid
    box((0.088, 0.034, 0.004), (0, -0.016, 0.0515), "glass_dark", 0.001)
    for x in (-0.021, 0.021): cyl(0.0095, 0.003, (x, -0.016, 0.0535), "plastic_white", 14)
    box((0.07, 0.012, 0.001), (0, 0.014, 0.0525), "label")
    for i in range(9): box((0.112, 0.0032, 0.003), (0, 0.048 + i * 0.0085, 0.0488), "plastic_black", 0.0008, seg=1)   # the speaker slots
    for i in range(6):
        x = -0.05 + i * 0.02
        box((0.0175, 0.03, 0.012), (x, -0.112, 0.047), "key_red" if i == 0 else "chrome", 0.002, rot=(math.radians(8), 0, 0))
    for i in range(3): cyl(0.0035, 0.002, (-0.05 + i * 0.011, -0.078, 0.0485), "lamp_red" if i == 0 else "plastic_black", 10)
    tube([(-0.062, 0.128, 0.03), (-0.062, 0.146, 0.03), (-0.05, 0.154, 0.03), (0.05, 0.154, 0.03), (0.062, 0.146, 0.03), (0.062, 0.128, 0.03)], 0.005, "chrome", 8)
    cyl(0.006, 0.02, (0.076, 0.06, 0.03), "plastic_black", 14, rot=(0, math.pi / 2, 0))

def dictaphone():
    # A hand dictaphone on its back, 0.062 x 0.125 x 0.026
    box((0.062, 0.125, 0.022), (0, 0, 0.011), "steel_dark", 0.005)
    box((0.058, 0.121, 0.004), (0, 0, 0.0225), "plastic_black", 0.0015)
    box((0.046, 0.042, 0.003), (0, 0.024, 0.0255), "plastic_dark", 0.0012)
    box((0.034, 0.016, 0.0015), (0, 0.024, 0.0274), "glass_dark", 0.0005)
    for x in (-0.009, 0.009): cyl(0.0045, 0.0012, (x, 0.024, 0.0284), "plastic_white", 12)
    for i in range(5): box((0.04, 0.0022, 0.0016), (0, -0.018 - i * 0.0052, 0.0248), "steel_light", 0.0005, seg=1)
    for i, m in enumerate(("key_red", "steel_light", "steel_light")): box((0.004, 0.015, 0.011), (0.0325, 0.032 - i * 0.02, 0.012), m, 0.001)
    cyl(0.003, 0.0016, (-0.02, 0.054, 0.0248), "lamp_red", 10)
    for i in range(7): box((0.0016, 0.002, 0.0016), (0.004 + i * 0.0032, 0.054, 0.0248), "plastic_black")
    tube([(0.006 + 0.022 * math.cos(a) * (0.75 + 0.25 * math.sin(a)), -0.088 + 0.028 * math.sin(a), 0.003 + 0.007 * max(0, math.sin(a))) for a in [2 * math.pi * i / 24 for i in range(24)]], 0.0015, "rubber", 6, closed=True)

def page_block(cx, w, d, t, sign):
    # one side of an open book: a curved block of pages
    n = 10; bm = bmesh.new(); top = []; bot = []
    for i in range(n + 1):
        u = i / n
        x = cx + sign * w * u
        z = 0.004 + t * (1 - (1 - min(1.0, u * 3.2)) ** 2) * (1 - 0.45 * u)
        top.append((x, z)); bot.append((x, 0.004))
    vt = [[bm.verts.new((x, s * d / 2, z)) for x, z in top] for s in (-1, 1)]
    vb = [[bm.verts.new((x, s * d / 2, z)) for x, z in bot] for s in (-1, 1)]
    for i in range(n):
        bm.faces.new((vt[0][i], vt[0][i + 1], vt[1][i + 1], vt[1][i]))
        for s in (0, 1): bm.faces.new((vt[s][i], vb[s][i], vb[s][i + 1], vt[s][i + 1]))
    bm.faces.new((vt[0][n], vb[0][n], vb[1][n], vt[1][n]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    finish(bm, "pages", "paper", smooth=40)

def reservation_book():
    # open on the stand, 0.40 x 0.28
    box((0.205, 0.285, 0.004), (-0.1035, 0, 0.002), "leather_red", 0.0012)
    box((0.205, 0.285, 0.004), (0.1035, 0, 0.002), "leather_red", 0.0012)
    box((0.02, 0.285, 0.003), (0, 0, 0.0015), "leather_red")
    page_block(0.002, 0.19, 0.27, 0.017, 1); page_block(-0.002, 0.19, 0.27, 0.017, -1)
    def strip(sx, x0, x1, y, h, m):
        bm = bmesh.new(); k = 8; low = []; high = []
        for q in range(k + 1):
            x = x0 + (x1 - x0) * q / k; u = x / 0.19
            z = 0.0046 + 0.017 * (1 - (1 - min(1.0, u * 3.2)) ** 2) * (1 - 0.45 * u)
            low.append(bm.verts.new((sx * (0.002 + x), y, z))); high.append(bm.verts.new((sx * (0.002 + x), y + h, z)))
        for q in range(k): bm.faces.new((low[q], low[q + 1], high[q + 1], high[q]) if sx > 0 else (low[q], high[q], high[q + 1], low[q + 1]))
        finish(bm, "strip", m)
    for sx in (-1, 1):
        for i in range(13):
            y = 0.105 - i * 0.0175
            strip(sx, 0.03, 0.178, y, 0.0009, "ink_line")
            if (i * 7 + (sx > 0) * 3) % 5 in (0, 2, 3):
                L = 0.04 + 0.02 * ((i * 5) % 4)
                strip(sx, *((0.034, 0.034 + L) if sx > 0 else (0.174 - L, 0.174)), y + 0.003, 0.0034, "ink")
    box((0.012, 0.31, 0.0008), (0.01, -0.012, 0.0205), "ribbon")
    tube([(0.06, -0.06, 0.0235), (0.15, 0.03, 0.0185)], [0.0035, 0.0045], "pen", 10)
    tube([(0.06, -0.06, 0.0235), (0.052, -0.068, 0.0238)], [0.0035, 0.0006], "chrome", 10)

def logbook():
    # a closed hardback, 0.22 x 0.31 x 0.03
    box((0.206, 0.296, 0.022), (0.003, 0, 0.0145), "paper", 0.001)
    for z in (0.002, 0.027): box((0.222, 0.31, 0.004), (0, 0, z), "cloth_navy", 0.0012)
    box((0.007, 0.31, 0.029), (-0.109, 0, 0.0145), "cloth_maroon", 0.003)
    for s in (-1, 1): prism([(0, 0), (-0.04, 0), (0, 0.04)], 0.0006, (0.111, s * 0.155, 0.029), "cloth_maroon", rot=(0, 0, 0 if s < 0 else math.pi / 2 - math.pi)) if s < 0 else prism([(0, 0), (0, -0.04), (-0.04, 0)], 0.0006, (0.111, 0.155, 0.029), "cloth_maroon")
    box((0.12, 0.055, 0.0008), (0.005, 0.06, 0.0294), "label", 0.0003, seg=1)
    for i, w in enumerate((0.09, 0.06)): box((w, 0.006, 0.0006), (0.005, 0.07 - i * 0.02, 0.0301), "ink")

def in_tray():
    # two-tier letter tray, A4, 0.26 x 0.34 x 0.16
    for k in range(2):
        z = 0.012 + k * 0.082
        box((0.252, 0.33, 0.003), (0, 0, z), "plastic_smoke", 0.001)
        for s in (-1, 1): box((0.004, 0.33, 0.045), (s * 0.126, 0, z + 0.021), "plastic_smoke", 0.0015)
        box((0.252, 0.004, 0.045), (0, 0.165, z + 0.021), "plastic_smoke", 0.0015)
        for s in (-1, 1): box((0.07, 0.004, 0.02), (s * 0.09, -0.164, z + 0.009), "plastic_smoke", 0.0015)
    for x in (-0.122, 0.122):
        for y in (-0.15, 0.15): cyl(0.004, 0.084, (x, y, 0.053), "chrome", 8)
    for i in range(5): box((0.21, 0.297, 0.0012), (0.004 * ((i * 3) % 3 - 1), 0.004 * ((i * 2) % 3 - 1), 0.0150 + i * 0.0014), "paper", rot=(0, 0, math.radians((i * 37) % 5 - 2)))
    for i in range(2): box((0.21, 0.297, 0.0012), (0.003 * i, 0.003, 0.0970 + i * 0.0014), "paper", rot=(0, 0, math.radians(i * 3 - 1)))

def comment_box():
    # a wooden box with a slot and a brass plate, 0.22 x 0.16 x 0.24
    box((0.22, 0.16, 0.20), (0, 0, 0.10), "wood", 0.004)
    box((0.236, 0.176, 0.016), (0, 0, 0.208), "wood_dark", 0.004)
    prism([(-0.118, 0), (0.118, 0), (0.118, 0.02), (-0.118, 0.02)], 0.001, (0, -0.01, 0.2165), "wood_dark")
    box((0.12, 0.008, 0.003), (0, 0, 0.2165), "slot", 0.0004, seg=1)
    box((0.13, 0.004, 0.055), (0, -0.081, 0.12), "brass", 0.0015)
    for x in (-0.056, 0.056): cyl(0.003, 0.004, (x, -0.0835, 0.12), "brass", 8, rot=(math.pi / 2, 0, 0))
    cyl(0.012, 0.004, (0, -0.0815, 0.05), "brass", 16, rot=(math.pi / 2, 0, 0)); box((0.003, 0.003, 0.01), (0, -0.0835, 0.048), "slot")
    sheet(0.08, 0.05, lambda u, v: 0.0, "paper", 2, 2, (0, 0, 0.0)).matrix_world = Matrix.Translation((0.005, 0.001, 0.232)) @ Matrix.Rotation(math.radians(86), 4, 'X') @ Matrix.Rotation(math.radians(6), 4, 'Z')

def key_blade(x0, length, w, t, material, z, teeth=True):
    pts = [(0, -w / 2), (length - w * 0.5, -w / 2), (length, 0)]
    if teeth:
        top = []
        for i in range(7):
            u = length - w * 0.5 - i * (length * 0.11)
            top += [(u, w / 2 - (0.0 if i % 2 else w * 0.32)), (u - length * 0.055, w / 2 - (w * 0.32 if i % 2 else 0.0))]
        pts += top
    pts += [(0, w / 2)]
    prism([(x0 + x, y) for x, y in pts], t, (0, 0, z), material, 0.0)

def ring(cx, cy, r, t, material, z, n=20, tilt=0.0):
    tube([(cx + r * math.cos(2 * math.pi * i / n), cy + r * math.sin(2 * math.pi * i / n), z + tilt * math.sin(2 * math.pi * i / n)) for i in range(n)], t, material, 8, closed=True)

def car_key():
    outline = [(-0.052 + 0.0 + x, y) for x, y in [(0, -0.008), (0.006, -0.0135), (0.03, -0.0135), (0.044, -0.008), (0.044, 0.008), (0.03, 0.0135), (0.006, 0.0135), (0, 0.008)]]
    prism(outline, 0.0095, (0, 0, 0.0005), "plastic_black", 0.0018)
    key_blade(-0.009, 0.043, 0.009, 0.0024, "steel_light", 0.004)
    cyl(0.0035, 0.0012, (-0.026, 0, 0.0104), "key_red", 12); cyl(0.0035, 0.0012, (-0.037, 0, 0.0104), "plastic_dark", 12)
    ring(-0.062, 0, 0.0115, 0.0011, "chrome", 0.0045, tilt=0.002)
    prism([(-0.112, -0.009), (-0.08, -0.009), (-0.074, 0), (-0.08, 0.009), (-0.112, 0.009)], 0.003, (0, 0, 0.0005), "leather_red", 0.001)

def office_key():
    lathe([(0, 0), (0.0, 0)], (0, 0, 0), "brass", 6) if False else None
    tube([(-0.016 + 0.0135 * math.cos(2 * math.pi * i / 22), 0.0135 * math.sin(2 * math.pi * i / 22) * 1.15, 0.003) for i in range(22)], 0.0024, "brass", 8, closed=True)
    key_blade(-0.004, 0.044, 0.0085, 0.0026, "brass", 0.0016)
    ring(-0.036, 0.003, 0.0125, 0.0012, "steel_light", 0.0035, tilt=0.002)
    prism([(-0.098, -0.012), (-0.054, -0.012), (-0.047, 0), (-0.054, 0.012), (-0.098, 0.012)], 0.0016, (0, 0.002, 0.0004), "label", 0.0004)
    for i, w in enumerate((0.03, 0.022)): box((w, 0.0022, 0.0004), (-0.076, 0.006 - i * 0.007, 0.0022), "ink")

def fuse():
    # a big cartridge fuse on its side, 0.2 m long
    cyl(0.026, 0.12, (0, 0, 0.032), "ceramic", 24, rot=(0, math.pi / 2, 0))
    for s in (-1, 1):
        cyl(0.0305, 0.034, (s * 0.068, 0, 0.032), "brass", 24, bevel=0.002, rot=(0, math.pi / 2, 0))
        box((0.034, 0.005, 0.032), (s * 0.1, 0, 0.032), "brass", 0.0012)
        cyl(0.006, 0.007, (s * 0.105, 0, 0.032), "slot", 12, rot=(math.pi / 2, 0, 0))
    cyl(0.0268, 0.05, (0, 0, 0.032), "label_red", 24, rot=(0, math.pi / 2, 0))
    cyl(0.0271, 0.012, (0, 0, 0.032), "label", 24, rot=(0, math.pi / 2, 0))

def sunglasses():
    for s in (-1, 1):
        rim = [(s * 0.034 + 0.026 * math.cos(2 * math.pi * i / 20) * (1.0 if math.sin(2 * math.pi * i / 20) < 0 else 1.05), -0.062, 0.026 + 0.0215 * math.sin(2 * math.pi * i / 20)) for i in range(20)]
        tube(rim, 0.0022, "plastic_black", 8, closed=True)
        bm = bmesh.new(); bm.faces.new([bm.verts.new((p[0], -0.0615 , p[2])) for p in rim]); bm.faces.new([bm.verts.new((p[0], -0.0605, p[2])) for p in rim[::-1]])
        finish(bm, "lens", "lens")
        tube([(s * 0.0605, -0.061, 0.035), (s * 0.066, -0.055, 0.036), (s * 0.068, 0.0, 0.0345), (s * 0.066, 0.04, 0.031), (s * 0.062, 0.068, 0.013), (s * 0.0605, 0.074, 0.005)], [0.0028, 0.0024, 0.002, 0.0024, 0.003, 0.002], "plastic_black", 8)
        cyl(0.0012, 0.004, (s * 0.0625, -0.059, 0.0365), "brass", 8)
    tube([(-0.0095, -0.062, 0.031), (0, -0.0645, 0.0335), (0.0095, -0.062, 0.031)], 0.0024, "plastic_black", 8)

def pill_capsule():
    # 0.2 m long as the pickup of today (Act1Art.Pills: 0.1 x 0.2 m), on its side: shell_a (the drug's colour) and shell_b (white)
    r = 0.045; L = 0.2; n = 8
    half = [(0, -L / 2)] + [(r * math.sin(math.pi / 2 * i / n), -L / 2 + r - r * math.cos(math.pi / 2 * i / n)) for i in range(1, n + 1)] + [(r, 0.012), (0, 0.012)]
    lathe(half, (0, 0, r), "shell_a", 24, rot=(0, math.pi / 2, 0))
    r2 = r * 0.955
    other = [(0, 0.0)] + [(r2, 0.0)] + [(r2, L / 2 - r2)] + [(r2 * math.cos(math.pi / 2 * i / n), L / 2 - r2 + r2 * math.sin(math.pi / 2 * i / n)) for i in range(1, n)] + [(0, L / 2)]
    lathe(other, (0, 0, r), "shell_b", 24, rot=(0, math.pi / 2, 0))
    cyl(r * 1.006, 0.006, (0.004 , 0, r), "band", 24, rot=(0, math.pi / 2, 0))

def candelabrum():
    # five candles, 0.62 m high, silver
    lathe([(0, 0), (0.085, 0), (0.088, 0.006), (0.07, 0.016), (0.035, 0.026), (0.018, 0.045), (0.014, 0.075), (0.024, 0.092), (0.013, 0.11), (0.011, 0.2), (0.022, 0.215), (0.013, 0.232), (0.012, 0.285), (0.02, 0.295), (0.01, 0.31), (0, 0.312)], (0, 0, 0), "silver", 28)
    spots = [(0.0, 0.40)]
    tube([(0, 0, 0.30), (0, 0, 0.37)], 0.009, "silver", 10)
    for s in (-1, 1):
        for R, top in ((0.13, 0.36), (0.22, 0.33)):
            pts = [(s * 0.01, 0, 0.28)] + [(s * R * u, 0, 0.28 - 0.055 * math.sin(math.pi * u * 0.85) + (top - 0.28) * max(0, (u - 0.75)) * 4) for u in (0.2, 0.4, 0.6, 0.75, 0.87, 1.0)]
            tube(pts, 0.0065, "silver", 8)
            spots.append((s * R, top))
    for x, z in spots:
        lathe([(0, 0), (0.008, 0), (0.03, 0.006), (0.033, 0.011), (0.016, 0.012), (0.014, 0.03), (0.016, 0.034), (0, 0.034)], (x, 0, z - 0.012), "silver", 20)
        candle(x, 0, z + 0.018, 0.16, 0.0105)

def candle_stand():
    # a votive stand of the chapel: iron, two tiers of candles, 1.05 m
    for s in (-1, 1):
        tube([(s * 0.36, -0.14, 0), (s * 0.34, -0.10, 0.5), (s * 0.34, -0.08, 0.9)], 0.011, "iron", 8)
        tube([(s * 0.36, 0.14, 0), (s * 0.34, 0.10, 0.5), (s * 0.34, 0.08, 1.02)], 0.011, "iron", 8)
        tube([(s * 0.355, -0.12, 0.2), (s * 0.355, 0.12, 0.2)], 0.008, "iron", 8)
    tube([(-0.355, 0.0, 0.2), (0.355, 0.0, 0.2)], 0.008, "iron", 8)
    box((0.76, 0.13, 0.016), (0, -0.075, 0.9), "iron", 0.004)
    box((0.76, 0.13, 0.016), (0, 0.075, 1.02), "iron", 0.004)
    box((0.76, 0.012, 0.028), (0, -0.139, 0.906), "iron", 0.003); box((0.76, 0.012, 0.028), (0, 0.012, 1.026), "iron", 0.003)
    hs = (0.10, 0.16, 0.07, 0.13)
    for i, x in enumerate((-0.27, -0.09, 0.09, 0.27)):
        lathe([(0, 0), (0.032, 0), (0.037, 0.008), (0.034, 0.008), (0.03, 0.003), (0, 0.003)], (x, -0.075, 0.908), "brass", 18); candle(x, -0.075, 0.911, hs[i], 0.024, 1.3)
    for i, x in enumerate((-0.18, 0.0, 0.18)):
        lathe([(0, 0), (0.032, 0), (0.037, 0.008), (0.034, 0.008), (0.03, 0.003), (0, 0.003)], (x, 0.075, 1.028), "brass", 18); candle(x, 0.075, 1.031, (0.19, 0.12, 0.17)[i], 0.024, 1.3)

def birthday_cake():
    lathe([(0, 0), (0.06, 0), (0.05, 0.012), (0.17, 0.016), (0.175, 0.022), (0, 0.022)], (0, 0, 0), "ceramic", 36)
    lathe([(0, 0), (0.135, 0), (0.138, 0.004), (0.138, 0.08), (0.132, 0.089), (0.12, 0.092), (0, 0.092)], (0, 0, 0.022), "icing", 40)
    for z, r, k, m, s in ((0.026, 0.138, 30, "icing_pink", 0.011), (0.108, 0.125, 22, "icing_pink", 0.0125)):
        for i in range(k):
            a = 2 * math.pi * i / k
            lathe([(0, 0), (s, 0), (s * 0.95, s * 0.5), (s * 0.45, s * 1.0), (0, s * 1.35)], (r * math.cos(a), r * math.sin(a), z), m, 8, smooth=80)
    for i, (x, y) in enumerate(((-0.045, 0.0), (0.02, 0.042), (0.03, -0.038))): candle(x, y, 0.114, 0.065, 0.0042, 0.75, ("candle_blue", "candle_yellow", "candle_red")[i])
    for i in range(3): box((0.05 - i * 0.008, 0.006, 0.002), (-0.005, -0.075 - 0.0 - i * 0.012 + 0.012, 0.1152), "icing_red", 0.0008, seg=1)

def broadcast_radio():
    # a mains table radio, 0.36 x 0.12 x 0.2, aerial
    box((0.36, 0.115, 0.19), (0, 0, 0.103), "wood_dark", 0.01)
    box((0.344, 0.006, 0.174), (0, -0.0585, 0.103), "plastic_black", 0.003)
    box((0.17, 0.004, 0.14), (-0.078, -0.0625, 0.103), "cloth_grille", 0.004)
    for i in range(8): box((0.168, 0.003, 0.004), (-0.078, -0.0655, 0.047 + i * 0.016), "chrome", 0.0008, seg=1)
    box((0.145, 0.004, 0.045), (0.085, -0.0625, 0.15), "dial_glow", 0.0015)
    box((0.002, 0.003, 0.04), (0.06, -0.0655, 0.15), "key_red")
    for i in range(9): box((0.0012, 0.0012, 0.008 + 0.005 * (i % 2 == 0)), (0.025 + i * 0.0152, -0.065, 0.142), "ink")
    for x, r in ((0.045, 0.021), (0.125, 0.021)): cyl(r, 0.018, (x, -0.0705, 0.085), "chrome", 24, r2=r * 0.92, bevel=0.0015, rot=(math.pi / 2, 0, 0)); box((0.002, 0.002, 0.014), (x, -0.0805, 0.09), "ink")
    for i in range(4): box((0.018, 0.01, 0.009), (0.043 + i * 0.027, -0.064, 0.046), "plastic_white", 0.0015)
    for x in (-0.15, 0.15): cyl(0.012, 0.008, (x, 0, 0.004), "rubber", 12)
    tube([(0.15, 0.045, 0.197), (0.155, 0.05, 0.22), (0.27, 0.06, 0.5)], [0.004, 0.003, 0.0016], "chrome", 8); ball(0.004, (0.27, 0.06, 0.5), "chrome", 8, 6)
    tube([(-0.1, 0.03, 0.198), (-0.09, 0.03, 0.228), (0.09, 0.03, 0.228), (0.1, 0.03, 0.198)], 0.006, "plastic_black", 8)

def walk_in_freezer():
    # fills 2.2 (x) x 1.6 (y) x 2.4 (z): two flush doors on the front
    W, D, H = 2.2, 1.6, 2.4
    box((W, D - 0.06, H - 0.1), (0, 0.03, (H - 0.1) / 2 + 0.1), "steel", 0.012)
    box((W - 0.06, D - 0.12, 0.1), (0, 0.04, 0.05), "steel_dark")
    box((W + 0.0, 0.05, 0.14), (0, -D / 2 + 0.055, H - 0.08), "steel_light", 0.008)
    for s in (-1, 1):
        box((1.0, 0.07, 2.0), (s * 0.53, -D / 2 + 0.035 + 0.0, 1.14), "steel", 0.014, seg=3)
        box((0.86, 0.012, 1.84), (s * 0.53, -D / 2 - 0.004 + 0.002, 1.14), "steel_light", 0.006)
        box((1.03, 0.02, 2.03), (s * 0.53, -D / 2 + 0.075, 1.14), "rubber", 0.004)
        hx = s * 0.10
        box((0.12, 0.03, 0.2), (hx, -D / 2 - 0.018, 1.12), "chrome", 0.008)
        cyl(0.022, 0.06, (hx, -D / 2 - 0.05, 1.12), "chrome", 18, bevel=0.003, rot=(math.pi / 2, 0, 0))
        box((0.36, 0.034, 0.05), (hx + s * 0.13, -D / 2 - 0.075, 1.12), "chrome", 0.01, rot=(0, math.radians(s * 5), 0))
        ball(0.034, (hx + s * 0.31, -D / 2 - 0.075, 1.12 - 0.022), "chrome", 14, 8)
        for z in (0.45, 1.83):
            box((0.1, 0.03, 0.17), (s * 1.0, -D / 2 - 0.012, z), "chrome", 0.006); cyl(0.018, 0.18, (s * 1.045, -D / 2 - 0.02, z), "chrome", 14, bevel=0.002)
    box((0.3, 0.02, 0.1), (0, -D / 2 + 0.028, H - 0.08), "plastic_black", 0.004); box((0.11, 0.006, 0.045), (-0.06, -D / 2 + 0.016, H - 0.08), "led_blue")
    for i in range(2): cyl(0.01, 0.008, (0.06 + i * 0.05, -D / 2 + 0.016, H - 0.08), "lamp_red" if i else "lamp_green", 12, rot=(math.pi / 2, 0, 0))
    box((0.7, 0.5, 0.0), (0, 0, H), "steel_dark") if False else None
    for i in range(10): box((0.05, 0.006, 0.07), (-0.8 + i * 0.178, -D / 2 + 0.1 - 0.03, 0.05), "slot")

def range_hood():
    # a canopy for a wall or island, 1.6 x 0.9 x 0.65, its top at z 0 (ceiling mount), open below with filters
    W, D, H = 1.6, 0.9, 0.62
    bm = bmesh.new()
    prof = [(-W / 2, -D / 2, -H), (W / 2, -D / 2, -H), (W / 2, D / 2, -H), (-W / 2, D / 2, -H)]
    lip = [(x, y, -H + 0.12) for x, y, _ in prof]
    top = [(-W / 2 + 0.22, -D / 2 + 0.34, 0), (W / 2 - 0.22, -D / 2 + 0.34, 0), (W / 2 - 0.22, D / 2, 0), (-W / 2 + 0.22, D / 2, 0)]
    r = [[bm.verts.new(p) for p in ring_] for ring_ in (prof, lip, top)]
    for a, b in zip(r, r[1:]):
        for i in range(4): bm.faces.new((a[i], a[(i + 1) % 4], b[(i + 1) % 4], b[i]))
    bm.faces.new(r[2])
    inner = [bm.verts.new((x * 0.97, y * 0.95, -H)) for x, y, _ in prof]; deep = [bm.verts.new((x * 0.95, y * 0.93, -H + 0.16)) for x, y, _ in prof]
    for i in range(4):
        bm.faces.new((r[0][(i + 1) % 4], r[0][i], inner[i], inner[(i + 1) % 4])); bm.faces.new((inner[(i + 1) % 4], inner[i], deep[i], deep[(i + 1) % 4]))
    bm.faces.new(deep[::-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    finish(bm, "hood", "steel", bevel=0.006)
    for i in range(3): 
        box((0.46, 0.62, 0.03), ((i - 1) * 0.5, 0.02, -H + 0.13), "steel_dark", 0.004, rot=(math.radians(-8), 0, 0))
        for k in range(7): box((0.42, 0.02, 0.008), ((i - 1) * 0.5, -0.24 + k * 0.08, -H + 0.112 + 0.011 * (k - 3) * -1 * 0.0), "steel_light", 0.002, seg=1)
    tube([(-W / 2 + 0.04, -D / 2 - 0.01, -H + 0.02), (W / 2 - 0.04, -D / 2 - 0.01, -H + 0.02)], 0.012, "chrome", 10)

def heat_lamp():
    # a pendant of the pass: its top at z 0, the drop 0.6 m
    lathe([(0, -0.02), (0.045, -0.02), (0.045, 0), (0, 0)], (0, 0, 0), "chrome", 20)
    tube([(0, 0, -0.02), (0, 0, -0.36)], 0.009, "plastic_black", 10)
    lathe([(0.0, -0.452), (0.046, -0.452), (0.106, -0.568), (0.117, -0.6), (0.121, -0.6), (0.11, -0.565), (0.05, -0.445), (0.046, -0.4), (0.038, -0.36), (0.02, -0.34), (0, -0.34)], (0, 0, 0), "chrome", 28)
    ball(0.04, (0, 0, -0.50), "bulb", 16, 10, (1, 1, 1.2))

def pot_set():
    # a wall rail with pans and pots on hooks, 1.2 m wide: its back at y 0
    tube([(-0.6, -0.07, 0.62), (0.6, -0.07, 0.62)], 0.011, "chrome", 12)
    for x in (-0.52, 0.52): tube([(x, 0, 0.66), (x, -0.07, 0.66), (x, -0.07, 0.62)], 0.009, "chrome", 8); cyl(0.03, 0.008, (x, -0.004, 0.66), "chrome", 16, rot=(math.pi / 2, 0, 0))
    def hook(x): tube([(x, -0.07, 0.634), (x, -0.083, 0.625), (x, -0.083, 0.575), (x, -0.075, 0.56), (x, -0.066, 0.567)], 0.0035, "chrome", 6)
    for x, r, dz, m in ((-0.42, 0.14, 0.33, "iron"), (-0.1, 0.11, 0.3, "steel"), (0.17, 0.09, 0.27, "steel")):
        hook(x)
        tube([(x, -0.074, 0.565), (x, -0.07, 0.40 + (0.14 - r)), (x, -0.06, dz + r * 0.9 - 0.02)], [0.011, 0.009, 0.012], "plastic_black" if m == "iron" else "steel_light", 8)
        lathe([(0, 0), (r * 0.8, 0), (r, 0.045), (r + 0.004, 0.045), (r * 0.82, -0.004), (0, -0.004)], (x, -0.055, dz - 0.09 + 0.0), m, 28, rot=(math.pi / 2, 0, 0))
    for x, r, h in ((0.44, 0.11, 0.16),):
        hook(x)
        lathe([(0, -0.003), (r, -0.003), (r + 0.003, 0.004), (r + 0.003, h), (r + 0.007, h + 0.004), (r, h), (r - 0.002, 0.004), (0, 0.004)], (x, -0.18, 0.36), "steel", 28, rot=(0, 0, 0))
        tube([(x - 0.02, -0.07, 0.5), (x, -0.075, 0.565), (x + 0.02, -0.07, 0.5)], 0.005, "steel_light", 6)
        for s in (-1, 1): tube([(x + s * (r + 0.002), -0.2, 0.47), (x + s * (r + 0.035), -0.2, 0.475), (x + s * (r + 0.035), -0.16, 0.475), (x + s * (r + 0.002), -0.16, 0.47)], 0.005, "steel_light", 8)
    hook(-0.26); tube([(-0.26, -0.073, 0.565), (-0.26, -0.073, 0.30)], 0.006, "steel_light", 8); lathe([(0, 0), (0.03, 0.006), (0.042, 0.026), (0.039, 0.026), (0.028, 0.008), (0, 0.003)], (-0.26, -0.088, 0.27), "steel", 18, rot=(math.radians(-70), 0, 0))

def hand_truck():
    # a two-wheel steel trolley, 0.52 x 0.48 x 1.22; the toe plate to the front
    for s in (-1, 1):
        tube([(s * 0.19, 0.10, 0.12), (s * 0.19, 0.10, 0.95), (s * 0.19, 0.13, 1.08), (s * 0.19, 0.20, 1.17), (s * 0.185, 0.235, 1.2)], 0.0155, "paint_red", 12)
        tube([(s * 0.185, 0.225, 1.192), (s * 0.18, 0.30, 1.225)], 0.019, "rubber", 12)
        tube([(s * 0.19, 0.10, 0.5), (s * 0.19, 0.24, 0.16)], 0.011, "paint_red", 10)
        cyl(0.125, 0.06, (s * 0.265, 0.24, 0.125), "rubber", 28, bevel=0.016, rot=(0, math.pi / 2, 0), seg=3)
        cyl(0.07, 0.064, (s * 0.265, 0.24, 0.125), "steel_light", 24, bevel=0.004, rot=(0, math.pi / 2, 0))
        cyl(0.02, 0.085, (s * 0.265, 0.24, 0.125), "chrome", 14, bevel=0.002, rot=(0, math.pi / 2, 0))
        box((0.03, 0.10, 0.14), (s * 0.19, 0.06, 0.09), "paint_red", 0.004)
    tube([(-0.26, 0.24, 0.125), (0.26, 0.24, 0.125)], 0.011, "steel_dark", 10)
    for z in (0.32, 0.6, 0.9): tube([(-0.19, 0.10, z), (-0.1, 0.112, z), (0.1, 0.112, z), (0.19, 0.10, z)], 0.0115, "paint_red", 10)
    box((0.46, 0.26, 0.009), (0, -0.065, 0.016), "steel_dark", 0.003); box((0.46, 0.009, 0.1), (0, 0.062, 0.06), "steel_dark", 0.003)
    box((0.05, 0.012, 0.5), (0, 0.118, 0.6), "paint_red", 0.003)
    box((0.09, 0.004, 0.06), (0, 0.094, 0.92), "label", 0.001)

def chandelier():
    # a round one of the dining hall: three rings of frosted glass and brass, 1.6 m wide, its top at z 0, the drop 1.4
    lathe([(0, -0.06), (0.1, -0.06), (0.11, -0.02), (0.09, 0), (0, 0)], (0, 0, 0), "brass", 28)
    tube([(0, 0, -0.05), (0, 0, -1.0)], 0.014, "brass", 10)
    for R, z, h in ((0.8, -1.05, 0.12), (0.54, -1.2, 0.12), (0.28, -1.33, 0.12)):
        lathe([(R, z - h / 2), (R, z + h / 2), (R - 0.02, z + h / 2), (R - 0.02, z - h / 2), (R, z - h / 2)], (0, 0, 0), "lamp_glass", 48)
        for e in (-1, 1): lathe([(R + 0.008, z + e * h / 2 - 0.009), (R + 0.008, z + e * h / 2 + 0.009), (R - 0.028, z + e * h / 2 + 0.009), (R - 0.028, z + e * h / 2 - 0.009), (R + 0.008, z + e * h / 2 - 0.009)], (0, 0, 0), "brass", 48)
        for i in range(4):
            a = math.pi / 4 + i * math.pi / 2
            tube([(math.cos(a) * R * 0.985, math.sin(a) * R * 0.985, z + h / 2), (0.0, 0.0, -0.55 if R > 0.7 else z + h / 2 + 0.25)], 0.0045, "brass", 6)
    ball(0.05, (0, 0, -1.42), "brass", 16, 10)
    tube([(0, 0, -0.95), (0, 0, -1.42)], 0.011, "brass", 10)

def chapel_pew():
    # 1.6 m, oak
    for s in (-1, 1):
        prism([(-0.26, 0), (0.24, 0), (0.24, 0.1), (0.3, 0.86), (0.25, 0.92), (0.2, 0.86), (0.13, 0.55), (-0.14, 0.52), (-0.24, 0.48), (-0.22, 0.42), (-0.2, 0.2)], 0.05, (s * 0.8 - 0.025, 0, 0), "wood_dark", 0.006, rot=(0, 0, 0)).matrix_world = Matrix.Translation((s * 0.8 + 0.025, 0, 0)) @ Matrix(((0, 0, -1, 0), (1, 0, 0, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
    box((1.56, 0.4, 0.04), (0, -0.03, 0.43), "wood", 0.008, rot=(math.radians(-3), 0, 0))
    box((1.56, 0.028, 0.42), (0, 0.215, 0.66), "wood", 0.005, rot=(math.radians(-9), 0, 0))
    box((1.58, 0.06, 0.04), (0, 0.258, 0.885), "wood_dark", 0.012)
    box((1.56, 0.03, 0.09), (0, -0.19, 0.38), "wood_dark", 0.005); box((1.56, 0.03, 0.2), (0, 0.17, 0.3), "wood_dark", 0.004)
    box((1.5, 0.12, 0.02), (0, 0.31, 0.62), "wood_dark", 0.004)

def paper_flat():
    sheet(0.21, 0.297, lambda u, v: 0.0012 + 0.010 * max(0, (u + v - 1.45)) ** 1.4 + 0.004 * max(0, 0.22 - v) + 0.0012 * math.sin(u * 5), "paper", 8, 10)

def paper_pinned():
    # hangs on a wall: stands up in z, its back at y 0, a red pin at the top; the lower corners lift
    ob = sheet(0.21, 0.297, lambda u, v: 0.0015 + 0.016 * max(0, 0.45 - v) ** 1.5 * (0.6 + abs(u - 0.5)), "paper", 8, 10)
    ob.matrix_world = Matrix.Translation((0, 0, 0.1485)) @ Matrix.Rotation(math.pi / 2, 4, 'X')
    cyl(0.0055, 0.007, (0, -0.0055, 0.284), "key_red", 14, r2=0.0045, bevel=0.001, rot=(math.pi / 2, 0, 0))

def laminated_card():
    prism([(-0.09, -0.13), (0.09, -0.13), (0.095, -0.125), (0.095, 0.125), (0.09, 0.13), (-0.09, 0.13), (-0.095, 0.125), (-0.095, -0.125)], 0.0016, (0, 0, 0.0002), "laminate")
    box((0.174, 0.245, 0.0004), (0, 0, 0.0020), "paper")
    tube([(0.0, 0.118, 0.003), (0.004, 0.14, 0.004), (-0.004, 0.16, 0.003), (0.006, 0.175, 0.002)], 0.0014, "steel_light", 6)

THINGS = dict(tape_recorder="floor", dictaphone="floor", reservation_book="floor", logbook="floor", in_tray="floor", comment_box="floor", car_key="floor", office_key="floor",
    fuse="floor", sunglasses="floor", pill_capsule="floor", candelabrum="floor", candle_stand="floor", birthday_cake="floor", broadcast_radio="floor", walk_in_freezer="floor",
    range_hood="ceiling", heat_lamp="ceiling", pot_set="wall", hand_truck="floor", chandelier="ceiling", chapel_pew="floor", paper_flat="floor", paper_pinned="wall", laminated_card="floor")

def uv_box(me, M):
    uv = me.uv_layers.new(name="UVMap") if not me.uv_layers else me.uv_layers[0]
    for p in me.polygons:
        n = p.normal; ax = max(range(3), key=lambda i: abs(n[i]))
        for li in p.loop_indices:
            c = me.vertices[me.loops[li].vertex_index].co
            uv.data[li].uv = (c.y, c.z) if ax == 0 else (c.x, c.z) if ax == 1 else (c.x, c.y)

report = []
for thing, mount in THINGS.items():
    if ONLY and thing not in ONLY: continue
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    PARTS.clear(); MATS.clear()
    for m in list(bpy.data.materials): bpy.data.materials.remove(m)
    globals()[thing]()
    bpy.ops.object.select_all(action="DESELECT")
    for o in PARTS: o.select_set(True)
    bpy.context.view_layer.objects.active = PARTS[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if len(PARTS) > 1: bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active; me = ob.data; ob.name = "SM_Shared_" + thing; me.name = ob.name
    lo = Vector((min(v.co[i] for v in me.vertices) for i in range(3))); hi = Vector((max(v.co[i] for v in me.vertices) for i in range(3)))
    # the pivot
    off = Vector((-(lo.x + hi.x) / 2, -(lo.y + hi.y) / 2, -lo.z))
    if mount == "wall": off.y = -hi.y
    if mount == "ceiling": off.z = -hi.z
    for v in me.vertices: v.co += off
    uv_box(me, ob.matrix_world)
    me.calc_loop_triangles(); tris = len(me.loop_triangles)
    out = os.path.join(ASSETS, thing); os.makedirs(out, exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(out, "SM_Shared_" + thing + ".fbx"), use_selection=True, object_types={"MESH"}, use_mesh_modifiers=True,
        mesh_smooth_type="OFF", use_tspace=False, path_mode="STRIP", embed_textures=False, apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE",
        axis_forward="-Z", axis_up="Y", bake_space_transform=True, bake_anim=False, add_leaf_bones=False)
    s = hi - lo
    log(f"{thing}: {tris} tris, {s.x:.3f} x {s.y:.3f} x {s.z:.3f} m, {mount}, materials {', '.join(sorted(m.name for m in me.materials))}")
log("done")
