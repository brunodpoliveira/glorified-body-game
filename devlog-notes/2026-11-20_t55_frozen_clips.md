# 2026-11-20: the frozen clips of the six T55 classes

Bruno: "Fix it now".

## The fault

- The edit-mode suite `CharacterImportTests` failed 13 of 56 (`runs/20261120-133429-test-editmode-32878`). It passed
  56 of 56 on 2026-11-17.
- The six classes with the T55 gloves (guard, toll guard, lab worker, soldier, fireman, power armour): the walk and the run
  measured travel 0 and ground speed 0 in `tools/characters_clips.py`.

## The cause

- `tools/characters_hands.py --from` moves each glove from the posed hand to the rest hand. For that step it sets the
  armature to the rest position (`pose_position = "REST"`) and does not set it back.
- The glTF export samples each clip through the pose. In the rest position, every sample is the rest pose. So every clip
  of the six `renders/tests/T55_hands/classes/<class>_t55_game.glb` files had 2 keys a channel and no motion (0 of 159 channels
  moved). The FBX files of commit 1e99433 came from these GLB files: the clips in the game were frozen too.

## The fix

- `export()` in `tools/characters_hands.py` sets the armature back to the pose position before the export.
- The six GLB files again from Bruno's hand-fit files, with the same options (the lab worker `--snap-cuff --repaint
  0.227,0.502,0.353`, the soldier `--copy-fit guard_fit.json --fit-side Right`). The meshes, the weights and the bind
  poses are equal to the 1e99433 files (difference 0). Only the clips changed.
- Then `tools/characters.sh` for the six classes, `CreateCharacterAssets.BuildAll`, `HoldCalibration.Build` (no change
  over 0.00001), `BuildT49EnemyPrefabs`.

## Proof

| Class | walk travel, before 1e99433 / now | walk ground (/s) | run travel | run ground (/s) |
|---|---|---|---|---|
| guard | 1.5416 / 1.5416 | 0.6931 / 0.6931 | 2.9554 / 2.9554 | 2.1558 / 2.1558 |
| toll guard | 1.5317 / 1.5317 | 0.6861 / 0.6861 | 2.9365 / 2.9365 | 2.0983 / 2.0983 |
| lab worker | 1.4942 / 1.4942 | 0.667 / 0.667 | 2.8647 / 2.8647 | 2.0469 / 2.0469 |
| soldier | 1.4745 / 1.4745 | 0.6599 / 0.6599 | 2.8268 / 2.8268 | 2.0216 / 2.0216 |
| fireman | 1.4799 / 1.4799 | 0.6614 / 0.6614 | 2.8372 / 2.8372 | 2.0282 / 2.0282 |
| power armour | 1.7348 / 1.7348 | 0.7704 / 0.7704 | 3.3258 / 3.3258 | 2.4071 / 2.4071 |

- The bot `lucy` (training room treadmill, `runs/20261120-153645-play-70892`): PASS. Walk at the AI speed 2.00 m/s: the
  clip's ground speed 1.98 to 2.07 m/s, the planted foot slip 0.21 to 0.23 m/s (2026-11-17: 0.22 to 0.29). Run at
  3.00 m/s: 2.94 to 3.07 m/s, slip 0.35 to 0.58 m/s (2026-11-17: 0.33 to 0.79). The feet stay on the floor.
- `Act1Tests` 7 of 7 (`runs/20261120-152816-test-playmode-69576`). The bot `act1walk`: PASS
  (`runs/20261120-152919-play-69946`).
- `CharacterImportTests` 50 of 56 (`runs/20261120-152748-test-editmode-69263`). Every walk and run check passes. Six
  checks fail on the mesh list, see below.
- Shots: `~/MEGA/glorified/renders/game/t55_clips_fix_2026-11-20/`.

## The test checks of the gloves (Bruno: "Update the checks")

- Before this fix, the walk check stopped six tests first. So the mesh checks of the T53 models did not show their
  failures: commit 1e99433 added `glove_L` and `glove_R`, cut the old gloves out of the body, and added 30 finger bones.
- `CharacterImportTests.CheckT49Class` now takes the T55 gloves of the six classes (`WithGloves`): both gloves by name,
  the exact triangle counts of the new files, and on each mesh 53 bones (the 23 mixamo bones and the 30 finger bones,
  each finger bone by name). Every other check stays. The classes without gloves keep their old lists and 23 bones.
- The counts: guard body 8286, gloves 2000 and 2000; toll guard 8206, 2000, 2000; lab worker 8294, 1877, 1880; soldier
  `guard_game` 8129, 2000, 2000 (the mask parts as before); fireman 8507, 2000, 2000; power armour 8774, 1989, 1989
  (`waist_gear` 128).
- The lab worker's left glove: 1880 triangles in the file, 1877 in Unity. The seam snap (`--snap-cuff`) put the corners
  of 3 triangles on one point, and the import drops triangles with no area. Nothing shows.
- `CharacterImportTests` 56 of 56 (`runs/20261120-160835-test-editmode-74947`).
