# The sweep of 2026-11-20: progress of the game jobs

Source: `~/MEGA/glorified/production/sweep_2026-11-20.md`, section 1. Round 295 (Bruno): Act1.unity holds the whole level.
One line for each sweep item. A new agent continues from the first item that is not done.
Start: HEAD 89dbfac. Never push. Another session owns the uncommitted Choke and Ragdoll files: never stage them.

| # | Item | State | Commit or reason |
|---|---|---|---|
| 1 | The whole level in Act1.unity (floor 1, U1, B1, B2, X1, R1 to R3), slice scenes, the walk bot, the map | done | 3f50d00 (the level, Act1_Ward.unity, the walk of the whole level, the map). Two walk faults fixed in the group D build |
| 2 | The W16 trap | done | e5b6ea5 (checkpoint by the coordinator) and the group D commit after it (Act1Tests 10/10, runs/20261120-203117-test-playmode-148180). Act1Tests TheColdTrap passes (8 of 8 sleepers and the hybrid wake, the valve stops the blast). KNOWN: in the test a sleeper walked only 0.13 m in 1.5 s (check its path from the pod niche); the copy slides off its cart to the floor in the first seconds (the trap waits 3 s for it to settle) |
| 3 | The fetch quest and the fuse room | done | Same commits. PROPOSED rooms: Tuccia G4, Puritas G12, the Veiled Christ G3 (behind the fuse door), Modesty W16; the fuse room G16. Act1Tests TheFetch passes |
| 4 | Wire the 25 picked T50 sounds | done | b23c0d9. The W16 and fuse-room keys are used by group D |
| 5 | The building's hand | built (PROPOSED details), group E | `Story/BuildingHand`: 20 s in a room of the main way (Act1Playthrough.Way): a lamp over the door to the next unseen room of the way flickers with light_buzz; a turn from the way into a side room: vent_swell; 25 s in a side room: vent_swell and its lamps turn 40 % to a cold blue, back when she leaves. Nothing blocks. Act1Tests TheBuildingsHand_* |
| 6 | The ghost barks and Lucy's head turn | built (PROPOSED), group E | The "talks to Ghost" barks were wired in round 133 (CivilianBrain). New: `Player/GhostName`: the first line she hears that names Ghost stops her 1.2 s and turns her head to the speaker (70 degrees at most), once a game (flag heard_ghost). GhostNameTests |
| 7 | Flanking by order | built (PROPOSED details), group E | `FireTeam.OrderFlank`: at each bound, with 3 or more alive and her in sight, the holders fix her front and the team orders the flanker of the moving element nearest a side to it (`FlankBoard.Order`; the flanker who held that side takes another: the pinch). No call yet: the words wait on the writer. A man on the move picks his spot again at the order (SoldierBrain.FlankOrdered). DemoTests TheFireteam_OrdersAFlank_*: 8 orders in 30 s in G2; Soldier_Pair1_B swings from 40 to 17 degrees off his side; Soldier_Pair2_B, sent to her left (the north wall of G2 is near), does not move closer |
| 8 | The coda organ, 3 takes | done (takes for Bruno to pick) | RFab prod, Lyria 3 Pro, plain feel words: ~/MEGA/glorified/renders/tests/T44_music/coda_organ_r295/organ_a, _b, _c (about 172 s each). Cost 25,200 tokens ($0.50). Not in the game: Bruno picks |
| 9 | Signs and logs with no code | done | 3f50d00 (L12 shows the bulletin's middle band: a stand-in) |
| 10 | The Machina Ex Deus cabinet in R1 | done | 3f50d00; moved west of the entry in the group D build (it blocked the R2 door) |
| 11 | The pod gun buzz and laser | done, group E | The buzz: be38e63 (round 299). The laser: `DummyShooter.LaserStart` is the gun's "laser" point when it has one (EnemyGun binds it). DiningHallTests checks it |
| 12 | The grenade models W8a, W9a | done | b23c0d9 |
| 13 | The hall weapon sound set in G18 and G2 | done, group E | `Room.IsHall` (the flag, or the id in Room.HallRooms: G18, G2); `ShotEffects` hall clips (Weapons/Hall); the shots, the melee hits and the blast pick the hall set in a hall room. ShotSoundTests TheHallSet_* |
| 14 | The flag uniform_worn | done (bulletin) | b23c0d9. The TV text N1b does not read it yet; L12 shows the middle band (stand-in) |
| 15 | The when column and a personality column of death_lines.csv | done (code) | b23c0d9. The CSV column itself is the writer's |
| 16 | The guard radio line | done | b23c0d9 |
| 17 | The time on the save machine LED face | done | b23c0d9 (the clock), the scene in the group A/B commit. The time shown is the play time (PROPOSED) |
| 18 | The sounds not made (RFab) | done (takes for Bruno to pick) | RFab prod sfx: ~/MEGA/glorified/renders/tests/T50_sfx/takes/sweep_r295/ (x1_rain_1, car_fob_chirp_1 and _2, r2_shutter_1 and _2, r3_barrier_1 and _2, r3_wind_1, cs07b_blow_1 and _2, and cs07b_f4_mix_1 and _2: three ticks of cs07b_f2 and the blow). Cost 7,200 tokens ($0.14). Not wired: Bruno picks, then each needs its key |
| 19 | Remove the flag feed_unlocked | checked, no change | L19 raises no flag since round 118; feed_unlocked is still the one unlock flag of the Hold (L36, FirstFeed): removing it breaks the feed |
| 20 | The new-room candidates map | done | renders/game_design/act1_map_v3_candidates.png (game/act1_map_v3.py --candidates) |
| 21 | The manifest rows and totals | done | production/level_manifest.tsv and LEVEL_MANIFEST.md for groups A to D and round 297 (production/kit/manifest_sync.py): 505 PLACED, 192 PLACEHOLDER, 41 MISSING |
| 297 | Round 297: the softlock restore point is the H1 frame, the gurney back in H4 | done | Same commits. Act1Tests TheSoftlock passes: 4 presses free her |
| 296 | Round 296: the map draws H2b and H3b and the gurney in H4; W16 trap log = L40 (DEMO_PLAN §8) | map done in group A | |

RFab prod spend in this run: 32,400 tokens ($0.65) of the 100,000 budget (item 18: 7,200; item 8: 25,200).

Known after the group D commit (for the next agent):
- The whole walk (runs/20261120-195712-play-134491): 125 of 127 legs. R2 to R3 has no NavMesh path at the doorway (NavProbe
  `Act1Audit.NavProbe`: the path stops at x 87); G2 to G16 is partial (the riser crates by design; the walk goes 0.8 m in).
- U1_11 and U1_12: half of each frame is a wall under the lens (a cell camera pose of the greybox 180 pass).
- The W16 copy slides off its cart to the floor in the first seconds; the trap waits 3 s (ColdTrap.SettleSeconds).
- A sleeper walked 0.13 m in 1.5 s in the test: check its path out of the pod niche.

Group E (this run), the faults of the whole level (item 1):
- R2 to R3: the doorway is open at play (Act1Tests EveryDoorway_HasANavMeshPath: 114 legs, the shutter and the barrier
  raised, the wall of B1 open, 0 failures). The editor probe saw no path because the shutter's carving obstacle stays in
  the edit-mode NavMesh. Two safety changes: RoomKit.BakeNavMesh turns off the colliders of an ignoreFromBuild leaf while
  it bakes, and BakeAllProbes bakes the NavMesh again in its fresh session.
- U1_11, U1_12 (and U1_07): the frame rule (DemoRoom.FrameRule, U1 only): a pose whose frame a near wall fills
  (CameraCoverage.WallFill, grazing faces nearer than 2 m, a fifth of the frame or more) loses to a clean pose; the cell
  cameras of U1 are framed again after every shared wall stands (DemoRoom.Reframe), the 180 pass and the coverage rule
  then run as before (Cam_U1_add1 added for one point). Act1Tests TheFrameRule_NoNearWallFillsAFrameOfU1.
- W16 copy: the solid of the built statue (Act1Art.Colliders, 1.6 m high) filled the copy's place: the physics pushed
  the copy off the cart at the load. The solid now stops under the cart's top. Act1Tests TheColdTrap_TheCopyStaysOnItsCart_*:
  0.000 m in 4 s.
- The sleeper: with her in W16 every sleeper has a full path and walks (1.3 to 2.9 m in 2 s, or is already at her). The
  0.13 m of the old test: Lucy was in H1, the blast closed the door, so the sleeper stood at the end of its path. No fault.

After group E (commits 5a9a39c, d34cfda, baf64e8):
- The whole walk: runs/20261120-220846-play-41419: 127 of 127 legs, 1195 m, PASS.
- Sheets: renders/game/act1_slice/r295/sectorC_brain/ (U1), carpark_coda/ (R2, R3), w16_trap/ (W16).
- NOT FIXED: U1_11 and U1_12. The frame rule moved them (DemoRoom.Reframe) and its test passes, but the shots still show a
  dark band across the frame, and the floor of the next rooms past it: the lens looks down on the TOP of the wall. WallFill
  counts only standing faces (|normal.y| < 0.35), so a wall top does not count. Next step: in CameraCoverage.WallFill also
  count a hit on a face that is not the room's floor (a hit above the floor height plus 0.3 m, or a hit outside the room
  rect), then BuildAll, BakeAllProbes, Act1Tests, the walk, and the sheet again. Also check why NoCamera_SeesAnotherRoom
  passes while the shot shows the next room (the shot may come from a shot point that differs from the camera).

Round 300 frame-rule job (Bruno: "Yes, all rooms"), step 1, partial (this commit):
- The cause of U1_11 and U1_12: each lens stood 0.2 m from the wall of G8, nearer than the near clip plane of the game camera
  (0.3 m). The camera cut the wall away and showed G8 behind it. RoomSight now sees through a solid in front of the near
  plane (RoomSight.NearClip), so NoCamera_SeesAnotherRoom fails on such a camera: it failed on U1_11 (720 rays to G8) and
  U1_12 (1108 rays) before the fix (runs/20261120-223542-test-playmode-46493).
- The frame measure is CameraCoverage.FrameFill: a ray counts when its first solid is nearer than 2 m and is not the room's
  floor (a wall top counts), or is in front of the near plane. DemoRoom.CleanFrame uses it.
- After the rebuild (runs/20261120-224430-test-playmode-48811): U1 has no sight gap; U1_11 19 %, U1_12 10 %; 180 rule 0 flips;
  coverage 0 of 18015 points out. STILL FAILING: TheFrameRule on Cam_U1_05 (25 %) and Cam_U1_add0 (37 %, a corner), and
  NoCamera_SeesAnotherRoom on 25 cameras of other rooms (the near-plane leak: G10_00, G10_01, G16_00, G17b_01, G3_01,
  G5_00, G9b_00, H3_00, H3b_00, H6_00, H7_00, H7_02, H8_00, S1_00, S1_01, W11_01, W12_00, W13_00, W2_00, W3_00, W4_01,
  W8_00, W8_01, W8_03, W8_04). The stills: runs/stills/U1.
- Next steps:
  1. DemoRoom.Reframe runs before the art; run it again after Act1Art.SolidProps (the art adds props), and let
     Act1Cameras.BestPose skip an unclean pose for an added camera (U1_add0).
  2. Turn the rule on for all rooms (DemoRoom.FrameRule: every lower room; for floor 2 the greybox cameras of
     Act1Cameras.Apply need a reframe pass too, they are not cell cameras). Start with G10_00, G3_01, G9b_00, G16_00. List
     every camera that moves (the [FrameRule] reframed lines of the build log).
  3. A lens nearer to a wall than the near plane: also an inset of at least 0.35 m from every solid (or a near plane of 0.1 m
     on the game camera: ask first, it changes the depth precision).
  4. BuildAll, BakeAllProbes, Act1Tests in two parts, the walk, the sheets of the changed rooms.
- Do not stage Assets/_Game/Art/Rooms/B1/Growth/ (the growth agent, round 301).

Round 300 frame-rule job, steps 1 to 3 (second agent), and round 302 (Bruno: "Yes, to 0.1 m"):
- Near clip 0.1 m: `FixedCamera.NearClip`. The director sets it on the camera it drives (Start and each cut), so every fixed-camera
  scene gets it in play, also Demo.unity and the test scenes that were built before. MenuLoopSetup.EnsureCamera sets it on a new
  build (Act1.unity, Act1_Ward.unity). RoomSight.NearClip = FixedCamera.NearClip. Test: Act1Tests.TheGameCamera_HasANearClipOf10cm.
- Lens clearance 0.35 m: `CameraCoverage.LensClear` (no solid within 0.35 m, and no solid in front of the near plane on a 17 x 17
  grid; a door leaf does not count). Placement: DemoRoom.Search (cell cameras, with the frame rule), Act1Cameras.BestPose (added
  cameras), Act1Cameras.ClearLenses (pushes a lens out; it keeps the push only if the camera keeps all its floor points).
  Test: Act1Tests.EveryLens_StandsClearOfEverySolid.
- The frame rule on every room of both floors (DemoRoom.FrameRule = all ids, Act1World). Floor 1: after the props (SolidProps):
  ClearLenses, DemoRoom.Reframe (cells), Act1Cameras.Reframe (the nearest clean pose, yaw kept, 3 m, pitch 20, lens), the
  coverage, the 180 pass, FixFlips. Floor 2: ClearLenses, Reframe, coverage, FixFlips (the 180 rule on non-cell cameras), coverage,
  FixFlips. Added cameras skip an unclean pose (BestPose; then the inside of the room too). Search ranks clean first, then flips.
  Test: Act1Tests.TheFrameRule_NoNearWallFillsAnyFrame (every camera, both floors). The build logs each move as [FrameMove].
- Fixes found on the way: the H4 booth parts (Booth_Glass_*, Booth_Door, Booth_Console, Booth_Monitors) took the R3 toll booth
  model by the prefix search (Act1Art: "Booth_" maps to no model now; its 3 m box filled Cam_H4_02). Added cameras got the same
  name in a second coverage call (Cam_G13_add0 twice): the name now skips a name in use.
- Audit: tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Audit.Frames (camera_poses.tsv: pose, fill, near cut, solids near);
  GB_CAMS=<names> ... Act1Audit.FrameHits (what the frame rays hit). Before (HEAD 597eb72 scene): 238 cameras, 66 fill 20 % or
  more, 107 with a solid within 0.35 m (runs/20261120-225849-exec-51164/camera_poses.tsv).
- More fixes: the flip pass FixFlips (floor 1, floor 2, then the whole level last; every door leaf out, the zones live at the start of
  play); an added zone takes a priority over every zone it overlaps (two priority-3 zones gave the editor and play different
  cameras: G2_add1 lost 16 points in play); the G9b rack Rack_N at its import size (at 2.2 m it was 1.94 m square, and the way to
  the G19 fire door was a niche no clean frame reaches).
- Results (build runs/20261121-003816-exec-79323, probes runs/20261121-004624-exec-82568): Act1Tests part A 10/10
  (runs/20261121-005224-test-playmode-84903), part B 6/6 (runs/20261121-013413-test-playmode-99236; one run before it failed
  TheColdTrap_TheCopyStaysOnItsCart_EverySleeperWalksAtHer with 3 PathPartial sleepers while another session compiled
  SlapPlaythrough.cs with errors, runs/20261121-010417-test-playmode-89307), CharacterImportTests 56/56
  (runs/20261121-011033-test-editmode-91733), the walk 127/127 legs, 1078 m (runs/20261121-011422-play-93684).
- After: 270 cameras, 0 fill 20 % or more, 0 within 0.35 m of a solid, 0 near-plane cuts (runs/20261121-013906-exec-100516).
  The move list: devlog-notes/2026-11-21_r300_camera_moves.tsv (159 moved, 38 new, 6 gone, old and new pose and fill).
- Sheets: ~/MEGA/glorified/renders/game/act1_slice/r300/{floor2_hospital,floor2_ward,floor1_public,sectorC}/.
- NOT DONE (the sheets, by eye; the test passes): frames where a wall 2 to 4 m from the lens still crosses a large part of the
  frame: W14_00 and W14_01 (a wedge at the bottom left), W2_02 (a brown wall top left), W4_01 (a white wall on the left), W8_02,
  W8_03, W8_04 (a dark wall wedge on the left), S1_01 (the stair wall, left 40 %), U1_06 (a dark wall on the left third). In U1
  the plastic sheets fill parts of U1_11, U1_13, U1_14 (they have no collider, so FrameFill does not see them).
  Next step: a second measure for the far part of the rule: a ray whose first solid is a standing face (|normal.y| < 0.35) nearer
  than 4 m and grazing (|dot(ray, normal)| < 0.42) counts; also count the sheets (a renderer bounds test, not a collider). Then
  BuildAll, BakeAllProbes, the tests, the walk, and the sheets again. Check floor1_public_sheet.jpg (not looked at in full yet).
- Z-fighting check (round 302, near 0.1 m, far 1000 m): see the report of this job.
- Floor 1 by eye (floor1_public_sheet.jpg, thumbnails): a near column or wall still crosses much of G14_00, G2_06, G18_nave (the
  left column), G15_03, G15_04 (stall walls), G17_03, G17_04, G9b_00, G9b_add0 (the racks), and several G5 frames (columns).
- Z-fighting (near 0.1 m): none seen in G18_nave at full size (the far terrazzo, the wall bands) or in the sheets. Not every frame
  was checked at full size.

Round 300 frame-rule job, step 4 (third agent): the far part of the rule.
- The measure (CameraCoverage.FrameFill, one 12 x 7 grid): a ray counts when its first thing is (a) nearer than 2 m and not the
  floor, or in front of the near plane (as before); (b) a standing face nearer than FarNear 4 m that the ray grazes (|cos| < FarGrazing
  0.5); (c) a standing face nearer than FreeNear 5 m that stands free in the room (the room's floor goes on 0.6 m behind it: a
  column, a rack, a stall wall) or is a prop 0.2 m or more off the walls (a sheet, a planter). Limit: under 20 % (PROPOSED).
- The sight proxies (CameraCoverage.MakeSightProxies): a mesh collider on layer 30 for each drawn mesh of a room (never saved), so the
  rule meets the plastic sheets, the W14 roof ribs and the other meshes with no collider. RoomSight.SolidMask leaves out layer 30.
  The calibration (Act1Audit.FrameCalib, runs/20261121-015751-exec-107429/frame_calib.tsv): bounds of collider-less props were too
  coarse (the W14 ribs are 6 m arcs round the lens), so the proxies use the meshes.
- The test moved to edit mode: Act1FrameRuleTests.TheFrameRule_NoNearWallOrThingFillsAnyFrame (in play a static batch hides the meshes:
  740 proxies in play, 4363 on the scene file). Act1Tests part A has 9 tests now.
- Before any camera move (runs/20261121-021200-test-editmode-111467): 144 of 269 cameras fail; 19 of the 21 frames of the lead's list
  fail (W14_00 25 %, W14_01 21 %, W2_02 26 %, W4_01 33 %, W8_02 35 %, W8_03 31 %, W8_04 26 %, S1_01 27 %, U1_06 21 %, U1_11 30 %,
  U1_13 38 %, U1_14 49 %, G14_00 20 %, G18_nave 21 %, G15_04 33 %, G17_03 67 %, G17_04 56 %, G9b_00 30 %, G9b_add0 25 %).
  G2_06 and G15_03 pass the measure: they are for the eye check.
- The search: Act1Cameras.Reframe also turns the camera (yaw within 30 degrees). FrameFill stops early (stopAt) in a search.
- New tools: Act1Stills.All (every room camera, 960 x 540, runs/stills/all; GB_ROOMS limits it), Act1Audit.FrameHits with the proxies.
- Build 1 (runs/20261121-021304-exec-112382; rule (a) to (c), limit 20 %): 198 moves; 6 cameras with no clean pose (G4_candles,
  G5_11, G5_21, H4_04, W3_00, W17_00). By eye (Act1Stills.All) the 20 % limit let through W14_00 (the blue side wall), G15_03,
  G15_04 (the stall walls), G9b_add0, U1_11, U1_14 (the sheets), G14_00, G2_06: they measured 13 % to 19 %.
- Calibration on that scene (runs/2026112*-exec-*/frame_calib.tsv, sets s0 / s2.5 / s3): a fourth clause (d) any standing face nearer
  than StandNear 2.5 m. The limit is now 15 % (DemoRoom.FrameRuleLimit), the search keeps 3 % under it (Act1Cameras.FrameMargin).
- A camera with no clean pose near it: a second search turns it any way (45-degree steps) and keeps 40 % of its points; the coverage
  rule adds a camera for the rest.
- The final rule of this commit: (a) to (d), limit 15 %. On the scene of b3b336b (not rebuilt in this commit) the edit mode test
  FAILS on purpose: 182 of 269 cameras, and all 21 frames of the lead's list (runs/20261121-031105-test-editmode-132357: W14_00 37 %,
  W14_01 21 %, W2_02 37 %, W4_01 33 %, W8_02 35 %, W8_03 31 %, W8_04 36 %, S1_01 51 %, U1_06 32 %, U1_11 35 %, U1_13 52 %,
  U1_14 60 %, G14_00 20 %, G2_06 17 %, G18_nave 21 %, G15_03 33 %, G15_04 33 %, G17_03 67 %, G17_04 56 %, G9b_00 30 %, G9b_add0 29 %).
- Build 2 with this code (runs/20261121-023634-exec-122972; NOT committed, the scene went back to HEAD): 226 + 137 moves, about 80
  added cameras, and 7 cameras with no clean pose: G4_candles 55 %, G6_00 57 %, G6_07 24 %, G6_08 61 %, H4_04 70 %, S1_00 51 %,
  W3_00 77 %. By eye (Act1Stills.All, GB_ROOMS=G4,G6,H4,S1,W3) the G6 toilet frames turned into odd views out of a stall, S1_00 has
  the ceiling lamp and the wall in front. W3_00 looks fair by eye at 77 %: check what its rays hit (FrameHits; a glass pane?).
- NEXT (step 2 to 5 of the lead's job):
  1. W3_00: GB_CAMS=Cam_W3_00 tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Audit.FrameHits. If glass counts, leave glass
     (render queue 3000 and no collider) out of MakeSightProxies, or keep it only for props.
  2. Small rooms (G6 toilets, S1 stair, H4 booth): the search has no clean pose within 3 m. Let a camera stand outside a small room,
     in the doorway of the next room, looking in (the inside test of Reframe), or give these rooms a higher limit; ask the lead.
  3. Cap the added cameras: about 80 is many cuts. Check the 180 rule (Act1Tests part A NoCut_) on the build-2 scene.
  4. BuildAll, BakeAllProbes, Act1Tests part A (now 9 tests: TheFrameRule_ moved to edit mode) and part B, CharacterImportTests,
     Act1FrameRuleTests (editmode), the walk, the sheets to r300b.

Round 300 frame-rule job, steps 2 to 5 (fourth and fifth agents), COMMITTED with the fifth agent's fixes below:
- Glass and the mirror's double are out of the measure (CameraCoverage.SeeThrough, MakeSightProxies skips MirrorDouble copies, FrameFill
  passes see-through colliders). Cam_W3_00 was 77 % from the W4 mirror double (hidden in play while she is in W3): now 20 %. H4_04: 70 to 39 %.
- Limits (PROPOSED): DemoRoom.LimitOf: small rooms 35 % (G6 by name; a narrow side under 3.05 m: S1, W2, W5, HT, B2); the five foreground
  shots of DemoForeground 60 % (G4_candles 55 % at its design pose). The test logs each camera on a higher limit.
- Coverage: zone patches before a new camera (Patch, Merge, PatchAcross), a cap of 2 added cameras per room (MaxAdded; soft: G5, G18, G2, W8
  still go over), a deep pose search, a last patch-only pass, then a 180 pass that keeps every point (FixFlips keepAll).
- Chain 4 (runs/20261121-042719-exec-153814): frame test PASS, part A 7/9: 4 floor points out (W14 -10.4,9.6 and -1.1,9.5; G5 26.5,-33.5) and
  3 flipping cuts from cameras the last pass added (fixed in chain 5 by patch-only). Chain 5 runs now (scratchpad chain5_5.out).
- NEXT: read chain 5; if part A passes: BakeAllProbes, part B, CharacterImportTests, the walk, the sheets to r300b, the eye check (W2 at 30-35 %,
  G6), the move list (scratchpad moves_tsv.py, poses_head.tsv vs a new Frames run), commit by path.
- Chain 5 (build runs/20261121-045129-exec-156223, patch-only last pass): frame test PASS (runs/20261121-051032-test-editmode-157581);
  part A 7/9 (runs/20261121-051101-test-playmode-157932): NoCut fails on Cam_G18_add3 | Cam_G18_entry (6 steps), and 8 floor points out.
  G18 is the hard room (5 added cameras, over the cap). Next try: let the G18 added cameras keep the turn of G18_entry (BestPose want), or
  give G18 a hand-placed camera; then read the "no pose frames (... least fill ...)" lines of the chain 5 build log for the W14 corners.

Round 300 frame-rule job, the fixes for part A (fifth agent):
- The causes. G18: in the last coverage pass, Merge turned Cam_G18_add3 from yaw 336 to 66, and its cuts with Cam_G18_entry and
  Cam_G18_north_aisle flipped; no pass after it could fix them. W14: Reframe moved the grid cameras 0.25 m off the south wall, so
  the floor at the foot of that wall fell under the frame; the one-way grid (north, 25 degrees) had no clean new pose for it, and the
  last pass kept the two points (9 m apart) in one box. G5: the SE corner lost points to a 180 move of floor 1 ("again", 25 to 23
  points); the two NW points are inside the lift car, and its shut door hides them from every G5 camera.
- The fixes (Act1Cameras): FlipsNow counts the flipping cut steps of the whole level (the door leaves out, the live zones, as FixFlips).
  Patch, PatchAcross and Merge undo a change that makes this count go up. Nudge: the camera that had the points moves up to 0.75 m,
  turns up to 10 degrees and tilts up to 15 degrees, keeps every point it framed, the frame rule (with the margin) and its lens, and
  makes no new flip (in the cap branch and when no new pose frames a box). The last pass splits a box of points far apart, and for a
  small box it gives the box alone to a camera of the next room (PatchAcross with no reach): the lift car of G5 goes to Cam_G13b_03
  (fill 0 %), which sees in through the west spoke.
- Results (build runs/20261121-054808-exec-162295, probes runs/20261121-061056-exec-164481): Act1Tests part A 9/9
  (runs/20261121-060805-test-playmode-164016), part B 6/6 (runs/20261121-061239-test-playmode-164920), CharacterImportTests 56/56
  (runs/20261121-061448-test-editmode-165315), Act1FrameRuleTests 1/1, 291 cameras, worst fill 55 % (runs/20261121-061517-test-editmode-165614),
  the walk 127/127 legs, 1077 m (runs/20261121-061608-play-166219). Poses: runs/20261121-061545-exec-165923/camera_poses.tsv.
- The move list (HEAD poses to now): devlog-notes/2026-11-21_r300_camera_moves.tsv (188 moved, 33 new, 11 gone). 44 added cameras;
  G5 and G18 have 6 each (cap 2, soft). Sheets: ~/MEGA/glorified/renders/game/act1_slice/r300b/{floor2_hospital,floor2_ward,floor1_public,sectorC}/.
- By eye (to do next): G18_add4 looks almost straight down, Lucy cut at the frame edge; G18_entry has a near wall on its left third;
  G6_01, G6_07, G6_08 show the stall walls over a third of the frame; W2_02 a brown room top left, W2_04 a top-down view; many G5
  frames have a near column on one side. Fewer added cameras in G5 and G18 is open work. The lift car: check if she can walk into it
  from the west spoke with its door shut (Cam_G13b_03 sees in).
- OPEN (PROPOSED, Bruno decides): the small-room limit 35 % (G6, S1, W2, W5, HT, B2) and the 60 % limit of the five foreground shots
  (G4_candles, W14_low, G3_wall, W9_lamp, G10_cake).
