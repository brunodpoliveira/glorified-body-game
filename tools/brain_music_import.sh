#!/usr/bin/env bash
# The brain fight music (Bruno, 2026-11-21, round 336: "take a"). T58 take A, cut for the game: 64 bars at 120.00 BPM,
# 128.000 s, one loop (the 50 ms after the cut is cross-faded into its head). Bruno's anvil hit plays once a second,
# baked in, on the loop's own grid (the first hit at 0.010 s). BrainFight plays it (Resources/Audio/Music/_boss/brain_fight).
# WAV copy, no re-encode (Editor/MusicImport.cs sets the import).
# For later (round 336): the attacks of the brain sync to the anvil. The no-anvil loop and the hit are in the same folder.
# The record: ~/MEGA/glorified/production/tests/T58_brain_music/README.md. Usage: tools/brain_music_import.sh
set -euo pipefail
SRC="${HOME}/MEGA/glorified/renders/tests/T58_brain_music/game/brain_fight_loop.wav"
DST="$(git rev-parse --show-toplevel)/Assets/_Game/Resources/Audio/Music/_boss"
mkdir -p "${DST}"
cp -f "${SRC}" "${DST}/brain_fight.wav"
echo "brain_fight.wav <- $(basename "${SRC}")"
