#!/bin/bash
# The T51 stock weapons into the project (2026-11-17): the weapon picks of
# ~/MEGA/glorified/production/tests/T51_stock_props/ become FBX models with their hold points (grip, muzzle, support,
# forearm), 1024 maps, URP Lit materials and prefabs in Assets/_Game/Art/Shared/Weapons/<thing>/.
#
#   tools/weapons_stock.sh [thing ...]      default: every weapon of tools/weapons_stock.json
#
# 1. Blender (through the kit wrapper, a RAM cap): tools/weapons_stock_blender.py (the stock-prop import, then the points).
# 2. python3: tools/props_stock_maps.py (the textures, weapons_manifest.json), tools/props_stock_credits.py (CREDITS.md).
# 3. Unity (through tools/unity.sh, one batch slot): GlorifiedBody.Editor.Props.StockWeapons.BuildAll, the prefabs with
#    the root at the grip. Then InvectorEnemyFactory.BuildT49EnemyPrefabs puts them on the enemy kinds.
# 2b. tools/weapon_atlas.sh: a weapon with "atlas" in the list (the grenade launcher, round 481) gets its one atlas
#    material again, so a new run does not bring back the stock materials.
# GB_PROPS_SKIP_UNITY=1 stops after step 2b.
# Some models carry the Sketchfab NoAI mark (W6c, the scalpel): never send a T51 model or a shot of one to an AI tool.
set -u
TOP="$(cd "$(dirname "$0")/.." && pwd)"
DOWNLOADS="$HOME/MEGA/glorified/renders/tests/T51_stock_props/downloads"
WORK="$HOME/MEGA/glorified/renders/tests/T51_stock_props/unity_weapons"
ASSETS="$TOP/Assets/_Game/Art/Shared/Weapons"
RUNNER="${GB_BLENDER_RUNNER:-$HOME/MEGA/glorified/production/kit/run_blender.sh}"
mkdir -p "$WORK" "$ASSETS"
echo "[weapons_stock] Blender step, the log: $WORK/blender.log"
bash "$RUNNER" -b --factory-startup -P "$TOP/tools/weapons_stock_blender.py" -- \
  "$TOP/tools/weapons_stock.json" "$DOWNLOADS" "$ASSETS" "$WORK" "$@" > "$WORK/blender.log" 2>&1
grep -E "^\[(props|weapons)_stock\]|PEAK_RSS" "$WORK/blender.log"
grep -q "\[weapons_stock\] done, failed: none" "$WORK/blender.log" || { echo "[weapons_stock] the Blender step failed (see the log)"; exit 1; }
python3 -I "$TOP/tools/props_stock_maps.py" "$WORK" "$ASSETS" || exit 1
# The manifest: weapons_manifest.json, with each weapon's points and roll (maps.json) and its alpha_mode (the list).
python3 -I - "$TOP/tools/weapons_stock.json" "$WORK" "$ASSETS/props_manifest.json" "$ASSETS/weapons_manifest.json" <<'PY' || exit 1
import json, os, sys
listing, work, src, out = sys.argv[1:5]
weapons = {w["thing"]: w for w in json.load(open(listing))["weapons"]}
manifest = json.load(open(src))
for p in manifest["props"]:
    rec = json.load(open(os.path.join(work, p["thing"], "maps.json")))
    p["roll"] = rec.get("roll", 0)
    p["points"] = [{"name": k, "at": v} for k, v in rec.get("points_m", {}).items()]
    mode = weapons[p["thing"]].get("alpha_mode")
    for m in p["materials"]:
        if mode: m["alpha_mode"] = mode
# The bespoke weapons (tools/armour_gun.sh, "bespoke": true) are not T51 picks: they stay in the manifest.
if os.path.exists(out):
    manifest["props"] += [p for p in json.load(open(out))["props"] if p.get("bespoke")]
json.dump(manifest, open(out, "w"), indent=1)
os.remove(src)
print(f"[weapons_stock] {len(manifest['props'])} weapons in {out}")
PY
# The credits: the props script reads a "props" list.
LISTING="$WORK/credits_list.json"
python3 -I -c 'import json,sys; d=json.load(open(sys.argv[1])); json.dump({"props": d["weapons"]}, open(sys.argv[2], "w"))' \
  "$TOP/tools/weapons_stock.json" "$LISTING" || exit 1
python3 -I "$TOP/tools/props_stock_credits.py" "$DOWNLOADS" "$LISTING" "$ASSETS/CREDITS.md" || exit 1
sed -i -e 's/^# Credits: the stock props$/# Credits: the stock weapons/' \
  -e 's/Made by `tools\/props_stock.sh` (`tools\/props_stock_credits.py`)/Made by `tools\/weapons_stock.sh` (`tools\/props_stock_credits.py`)/' "$ASSETS/CREDITS.md"
GB_PROPS_SKIP_UNITY=1 bash "$TOP/tools/weapon_atlas.sh" || exit 1
[ "${GB_PROPS_SKIP_UNITY:-0}" = 1 ] && exit 0
cd "$TOP" || exit 1
tools/unity.sh exec GlorifiedBody.Editor.Props.StockWeapons.BuildAll || exit 1
