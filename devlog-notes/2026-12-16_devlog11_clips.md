# Devlog 11: the three clips (2026-12-16)

All clips are in `~/MEGA/glorified/renders/devlog/clips/latest/`, 1920x1080, 30 fps, no sound, with a `<name>_sheet.jpg`
beside each. The bot is `Assets/_Game/Scripts/Automation/Devlog11Playthrough.cs`. No game code and no scene file changed.

| Clip | Length | Room | What it shows |
|---|---|---|---|
| hud_hides_10s.mp4 | 14.0 s | TrainingRoom | 0:00 to 0:05.8 the fight with the HUD: his shot takes 15 HP, her blast, she dodges his second shot. 0:05.8 the camera changes, the fight is over, the HUD stays. 0:08.3 the cut in the wait. 0:09.2 to 0:09.6 the HUD fades. Then the clean picture. He is alive in all of it. |
| server_rack_shader.mp4 | 10.0 s | Act1, W8b | A fixed camera near one rack block, two faces with the red LED bars. No figure. |
| act1_rooms_walk.mp4 | 61.0 s | Act1, walk mode | 0:00 W2, 0:07 W5, 0:20 W7 (0:25 to 0:34 she stands between two training dummies), 0:40 W15, 0:52 back in W2. |

## How the clips differ from the game

- **The HUD clip:** the wait in the raw take is 10.0 s (frames 312 to 611), then 11.1 s are cut. The HUD fade (0.3 s) runs on
  real time in the game; the bot puts it on the video clock. Gore is off, his health is 1000, and one crate is hidden.
- **The walk:** it has five pieces, and she is moved between them. The doorway from W2 to W14 has no door leaf, and
  Cam_W2_add0, Cam_W2_00 and Cam_W2_01 look into W14. So the middle of W2 is not in the clip. The west part uses Cam_W2_02, set
  by the bot. All other cameras change by the game's own rules. No HUD.
- **The rack:** the game's own camera stands at a place that the bot sets, with the grade of the level. A separate bot camera cut the
  light on the wall in hard steps.
- **Memory:** Act1 with all rooms goes past 5 GB while it records. After the load, the bot removes the 55 rooms that the clips do not need,
  in the play scene only.

## Seen, not changed

- At the camera change from W15 to W2, the first frame does not draw all of the new view (dark wall, no medical cart). The
  next frame is correct. A frame measure shows a second jump one frame after the change at 7 of the 12 changes; I looked at this one only. The edit removes the first frame after each change. I did not check if the
  live game shows this, or only the recorder.

## Runs

- HUD: `tools/unity.sh record TrainingRoom Main_Menu devlog11_hud 900`, 3 min, peak 4.3 GB, 9 of 9 steps.
- W2: `... record Act1 Main_Menu devlog11_walk+rack 2400`, 10.5 min. walk_a and walk_b are from this run. One step of 9 failed (she stopped
  1.38 m from the dummy), so W5, W7, W15 and the rack are from the next run.
- The rest: `... devlog11_south+gym+kitchen+rack 2400`, 9.5 min, 7 of 7 steps.
- The rack waits up to 150 s for `<run>/pick.txt` (0 to 3, the camera place). The clip uses place 3.
- A first Act1 run stopped at the 5 GB limit. That is why the bot removes rooms.
