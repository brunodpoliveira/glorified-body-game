#!/usr/bin/env python3
"""Makes the fire flipbook of the game: a small 2D fluid simulation (heat, buoyancy, vorticity), 64 frames that loop, 8 x 8 cells
of 128 px, colour by a blackbody ramp, alpha from the heat. Our own art: no vendor texture. Also the soft spark dot, the arc
cross-section and the water streak. Usage: python3 -I tools/fx/flame_flipbook.py <out folder> [preview.png]"""
import sys
import numpy as np
from PIL import Image


def gaussian_filter(a, sigma):
    r = int(3 * sigma); k = np.exp(-0.5 * (np.arange(-r, r + 1) / sigma) ** 2); k /= k.sum()
    a = np.apply_along_axis(lambda m: np.convolve(np.pad(m, r, mode='wrap'), k, 'valid'), 0, a)
    return np.apply_along_axis(lambda m: np.convolve(np.pad(m, r, mode='wrap'), k, 'valid'), 1, a)

def sample(f, y, x):
    h, w = f.shape
    inside = (y >= 0) & (y <= h - 1) & (x >= 0) & (x <= w - 1)
    y = np.clip(y, 0, h - 1.001); x = np.clip(x, 0, w - 1.001)
    y0 = y.astype(int); x0 = x.astype(int); fy = y - y0; fx = x - x0
    v = (f[y0, x0] * (1 - fx) + f[y0, x0 + 1] * fx) * (1 - fy) + (f[y0 + 1, x0] * (1 - fx) + f[y0 + 1, x0 + 1] * fx) * fy
    return v * inside

OUT = sys.argv[1]
rng = np.random.default_rng(7)
N, M = 192, 128            # rows (height), columns
CELL, GRID, FRAMES, FADE = 128, 8, 64, 20

def advect(f, u, v, dt):
    y, x = np.mgrid[0:N, 0:M]
    return sample(f, y - dt * v, x - dt * u)

def project(u, v, it=40):
    div = np.zeros_like(u)
    div[1:-1, 1:-1] = 0.5 * (u[1:-1, 2:] - u[1:-1, :-2] + v[2:, 1:-1] - v[:-2, 1:-1])
    p = np.zeros_like(u)
    for _ in range(it):
        p[1:-1, 1:-1] = (p[2:, 1:-1] + p[:-2, 1:-1] + p[1:-1, 2:] + p[1:-1, :-2] - div[1:-1, 1:-1]) * 0.25
    u[1:-1, 1:-1] -= 0.5 * (p[1:-1, 2:] - p[1:-1, :-2])
    v[1:-1, 1:-1] -= 0.5 * (p[2:, 1:-1] - p[:-2, 1:-1])
    return u, v

u = np.zeros((N, M)); v = np.zeros((N, M)); heat = np.zeros((N, M))
yy, xx = np.mgrid[0:N, 0:M]
blobs = [(rng.uniform(0.3, 0.7), rng.uniform(0.6, 1.4), rng.uniform(0, 6.28), rng.uniform(5, 10)) for _ in range(7)]
shots = []
for step in range(90 + (FRAMES + FADE) * 2):
    t = step * 0.05
    src = np.zeros((N, M))
    for k, (cx, w, ph, r) in enumerate(blobs):
        x0 = M * (cx + 0.07 * np.sin(t * w * 2.1 + ph))
        a = 0.55 + 0.45 * np.sin(t * (1.7 + 0.4 * k) + ph * 2)
        src += a * np.exp(-(((xx - x0) / r) ** 2 + ((yy - 12) / 6.0) ** 2))
    heat = np.clip(heat + src * 0.42, 0, 1.6)
    v += heat * 0.62
    u += gaussian_filter(rng.standard_normal((N, M)), 5) * heat * 2.4
    w = np.zeros_like(u)
    w[1:-1, 1:-1] = 0.5 * (v[1:-1, 2:] - v[1:-1, :-2] - u[2:, 1:-1] + u[:-2, 1:-1])
    aw = np.abs(w); gx = np.gradient(aw, axis=1); gy = np.gradient(aw, axis=0); ln = np.sqrt(gx * gx + gy * gy) + 1e-5
    u += 0.42 * (gy / ln) * w; v += -0.42 * (gx / ln) * w
    u *= 0.985; v *= 0.985
    u, v = project(u, v)
    u, v = advect(u, u, v, 1.0), advect(v, u, v, 1.0)
    heat = advect(heat, u, v, 1.0) * 0.982 - 0.0075
    heat = np.clip(heat, 0, None)
    if step >= 90 and (step - 90) % 2 == 0: shots.append(heat.copy())
# the loop: the tail fades into the head
frames = []
for i in range(FRAMES):
    f = shots[i]
    if i >= FRAMES - FADE:
        k = (i - (FRAMES - FADE) + 1) / FADE
        j = i - FRAMES  # frames before the head do not exist: cross with the run that starts FADE frames later
        f = (1 - k) * shots[i] + k * shots[max(0, i - (FRAMES - FADE))]
    frames.append(f)
peak = np.percentile(np.stack(frames), 99.7)
def ramp(h):
    h = np.clip(h / peak, 0, 1) ** 0.9
    stops = [(0.0, (0, 0, 0)), (0.12, (0.22, 0.02, 0.0)), (0.3, (0.75, 0.13, 0.01)), (0.5, (1.0, 0.36, 0.04)), (0.72, (1.0, 0.68, 0.2)), (0.9, (1.0, 0.9, 0.55)), (1.0, (1, 0.97, 0.82))]
    xs = [s[0] for s in stops]
    rgb = np.stack([np.interp(h, xs, [s[1][c] for s in stops]) for c in range(3)], -1)
    a = np.clip(h * 1.5, 0, 1)
    return np.concatenate([rgb, a[..., None]], -1)
sheet = np.zeros((GRID * CELL, GRID * CELL, 4))
edge = np.clip(np.minimum(xx, M - 1 - xx) / 14.0, 0, 1) * np.clip((N - 1 - yy) / 30.0, 0, 1) * np.clip(yy / 5.0, 0, 1)
for i, f in enumerate(frames):
    img = ramp(f * edge)[::-1]           # row 0 is the base of the flame: flip, the top of the picture is the tip
    im = Image.fromarray((img * 255).astype(np.uint8), 'RGBA').resize((CELL, CELL), Image.LANCZOS)
    r, c = divmod(i, GRID)
    sheet[r * CELL:(r + 1) * CELL, c * CELL:(c + 1) * CELL] = np.asarray(im) / 255.0
Image.fromarray((sheet * 255).astype(np.uint8), 'RGBA').save(f'{OUT}/T_Fx_flame_8x8.png')
# the soft dot (embers, glints), the arc (across v: a hot core and a wide glow), the streak (water), the puff
def save(name, a, rgb=(1, 1, 1)):
    im = np.zeros(a.shape + (4,)); im[..., :3] = rgb; im[..., 3] = np.clip(a, 0, 1)
    Image.fromarray((im * 255).astype(np.uint8), 'RGBA').save(f'{OUT}/{name}.png')
yy2, xx2 = np.mgrid[0:64, 0:64]; d = np.hypot(xx2 - 31.5, yy2 - 31.5) / 32
save('T_Fx_dot', np.clip(1 - d, 0, 1) ** 2.2)
y = np.abs(np.mgrid[0:64, 0:16][0] - 31.5) / 32
save('T_Fx_arc_core', np.clip(1 - y * 1.9, 0, 1) ** 1.2)
save('T_Fx_arc_halo', np.clip(1 - y, 0, 1) ** 2.6)
ys, xs = np.mgrid[0:128, 0:16]; sx = np.abs(xs - 7.5) / 8; sy = np.abs(ys - 63.5) / 64
save('T_Fx_streak', (np.clip(1 - sx, 0, 1) ** 1.5) * (np.clip(1 - sy, 0, 1) ** 0.8) * 0.8)
puff = np.clip(1 - np.hypot(np.mgrid[0:128, 0:128][1] - 63.5, np.mgrid[0:128, 0:128][0] - 63.5) / 64, 0, 1)
noise = gaussian_filter(rng.standard_normal((128, 128)), 6); noise = (noise - noise.min()) / (noise.max() - noise.min())
save('T_Fx_puff', puff ** 1.3 * (0.35 + 0.65 * noise))
if len(sys.argv) > 2:
    bg = Image.new('RGBA', (1024, 1024), (10, 10, 14, 255)); bg.alpha_composite(Image.open(f'{OUT}/T_Fx_flame_8x8.png')); bg.save(sys.argv[2])
