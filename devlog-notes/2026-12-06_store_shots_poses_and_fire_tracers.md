# 2026-12-06: the power poses in a frozen frame, the new spray shots, the fire tracers and the in-game frames

RULINGS round 579. Bruno, on the first staged store shots: "in the lift shots, she's not doing her power pose, she's just
standing there", "she's also not doing the deflect pose in the laser shots" and "spray needs new shots too, none of them are
useful". For the spray he picked three faults: "Her pose reads as a fall", "The place is wrong" and "The tracers look bad".

## The power pose at time scale 0 (Player/PowerArm.cs)

PowerArm puts her power pose over the animation: the arm to the target or the floater, the temple hand, the palm to a laser
stream. Its LateUpdate stopped at once when Time.deltaTime was 0. At time scale 0 the Animator still writes its own pose
each frame, so the photo mode (and the pause) dropped her arm to the plain animation pose. Now the weight does not change at
time scale 0, and the pose goes on.

Proof: the new PhotoModeTests.ThePhotoMode_KeepsHerPowerPose lifts Dummy_B, starts the photo mode and measures her hand.
Before the fix the hand dropped 0.72 m. After the fix it moved 0.000 m (PhotoModeTests 2/2). In the bot, lift_pose and
parry_pose log the same measure: 0.000 m, and deflecting True in the parry.

## The bullet reads as fire (Enemy/EnemyProjectile.cs, Enemy/ShotMaterials.cs)

The bullet was an 8 cm ball of the tracer colour with an opaque streak behind it: an opaque Unlit material cannot fade, so
each bullet read as a stick with a ball at its end. Now:

1. The core is a slug along the flight (3.5 cm by 16 cm), near white and over the bloom threshold.
2. The streak uses ShotMaterials.Streak, a copy of the fx glow (URP Particles/Unlit, additive) with no texture. Its colours
   go from near white at the bullet to orange, then to a dark red tail that fades out. The width tapers to the tail.
3. A bullet that telekinesis sends back gets a blue streak.

The speed, the hit size (Radius), the damage and the pool do not change. Proof: ShotLookTests 1/1.

## The new spray shots (Automation/StoreShotsPlaythrough.cs)

1. The place: the most open floor of G18 (2.6 m clear) 6 to 10 m from the hall team, with a clear line to two or more of
   their chests. The first version of this check never found a spot: the lower sphere of its capsule touched the floor.
2. No dodge clip (it read as a fall, and the game has no roll). Two moments: she runs across the line of fire (spray_run),
   then she stands and holds the Blast charge in her power pose (spray_cast). A full charge fires by itself at about 0.9 s,
   so the cast freezes within 0.35 s after her arm is up.
3. The freeze waits for a volley: a shot that just left a muzzle and two or more shots near her. The hall team fires through
   its own brain, not through EnemyGun, so the bot counts the bullets.
4. Two more free frames for each action, the parry too: over her shoulder to the shooters, and her front three-quarters.
5. The RAM gate before a capture is 1.0 GB (it was 3 GB): a 3840 x 2160 capture needs about 100 MB. With Unity capped at
   6 GB and the desktop apps, the PC keeps only 1.0 to 1.4 GB free in the hall, and a 1.5 GB gate skipped seven frames.

Run 20261206-135353-play-29520: PASS, every frame saved, and Unity quit on its own (the runner fix of commit d7d4632c).

## One shooter and the in-game frames (RULINGS round 580)

Bruno, on the second store shots: "the dinner scene needs to have one person firing at a time, it gets too chaotic too
fast; and we also need in-game screenshots (with the ui, with the camera angle)".

1. One shooter: the bot picks one soldier of the hall team with a clear line to her (a rifle first, then a pistol, then
   the one nearest to 8 m). It stops the brains of all the soldiers in G18, the armour too, and holds their bodies where
   they stand. Only the gun of that soldier fires. The run and the cast start from his telegraph, so the freeze comes just
   after his shot leaves the muzzle. No props break in the run: their dust filled the hall. The game has a slot rule (ShooterScheduler: the difficulty gives the number of guns that can aim
   at her at one time), but suppressing fire takes no slot, and the shotguns and grenades add their own fire.
2. The in-game frame: after the frame of the game camera with no HUD, the bot shows the HUD again
   (PhotoMode.ShowHud) and saves `<action>_ingame.png`. FrameRecorder.Still draws the HUD over the post, as in a clip,
   at 3840 x 2160.

## The lock marker at time scale 0 (Player/LockOnController.cs)

A large red sphere floated in the free frames: the lock marker, drawn over everything. The photo mode sets ShowMarker to
false, but LockOnController.Update stopped at once when Time.deltaTime was 0, so the marker never took the change. Now it
updates the marker before it stops. The lock itself does not change at time scale 0. Proof: PhotoModeTests 2/2, the marker
visible in play and hidden in the frozen frame, and PhotoMode.ShowHud shows it and hides it again.

## Runs

- 20261206-140819: 34 of 41 steps. The RAM gate skipped seven frames, and the single pistol fired too slowly for the old
  wait (three shots in the air). Unity then turned one core at 100 % after "Play mode ended: exit 1" and did not quit, so
  I stopped it. The runner fix of d7d4632c does not stop every spin.
- 20261206-142643: Unity hung at its start, after it opened Main_Menu (a known start hang). Run again once.
- 20261206-144551: PASS, 40 of 40 steps. Unity quit on its own. Folder
  `~/MEGA/glorified/renders/game/store_shots/staged_20261206-144636/`, phone sheet `store_shots_20261206_v3_tall.jpg`.

## Open

- Bruno decides if the game's own G18 fight also keeps one gun on her at a time (RULINGS round 580, OPEN).
- The new bullet look is in the game, not only in the store frames. Bruno judges it in play.
