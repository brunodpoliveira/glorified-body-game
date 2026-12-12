#!/usr/bin/env python3
"""The T52 surface textures and the GALLOP signs into the game (2026-11-17).

  python3 -I tools/shared_surfaces.py          copy the maps into Assets/_Game/Art/Shared/Surfaces/
  python3 -I tools/shared_surfaces.py sheet <cells dir> <out.png>
                                               the contact sheet from the cells of SharedSurfaces.CheckSheet

Sources (the renders folder is the record: copy only, never move or rename an original):
1. ~/MEGA/glorified/renders/selected/game_files/textures/T_Shared_*.png: the T52 picks N1 to N20 and the GALLOP signs.
2. ~/MEGA/glorified/renders/tests/T52_level_textures/maps/<thing>/: the 2048 T52 maps of the reused textures R1 to R8
   (T52 README 1.1 and 3.8). The T22 originals *_1.png in selected/ are only their sources, so they stay out.
   Round 672: the three new ceilings N28 to N30 (chapel_ceiling, ceiling_tile_dark, server_ceiling) come from there too.
3. selected/game_files/textures/gear_decal_1.png: the T22 gear decal has no T52 map. It goes in as
   T_Shared_gear_decal_BaseColor.png (1024, as made).
Then run SharedSurfaces.BuildAll in Unity (tools/unity.sh exec GlorifiedBody.Editor.SharedSurfaces.BuildAll).
"""
import filecmp
import os
import shutil
import sys

TOP = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DEST = os.path.join(TOP, "Assets/_Game/Art/Shared/Surfaces")
RENDERS = os.path.expanduser("~/MEGA/glorified/renders")
SELECTED = os.path.join(RENDERS, "selected/game_files/textures")
T52_MAPS = os.path.join(RENDERS, "tests/T52_level_textures/maps")
REUSED = ["tile_black", "ceiling_grid", "granite_black", "granite_studs", "chrome", "board_concrete",
          "panel_concrete", "asphalt",
          "chapel_ceiling", "ceiling_tile_dark", "server_ceiling"]  # round 672 (N28 to N30)


def sources():
    """(source path, file name in the game) for every map."""
    out = []
    for name in sorted(os.listdir(SELECTED)):
        if name.startswith("T_Shared_") and name.endswith(".png"):
            out.append((os.path.join(SELECTED, name), name))
    for thing in REUSED:
        for kind in ("BaseColor", "Normal"):
            name = f"T_Shared_{thing}_{kind}.png"
            out.append((os.path.join(T52_MAPS, thing, name), name))
    out.append((os.path.join(SELECTED, "gear_decal_1.png"), "T_Shared_gear_decal_BaseColor.png"))
    return out


def copy():
    os.makedirs(DEST, exist_ok=True)
    copied = same = 0
    names = set()
    for src, name in sources():
        if not os.path.isfile(src):
            sys.exit(f"missing source: {src}")
        if name in names:
            sys.exit(f"two sources for {name}")
        names.add(name)
        dst = os.path.join(DEST, name)
        if os.path.isfile(dst) and filecmp.cmp(src, dst, shallow=False):
            same += 1
            continue
        shutil.copyfile(src, dst)
        copied += 1
    print(f"{len(names)} maps: {copied} copied, {same} already current -> {DEST}")


def sheet(cells_dir, out_path):
    """The cells (<n>_<material>.png, 1:1) in a grid, a label under each."""
    from PIL import Image, ImageDraw, ImageFont
    files = sorted(f for f in os.listdir(cells_dir) if f.endswith(".png"))
    if not files:
        sys.exit(f"no cells in {cells_dir}")
    cell, label, cols = 400, 40, 7
    rows = (len(files) + cols - 1) // cols
    head = 56
    img = Image.new("RGB", (cols * cell, head + rows * (cell + label)), (18, 18, 20))
    draw = ImageDraw.Draw(img)
    try:
        font = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf", 17)
        big = ImageFont.truetype("/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf", 24)
    except OSError:
        font = big = ImageFont.load_default()
    draw.text((14, 14), f"Unity: M_Shared_* on a 2 m wall and a 2 m floor, the Demo light (flat ambient 0.32, sun 0.9, "
                        f"hard shadows). {len(files)} materials.", fill=(235, 235, 235), font=big)
    for i, f in enumerate(files):
        c, r = i % cols, i // cols
        x, y = c * cell, head + r * (cell + label)
        tile = Image.open(os.path.join(cells_dir, f)).convert("RGB").resize((cell, cell), Image.LANCZOS)
        img.paste(tile, (x, y))
        name = os.path.splitext(f)[0].split("_", 1)[1]
        draw.text((x + 8, y + cell + 9), name, fill=(235, 235, 235), font=font)
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    img.save(out_path)
    print(f"sheet: {out_path} ({img.size[0]} x {img.size[1]})")


if __name__ == "__main__":
    if len(sys.argv) >= 2 and sys.argv[1] == "sheet":
        sheet(sys.argv[2], sys.argv[3])
    else:
        copy()
