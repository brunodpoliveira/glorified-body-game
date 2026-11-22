# Act1 faults found by the Demo tests on Act1 (2026-11-21)

The Demo tests now run on Act1 (the Demo scene is retired). They found these faults in Act1. The tests stay red.
Nothing is fixed yet. The fix job runs after Bruno's manual test. Each fix needs a builder change, then BuildAll
and BakeAllProbes (or only BakeAllProbes, for a NavMesh that only needs a fresh bake).

Runs: runs/20261121-210714-test-playmode-474661 (FloorplanV2, W15 and W16),
runs/20261121-211413-test-playmode-477677 (DemoTests, the full class),
runs/20261121-214746-test-playmode-495798 (the 13 failures again, with logs).

| # | Test | Fault | Evidence |
|---|---|---|---|
| 1 | FloorplanV2Tests | No NavMesh way into W16 | From the W11 doorway, 2 of 252 floor points are reached. The west part is cut off, for example (-4.3, -24.8). |
| 2 | FloorplanV2Tests | No NavMesh way into the east end of W15 | From the doorway (25.2, 12.75), 48 of 90 points are reached. Not reached: x 30 to 31.3, z 9.8 to 12.3. |
| 3 | DemoTests.TheWorld, Act1Tests part A | 1 of 17,278 floor points out of frame | (40, -46.6) for Cam_G5_add5. Probably the Modesty statue capsule in G5. |
| 4 | DemoTests.EveryExit | 21 of 125 exits not in view of their cameras | G17b-G19, W12-S1, W13-W12, H7-H6, W14-W6, H3-H5, W11-W16, W11-W17, H2-H2b, G9b-G9, G9b-G19, H6-H7, H9-H8, W5-W2, W5-W9, G4-G2, W8-W7, W8-W9, G5-G8, G5-G13b, G2-G3. |
| 5 | DemoTests.H1_IsTheQuietRoom (CANON, round 118) | 51 of 99 H1 points have a line to Scientist_Knife (20.9, 36.2) in H2 | Privacy_Screen (a box collider at 21.9, 36.9, z 35.85 to 37.95) hid him in the Demo. In Act1 its collider does not block the line. Privacy_Screen_Model stands at z 37.2. |
| 6 | DemoTests.R3 | The guard cannot reach the switches | From (93.5, -6.4): PathPartial to Switch_Barrier (95.5, -6.4, its point 0.5 m off the mesh) and to Switch_Shutter. The R3 yard mesh does not reach them. |
| 7 | DemoTests.TheBrainSector_B1 | The B1 camera is Cam_B1_add0, not the brain's eye | At Entry_B1 (113.5, -29.5), Zone_B1_add0 (priority 3) beats Zone_B1_eye (priority 2). |
| 8 | DemoTests.TheCapsules | Capsule_G4 (38.57, -3.95, -18.7) is off the floor | No floor mesh within 1.2 m. The nearest mesh is a prop top at y -2.15, 0.84 m away. |
| 9 | DemoTests.TheCoda | The X1 stand point at the car door (81.1, -3.95, -25.4) is off the floor | No floor mesh within 1.2 m. The nearest mesh is at y -2.57, 0.6 m away. |
| 10 | DemoTests.TheHalon | After the burn, a box blocks the reserve cage | [G17]/[Props]/Box_Ash/Solid at (54.5, -3.92, -53.3) stands where she must stand to reach the cage (54.5, -53.45). |
| 11 | DemoTests.TheLogsOfTheSeason | l28_law_flyer in G11 is out of reach | At (11.17, -2.7, -51.2), range 1.6 m. The nearest floor mesh is 2.04 m away. |

Also: DemoTests.R1_ThePosterBeat runs close to its 180 s limit (the news 104 s, the choice 27 s). It timed out once.

## Status after the fix job (2026-11-22)

Fixed and tested: 1, 2, 5, 6, 7, 8, 9, 10, 11. Item 4 partly: 6 exits now show (G2-G3, G4-G2, G5-G13b, H3-H3b,
H7-H6, W11-W9); 16 to 18 of 125 still out of view, and they need a camera move under the frame rule. Item 3 open
(the statues session). New red: Act1FrameRuleTests Cam_H4_01 fills 20 % (limit 15 %), not in H4 code;
DemoTests.ASoldier_TakesCover ("cover=none" in G2), cause not found. A full DemoTests run needs GB_BATCH_TIMEOUT=5400.
