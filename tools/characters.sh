#!/bin/bash
# The characters into the project: GLB (3D Studio) to FBX plus the maps, one class at a time.
#
#   tools/characters.sh [class ...]     default: the nine demo classes
#
# Source: ~/MEGA/glorified/renders/tests/T19_characters/models/<class>_animated.glb (the rig and the actions) and
#         <class>_game.glb (the base colour). Output: Assets/_Game/Characters/Models/<class>.fbx,
#         <class>_basecolor.png|jpg and <class>.clips.json (the travel of each clip). Then the Unity side:
#   tools/unity.sh exec GlorifiedBody.Editor.Characters.CreateCharacterAssets.BuildAll
# (the import settings, the materials, the animator controllers, the prefabs, the catalog, the scenes).
# Blender runs through the RFab kit wrapper (one at a time, a RAM cap), or straight from the snap without it.
#
# One-file classes (T49 models, T53 maps, the final models): one passed game GLB holds the rig, the clips (in place) and
# the maps (base colour, normal, metal-rough, 2048; one set for each material; <class>.parts.json names the set of each
# mesh). The script reads it as both files and carries all three maps (characters_basecolor.py --maps). A T19 class
# keeps the base colour only (its normal map ghosts the paint).
set -u
TOP="$(cd "$(dirname "$0")/.." && pwd)"
SRC="${GB_CHARACTER_SRC:-$HOME/MEGA/glorified/renders/tests/T19_characters/models}"
OUT="$TOP/Assets/_Game/Characters/Models"
RUNNER="${GB_BLENDER_RUNNER:-$HOME/MEGA/glorified/production/kit/run_blender.sh}"
BLENDER="${GB_BLENDER:-/snap/blender/current/blender}"
T53="$HOME/MEGA/glorified/renders/tests/T53_texture_refine"
# Round 215 (Bruno: "import all 11"): the T53 texture pass of the T49 models. The same rig, bones, clips and body mesh;
# new 2048 maps and UVs. New parts: the soldier's S10 gas mask (7 meshes on the head, 3 materials), the nurse's
# chest_patch and the armour's waist_gear (alpha decals). Lucy keeps the T27 Crown (crown_t27, the same mesh and maps).
# T55 (Bruno, 2026-11-17: "New hands first", "Yes, rig them"): the armed classes and the fireman take the T53 file with
# new gloves and 15 finger bones a hand (tools/characters_hands.py --from Bruno's hand fit in
# ~/MEGA/glorified/renders/tests/T55_hands/manual/; ~/MEGA/glorified/production/tests/T55_hands/README.md).
T55="$HOME/MEGA/glorified/renders/tests/T55_hands/classes"
declare -A ONE_FILE=(
  [lucy_bare]="$T53/lucy_bare/lucy_bare_t53_game.glb"       # the body and the T27 Crown
  [lucy_guard]="$T53/lucy_guard/lucy_guard_t53_game.glb"    # the body and the T27 Crown
  [guard]="$T55/guard_t55_game.glb"
  [patient]="$T53/patient/patient_t53_game.glb"
  [nurse]="$T53/nurse/nurse_t53_game.glb"                   # + chest_patch (alpha decal)
  [labworker]="$T55/labworker_t55_game.glb"       # the suit keeps its baked gloss
  [soldier]="$T55/soldier_t55_game.glb"             # + the S10 gas mask: eyepieces, filter, valve, speech disc
  [fireman]="$T55/fireman_t55_game.glb"
  [power_armour]="$T55/power_armour_t55_game.glb" # + waist_gear (alpha decal); the white plates keep their gloss
  [lodge_staff]="$T53/lodge_staff/lodge_staff_t53_game.glb" # the night manager of G19
  [toll_guard]="$T55/toll_guard_t55_game.glb"    # the navy guard of R3, no vest
  # Round 294 (Bruno: "import the hybrid model into Unity and put it in"): the cryo hybrid of W16, the T54 bake (round 252).
  # Round 650 (Bruno: "Approve, add sprites"): the face v3 of round 642 (teeth, tongue, black mouth, longer jaw, the eye emission map).
  [cryo_hybrid]="$HOME/MEGA/glorified/renders/selected/game_files/models/cryo_hybrid/cryo_hybrid_t54_game_v3.glb"
  # T68 (2026-11-26, rounds 443, 455): the three men in black, one rig, each with his paint, props, lenses and coat colour.
  [agent_warspite]="$HOME/MEGA/glorified/renders/tests/T68_agent_base/rig/game/agent_warspite_game.glb"
  [agent_erebus]="$HOME/MEGA/glorified/renders/tests/T68_agent_base/rig/game/agent_erebus_game.glb"
  [agent_orzabal]="$HOME/MEGA/glorified/renders/tests/T68_agent_base/rig/game/agent_orzabal_game.glb"
  # T69 (rounds 464, 466): the street look of the three men in black, one rig (the same 23 bone names as T68), the coat in the one
  # mesh, dark sunglasses on the head. The agent wears it until the draw (AgentLook).
  [agent_street_warspite]="$HOME/MEGA/glorified/renders/selected/game_files/models/agent_street/street_warspite_game.glb"
  [agent_street_erebus]="$HOME/MEGA/glorified/renders/selected/game_files/models/agent_street/street_erebus_game.glb"
  [agent_street_orzabal]="$HOME/MEGA/glorified/renders/selected/game_files/models/agent_street/street_orzabal_game.glb"
  # T70 (round 468): the Guard soldier of act 2, the olive drab, the battery pack and the hose (rigid on Spine2), the PRC-152 radio; since 2026-11-27 the painted base colour (final_paint)
  # (CC BY 4.0, Characters/CREDITS.md). The file comes from tools/guard_t70_glb.py on final_radio/guard_t70_radio.blend: one
  # copy of each clip, each clip over its Root bone (the 3D Studio run stood 0.39 of the height in front of it).
  [guard_soldier]="$HOME/MEGA/glorified/renders/tests/T70_guard_soldier/final_paint/guard_t70_game_unity.glb"
)
classes=("$@")
[ ${#classes[@]} -eq 0 ] && classes=(lucy_bare lucy_guard patient nurse labworker guard soldier fireman power_armour lodge_staff toll_guard)
mkdir -p "$OUT"
fail=0
for c in "${classes[@]}"; do
  anim="$SRC/${c}_animated.glb"; game="$SRC/${c}_game.glb"; maps=""
  if [ -n "${ONE_FILE[$c]:-}" ]; then anim="${ONE_FILE[$c]}"; game="$anim"; maps="--maps"; fi
  if [ ! -f "$anim" ] || [ ! -f "$game" ]; then echo "[characters] $c: missing $anim or $game"; fail=1; continue; fi
  # A class without the full map set loses the extra maps of an earlier run.
  [ -z "$maps" ] && rm -f "$OUT/${c}_normal.png" "$OUT/${c}_normal.png.meta" "$OUT/${c}_ms.png" "$OUT/${c}_ms.png.meta" "$OUT/${c}.parts.json" "$OUT/${c}.parts.json.meta"
  base=$(python3 "$TOP/tools/characters_basecolor.py" "$game" "$OUT/${c}_basecolor" $maps) || { fail=1; continue; }
  # The travel of each clip (the hips over a cycle), read by the Unity import: a clip that travels gives its
  # travel to the root motion, a clip that stays keeps its root in the pose (the slide-back of 2026-10-21).
  python3 "$TOP/tools/characters_clips.py" "$anim" "$OUT/${c}.clips.json" || { fail=1; continue; }
  rm -f "$OUT/${c}.fbx"
  if [ -x "$RUNNER" ]; then
    "$RUNNER" -b --factory-startup -P "$TOP/tools/characters_export.py" -- "$anim" "$OUT/${c}.fbx" "$base" > "$OUT/${c}_export.log" 2>&1
  else
    "$BLENDER" -b --factory-startup -P "$TOP/tools/characters_export.py" -- "$anim" "$OUT/${c}.fbx" "$base" > "$OUT/${c}_export.log" 2>&1
  fi
  if [ -s "$OUT/${c}.fbx" ]; then
    grep "\[characters_export\]" "$OUT/${c}_export.log"
  else
    echo "[characters] $c: no FBX, see $OUT/${c}_export.log"; tail -5 "$OUT/${c}_export.log"; fail=1
  fi
done
# The logs are not assets: keep them out of Unity's import.
mkdir -p "$TOP/runs"; mv -f "$OUT"/*_export.log "$TOP/runs/" 2>/dev/null
exit $fail
