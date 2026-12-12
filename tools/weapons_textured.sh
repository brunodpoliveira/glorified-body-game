#!/bin/bash
# The two textured bespoke guns (rounds 451 to 453): the T57 armour gun M5 and the T66 Guard laser rifle M4.
#
#   tools/weapons_textured.sh [armour_gun|laser_rifle ...]     (no argument: both)
#
# For each gun:
# 1. Blender (the kit wrapper, a RAM cap): tools/weapon_textured_fbx.py reads <prefix>_textured.blend of
#    ~/MEGA/glorified/renders/<test>/textured_v3/ (the mesh with its "atlas" UVs, the points as empties) and writes
#    Assets/_Game/Art/Shared/Weapons/<thing>/SM_Shared_<thing>.fbx. The laser rifle also writes its cable link
#    (renders/tests/T66_laser_rifle/model_m4/laser_rifle_cable_link.glb) as SM_Shared_laser_rifle_cable_link.fbx.
# 2. The three maps (1024, from texture_weapon.py) as T_Shared_<thing>_BaseColor / _MetallicSmoothness / _Normal.png.
#    They must be the same files as the picks in renders/selected/game_files/models/<group>/ (checked).
# 3. python3: the entry <thing> in weapons_manifest.json: the atlas material with the maps, the flat lens (the armour
#    gun's lens keeps its red emission), the points, the size; the laser rifle's cable (25 links of 6 cm, 1.5 m, PROPOSED).
# 4. Unity (tools/unity.sh, one batch slot): StockWeapons.BuildAll. Then InvectorEnemyFactory.BuildEnemyPrefabs
#    (-gbKinds power_armour_guns,power_armour,soldier_laser) puts the guns on the enemy kinds.
# GB_PROPS_SKIP_UNITY=1 stops after step 3.
set -u
TOP="$(cd "$(dirname "$0")/.." && pwd)"
R="$HOME/MEGA/glorified/renders"
SEL="$R/selected/game_files/models"
ASSETS="$TOP/Assets/_Game/Art/Shared/Weapons"
RUNNER="${GB_BLENDER_RUNNER:-$HOME/MEGA/glorified/production/kit/run_blender.sh}"
THINGS=("$@")
[ ${#THINGS[@]} -eq 0 ] && THINGS=(armour_gun laser_rifle)

for THING in "${THINGS[@]}"; do
  case "$THING" in
    armour_gun)  TEX="$R/T57_armour_gun/textured_v3"; PREFIX=armour_gun; GROUP=power_armour_gun; LINK="" ;;
    laser_rifle) TEX="$R/T66_laser_rifle/textured_v3"; PREFIX=laser_rifle; GROUP=laser_rifle; LINK="$R/T66_laser_rifle/model_m4/laser_rifle_cable_link.glb" ;;
    *) echo "[weapons_textured] unknown gun $THING"; exit 1 ;;
  esac
  OUT="$ASSETS/$THING"
  mkdir -p "$OUT"
  LOG="$TEX/game_export.log"
  REC="$TEX/game_record.json"
  echo "[weapons_textured] $THING: Blender step, the log: $LOG"
  ARGS=("$TEX/${PREFIX}_textured.blend" "$OUT/SM_Shared_$THING.fbx" "$REC")
  [ -n "$LINK" ] && ARGS+=("$LINK" "$OUT/SM_Shared_${THING}_cable_link.fbx")
  bash "$RUNNER" -b --factory-startup -P "$TOP/tools/weapon_textured_fbx.py" -- "${ARGS[@]}" > "$LOG" 2>&1
  grep -E "^\[fbx\]|PEAK_RSS" "$LOG"
  grep -q "^\[fbx\] done" "$LOG" || { echo "[weapons_textured] $THING: the Blender step failed (see the log)"; exit 1; }
  for MAP in BaseColor MetallicSmoothness Normal; do
    SRC="$TEX/${PREFIX}_$MAP.png"
    cmp -s "$SRC" "$SEL/$GROUP/${PREFIX}_$MAP.png" || { echo "[weapons_textured] $THING: $SRC is not the pick in $SEL/$GROUP"; exit 1; }
    cp "$SRC" "$OUT/T_Shared_${THING}_$MAP.png"
  done
  python3 -I - "$THING" "$REC" "$ASSETS/weapons_manifest.json" <<'PY' || exit 1
import json, sys
thing, rec_file, manifest_file = sys.argv[1:4]
rec = json.load(open(rec_file))

def srgb(c):  # Blender's linear colour to the sRGB colour of a Unity material
    return round(12.92 * c if c <= 0.0031308 else 1.055 * c ** (1 / 2.4) - 0.055, 4)

def unity_gamma(c):  # Mathf.LinearToGammaSpace, also for an HDR value over 1
    return round(c ** (1 / 2.2), 4) if c > 1 else srgb(c)

def flat(name, color, metallic, smoothness, emission=None):
    m = {"name": name, "stem": thing, "maps": {}, "warnings": [], "tiling": [1.0, 1.0], "color": color + [1],
         "alpha_mode": "opaque", "alpha": 1.0, "metallic": metallic, "smoothness": smoothness, "bump_scale": 1.0}
    if emission:
        m["emission"] = emission
    return m

mats = []
for m in rec["materials"]:
    if m["name"].endswith("_lens"):
        e = None
        if m.get("emission_strength", 0) > 0:
            e = [unity_gamma(c * m["emission_strength"]) for c in m["emission_linear"]]  # the colour as Material.SetColor takes it
        mats.append(flat(m["name"], [srgb(c) for c in m["color_linear"]], round(m["metallic"], 3), round(1 - m["roughness"], 3), e))
    else:
        maps = {k: f"T_Shared_{thing}_{k}.png" for k in ("BaseColor", "MetallicSmoothness", "Normal")}
        mats.append({"name": m["name"], "stem": thing, "maps": maps, "warnings": [], "tiling": [1.0, 1.0], "color": [1, 1, 1, 1],
                     "alpha_mode": "opaque", "alpha": 1.0, "metallic": 1.0, "smoothness": 1.0, "bump_scale": 1.0})
pts = rec["points_m"]
if thing == "armour_gun":
    entry = {"thing": "armour_gun", "code": "T57", "group": "armour_gun", "bespoke": True,
             "source": "~/MEGA/glorified/renders/tests/T57_armour_gun/textured_v3/armour_gun_textured.blend (M5, round 453)",
             "note": "power_armour_guns and power_armour (round 274): the stacked-barrel pod, 3 x 3 barrels, 1.8 m. M5 (rounds 451 "
                     "and 453): the small parts and the Nano Banana Pro swatch textures of T67 (bright worn edges, dark creases, real metal). "
                     "The hold points of M4 (round 451: they do not move). The grip: the middle of the pistol grip. The support point: "
                     "the middle of the upright fore grip. The lens keeps its red emission."}
else:
    entry = {"thing": "laser_rifle", "code": "T66", "group": "laser_rifle", "bespoke": True,
             "source": "~/MEGA/glorified/renders/tests/T66_laser_rifle/textured_v3/laser_rifle_textured.blend (M4, round 453)",
             "note": "The Guard laser rifle of act 2 (T66 M4, round 453): a boxy olive bullpup, the half-round lens (round 447), "
                     "no magazine. The grip: the middle of the pistol grip. The support point: under the handguard. The muzzle: the "
                     "mouth of the lens hood (the stream starts here). The cable point: the plug on the butt. The cable is a chain "
                     "of the 6 cm link (round 447: a physics object), GunCable in the game; the far end on a PLACEHOLDER battery pack.",
             "cable_link": "laser_rifle/SM_Shared_laser_rifle_cable_link.fbx",
             "cable_material": flat("M_laser_rifle_cable", [srgb(c) for c in (0.012, 0.012, 0.013)], 0.0, 0.15),
             "cable_links": 25, "cable_link_m": 0.06}
    link = rec["link"]
    entry["cable_link_tris"] = link["triangles"]
    if abs(link["size_m"][1] - 0.06) > 0.002:
        sys.exit(f"[weapons_textured] the cable link is {link['size_m']} m, not 6 cm long")
entry.update({"fbx": f"{thing}/SM_Shared_{thing}.fbx", "mount": "floor", "turn": 0, "scale": 1.0,
              "tris": rec["triangles"], "size_m": rec["size_m"], "materials": mats, "double_sided": False,
              "points_m": pts, "roll": 0, "points": [{"name": k, "at": v} for k, v in sorted(pts.items())]})
manifest = json.load(open(manifest_file))
manifest["props"] = [p for p in manifest["props"] if p["thing"] != thing] + [entry]
json.dump(manifest, open(manifest_file, "w"), indent=1)
print(f"[weapons_textured] {thing}: {rec['triangles']} triangles, size {rec['size_m']}, points {sorted(pts)}, materials {[m['name'] for m in mats]}")
PY
done
[ "${GB_PROPS_SKIP_UNITY:-0}" = 1 ] && exit 0
cd "$TOP" || exit 1
tools/unity.sh exec GlorifiedBody.Editor.Props.StockWeapons.BuildAll || exit 1
