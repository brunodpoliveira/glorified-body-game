# 2026-11-26: the T70 Guard soldier in the game, with the laser rifle

Bruno's words: "create the guard soldier, bake it, rig it, then import it and have it hold the laser rifle"; "just import
it with the old olive drab texture, import the version with fixed hose model"; then "Yes, import it" (round 468, the
radio version). The model: `~/MEGA/glorified/renders/T70_guard_soldier/final_radio/` (T70,
`~/MEGA/glorified/production/tests/T70_guard_soldier/README.md`). Numbers PROPOSED.

## What I chose

The kind `soldier_laser` keeps its name and now uses the new class `guard_soldier` (it was the T49 soldier as a stand-in).
LASER TEST, the laser bot, the holds bot and the hold entries use that kind, so no room or bot changes. The class has
the soldier's numbers (80 HP, rank Soldier, the soldier's voice).

## The import

- `tools/guard_t70_glb.py` (Blender) makes the game file `final_radio/guard_t70_game_unity.glb` from
  `guard_t70_radio.blend`:
  1. It shows the hidden armature. In the first olive file the armature was hidden, so the GLB had no rig.
  2. It removes the unused clip copies (`idle.001`, `walk.001`, `run.001`).
  3. It puts each clip over its Root bone. In the 3D Studio clips the feet stood 0.39 of the height in front of the
     Root in the run (about 0.7 m in the game) and 0.13 to the side in the idle.
- `tools/characters.sh guard_soldier` (ONE_FILE). `tools/characters_basecolor.py` now makes a flat 4 x 4 base colour
  from the factor when a part has no base colour map (the pack and the hose).
- `CreateCharacterAssets.BuildGuardSoldier`: the class `guard_soldier` ("NATIONAL GUARD"), 1.80 m (the soldier's
  height), Humanoid, four materials (the body with its maps, the pack, the hose, the radio), the class controller (its
  own idle, walk and run), `Characters/Prefabs/guard_soldier.prefab`, the catalog row. He faces +z.
- The radio "PRC 152" by r4m (Sketchfab, CC BY 4.0) is in `Characters/CREDITS.md`. `tools/credits_build.py` reads that
  table, so the credits list the radio under "CHARACTER PARTS".

## The rifle and the cable

- `InvectorEnemyFactory.SpecForKind("soldier_laser")` = `SpecFor("guard_soldier")` with `Weapon.Laser`. The rifle is
  the T66 stock prefab, held as before.
- `HoldCalibration.Holds`: `("guard_soldier", 2, "Laser", "soldier_laser")`. The rig has no finger bones, so the grip
  is Invector's vBot grip carried across: grip (0.11, 0.28, 0.03) forearms. The old soldier entry for the laser rifle
  is removed. The Build now removes any weapon grip that the class no longer holds.
- The arm fit (`EnemyGun.RunFit`) failed on this rig: `EnemyGunFit.FitCost` read the middle finger bone for the wrist
  bend, and the rig has none (a NullReferenceException each try). With no finger bones the wrist bend is now 0. After the
  fit the low ready holds the rifle level across the hips, and the radio shows.
- `InvectorEnemyFactory.ModelPort`: when the class model has a `guard_pack` mesh, there is no placeholder pack. The
  pack is rigid on Spine2, so its rest box comes from the bone and the bind pose (0.22 x 0.22 x 0.15 m). The port is on
  the right side of the pack (the rifle side), 3.5 cm under its top, in the middle of its depth, 1.42 m up and 0.26 m
  behind him. The mask hose goes into the top port on the left side. The port has a short dark collar (1.3 cm radius,
  2.2 cm long, the cable material), and `cable_socket` is at its outer end, under `cable_port` on `mixamorig:Spine2`.
  The GunCable goes from the rifle's plug to that socket.

## Proof

| Run | What | Result |
|---|---|---|
| `20261126-213322-exec-125540` | `CreateCharacterAssets.BuildGuardSoldier` | CLEAN: 1.86 m bounds, human, the head on +z, 4 materials |
| `20261126-213423-exec-126094` | `BuildEnemyPrefabs -gbKinds soldier_laser` (then the FSM restored from git) | 1 of 1; the cable on the model pack |
| `20261126-213453-exec-126474` | `HoldCalibration.Build` | the guard_soldier Laser entry; the other entries do not change |
| `20261126-214001-test-editmode-128171` | EditMode `CharacterImportTests` | 56 of 56 |
| `20261126-214034-test-playmode-128650` | PlayMode `LaserTests` | 4 of 4 |
| `20261126-214715-play-131734` | `GB_HOLD_FIT=1 GB_HOLD_KINDS=soldier_laser`, the holds bot: the arm fit of the low ready, the aim and the strike | Rest cost 1.99, Up 0.62, Aim 1.97 |
| `20261126-214858-play-132591` | the holds bot, `GB_HOLD_KINDS=soldier_laser`, no fit | 11 of 13 (see Open) |
| `20261126-215048-play-133485` | the Guard bot, `tools/unity.sh play LaserTest Main_Menu guard 300`, after the fit | CLEAN, 9 of 9 |

The Guard bot (`Automation/GuardPlaythrough.cs`, new):
1. The idle in the middle of LASER TEST, his brain off, a white key light and a fill. The checks are: the class, the
   facing (the pack 0.26 m behind the hips, the muzzle 0.75 m in front), the feet under his root, the cable on the
   pack (the socket 1.6 cm from the pack, 0.0 % stretch, the plug in) and the radio on his left chest. Shots: the front,
   the side, the back, the back right, three quarters, the port, the plug and the radio.
2. The clips of the model on the class prefab (Speed 0, 0.5, 1). Each plays its clip. The stride swing of the feet is
   0.01 m (idle), 1.37 m (walk) and 1.69 m (run).
3. His brain on, she is 12.5 m in front of him. He moves 2.6 m with Invector's locomotion. The rifle stays in his hands,
   and the cable stays on the pack (0.1 % stretch).

Stills for Bruno: `~/MEGA/glorified/renders/T70_guard_soldier/game/` (`T70_game_sheet.jpg` and the 13 shots of the last run).

## Open

- The holds bot, 11 of 13. `soldier_laser_aim_arms`: in the aim his right forearm goes 3.2 cm into his chest armour, and the
  right hand is at the edge of its range (Hand In-Out -1.14). `soldier_laser_cable_drop`: the dropped rifle fell close to his
  feet, so the cable was almost straight and did not sag (the lowest joint is its end, 0.17 m). That check passed in the run
  before. The hold itself passes: the barrel is 0.0 degrees off the aim, and both hands are on their grips.

- The body is glossy: the 3D Studio metal-rough map gives a smoothness of 0.63 (median). In LASER TEST the edges catch
  the blue sky reflection, so they show a pale blue rim. A matte map (roughness 0.82, as in the T70 v5 step) would remove
  it. Bruno decides.
- The enemy uses Invector's clips, as every enemy does. The model's own idle, walk and run play only on the class prefab
  (the catalog figure, the death stage).
- The death screen has no row for `guard_soldier_laser`. It falls back to `guard_soldier`, then to `guard` (the security
  guard's line). The writer gives the Guard his own lines.
- The Guard is in no demo room (LASER TEST and the holds bot only).
