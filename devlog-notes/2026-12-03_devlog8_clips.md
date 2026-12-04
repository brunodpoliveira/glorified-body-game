# Devlog 8: the six new clips (2026-12-03)

All clips are in `~/MEGA/glorified/renders/devlog/clips/latest/`, 1920x1080, 30 fps, with a `<name>_sheet.jpg` beside
each. The Act1 clips have the label "today's level"; the clip without the label is `<name>_nolabel.mp4`.

| Clip | Length | Bot | What it shows |
|---|---|---|---|
| orzabal_drop_stack.mp4 | 7.7 s | physics | She lifts box A with the left press. A right press lets it down on box B. The stack holds. |
| edgar_snap.mp4 | 13.8 s | edgar | The guard follows her. Close view: the mark flickers, he shakes, kneels, says his line and aims at her. |
| dark_room_countdown.mp4 | 25.6 s | dark | Lights out, a wrong unit, FAULT 5 to FAULT 1, the right order, the monitors one by one, the room lights 1.5 s later. |
| boss_aim_stagger.mp4 | 22.3 s | brain | The aim falls behind her walk (gap 6.4 m to 7.7 m), it locks and charges, her blast staggers it (68 damage), a grabber tell, a lunge that misses after a dodge. |
| dining_hall_cuts.mp4 | 16.0 s | act1clips_dining | She walks G18 from west to east through 6 camera cuts: nave, add0, add1, north_aisle, bay_north, bar. |
| death_screen_soldier.mp4 | 10.8 s | act1clips_death (cut) | The rifle soldier aims his laser, three rounds, she falls. The death stage: the soldier, the camera moves in, his line, the hint. Cut before the menu. |

## Notes for the script

- The Brain floor: when she stands still for 1 s, she walks slowly for 2.5 s, and a slow walk has no dodge. The clip
  measures the aim gap after the slow walk ends.
- The Dark room subtitle shows the placeholder recorder line ("RECORDER: PLACEHOLDER: ...").
- The death stage shows the dev note "PLACEHOLDER [...] killer: soldier_rifle" at the top left (a dev build shows it).
- The death screen counts real time. In a recording a frame takes about 0.25 s of real time, so the bot puts the screen
  clock, the camera move and the soldier's animator on the video clock. The game code did not change.
- For the death, the bot sets her to 1 HP with no second wind, as the tests do.
- G18 has 11 fixed cameras, not 12.

## How to record again

`tools/unity.sh record <Level> Main_Menu <bot> 900` in a 5G scope, with GB_CLIPS_DIR pointed at a staging folder.
Bots: physics, edgar, dark, brain, act1clips_dining, act1clips_death. Compile first in its own run: the compile and the
Act1 load in one process went past 5 GB once.
