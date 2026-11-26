#!/usr/bin/env python3
"""Round 399 surfaces, made by code (numpy and Pillow). The steel bar grating with real holes (RGBA, cutout), the glass block of the
G13b roof (colour, normal, emission), the bark of the G3 tree (colour, normal), the soft gradient of a light shaft, and the lettering
of the Hold window. Usage: python3 -I tools/fx/surfaces399.py <Art/Shared/Surfaces> <Art/Rooms/R399> <Resources fonts>"""
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

SURF, ROOM, FONTS = sys.argv[1:4]
rng = np.random.default_rng(399)

def noise(n, octaves, persistence=0.55, seed=0):
    """Tileable value noise, 0 to 1."""
    g = np.random.default_rng(seed)
    out = np.zeros((n, n)); amp = 1.0; total = 0.0
    for o in octaves:
        cell = g.random((o, o))
        x = np.arange(n) * o / n; i = x.astype(int); f = x - i; f = f * f * (3 - 2 * f)
        a = cell[np.ix_(i % o, i % o)]; b = cell[np.ix_(i % o, (i + 1) % o)]; c = cell[np.ix_((i + 1) % o, i % o)]; d = cell[np.ix_((i + 1) % o, (i + 1) % o)]
        fx = f[None, :]; fy = f[:, None]
        out += amp * ((a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy); total += amp; amp *= persistence
    return out / total

def normal_map(h, strength):
    """OpenGL green up (as T52), tileable."""
    dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * strength
    dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * strength
    n = np.stack([-dx, dy, np.ones_like(h)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    return ((n * 0.5 + 0.5) * 255).astype(np.uint8)

def save(path, a, mode=None):
    Image.fromarray(np.clip(a, 0, 255).astype(np.uint8), mode).save(path)

# 1. The grating: a welded bar grating, 1.2 m a repeat (Act1Art.Tiles), 30 bearing bars of 8 mm each 40 mm, 12 twisted cross rods of 10 mm each 100 mm.
N = 2048; px = 1200.0 / N
yy, xx = np.mgrid[0:N, 0:N] * px
bar = np.abs((xx % 40.0) - 20.0) < 4.2
rod_d = np.abs((yy % 100.0) - 50.0); rod = rod_d < 5.2
solid = bar | rod
n1 = noise(N, [8, 32, 128], seed=1); n2 = noise(N, [64, 256, 512], seed=2)
base = 118 + 34 * n1 + 26 * (n2 - 0.5)
edge = np.clip(np.abs(((xx % 40.0) - 20.0)) / 4.2, 0, 1)
base = np.where(bar & ~rod, base * (0.82 + 0.32 * (1 - edge)), base)
base = np.where(rod, base * (0.72 + 0.34 * np.sqrt(np.clip(1 - (rod_d / 5.2) ** 2, 0, 1))), base)
scr = noise(N, [2, 512], 0.9, seed=5) > 0.66
base = np.where(scr & bar, base + 22, base)
rgb = np.stack([base * 0.97, base * 0.99, base * 1.02], -1)
rgba = np.concatenate([np.clip(rgb, 0, 255), (solid * 255)[..., None]], -1).astype(np.uint8)
# the colour bleeds into the holes (no dark fringe at the lower mips)
col = rgb.copy(); hole = ~solid
mean = rgb[solid].mean(0); col[hole] = mean
rgba[..., :3] = np.clip(col, 0, 255).astype(np.uint8)
Image.fromarray(rgba, 'RGBA').save(f'{SURF}/T_Shared_steel_grating_BaseColor.png')
h = np.where(rod, 1.0 + 0.6 * np.sqrt(np.clip(1 - (rod_d / 5.2) ** 2, 0, 1)), np.where(bar, 1.0 - 0.25 * edge ** 2, 0.8)) + 0.12 * n2
save(f'{SURF}/T_Shared_steel_grating_Normal.png', normal_map(h, 3.0))

# 2. Glass block: 1.6 m a repeat, 8 x 8 blocks of 20 cm, 10 mm joints.
N = 1024; px = 1600.0 / N
yy, xx = np.mgrid[0:N, 0:N] * px
u = (xx % 200.0); v = (yy % 200.0)
d = np.minimum(np.minimum(u, 200 - u), np.minimum(v, 200 - v))
joint = d < 5.5
cell = ((xx // 200).astype(int) * 37 + (yy // 200).astype(int) * 91) % 64
tone = np.random.default_rng(3).random(64)[cell]
wave = noise(N, [16, 48, 96], seed=9)
inner = np.clip((d - 5.5) / 16.0, 0, 1)
bright = 0.62 + 0.2 * tone + 0.22 * (wave - 0.5) + 0.14 * np.clip((d - 40) / 60, 0, 1)
bright *= 0.62 + 0.38 * inner
g = np.stack([bright * 172, bright * 196, bright * 206], -1)
g[joint] = np.stack([88 + 20 * noise(N, [64, 128], seed=4)] * 3, -1)[joint]
save(f'{SURF}/T_Shared_glass_block_BaseColor.png', g)
e = np.stack([bright * 150, bright * 186, bright * 205], -1) * (0.55 + 0.45 * np.clip((d - 12) / 70, 0, 1))[..., None]
e[joint] = 0
save(f'{SURF}/T_Shared_glass_block_Emission.png', e)
h = np.where(joint, 0, np.sqrt(inner) * 1.2 + 0.5 * wave)
save(f'{SURF}/T_Shared_glass_block_Normal.png', normal_map(h, 2.2))

# 3. Bark of the bonsai: dark bronze, deep long grooves along v.
N = 1024
gx = noise(N, [24, 64, 160], seed=21); warp = noise(N, [3, 7, 15], seed=22)
yy, xx = np.mgrid[0:N, 0:N] / N
grooves = np.abs(np.sin((xx * 11 + 1.4 * warp) * np.pi))
h = 0.75 * grooves ** 0.6 + 0.35 * gx
c = 44 + 46 * h + 18 * (gx - 0.5)
save(f'{ROOM}/T_G3_bark_BaseColor.png', np.stack([c * 1.04, c * 0.93, c * 0.96], -1))
save(f'{ROOM}/T_G3_bark_Normal.png', normal_map(h, 6.0))

# 4. The palm: a pink painted plaster, fine pores.
p = noise(512, [32, 96, 192], seed=31)
save(f'{ROOM}/T_G3_palm_BaseColor.png', np.stack([214 + 26 * p, 150 + 26 * p, 178 + 24 * p], -1))

# 5. The light shaft: bright at the top, gone at the foot, soft at both sides.
H, W = 256, 64
v = np.linspace(0, 1, H)[:, None]; u = np.linspace(-1, 1, W)[None, :]
a = (1 - v) ** 1.3 * 0.9 * np.clip(1 - np.abs(u), 0, 1) ** 0.0
im = np.zeros((H, W, 4)); im[..., :3] = 255; im[..., 3] = np.repeat(a, W, 1)[:, :W] * 255
Image.fromarray(im.astype(np.uint8), 'RGBA').save(f'{ROOM}/T_R399_shaft.png')

# 6. The lettering of the window of the landing (the X-Men 2 reference), white on clear.
im = Image.new('RGBA', (1024, 320), (255, 255, 255, 0)); dr = ImageDraw.Draw(im)
f1 = ImageFont.truetype(f'{FONTS}/Arimo-wght600.ttf', 104); f2 = ImageFont.truetype(f'{FONTS}/Arimo-wght600.ttf', 72)
for t, f, y in (('RESTRICTED AREA', f1, 40), ('AUTHORIZED ENTRY ONLY', f2, 190)):
    w = dr.textlength(t, font=f); dr.text(((1024 - w) / 2, y), t, font=f, fill=(226, 240, 250, 215))
im.save(f'{ROOM}/T_H6_restricted.png')
