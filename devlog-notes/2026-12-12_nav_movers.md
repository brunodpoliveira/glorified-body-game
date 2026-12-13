# 2026-12-12: the movers and the NavMesh (small ones steer)

Bruno, on a screenshot of the Hold's gallery H7: "movable chairs on the hold obsrervation room create trhese holes in the
navmesh; verify and fix this throught the level and ensure it won't happen again". His pick of the three rules: "Small ones
steer".

## What made the holes

1. Every mover (a chair, a crate, a planter, a table: 88 in Act1) had a NavMeshObstacle that carves. A carve is the prop
   plus the agent radius (0.5 m) on each side. So a 0.5 m crate cut a hole of 1.5 m. The editor carves too, so the Scene
   view showed the holes.
2. In H7 the carves of the three crates joined the carve of the console row. The lanes past the consoles got narrow.
3. The two office chairs of H7 (round 575) were not movers. Each was a static box with a carve, and the chair model had
   its own collider in the bake.
4. The bake of 12-07 had old holes under 3 movers that moved after it (G13 Chair_4, G18 Hall_Chair_18, H7 Crate_H7_C).

## The rule (`Editor/NavMovers.cs`)

1. No mover is in the bake (the rule of 2026-11-15).
2. A small mover makes no hole. Its obstacle does not carve, and the figures steer round it. Small means at most 1.0 m
   across and 1.05 m high (`SmallFootprint`, `SmallHeight`): the chairs, the crates, the small chairs, the extinguisher.
3. A big mover carves: the tables, the planters, the gurney, the statue copies, the riser crates, the hand truck.

## Where the rule runs

- `RoomKit.BakeNavMesh` runs `NavMovers.Fix` before each bake. A new mover follows the rule at its first bake.
- `PropAssets.OutOfTheBake` gives a small mover no carve when a builder makes it.
- `Act1ControlRoomDressing.ChairsMove` makes the H7 office chairs movers (`Office_Chair_0`, `Office_Chair_1`, through
  `Act1Finish.Dynamic`). `Dress` makes them movers on a rebuild.
- Batch: `tools/unity.sh exec GlorifiedBody.Editor.NavMovers.FixAndRebake` (Act1 and the ward slice), and
  `...NavMovers.Probe` (writes `nav_movers.tsv`).

## Proof

- The rebake: Act1 68 movers changed, 0 faults after. The ward slice 18 changed, 0 faults, 0 holes.
- `NavMoverTests` (EditMode, 3 of 3): every mover follows the rule in both scenes, and the bare bake has no mover-shaped
  hole. The check reads the NavMesh asset alone in an empty scene, because the editor carves the scene.
- `HoldTests` and `NavPropTests` (PlayMode): 23 of 24 pass. The gurney ride (`TheRide_SheCarriesTheGurney...`) fails at
  times: the gurney sticks at the airlock edge (x 4.97). It fails on the old scene too: the new scene passed 3 of 5 runs,
  the old scene 2 of 3. The fault was there before this change.
