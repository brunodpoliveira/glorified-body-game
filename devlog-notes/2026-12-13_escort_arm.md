# 2026-12-13: the escort's free arm inside human limits

Bruno (2026-12-13, item 1 of 3): "some animations of the soldier covering the civilian away have it twisted the extended arm in
unnatural ways, check".

## The cause

- The escort's free hand (`EnemyGun.FreeHand`, set by `CivilianEscort.FreeHandTo`) was a plain two-bone reach to a point on the
  civilian's back. It had no human limits:
  - The civilian walked straight behind him (he pushed into it), so the point was behind his back at chest height. The arm went
    straight back past the shoulder's reach, or across his back.
  - The elbow took a fixed hint (down and out), and the upper arm kept the roll of the clip under it. So the elbow bent backward
    (up to 174 degrees in the audit) or sideways off its hinge.
  - The hand kept the gun grip's turn, so the forearm rolled up to 180 degrees.
- The pose audit of the old code: the rifle 782 of 1159 lead frames outside the limits, the pistol 1470 of 1470, the shotgun 1443 of
  2438. The all-round reach test: the old reach left the limits at 185 of 288 points.

## The fix

- `Enemy/HumanArm` (new): one arm with its joint frames from Unity's own muscle space (`HumanPoseHandler`: the elbow's crease, the
  forearm's rest, the palm). `Measure` reads the joints against human limits (the elbow bends one way and on its hinge, the forearm
  rolls under 95 degrees, the upper arm rolls under 100 degrees and stays under 60 degrees behind the chest and off the back, the
  wrist bends under 75 degrees). `Limit` keeps the hand's point where a shoulder reaches (at most 45 degrees behind the chest's
  plane, never across the back). `Reach` puts the wrist there: it tries the elbow's places on its circle and keeps one inside every
  limit, sets the upper arm's roll from the elbow's hinge, and turns the palm to the civilian.
- `CivilianEscort` poses the free arm itself, after the gun's hold (execution order 35), and blends it in and out in 0.25 s (each
  blend frame is a whole reach). In the lead the civilian walks at his left (0.5 m), where the left hand reaches it. His push along
  the way shrinks to nothing as he comes within 0.1 m of the civilian's line, so he never walks past it. Neither agent gives way to
  the other in the lead (he kept 0.8 m from it before). The civilian waits when he is 0.8 m behind (was 1.0), at most 1.5 s.

## Proof

- `CivilianEscortTests.TheFreeArm_StaysInsideHumanLimits` (the rifle, the pistol, the shotgun; she moves round the pair, so he walks
  backward, sideways and stands): every lead frame inside the limits. `TheReach_AllRound_StaysInsideHumanLimits`: both arms, 288
  points, none outside.
- The old test (`ASoldier_LeadsACivilianAwayFromHer...`) passes: the civilian is delivered (5.0 m to 8.4 m from her), he stays 0.58 m
  nearer to her, the hand 0.23 m from its point. In the audit the hand is within 0.2 m of its point in 46 to 64 % of the lead frames.
- Stills (before, after, tall sheets for the phone): `~/MEGA/glorified/renders/game/escort_arm_2026-12-13/sheets/`.
