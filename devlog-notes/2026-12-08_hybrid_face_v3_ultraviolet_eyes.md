# 2026-12-08: the hybrid's screaming face v3 and her ultraviolet eyes in W16

RULINGS round 642 (Bruno): the inverted face of the cryo hybrid needs teeth, a tongue, a black mouth roof and a longer
lower jaw, "as of now from a distance it just looks like a hole on its head"; and in the cold room she has the glowing
ultraviolet eyes of the reference (Belly, frame 55). Round 650: "Approve, add sprites".

## The face (Blender and numpy, T54)

The face v3 is built on the full mesh (279k triangles), then baked to the game budget (18k triangles, 2048 maps, no UV
overlaps). The mouth is drawn by code: 8 upper and 6 lower teeth, a tongue, a black roof, torn corners, and the lower jaw
stretched 2.1 times. The bake also writes an emission map: black, with a small violet-white point in each eye.
Sheet: `~/MEGA/glorified/renders/tests/T54_hybrid_and_unique_props/T54_cryo_hybrid_face_v3.jpg` (v2 against v3).

## In the game (Unity)

1. The v3 game file replaces v2 under the same fbx (the same GUID): the prefab, the scenes, the cold trap and the catalog
   keep their references. The cold trap test passes (she wakes 3.5 s after the trap, leaps 2.4 m out of the hatch bay,
   walks 1.2 m and strikes, and the jammed door holds her).
2. The emission map glows HDR white x3, in W16 only (a property block gives black in other rooms).
3. The problem: her head hangs 32 degrees down, so the high cameras of W16 see the brow, not the eyes. The fix: a small
   violet glow sprite on each eye. Each sprite hangs on the head bone (it follows the clips), turns to the camera and
   stands 7 cm out of the eye. It is not a light: the room gets no light from it (round 452).
4. The proof: a bot poses her at 3.5 m and 6 m from a game camera and at the nearest camera (2.2 m), with the room lit
   and with every lamp broken (the red emergency light).

Sheets: `~/MEGA/glorified/renders/tests/T54_hybrid_and_unique_props/T54_hybrid_w16_game_lit.jpg` and
`T54_hybrid_w16_game_broken.jpg`. The good frame for a devlog: the broken room, red light, a dark hunched figure with two
violet eyes (hybrid_broken_close.png in `w16_game/`).

Frame time in the editor, W16, her awake and walking at Lucy, 12 s each (the last bot run): lit mean 9.8 ms (102 fps),
p95 13.4 ms; broken mean 11.4 ms (87 fps), p95 17.7 ms. The run before gave 12.7 ms and 13.0 ms.

## Round 653: the lights go out

Bruno: "hybrid's eyes after she dies; lights go out". When she dies, the eyes fade to dark in half a second as she falls,
and nothing lights them again. Still: `~/MEGA/glorified/renders/tests/T54_hybrid_and_unique_props/w16_game/T54_hybrid_w16_dead_eyes_out.jpg`.
