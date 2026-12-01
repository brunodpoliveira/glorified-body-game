# The practice beach loads the level, and the game goes in by itself (round 558)

Bruno (round 558): "no; the beach is a disguise to the loading, dummy. so it's meant to be loading the level as the player is on the
beach, and transition to the level (it wasn't even supposed to be a key press) when loading is complete". Before: "black beach training
says READY even when the level is not actually fully loaded". This replaces round 533 item 4 (the READY prompt and the key).

## What is built

`UI/LoadingScreen.cs` (`LoadWithPractice`, `RunWithPractice`): CONTINUE, LOAD, the in-game LOAD and the TEST ROOMS buttons.

1. Behind the first LOADING screen: the beach, then the level's assets (editor only, `EditorAssets`), the read of the level
   (additive, not active), the activation with the level HELD, its music and figure prefabs, the code, the shader variants, the
   sounds, the first-hit assets, the fonts.
   - HELD (`ActivateHeld`, `HoldLevel`): the level's roots go inactive in its sceneLoaded call, after Awake and OnEnable, before any
     Start. So no second Lucy, no level music, no AI, no second camera. The other sceneLoaded listeners do not hear this load (the
     listener field of SceneManager is held for the activation). The beach's camera director goes first, so the level's own director
     keeps its Awake (the probe found that the level's director destroyed itself). A root that the level's Awake made in the beach
     scene moves into the level.
2. The screen fades and she plays. Under the beach, 4 ms a frame (`BeachBudgetMs`): the textures and meshes of the held level. The
   corner line shows LOADING and the share (80 % when she starts, 95 % when only the switch is left). No READY, no key.
3. The switch, by itself when all is done and the beach has shown 1.5 s (`MinBeachSeconds`, PROPOSED): a black fade, the beach
   unloads, the level is the active scene, its roots come back, its sceneLoaded listeners hear a single load (`Dispatch`: the save
   applies, the music starts, the props become breakable, as on a plain load), the light probes join, the Starts, then the cover map,
   the music list, the effect pools (they live in the active scene) and the camera tour. The fade opens on play.
4. `PracticeBeach.Hold` (tests and bots) keeps her on the beach after the load.

`Story/PracticeBeach.cs`: the READY line, the key and `Continue()` are gone. `Debug/DevRoomStart.cs`: it waits for the switch (its
300 s cap counts from the switch). Bot `beachload` (`Automation/BeachLoadBot.cs`): `tools/unity.sh play Main_Menu Main_Menu beachload 900`.

## Why the heavy steps are behind the first screen (measured, Act1, editor batch)

The editor does not read a scene on a loading thread. These steps stop the main thread in one frame each:

| Step | One frame |
|---|---|
| The read, with no asset load first (the round 533 beach) | 5.5 to 6.6 s |
| The read, after the asset load | 2.4 to 4.3 s |
| The activation (Awake of the whole level) | 1.8 to 3.1 s |
| The sceneLoaded listeners at the switch (PropBreakables 2.3 to 3.0 s of it) | 2.7 to 3.5 s |
| The Starts | 1.1 to 1.7 s |
| One asset, one method, one shader variant, one music folder | up to 0.5 s |

A beach cannot hide a frame of seconds. So the read, the activation and the one-piece loads run behind the first screen, and the
listeners, the Starts and the camera tour run in the black of the switch (they need the level active). `LoadingScreen.HeavyBeforeBeach
= false` puts the read and the activation on the beach (then the beach freezes 2 to 4 s two times).

## Numbers (bot beachload, Act1, ACT 1: DINING HALL)

See the report of round 558 for the final run. Run 4 (03:20): first screen 15.7 s, beach 2.0 s (worst frame 404 ms at the first frame
of play, p95 11 ms), black of the switch 9.5 s (listeners 3.2 s, Starts 1.3 s, tour 4.9 s), LOAD to play 25.5 s, play in G18 for
15 s: worst frame 142 ms, p95 18 ms. TrainingRoom (PracticeBeachTests): black of the switch 0.4 to 0.5 s.

## Open

- The black of the switch (Act1, editor) is 9 to 12 s: the camera tour (4.9 to 6.9 s), PropBreakables at every load (2.3 to 3.0 s)
  and the Starts (1.1 to 1.7 s). To make it short: a tour of fewer cameras (one or two a room) or none, and the props made breakable
  once in the scene build instead of at each load.
- A player build reads on its loading thread: there `HeavyBeforeBeach = false` can put the read under the beach. Not measured (rule 10).
