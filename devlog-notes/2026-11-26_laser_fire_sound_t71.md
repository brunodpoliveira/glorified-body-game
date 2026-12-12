# 2026-11-26: the laser fire sound (T71, Bruno's pick v1b)

Bruno picked "v1b" for the laser fire. It is our own sound, shaped from RFab takes (ElevenLabs sound effects v2 through
RFab, `~/MEGA/glorified/production/tests/T71_laser_sfx/README.md`). His Wolfenstein II extract was the style direction
only. It is not in the game, and it is not credited.

## The files

- `Resources/Audio/Sfx/laser_stream/laser_stream_t71_v1b.wav`: the beam loop, 3.0 s, its seam folded (from
  `renders/tests/T71_laser_sfx/r4/v1b_dark_up2oct_buzz_loop.wav`). The placeholder `laser_stream_placeholder_1.wav` is gone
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

## The burn and the deflect (the same night)

Bruno: "burn_a seems good enough for all burn sfx, not just this one; deflect_b".

- `burn_loop/burn_loop_t71_burn_a.wav` replaces `burn_loop_rfab_1.ogg`: every burn loop (a burning figure, BurningStatus; a
  burning thing, ThingFire; the flames of a fire alarm room). `laser_burn/laser_burn_t71_burn_a.wav` replaces the laser burn
  placeholder (the stream on a surface). `laser_deflect/laser_deflect_t71_deflect_b.wav` replaces the deflect placeholder.
  The old files stay in git history. "fire" (the one-shot burst of the fire power) does not change.
- `Sfx.Level`: the level of an event's files against the files its callers were tuned to, so each new file keeps the old
  one's place in the mix. The import normalizes each clip to its peak, so the level in the game is the RMS over the peak:
  burn_a 0.217 against the RFab burn loop 0.134 (`burn_loop` x0.62) and the laser burn placeholder 0.103 at 0.7
  (`laser_burn` x0.48); deflect_b 0.255 against the deflect placeholder 0.307 at 0.8 (`laser_deflect` x1.2).
- `tools/laser_sfx_placeholder.py` writes none of the laser sounds now.

## The final pass: the T70 Guard, the laser rifle and the three sounds

The laser bot was not reliable with the T70 Guard (12 of 13 twice; 13 of 13 twice with the T49 stand-in). The cause, with
the numbers of the new `strand_path` reading (information only):

1. The geometry. The T70 holds the rifle with the muzzle at 1.27 m. The stream meets the dome at 1.28 m and the strands leave
   level, at 1.29 m where they pass the bystander: his chest. On his old spot (-4.3, -4.3) the left strand started 0.12 to
   0.34 m from his axis, inside his body (radius 0.3 m), and stayed on him for 359 to 562 of 600 to 1100 bent frames: 21 to
   30 strand hits and the burn, up to all of his 60 HP. With the T49 the bystander took 26 to 39 HP.
2. The chain to the failed step. He burns to death, the Guard sees it (gruesome, fear 2) and `SoldierBrain.Shock` holds him
   (`HoldFire`). Only his brain lets go after the shock's 2 s, and the bot keeps his brain off. So in step 3 he never aimed
   (0 hits in 15 s), and `no_mk_no_dome` failed. When the strand missed him (the run with 0 hits), `a_strand_burns_a_figure`
   failed.
3. A burning figure moves (the writhe). Even when the strand leaves him, he can stumble back into it (run
   `20261127-000156-play-191047`: the strand left him in 0.2 s, yet 21 hits).

The fix, with no change to the rules, the HP, the damage or the checks:
- `LaserTestSetup.GuardAt` (-4.49, -4.01): the strand starts at his edge (+0.23 m from his axis) and sweeps away from him,
  to +1.14 m, as she slides back 1.1 m. LASER TEST rebuilt (`BuildLaserTest`).
- The laser bot keeps his gun free in step 3 (`freeGun`: `HoldFire` off on each frame, as the bot already sets it before
  step 1), because a shock with his brain off never ends. The checks do not change.
- New in the laser bot: `the_sounds_play` (the five T71 sounds played: laser_start 4, laser_stream 1, laser_burn 1,
  burn_loop 34 to 37 on the burning bystander and the burning things, laser_deflect 1) and the `strand_path` reading.

| Run | What | Result |
|---|---|---|
| `20261127-001104-play-195711` | the laser bot | 15 of 15 (the bystander lived: 55 HP, 18 hits) |
| `20261127-001239-play-196516` | the laser bot | 15 of 15 (he died: 60 HP, 30 hits; step 3 passed, 5 hits) |
| `20261127-001348-play-197060` | the laser bot | 15 of 15 (he died; step 3 passed, 6 hits) |
| `20261127-001451-record-197639` | the laser bot with the film | 16 of 16; `clips/laser_fight.mp4`, 14.2 s |
| `20261127-001747-play-199079` | the Guard bot | 10 of 10 |
| `20261127-001841-test-playmode-199636` | PlayMode `LaserTests` | 5 of 5 |
| `20261127-002001-play-200336` | the holds bot, soldier_laser | 12 of 13: `soldier_laser_cable_drop` (see below) |

- The film has no sound. `Automation/AudioCapture` (Unity's AudioRenderer, for each captured frame) writes a WAV beside the
  frames, but in a batch run Unity has no sound device: 14.2 s of samples, all 0 (peak 0.000).
- `soldier_laser_cable_drop` failed again because of where the rifle fell: it came to rest 0.17 m up (on his foot or body),
  the cable hung nearly straight from the pack, and its lowest joint was its own end. It passed in the run before. The check
  does not change.
- The stream's green light lights the Guard green while he fires (the look of `LaserBeamFx`).
- Stills and the film: `~/MEGA/glorified/renders/tests/T70_guard_soldier/game/final/`.
