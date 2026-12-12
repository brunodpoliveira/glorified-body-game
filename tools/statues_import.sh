#!/bin/bash
# The four statue copies of the art puzzle into the game (T62, Bruno, 2026-11-21: "put them in unity; there are fixes that
# need to be done in all four"). DEMO_PLAN §10.5b and §10.5c.
#
#   tools/statues_import.sh [thing[=GLB] ...]      default: all four from the T62 bake folders
#   things: puritas, tuccia, modesty, veiled_christ
#
# 1. Blender (the kit wrapper, a RAM cap): tools/statues_blender.py reads each game GLB and writes, in
#    Assets/_Game/Art/Shared/Statues/: SM_Shared_statue_<thing>.fbx, T_Shared_statue_<thing>_Normal.png and
#    T_Shared_statue_<thing>_Occlusion.png (the maps from the GLB).
# 2. Unity (tools/unity.sh, one batch slot): GlorifiedBody.Editor.Props.Statues.BuildAll: the import settings, the marble
#    materials M_Shared_statue_<thing>.mat and the prefabs PF_Shared_statue_<thing>.prefab, with a size and facing check.
#
# A FIXED STATUE: export the game mesh of the .blend (File > Export > glTF 2.0, Selected Objects, the maps in the GLB) over
# the GLB below, or anywhere and give the path (tools/statues_import.sh modesty=/path/to/fixed.glb). Then run this script.
# The files keep their names and their .meta files, so the prefabs, the scenes and the code follow with no change. The
# scenes hold prefab instances: a rebuild of the scenes is not necessary for a new mesh. Keep the pivot at the floor
# centre, the real size in metres and the face to the front (-Y in Blender).
# GB_STATUES_SKIP_UNITY=1 stops after step 1.
set -u
TOP="$(cd "$(dirname "$0")/.." && pwd)"
BAKE="$HOME/MEGA/glorified/renders/tests/T62_statues/studio"
ASSETS="$TOP/Assets/_Game/Art/Shared/Statues"
RUNNER="${GB_BLENDER_RUNNER:-$HOME/MEGA/glorified/production/kit/run_blender.sh}"
LOG="$TOP/runs/statues_blender.log"
declare -A GLB=(
  [puritas]="$BAKE/puritas_t2/statue_bake/puritas_t2_game.glb"
  [tuccia]="$BAKE/tuccia_t2/statue_bake/tuccia_t2_game.glb"
  [modesty]="$BAKE/modesty_trellis2/statue_bake/modesty_trellis2_game.glb"
  [veiled_christ]="$BAKE/christ_t2/statue_bake/christ_t2_game.glb"
)
jobs=()
if [ $# -eq 0 ]; then set -- puritas tuccia modesty veiled_christ; fi
for a in "$@"; do
  thing="${a%%=*}"
  if [ "$a" != "$thing" ]; then glb="${a#*=}"; else glb="${GLB[$thing]:-}"; fi
  [ -n "$glb" ] || { echo "[statues] no statue '$thing' (puritas, tuccia, modesty, veiled_christ)"; exit 1; }
  [ -f "$glb" ] || { echo "[statues] no file $glb"; exit 1; }
  jobs+=("$thing=$glb")
done
mkdir -p "$ASSETS" "$TOP/runs"
echo "[statues] Blender step, the log: $LOG"
TGB_MEM="${TGB_MEM:-4G}" bash "$RUNNER" -b --factory-startup -P "$TOP/tools/statues_blender.py" -- "$ASSETS" "${jobs[@]}" > "$LOG" 2>&1
grep -E "^\[statues\]|PEAK_RSS" "$LOG"
grep -q "failed: none" "$LOG" || { echo "[statues] the Blender step failed (see the log)"; exit 1; }
[ "${GB_STATUES_SKIP_UNITY:-0}" = 1 ] && exit 0
cd "$TOP" || exit 1
tools/unity.sh exec GlorifiedBody.Editor.Props.Statues.BuildAll
