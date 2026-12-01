# The practice beach loads the level, and the game goes in by itself (round 558)

Bruno (round 558): "no; the beach is a disguise to the loading, dummy. so it's meant to be loading the level as the player is on the
beach, and transition to the level (it wasn't even supposed to be a key press) when loading is complete". Before: "black beach training
says READY even when the level is not actually fully loaded". This replaces round 533 item 4 (the READY prompt and the key).

## What is built

`UI/LoadingScreen.cs` (`LoadWithPractice`, `RunWithPractice`): CONTINUE, LOAD, the in-game LOAD and the TEST ROOMS buttons.

1. Behind the first LOADING screen: the beach, the list of the level's assets, the code, the shader variants, the sounds, the
   first-hit assets, the fonts. Each of these loads or compiles in pieces of up to 1.2 s that cannot be cut.
2. The screen fades and she plays. The corner line shows LOADING and the share. No READY, no key. Under the beach:
   - the level's assets (editor only), 4 ms a frame (`BeachBudgetMs`);
   - the read of the level (additive, not active yet): ONE FRAME of 2 to 4 s in the editor;
   - the activation, with the level HELD: ONE FRAME of 1.8 to 2.5 s in the editor. The level's roots go inactive in its sceneLoaded
     call, after Awake and before any Start: no second Lucy, no level music, no AI, no second camera. The props become breakable
     there (as on a plain load: 0.5 to 0.75 s; it was 2 to 3 s in the black of the switch). The other sceneLoaded listeners do not
     hear this load. The beach's camera director goes first (the level's director destroyed itself in the first probe).
   - its music and figure prefabs, then the textures and meshes of its renderers.
3. The switch, by itself when all is done (at least 1.5 s on the beach, `MinBeachSeconds`, PROPOSED): a black fade, the beach
   unloads, the level is the active scene, its roots come back, its sceneLoaded listeners hear a single load (the save applies, the
   music starts), the light probes join, the Starts, the cover map, the effect pools, then the camera tour, now of about 73 cameras
   (every camera that sees her room, then the cameras that see the most rooms until each room is seen two times; was 311). The fade
   opens on play.
4. THE MODE, one setting: `LoadingScreen.HeavyBeforeBeach`. False (the default) = the read and the activation on the beach, as above.
   True = they run behind the first screen, and the beach has only the textures. The bots set it with `GB_BEACH_HEAVY_FIRST=1|0`.
   `GB_TOUR_FULL=1` gives the full tour.
5. `PracticeBeach.Hold` (tests and bots) keeps her on the beach after the load.

`Story/PracticeBeach.cs`: the READY line, the key and `Continue()` are gone. `Debug/DevRoomStart.cs`: it waits for the switch.
Bot `beachload` (`Automation/BeachLoadBot.cs`): `GB_BEACH_HEAVY_FIRST=0 tools/unity.sh play Main_Menu Main_Menu beachload 900`.

## The two modes side by side (bot beachload, Act1 through ACT 1: DINING HALL, editor batch, 2026-12-01 04:07 and 04:09)

| | B: on the beach (default) | A: heavy first |
|---|---|---|
| First screen | 4.6 s | 17.0 s |
| Beach | 11.2 s | 1.9 s |
| Beach freezes over 0.5 s | read 2.56 s, activation 2.45 s | none |
| Beach worst other frame, p95 | 263 ms (music), p95 17 ms | 74 ms, p95 7 ms |
| Black of the switch | 4.2 s | 3.0 s |
| LOAD to play | 20.2 s | 21.8 s |
| G18 play, 15 s: worst, p95 | 122 ms, 13 ms | 96 ms, 10 ms |

Before (round 533 flow, the same bot): first screen 2.8 s, beach with a 6.6 s freeze, READY and the key, then 15 s of loading screen
(the full tour 5.5 s). The black of the switch went from 9.5 to 12 s (full tour, props in the black) to 3.0 to 4.2 s. The tour of 73
cameras: G18 worst frame 96 to 122 ms (the full tour: 129 to 142 ms; no tour: 274 ms).

Stills for Bruno: `~/MEGA/glorified/renders/game/act1_slice/beach_load_2026-12-01/mode_a_beach_load.png` and `mode_b_beach_load.png`
(the first screen, the beach with the LOADING line, the start of the switch, G18).

## Open

- Bruno picks the mode (B is the default: closest to his words; its two freezes are an editor cost, a player build reads on its
  loading thread; not measured, rule 10).
- PropBreakables at the scene build: not done. Its install keeps run-time state (the spark list, the counts, the reskin of old
  breakables) and Act1.unity is patched by other sessions tonight. It now runs when the level wakes (0.5 to 0.75 s), not in the black.
- The tour covers each room two times: a first sight in a room far from G18 is not measured (the H7 first sight was the case of
  round 477).
- `MinBeachSeconds` 1.5 s: PROPOSED.
