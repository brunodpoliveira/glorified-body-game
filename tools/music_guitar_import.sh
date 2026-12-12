#!/usr/bin/env bash
# The Spanish guitar track (CANON, rounds 662, 666 and 668: T78 take F). The challenge maps, and act 1 from the last kill of
# the Dining Hall fight until U1 (MusicDirector.TrackKey). One take at 120.00 BPM: the three states are the same 56-bar loop
# (5,376,000 samples at 48 kHz), the T44 way: exploration low-passed and softer, search without the drums (Demucs), combat
# the full loop. No arc: the loop holds the take's own breakdown and solo. One gain for all files.
# WAV copies, no re-encode: Unity compresses them on import (Editor/MusicImport.cs).
# The record: ~/MEGA/glorified/production/tests/T78_radio_and_guitar/README.md (the cut: scripts/cut_guitar.py).
# exploration = ambient, search = tension, combat = combat. Usage: tools/music_guitar_import.sh
set -euo pipefail
SRC="${HOME}/MEGA/glorified/renders/tests/T78_radio_and_guitar/game"
DST="$(git rev-parse --show-toplevel)/Assets/_Game/Resources/Audio/Music/_guitar"
mkdir -p "${DST}"
for pair in \
  "guitar_explore_loop:ambient" \
  "guitar_search_loop:tension" \
  "guitar_combat_loop:combat"; do
  src="${pair%%:*}"; dst="${pair##*:}"
  cp -f "${SRC}/${src}.wav" "${DST}/${dst}.wav"
  echo "${dst}.wav <- ${src}.wav"
done
