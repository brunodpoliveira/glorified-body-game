# 2026-12-04: the airlock signs, the card readers, the unlit pickups

Bruno played Act1 in the editor and asked for four fixes: "fix the placards near the hold (they are behind/below the glass and some are
going over the wall and floating)", "have card reader accept card of hold tube (as of now I need to be in the center of the tube to see
prompt)", "have card readers be final object", "make interactable objects like recorders pills etc have no illumination like the physics
objects". After the first stills: "make the signs bigger if possible; also the 100ft drop placard is also behind the glass", and "the
interactable objects should have no lighting, just like the physics objects; that way they're always visible and clearly demarcated no
matter what happens".

## What is built

All in `Editor/Act1/Act1HoldFixes.cs`. `Act1World.Build` calls `World` after `Act1PlayFixes.World`, so the next BuildAll gives the same
level. `Patch` applied it to the saved `Act1.unity` and `Act1_Ward.unity` with no rebuild (nothing here is in the NavMesh).

- The signs of the airlock H5. The airlock is a glass cell. Its west wall is two narrow glass panels (1.15 m) beside the round door.
  Before: SECURITY CARD REQUIRED (1.36 m wide) ran 0.28 m past the corner post, out of the cell, into the air. The tube warning and the
  SEALED panel stood behind the posts and under the ring of the round door. The first fix put each sign on its narrow panel, so the
  signs became small. Now SECURITY CARD REQUIRED and SEALED are on the glass door, as on a real airlock door. They are in the
  opening of the ring. SEALED keeps its lockdown gate (a new gate on the door). The tube warning is at the top of the north panel. One
  scale moves the whole sign (plate, face, words). `Cam_H5_00` shows each sign whole.
  - SECURITY CARD REQUIRED: 1.70 x 0.37 m (before: 0.80 x 0.17 m).
  - SEALED. LOCKDOWN IN EFFECT.: 1.20 x 0.32 m (before: 0.63 x 0.17 m).
  - TUBE CONTROL IS ON THE LANDING: 0.75 x 0.32 m (before: 0.73 x 0.31 m). The north panel is narrow.
- The door signs hide when the card opens the door. Bruno asked: "they disappear when it is unlocked right? otherwise they'll just
  keep floating in mid-air". The leaf slides 2.5 m north. At the end of the slide, no wall box holds the signs (a test showed z 37.15
  to 38.85). So a gate on the leaf, `Gate_Door_Shut`, shows them only while the flag `hold_airlock_open` is down.
- The floor sign (100 FT DROP). Cause: the decal was 2 mm over the floor. The glass floor of the cell is at 3 mm, so the glass was
  over the decal. Two white bars of the floor frame also crossed it. Now the decal is 2 mm on the glass, and the bars stop at its
  edges.
- The reader takes the card. Cause of the fault: the reach of the glass door was measured to the middle of its leaf (range 1.8 m). The
  gurney by the door is an Interactable of the same priority and nearer to her, so it took the key. She had to stand in the doorway.
  Now `LockedDoor.point` is the reader, range 1.4 m, and `LockedDoor.priority` 2 (a new field, default 1). The greybox `DemoHold.H5` does
  the same.
- Every card reader is the stock door keypad (P107f, round 293): the airlock, W3, the two at W10, S1. The keypad stands on its wall where
  the white box was, its face out. A small LED over its face shows the state. `LockedDoor` makes it red until the card works there, and
  green after. Before, only a coded door changed colour. The white box keeps its collider and its name. Its renderer is off.
- Every pickup is unlit, as the crates (`GB_Prop_Crate`). It has no light or shadow on it. Its texture and colour show at full value,
  so it is clear in a dark room and in a bright room. `Act1Logs.PickupMaterial` makes the unlit copies (URP Unlit, the texture and the alpha
  clip kept), and the capsules use them too. `Act1HoldFixes.UnlitPickups` changes every material slot of every pickup in the scene.
  The e-mail screens and the text stay as they are. The first fix (no emission, lit) was wrong: Bruno wanted no lighting at all.
  The patch made 107 material slots unlit. The four readable notes that are pickups (W15 leftovers, W15 handbook, G8 IT note, G16
  riser note) have unlit paper. Their words keep the sign text shader.

## Tests

`Tests/PlayMode/Act1HoldFixesTests`:

- The three signs are larger than before. The door signs hide when the card opens the door. Each is on the door's glass (inside the ring's opening) or on the wall's glass. Each
  is in the cell and in the frame of `Cam_H5_00`.
- The floor sign is on the glass floor. No frame bar is over it.
- The reader takes the card with the gurney nearer to her. The doorway does not. The LED is red, then green.
- Every reader is the keypad on a wall with its LED.
- Every pickup material is unlit (screens and text excepted).

`EditMode/Act1SignTests` measures the floor sign from the glass floor.

Stills: `~/MEGA/glorified/renders/game/act1_slice/hold_fixes_2026-12-04/` (`probe_*` before, `after_*` after).

## The round door: the beacons, the struts, the seam

Bruno asked: "is there a final object for the placeholder red alarm + vertical struts?", then "Both". In the stills he saw two more
faults: "the edge of the wall has this black material and that's what we're seeing", and "why is there a seam on this part of the
tube?".

- Two stock beacons replace the red bar of the greybox (`Lockdown_Lamp`). The beacon is T51 round 14, P112a ("Flashing Light «MAYAK
  C12-55M»" by epavlenko, CC BY 4.0), with its dome painted red. They stand on steel brackets on the side walls (south and north),
  40 cm from the west corners, 2.30 m up. In the lockdown (`hold_lockdown`) the gate lights a red lamp in each dome and turns a red
  spot light round it (`Spinner`, 240 degrees a second). With no lockdown the beacons stay, dark. On the west wall, the north beacon
  made the tube warning smaller (0.61 m), and the test stopped it. Bruno: "move them to the side walls". The tube warning is 0.75 m
  again.
- The struts. The west wall had a square gap (z 34.30 to 36.70), narrower than the opening of the ring (z 34.14 to 36.86). The dark end
  faces of the two wall boxes and the white glass posts on them stood in the circle. Now one wall piece with a round hole
  (`Wall_W_Round`) fills the square of the ring. The hole has a radius of 1.40 m: the ring hides its edge. The old wall boxes keep
  their colliders, with their renderers off. The lintel, the face over the gap and the two posts are off.
- The casings of the door (left, right, head) are gone. The glass leaf is a disc of radius 1.44 m (`H5_Door_Leaf_Round`). Its edge is
  in the wall, behind the ring.
- The open leaf. The square leaf slid 2.5 m. The disc then left a crescent in the hole, and it stood out of the wall past the cell (you
  saw it through the north glass). Now it slides 2.96 m, 11 cm past the hole, into a steel pocket outside the cell (`Door_HT_Pocket`).
- The seam on the ring. `Act1Details.TorusMesh` makes two copies of the first column of vertices (angle 0 and 360). `RecalculateNormals`
  gave each copy the normal of its one side only, so the light broke across the tube at the south side. Now each normal points from
  the centre line of the tube to its vertex (`TorusNormals`). The patch fixed all the saved torus meshes of Act1: the door ring, the
  ring on the far side, the collar on the landing and the rib rings of the tube.

Tests: `TheRoundDoor_HasNoCasings_ARoundLeaf_AndTwoStockBeacons_ThatTurnInTheLockdown` checks the casings, the leaf, the round hole,
that nothing of the wall is in the opening, the seam, the open leaf in its pocket, the beacons in the frame, and the lamps and the turn
of the beams in the lockdown. Stills: `v3_*` sheets in the same folder.
