#!/bin/bash
# The T51 stock props into the project (Bruno, 2026-11-17): the non-weapon picks of
# ~/MEGA/glorified/production/tests/T51_stock_props/ become FBX models, 1024 maps, URP Lit materials and prefabs in
# Assets/_Game/Art/Shared/Props/<group>/ (ASSET_NAMES.md §3).
#
#   tools/props_stock.sh [thing ...]      default: every prop of tools/props_stock.json
#
# 1. Blender (through the kit wrapper, a RAM cap): tools/props_stock_blender.py, the FBX and the source maps.
# 2. python3: tools/props_paint.py, the paint rules (a colour, a plate, a decal); tools/props_stock_maps.py, the textures and Assets/_Game/Art/Shared/Props/props_manifest.json;
#    tools/props_stock_credits.py, CREDITS.md (every CC-BY credit) in the same folder.
# 3. Unity (through tools/unity.sh, one batch slot): GlorifiedBody.Editor.Props.StockProps.BuildAll, the import
#    settings, the materials and the prefabs. Then StockProps.Sheet renders the check shots and
#    tools/props_stock_sheet.py makes ~/MEGA/glorified/renders/tests/T51_stock_props/unity_props_sheet.png.
# GB_PROPS_SKIP_UNITY=1 stops after step 2.
# The source files are only read (the renders folder is the record). Some models carry the Sketchfab NoAI mark: never
# send a T51 model or a shot of one to an AI tool.
set -u
TOP="$(cd "$(dirname "$0")/.." && pwd)"
DOWNLOADS="$HOME/MEGA/glorified/renders/tests/T51_stock_props/downloads"
WORK="$HOME/MEGA/glorified/renders/tests/T51_stock_props/unity_import"
ASSETS="$TOP/Assets/_Game/Art/Shared/Props"
RUNNER="${GB_BLENDER_RUNNER:-$HOME/MEGA/glorified/production/kit/run_blender.sh}"
mkdir -p "$WORK" "$ASSETS"
echo "[props_stock] Blender step, the log: $WORK/blender.log"
bash "$RUNNER" -b --factory-startup -P "$TOP/tools/props_stock_blender.py" -- \
  "$TOP/tools/props_stock.json" "$DOWNLOADS" "$ASSETS" "$WORK" "$@" > "$WORK/blender.log" 2>&1
grep -E "^\[props_stock\]|PEAK_RSS" "$WORK/blender.log"
grep -q "failed: none" "$WORK/blender.log" || { echo "[props_stock] the Blender step failed (see the log)"; exit 1; }
python3 -I "$TOP/tools/props_paint.py" "$WORK" || exit 1
python3 -I "$TOP/tools/props_stock_maps.py" "$WORK" "$ASSETS" || exit 1
python3 -I "$TOP/tools/props_stock_credits.py" "$DOWNLOADS" "$TOP/tools/props_stock.json" "$ASSETS/CREDITS.md" || exit 1
[ "${GB_PROPS_SKIP_UNITY:-0}" = 1 ] && exit 0
cd "$TOP" || exit 1
tools/unity.sh exec GlorifiedBody.Editor.Props.StockProps.BuildAll || exit 1
tools/unity.sh exec GlorifiedBody.Editor.Props.StockProps.Sheet || exit 1
python3 -I "$TOP/tools/props_stock_sheet.py" "$WORK/shots" "$ASSETS/props_manifest.json" \
  "$HOME/MEGA/glorified/renders/tests/T51_stock_props/unity_props_sheet.png"
