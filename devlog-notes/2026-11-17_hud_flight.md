# 2026-11-17: the HUD in the AC3 flight look, the hide rule, no map in combat

Bruno's answers: `RULINGS.md` round 254. The rules: `DEMO_PLAN.md` §2.2.

## What changed

1. `PlayerHud.cs`: the AC3 flight look. Thin green lines and numbers, no panels, the round 129 fonts
   (`MenuStyle.Head` for the words, `MenuStyle.Body` for the numbers and the notices). HP red, MK in the colour of
   the capsule, SHORT yellow. A number after each bar. The level and the exp line over the bars. The power list at
   the bottom right under a green rule. The capsule counts and the outfit name are not on the HUD now.
2. The hide rule. The bars, the level and the power list sit in `PlayerHudCanvas/Readout` (a CanvasGroup). The
   readout fades out `HideSeconds` (10 s) after the last reason to show. A held reason: combat, a short, the brain
   fight, a charge, a bar at its warning level. A change: HP, an MK bar, SHORT that rises or drops in one step, the
   exp, a power switch, a drug used. The SHORT bar that falls by itself does not count. `Wake()` and `Sleep()` are for
   the bot and for scripts. The charge circle, the telegraph and the notices are not in the readout.
3. `CombatState.cs` (new): combat is the music state Combat or Tension, or a fight score. `CombatState.Override` is
   for tests only.
4. `MapScreen.cs`: `Open()` refuses in combat, and an open map closes when combat starts. Both call
   `PlayerHud.Say("NO MAP IN COMBAT")`. `CombatRefusals` counts them.
5. `BrainHud.cs`: the same look in the red of the brain. Corner brackets for the lock frame, a thin life track.

## Proof

1. `HudTests` (new, 6 tests) and `PowersAndBarsTests`: 61 of 61 pass. The first run also passed `OutfitTests`,
   `BrainFightTests`, `MapTests` and `ExperienceTests`.
2. The structural bot: 28 of 28 steps pass. New steps `hud_hides` and `hud_combat_map_lock`.
3. Shots: `~/MEGA/glorified/renders/game/hud_flight/` (`hud_flight_sheet.png`, `hud_flight_crops.png`).

## Not done

1. The full PlayMode suite did not run (it needs `GB_BATCH_TIMEOUT=5400`).
2. No shot of the brain-fight HUD.

## Rounds 257 to 260: the power symbols, the plates, no blink

1. The power list shows one square AC3 symbol for each power, tinted in its capsule's colour
   (`Resources/UI/Hud/UI_power_*.png`, made by `~/MEGA/glorified/production/tests/T46_main_menu/scripts/power_symbols.py`).
   WARSPITE: two shock waves hit an I. EREBUS: a flame. ORZABAL: a figure holds a box in the air. EDGAR: a dizzy face.
   The selected symbol is large on a plate in its colour, with its key number under it.
2. Every word of the HUD has a dark plate (`PlateColour`) that fits its words. `UpdatePlates` places them each frame.
3. Nothing on the HUD blinks: the SHORT countdown, the LOW and HIGH words and SECOND WIND stay on.
4. Proof: `HudTests.PowerSymbols_PlatesBehindTheWords_NoBlink`. The HUD tests passed 61 of 62. The failure is
   `Telekinesis_TheFloaterStaysPut_WhileSheChargesAtAnother` (a drift of 0.127 m, the limit is 0.1 m), not a HUD test.
   The structural bot passed 28 of 28. Shots: `~/MEGA/glorified/renders/game/hud_flight/r257/`.

## The ticks over the fill (Bruno: "they should be in front so player can judge at a glance hlow much left")

The 25, 50 and 75 % ticks were made before the fill, so the fill hid them. Now `Bar()` makes them after the fill, across
the full height of the bar: a light 2 px line on a dark 4 px line. The brain life bar gets the same ticks. Proof: the
structural bot passed 28 of 28. Shots: `~/MEGA/glorified/renders/game/hud_flight/r261_ticks/`.
