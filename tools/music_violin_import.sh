#!/usr/bin/env bash
# The violin track of act 1 after the Dining Hall fight (CANON, round 759, Bruno: "it is a better fit to the post setpiece
# battle soundtrack, so replace the current one with this one"): T88 Lyria take t88d_lyria_order_3 (drums and synths, the
# piano in a duet with the synths, a tragic violin, the piano again). It replaces the T44 violin take of round 681. It
# plays from the last kill of the Dining Hall fight until U1 (MusicDirector.TrackKey). The challenge map keeps the guitar
# (tools/music_guitar_import.sh).
# One take at 105.00 BPM: the three states are the same 60-bar loop (bars 1 to 60, 6,582,857 samples at 48 kHz), the T44
# way: exploration low-passed and softer, search without the drums (Demucs), combat the full loop. No arc: the loop holds
# the take's own sections. One gain for all files.
# WAV copies, no re-encode: Unity compresses them on import (Editor/MusicImport.cs).
# The record: ~/MEGA/glorified/renders/tests/T88_serra_reference/README.md (the cut:
# ~/MEGA/glorified/production/tests/T88_serra_reference/scripts/cut_post_hall.py).
# exploration = ambient, search = tension, combat = combat. Usage: tools/music_violin_import.sh
set -euo pipefail
SRC="${HOME}/MEGA/glorified/renders/tests/T88_serra_reference/game"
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
