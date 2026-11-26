# 2026-11-25: rounds 399 and 400, the walk of the whole level

Bruno walked Act1 and sent 20 screenshots and 7 INSERT frames. His words: `RULINGS.md`, rounds 399 and 400. Each report was checked
against the code before an edit.

## The frame rate ("15-20 fps")

Measured with the new bot `tools/unity.sh play Act1 Main_Menu perf 900` (GTX 1050, 1080p, the main camera drawn to a target, a one-pixel
read that waits for the GPU). Before: H4 71 ms (14 fps), G5 69 ms, W4 53 ms, G18 48 ms. The scripts alone: 3 ms.

What the time was not: the lamps (3 ms of 71), the textures, the reflection probes, the post-processing, the physics, the canvas.

What it was (H4):
| Step | Frame |
|---|---|
| as it was | 70.6 ms |
| no SSAO | 46.2 ms |
| and no opaque texture copy (nothing in the level reads it) | 38.2 ms |
| and no depth texture copy (nothing in the level reads it) | 22.9 ms |
| and the depth before the colour | 15.6 ms |

The last row is Unity's own Depth Priming. It writes an engine error each frame on OpenGL, so it is off.

Changes: `PC_RPAsset` asks for no opaque and no depth texture (a feature that needs depth asks for it: `ConfigureInput`). SSAO only on
Ultra, half size. `RoomTracker` turns off the lamps of the rooms that are not drawn (530 lights, 253 with shadows, were always on). Textures
stream (budget 420 MB). Bruno's editor ran ULTRA: a saved ULTRA goes back to HIGH one time. Vulkan: 108 ms on H4, worse.

A wrong turn: our own depth pass added about 100 ms a frame (on and off in one run: H4 143 and 32 ms, G18 109 and 18 ms). For one hour the
agent blamed a full graphics card and an open browser without a test. The card does run near full (peak 1953 of 2048 MB), but that was not it.

## Why the level looked flat ("sauceless")

1. Every reflection probe held Unity's default navy background, (0.02, 0.05, 0.12), in all 57 rooms: `BakeReflectionProbe` draws only
   things with the Reflection Probe Static flag, and almost no wall or floor has it. All steel, glass and glossy floors reflected navy.
   Fixed in `Act1World.BakeProbes` (`renderDynamicObjects`, black background). This was a fault, not the missing bake.
2. No bounce light (no bake, round 280). True, for later.
3. No post-processing at all: the grade of the B look (T26, `GB_RemakeGrade`: bloom, tone mapping, vignette, grain) is not in Act1.
   Comparison stills: `Act1Sauce.Stills -gbGrade 1`. Open for Bruno.

## The light that changed

Not alt-tab: the cold touch of the building's hand (round 58). The walk mode turns it off now, and it counts only the time with the window
in focus.

## Effects

`Rendering/Lightning` and `BodyDischarge` (the short, mk_sargon), `Player/ShockArc` forked, `Rendering/FireFx` (a flipbook of our own fluid
simulation, `tools/fx/flame_flipbook.py`), victims char with a property block, `Interaction/Sprinklers` (each dry room: heads on the ceiling,
water, steam, the bell for 20 s, a fire of the room goes out after 7 s; mk_erebus keeps its damage), the levers of the fire doors are P40a.

## Puzzles

Statues: `Interaction/HandTruck` in U1 and `HandTruckLoad` on the copies (no MK). The ring: base I north-east, clockwise. `ACT 1: PUZZLES` in
TEST ROOMS (`Story/Act1PuzzleMode`): no armed figure, the items they carried lie on the floor, every lock and beat as in the game.

## Rooms

`Editor/Act1/Act1Finish.cs` (screens, sinks, sheets, the desk's shape, G16, G19, W15, movable chairs), `Act1Rooms399.cs` (H6, G3, G4, G9b,
G13b, G18), `Act1Logs.cs` (the carriers of the logs), `Editor/Props/BuiltProps.cs` (the built props).

Tried and not kept (one run each, on and off): the normals pre-pass with priming (no gain), deferred rendering (no clear gain). Two runs of the
same settings differ by up to 13 ms (G18: 18 and 31 ms) while other programs use the card, so a small difference proves nothing.
