# 2026-11-22: the challenge mode, map 1 (round 378)

Bruno (round 378, CANON): "look into creating challenge maps: re3's mercenaries mode. all powers unlocked, no short, all
doors unlocked, . pure combat; the performance is timed and tracked. the player can pick the bare,guard, heaavy outifts
(heavy outfit also carries a lot more items than guard); and their loadout (i.e what they carry at the start of the
challenge). first challenge map is just the entire hospital/act 1".

## What is built

- **The menu.** CHALLENGE on the main row, after LOAD (a new stopwatch symbol, `UI_menu_challenge.png`, drawn in the ring
  style of the other symbols). Three steps in the AC3 frame: the MAP (ACT 1, THE HOSPITAL, with the best run of each
  outfit), the OUTFIT (bare, guard, heavy armour: HP, slots, speed, plates, best run), the LOADOUT (the capsules and the
  pill, up to the slots), then START. Keys: up and down, left and right for one less or one more, Enter, Escape for back.
  Quit from a run comes back to these screens.
- **The mode** (`Story/ChallengeMode.cs`): Act1 loads with a flag, as the walk mode does. No story beat, no cutscene, no
  softlock, no save machine, no checkpoint (and `SaveSystem` refuses to write in the mode). Every door open (the walk
  mode's code, now shared: `Act1WalkMode.StopScripts` and `OpenDoors`). mk_edgar, mk_sargon and mk_estate unlocked. No
  SHORT (`PsychicStats.NoShort`). The figures that the story holds until a beat stand awake at their posts. The rooms
  that no doorway reaches from H1 are not in the map: X1, R1 to R3, B1 and B2 (10 figures off). 52 rooms stay.
- **The run** (`Story/ChallengeRun.cs`): the outfit and the loadout of the pick, every bar full. The clock starts at her
  first move (a step, a turn, a dodge or a charge) and runs on game time. Enemies: every armed figure (25 at their posts).
  The response team: 3 waves of four (the reinforcement group of G2, then two new teams at the same place), one every
  120 s or 20 s after the field is clear, never in her sight. With the power armour of the Dining Hall: 38 enemies. The
  run ends at her death, or at the last kill after the last wave. A small HUD at the top: the time, the kills, the enemies
  left, the wave.
- **The result** (`UI/ChallengeResultUI.cs`, `Saving/ChallengeRecords.cs`): CLEAR or DOWN, the grade, the time, the kills,
  the damage taken, the MK used, the best. RETRY (the same outfit and loadout) and QUIT. The best run for each map and
  outfit goes to `challenge.json` beside the saves.
- **The pause menu** in a run: RESUME, RETRY, OPTIONS, QUIT.
- **The heavy armour carries 14 slots** (was 4; the guard 8, bare 4).

## PROPOSED (for Bruno)

The name CHALLENGE and its place, the slots 4 / 8 / 14, the loadout list (no SHORT capsule: the mode has no SHORT), the
default loadout (the slots full, one of each in turn), the bars full at the start, the waves (3 x 4, 120 s, 20 s), the
islands out of the map (the brain is not in map 1), the grade (par 20 min: S under 15 min with less damage than her full
HP, A in 20, B in 30, else C; a death D with half the enemies down, else E), the best (a clear beats a death, then the
faster), the clock on game time (the pause and the inventory stop it), Quit back to the challenge screens.

## Proof

- `tools/unity.sh test playmode ChallengeTests`: 3/3 (`runs/20261122-031510-test-playmode-600552`).
- After the change: PlayerBuildFlagTests 5/5, MenuLoopTests 6/6, SaveTests 11/11, HeavyArmourOutfitTests 3/3.
- The bot: `tools/unity.sh play Act1 Main_Menu challenge 900`, 10/10 steps, 8 stills.
- The sheet: `~/MEGA/glorified/renders/game/challenge/challenge_sheet.jpg`.
