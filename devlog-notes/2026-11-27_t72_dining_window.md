# 2026-11-27: T72, the honeycomb window of the Dining Hall

Bruno: "it has a honeycomb viewing window that it Is not implemented as of now".

## What is built

- `Editor/Act1/Act1DiningWindow.cs`. `Build` runs in the level build (end of `Act1Rooms399.G18`). `Run` applies it to the saved
  `Act1.unity` and takes stills of the 12 hall cameras (`runs/stills/t72`):
  `tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1DiningWindow.Run -gbSave 1`. A second Apply is safe.
- The place: the south wall of G18 east of the kitchen, x 44.7 to 58.55, sill 0.45 m, head 5.3 m (under the soffit and the cove).
  Every hall camera looks south or west (the 180 rule of 2026-11-16), so the foyer wall of round 84 goes on this wall, which faces
  outside. 7 of the 12 cameras show it.
- The honeycomb: pointy-top hexagons 1.6 m tall, 175 concrete mullions 0.17 m wide and 0.38 m deep, an outer frame 0.26 m, one pane.
  T34 fault fixed: the frames are thick concrete, not thin steel.
- The wall behind: `Wall_S_1` and `Face_Wall_S_04` stop drawing and keep their colliders (the glass is solid). Their rest is rebuilt
  in `[Honeycomb Wall]`.
- The mezzanine and the lilac band stop at the window (`Act1Rooms399.G18Upper`, one method for the build and for Apply).
- The garden (x 43 to 66, z 0 to -17 in the plan, south of the hall): a lawn, gravel paths, four panels with low box hedges, cone and
  ball topiaries, tall hedge walls, two lamp posts, the T72 tree line under the evening sky (unlit) and a plain sky above it.
- The hall: six brass up-lights (three on the south wall west of the window, three on the west wall), a trimmed tree in the stock
  planter in the corner east of the window (pot solid to 1.1 m).
- Textures: `Art/Rooms/G18/T_G18_lawn`, `_gravel`, `_hedge` (made in code), `_garden_backdrop`. Source:
  `~/MEGA/glorified/renders/tests/T72_dining_window/`.

## Lessons

1. Lamps in the garden do nothing: URP keeps the extra lights nearest the camera, and the hall has 38. The garden surfaces show their
   own texture as a cool emission instead.
2. A lamp near a glass pane lights the pane itself. The premultiplied Hold glass took the cool fill lamp 1.6 m inside as a pale lilac
   veil over the whole garden (pass 5). Pass 3 did not show it only because the lamp limit dropped that lamp. The window has no lamp.
3. Even a lit pane with no highlights and no probe reflection kept the veil (a garden pixel 103 of 255, 36 with no pane). The pane
   is URP Unlit at a 7 % cool tint (`M_G18_window_glass`): 61.
