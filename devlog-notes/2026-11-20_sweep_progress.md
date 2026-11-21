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
| 8 | The coda organ, 3 takes | done (takes for Bruno to pick) | RFab prod, Lyria 3 Pro, plain feel words: ~/MEGA/glorified/renders/T44_music/coda_organ_r295/organ_a, _b, _c (about 172 s each). Cost 25,200 tokens ($0.50). Not in the game: Bruno picks |
| 9 | Signs and logs with no code | done | 3f50d00 (L12 shows the bulletin's middle band: a stand-in) |
| 10 | The Machina Ex Deus cabinet in R1 | done | 3f50d00; moved west of the entry in the group D build (it blocked the R2 door) |
| 11 | The pod gun buzz and laser | done, group E | The buzz: be38e63 (round 299). The laser: `DummyShooter.LaserStart` is the gun's "laser" point when it has one (EnemyGun binds it). DiningHallTests checks it |
| 12 | The grenade models W8a, W9a | done | b23c0d9 |
| 13 | The hall weapon sound set in G18 and G2 | done, group E | `Room.IsHall` (the flag, or the id in Room.HallRooms: G18, G2); `ShotEffects` hall clips (Weapons/Hall); the shots, the melee hits and the blast pick the hall set in a hall room. ShotSoundTests TheHallSet_* |
| 14 | The flag uniform_worn | done (bulletin) | b23c0d9. The TV text N1b does not read it yet; L12 shows the middle band (stand-in) |
| 15 | The when column and a personality column of death_lines.csv | done (code) | b23c0d9. The CSV column itself is the writer's |
| 16 | The guard radio line | done | b23c0d9 |
| 17 | The time on the save machine LED face | done | b23c0d9 (the clock), the scene in the group A/B commit. The time shown is the play time (PROPOSED) |
| 18 | The sounds not made (RFab) | done (takes for Bruno to pick) | RFab prod sfx: ~/MEGA/glorified/renders/T50_sfx/takes/sweep_r295/ (x1_rain_1, car_fob_chirp_1 and _2, r2_shutter_1 and _2, r3_barrier_1 and _2, r3_wind_1, cs07b_blow_1 and _2, and cs07b_f4_mix_1 and _2: three ticks of cs07b_f2 and the blow). Cost 7,200 tokens ($0.14). Not wired: Bruno picks, then each needs its key |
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
