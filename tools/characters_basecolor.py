#!/usr/bin/env python3
"""Copies the maps out of a 3D Studio game GLB, with no Blender.

Usage: python3 tools/characters_basecolor.py <class>_game.glb <out_dir>/<class>_basecolor [--maps]

Without --maps (the T19 classes): writes <out_dir>/<class>_basecolor.png at 1024 x 1024 (the T19 game texture size,
ART_LESSONS §3) and prints the path. The normal and the metal-rough maps stay out: on the T19 models they ghost the
painted detail.

With --maps (a passed T49 game file, rounds 23, 24, 175, 178; the T53 maps, round 215: the normal map carries the relief,
the metal-rough map the gloss by material): the maps stay at their delivered size (2048). One map set for each material:
the material of the largest mesh (the body) is <class>; a material on one other mesh is <class>_<node> (Lucy's Crown:
lucy_bare_crown_t27; the nurse's chest_patch); a material on more than one mesh is <class>_<material> (the soldier's
mask_fittings on the filter, the valve and the speech disc, round 215).
  <stem>_basecolor.png  the base colour (sRGB). RGBA when the material is alphaMode MASK or BLEND (a decal: the nurse's
                        chest_patch, the armour's waist_gear); the import clips it at 0.5. A material with no base colour
                        map (the T70 Guard's pack and hose) gets a flat 4 x 4 map from its base colour factor.
  <stem>_normal.png     the normal map as delivered (glTF and Unity both read +Y up: no flip). None when the material
                        has none (the soldier's eyepieces, the decals).
  <stem>_ms.png         Unity's metallic-smoothness map (linear): R = metal (glTF B), A = smoothness (1 - glTF G), times
                        the glTF factors. A material with no metal-rough map gets a flat 4 x 4 map from its factors.
  <stem>_emission.png   the emissive map as delivered (sRGB), only when the material has one (round 642: the eyes of the
                        cryo hybrid). Without one, an old <stem>_emission.png is deleted.
<out_dir>/<class>.parts.json names the map set of each mesh node: {"parts": [{"node": <node as a name>, "stem": <stem>}]}.
The import (CharacterImportSettings) reads the names; CreateCharacterAssets makes one material for each stem and gives
each renderer the material of its node.
Without Pillow the base colour goes out as delivered (png or jpg) and --maps fails.
"""
import io
import json
import os
import struct
import sys

SIZE = 1024


def read_glb(glb_path):
    with open(glb_path, "rb") as f:
        magic, _version, _length = struct.unpack("<III", f.read(12))
        if magic != 0x46546C67:
            raise SystemExit(f"not a GLB: {glb_path}")
        json_len, _json_type = struct.unpack("<II", f.read(8))
        doc = json.loads(f.read(json_len))
        bin_len, _bin_type = struct.unpack("<II", f.read(8))
        blob = f.read(bin_len)
    return doc, blob


def image_of(doc, blob, texture_ref):
    """The bytes and the record of the image a material texture slot points at, or (None, None)."""
    if not texture_ref or texture_ref.get("index") is None:
        return None, None
    image = doc["images"][doc["textures"][texture_ref["index"]].get("source", 0)]
    view = doc["bufferViews"][image["bufferView"]]
    start = view.get("byteOffset", 0)
    return blob[start:start + view["byteLength"]], image


def part_name(name):
    """A mesh node name as a file and object name: letters, digits and _ (the same rule as CreateCharacterAssets.PartName)."""
    return "".join(c if c.isalnum() else "_" for c in name)


def mesh_parts(doc):
    """(node name, material index, triangles) for every mesh node, the largest first: the body, then the parts."""
    parts = []
    for node in doc.get("nodes", []):
        if "mesh" not in node:
            continue
        for prim in doc["meshes"][node["mesh"]]["primitives"]:
            idx = prim.get("indices")
            tris = doc["accessors"][idx]["count"] // 3 if idx is not None else 0
            parts.append((node.get("name", "mesh"), prim.get("material", 0), tris))
    parts.sort(key=lambda p: -p[2])
    return parts


def write_maps(doc, blob, material, stem, Image):
    """The maps of one material: <stem>_basecolor.png, <stem>_normal.png (when it has one), <stem>_ms.png."""
    import numpy as np
    pbr = material.get("pbrMetallicRoughness", {})
    base_data, _ = image_of(doc, blob, pbr.get("baseColorTexture"))
    normal_data, _ = image_of(doc, blob, material.get("normalTexture"))
    mr_data, _ = image_of(doc, blob, pbr.get("metallicRoughnessTexture"))
    cutout = material.get("alphaMode", "OPAQUE") in ("MASK", "BLEND")
    if base_data is None:
        # A part with a flat colour only (the T70 Guard's pack and hose): a flat 4 x 4 map from its factor (linear in
        # glTF, sRGB in the map).
        factor = pbr.get("baseColorFactor")
        if factor is None:
            raise SystemExit(f"--maps: the material {material.get('name')} lacks a base colour map and a base colour factor")
        srgb = [round(255 * (c * 12.92 if c <= 0.0031308 else 1.055 * c ** (1 / 2.4) - 0.055)) for c in factor[:3]]
        picture = Image.new("RGBA" if cutout else "RGB", (4, 4), tuple(srgb + ([round(255 * factor[3])] if cutout else [])))
    else:
        picture = Image.open(io.BytesIO(base_data)).convert("RGBA" if cutout else "RGB")
    picture.save(stem + "_basecolor.png", optimize=True)
    if normal_data is not None:
        Image.open(io.BytesIO(normal_data)).convert("RGB").save(stem + "_normal.png", optimize=True)
    emission_data, _ = image_of(doc, blob, material.get("emissiveTexture"))
    if emission_data is not None:
        Image.open(io.BytesIO(emission_data)).convert("RGB").save(stem + "_emission.png", optimize=True)
    else:
        for old in (stem + "_emission.png", stem + "_emission.png.meta"):
            if os.path.exists(old):
                os.remove(old)
    metal_factor = float(pbr.get("metallicFactor", 1.0))
    rough_factor = float(pbr.get("roughnessFactor", 1.0))
    if mr_data is not None:
        mr = np.asarray(Image.open(io.BytesIO(mr_data)).convert("RGB"), np.float32) / 255.0
        metal = mr[..., 2] * metal_factor
        rough = mr[..., 1] * rough_factor
    else:
        metal = np.full((4, 4), metal_factor, np.float32)
        rough = np.full((4, 4), rough_factor, np.float32)
    smooth = 1.0 - rough
    ms = np.zeros(metal.shape + (4,), np.uint8)
    ms[..., 0] = np.round(metal * 255)       # metal
    ms[..., 3] = np.round(smooth * 255)      # smoothness = 1 - roughness
    Image.fromarray(ms, "RGBA").save(stem + "_ms.png", optimize=True)
    hard = metal >= 0.5
    extra = []
    if base_data is None:
        extra.append("flat base colour from the factor")
    if normal_data is None:
        extra.append("no normal map")
    if emission_data is not None:
        extra.append("an emission map")
    if mr_data is None:
        extra.append(f"flat metal {metal_factor:.2f} smoothness {1 - rough_factor:.2f}")
    if cutout:
        alpha = np.asarray(picture)[..., 3]
        extra.append(f"alpha {material.get('alphaMode')}: {(alpha >= 128).mean() * 100:.1f} % kept at 0.5")
    print(f"[characters_basecolor] {stem.rsplit('/', 1)[-1]} ({material.get('name')}): {picture.size[0]} x {picture.size[1]} px, "
          f"metal >= 0.5 on {hard.mean() * 100:.1f} % (smoothness median {np.median(smooth[hard]) if hard.any() else 0:.2f}), "
          f"the rest smoothness median {np.median(smooth[~hard]) if (~hard).any() else 0:.2f}"
          + (f", p95 {np.percentile(smooth[~hard], 95):.2f}" if (~hard).any() else "")
          + ("; " + "; ".join(extra) if extra else ""), file=sys.stderr)


def main(glb_path, out_stem, maps):
    doc, blob = read_glb(glb_path)
    images = doc.get("images", [])
    if not images:
        raise SystemExit(f"no image in {glb_path}")

    if maps:
        # One map set for each material: the body's is <class>, a part's is <class>_<node> or, when the material
        # is on more than one mesh, <class>_<material> (see the docstring).
        try:
            from PIL import Image
        except ImportError:
            raise SystemExit("--maps needs Pillow")
        stem = out_stem[:-len("_basecolor")] if out_stem.endswith("_basecolor") else out_stem
        parts = mesh_parts(doc)
        users = {}
        for name, mat, _tris in parts:
            users.setdefault(mat, []).append(name)
        stems = {}  # material index -> stem
        for i, (name, mat, _tris) in enumerate(parts):
            if mat in stems:
                continue
            if i == 0:
                stems[mat] = stem
            elif len(users[mat]) == 1:
                stems[mat] = f"{stem}_{part_name(name)}"
            else:
                stems[mat] = f"{stem}_{part_name(doc['materials'][mat].get('name', f'material{mat}'))}"
            write_maps(doc, blob, doc["materials"][mat], stems[mat], Image)
        out_dir, cls = os.path.split(stem)
        record = {"parts": [{"node": part_name(name), "stem": os.path.basename(stems[mat])} for name, mat, _tris in parts]}
        with open(os.path.join(out_dir, cls + ".parts.json"), "w") as f:
            json.dump(record, f, indent=1)
            f.write("\n")
        print(stem + "_basecolor.png")
        return

    material = (doc.get("materials") or [{}])[0]
    pbr = material.get("pbrMetallicRoughness", {})
    data, image = image_of(doc, blob, pbr.get("baseColorTexture"))
    if data is None:
        # No base colour slot: the first image.
        view = doc["bufferViews"][images[0]["bufferView"]]
        start = view.get("byteOffset", 0)
        data, image = blob[start:start + view["byteLength"]], images[0]

    try:
        from PIL import Image
    except ImportError:
        ext = ".jpg" if image.get("mimeType") == "image/jpeg" else ".png"
        out = out_stem + ext
        with open(out, "wb") as f:
            f.write(data)
        print(out)
        return

    picture = Image.open(io.BytesIO(data)).convert("RGB")
    if picture.size != (SIZE, SIZE):
        picture = picture.resize((SIZE, SIZE), Image.LANCZOS)
    out = out_stem + ".png"
    picture.save(out, optimize=True)
    print(out)


if __name__ == "__main__":
    flags = [a for a in sys.argv[1:] if a.startswith("--")]
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    main(args[0], args[1], "--maps" in flags)
