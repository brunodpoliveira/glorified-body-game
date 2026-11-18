#!/bin/bash
# The gun of the power armour (T57, round 274): a bespoke model built in Blender from primitives
# (~/MEGA/glorified/production/tests/T57_armour_gun/scripts/build_gun.py), not a T51 stock pick.
#
#   tools/armour_gun.sh
#
# 1. Blender (through the kit wrapper, a RAM cap): build_gun.py writes
#    Assets/_Game/Art/Shared/Weapons/armour_gun/SM_Shared_armour_gun.fbx with its points (grip, support, muzzle,
#    laser, trigger) and ~/MEGA/glorified/renders/T57_armour_gun/model/points.json.
# 2. python3: the entry "armour_gun" in weapons_manifest.json (flat colours, no maps; "bespoke": true, so
#    tools/weapons_stock.sh keeps it).
# 3. Unity (tools/unity.sh, one batch slot): StockWeapons.BuildAll, the prefab with the root at the grip.
#    Then InvectorEnemyFactory.BuildT49EnemyPrefabs puts it on power_armour_guns (StockGunThing).
# GB_PROPS_SKIP_UNITY=1 stops after step 2.
set -u
TOP="$(cd "$(dirname "$0")/.." && pwd)"
T57="$HOME/MEGA/glorified/production/tests/T57_armour_gun"
WORK="$HOME/MEGA/glorified/renders/T57_armour_gun/model"
ASSETS="$TOP/Assets/_Game/Art/Shared/Weapons"
FBX="$ASSETS/armour_gun/SM_Shared_armour_gun.fbx"
RUNNER="${GB_BLENDER_RUNNER:-$HOME/MEGA/glorified/production/kit/run_blender.sh}"
mkdir -p "$WORK" "$ASSETS/armour_gun"
echo "[armour_gun] Blender step, the log: $WORK/game_export.log"
T57_VIEWS=0 bash "$RUNNER" -b --factory-startup -P "$T57/scripts/build_gun.py" -- "$WORK" "" "$FBX" > "$WORK/game_export.log" 2>&1
grep -E "^\[t57\]|PEAK_RSS" "$WORK/game_export.log"
grep -q "^\[t57\] fbx" "$WORK/game_export.log" || { echo "[armour_gun] the Blender step failed (see the log)"; exit 1; }
python3 -I - "$WORK/points.json" "$ASSETS/weapons_manifest.json" <<'PY' || exit 1
import json, sys
points_file, manifest_file = sys.argv[1:3]
rec = json.load(open(points_file))
def srgb(c):  # Blender's linear colour to the sRGB colour of a Unity material
    return round(12.92 * c if c <= 0.0031308 else 1.055 * c ** (1 / 2.4) - 0.055, 4)
mats = []
for m in rec["materials"]:
    mats.append({"name": m["name"], "stem": "armour_gun", "maps": {}, "warnings": [], "tiling": [1.0, 1.0],
                 "color": [srgb(c) for c in m["color_linear"]] + [1], "alpha_mode": "opaque", "alpha": 1.0,
                 "metallic": round(m["metallic"], 3), "smoothness": round(1 - m["roughness"], 3), "bump_scale": 1.0})
pts = rec["points_m"]
entry = {
    "thing": "armour_gun", "code": "T57", "group": "armour_gun", "bespoke": True,
    "source": "~/MEGA/glorified/production/tests/T57_armour_gun/scripts/build_gun.py",
    "fbx": "armour_gun/SM_Shared_armour_gun.fbx", "mount": "floor", "turn": 0, "scale": 1.0,
    "tris": rec["triangles"], "size_m": rec["size_m"], "materials": mats,
    "note": "power_armour_guns (round 274): the stacked-barrel pod, 3 x 3 barrels, 1.8 m, black gunmetal. Built in Blender "
            "from primitives. The grip: the middle of the pistol grip. The support point: the middle of the upright fore grip.",
    "double_sided": False, "points_m": pts, "roll": 0,
    "points": [{"name": k, "at": v} for k, v in pts.items()],
}
manifest = json.load(open(manifest_file))
manifest["props"] = [p for p in manifest["props"] if p["thing"] != "armour_gun"] + [entry]
json.dump(manifest, open(manifest_file, "w"), indent=1)
print(f"[armour_gun] the manifest entry: {rec['triangles']} triangles, size {rec['size_m']}, points {sorted(pts)}")
PY
[ "${GB_PROPS_SKIP_UNITY:-0}" = 1 ] && exit 0
cd "$TOP" || exit 1
tools/unity.sh exec GlorifiedBody.Editor.Props.StockWeapons.BuildAll || exit 1
