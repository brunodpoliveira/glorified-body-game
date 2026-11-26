"""The bonsai of handprints of G3 (round 399; concepts G03_donor_wall_v3_1 and _close_1): a twisting tree in relief and several hundred
real-size pink palms as its leaves. The palm is our own hand (T55 H2b, the lab worker's bare glove shape), cut to about 110 triangles.
Writes a binary mesh in Unity axes (x right along the wall, y up, z into the wall), 4 parts: bark, palms A, B, C.
Run: run_blender.sh -b -P tools/fx/bonsai_blender.py -- <hand.glb> <out.bytes> [preview.png]"""
import bpy, sys, math, random, struct
import numpy as np
from mathutils import Vector, Matrix, noise
argv = sys.argv[sys.argv.index('--') + 1:]
HAND, OUT = argv[0], argv[1]
random.seed(399)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=HAND)
obs = [o for o in bpy.data.objects if o.type == 'MESH']
for o in bpy.data.objects: o.select_set(o in obs)
bpy.context.view_layer.objects.active = obs[0]
if len(obs) > 1: bpy.ops.object.join()
hand = bpy.context.view_layer.objects.active
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
me = hand.data
co = np.array([v.co[:] for v in me.vertices])
ext = co.max(0) - co.min(0)
print('HAND raw', ext, len(me.polygons))
# the long axis is the fingers (up), the thin axis is the palm's normal
order = np.argsort(ext); thin, mid, long_ = order[0], order[1], order[2]
M = np.zeros((3, 3)); M[0, mid] = 1; M[1, thin] = 1; M[2, long_] = 1
co = (co - (co.max(0) + co.min(0)) / 2) @ M.T
# the fingertips end is the one with the wider spread of x per slice variance (several islands): the wrist end is one tube
z0, z1 = co[:, 2].min(), co[:, 2].max(); L = z1 - z0
def spread(a, b):
    s = co[(co[:, 2] > a) & (co[:, 2] < b)]; return s[:, 0].max() - s[:, 0].min() if len(s) else 0
up_is_fingers = len(co[co[:, 2] > z1 - 0.12 * L]) > 0 and spread(z1 - 0.06 * L, z1) < spread(z0, z0 + 0.06 * L)
if not up_is_fingers: co[:, 2] *= -1; co[:, 0] *= -1
co[:, 2] -= co[:, 2].min()
co *= 0.19 / L
for v, c in zip(me.vertices, co): v.co = c
me.update()
bpy.context.view_layer.objects.active = hand
# weld, cut the cuff (the lowest 12 %), decimate
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.remove_doubles(threshold=0.0004)
bpy.ops.mesh.bisect(plane_co=(0, 0, 0.026), plane_no=(0, 0, 1), clear_inner=True, use_fill=True)
bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.normals_make_consistent(inside=False); bpy.ops.object.mode_set(mode='OBJECT')
tris = sum(len(p.vertices) - 2 for p in me.polygons)
mod = hand.modifiers.new('d', 'DECIMATE'); mod.ratio = 118.0 / tris; mod.use_collapse_triangulate = True
bpy.ops.object.modifier_apply(modifier='d')
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.normals_make_consistent(inside=False); bpy.ops.object.mode_set(mode='OBJECT')
for p in me.polygons: p.use_smooth = True
me.update()
hv = np.array([v.co[:] for v in me.vertices]); hn = np.array([v.normal[:] for v in me.vertices])
ht = []
me.calc_loop_triangles()
for t in me.loop_triangles: ht.append(tuple(t.vertices))
ht = np.array(ht)
hv[:, 2] -= 0.026
hc = hv.mean(0); hv -= np.array([hc[0], hc[1], 0.0])
print('HAND game', len(hv), len(ht), hv.min(0), hv.max(0))

parts = [dict(v=[], n=[], uv=[], t=[]) for _ in range(4)]
def add(p, v, n, uv, t):
    b = len(p['v']); p['v'] += list(v); p['n'] += list(n); p['uv'] += list(uv); p['t'] += [tuple(int(x) + b for x in tri) for tri in t]

# ── the tree ──
def spline(pts, per=7):
    pts = [np.array(p, float) for p in pts]; out = []
    P = [2 * pts[0] - pts[1]] + pts + [2 * pts[-1] - pts[-2]]
    for i in range(1, len(P) - 2):
        for k in range(per):
            t = k / per; a, b, c, d = P[i - 1], P[i], P[i + 1], P[i + 2]
            out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    out.append(pts[-1]); return out
def tube(pts, r0, r1, seg=12, depth=0.1, power=1.0, wob=0.16, seedv=0.0):
    c = spline([(x, d, z) for x, z, d in pts]); n = len(c); vs, ns, uv, ts = [], [], [], []; run = 0.0
    up = Vector((0, -1, 0))
    for i, p in enumerate(c):
        a = Vector(c[max(0, i - 1)]); b = Vector(c[min(n - 1, i + 1)]); tan = (b - a).normalized()
        side = tan.cross(up).normalized(); nor = side.cross(tan).normalized()
        u = i / (n - 1); r = r0 + (r1 - r0) * u ** power
        if i: run += (Vector(c[i]) - Vector(c[i - 1])).length
        for k in range(seg + 1):
            ang = 2 * math.pi * k / seg + 2.2 * u
            d = side * math.cos(ang) + nor * math.sin(ang)
            q = Vector(p) + d * r
            k1 = 1 + wob * noise.noise(Vector((q.x * 5 + seedv, q.y * 5, q.z * 5))) + wob * 0.8 * noise.noise(Vector((q.x * 14, q.y * 14 + seedv, q.z * 14)))
            k1 += wob * 0.7 * abs(math.sin(ang * 3 + u * 9))
            q = Vector(p) + d * r * k1
            q.y = min(q.y, 0.0); q.z = max(q.z, 0.0)
            vs.append((q.x, q.y, q.z)); ns.append((d.x, d.y, d.z)); uv.append((k / seg * max(1, round(r0 * 9)), run * 1.3))
    for i in range(n - 1):
        for k in range(seg):
            a = i * (seg + 1) + k; b = a + 1; c1 = a + seg + 1; d1 = c1 + 1
            ts += [(a, c1, b), (b, c1, d1)]
    # the tip
    tip = len(vs); vs.append(tuple(c[-1])); ns.append((0, -1, 0)); uv.append((0, run))
    for k in range(seg):
        a = (n - 1) * (seg + 1) + k; ts.append((a, tip, a + 1))
    add(parts[0], vs, ns, uv, ts)
    return c
tube([(-0.3, -0.02, -0.06), (-0.02, 0.32, -0.12), (0.5, 0.7, -0.15), (0.66, 1.08, -0.14), (0.34, 1.42, -0.13), (0.14, 1.78, -0.11)], 0.29, 0.1, 18, wob=0.2)
for k, (x, dx) in enumerate([(-0.3, -0.85), (-0.25, -0.45), (-0.1, 0.4), (-0.05, 0.75)]): # the roots
    tube([(x, 0.2, -0.1), (x + dx * 0.5, 0.06, -0.12), (x + dx, 0.0, -0.08)], 0.13, 0.03, 10, wob=0.25, seedv=k * 3.1)
branches = [
    ([(0.46, 0.72), (-0.4, 1.0), (-1.4, 0.8), (-2.3, 1.02), (-3.15, 0.9)], 0.13),
    ([(0.6, 1.2), (-0.35, 1.5), (-1.3, 1.42), (-2.2, 1.72), (-2.95, 1.66)], 0.12),
    ([(0.2, 1.6), (-0.3, 2.0), (-0.85, 2.15), (-1.35, 2.42)], 0.09),
    ([(0.14, 1.72), (0.36, 2.08), (0.28, 2.5)], 0.08),
    ([(0.62, 1.12), (1.2, 1.5), (1.9, 1.56), (2.55, 1.9), (3.05, 1.84)], 0.115),
    ([(0.36, 1.45), (0.95, 2.0), (1.45, 2.2), (1.95, 2.42)], 0.09),
    ([(0.52, 0.8), (1.25, 1.0), (1.95, 0.88), (2.65, 1.16), (3.3, 1.1)], 0.11),
]
for k, (p, r) in enumerate(branches):
    depth = lambda i, n: -0.12 - 0.06 * math.sin(i * 1.9 + k)
    c = tube([(x, z, depth(i, len(p))) for i, (x, z) in enumerate(p)], r, 0.022, 10, power=0.8, seedv=k * 7.3)
    for m in range(9 + int(len(p) * 1.5)): # the twigs
        u = random.uniform(0.3, 1.0); q = c[int(u * (len(c) - 1))]
        a = random.uniform(-0.2, math.pi + 0.2); ln = random.uniform(0.18, 0.42)
        e = (q[0] + math.cos(a) * ln, q[2] + abs(math.sin(a)) * ln * 0.8)
        mid_ = ((q[0] + e[0]) / 2 + random.uniform(-0.06, 0.06), (q[2] + e[1]) / 2 + random.uniform(-0.02, 0.08))
        tube([(q[0], q[2], q[1]), (mid_[0], mid_[1], q[1] - 0.03), (e[0], e[1], q[1] - 0.02)], 0.026, 0.008, 6, wob=0.1, seedv=m * 1.7 + k)
# ── the palms ──
clouds = [(-2.75, 1.2, 0.85, 0.36, 78), (-1.65, 1.16, 0.6, 0.27, 44), (-2.25, 2.02, 0.92, 0.38, 80), (-1.02, 1.82, 0.5, 0.24, 30), (-0.95, 2.52, 0.75, 0.28, 62),
          (0.38, 2.6, 0.72, 0.24, 56), (1.62, 2.5, 0.8, 0.3, 66), (2.55, 2.12, 0.82, 0.34, 70), (2.95, 1.38, 0.68, 0.32, 60), (1.8, 1.24, 0.5, 0.2, 28)]
count = 0
for cx, cz, rx, rz, num in clouds:
    put = []
    tries = 0
    while len(put) < num and tries < num * 60:
        tries += 1
        a = random.uniform(0, 2 * math.pi); r = math.sqrt(random.random())
        x, z = cx + math.cos(a) * r * rx, cz + math.sin(a) * r * rz * (1.0 if math.sin(a) > 0 else 0.75)
        if abs(x) > 3.62 or z > 2.83: continue
        if any((x - px) ** 2 + (z - pz) ** 2 < 0.0078 for px, pz in put): continue
        put.append((x, z))
        out = math.atan2((z - cz) / rz, (x - cx) / rx) # the fingers point out of the cloud, with a random turn
        roll = math.pi / 2 - out + random.uniform(-0.8, 0.8) if r > 0.35 else random.uniform(-1.6, 1.6)
        s = random.uniform(0.8, 1.06)
        R = (Matrix.Rotation(roll, 3, 'Y') @ Matrix.Rotation(random.uniform(-0.45, 0.45), 3, 'X') @ Matrix.Rotation(random.uniform(-0.5, 0.5), 3, 'Z')
             @ Matrix.Rotation(math.pi if random.random() < 0.5 else 0, 3, 'Z'))
        R = np.array(R)
        pos = np.array([x, -0.1 - random.uniform(0.0, 0.13) - 0.05 * (1 - r), z])
        v = (hv * s) @ R.T; v -= np.array([0, 0, 0.0]); v = v + pos - (np.array([0, 0, 0.08]) * s) @ R.T
        v[:, 1] = np.minimum(v[:, 1], -0.005)
        add(parts[1 + random.choice([0, 0, 1, 1, 2])], [tuple(q) for q in v], [tuple(q) for q in hn @ R.T], [(q[0] * 4 + x, q[2] * 4 + z) for q in hv], ht)
        count += 1
print('PALMS', count, 'tris', [len(p['t']) for p in parts])
# recompute the bark normals from the faces
p = parts[0]; V = np.array(p['v']); T = np.array(p['t']); N = np.zeros_like(V)
fn = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]])
for k in range(3): np.add.at(N, T[:, k], fn)
key = {}; # weld the seams' normals by place
for i, q in enumerate(np.round(V, 4)): key.setdefault(tuple(q), []).append(i)
for ids in key.values():
    if len(ids) > 1: N[ids] = N[ids].sum(0)
N /= np.linalg.norm(N, axis=1, keepdims=True) + 1e-9
out_dir = (N * np.array(p['n'])).sum(1).mean()
if out_dir < 0: N = -N; p['t'] = [(a, c, b) for a, b, c in p['t']]
p['n'] = [tuple(q) for q in N]
with open(OUT, 'wb') as f:
    f.write(struct.pack('<i', len(parts)))
    for p in parts:
        f.write(struct.pack('<ii', len(p['v']), len(p['t']) * 3))
        # Blender (x, y, z) -> Unity (x, z, y): the picture stays the same, so the counter-clockwise faces turn over to Unity's clockwise front
        f.write(np.array([(a, c, b) for a, b, c in p['v']], '<f4').tobytes())
        f.write(np.array([(a, c, b) for a, b, c in p['n']], '<f4').tobytes())
        f.write(np.array(p['uv'], '<f4').tobytes())
        f.write(np.array([(a, c, b) for a, b, c in p['t']], '<i4').tobytes())
if len(argv) > 2:
    for o in list(bpy.data.objects): bpy.data.objects.remove(o)
    cols = [(0.06, 0.045, 0.05, 1), (0.75, 0.3, 0.48, 1), (0.66, 0.22, 0.4, 1), (0.82, 0.42, 0.56, 1)]
    for i, p in enumerate(parts):
        m = bpy.data.meshes.new(f'p{i}'); m.from_pydata(p['v'], [], p['t']); m.update()
        for q in m.polygons: q.use_smooth = True
        o = bpy.data.objects.new(f'p{i}', m); bpy.context.collection.objects.link(o)
        mat = bpy.data.materials.new(f'm{i}'); mat.diffuse_color = cols[i]; o.data.materials.append(mat)
    sc = bpy.context.scene; sc.render.engine = 'BLENDER_WORKBENCH'; sc.display.shading.color_type = 'MATERIAL'; sc.display.shading.light = 'STUDIO'; sc.display.shading.show_shadows = True; sc.display.shading.show_cavity = True
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); bpy.context.collection.objects.link(cam); cam.location = (0, -8, 1.4); cam.rotation_euler = (math.pi / 2, 0, 0); cam.data.lens = 36; sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = 1600, 720; sc.render.filepath = argv[2]
    bpy.ops.render.render(write_still=True)
