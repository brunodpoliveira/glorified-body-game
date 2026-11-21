# The Hold softlock rework (2026-11-21)

The spec: `~/MEGA/glorified/DEMO_PLAN.md` §10.6 item 2 ("The softlock", "The softlock checkpoint", "Too little MK for the
ride", "The lesson on screen"), the H5 row of the room table, cutscene `game/cutscenes/02c_the_softlock.md`. Bruno's words:
`RULINGS.md` rounds 296, 297, 303, 307, 313, 314, 316, 317 and 319.

## What is in the game now

- `Interaction/HoldSoftlock.cs` on the steel gurney. Two triggers:
  1. The gurney falls into the gap before EXTEND while she is on the Hold's side. `LostProp` finds the fall (as before) and hands
     the softlock to `HoldSoftlock.Begin(Cause.Fall)`.
  2. In the airlock H5, with the glass door open and the tube not out, she lifts the gurney with mk_orzabal and the bar holds
     less than 40 MK. A capsule left to her (one carried, or the spare capsule of H5 not taken): only the warning (the HUD
     warning beep, the bar flashes red with a mark at 40, the gurney shakes 0.6 s; the lift costs nothing). No capsule left:
     the gurney shakes on the tile for 2 s and does not rise, then the cut to 02c. A lift in the Theater never starts it.
     The hook: `TelekinesisLift.Refusals` (a check before any lift starts; the gurney's check gives back the MK and the SHORT the
     lift spent), and `PsychicPowers.OnResult` "no_nalcon" (a bar under the lift's own cost).
- No death, no death screen. Cutscene 02c plays (`Resources/Cutscenes/cutscene_02c_the_softlock.asset`, built by
  `DemoHold.SoftlockCutscene` from the writer's script): eight dark cards S1 to S8 with the stage directions, the night nurse's
  line, then the rewind (S8 to S1, 0.16 s each). 27.6 s. The asset keeps the file id of the old card `cutscene_hold_gurney_lost`.
- The restore, while the cards hide the room: only she and the gurney go back to H5 (`Softlock_Her_Spot`,
  `Softlock_Gurney_Spot`). The world stays as it is: the dead stay dead, the flags stay, no beat runs again. The glass door
  stays open. Her mk_orzabal bar fills up to 40 MK; a bar above 40 stays.
- The hint card (`UI/SoftlockCard.cs`, `SoftlockHintCard`) after the first softlock only (story flag
  `hold_softlock_lesson`), over the held frame of H5: the world waits (the reading state) until Interact closes it. The words
  of round 319, word for word. No title line.
- The softlock checkpoint `Checkpoint_H5_Airlock`: a checkpoint box at the glass door under a FlagGate of
  `hold_airlock_open`. It saves when the card opens the door, into the checkpoint slot only (`SaveSystem.SaveCheckpoint`). A load
  of it starts her at her restore spot, and `HoldSoftlock.Start` puts the gurney by her.
- The old path is gone: the H1 frame with four presses (`LostProp.restrapIn`, `UprightRestraint.Restrap`).
- The floor sign at the gap (round 314): "CAUTION: 100ft DROP", and under it "PLEASE WAIT UNTIL TUNNEL IS FULLY EXTENDED AND
  LOCKED BEFORE PROCEEDING" (read from DEMO_PLAN §7). The gap stays 12 m.
- Stills: `tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Stills.Softlock` -> `runs/stills/softlock/` (every H5 camera, a
  view from behind her as S9, the floor sign, and the H5 camera with the card).

## PROPOSED (built as defaults)

- The checkpoint saves when the card opens the glass door.
- The places: she at (5.9, 35.15) facing the glass door, the gurney at (5.85, 36.45) along the gap.
- A bar above 40 MK stays as it is at the restore.
- The low-MK check needs her in H5 with the glass door open ("past the glass door").
- The shake: 2 s before the cut, 0.6 s for a warning. The red flash and the 40 mark are drawn over the HUD's MK row from a new
  file (the HUD itself is not changed).
- The H5 lift still costs 10 MK (`PsychicPowers.LiftCost`) as built since the surf became plain physics; 40 MK is the gate.
- 02c: the halon horn stands in for the alarm of the Hold, the gas hiss under S4; the cards' speaker is PLACEHOLDER.
- The hint card's key line "E  continue".

## Not done

- The alarm played backwards under the rewind: no sound for it yet.
- The stills S1 to S9 and the animated cut S4 to S5 (art, not in this job).
- `Demo.unity` is not rebuilt (it is old; `DemoWorld.BuildAll` brings the new softlock there).
- DEMO_PLAN §10.6 item 2, "The build today", is for the writer to update.

## Tests (all through tools/unity.sh, 2026-11-21)

- BuildAll `runs/20261121-094802-exec-191875` (clean), BakeAllProbes `runs/20261121-100835-exec-193396` (clean).
- Act1Tests part A 9/9 `runs/20261121-101024-test-playmode-193941`.
- Act1Tests part B 6/6 `runs/20261121-101252-test-playmode-194394`, with the new `TheSoftlock_` (the fall, the restore, the
  world kept, the card once, no death screen): the gurney 1.30 m from her and 0.85 m from the edge, it cuts nothing, the bar 25
  to 40, then 70 stays 70, the two dead of H3 stay dead, only 02c plays.
- HoldSoftlockTests 4/4 `runs/20261121-101515-test-playmode-194853`: the checkpoint (checkpoint slot only, a load puts the
  gurney by her), the low-MK lift (two warnings while a capsule is left, the refused lift costs nothing; then the shake 2.00 s,
  rose 0.000 m, the cut at 2.04 s, the bar 40; the next lift works), the Theater lift with 20 MK (it lifts, no softlock), the
  sign, the 12 m gap and 02c (17 shots, 27.6 s, the rewind 8 x 0.16 s).
- BrainFightTests 16/16 `runs/20261121-101624-test-playmode-195246`, CharacterImportTests 56/56
  `runs/20261121-101737-test-editmode-195616`, Act1FrameRuleTests 1/1 `runs/20261121-101807-test-editmode-195939`.
- The walk `play Act1 Main_Menu act1walk 3600`: 127 of 127 legs, 1077 m, 58 rooms, clean
  (`runs/20261121-101835-play-196253`).
- Stills: `~/MEGA/glorified/renders/game/act1_slice/softlock_r319/` (Cam_H5_00_card.png is the restore frame with the card).
