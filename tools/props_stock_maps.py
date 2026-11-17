#!/usr/bin/env python3
"""T51 stock props, the texture step: the source maps of each material become the Unity maps (ASSET_NAMES.md §3).

Usage: python3 -I tools/props_stock_maps.py <work dir> <assets dir>

Reads <work>/<thing>/maps.json (tools/props_stock_blender.py) and writes, next to the FBX in <assets>/<group>/:
  T_Shared_<stem>_BaseColor.png           sRGB, times the colour factor. RGBA when the material has an alpha.
  T_Shared_<stem>_Normal.png              as delivered (glTF and Unity both read +Y up).
  T_Shared_<stem>_MetallicSmoothness.png  linear: R = metal, A = smoothness (1 - roughness).
  T_Shared_<stem>_Occlusion.png           linear grey (URP reads G).
  T_Shared_<stem>_Emission.png            sRGB, only when the emission is not black.
Every map is 1024 or less (a prop, ASSET_NAMES.md §3). A material with no picture for an input gets a value instead.
Then <assets>/props_manifest.json: every prop, its materials, its maps and values, for the Unity step
(GlorifiedBody.Editor.Props.StockProps.BuildAll).
"""
import json
import os
import sys

import numpy as np
from PIL import Image

MAX = 1024
WORK, ASSETS = sys.argv[1], sys.argv[2]
CH = {"Red": 0, "Green": 1, "Blue": 2, "Alpha": 3}


def load(folder, name):
    im = Image.open(os.path.join(folder, name))
    if im.mode not in ("RGB", "RGBA"):
        im = im.convert("RGBA" if "A" in im.mode or im.mode == "P" else "RGB")
    return im


def capped(im, size=None):
    w, h = im.size
    if size is not None:
        return im.resize(size, Image.LANCZOS) if im.size != size else im
    s = min(1.0, MAX / max(w, h))
    return im.resize((max(1, round(w * s)), max(1, round(h * s))), Image.LANCZOS) if s < 1 else im


def channel(folder, slot, size=None):
    """One channel of a slot's picture as floats 0..1 (times the factor), or None."""
    if not slot or not slot.get("image"):
        return None
    im = capped(load(folder, slot["image"]).convert("RGBA"), size)
    a = np.asarray(im, np.float32) / 255.0
    ch = slot.get("channel", "RGB")
    c = a[..., CH[ch]] if ch in CH else a[..., 0]
    f = slot.get("factor", [1.0])
    return c * float(f[0] if isinstance(f, list) else f)


def scalar(slot, default):
    if not slot:
        return default
    v = slot.get("value", default)
    return float(v[0] if isinstance(v, list) else v)


SLOTS = ("base", "alpha", "metallic", "roughness", "normal", "occlusion", "emission")


def one_tiling(folder, m, res):
    """URP Lit has one tiling for all its maps (_BaseMap_ST). The tiling of the base colour wins; a map with another
    tiling (a tiled detail map, as the car's flake map) becomes its mean value, or goes (a normal, an occlusion)."""
    tiled = {k: tuple(m[k].get("tiling", [1.0, 1.0])) for k in SLOTS if (m.get(k) or {}).get("image")}
    if not tiled:
        return [1.0, 1.0]
    ref = tiled.get("base") or ((1.0, 1.0) if (1.0, 1.0) in tiled.values() else max(set(tiled.values()), key=list(tiled.values()).count))
    for k, t in tiled.items():
        if t == ref and not m[k].get("uv_bad"):
            continue
        if m[k].get("uv_bad"):
            t = ("another UV set",)
        if k in ("metallic", "roughness", "alpha"):
            c = channel(folder, m[k])
            m[k] = {"value": float(c.mean())}
            res["warnings"].append(f"{k}: tiled {t[0]} on a x{ref[0]:g} material: its mean {float(c.mean()):.2f}")
        else:
            m[k] = None
            res["warnings"].append(f"{k}: tiled {t[0]} on a x{ref[0]:g} material: left out")
    return list(ref)


def make(folder, out_dir, m):
    stem = m["stem"]
    res = {"name": "M_Shared_" + stem, "stem": stem, "maps": {}, "warnings": list(m.get("warnings", []))}
    res["tiling"] = one_tiling(folder, m, res)
    base = m.get("base") or {}
    # --- base colour and alpha
    alpha_mode, alpha_value = "opaque", 1.0
    if base.get("image"):
        im = capped(load(folder, base["image"]).convert("RGBA"))
        a = np.asarray(im, np.float32) / 255.0
        f = np.array((base.get("factor") or [1, 1, 1, 1]) + [1] * 4, np.float32)[:4]
        a = a * f
        size = im.size
        alpha_slot = m.get("alpha") or {}
        if alpha_slot.get("image"):
            al = channel(folder, alpha_slot, size)
            if al is None:
                al = a[..., 3]
            soft = float(np.mean((al > 0.05) & (al < 0.95)))
            if al.min() >= 0.98:
                alpha_mode = "opaque"
            elif soft < 0.05 or any(o.startswith("MATH_") for o in alpha_slot.get("ops", [])):
                alpha_mode = "cutout"
            else:
                alpha_mode = "transparent"
            a[..., 3] = al
        else:
            alpha_value = scalar(alpha_slot, 1.0)
            if alpha_value < 0.99:
                alpha_mode = "transparent"
        mode = "RGBA" if alpha_mode != "opaque" else "RGB"
        out = np.clip(a * 255 + 0.5, 0, 255).astype(np.uint8)
        Image.fromarray(out, "RGBA").convert(mode).save(os.path.join(out_dir, f"T_Shared_{stem}_BaseColor.png"))
        res["maps"]["BaseColor"] = f"T_Shared_{stem}_BaseColor.png"
        res["color"] = [1, 1, 1, 1]
    else:
        v = base.get("value", [0.8, 0.8, 0.8, 1.0])
        res["color"] = (list(v) + [1.0] * 4)[:4]
        size = None
        alpha_value = scalar(m.get("alpha"), 1.0)
        if alpha_value < 0.99:
            alpha_mode = "transparent"
    if m.get("transmission", 0.0) > 0.5:
        alpha_mode, alpha_value = "transparent", min(alpha_value, 0.35)
        res["warnings"].append("transmission: a see-through material at alpha 0.35")
    res["alpha_mode"], res["alpha"] = alpha_mode, alpha_value
    if m.get("unity_shader"):  # a material of its own shader (tools/props_paint.py): its textures go as they are
        res["shader"] = m["unity_shader"]
        res["extra_props"], res["extra_files"] = [], []
        for prop, src in (m.get("extra") or {}).items():
            name = f"T_Shared_{stem}_Mask.png" if prop == "_MaskMap" else f"T_Shared_{stem}_{prop.strip('_')}.png"
            Image.open(src).save(os.path.join(out_dir, name))
            res["extra_props"].append(prop)
            res["extra_files"].append(name)

    # --- metal and smoothness
    ms_size = size
    for key in ("metallic", "roughness"):
        s = m.get(key) or {}
        if s.get("image") and ms_size is None:
            ms_size = capped(load(folder, s["image"])).size
    metal = channel(folder, m.get("metallic"), ms_size)
    rough = channel(folder, m.get("roughness"), ms_size)
    if metal is not None or rough is not None:
        shape = (metal if metal is not None else rough).shape
        if metal is None:
            metal = np.full(shape, scalar(m.get("metallic"), 0.0), np.float32)
        if rough is None:
            rough = np.full(shape, scalar(m.get("roughness"), 0.5), np.float32)
    if metal is None:
        res["metallic"] = scalar(m.get("metallic"), 0.0)
        res["smoothness"] = 1.0 - scalar(m.get("roughness"), 0.5)
    elif metal.std() < 0.02 and rough.std() < 0.02:
        # A flat map (many Sketchfab files): the values instead of a file.
        res["metallic"] = float(metal.mean())
        res["smoothness"] = 1.0 - float(rough.mean())
    else:
        ms = np.zeros(metal.shape + (4,), np.uint8)
        ms[..., 0] = np.clip(metal * 255 + 0.5, 0, 255)
        ms[..., 3] = np.clip((1.0 - rough) * 255 + 0.5, 0, 255)
        Image.fromarray(ms, "RGBA").save(os.path.join(out_dir, f"T_Shared_{stem}_MetallicSmoothness.png"))
        res["maps"]["MetallicSmoothness"] = f"T_Shared_{stem}_MetallicSmoothness.png"
        res["metallic"], res["smoothness"] = 1.0, 1.0  # the map carries the values
        res["metal_mean"] = round(float(metal.mean()), 3)
        res["smoothness_mean"] = round(float(1.0 - rough.mean()), 3)

    # --- normal
    n = m.get("normal") or {}
    if n.get("image"):
        im = capped(load(folder, n["image"]).convert("RGB"))
        im.save(os.path.join(out_dir, f"T_Shared_{stem}_Normal.png"))
        res["maps"]["Normal"] = f"T_Shared_{stem}_Normal.png"
        res["bump_scale"] = float(n.get("strength", 1.0))

    # --- occlusion
    o = m.get("occlusion") or {}
    if o.get("image"):
        occ = channel(folder, o)
        if occ is not None and occ.min() < 0.97:
            g = np.clip(occ * 255 + 0.5, 0, 255).astype(np.uint8)
            Image.fromarray(np.stack([g, g, g], -1), "RGB").save(os.path.join(out_dir, f"T_Shared_{stem}_Occlusion.png"))
            res["maps"]["Occlusion"] = f"T_Shared_{stem}_Occlusion.png"

    # --- emission (only a visible one)
    e = m.get("emission") or {}
    strength = float(m.get("emission_strength", 0.0))
    if e.get("image") and strength > 0:
        im = capped(load(folder, e["image"]).convert("RGB"))
        a = np.asarray(im, np.float32) / 255.0 * np.array((e.get("factor") or [1, 1, 1])[:3], np.float32)
        if a.max() > 0.05:
            Image.fromarray(np.clip(a * 255 + 0.5, 0, 255).astype(np.uint8), "RGB").save(
                os.path.join(out_dir, f"T_Shared_{stem}_Emission.png"))
            res["maps"]["Emission"] = f"T_Shared_{stem}_Emission.png"
            res["emission"] = [strength] * 3 + [1.0]
    elif e.get("value") and strength > 0:
        v = e["value"]
        if max(v[:3]) * strength > 0.05:
            res["emission"] = [c * strength for c in v[:3]] + [1.0]
    return res


def main():
    props, done_stems = [], {}
    for thing in sorted(os.listdir(WORK)):
        path = os.path.join(WORK, thing, "maps.json")
        if not os.path.isfile(path):
            continue
        with open(path) as f:
            rec = json.load(f)
        folder = os.path.join(WORK, thing)
        out_dir = os.path.join(ASSETS, rec["group"])
        os.makedirs(out_dir, exist_ok=True)
        mats = []
        for m in rec["materials"]:
            key = (rec["group"], m["stem"])
            if key in done_stems:
                mats.append(done_stems[key])  # a group's material is made once (the ferns, the cleaning set)
                continue
            r = make(folder, out_dir, m)
            done_stems[key] = r
            mats.append(r)
        rec["materials"] = mats
        props.append(rec)
        print(f"[props_stock_maps] {thing}: " + "; ".join(
            f"{m['stem']} {'+'.join(m['maps']) or 'no maps'} {m['alpha_mode']}" for m in mats))
    order = {}
    with open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "props_stock.json")) as f:
        for i, p in enumerate(json.load(f)["props"]):
            order[p["thing"]] = i
    props.sort(key=lambda p: order.get(p["thing"], 999))
    with open(os.path.join(ASSETS, "props_manifest.json"), "w") as f:
        json.dump({"props": props}, f, indent=1)
    print(f"[props_stock_maps] {len(props)} props in {os.path.join(ASSETS, 'props_manifest.json')}")


main()
