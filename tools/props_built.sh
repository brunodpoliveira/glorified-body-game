#!/bin/bash
# The built props of round 399 (the log carriers, the candles, the kitchen, the hand truck): no stock model exists, so
# tools/props_built_blender.py models them in metres. Each one: Assets/_Game/Art/Shared/Props/<thing>/SM_Shared_<thing>.fbx.
#   tools/props_built.sh [thing ...]      default: every prop
# Then Unity makes the materials and the prefabs: GlorifiedBody.Editor.Props.BuiltProps.BuildAll. GB_PROPS_SKIP_UNITY=1 stops before it.
set -u
TOP="$(cd "$(dirname "$0")/.." && pwd)"
ASSETS="$TOP/Assets/_Game/Art/Shared/Props"
RUNNER="${GB_BLENDER_RUNNER:-$HOME/MEGA/glorified/production/kit/run_blender.sh}"
WORK="$HOME/MEGA/glorified/renders/game/act1_slice/r399"
mkdir -p "$WORK"
bash "$RUNNER" -b --factory-startup -P "$TOP/tools/props_built_blender.py" -- "$ASSETS" "$WORK" "$@" > "$WORK/props_built.log" 2>&1
grep -E "^\[props_built\]|PEAK_RSS|Error|Traceback" "$WORK/props_built.log"
grep -q "\[props_built\] done" "$WORK/props_built.log" || { echo "[props_built] the Blender step failed: $WORK/props_built.log"; exit 1; }
[ "${GB_PROPS_SKIP_UNITY:-0}" = 1 ] && exit 0
cd "$TOP" && tools/unity.sh exec GlorifiedBody.Editor.Props.BuiltProps.BuildAll
