# 2026-11-20: round 294, the cold room is round, the cold shows, the day room grows

Bruno, after the W16 sheet of commit 610d4cb (RULINGS round 294): "the cold room should be circular, with a large circular
metal machine as its piece de resistance; that's where the hybrid comes out of. other patients (use the patient with gown
one) are in the other pods". Then, in chat: "import the hybrid model into Unity and put it in".
The shots of each group: `~/MEGA/glorified/renders/game/act1_slice/r294/<group>/` and one sheet each (`<group>_sheet.jpg`).

## Group 1: W16 is round (`Editor/Act1/Act1ColdRoom.cs`)

- The rect of the room stays 14 x 13 m (`Act1Layout.Grow`); the ceiling is 5 m (`Act1Layout.Heights`). Inside the rect: a
  round wall of radius 5.8 m about (1, -24). The corners behind it are solid: 160 convex colliders, no renderer
  (`Round_Solid`), cut round the entry and the niches. The camera tests skip the floor inside them, the NavMesh stops at
  the round wall.
- The entry from the W11 door (the fire door stays) is a short passage into the ring at the north-east.
- The machine at the centre (built, no stock model fits): a stepped steel plinth with a hazard band, a skirt, a drum of
  painted steel with three steel bands and ribs, a flange and a dome, a collar, six lagged pipes to a ring under the
  ceiling, four view ports with a cold glow, two control panels, and the hatch that faces the entry. Drum 3.2 m across,
  4.6 m to the collar. Two convex colliders.
- Eight pods P104a stand in niches round the wall. The window of the stock pod is now glass (its blue panel, 77 triangles,
  a second submesh), and the padded bed 7 cm behind it is out (587 triangles): a liner box with its faces turned in is the
  inside. In each pod a patient in the gown (the T53 model), still, in a frame of its idle, the head bowed. A cold spot
  lights each niche.
- The freezers P105a and the sample rack P106b by the entry, the three steel racks P106c of v1 round the wall (each
  greybox box now takes the place, turn and size of its model), the other P106b, the vent valve and its sign at the far
  side past the pods (225 degrees, the entry is at about 50), the statue copy on its cart, a coolant vent grille in each
  niche, the coolant lines on the ceiling from the machine to the pods. The signs and the log of temperatures over the
  freezers.
- The cameras (`Act1Cameras.Round`): eight, round the ring, near the wall at 4.6 m. Each looks along the ring the same way
  round, so two cameras that meet differ by 45 degrees of turn: no flip (the 180 rule). The camera of the entry stands
  south of the entry so it sees into it. The zones: the floor in 0.5 m cells, each cell to the sector of its centre (no
  overlap). The machine fills about a fifth of each frame (a ray count on the drum); the first set at 4.4 m out filled a
  third, so the machine is 0.82 of its first size and the cameras moved out.
- Fixes found on the stills: the niche faces were turned out (black holes), the liner faces too, the back of the east wall
  of the entry showed the void, the steel rack at 26 degrees hid the entry from its camera, the rack at 345 hid the wall
  behind it. The coverage rule added 3 cameras in W16 before the fixes; it adds none now.
- `Act1Tests.TheColdRoom_IsRound_TheMachineAtItsCentre_APatientInEachPod`: 8 pods, 8 patients, the corners solid, 24 of 24
  points of the walkway free.
- The map: `game/act1_map_v3.py` draws W16 as a circle with the machine (from `act1_layout.json`, key `round`).

## The hybrid in the machine (Bruno, in chat: "import the hybrid model into Unity and put it in")

- The model: `renders/selected/game_files/models/cryo_hybrid/cryo_hybrid_t54_game.glb` (T54, round 252: 17,999
  triangles, 2048 maps, idle, walk, run). `tools/characters.sh cryo_hybrid` (a `ONE_FILE` class, as the T53 classes) makes
  `Characters/Models/cryo_hybrid.fbx`, its three maps and its clips file.
- `CreateCharacterAssets.BuildHybrid` (one class only; `BuildAll` would rebuild every class and the menu scenes): the
  material, the controller `Anim/cryo_hybrid.controller` (the class's idle, walk and run in the locomotion blend, as every
  class), the prefab `Characters/Prefabs/cryo_hybrid.prefab`, its row in the catalog. Class THE HYBRID, role Enemy.
- The size: the rest pose is hunched, 0.774 of the source unit, so the class scale 2.2 gives about 2 m in its idle (PROPOSED:
  no ruling gives a size). The bake stood its feet 0.5 m in front of its origin: the build moves the Model so the middle of
  the feet is under the root. It faces +z. The maps show (colour, normal, metal-smooth; no pink, no black).
- No Invector enemy prefab and no AI: the trap of §10.5c is for later.
- In W16: the machine has a hatch bay (the drum, its bands and its skirt open over 64 degrees, 2.3 m high), a dark steel
  bay with a cold glow, and the hybrid in it, still, in its idle, facing the entry. The door is off (the trap opens it). A
  capsule collider on it; the machine's own solid closes the bay, so the walk and the floor coverage do not change.

## Group 2: the cold shows (round 294, item 2)

- Three new textures on Nano Banana Pro (the T52 frame and post steps, `production/tests/T52_level_textures/README.md`
  §3.15): N25 `frost_panel` (the round wall), N26 `frost_floor` (the floor, 3 m a tile), N27 `frost_steel` (the niches, the
  plinth and the skirt of the machine). 48,000 tokens ($0.96). `SharedSurfaces` has the three specs; W16's look uses them.
- The air: `Rendering/RoomFog` turns on a cold blue haze (exponential squared, 0.035) while she is in W16 and puts the old
  fog back when she leaves. A low mist: a particle system of flat puffs that drift round the walkway under knee height
  (`Cold_Mist`, a soft texture made in code). No collider, no effect on play.
- The light stays clean and bright, cold blue (round 290 item 11): the eight ring lamps, the niche spots, a lamp in the entry
  (it was a dark passage).

## Group 3: the tremble study (round 294, item 3, PROPOSED)

- At run time the outfit is `PsychicStats.Outfit.outfitId` ("nude" or "guard"); the room is `RoomTracker.CurrentId`.
- `Player/ColdTremble`: in LateUpdate, after the Animator, a small shiver turns 13 bones (spine to hands) by Perlin noise at
  about 10 shakes a second, at most 1.8 degrees x the bone's share; it fades in and out over 1.2 s. Only in W16, only in the
  nude outfit. The root, the CharacterController, the movement and the controls do not change. THE FLAG:
  `ColdTremble.Enabled` (on). It puts itself on the player when a scene loads (no scene change).
- The bot's `tremble_study`: naked, the largest turn of a bone 2.59 degrees; in the uniform 0.00. Clips:
  `renders/game/act1_slice/r294/g3_tremble/tremble_naked_vs_uniform.mp4`. Cost: 13 bone turns a frame.

## Group 4: W14 grows (round 294, item 4)

- `Act1Layout.Grow`: W14 is 14 x 8 m (was 10 x 5), west over free floor and north over the west 3 m of H9. H9 is 8.5 x 5 m
  now (round 290 made it 11.5 x 5; the greybox is 6 x 5). The doors stay: W14 to W2 (east wall), W14 to W6 (south wall), H9
  to H8 and to W2 (x 4).
- The supports: the foot of each rib stands in the wall (0.25 of its 0.35 m), and it leans in 1.1 m over the 6 m (it was 1.4
  m from the wall face). Eight frames, one each 1.75 m; the roof beams and the light strips as before (the concept's roof).
- The cameras: a grid of four along the south wall, all looking north at the wall of the code (the 180 rule), placed before
  the art so the ribs keep 0.875 m clear of each lens. The low camera that looks up at the roof stays (`Act1Cameras.Keep`).
  H9: a grid of four.

## Group 5: a foam pad on the foot of each support (round 294, item 5, PROPOSED)

- A pad round the foot of each rib, 0.9 m high, 6 cm proud of the rib, in the four colours of the floor mats, with the
  dimples of the foam (the normal map of `foam_mats`). Visual only, as the ribs.

## Checks after the commits

- The uniform does not tremble: in three bot runs the uniform gives 0.00 degrees and a weight of 0.00 (naked: 2.59, 3.02,
  2.52 degrees). With a weight of 0 `ColdTremble.LateUpdate` returns before it touches a bone. The motion in the uniform's
  frame difference (`g3_tremble/tremble_guard_difference_0_15.png`) is the idle clip and the mist: 11,677 pixels change
  between frames 0 and 15 in the uniform, 22,804 naked.
- The hybrid stands upright: its turn in the scene is (0, 45.7, 0) (no pitch, no roll), its feet on the bay floor at
  0.92 m. In `true_size__W16_00` and `_01` it looks laid down: the entry camera is 2.3 m from the machine and looks down at
  44 degrees with a 70 degree lens, so at the edge of the frame the vertical posts of the hatch and the hybrid lean together.
