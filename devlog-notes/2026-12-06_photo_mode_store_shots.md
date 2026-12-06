# 2026-12-06: the photo mode and the staged store shots

RULINGS round 578 (Bruno, 2026-12-06): "the screenshots will use the best graphics possible, and some will be straight up
gameplay photos, others will be more elaborate in-game posed pictures, like lucy levitating a soldier in front of the cherry
tree for example, bullets spraying and spreading debris and lucy is in mid-roll, a shot of her deflecting laser beam, etc".
Bruno then asked for the photo tool in this session.

## The photo mode (Rendering/PhotoMode.cs)

A dev tool (the editor, a dev build, -gbDev). In play, the P key starts it and stops it.

1. The time stops (Time.timeScale 0): the bodies, the shots, the debris, the fire and the poses hold. No game key passes, and
   the pause waits (two lines in GameManager: AllowsAction and Pause).
2. The main camera leaves the fixed cameras (FixedCameraDirector off) and flies free: WASD, Q and E down and up, the right
   mouse button or the arrow keys turn it, Z and C roll it, X levels it, the wheel or [ and ] change the lens, Shift is fast,
   Ctrl is slow, Backspace takes it back to the game camera. G shows a thirds grid, H hides the help.
3. The highest settings: render scale 1, the 4096 sun map, the 4096 spot atlas, ambient occlusion, full textures, 16x
   filtering, LOD bias 4, SMAA High. The baked camera sight (CameraSight) is off, so no lamp, shadow or prop of the drawn rooms
   goes away at a free angle. The screen canvases (the HUD) hide.
4. Return saves the frame: 3840 x 2160 with SMAA and the MSAA of the URP asset, to
   `~/MEGA/glorified/renders/game/store_shots/`, with one line in `shots.log` (the room, the camera pose, the lens, her place).
   The saved frame has no HUD and no help text.
5. The stop puts back the time, the game camera, the URP asset, the quality settings, the HUD, the lock marker and the sight. A
   scene change and the end of play stop it too (the URP asset is a file in the editor).

## The staged shots (Automation/StoreShotsPlaythrough.cs)

`tools/unity.sh play Act1 Main_Menu storeshots 1500` (GB_SHOTS=lift,spray,parry runs a part). In Act 1, with the game's own
powers, figures and props, each moment plays, then the photo mode stops the time and saves two free frames (a side view, and a
low three-quarter view from behind her) and the frame of the game camera:

1. lift: G3, the donor wall. A rifle soldier 2.5 m from her, 2.1 m off the cherry tree of hands. She lifts him with mk_orzabal.
   One more free frame from the front, the tree behind both.
2. spray: G18, the Dining Hall. The bot alerts the hall team and it fires. She dodges to her left, and up to four props on the line of
   fire break at the start of the dodge. The time stops 0.16 s into the 0.35 s dodge.
3. parry: H7, the control room (GB_SHOT_LASER_ROOM). A Guard with the laser rifle 5 to 8 m from her (the longest clear pair of
   floor spots). Her timed defend press is the parry, and the stream bends on her dome.

The free camera takes the nearest clear spot (over the room's floor, 0.45 m clear of walls and props, both chests in sight)
whose lens holds both figures at 62 degrees or less.

## The memory limit

The first version rendered at 7680 x 4320 (2 x 2 samples a pixel) with the 8192 spot atlas. The GTX 1050 has 2 GB of video
memory: that frame and that atlas went into the system RAM. One run used 1.3 GB of swap, one run got the out-of-memory kill
(6.7 GB), and one run froze the PC (a reboot at 03:46). Now `MaxRenderPixels` limits a capture to 3840 x 2160 (a larger
supersample request goes down to 1 x 1), the atlas stays at 4096, and the bot waits for 3 GB of free RAM before each capture.
Run the bot with `GB_BATCH_MEM=6G`.

## Proof

- PhotoModeTests 1/1 in the TrainingRoom (run 20261206-035501-test-playmode-7896, triage CLEAN): the photo mode stops the
  time (a falling box holds 0.5 s), refuses the game keys and the pause, sets the highest settings, puts the camera at the
  asked pose, saves a PNG that is not black and not flat with its line in shots.log, limits a 2 x 2 request at 3840 x 2160 to
  1 x 1, and the stop puts back every value, the game camera and the time (the box falls again).
- The bot, `GB_SHOTS=spray,parry` (run 20261206-041145-play-14847, 13/13, triage CLEAN): six soldiers fire, 5 shots in the
  air and 2 props broken in the dodge. The laser stream bends on her dome (parried). Folder
  `~/MEGA/glorified/renders/game/store_shots/staged_20261206-041224/`.
- The bot, `GB_SHOTS=lift` (run 20261206-041448-play-16462, 8/8, triage CLEAN): the soldier hangs 1.04 m over the floor in front
  of the tree. Folder `~/MEGA/glorified/renders/game/store_shots/staged_20261206-041554/`.
- Two free frames have no clear spot under an 80 degree lens, and the bot notes them (not a fault): the G3 side (the room is
  6 m deep, the best lens 88) and the H7 side (the figures stand 8 m apart, the best lens 150).
- The phone sheet: `~/MEGA/glorified/renders/game/store_shots/store_shots_20261206_tall.jpg` (8 frames, labelled).

## The end of play spun

Two lift runs did not quit: the end of play turned one CPU core at 100 % for 25 minutes and more, with no log line, until
the timeout. The bot destroyed the soldier while the lift still held him. With no lift, the run quit in 5 s. With a release
before the destroy (the bot waits until the lift lets him go, then 1 s), the lift run quit in 10 s. The loop itself is not
found: the editor refuses a debugger (ptrace), and the lift coroutines all yield. A body that goes while it is held is a
thing to check in the game too.

## Not in this step

- The HUD in a saved frame. A store shot of play with the HUD needs the composite of FrameRecorder (the HUD after the post).
- The dodge clip is the game's dodge, not a roll.
- The G3 tree is built (round 399, `Donor_Tree_Model`). The level manifest row said PLACEHOLDER: fixed there.
