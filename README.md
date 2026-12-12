# THE GLORIFIED BODY (the game)

A tank-control horror game in Unity 6, a refinement of Galerians (PS1, 1999). Lucy, a young adult woman with no
memory and three psychic powers, escapes the cult's lab. Steam, PC, keyboard and mouse.

## Status

Build order steps 1 to 3 (2026-10-20): the Unity project, the menu loop (main menu, pause, options with key
remap, difficulty presets and modifiers, death screen), the batch harness and its tests, tank controls with a dodge,
fixed cameras per room, the auto-lock with a target switch, the circle charge with the three powers, the HP /
MK / SHORT bars, the short, the drugs, and a dummy shooter with the telegraph. The cast (2026-10-21): the nine
character models of the demo are in the greybox room, Lucy on the tank controls with idle, walk and run, the
guard and the soldier as the dummies, the other six along the north wall.

Next: step 4, the look test (one room greyboxed, then dressed two ways).

## The characters

The models come from the RFab 3D Studio (T19, `~/MEGA/glorified/renders/tests/T19_characters/models/`), 2,500
triangles each, a mixamo rig, idle, walk and run. `tools/characters.sh` turns each one into an FBX plus a 1024 px
base colour under `Assets/_Game/Characters/Models/` (Blender 5.2 in the background), and measures the travel of
each clip into `<class>.clips.json` (`tools/characters_clips.py`). Then
`tools/unity.sh exec GlorifiedBody.Editor.Characters.CreateCharacterAssets.BuildAll` makes the materials, the
animator controllers, the prefabs, the catalog in `Resources/Characters/` and rebuilds the scenes. The FBX, the
base colours and the measurements are in the repository, so a clone needs no Blender. The walk and the run of
T19 travel across the floor in the source: the import reads the measurement and gives that travel to the root
motion, which the Animator does not apply, so every clip plays in place (an EditMode test checks each FBX, a
PlayMode test samples each class). The single-pose states (dodge, aim, stagger, fall, death) use Invector's
humanoid clips. Without the Invector package they play the idle.

## The look test (build order step 4)

Two scenes, built by `tools/unity.sh exec GlorifiedBody.Editor.LookTestSetup.BuildAll` (menu GlorifiedBody >
Build Look Tests), then `tools/unity.sh exec GlorifiedBody.Editor.LookTestSetup.BakeAll` for the bounce light
(the CPU lightmapper, minutes):

- `Assets/_Game/Scenes/LookTest.unity`: the Gallery of floor 1 (raw concrete, planters, hard pools of light),
  Lucy, two figures, four fixed cameras.
- `Assets/_Game/Scenes/LookTest2.unity`: the skylight corridor (concrete, three light shafts, ferns, vents and
  tubes), the recovery room (white tile, one panel light, the bed with the cut straps) and the therapy gym (tile,
  the wall of CRTs, the parallel bars, the mirror, the padded dummies), Lucy, three figures, seven cameras.

F11 loads the next look room (from the training room: the Gallery, then LookTest2, then the Gallery again).
F3 cycles the four dressings, the label at the top left names the one on screen. A room opens in the third
one, Bruno's pick of 2026-10-22:

1. Greybox: flat grey, the stock renderer.
2. RealTime: the textures and the spots live every frame, no bounce light.
3. RealTimeBaked (THE LOOK): the same plus the baked bounce light (the lightmaps of the room, the probes for
   the figures).
4. Plate (rejected, a reference): the room rendered once per camera (the bounce, ambient occlusion, 4096 shadow
   maps) into a plate, then each frame draws the plate, the room as depth only and the characters over it.

The frame is 1080p. The LOOK option in Options > Display picks the finish for every room: Authentic (the
32-level Bayer dither on the background, the characters keep their colours through a stencil mark, no
anti-aliasing) or Clear (no dither, MSAA 4x and SMAA). `LookQualityApplier` on the gameplay systems follows it.

The renderers (GB_Full, GB_Expensive, GB_Plate next to the stock one on the URP assets), the materials
(Simple Lit, one colour map each, the relief painted in the picture), the probes, the lighting settings and the
scenes come from `LookTestSetup`. The textures are 2K: `tools/look_textures.sh` (RFab Nano Banana Pro, ten
surfaces, the fern keyed to alpha by `tools/look_fern_alpha.py`) and `tools/look_textures_procedural.py` (the
gear emblem, the CRT face, the light panel, plus a tileable fallback for every surface). The look bot,
`tools/unity.sh play LookTest Main_Menu look 400` (or `LookTest2`), saves every camera in every dressing at
1080p plus a run through the zones, and the frame time; `tools/look_sheets.sh` makes the contact sheets.
Tests: `LookTestAssetsTests` (EditMode), `LookTestGalleryTests` and `LookTest2Tests` (PlayMode, with the
camera coverage test: every floor point is in the frame of the camera its zone picks).

## The tutorial (build order step 5)

`Assets/_Game/Scenes/Tutorial.unity` is the therapy gym as the investors' demonstration: the recorded presenter
asks the subject for each faculty on the padded dummies, in nineteen steps (the walk, the run, the dodge, the
target switch, mk_warspite (blast), mk_erebus (fire), mk_orzabal (telekinesis) with the throw and the slam, a
crate to lift and throw, the bullet catch, a capsule, a log to take and read, the
scan of the door (a picture), the key, the locked door, the inventory, the scan of the monitors (a clip), the
short, complete).
`TutorialDirector` runs the steps, `TutorialPromptUI` shows the line and the hint with the bound keys. The
TUTORIAL button of the main menu opens it. F2 skips a step. Built by
`tools/unity.sh exec GlorifiedBody.Editor.TutorialSetup.BuildTutorial`, then `TutorialSetup.BakeTutorial` for
the bounce. The bot: `tools/unity.sh play Tutorial Main_Menu tutorial 400` (a shot per step). Tests:
`TutorialTests` (PlayMode), `TutorialAssetsTests` (EditMode). The later features (the log, the scan, the props,
the enemies) add their steps here.

The AI test room, `Assets/_Game/Scenes/AiTest.unity` (2026-10-23), holds three FSM soldiers: Invector's AI body
on the T19 models with our own FSM asset (`Assets/_Game/AI/FSM_GB_Soldier.asset`, it opens in Invector's FSM
window). Each soldier sees Lucy, walks to a firing spot, stops, aims with the telegraph (the laser, the circle),
fires, and walks again: it moves or shoots, never both. The power armour is heavy. The AI TEST button of the main
menu opens it. Built by `tools/unity.sh exec GlorifiedBody.Editor.AiTestSetup.BuildAiTest`. The bot:
`tools/unity.sh play AiTest Main_Menu ai 300`. Tests: `EnemyAiTests` (PlayMode).

## Open the project

1. Unity 6000.3.15f1, URP.
2. The paid Asset Store packages are not in this repository. Import them before you open the project, in this
   order: Invector Third Person Controller (Shooter Template), Invector FSM AI Template, Gore System URP
   (That Individual). Without them the gore and Invector bridge scripts do not compile.
3. Open the folder in the Unity Hub. Press Play in `Assets/_Game/Scenes/Main_Menu.unity`.
4. In the training room: W/S walk, A/D turn, Shift runs, Space dodges, Tab switches the lock target, hold LMB to
   charge the selected power on the target, RMB is the defensive use of the power (mk_orzabal: a bullet near
   her goes back at the shooter). With an enemy in the air, turn to aim and press LMB again to throw it, or
   charge it full to slam it. 1, 2, 3 select mk_warspite (blast), mk_erebus (fire), mk_orzabal (telekinesis).
   With mk_orzabal selected, Tab also picks the crates: lift one and throw it at an enemy. A heavy target says
   "TOO HEAVY". Q uses a drug. E interacts: it asks before it takes an item
   (E again takes it, S leaves it), opens a log for reading, and opens a locked door with its key. F is the psychic
   scan (close to the object): a picture or a short clip. I opens the inventory over the frozen room: key items
   take no slot, pills and objects take one slot each (nude 4, guard 8).
   Space plus a direction key, or a double tap on a direction key, dodges that way. With a full SHORT bar, LMB or
   RMB starts the short: 16 s of shocks, she walks slowly, no run, no dodge. F4 kills Lucy (shows the death
   screen). F11 loads the next look test room (F3 cycles its dressings there). F5 fills the SHORT bar, F6 starts the
   short, F7 refills her and gives drugs, F8 and F9 take and give
   25 MK. F1 hides the status line. Esc pauses.

## Batch tools (no editor open)

All Unity runs go through `tools/unity.sh`. It has a RAM gate, one batch slot for the machine, and a log triage.
Each run writes `runs/<id>/` with `editor.log` and `summary.json`.

| Command | What it does |
|---|---|
| `tools/unity.sh compile` | Open, compile, quit. CLEAN or DIRTY. |
| `tools/unity.sh test editmode` | NUnit EditMode tests. |
| `tools/unity.sh test playmode` | The play-mode tests (the menu loop). |
| `tools/unity.sh exec GlorifiedBody.Editor.MenuLoopSetup.BuildMenuLoopScenes` | Rebuild the two scenes from code. |
| `tools/unity.sh exec GlorifiedBody.Editor.CreateDifficultyModules.CreateAll` | Rebuild the difficulty assets. |
| `tools/unity.sh play TrainingRoom Main_Menu structural 300` | The bot plays the menu loop. Writes `playthrough.json` and shots. |
| `tools/unity.sh shots TrainingRoom` | Still frames from the ShotPoints of a scene. |
| `tools/unity.sh sanity TrainingRoom` | Static checks of a scene. |
| `tools/unity.sh import <file.unitypackage>` | Import an Asset Store package headless. |

Close the Unity editor before a batch run. The wrapper refuses to start when an editor holds the project.

## Layout

| Path | Content |
|---|---|
| `Assets/_Game/Scripts/<Subsystem>/` | Game code, namespaces `GlorifiedBody.<Subsystem>`. Only `Integration/Invector` may use `Invector.*`. |
| `Assets/_Game/Scenes/` | `Main_Menu`, `TrainingRoom`. Built by `MenuLoopSetup`, never hand-edited. |
| `Assets/_Game/Tests/` | EditMode and PlayMode tests. |
| `Assets/_Game/Resources/` | Difficulty modules, death screen content. |
| `tools/` | `unity.sh`, `log-triage.py`, `log-noise.txt`. |
| `tools/settings-baseline/` | Known-good copies of the project settings files. The wrapper restores one when a Unity run or a package import resets it. |
| `devlog-notes/` | What was built each step, for the weekly devlog. |

Design canon and story live outside this repository (Bruno's design folder). The code of the menus, the remap,
the difficulty modules, the death flow and the harness comes from Project Warspite (the same author).

## License

GPL-3.0 for the code in this repository. The Asset Store packages keep their own licenses and stay out of git.
