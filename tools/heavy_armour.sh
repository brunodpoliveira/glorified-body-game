#!/bin/bash
# Lucy's heavy armour (T63, round 368: "add the power pack to its back first, then import it into the unity project").
#
#   tools/heavy_armour.sh            the Blender step, the maps, then the Unity assets
#   GB_HA_SKIP_UNITY=1 tools/heavy_armour.sh    stop before Unity
#   GB_HA_STATIC=1 tools/heavy_armour.sh        no rig: the static model of round 368
#   GB_HA_RIG_ONLY=1 tools/heavy_armour.sh      keep the game model and its maps, run the rig and Unity only
#
# 1. A copy of Bruno's file (~/MEGA/glorified/renders/tests/T63_heavy_armour/model/heavy_armour_slabs_detail.blend, only read)
#    goes to ~/MEGA/glorified/renders/tests/T63_heavy_armour/unity_import/; tools/heavy_armour_blender.py makes the game model
#    there (the T27 bake method: a decimated copy, new UVs, the maps baked from the full mesh).
#    Round 369 ("rig it next, with lucy's animations"): tools/heavy_armour_rig.py gives it Lucy's 23 bones (the names of
#    the T53 lucy_bare file), rigid pieces (each vertex 100 % on one bone) and the slabs and the pack parented to bones.
# 2. tools/characters_basecolor.py --maps writes the map sets (heavy_armour, heavy_armour_plates) into
#    Assets/_Game/Characters/HeavyArmour/, with the FBX and heavy_armour.slabs.json (the slab names and the fall-off order).
# 3. Unity: GlorifiedBody.Editor.Characters.HeavyArmourAssets.Build (the import, a Humanoid with the rig, two materials,
#    the prefab Assets/_Game/Characters/Prefabs/heavy_armour.prefab with Lucy's controller), then .Shots (front, back,
#    side, the line-up: renders/tests/T63_heavy_armour/unity_import/shots/), .AnimShots (idle, walk, run: shots/anim/) and
#    HeavyArmourMeasure.Report (round 374: the lean, the pace, the shoulder gaps, the close shots: shots/<-gbTag>/).
# No catalog row, no outfit, no scene: no gameplay hook yet (round 368).
set -u
TOP="$(cd "$(dirname "$0")/.." && pwd)"
SRC="$HOME/MEGA/glorified/renders/tests/T63_heavy_armour/model/heavy_armour_slabs_detail.blend"
WORK="$HOME/MEGA/glorified/renders/tests/T63_heavy_armour/unity_import"
DST="$TOP/Assets/_Game/Characters/HeavyArmour"
RUNNER="${GB_BLENDER_RUNNER:-$HOME/MEGA/glorified/production/kit/run_blender.sh}"
LUCY="$HOME/MEGA/glorified/renders/tests/T53_texture_refine/lucy_bare/lucy_bare_t53_game.glb"
mkdir -p "$WORK" "$DST"
if [ "${GB_HA_RIG_ONLY:-0}" != 1 ]; then
cp -f "$SRC" "$WORK/source_copy.blend"
echo "[heavy_armour] Blender step, the log: $WORK/blender.log"
TGB_MEM="${TGB_MEM:-5G}" bash "$RUNNER" -b "$WORK/source_copy.blend" -P "$TOP/tools/heavy_armour_blender.py" -- \
  "$WORK" "${GB_HA_BASE_TRIS:-9000}" "${GB_HA_SLAB_RATIO:-0.13}" "${GB_HA_RES:-1024}" > "$WORK/blender.log" 2>&1
grep -E "^\[heavy_armour|PEAK_RSS" "$WORK/blender.log" | grep -v "baked\|slab slab"
grep -q "DONE" "$WORK/blender.log" || { echo "[heavy_armour] the Blender step failed (see the log)"; tail -20 "$WORK/blender.log"; exit 1; }
rm -f "$WORK/source_copy.blend"
# The base atlas (round 374, fault 5): the islands and the texel use, and a picture of the layout.
mkdir -p "$WORK/uv"
TGB_MEM=3G bash "$RUNNER" -b "$WORK/heavy_armour_game.blend" -P "$TOP/tools/heavy_armour_uv_report.py" -- "$WORK/uv/uv_report" 2>&1 | grep "uv_report"
python3 -I "$TOP/tools/characters_basecolor.py" "$WORK/heavy_armour_game.glb" "$DST/heavy_armour_basecolor" --maps || exit 1
fi
cp -f "$WORK/heavy_armour.slabs.json" "$DST/"
if [ "${GB_HA_STATIC:-0}" = 1 ]; then
  cp -f "$WORK/heavy_armour.fbx" "$DST/heavy_armour.fbx"
  rm -f "$DST/heavy_armour.rig.json" "$DST/heavy_armour.rig.json.meta"
else
  echo "[heavy_armour] the rig, the log: $WORK/rig.log"
  TGB_MEM="${TGB_MEM:-5G}" bash "$RUNNER" -b "$WORK/heavy_armour_game.blend" -P "$TOP/tools/heavy_armour_rig.py" -- "$WORK" "$LUCY" > "$WORK/rig.log" 2>&1
  grep -E "cut edges|joint planes|DONE|PEAK_RSS" "$WORK/rig.log"
  grep -q "DONE" "$WORK/rig.log" || { echo "[heavy_armour] the rig failed (see the log)"; tail -20 "$WORK/rig.log"; exit 1; }
  cp -f "$WORK/heavy_armour_rigged.fbx" "$DST/heavy_armour.fbx"
  cp -f "$WORK/heavy_armour.rig.json" "$DST/"
  TGB_MEM=3G bash "$RUNNER" -b "$WORK/heavy_armour_rigged.blend" -P "$TOP/tools/heavy_armour_rig_check.py" -- "$WORK/rig_check" > "$WORK/rig_check.log" 2>&1
fi
[ "${GB_HA_SKIP_UNITY:-0}" = 1 ] && exit 0
cd "$TOP" || exit 1
tools/unity.sh exec GlorifiedBody.Editor.Characters.HeavyArmourAssets.BuildAndShots || exit 1
tools/unity.sh test editmode "HeavyArmourImportTests|CharacterImportTests"
