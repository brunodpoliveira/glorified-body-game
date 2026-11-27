#!/bin/bash
# The T69 box of roses (round 464) into the project: Assets/_Game/Art/Agents/RoseBox/SM_rose_box.fbx and its atlas.
# Then Unity makes the materials and Resources/Agents/PF_rose_box (AgentDraw loads it):
#   tools/unity.sh exec GlorifiedBody.Editor.Characters.AgentStreetAssets.BuildRoseBox
set -u
TOP="$(cd "$(dirname "$0")/.." && pwd)"
SRC="${GB_ROSE_BOX_SRC:-$HOME/MEGA/glorified/renders/selected/game_files/models/agent_street/rose_box.glb}"
OUT="$TOP/Assets/_Game/Art/Agents/RoseBox"
RUNNER="${GB_BLENDER_RUNNER:-$HOME/MEGA/glorified/production/kit/run_blender.sh}"
LOG="$(mktemp)"
bash "$RUNNER" -b --factory-startup -P "$TOP/tools/rose_box_blender.py" -- "$SRC" "$OUT" > "$LOG" 2>&1
grep -E "^\[rose_box\]|Error|Traceback" "$LOG"
grep -q "\[rose_box\] done" "$LOG" || { echo "[rose_box] the Blender step failed: $LOG"; exit 1; }
rm -f "$LOG"
