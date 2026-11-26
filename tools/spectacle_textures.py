#!/usr/bin/env python3
"""The textures of the combat spectacle (T64, 2026-11-25): smoke, the muzzle star, the bullet pock, the plaster tears.

Procedural, with a fixed seed, so a new run gives the same files. Output: Assets/_Game/Resources/Spectacle/*.png.
Run: python3 -I tools/spectacle_textures.py
"""
import os
import struct
import zlib

import numpy as np

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "_Game", "Resources", "Spectacle")
rng = np.random.default_rng(64)


def png(path, rgba):
    """Writes an 8-bit RGBA PNG (no PIL on this machine)."""
    h, w, _ = rgba.shape
    data = np.clip(rgba * 255.0 + 0.5, 0, 255).astype(np.uint8)
    raw = b"".join(b"\x00" + data[y].tobytes() for y in range(h))

    def chunk(kind, body):
        c = struct.pack(">I", len(body)) + kind + body
        return c + struct.pack(">I", zlib.crc32(kind + body) & 0xFFFFFFFF)

    blob = b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6, 0, 0, 0))
    blob += chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b"")
    with open(path, "wb") as f:
        f.write(blob)
    print("wrote", os.path.relpath(path), f"{w}x{h}")


def value_noise(n, cells, seed):
    """Smooth value noise on an n x n grid that tiles, cells per side."""
    g = np.random.default_rng(seed).random((cells + 1, cells + 1))
    g[-1, :] = g[0, :]
    g[:, -1] = g[:, 0]
    t = np.linspace(0, cells, n, endpoint=False)
    i = t.astype(int)
    f = t - i
    f = f * f * (3 - 2 * f)
    a = g[i][:, i]
    b = g[i][:, i + 1]
    c = g[i + 1][:, i]
    d = g[i + 1][:, i + 1]
    fx = f[None, :]
    fy = f[:, None]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


def fbm(n, seed, octaves=5, base=4):
    out = np.zeros((n, n))
    amp, total = 1.0, 0.0
    for o in range(octaves):
        out += amp * value_noise(n, base * (2 ** o), seed + o * 17)
        total += amp
        amp *= 0.5
    return out / total


def grid(n):
    y, x = np.mgrid[0:n, 0:n]
    x = (x + 0.5) / n * 2 - 1
    y = (y + 0.5) / n * 2 - 1
    return x, y


def smoke(n=128):
    """A billow: soft lobes summed, then eaten by noise at the edge, so a puff reads as a cloud, not a ball."""
    x, y = grid(n)
    sub = np.random.default_rng(7)
    a = np.zeros((n, n))
    for _ in range(9):
        cx, cy = sub.uniform(-0.35, 0.35), sub.uniform(-0.32, 0.32)
        r = sub.uniform(0.22, 0.38)
        a += np.exp(-((x - cx) ** 2 + (y - cy) ** 2) / (r * r))
    a = a / a.max()
    noise = fbm(n, 9, 6, 3)
    a = np.clip(a * (0.45 + 0.9 * noise) - 0.08, 0, 1)
    edge = np.clip((0.98 - np.sqrt(x * x + y * y)) / 0.25, 0, 1)
    a = (a * edge) ** 1.4 * 0.9
    shade = 0.84 + 0.16 * fbm(n, 21, 4, 4)
    return np.dstack([shade, shade, shade, np.clip(a, 0, 1)])


def star(n=128):
    """The muzzle star: a hot core and five to seven petals of random length (additive: black is clear)."""
    x, y = grid(n)
    r = np.sqrt(x * x + y * y) + 1e-6
    ang = np.arctan2(y, x)
    petals = np.zeros_like(r)
    count = 6
    for k in range(count):
        a0 = k * 2 * np.pi / count + rng.uniform(-0.25, 0.25)
        length = rng.uniform(0.6, 1.0)
        width = rng.uniform(0.16, 0.26)
        d = np.angle(np.exp(1j * (ang - a0)))
        petal = np.exp(-(d / (width * (1.1 - r))) ** 2) * np.clip(1 - r / length, 0, 1)
        petals = np.maximum(petals, petal)
    core = np.exp(-(r / 0.22) ** 2)
    glow = np.exp(-(r / 0.55) ** 2) * 0.5
    v = np.clip(core * 1.4 + petals * 0.95 + glow, 0, 1)
    rr = np.clip(v * 1.0, 0, 1)
    gg = np.clip(v * 0.86 + core * 0.2, 0, 1)
    bb = np.clip(v * 0.55 + core * 0.45, 0, 1)
    return np.dstack([rr, gg, bb, v])


def pock(n=64):
    """A bullet pock in plaster: a dark hole, a grey crater, a chipped light ring. Alpha clip at 0.5."""
    x, y = grid(n)
    r = np.sqrt(x * x + y * y)
    ang = np.arctan2(y, x)
    rag = 0.7 + 0.08 * np.sin(ang * 5 + 1.3) + 0.22 * (fbm(n, 31, 4, 4) - 0.5)
    inside = r < rag
    crater = np.clip(r / rag, 0, 1)
    tone = 0.30 + 0.38 * crater + 0.08 * (fbm(n, 37, 4, 6) - 0.5)
    tone = np.where(r < 0.16, 0.06, tone)
    ring = (crater > 0.82) & inside
    tone = np.where(ring, 0.86, tone)
    a = inside.astype(float)
    rgba = np.dstack([tone, tone * 0.99, tone * 0.97, a])
    return rgba


def tear(n=256, seed=1, size=0.9, holes=1):
    """A ragged plaster tear: the concrete core inside, a dark lip of depth, a thin white rim of broken plaster."""
    x, y = grid(n)
    noise = fbm(n, 100 + seed, 6, 3)
    noise2 = fbm(n, 200 + seed, 5, 6)
    field = np.zeros_like(x)
    centres = [(0.0, 0.0, size)]
    sub = np.random.default_rng(seed)
    for _ in range(holes - 1):
        centres.append((sub.uniform(-0.45, 0.45), sub.uniform(-0.45, 0.45), size * sub.uniform(0.35, 0.55)))
    for cx, cy, s in centres:
        d = np.sqrt((x - cx) ** 2 + ((y - cy) * 1.1) ** 2) / s
        # Ragged: the radius wanders with the noise, more at the small scale (the torn edge of the facing).
        d = d * (1 + (noise - 0.5) * 0.9 + (noise2 - 0.5) * 0.45)
        field = np.maximum(field, 1 - d)
    border = np.sqrt(x * x + y * y)
    field = np.where(border > 0.97, -1.0, field)
    inside = field > 0.0
    depth = np.clip(field / 0.35, 0, 1)
    # The core: a mid grey concrete with aggregate specks; deeper is a little darker.
    specks = (fbm(n, 300 + seed, 3, 32) > 0.62).astype(float) * 0.10
    core = 0.50 + 0.10 * (fbm(n, 400 + seed, 5, 8) - 0.5) - 0.10 * depth + specks
    # The lip: the broken plaster edge casts a dark band just inside the rim, the rim is the white plaster section.
    lip = (field > 0.0) & (field < 0.07)
    shade = (field >= 0.07) & (field < 0.17)
    tone = np.where(shade, core * 0.62, core)
    tone = np.where(lip, 0.90 + 0.06 * noise2, tone)
    a = inside.astype(float)
    rgba = np.dstack([tone * 1.0, tone * 0.985, tone * 0.96, a])
    return rgba


def core(n=256):
    """The concrete core under the torn facing: lighter grey than a dark wall (the reference), aggregate specks, pits."""
    x, y = grid(n)
    base = 0.6 + 0.12 * (fbm(n, 500, 5, 6) - 0.5)
    specks = (fbm(n, 510, 3, 40) > 0.64).astype(float) * 0.12
    pits = (fbm(n, 520, 3, 28) < 0.3).astype(float) * 0.16
    tone = np.clip(base + specks - pits, 0, 1)
    return np.dstack([tone, tone * 0.985, tone * 0.955, np.ones_like(tone)])


def main():
    os.makedirs(OUT, exist_ok=True)
    png(os.path.join(OUT, "T_Spec_Smoke.png"), smoke())
    png(os.path.join(OUT, "T_Spec_Star.png"), star())
    png(os.path.join(OUT, "T_Spec_Pock.png"), pock())
    png(os.path.join(OUT, "T_Spec_Core.png"), core())


if __name__ == "__main__":
    main()
