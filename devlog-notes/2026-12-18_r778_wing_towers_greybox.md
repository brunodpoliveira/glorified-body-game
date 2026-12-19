# Round 778: the greybox of the act 1 expansion (2026-12-18)

Bruno, verbatim (round 778): "accepted, start greyboxing now. texturing and downloading of new assets will be done in paralel".

The design is `DEMO_PLAN.md` §5.2b, §6 beats 23b to 23h, §8 (L50 to L67, the new L34) and §9 (C14 to C17). This note says what
is built, what is PROPOSED, and what is open. All shapes are plain boxes with placeholder materials. The gameplay is real.

Stills: `~/MEGA/glorified/renders/game/act1_slice/r778_wing_towers/` (README there).

## What is built

All of it comes from `Editor/Act1/Act1Wing*.cs` (six files, one partial class). `Act1World.BuildAll` runs it at its end
(`Act1Wing.World`). On the saved scenes: `tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Wing.Patch -gbScene both -gbSave 1`
(with no `-gbSave 1` it is a dry run: it builds, walks the routes, shoots the stills and saves nothing).

### Stage 1: the patient wing and the cold room

| Room | Title | Place (x, z), floor 1 | What is in it |
|---|---|---|---|
| P0 | THE WING DOOR | 8..12, -25..-21 | The lobby behind the clinic's back door. L61. |
| P1 | THE WING CORRIDOR | -30..12, -21..-17 | The spine. The cold room door at its west end. |
| P2 | THE FOUR-BED BAY | -8..4, -31..-21 | Four patients in their beds, L51. |
| P3 | THE DAY LOUNGE | -12..1, -17..-7 | Two patients, the save machine, L52. |
| P4 | THE PRIVATE ROOM | -20..-12, -29..-21 | The executive on his bed, L53, the scan C17. |
| P5 | THE NURSES' STATION | 2..10, -17..-11 | L50, L63, L67, one MK capsule. |
| W16 | THE COLD ROOM | west of P1 | Moved whole with a half turn: the round wall, the machine, the pods, the hybrid, the small Modesty, L40, its cameras. |

- The wing door is `FireDoor_P0_G24`, a glass leaf, shut and jammed, with no lever, and nothing breaks it. Its sign reads
  PATIENT WING. LOCKDOWN. A nurse stands behind the glass until the door opens.
- `Story/SquadFallen` raises `act1_g18_fallen` when the Dining Hall team is dead (the armour too). A `TriggerSpawn` then raises
  `act1_wing_open`: the door opens and four soldiers (`P1_Wing_Team`: two rifles, a shield, a shotgun) stand in the wing.
- The cold room keeps its fight, its lines file and its music. `HybridFightMusic.CorridorId` is P1 now.

### Stage 1b: the ward storage and the open offices

- The old place of W16 on floor 2 is a storage hall. W17 grew into it: a cage on the south side, shelves that go on into the
  dark behind it (no way in), the old W11 doorway opens into it.
- The old conference room on floor 1 is `G25`, THE OPEN OFFICES: desks, partitions, no beat. The shortcut door to the server
  room stays.

### Stage 2: the lifts, the tops, the records floor

- G13b: lift T1 in the north-east corner, lift T2 in the south-east corner. A lift is a car with a door and a button
  (`LiftRide`): the ride is a fade. The lift takes her and everything that stands in its car (`LiftRide.cargo`).
- The tops are far east of the level (x 150..166, z -72..-20, y 52), turned a quarter, so no camera of the level sees them.
  E1 THE EXECUTIVE RECEPTION, E5 THE C-SUITE OFFICES, G12 THE CONFERENCE ROOM (moved here with the name card, the flashback
  07b and the Puritas copy), E2 THE SKY BRIDGE (a walkway with glass sides), E3 THE CHIEF'S SUITE, E4 THE EXECUTIVE ROOMS.
- T2b THE RECORDS FLOOR (y 26): down the fire stair from E3 (a second fade, `E3_Stair_Door` and `T2b_Stair_Door`).

### Stage 3: the puzzles, the key, the spawns

- **The palm.** `Interaction/PalmReader` beside the T1 door reads the hand of the figure `P4_Executive` within 1.8 m, alive or
  dead. He lies on `P4_Bed` (`Interaction/BedRider` keeps him on it). She carries the bed with mk_orzabal, like the gurney of
  the Hold. The reader raises `act1_t1_palm`, and the T1 door opens for good.
- **The safe.** `Interaction/DeskSafe` in the desk of E3: Interact opens `UI/SafeKeypadUI`, a 3 x 3 pad (the world stops).
  Each of the nine brass keys carries its digit, 1 to 9, on the safe and on the pad. There is no digit plate (round 783,
  Bruno: "yes, digits on the keys, scan too dim to read"). The code is 7349. A wrong code plays a dull buzz and clears the
  pad, with no lockout. The mirror on the north wall carries the scan C14: its caption says that the clip is too dim to read
  the digits, and gives the four places of the keys that the chief presses, flipped left to right. Inside the safe: the
  DUTY KEY and L56.
- **The key.** The beat `E3_Duty_Key` waits for the key in her inventory and raises `demo_duty_key_taken`. Then:
  T2 opens (its sign changes), four soldiers stand in G13b between the lifts (`G13b_Key_Team`), two guards stand on the
  sky bridge (`E2_Key_Guards`).
- **The hook of G19** is empty. Its log is the new L34. The night manager's found line is the V1 brief (placeholder).
- **The sector C door** in G5 (round 785, Bruno: "yes, always four at the door"). After the release, four soldiers hold
  four spots in front of the door to U0 (`Story/DoorPost` `G5_Sector_C_Hold`). See the section on round 785.
- **E4**: three power armours, one in each guest room, on their posts. The rooms are optional: the door is open.
- **T2b**: four guards on their posts, optional.
- **U0**: two grabbers reach for her from two mouths in the wall (`Boss/TunnelGrabbers`).
- **The storage puzzle** (optional): see the next section.

### Stage 4: the words, the cameras, the map

- Logs L50 to L67 lie at their places (the table in `Act1Wing.Story.cs`, `Words`, `Safe`, `Posts`, `Palm`). The text of each is
  cell 3 of its `DEMO_PLAN.md` §8 row. The audio logs L63 to L66 and V1 show their brief as placeholder text (round 775).
- Scans C14 (the mirror of E3), C15 (the palm cards of T2b), C16 (a power armour of E4), C17 (the executive).
- Cameras: every new room has fixed cameras with zones (see the Proof section for the count). T2b has authored aisle cameras.
- The map: two new floors, THE TOWERS and THE RECORDS FLOOR. The wing rooms are on THE PUBLIC FLOOR.
- The NavMesh of both scenes is baked again.

## Round 785: always four at the sector C door

Bruno, verbatim: "yes, always four at the door". `Story/DoorPost` does this in the level (Demo.unity keeps the old rule).

1. At `sector_c_released`, each of the four spots gets one soldier. A living man of the first G2 fireteam goes to his
   spot. A dead man's spot gets a new man. With the first four dead, all four are new.
2. Nobody appears or moves in her view. The rule uses the real line from the camera in use to five points of the figure
   (feet, waist, head, two shoulders). It waits while she is in the foyer.
   The old rule waited until no camera drew the foyer. Both cameras of G9 draw the foyer, so that rule never ran from G9.
3. The four hold the post. They fight when she enters the foyer or when one of them is hurt (the leash of the dining hall
   post). No hunt comes from G2: the 20 s silence and the hunt of 2026-11-06 are gone in the level.
4. PROPOSED: the new men have no names. When one new man or more comes, the first of them carries the grenade launcher.
   After this fight, no more soldiers come in the foyer. The radio call of round 735 plays once, when the first new man comes.
5. The four spots stand in a row 2 m in front of the door: (30.25, -45.25), (31.75, -44.75), (33.25, -44.75),
   (34.75, -45.25). No camera outside the foyer has a line to a man at these spots (the NavMesh proof checks it). The
   first spots, at the middle of the foyer, were in the line of two cameras of G7 and one of G8.
6. In the scene: eight gated markers under `[G5]/[Figures]/G5_Door_Men` (a rifle or shield man and a grenadier for each
   spot, on the flags `act1_g5_spot_<i>_new` and `act1_g5_spot_<i>_new_g`). `Team_Reinforcement` and
   `Group_Reinforcements` of G2 are gone.

## Round 788: the sign words

Bruno, verbatim: "yes, approve all 33 with director of finance in row 21". `Act1Wing.Signs.cs` sets the words of
`RULINGS.md` round 788 on the plates (American spelling). It runs at the end of each build, and it is safe to run again.

- Changed words: the lobby, the door plates of P2, P4 and W16, the plate inside P2, the name card of P4 (no initials), the
  palm plate, the panel of T2, the door of E1 to E5, the fire stair plates, the wall of T2b, the door of G25, the cage and
  the stacks of W17.
- New plates: BAY 1 to BAY 4 over the beds, the plate over each lift door (the jamb plates are gone), TOWER 1. MAIN
  ENTRANCE. and TOWER 2. MAIN ENTRANCE. at the top, IN SERVICE after the key, the two office plates of E5, TO TOWER 2 and
  TO TOWER 1 on the bridge, the brass numbers 1, 2, 3 of E4, EXIT (lit: green words that glow) over each fire stair door,
  the hand note beside the stacks plate, STORAGE. STAFF ONLY. on the W11 side of the old cold room door.
- Removed: the plate over the board of P5.
- PROPOSED places: the greybox has no door leaves in E5 and E4. The office plates hang on the south wall behind each desk.
  The brass numbers hang on the east wall over each bed. The plate "over" a lift hangs in the top of its doorway, because
  the cars have no roof.

- The plate look: each plate of this build has the T59 look of its room (`Act1Signs.DressNew`, 44 plates): ward enamel
  in the wing, the storage and the records floor, public brass in the entrance, the offices and the executive floor. The
  name card of P4 and the hand note are paper. EXIT is a screen plate. These plates are PROPOSED until the art pass.

### Rounds 789 and 790: the name card and the order sheet

Bruno, verbatim: "Approve both. also back on the PC, continue on".

- The name card of P4 reads DO NOT DISTURB. / NO VISITORS EXCEPT / THE EXECUTIVE OFFICE. (NOTHING BY MOUTH is gone.)
- The order sheet L58 takes its text from `DEMO_PLAN.md` §8 at each build: ROOM 1 to ROOM 3, and the line of the chief.
  No test holds the old text.

## PROPOSED: the rolling shelves of the ward storage

Three rolling shelves stand on one floor rail along the west wall of the storage hall (W17). The rail has room for the three
shelves and one aisle of 1.1 m. At the start the aisle is at the north end. A pill lies on the floor under each shelf.

1. She lifts the north shelf with mk_orzabal and moves it north. The aisle is now between shelf 2 and shelf 3: an MK capsule.
2. She moves the middle shelf north: a SHORT capsule.
3. She moves the south shelf north: the second wind pill.

`Interaction/RailShelf` keeps a held shelf on its rail, between its neighbours. A shelf never leaves the rail and never
breaks. Each move costs MK (a lift), unless she uses the mouse carry. So she pays MK for pills: three moves for three pills.
The sign reads ROLLING STACKS / ONE AISLE AT A TIME.

## Decisions I took (PROPOSED, Bruno or the writer decides)

1. The lobby behind the clinic door has its own id, P0. The plan draws it as part of P1. It is 4 m wide, as the clinic.
   At 2 m, its walls filled 81 % of the frame of its one camera, and no camera pose passed the frame rule.
2. The old conference room on floor 1 has the id G25. The id G12 went up with the room.
3. The tops and the records floor stand away from the level, and the lifts and the fire stair are fades. A real shaft of
   56 m is not built.
4. The executive stays on his bed, alive or dead. mk_orzabal does not lift him (TOO HEAVY): the bed is the only way.
5. The chart L53 lies on a bedside table, so it stays in P4 when the bed leaves.
6. The wing door is glass, with a nurse behind it who hides. After the door opens, the same nurse stands at her station.
7. The sector C door: Bruno ruled on it in round 785 (see that section). The details there are PROPOSED.
8. The G13b fireteam stands 1.5 m in front of the lift doors, as the plan draws it. She steps out of T2 into four guns.
9. The scan C16 is on a living power armour. It reads alive or dead.
10. The mk_orzabal carry of the bed costs MK. With no MK capsule left and the bed far from the reader, she cannot go up.
    The mouse carry costs nothing, so there is a way. Tell me if the bed must come back by itself (as the gurney does).

## Open

- No voice, no final art, no final sign words: the T90 assets come after Bruno's verdict (the hand-over note of T90).
- The text of L50 to L67 is the plan's cell. The audio logs have no sound.
- The lines of the wing nurse, the executive and the grabber room are placeholders.
- No tutorial step and no death screen row for the new things.

## Follow-ups (not part of this work, not fixed)

- `Cam_H1_add0` and `Cam_H4_add0` of the Hold fail the frame rule. They fail on the scenes of git HEAD too.
- `Cam_P0_02` keeps every rule, but it looks down at 64 degrees to show the wing door. A camera by hand is better there.
- The camera of each lift car looks down into a steel box. A car with an open front is a possible next step.
- 13 other level test files wait only 30 to 60 s for the level load. The load takes 26 to 64 s on a busy PC.
- `Cam_P3_03` lists W5 in its sight list. The game draws one room more there, and nothing else changes.
- The tall-thing tests check only the cell cameras of the ward floor and of the tops, not those of floor 1.
- The legend of `navmesh/nav_wing.png` is cut at the bottom.

## The ward slice

`Act1_Ward.unity` has no cold room now. The slice has no floor 1, and W16 is in the wing. Its tests run on the level.
The slice has 30 rooms (31 before) and 114 cameras.

## Proof

The saved scenes are build 15 (runs `20261218-224349-exec-458226` and `20261218-234721-exec-477724`, both clean).
Build 14 starts from the scenes of git HEAD and makes everything again. Build 15 is one more run of the patch on it:
it moves one pill in E4 and changes no camera. The NavMesh files of builds 14 and 15 are the same files.

### Tests on build 15

| Run | Build | What | Result |
|---|---|---|---|
| `20261218-225557-test-playmode-464438` | 14 | `Act1Tests` 15, `Act1WingTests` 8, `OutsideMixTests` 7, `SectorDoorTests` 4, `DiningHallTests` 4, `Round673Tests` 2, `Round732Tests` 2, `ColdTrapPlayerTests` 1, `HybridFightMusicLevelTests` 1, `LiftGateTests` 1, `OutsideMixLevelTests` 1, `LogReaderAct1Tests` 1, `PropPushAct1Tests` 1 | 41 of 43 pass |
| `20261218-232710-test-playmode-472067` | 14 | ten tests of `DemoTests` (the eight that failed on build 11, two more) | 8 pass, 1 fails, 1 on `Ignore` |
| `20261218-235339-test-playmode-479572` | 15 | `Act1WingTests` 8, `OutsideMixTests` 7, `DemoTests.TheCapsules_...` 1 | 16 of 16 pass |
| `20261218-235240-test-editmode-479164` | 15 | `Act1SignTests` 1, `Round732SceneTests` 2, `NavMoverTests` 3, `Act1FrameRuleTests` 1 | 6 of 7 pass |
| `20261219-000755-test-playmode-482064` | 15 | `DemoTests` 65 (the whole class), `FloorplanV2Tests` 4, `ArtPuzzleLockTests` 4, `Act1StatueTests` 2 | 74 pass, 1 on `Ignore` (round 785) |

One failure stays, and it is OLDER than the wing: `Act1FrameRuleTests` names `Cam_H1_add0` (17 %) and `Cam_H4_add0`
(15 %), two cameras of the Hold. The same test fails on the same two cameras on the scenes of git HEAD (the baseline
run `20261218-193848-test-editmode-297126`). This build does not touch the Hold.

### The failures of this work, all NEW, all fixed

No failure below is older than the wing. Each came from this build or from round 785.

The three failures on build 14 (runs `20261218-225557-test-playmode-464438` and `20261218-232710-test-playmode-472067`):

| Test | Cause | Fix |
|---|---|---|
| `Act1WingTests.TheSafe_...` | The new sight lists are right: at the safe no camera draws the bridge, so the two guards stand at once, unseen. The test expected them to wait. | The test takes the key at the door of the bridge, where the camera draws the bridge. The gate waits there, as designed. |
| `OutsideMixTests.TheSingleSounds_...` | A layer that fades out in a room with no row still played a single sound for 2 s. | `OutsideMix` plays a single sound only for a layer that the room has. |
| `DemoTests.TheCapsules_...` | The second wind pill of E4 lay in the middle of a bed, 1.47 m from the floor she walks (limit 1.2 m). | The pill lies by the edge of the bed (build 15). |

The eight failures of the long run on build 11 (`20261218-203639-test-playmode-395315`, 106 of 114):

| Test | Cause | Fix |
|---|---|---|
| `DemoTests.EveryExit_...` | No camera of P0 showed the wing door. | The camera pass repairs an exit out of view (`Act1Cameras.ExitsAndFrames`): `Cam_P0_02` moved 0.25 m, fov 84. |
| `DemoTests.NoCamera_SeesAnotherRoom_...` | The ceiling of W17 did not cover the storage hall. | `Act1Wing.StorageCeiling`: one ceiling over the whole room. |
| `DemoTests.NoCellCamera_HangsOverATallThing` | The test counted the height from y 0. Each camera of the tops (y 52) failed. | The test counts from the floor of the room, as `Act1Tests` does. |
| `DemoTests.TheCapsules_...` | A pill of the rolling shelves lies under a shelf that carves the mesh. | The test skips the three pills of the shelf puzzle (an optional reward). |
| `DemoTests.TheCull_...` | My code wrote some sight lists by hand. The rename of G12 to G25 broke their order. | The patch ends with `Act1World.SightAll`: 406 cameras in the level, 114 in the ward slice. |
| `DemoTests.TheFireDoors_...` | The wing door is shut at the start, by design. | The test opens it first, as it does for the other shut doors. |
| `DemoTests.TheFourDie_...` | Round 785 took the second fireteam (`TeamReinforcement`) out of the level. | The test is on `Ignore` with the reason. `SectorDoorTests` checks the new rule. |
| `Round673Tests.TheCloseUp_...` | The coverage pass added a camera in the cold room. Its zone lay over the zones of a low camera. | `LowCameraSteps`: a point that a low camera does not frame goes to a standing camera by a zone of 0.5 m. The cold room gets no new camera. |

Earlier failures, fixed in builds 8 to 11: 44 new plates with no T59 look, four cameras against the frame rule (the two
lift cameras, `Cam_G24_00`, `Cam_U0_00`), a lens 0.2 m from a door header, three cold room cameras that saw the corridor
over the door, five cuts against the 180 rule, floor points out of frame in W16, W17 and G25, and the lost neighbour
list of S1. The cause of most: the camera passes ran on the rooms before they moved to their place.
`Act1Wing.CameraMend` now runs them in the level. `DiningHallTests.TheShotgun_...` failed one time in the first run and
passed in every run since (five runs): flaky, on watch.

Older tests that I changed, and why:

- `Act1Tests`, `DemoTests`, `FloorplanV2Tests`: the room count and the room lists (80 rooms).
- `Act1Tests.NoCellCamera_HangsOverATallThing` and the same test of `DemoTests`: they count from the floor of the room.
- `DemoTests`: the wing door opens first in the fire door test, the capsule test skips the shelf pills, and
  `TheFourDie_...` is on `Ignore` (round 785).
- `Round732Tests`, `Round732SceneTests`: the reinforcements of G2 are the four at the sector C door now (round 785).
- `HybridFightMusicLevelTests`, `ColdTrapPlayerTests`, `Round673Tests`: the corridor of the cold room is P1.
- `ArtPuzzleLockTests`, `LiftGateTests`, `Act1StatueTests`: the wait for the level load is 240 s (it takes 26 to 64 s).

### The cameras

106 fixed cameras in the new and changed rooms: P0 5, P1 8, P2 4, P3 4, P4 4, P5 4, W16 13, W17 7, G25 2, G24 3,
G13b 8, E1 7, E5 4, G12 5, E2 4, E3 9, E4 4, T2b 8, U0 3. `Act1Tests` passes on all of them: no floor point out of
frame, no cut against the 180 rule, no camera that sees another room except through a doorway, no lens within 0.35 m of
a solid, no cell camera over a tall thing. `DemoTests` adds: each exit shows in the camera of the floor in front of it,
and the game draws only the rooms that the camera sees.

### The NavMesh (Bruno: "Dont forget the navibvagtion mesh on the new roons")

`Act1Wing.NavProof` (run `20261218-225418-exec-463655`, on build 14) writes `nav_proof.tsv`: 118 rows, 114 ok, 4 shut, 0 faults. The
plans in `navmesh/` of the stills folder show the saved mesh from above.

1. **Each floor has mesh, and each door joins it.** For each of the 19 rooms, every free floor point (0.5 m grid) is on
   the mesh and joins the room's doorway: P0 20 of 20, P1 307, P2 237, P3 230, P4 121, P5 45, W16 184, W17 113, G25 58,
   G24 17, G13b 139, E1 157, E5 72, G12 108, E2 148, E3 222, E4 146, T2b 267, U0 15. All 37 doorways are on the mesh.
   The four "shut" rows are doors that are shut in the saved scene and carve the mesh until they open: the U0 door to
   U1 and three lift car doors. The proof opens each in a second pass and finds the path.
2. **The lifts and the fire stair have no NavMesh link.** They are fades (`LiftRide`). An enemy does not use them. The
   tops and the records floor are islands of mesh: their enemies reach her on their own floor.
3. **Each enemy of the new rooms reaches her.** 38 figure rows, all ok: each marker stands within 0.1 m of the mesh and
   has a full path to the doorway of its room and to the room she comes from. This covers the wing team, the G13b team,
   the bridge guards, the three armours, the four records guards, the four men of the first G2 team, the eight
   markers at the sector C door, and the patients and the staff of the wing.
4. **The sector C door.** Four rows: 36 cameras outside the foyer draw the foyer, and none has a line to a man at a
   spot.
5. **The grabbers of U0** are fixed mouths in a wall. They do not walk and have no NavMesh agent.
6. **The movers make no holes.** The bed of P4, the three rolling shelves, the two statue copies, the hand truck of U0
   and the other movers of the level (95 in all) follow the mover rule (`NavMoverTests`, 3 of 3): a big mover carves where it stands, and the bake has no hole under it.
7. **The old places are right too.** W17 with the storage hall, G25, G24 with the wing door and G13b with the cars are
   in the rows of point 1.

What a test proves: the mover rule (`NavMoverTests`), the walk of the wing team into the wing, the four at their spots
and the fights in the new rooms (`Act1WingTests`, `SectorDoorTests`). What only the bake check proves: the floor
points, the doorways and the paths of the figures that no test moves (`nav_proof.tsv`).

### Not run

- A full `Act1World.BuildAll` with the hook `Act1Wing.World`. The saved scenes come from the patch.
- The bots. The whole PlayMode suite (only the classes of the table). `Round399Tests` and `BuriedLockTests` passed on
  build 11 (run `20261218-203639-test-playmode-395315`) and did not run on build 15.
