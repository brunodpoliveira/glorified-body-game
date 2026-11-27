# 2026-11-24: the three clips of devlog 6

The scripts of new devlog 6 (`devlog/ep06/long_v2.md`, `short_v2.md`) need three clips. They are recorded now, in
`~/MEGA/glorified/renders/devlog/clips/latest/` (and the stamped folders `20261124-1237` and `20261124-1259`).

| Clip | Length | What it shows | The bot's numbers |
|---|---|---|---|
| `physics_box_rail.mp4` | 8.2 s, 1920x1080, 30 fps | PHYSICS TEST: the held defend key lifts box A from the stack, the mouse takes it over the rail, the drop on the plate, the gate opens | PASS 6 of 6 |
| `team_bound_g2.mp4` | 18.0 s | The act 1 level, G2: one soldier holds at a pillar and fires at her; the others move in the back of the hall | 6 bounds in 18 s of video, both elements moving in 0 of 541 frames |
| `team_search_pair.mp4` | 14.0 s | G2, she is on the other floor: one soldier walks, his partner covers with the rifle up | one walks in 393 of 421 frames, both in 28 |

## What changed in the bots

- `DevlogClip.Watch`: a clip through the fixed cameras with the HUD. Every 2 s it takes the camera that sees the most of
  the people (in the frame, a clear line from the lens) and cuts only to a camera that sees more. Video runs only.
- `DevlogClip.CornerCameras`: four extra cameras in the corners of a room, under the ceiling. No fixed camera of G2 saw
  more than 2 of the 5 people of the bound; a corner camera saw 3.
- The team bot records the bound (18 s, she stays in G2) and the search pair (14 s), and takes two stills through the
  best fixed camera (`team_03b_search_pair_fixed.png`, `team_04b_second_team_fixed.png`). The old close shots of
  the search pair and the second team showed a bare wall.
- The physics bot records the carry, and locks box A again before the lift. In the first record run the lock had moved
  to box B under it: she lifted B, and the steer, aimed by A, threw B into the corner (FAIL over_the_plate).

## Notes

- The level is dressed now, so the bound and the search are not grey boxes. The Demo greybox scene was retired on
  2026-11-21. The script calls part 2 "a squad in grey": this is the same AI in today's level.
- The stills `team_03_search_pair.png` and `team_04_second_team.png` in `renders/game/demo/team_ai_2026-11-06/` were a
  bare wall. They are replaced with the new fixed-camera stills. The old files are kept with `_wall_2026-11-06`.
- One of two record runs failed `second_team` (0 soldiers came after 26 s). The other passed. Not looked into.
- Memory: the Act1 record run peaks at about 5 GB. A run that must also compile the scripts went over a 5 GB cap and
  was killed; `unity.sh compile` first, then the record run, held.
