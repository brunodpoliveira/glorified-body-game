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

## Round 287 and 288: resized, never replaced

Bruno, on the shapes of round 286: "these objects were meant to be resized, not replaced. the dummy should go back to
what it was, and the large desk makes sense for the room with the printer". The error was in the brief, not a ruling.

- Every prop is its stock model again, at ONE EVEN SCALE (the same on x, y and z) to a real size. The built shapes of round
  286 are gone, except the W14 child's low table (Bruno kept it).
- Scale 1 (the true import size) for almost all. Other even scales: the child's chairs (the school chair at 0.59, 0.6 m
  high), the round tables of W14 and W15 (0.95, the top at 0.75 m), the H4 floor drug cabinet (1.36, 0.9 m high, as before
  round 286, the pill on its top) and the H6 tube console (the rack block at 0.56, 1.0 m high).
- The long boxes take rows: the H7 console and the W15 counter are rows of the steel work table at scale 1.
- The W7 dummies are the boxing dummy again, 1.8 m (its true size).
- The cubicle desk (2.7 x 1.8 x 2.6 m) at true size in H3, H4, H9, W10 and W13. A cubicle moves only to a place that is
  fully clear: the way between the doorways open, no prop under it, no doorway apron, no floor hidden from its camera. No
  room had such a place, so each stands at its greybox box with the old desk box as its collider: the way and the
  cameras did not change. These are the questions for Bruno.
- The W9 counter lamp is the stock P98e desk lamp (0.5 m). The P98b banker lamp (green glass shade) is imported for the
  G12 conference table and not placed (round 288).

## Round 289: a plain desk where the cubicle does not fit

Bruno picked P99d, "Office Desk 140x60" by AleixoAlonso (CC BY 4.0), 1.40 x 0.60 x 0.76 m. It stands at scale 1 in H3, the
H4 booth, W10 (both desks) and W13, at the place of the old desk box, its collider its own size. The things on a desk (the
H3 chart L9, the W10 note L7, the W13 code terminal, the H4 booth monitors) follow onto its top and stay inside its edges.
H9 keeps the cubicle. Act1Tests 6 of 6, act1walk 62 of 62 legs. Pairs: `renders/game/act1_slice/resized/desk_pairs/`.
