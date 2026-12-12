#!/usr/bin/env bash
# The violin track of act 1 after the Dining Hall fight (CANON, round 681, Bruno: "change the post dining hall music to
# eleven_continue_60_cut.wav"): the T44 violin solo take, extended. It plays from the last kill of the Dining Hall fight
# until U1 (MusicDirector.TrackKey). The challenge map keeps the guitar (tools/music_guitar_import.sh).
# One take at 81.00 BPM: the three states are the same 32-bar loop (bars 4 to 35, 4,551,111 samples at 48 kHz), the T44
# way: exploration low-passed and softer, search without the drums (Demucs), combat the full loop. No arc: the loop holds
# the take's own breakdown and solo. One gain for all files.
# WAV copies, no re-encode: Unity compresses them on import (Editor/MusicImport.cs).
# The record: ~/MEGA/glorified/production/tests/T78_radio_and_guitar/README.md (the cut: scripts/cut_violin.py).
# exploration = ambient, search = tension, combat = combat. Usage: tools/music_violin_import.sh
set -euo pipefail
SRC="${HOME}/MEGA/glorified/renders/tests/T78_radio_and_guitar/game"
DST="$(git rev-parse --show-toplevel)/Assets/_Game/Resources/Audio/Music/_violin"
mkdir -p "${DST}"
for pair in \
  "violin_explore_loop:ambient" \
  "violin_search_loop:tension" \
  "violin_combat_loop:combat"; do
  src="${pair%%:*}"; dst="${pair##*:}"
  cp -f "${SRC}/${src}.wav" "${DST}/${dst}.wav"
  echo "${dst}.wav <- ${src}.wav"
done
