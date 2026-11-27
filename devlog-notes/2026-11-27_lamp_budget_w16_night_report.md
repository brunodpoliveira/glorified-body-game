# The lamp budget and the W16 light, the night of 2026-11-27: the report

Everything below is done, measured and committed. Nothing waits on a build.

## In short

1. The lamp budget is in the whole level: each fixed camera turns off the white and warm lamps that change almost nothing in its frame. Colour lamps always stay on.
2. W16 has its light in the game, in Act1 and in the ward slice: teal_b when lit, broken4 when 75 % of its lamps are broken.
3. The bake no longer freezes the PC. It runs in small groups: the whole level in 25 minutes, the largest run 4.6 GB.
4. The 720p textures in the player memory list come from the first start of the player. They cost nothing for each frame.
5. The soft purple and blue tint of rounds 84 and 88 is in no room. That is a decision for you (below).

## The lamp budget (round 469)

The bake renders each camera with each lamp off in turn. A white or warm-white lamp that moves less than 0.2 % of the frame is faint. The faint lamps of a camera go off while that camera is on, and together they move at most 1 % of the frame. A faint lamp near the girl comes back on (checked four times a second). A broken lamp stays dark.

The first bake also took colour lamps: the blue cove of G18 and the soft blue fill of W8. Now a lamp with a saturated colour outside the warm band is never faint. The level has 264 white lamps, 188 warm lamps and 121 colour lamps.

Nine cameras, the editor, the textures one mip lower:

| Camera | Lamps on: all, budget | Frame: all lamps, budget | Pixels that change |
|---|---|---|---|
| Cam_G5_04 | 80, 21 | 14.4, 12.7 ms | 1.2 % |
| Cam_G5_car | 61, 21 | 15.5, 9.5 ms | 1.6 % |
| Cam_G5_lift | 87, 39 | 11.6, 11.8 ms | 0.5 % |
| Cam_G18_nave | 120, 35 | 10.7, 10.7 ms | 0.1 % |
| Cam_H4_01 | 58, 31 | 13.5, 13.3 ms | 0.5 % |
| Cam_U1_add0 | 86, 16 | 9.0, 8.2 ms | 0.9 % |
| Cam_W2_01 | 69, 49 | 12.6, 12.9 ms | 0.0 % |
| Cam_W8_00 | 30, 19 | 9.4, 8.8 ms | 0.3 % |
| Cam_G13b_00 | 67, 37 | 14.1, 14.1 ms | 1.3 % |

"Pixels that change": brightness moves more than 12 of 255 against every lamp on. The gain is large in G5 and small elsewhere: in most rooms the light of the lamps costs less than in the G5 hall. The rest of the change sits on the figures of the rooms (they move, so the bake cannot see them). The sheet: renders/game/act1_slice/r399/stills/act1_lamp_budget_rooms.jpg.

## W16 in the game (rounds 452, 454, 469)

- Lit: the ring, entry and niche lamps teal, a cold key spot over the machine, a local volume, the glow at 30 %.
- Broken (RoomLightMood, PROPOSED at 75 % of the lamps): the key and niche lamps out, a red emergency lamp by the door, the light of the corridor through the door, a dark teal ambient.
- The first play check showed the floor mist and the room haze glowing blue-white in the dark room: they take no light. Broken, the mist now goes off and the haze goes dark teal.
- The game frames match the picks. The sheet: renders/game/act1_slice/r399/stills/w16_game_lit_broken.jpg. A broken W16 frame takes 7 to 9 ms.
- The ward slice has its own copy of W16. It got the same light, and it matches the Act1 copy.

## The bake and the RAM

The lamp bake of 412 cameras in one Unity grew by about 80 MB for each camera. A batch editor never ends a frame, so the render memory is freed only when the process exits. It froze the PC twice. The fixes: no temporary mesh colliders, one render camera and buffer for a scene, no new pixel arrays, a memory log. The driver runs/bake_all_groups.sh bakes about 16 cameras for each Unity, with a 6 GB cap, and starts a group only with 7 GB of RAM free.

## What waits on you

1. The tint of rounds 84 and 88: the two W9 tint lamps are set to Baked, and the level has no light maps, so no room has the tint. PROPOSED: a coloured ambient for each room (the purple and blue in the shadows only), as the W16 broken ambient works now.
2. The colour picks for the other rooms (round 449): only W16 has one. I can make light pass sheets for a few rooms (over the top first).
3. The share of broken lamps that turns W16 dark: 75 % now.

## Commits

a3b9de0d, 0d7e6a69, 33ddab5e, 4e0da218, c91bf00d (the lamp budget, the bakes, the W16 light, the colour rule).
