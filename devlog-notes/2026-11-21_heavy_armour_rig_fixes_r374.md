# The heavy armour rig: the five faults fixed and tested (2026-11-21, round 374)

Bruno's words (RULINGS.md round 374): "do the fixes and test them. run no bake probes".

The numbers come from `HeavyArmourMeasure` (the suit plays its controller in an edit-mode Animator), before and after:
`~/MEGA/glorified/renders/tests/T63_heavy_armour/unity_import/shots/{before,after}/measures.json`.

| Fault | Fix | Before | After |
|---|---|---|---|
| 1. The run leans: the head into the collar, the chest blade over the belly | The suit's avatar keeps 0.4 of Lucy's forward-back and nod range (spine, chest, upper chest, neck, head); the suit's controller plays copies of her walk and run with half the body pitch | Upper chest against the hips 30.6 deg, head -24.2 | 12.2 deg, head -9.6; upper chest against the world 26.1 (Lucy: 48.0) |
| 2. The feet slide at Lucy's pace | Its own controller copy, `HeavyArmour/heavy_armour.controller`: the pace with the least slide for the 2.71 m legs | Planted foot travel a cycle: walk 1.6 cm, run 2.6 cm | Walk 0.7 cm (x1.38), run 1.3 cm (x1.59) |
| 3. The shoulder cap into the pad | The cap (the base above 1.86 m) rides the clavicle with the pad | Smallest gap: rest 0.0, walk 1.5, run 1.2, high swing 1.7 cm | 0.0, 1.5, 1.3, 1.7 cm (the cap moves with the pad) |
| 4. White specks on the plates | The bake marks the texels it reaches; a dilate pass fills the rest | Unbaked texels: plates 63.9 %, base 27.2 % | 0 %, 0 %; 0 triangles on an unbaked texel |
| 5. The base atlas: many small islands | Pieces by axis direction, projected flat | 1,482 islands, texel use 33.5 % | 70 islands, 64.5 % |

Fault 3 did not show in the measures before the fix either: the round 369 report came from a Blender test pose.

Tests: `HeavyArmourImportTests` (11 tests: one for each fault, and the rig test checks that the suit has its own
controller copy and that Lucy's clips stay in her FBX) and `CharacterImportTests`.

Proof: `shots/anim_strip.jpg` (idle, walk, run, front and side), `shots/run_before_after.jpg`,
`shots/belly_before_after.png`, `shots/shoulder_before_after.png`, `uv/uv_before_after.png`.

Left: the upright run has a shorter stride, so at Lucy's run speed the suit runs at x1.59 (0.76 s a cycle); the slower
suit speeds of round 373 bring it down. 3.6 % of the base atlas overlaps. LeanScale 0.4 and BodyLeanScale 0.5 are PROPOSED.
