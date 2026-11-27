# 2026-11-26: the laser fire sound (T71, Bruno's pick v1b)

Bruno picked "v1b" for the laser fire. It is our own sound, shaped from RFab takes (ElevenLabs sound effects v2 through
RFab, `~/MEGA/glorified/production/tests/T71_laser_sfx/README.md`). His Wolfenstein II extract was the style direction
only. It is not in the game, and it is not credited.

## The files

- `Resources/Audio/Sfx/laser_stream/laser_stream_t71_v1b.wav`: the beam loop, 3.0 s, its seam folded (from
  `renders/T71_laser_sfx/r4/v1b_dark_up2oct_buzz_loop.wav`). The placeholder `laser_stream_placeholder_1.wav` is gone
  from the folder (it stays in git history), so `Sfx.Pick` finds only the new hum. `tools/laser_sfx_placeholder.py`
  no longer writes the hum.
- `Resources/Audio/Sfx/laser_start/laser_start_t71_v1b.wav`: the 0.55 s power-up that sweeps up to the hum's pitch (from
  `..._buzz_start.wav`).
- `Editor/T71AudioImport.cs`: a sound effect with `_t71_` in its name imports as PCM (decompressed on load), not Vorbis,
  so the loop's seam stays clean. Normalize stays on, as for every other sound effect.
- `laser_burn` and `laser_deflect` keep their placeholders: the next picks.

## The play (`Enemy/LaserStream`)

1. The stream starts: the power-up plays once at the muzzle (`StartSfx`, volume 0.8).
2. The hum comes in at 0.45 s over 0.1 s, under the last part of the power-up (`HumInAt`, `HumInSeconds`), at volume 1.0.
3. The stream ends: the hum fades out over 0.3 s (`HumOutSeconds`), then stops. There is no hard stop.

The levels: the import normalizes each clip to its own peak. The placeholder (RMS 0.23, peak 0.70) played at 0.85, so its
level in the game was RMS 0.28. The new loop (RMS 0.18, peak 0.63) plays at 1.0, which gives RMS 0.28, the same place in
the mix. The power-up (peak 0.51) plays at 0.8, so its end meets the loop at the same level. Numbers PROPOSED.

## Proof

- PlayMode `LaserTests`, with the new test `TheSound_PowerUpOnce_ThenTheHum_ThatFadesOutAtTheEnd`: the folder holds only
  the T71 hum, there is one power-up, no hum under the power-up, the full hum after it, and the hum goes down over the
  fade and is off after it.
- The laser bot (`20261126-234045-play-174491`): 13 of 13. PlayMode `LaserTests` (`20261126-233722-test-playmode-171482`): 5 of 5.
