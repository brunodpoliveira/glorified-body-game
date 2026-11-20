# The sweep of 2026-11-20: progress of the game jobs

Source: `~/MEGA/glorified/production/sweep_2026-11-20.md`, section 1. Round 295 (Bruno): Act1.unity holds the whole level.
One line for each sweep item. A new agent continues from the first item that is not done.
Start: HEAD 89dbfac. Never push. Another session owns the uncommitted Choke and Ragdoll files: never stage them.

| # | Item | State | Commit or reason |
|---|---|---|---|
| 1 | The whole level in Act1.unity (floor 1, U1, B1, B2, X1, R1 to R3), slice scenes, the walk bot, the map | done | 3f50d00 (the level, Act1_Ward.unity, the walk of the whole level, the map). Two walk faults fixed in the group D build |
| 2 | The W16 trap | in progress | Code applied (ColdTrap, Sleeper, Act1Trap); build and tests running |
| 3 | The fetch quest and the fuse room | in progress | Code applied (Act1Trap.Fetch, FuseLock, G16 fuse room, the G3 fuse door) |
| 4 | Wire the 25 picked T50 sounds | done | b23c0d9. The W16 and fuse-room keys are used by group D |
| 5 | The building's hand | not started | No time left in this run. The sounds light_buzz and vent_swell are in the game (b23c0d9) |
| 6 | The ghost barks and Lucy's head turn | not started | No time left in this run |
| 7 | Flanking by order | not started | No time left in this run (FlankBoard.cs exists: check it first) |
| 8 | The coda organ, 3 takes | waiting on the prod key | The local RFab (localhost:3000) is down; Bruno's rule: use prod (api.rfab.ai) with RFAB_API_KEY, not set in this shell yet. 0 tokens |
| 9 | Signs and logs with no code | done | 3f50d00 (L12 shows the bulletin's middle band: a stand-in) |
| 10 | The Machina Ex Deus cabinet in R1 | done | 3f50d00; moved west of the entry in the group D build (it blocked the R2 door) |
| 11 | The pod gun buzz and laser | the buzz: a separate agent; the laser: blocked | The buzz sound needs RFab prod (as item 8). The laser start is in EnemyGun.cs, the other session's uncommitted file |
| 12 | The grenade models W8a, W9a | done | b23c0d9 |
| 13 | The hall weapon sound set in G18 and G2 | blocked | The shot clip pick is in EnemyGun.cs (the other session's uncommitted file). The hall set is in Audio/Weapons/Hall |
| 14 | The flag uniform_worn | done (bulletin) | b23c0d9. The TV text N1b does not read it yet; L12 shows the middle band (stand-in) |
| 15 | The when column and a personality column of death_lines.csv | done (code) | b23c0d9. The CSV column itself is the writer's |
| 16 | The guard radio line | done | b23c0d9 |
| 17 | The time on the save machine LED face | done | b23c0d9 (the clock), the scene in the group A/B commit. The time shown is the play time (PROPOSED) |
| 18 | The sounds not made (RFab) | waiting on the prod key | As item 8. 0 tokens |
| 19 | Remove the flag feed_unlocked | checked, no change | L19 raises no flag since round 118; feed_unlocked is still the one unlock flag of the Hold (L36, FirstFeed): removing it breaks the feed |
| 20 | The new-room candidates map | done | renders/game_design/act1_map_v3_candidates.png (game/act1_map_v3.py --candidates) |
| 21 | The manifest rows and totals | in progress | Groups A, B, C done (production/kit/manifest_sync.py); D next |
| 297 | Round 297: the softlock restore point is the H1 frame (strapped in a hurry, a few presses free her), the gurney back in H4; the card cutscene_hold_gurney_lost stays | in progress | Code applied (UprightRestraint.Restrap, LostProp.restrapIn, DemoHold.Wire); test in Act1Tests |
| 296 | Round 296: the map draws H2b and H3b and the gurney in H4; W16 trap log = L40 (DEMO_PLAN §8) | map done in group A | |
