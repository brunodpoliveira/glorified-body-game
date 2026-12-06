# 2026-12-06: the switch reaches the drapes of the H4 table

Bruno (in the editor, Act1, the Theater H4, mk_erebus, Cam_H4_01, Lucy at the west side of the surgery table): "I can't switch
targets to the bed to set it on fire". The HUD showed LOCK none. Round 568 makes the drapes the second way out of H4.

## The faults

1. The collider of the table. Act1Art fits the box of a greybox prop to its whole stock model. The exam table is 1.39 m high
   because its back rest stands up at the west end (x 11.06 to 11.42). The drapes lie at 0.86 to 0.98 m, so their lock point
   (12.00, 0.92, 44.60) was inside the table's box. The line of the lock hit the table first.
2. The line of the switch. LockOnController.SwitchTarget gave TargetRegistry.Cycle her feet as the start of the line. The hold
   (InSight) and the auto-lock use her chest (1.2 m). From her feet, the line to a thing on a table meets the side of the table
   first, from every spot near the table, whatever the collider. So the collider fix alone could not work.
3. The back rest. With a box of its own on the table, it hid the middle of the drapes from each spot at the west end: Bruno's
   side.

## The fix

- Act1TheaterFixes.FitTable (the patch of the saved Act1 and Act1_Ward, and the build after the art): the table's box takes the
  plan of the model from the floor to the bottom of the drapes (0.86 m). The back rest gets its own box (0.86 to 1.39 m) as a
  child of the drapes: the cloth lies over it, and a hit on a child of the target counts as a hit on the target.
- SwitchTarget starts the line at her chest, as the hold and the auto-lock do.
- The patch logs every lock point inside a collider of another thing (BuriedLockPoints).

## Proof

- Before the fix the new test stopped at its first check: the lock point of the drapes was inside
  `[World]/[H4]/[Props]/Surgery_Table_Break/Intact/Surgery_Table`.
- The patch (both scenes): the table's box y 0.00 to 0.86 (the model 1.39 m high, its deck 0.71 m, the drapes from 0.86 m); the
  back rest x 11.06 to 11.42, y 0.86 to 1.39.
- HoldTests.TheBooth_TheSwitchReachesTheDrapes_FromEverySpotRoundTheTable_AndFireOnTheLockRingsTheAlarm: the real switch key at
  18 spots round the table (two rings, Bruno's spot, two spots between the table and the booth glass) offers the drapes at 18 of 18.
  A 1 m grid over the floor: 45 of 47, and the table hides them at 0 spots (2 far south-west spots: the instrument tray by the
  table is in the way). From every spot the line from her feet still hits the table (0.37 to 0.80 m up): the line from the chest
  is the fix. At Bruno's spot the switch locks the drapes, the lock holds 1.5 s, and a full circle of mk_erebus through
  PsychicPowers.Release rings the alarm and opens the booth.
- HoldTests 17 passed, 2 skipped (Ignore, as before). Act1HoldFixesTests 8 passed.
- The switch tests: 6 of 6 passed (TankControlTests LockOn and LockNearest, PowersAndBarsTests Props, BrainFightTests TheLock, EdgarTests TheSwitch, CivilianTests TheAutoLock).

## Other lock points inside another thing's collider (the patch's audit, the saved Act1)

- G11/Chair_B at (15.15, -3.50, -51.09) inside `[World]/[G11]/[Props]/Table`.
- W16/Cryo_Hybrid at (1.41, 2.12, -23.48) inside `Cryo_Machine/Solid/Solid_Drum` and `Solid_Hatch`.
Not fixed here. Act1_Ward: none.


## The two other buried lock points (Bruno: "Yes, fix both")

The test BuriedLockTests (Act1, the real switch from her chest) found that both already work in play, so the game does not change:

- G11 Chair_B: in the saved scene its box overlaps the table's box. It is a movable prop with a body, and at the load the physics
  pushes it 0.43 m south, out of the table. In play its lock point is clear, and the switch (mk_orzabal) offers it at 10 of 10
  spots with no table between her and the chair (the 11th spot is across the table's corner, and the table hides the chair).
- W16 Cryo_Hybrid: asleep in the hatch bay its lock point is inside the machine, and the switch offers it at 0 of 12 spots round
  the machine. This is correct: the bay is the one the player never sees (CANON, round 297). Awake, it leaps to the floor, and the
  switch offers it at 15 of 15 spots.
- The audit is a test now: EveryLockPoint_IsClearOfOtherThings_ButASleeperInItsPlace checks the 143 lock targets of Act1 at the
  load (the asleep hybrid left out) and fails on a buried lock point. 0 buried.

## The G11 chair and the lane to G15 (Bruno: "Yes, check it")

- Before: the physics push at the load put Chair_B at x 14.83 to 15.47, z -51.79 to -51.25. The G15 doorway is x 13.70 to 15.30, so
  0.47 m of the chair stood in the doorway's width, 1.2 m in front of it: the gap to the lane was 0.00 m. The NavMesh paths to G15
  were still complete (from the east of the table 5.15 m, from the north 8.44 m, from before the door 2.76 m).
- The fix: the move of round 295 was a fixed 0.55 m east and 0.5 m north, right for the greybox table (1.6 m long), but the true-size
  table is 3.68 m long. Act1Lower.ChairAtTableEnd puts the chair at the east end of the table, 5 cm clear of its box, its middle on
  the table's long axis, facing it (the build, and PatchChair for the saved Act1: moved 1.18 m; Act1_Ward has no G11). No push now:
  in play the chair stands where the scene puts it.
- After: the chair at x 15.91 to 16.54, z -50.87 to -50.33; no overlap with the table; the gap to the lane 0.88 m; the NavMesh paths
  complete (5.34, 9.12, 2.75 m); her walks into G15 from before the door (0.8 s) and from the east of the table along the strip
  south of it (1.7 s). The switch offers the chair at 16 of 16 spots round it.
