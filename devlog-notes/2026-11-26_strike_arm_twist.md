# 2026-11-26: the strike arm twist of the long-gun soldiers

The task (from the session of the textured guns): the holds bot failed `<kind>_strike_arms` on the soldiers with a left
support hand. Run `20261126-032730-play-872168` passed 109 of 112. The gas, grenade and laser soldiers failed. Their left
"Arm Twist In-Out" muscle was 1.25 to 1.44 at the strike (the limit is 1.15). The fail moved between kinds from run to run.

## The fact-check

- The T64 commit (`f67b56d4`) changed only the flash and the shot sound in `EnemyGun.cs`, not the pose.
- The `Arms` check read the strike pose one time, after 0.12 s plus five shot frames. The frames are slower now (18 to 38
  frames in a swing, about 60 on 2026-11-24). So the reading fell later in the swing: at swing 1.52 to 1.57, after the blow.
- A trace of every frame showed a real pose fault, not only a timing flake. The fitted pose (`strikeDown`) is full from
  swing 0.625, but the left twist went on up to swing 1.0 and past it.
- An A/B run with the vendor punch (`WeakAttack`) off under a fitted strike showed the cause:

| Run | The shoulder line off his front | The worst left Arm Twist |
|---|---|---|
| A, with the punch (`20261126-034059-play-880563`) | +25 to -51 deg | gas 1.53, grenades 1.18, laser 1.09 |
| B, no punch (`20261126-040557-play-884529`) | -4 deg, steady | gas 0.93, grenades 0.75, laser 0.72 |

Verdict: CONFIRMED BUT DIFFERENT. It is a real pose fault from the vendor punch under the fitted strike. It is not a
regression after 2026-11-24, and the limit is correct. The frame time only moved the one reading onto or off the peak.

## The causes

1. **The vendor punch under our own strike.** `RunFit` fits the strike on the rest pose, with no punch. In play the punch
   clip turned his chest. The clamp in `StrikePose` (25 degrees) holds only at the full strike weight. The punch clip
   lasts longer than the 0.35 s swing. So on the way back the shoulders turned on to about 50 degrees, with the left hand
   still on the fore grip.
2. **The left elbow hint on the way back.** With no punch, the gas soldier still read 1.10 to 1.17 at swing 1.03 to 1.19.
   While the strike weight falls, the arms and the gun blend back to the low ready. But `LeftOnGrip` kept the full strike
   elbow hint at any weight above 0.

## The fixes

- `EnemyGun.OnMelee`: a gun with its own fitted strike (`hold.strikeFitted`) does not trigger the vendor punch. The knife
  and the shield already skip it for the same reason. This applies to eight kinds: the guard, soldier and toll guard
  pistols, and the rifle, shotgun, laser, grenade and gas soldiers.
- `EnemyGun.LeftOnGrip`: the elbow hint blends from the hold's hint to the strike's hint by the strike weight
  (`StrikeElbow`). At weight 0 and at weight 1 the hint is as before.
- The holds bot: `<kind>_strike_arms` now also reads the twist muscles of both arms on every frame of the swing and of the
  way back, to swing 1.6 (`SampleTwists`, `StrikeTwists`). The detail ends with the worst twist and its swing phase. The
  check does not depend on the frame time now. The step count stays 112.
- The holds bot in a player build: the fit calls (`RequestFit`, `FitLog`, from `2ba72db1`) are under `#if UNITY_EDITOR`.
  `EnemyGunFit.cs` is editor code, so a player build failed with seven CS1061 errors. The session "Level polish and final
  assets" found it. A player ignores `GB_HOLD_FIT`.

## The proof

- `tools/unity.sh play AiTest Main_Menu holds 900`, two runs in a row, 112 of 112, triage CLEAN:
  `20261126-042648-play-893615` (25 to 46 frames in a swing) and `20261126-042958-play-894953` (20 to 141 frames).
- The worst left Arm Twist of a long gun is 0.76 now (the shotgun). Before the fix it was 1.10 to 1.53.
- The worst twist of any arm in the strike is 1.00, the guard pistol's left forearm at swing 0 (his hold before the
  strike, not changed).

## For Bruno

- THE LOOK CHANGES: the strike of these eight kinds has no chest turn now. The arms and the gun swing, the body stays
  square. Shots before and after: `~/MEGA/glorified/renders/game/strike_arm_twist/` (`before_*` from run
  `20261126-032730-play-872168`, `after_*` from run `20261126-042958-play-894953`). The shots fall in the swing, not at the
  peak of the old twist. If the strike needs a body turn, it must be part of the fit, so the fit sees it.
- OPEN, not from this work: `soldier_laser_cable_walk` failed in run `20261126-041317-play-888266` (a stretch of 13.2 %).
  The walk stretch of the cable moves between 1.3 % and 26.1 % over the eight runs of the night. It is a flake of
  `GunCable` on the walk.
