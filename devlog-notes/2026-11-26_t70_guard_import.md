# 2026-11-26: the T70 Guard soldier in the game, with the laser rifle

Bruno's words: "create the guard soldier, bake it, rig it, then import it and have it hold the laser rifle"; "just import
it with the old olive drab texture, import the version with fixed hose model"; then "Yes, import it" (round 468, the
radio version). The model: `~/MEGA/glorified/renders/tests/T70_guard_soldier/final_radio/` (T70,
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

Stills for Bruno: `~/MEGA/glorified/renders/tests/T70_guard_soldier/game/` (`T70_game_sheet.jpg` and the 13 shots of the last run).

## Open

- CLOSED (the same night): the holds bot was 11 of 13, the right forearm 3.2 cm in the chest armour in the aim. See "The aim fix" below.
- CLOSED (the same night): the body was glossy, and the edges caught the blue reflection. See "The gloss pick" below.
- The enemy uses Invector's clips, as every enemy does. The model's own idle, walk and run play only on the class prefab
  (the catalog figure, the death stage).
- The death screen has no row for `guard_soldier_laser`. It falls back to `guard_soldier`, then to `guard` (the security
  guard's line). The writer gives the Guard his own lines.
- The Guard is in no demo room (LASER TEST and the holds bot only).

## The gloss pick and the closed gaps (the same night)

Bruno: "seems that the metal is reflecting the default blue hdr sphere. is there a way to test screencaps on the demo level
to see if metal or matte is better?" The body has no metal. The rim came from the smoothness (median 0.40, and 10 % of the
map at 1.0 on empty texels).

- The look test: `Automation/GlossPlaythrough.cs`, `tools/unity.sh play Act1 Main_Menu gloss 900`. In Act 1 (W5 the ward,
  G2 the lobby, H7 the Hold, with their own lights, probes and game cameras) the Guard stands where the camera's middle
  line meets his chest. The bot takes the game still and a close still with each map of `GB_GLOSS_DIR`, on the renderer's
  own material copy (the asset does not change). `GB_GLOSS_CAMS` picks the cameras, and `GB_GLOSS_ASSET=1` keeps the
  asset's map. In the first room it also takes the upper back with the pack and the hose hidden (the hole check).
  Sheet: `~/MEGA/glorified/renders/tests/T70_guard_soldier/game/gloss/T70_gloss_sheet.jpg`.
- Bruno's pick: "C, by material. And close the gaps". Map C keeps the faceplate, the tubes and the gloves plastic (median
  0.44) and makes the armour, the cloth and the helmet matte (median 0.19). The production chat closed the holes in the
  blend (the 9.4 cm hole in the upper back, the gap beside the hose, the sliver beside the radio: 26 cap triangles; 17
  loose flap faces removed) and put map C in the body's metal-rough image.
- Import again: `tools/guard_t70_glb.py` on the new `guard_t70_radio.blend`, `tools/characters.sh guard_soldier`,
  `BuildGuardSoldier`, `BuildEnemyPrefabs -gbKinds soldier_laser`. The new `guard_soldier_ms.png` has the same alpha as
  `C_by_material_ms.png` (no texel differs). The body has 8,888 triangles.

## The aim fix (the same night)

Bruno: "Yes, fix the aim". In the aim the Guard's right forearm went 3.2 cm into his chest armour (the limit is 3 cm for a
1.8 m man, 2.7 cm for him).

- The cause: the arm fit (`EnemyGunFit.FitScan`) tested against about 700 points of the trunk's skin. On the Guard
  (bulky armour, 8,888 triangles) the nearest of those points was too far off, so the fit saw no depth (deepest 0.000)
  where the bot's check (every vertex) found 3.2 cm. The fit now tests about 3000 points (`FitTrunkPoints`). The fits
  already in `hold_offsets.asset` stay: only a new fit uses the new number.
- The holds bot has `GB_HOLD_FIT=aim` now: the fit of the aim only. The low ready and the strike stay.
- `GB_HOLD_FIT=aim GB_HOLD_KINDS=soldier_laser`, run `20261126-225548-play-155509`: Aim cost 2.42, deepest 0.005. Only the
  guard_soldier entry changes, and only its `aimShift` and `aimElbow`.

| Run | What | Result |
|---|---|---|
| `20261126-225738-play-156311` | the holds bot, `GB_HOLD_KINDS=soldier_laser`, no fit | 13 of 13 |
| `20261126-225848-play-156877` | the Guard bot | 9 of 9 |
| `20261126-225935-play-157219` | the holds bot, `GB_HOLD_KINDS=soldier_rifle` (the T49 soldier, the same code) | 9 of 9 |

- The aim now: the right forearm 0.000 m in the trunk, the barrel 0.0 degrees off the aim, both hands 0.0 degrees from
  their grips, the left wrist 0.000 m off the gun. The right hand is still near the edge of its range (Hand In-Out
  -1.09; the bot shows the hand's muscles but does not fail on them).
- `soldier_laser_cable_drop` failed once in the fit run: the rifle fell 0.17 m above the floor (on his foot or the body),
  so the cable's lowest joint was its own end and did not sag. In the check run the same drop passed (the lowest joint
  0.08 m, the lower end 0.11 m). That is the place the rifle falls, not a fault of the cable. The check does not change.
- Stills: `~/MEGA/glorified/renders/tests/T70_guard_soldier/game/T70_game_aim_fixed_side.png` and `_front.png`.

## The Guard in the demo rooms (the same night)

Bruno: "put the guardsmen in the demo rooms, especially the LASER TEST one; the next task will be to generate a final sfx
for the laser and do final testing with this model + gun".

- Act 1 (the demo) has no National Guard. DEMO_PLAN §3.2 lists no Guard class, and the Guard is the enemy of act 2
  (DEMO_PLAN, round 106). The Act 1 spawns are guard_pistol, guard_shield (the security guard) and soldier_* (the
  response soldier), all different classes. No room got a new encounter.
- LASER TEST (L1, a TEST ROOMS button, not on the demo route) is the only room with a laser Guard: the spawn Guard_Laser,
  kind soldier_laser. The scene loads the prefab at run time, so the room has the T70 Guard (map C, the rifle, the cable on
  the pack) with no change to the scene. The bystander (Guard_Bystander, guard_pistol, passive) stays a security guard:
  he is the target of the left strand.
- The Guard bot takes the room's game camera (Cam_L1) first, with the Guard on his own spawn (step room_game_camera).
- Sheet: `~/MEGA/glorified/renders/tests/T70_guard_soldier/game/rooms/T70_rooms_sheet.jpg`.

| Run | What | Result |
|---|---|---|
| `20261126-230807-play-158883` | the Guard bot | 10 of 10 |
| `20261126-230914-play-159411` | the laser bot | 12 of 13: `a_strand_burns_a_figure` (the left strand passed over the bystander's head: 0 hits) |
| `20261126-231053-play-160096` | the laser bot again | 12 of 13: `no_mk_no_dome` (see below) |
| `20261126-231206-test-playmode-160516` | PlayMode `LaserTests` | 4 of 4 |

OPEN, for the final testing of the model and the gun (the next task):
- The laser bot does not pass reliably with the T70 Guard (13 of 13 twice with the T49 stand-in). In the second run the
  strand hit the bystander 30 times (60 HP, all his health): he burnt to death, the Guard saw it (fear 2), was shocked
  and staggered, his stream ended at 3.8 s, and in step 3 he aimed no more in 15 s, so no stream came. In the first run
  the strand missed the bystander. The strands go where the stream meets the dome, and the T70 holds the rifle
  differently from the stand-in. I did not change the checks or the room.
- His shock line has no voice: `voice_missing national_guard.oh_god_dont_look_at_it`. The barks of the Guard (the group
  "national_guard", from his name) have no recordings yet.

## The cable drop check (2026-11-27)

Bruno: "Yes, fix the test". `soldier_laser_cable_drop` failed in about half the runs.

- The cause: where the dropped rifle came to rest. On his foot or his body, or on the floor with its butt up, the plug stayed
  0.17 to 0.37 m up, 1.1 to 1.3 m under the pack's socket (1.44 m). Then 1.5 m of cable hangs with too little slack to dip
  under its own lower end, and too much to be taut (the check passes a cable that sags under its lower end, lies on his
  floor, or is taut after a drop).
- The fix, in the holds bot only (the game's drop and the check do not change): after `EnemyGun.Drop` the falling gun ignores
  every collider of its holder (`IgnoreOwnBody`: 12 colliders, his capsule and his ragdoll's bones). After the next physics
  step (Drop's push lands there) the bot lays the gun in a set place: on its left side, 0.15 m over the floor, under the
  socket. The slack then lies on the floor.
- New information step `<kind>_drop_rest`: the gun's lowest point, the plug, the cable's lowest joint and the socket over
  his floor.

| Run | The plug | The cable's lowest joint | Result |
|---|---|---|---|
| `20261127-004946-play-211536` | 0.057 m | 0.037 m (on the floor) | pass |
| `20261127-005106-play-212117` | 0.136 m | 0.086 m | pass |
| `20261127-005212-play-212666` | 0.128 m | 0.080 m | pass |
| `20261127-005325-play-213293` | soldier_rifle | | 9 of 9 |

- In the game the same can happen: `EnemyGun.Drop` gives the gun a box collider on the Debris layer, and nothing stops it
  from coming to rest on its holder's foot or body. This task does not change it.
- CLOSED (2026-11-27, see "The low ready in the run, fixed" below): `soldier_laser_walk_arms` failed in 2 of 7 runs of the holds bot this night, with the same numbers each time: in the
  walk's low ready the right forearm goes 5.3 cm into the trunk (the limit 2.7 cm for him). At rest and in the aim it passes.

## The low ready in the walk (2026-11-27): tried, not fixed

Bruno: "Yes, fix the walk". `soldier_laser_walk_arms` fails in about 2 of 7 runs with the same numbers: in the walk's low
ready the right forearm goes 5.3 cm into the trunk (the limit 2.7 cm for him).

- What the logs show: the arms do not move between the rest and the walk (the right wrist 0.05 m ahead of and 0.35 m under
  the shoulder in both). At rest the forearm is only 0.6 cm clear of his belly, and that low ready comes from the old sparse
  fit (about 700 trunk points, before `FitTrunkPoints`). In the walk the trunk moves under the arm.
- The try: `EnemyGunFit.CaptureFitPose` (the trunk's bone turns, places and skin of a frame) and `RequestRestFit` (the low
  ready alone, costed on the frame's pose and on the worst captured pose), with the holds bot's `GB_HOLD_FIT=walk` (his
  standing pose and 12 poses of his run toward her). The fit gave a new low ready (the wrist higher and more forward, cost
  4.30 over 13 poses). It broke the strike (the forearm 4.3 to 13.6 cm in the trunk at the strike); after a strike fit the
  strike passed, but the walk still failed in 2 of 3 runs (6.7 and 6.9 cm). So the captured poses did not catch the phase
  that the check reads.
- Back to the committed data and code (hold_offsets and the two scripts as in e82432af). Check run
  `20261127-011109-play-220438`: 14 of 14 (the walk 0.000 m). The fault was OPEN here; the try's files are kept outside the repo. CLOSED: see the next section.

## The low ready in the run, fixed (2026-11-27)

Bruno: "Yes, try again later". The second try.

- Step 0. With no change, 3 runs of the holds bot gave 14 of 14 or 15 of 15 (runs `20261127-012455-play-226266`,
  `-012805-play-227906`, `-012923-play-228732`). The walk check read 0.000 m each time. But the check reads one frame. A
  new probe in the bot (`LateProbe`, execution order 10000, after every LateUpdate) reads the same depth on every frame of
  his move. In 227906, 8 of 27 frames were over the limit (the deepest 4.1 cm). In 228732, 2 of 17 frames were over (the
  deepest 5.7 cm, in a sprint at 7 m/s). So the fault was in every run. The one reading found it only by chance.
- The frame order is not the cause. The Animator updates in Normal mode, and no script after EnemyGun (30) moves the trunk.
  The bot's coroutine reads the bones of the last frame after its LateUpdate. The proof, run 228732: "the check's reading
  (frame 1721): 0.000 m ... the end of frame 1720 (after every LateUpdate): 0.000 m". The tilt run 257987 shows the same
  match with a depth: 0.020 m in both.
- The cause. The low ready holds the right wrist in a frame of the shoulders that stays level (world up). In a run, and
  more in a sprint to cover, his chest leans ahead 11 to 29 degrees. The chest armour then moves into the forearm, which
  hangs from the shoulder. The first try fitted 12 poses of a plain run toward her (lean up to about 15 degrees), so it
  did not see the sprint.
- The fit over captured poses (the plan of this try) did not work. The poses were captured from the probe at the end of the
  frame, and the fit cleared them (deepest 0.004 over 11 poses, run `20261127-023418-play-253315`). But the new low ready
  broke the strike in the next 2 runs: `strike_arms` 4.8 and 4.9 cm through the trunk, because the strike's way back blends
  from the low ready. The walk frames also showed the left forearm 14 cm deep. That data went back.
- The fix. The low ready leans with his chest (`EnemyGun.PoseArms`, only when the entry has `restTilts`). The frame of the
  shoulders turns about the shoulder line by the chest's lean (`ChestLean`, the spine bone to the neck) past his standing
  lean (`restLeanZero`, 7.3 degrees, measured in run `20261127-024112-play-257234`). Standing, the tilt is about 0, so the
  low ready is the fitted one. The tilt alone brought the worst frame from 5.1 cm to 3.1 cm (run 257987). Then
  `GB_HOLD_FIT=rest` (new: the low ready and the strike together on the standing pose, not the aim) refitted the low ready
  with the 3000 trunk points and the tilt on (run `20261127-024358-play-258551`): Rest cost 1.81, Up 0.66, Down 2.32.
- The data. Only the guard_soldier entry of `hold_offsets.asset` changes: `restAim`, `restWrist`, `restElbow`,
  `restLeftElbow`, `strikeUp`, `strikeDown`, and the new `restTilts: 1` and `restLeanZero: 7.3`. The fit's save wrote the
  two new fields with 0 into every other entry. I took those lines out (0 is the default), so no other entry changes.
- The check is stricter now. `<kind>_walk_frames` fails when any frame of his move goes over the limit (2.7 cm for him).
  Before, the walk check passed on one frame. It applies to every two-hand gun that walks after the aim. soldier_rifle
  passes it.
- `EnemyGunFit.cs` is as before. The walk fit of this try is kept outside the repo.

| Run | What | Result | Walk: frames over / deepest | Strike arms |
|---|---|---|---|---|
| `20261127-024527-play-259200` | holds, soldier_laser | 16 of 16 | 0 of 50 / 0.000 m (run) | 0.000 m |
| `20261127-024614-play-259558` | holds, soldier_laser | 16 of 16 | 0 of 45 / 0.000 m (run) | 0.000 m |
| `20261127-024713-play-259932` | holds, soldier_laser, walk_frames a check | 16 of 16 | 0 of 48 / 0.000 m (run) | 0.000 m |
| `20261127-024827-play-260450` | holds, soldier_laser | 16 of 16 | 0 of 45 / 0.000 m (run) | 0.000 m |
| `20261127-024914-play-260859` | holds, soldier_laser | 16 of 16 | 0 of 36 / 0.000 m (run) | 0.000 m |
| `20261127-025001-play-261373` | holds, soldier_laser | 16 of 16 | 0 of 38 / 0.000 m (sprint to cover, lean up to 26 deg) | 0.000 m |
| `20261127-025057-play-261820` | holds, soldier_rifle | 11 of 11 | 0 of 25 / 0.000 m | 0.000 m |
| `20261127-025138-play-262155` | the Guard bot | 10 of 10 | | |

- The holds bot now has 16 steps for soldier_laser (the new `rest_lean` information and `walk_frames`).
- Stills (run 261373): `~/MEGA/glorified/renders/tests/T70_guard_soldier/game/T70_game_walk_fixed_rest_side.png`, `_rest_front`,
  `_sprint_side`, `_strike_side`. The new low ready holds the rifle a little higher and more ahead, clear of the vest.


## The normal map cleaned (2026-11-27)

Bruno: "the materials still look a bit wonky"; "just take a look at it if materials are assigned correctly?"; "Yes, flatten them".
- The check: each of the four parts has its own material, and the body maps are the final ones (the olive base colour,
  the v2 normal map and map C, the same pixels as the files of the production chat). The import settings are correct.
- Found: 2.0 % of the body normal map pointed into the surface (z < 0), in blobs at the edges of the small UV islands.
  The bake ray hit the wrong surface there.
- The fix: `production/tests/T70_guard_soldier/scripts/clean_normal.py` gives each texel with z under 0.45 the mean of the
  good texels near it (4.3 % of the texels change, none points inward now). Then `guard_t70_radio.blend` got the new map,
  and `tools/guard_t70_glb.py` and `tools/characters.sh guard_soldier` ran again. Only the normal map and the FBX change.
- The effect is small: in a close Cycles render, 0.1 to 0.2 % of the pixels change. The look test (GB_GLOSS_ASSET=1,
  run `20261127-034457-play-20731`, CLEAN) shows W5, H7 and G2. Most of what still looks uneven is in the base colour:
  pieces of the woodland camo and dark smears of the 3D Studio texture on the arms and plates.

## The base colour painted (2026-11-27, night)

Bruno: "Yes, paint them out"; "save this texture first just in case you screw up".
- The backup: `~/MEGA/glorified/renders/tests/T70_guard_soldier/backup_before_paint_20261127/` (the olive base colour, the
  blend, the game glb, the game texture). The old texture is also in git (commit fc593287).
- `production/tests/T70_guard_soldier/scripts/uv_place.py` gives each texel its place on the body. `paint_out.py` then:
  fills the bake holes (1.9 % of the body, pure black), gives the olive parts one olive tint (15 % of their own stays),
  halves the baked light and shadow (the fine detail stays) and takes the coloured speckle out of the dark parts.
  It keeps the head (the helmet camo, the faceplate, the hood), the boots, the plastic parts of map C, the black suit and
  the matte black of the hood and the tubes.
- The file: `final_paint/guard_t70_painted.blend` and `final_paint/guard_t70_game_unity.glb`. `tools/characters.sh`
  now reads the final_paint glb. Only the base colour and the FBX change.
- The look test (GB_GLOSS_ASSET=1, run `20261127-040235-play-26452`): CLEAN. The camo pieces on the arms and the
  shoulders are gone. The uneven shading that stays comes from the shape of the 3D Studio mesh.
