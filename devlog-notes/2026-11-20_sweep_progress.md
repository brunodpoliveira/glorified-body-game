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
| 5 | The building's hand | not started | No time left in this run. The sounds light_buzz and vent_swell are in the game (b23c0d9) |
| 6 | The ghost barks and Lucy's head turn | not started | No time left in this run |
| 7 | Flanking by order | not started | No time left in this run (FlankBoard.cs exists: check it first) |
| 8 | The coda organ, 3 takes | done (takes for Bruno to pick) | RFab prod, Lyria 3 Pro, plain feel words: ~/MEGA/glorified/renders/T44_music/coda_organ_r295/organ_a, _b, _c (about 172 s each). Cost 25,200 tokens ($0.50). Not in the game: Bruno picks |
| 9 | Signs and logs with no code | done | 3f50d00 (L12 shows the bulletin's middle band: a stand-in) |
| 10 | The Machina Ex Deus cabinet in R1 | done | 3f50d00; moved west of the entry in the group D build (it blocked the R2 door) |
| 11 | The pod gun buzz and laser | the buzz: a separate agent; the laser: blocked | The buzz sound needs RFab prod (as item 8). The laser start is in EnemyGun.cs, the other session's uncommitted file |
| 12 | The grenade models W8a, W9a | done | b23c0d9 |
| 13 | The hall weapon sound set in G18 and G2 | blocked | The shot clip pick is in EnemyGun.cs (the other session's uncommitted file). The hall set is in Audio/Weapons/Hall |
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
