# 2026-11-19: the props of the Act1 slice take their true size (round 286)

Bruno, after his second walk of the slice: "multiple non-sense objects present, and on nonsense sizes; like why there is
a tiny tablecloth on the break room, tiny desks, huge dummies, etc. you gotta size them realistically; put lucy or a npc
next to them". Also: the gap of the Hold was pitch black, and many objects were fully black.

## The cause

- The import kept each stock model at its true size, but `Act1Art.Place` scaled each model to fit its greybox box: the
  1.8 m cubicle desk came out 0.5 m high, the monitor wall 2.4 times its size, the radio stretched 3.6 times.
- Some boxes had the wrong model: the W9 desk lamp base and the desk phone got the cubicle desk (the name "Desk_Lamp"
  matched "Desk"), the W14 TV table got a round restaurant table with a cloth, the W6 locker bench got waiting seats.
- The ambient is 0.03 (it waits for a baked bounce), and the scene has no bake data, so the 28 baked reflection probes had
  no cubemap: every glossy or metal surface reflected black.
- The two shapes in Bruno's H1 frame: the yellow disc was the short's spark at a ceiling lamp 0.15 m from the lens of
  Cam_H1_00 (the short broke the H1 lamps, so the near floor and Lucy went black). The white capsule was the WARSPITE dose
  pickup on the steel tray: every greybox drug pickup is a 0.3 x 0.6 m capsule, and it floated over the shrunken cart.

## What changed

- Every stock model stands at scale 1, at the place and turn of its box. A long box takes a row of true-size models
  (shelves, seats, lockers, monitors; the H3 monitor wall is 2 rows of 5). Its back stays on the wall the box stood against,
  and it stays clear of every doorway (1 m into the room).
- Where no stock model is the right thing, a thing is built at its true size (`Act1Primitives`): office desks (top at
  0.75 m), the break room table, a child's low table, a TV cabinet, low cabinets, a floor medicine cabinet, the kitchen
  counter (0.9 m), the gallery console, the EXTEND pedestal, a locker room bench, child's chairs (seat 0.31 m), wash basins
  (rim 0.85 m), a cot frame under the true-size mattress, a table radio, the W9 desk lamp (0.45 m), and a padded training
  dummy (1.75 m, shoulders 0.48 m) in place of the boxing dummy (0.73 m wide).
- The collider of each box takes the size of what shows; the NavMesh is baked again after the art. Things that stood on a
  prop follow its new top (the printout on the copier, the recorders on the benches).
- The reflection probes are rendered alone, once, from the live light: no lightmap bake (round 280 still holds).
- The walk mode raises the ambient to (0.13, 0.121, 0.195), the same violet. The game keeps 0.03.
- The gap: three breakable work lamps hang on rods from the roof of the black hall over the tube's line, with the tube in
  or out. The tube's crown has four lamps (they were three, weaker).
- No lamp hangs within 1.1 m of a camera lens (20 lamps moved). The short's sparks stay between 0.3 and 1.9 m.
- The drug capsules are a third of the greybox size (0.1 x 0.2 m).
- The walk label is at the top right, clear of the CAM line.

## Proof

Act1Tests 6 of 6 (coverage 0 of 6,067 floor points out of frame, the 180 rule 0 pairs flip, 0 sight gaps), the act1walk
bot 62 of 62 legs on foot. Shots: `~/MEGA/glorified/renders/game/act1_slice/true_size/` (one per camera, Lucy beside the
main prop; `review_pairs/` holds Bruno's 11 frames beside the same camera now; `act1_sizes.tsv` is the size table).
