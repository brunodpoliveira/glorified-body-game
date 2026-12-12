#!/bin/bash
# One atlas material for a stock weapon with many materials (round 481). The grenade launcher W4b came in with 11
# materials and 33 maps (88 MB, 11 draws in each pass); the atlas makes it 1 material and 3 maps of 1024 (8 MB).
#
#   tools/weapon_atlas.sh [thing ...]      (no argument: every weapon with "atlas" in tools/weapons_stock.json)
#
# For each weapon (WORK = ~/MEGA/glorified/renders/tests/T51_stock_props/unity_weapons/<thing>/atlas):
# 1. The record of the stock import: when the FBX in Assets is not the last atlas FBX (a new tools/weapons_stock.sh
#    run wrote it), the FBX, its maps and its manifest entry go to WORK/stock/. The bake reads only WORK/stock/.
#    The old materials and maps stay in Assets as the record too; the prefab does not use them.
# 2. Blender (the kit wrapper, a RAM cap): tools/weapon_atlas.py packs the stock UV islands into one map (no turn, one
#    scale) and copies the maps into it. Out: Assets/.../SM_Shared_<thing>.fbx (the same mesh, size and points, one
#    material M_Shared_<thing>_atlas) and T_Shared_<thing>_atlas_BaseColor / _MetallicSmoothness / _Normal.png.
# 3. python3: the manifest entry gets the one atlas material; the points, the size and the triangles must not change.
# 4. Unity (tools/unity.sh, one batch slot): StockWeapons.BuildAll, then InvectorEnemyFactory.BuildEnemyPrefabs for the
#    kinds that carry the weapon (GB_ATLAS_KINDS, default soldier_grenades). GB_PROPS_SKIP_UNITY=1 stops after step 3
#    (tools/weapons_stock.sh calls it so, before its own Unity step).
set -u
TOP="$(cd "$(dirname "$0")/.." && pwd)"
ASSETS="$TOP/Assets/_Game/Art/Shared/Weapons"
WORKS="$HOME/MEGA/glorified/renders/tests/T51_stock_props/unity_weapons"
RUNNER="${GB_BLENDER_RUNNER:-$HOME/MEGA/glorified/production/kit/run_blender.sh}"
THINGS=("$@")
if [ ${#THINGS[@]} -eq 0 ]; then
  mapfile -t THINGS < <(python3 -I -c 'import json,sys; [print(w["thing"]) for w in json.load(open(sys.argv[1]))["weapons"] if w.get("atlas")]' "$TOP/tools/weapons_stock.json")
fi
[ ${#THINGS[@]} -eq 0 ] && { echo "[weapon_atlas] no weapon with \"atlas\" in tools/weapons_stock.json"; exit 0; }

for THING in "${THINGS[@]}"; do
  SIZE=$(python3 -I -c 'import json,sys; print(next((int(w.get("atlas") or 1024) for w in json.load(open(sys.argv[1]))["weapons"] if w["thing"] == sys.argv[2]), 1024))' "$TOP/tools/weapons_stock.json" "$THING")
  DIR="$ASSETS/$THING"
  WORK="$WORKS/$THING/atlas"
  FBX="$DIR/SM_Shared_$THING.fbx"
  mkdir -p "$WORK/stock" "$WORK/out"
  # 1. The stock record.
  if ! cmp -s "$FBX" "$WORK/out/SM_Shared_$THING.fbx"; then
    echo "[weapon_atlas] $THING: a stock FBX in Assets, the record goes to $WORK/stock"
    python3 -I - "$THING" "$ASSETS/weapons_manifest.json" "$DIR" "$WORK/stock" <<'PY' || exit 1
import json, os, shutil, sys
thing, manifest_file, src, dst = sys.argv[1:5]
entry = next(p for p in json.load(open(manifest_file))["props"] if p["thing"] == thing)
if len(entry["materials"]) < 2:
    sys.exit(f"[weapon_atlas] {thing}: the manifest entry has {len(entry['materials'])} material, not the stock entry")
for f in os.listdir(dst):
    os.remove(os.path.join(dst, f))
shutil.copy2(os.path.join(src, f"SM_Shared_{thing}.fbx"), dst)
for m in entry["materials"]:
    for f in m["maps"].values():
        shutil.copy2(os.path.join(src, f), dst)
json.dump(entry, open(os.path.join(dst, "entry.json"), "w"), indent=1)
print(f"[weapon_atlas] {thing}: the record of {len(entry['materials'])} materials")
PY
  fi
  [ -f "$WORK/stock/entry.json" ] || { echo "[weapon_atlas] $THING: no stock record in $WORK/stock"; exit 1; }
  # 2. Blender.
  LOG="$WORK/blender.log"
  echo "[weapon_atlas] $THING: Blender step ($SIZE), the log: $LOG"
  bash "$RUNNER" -b --factory-startup -P "$TOP/tools/weapon_atlas.py" -- "$WORK/stock" "$THING" "$SIZE" "$WORK/out/SM_Shared_$THING.fbx" "$WORK/out" > "$LOG" 2>&1
  grep -E "^\[atlas\]|PEAK_RSS" "$LOG"
  grep -q "^\[atlas\] done" "$LOG" || { echo "[weapon_atlas] $THING: the Blender step failed (see the log)"; exit 1; }
  cp "$WORK/out/SM_Shared_$THING.fbx" "$FBX"
  for MAP in BaseColor MetallicSmoothness Normal; do cp "$WORK/out/T_Shared_${THING}_atlas_$MAP.png" "$DIR/"; done
  # 3. The manifest entry.
  python3 -I - "$THING" "$WORK/out/atlas_record.json" "$WORK/stock/entry.json" "$ASSETS/weapons_manifest.json" <<'PY' || exit 1
import json, sys
thing, rec_file, stock_file, manifest_file = sys.argv[1:5]
rec, stock = json.load(open(rec_file)), json.load(open(stock_file))
if rec["triangles"] != stock["tris"]:
    sys.exit(f"[weapon_atlas] {thing}: {rec['triangles']} triangles, the stock model has {stock['tris']}")
for k, v in stock["points_m"].items():
    if max(abs(a - b) for a, b in zip(v, rec["points_m"][k])) > 0.001:
        sys.exit(f"[weapon_atlas] {thing}: the point {k} moved ({v} -> {rec['points_m'][k]})")
entry = dict(stock)
entry["materials"] = [{"name": rec["material"], "stem": f"{thing}_atlas", "maps": rec["maps"], "warnings": [], "tiling": [1.0, 1.0],
                       "color": [1, 1, 1, 1], "alpha_mode": "opaque", "alpha": 1.0, "metallic": 1.0, "smoothness": 1.0, "bump_scale": 1.0}]
entry["atlas"] = {"size": rec["size"], "island_scale": rec["island_scale"], "from_materials": rec["from_materials"],
                  "record": f"~/MEGA/glorified/renders/tests/T51_stock_props/unity_weapons/{thing}/atlas/stock",
                  "note": "Round 481: the stock materials baked into one atlas by tools/weapon_atlas.sh (the same mesh, size and points)."}
manifest = json.load(open(manifest_file))
manifest["props"] = [entry if p["thing"] == thing else p for p in manifest["props"]]
json.dump(manifest, open(manifest_file, "w"), indent=1)
print(f"[weapon_atlas] {thing}: {len(stock['materials'])} materials -> 1 ({rec['material']}), island scale {rec['island_scale']}")
PY
done
[ "${GB_PROPS_SKIP_UNITY:-0}" = 1 ] && exit 0
cd "$TOP" || exit 1
tools/unity.sh exec GlorifiedBody.Editor.Props.StockWeapons.BuildAll || exit 1
tools/unity.sh exec GlorifiedBody.Integration.Invector.Build.InvectorEnemyFactory.BuildEnemyPrefabs -gbKinds "${GB_ATLAS_KINDS:-soldier_grenades}" || exit 1
