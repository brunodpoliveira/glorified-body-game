# 2026-11-18: the Machina Ex Deus cabinet plays its attract mode

Bruno: "wire it into the cabinet screen in the game; that way when the time comes the level agent just needs to plop
this sucker into the game and the player can see the attract screen by interacting with it".

## For the level builder

1. Put `Assets/_Game/Prefabs/Props/PF_Machina_cabinet.prefab` in the room.
2. Turn it about the vertical axis only. The screen looks along the +z of the prefab.
3. Keep about 0.6 m of free floor in front of it. The reach of Interact is 1.3 m to `InteractPoint`.
4. In R1 (RULINGS round 275), put it far from the counter, out of the trigger of cutscene 11, and set the
   `counter` field of `ArcadeCabinet` to the attendant. With no `counter`, she does not ask for free play.

There is nothing more to wire. The prefab holds the stock cabinet P84a (nested), the screen face and `ArcadeCabinet`.

## What the player sees

- The attract loop (30 s, T56 take B, RULINGS round 273) plays on the screen of the cabinet from the start of the
  room. Its sound is 3D and low (Sfx channel, 0.35). The loop stops with the world (a pause, a log, a cutscene).
- The hint is "E  LOOK AT THE ARCADE CABINET". Interact shows the attract mode full screen in its 4:3 frame, on black.
  The world stops as for a log (`GameState.Reading`). The loop and its sound go on in the view.
- Interact or Back closes the view. The same press does not open it again.
- Her words (RULINGS round 275, RFab takes in `~/MEGA/glorified/dialogue/takes/p84a_machina_ex_deus_*`), in the
  message box: after view 1 her comment on the game (`afterViews[0]`), after view 2 the quarters (`afterViews[1]`),
  after a later view nothing. When the quarters line closes, she asks the attendant across the shop for free play
  (`askCounter`, four lines as subtitles). Only with a `counter` and before cutscene 11 (`mk_edgar_unlocked`).
  `powered = false` gives a dark screen and no Interact.

## How it is built

- The clip: `Assets/_Game/Screens/machina_attract.webm` (VP8 and Vorbis, 960x720, 24 fps, 5.9 MB). The Linux editor has
  no H.264. The source: `~/MEGA/glorified/renders/tests/T56_med_arcade_video/full/machina_attract_30s_b.mp4`. It is our own
  art: route 4 (our fighter pictures only) and our own panel. No Get Medieval picture went into it.
- `ArcadeCabinetSetup.Build` (menu GlorifiedBody > Props) builds the prefab. It finds the CRT on the mesh: the triangles
  whose three UV corners sit on the bright part of the emission map. The CRT is 0.52 x 0.40 m, its centre is 1.21 m
  high, and it tilts 40 degrees up. The face is a 4:3 quad (0.49 x 0.37 m), 3 mm in front of the glass.
  Run it again after a new stock import of P84a:
  `tools/unity.sh exec GlorifiedBody.Editor.ArcadeCabinetSetup.Build`
- `ArcadeCabinet` (`Scripts/Interaction/`): one video player on real time into one render texture. The face and the
  view show the same texture.

## Proof

`tools/unity.sh test playmode ArcadeCabinetTests`: 4 of 4 pass (the loop plays, the view opens and closes with
Interact, Back closes it, the shots). The shots: `~/MEGA/glorified/renders/game/machina_cabinet/` (the front, the side,
close, and the frame of the view). The overlay of the view is not in a shot: batch mode does not draw overlay canvases.
