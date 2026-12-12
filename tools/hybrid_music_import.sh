#!/usr/bin/env bash
# The music of the hybrid fight in the cold room W16 (CANON, round 713: T80 take r712_j1_jungle_breaks_b_1, "put that in the
# game, and do the proper processing"). 170.00 BPM, 4/4, cut on the bar grid by
# ~/MEGA/glorified/production/tests/T80_hybrid_fight/scripts/cut_setpiece.py, one gain for all files (as the Dining Hall
# set piece of T44, tools/setpiece_import.sh). HybridFightMusic plays them through MusicDirector.SetPiece: the entry at the
# wake (and again when Lucy comes back, round 714), the fight loop, the muffled entry and loop behind the locked door
# (scripts/muffle.py of T80), the end at her death. WAV copies, no re-encode
# (Editor/MusicImport.cs sets the import). The full track (hybrid_full.wav) is the reference only: it does not go in.
# Usage: tools/hybrid_music_import.sh
set -euo pipefail
SRC="${HOME}/MEGA/glorified/renders/tests/T80_hybrid_fight/game"
DST="$(git rev-parse --show-toplevel)/Assets/_Game/Resources/Audio/Music/_setpiece/W16"
mkdir -p "${DST}"
for pair in \
  "hybrid_entry:entry" \
  "hybrid_entry_muffled:entry_muffled" \
  "hybrid_fight_loop:fight_loop" \
  "hybrid_fight_loop_muffled:fight_loop_muffled" \
  "hybrid_end:end"; do
  src="${pair%%:*}"; dst="${pair##*:}"
  cp -f "${SRC}/${src}.wav" "${DST}/${dst}.wav"
  echo "${dst}.wav <- ${src}.wav"
done
