# 2026-11-18: the mk_orzabal choke

Bruno (round 283): the lifted enemy "just ragdolls, but that doesn't look very cool". He wants the body upright, the
hands at the throat, the legs kicking, the arms fighting the grip, and a random animation each time.

## What changed

- `Scripts/Enemy/ChokeHold.cs` (new). While the lift holds a body, this pose replaces the limp hang. No clip: each frame
  starts from the muscle-zero pose of the humanoid, then aims every segment in the body frame (up, toward her, right).
  A two-bone IK puts the hands on the throat. One set of numbers fits every rig.
- Variety: 12 variants from a shuffled bag (legs: Bicycle, Flutter, Thrash, Dangle; temperament: Clutcher, Fighter,
  Reacher). Each lift also gets its own tempo, kick size, head angle and lead arm. The arms take a new action every 1 to
  2.6 s (Clutch, Pry, Reach, Flail). The struggle fades from 2.5 s to 9 s, with bursts.
- A hand with a gun (`EnemyGun.InHand`) or a shield hangs and swings with the item. The free hand goes to the throat.
- `EnemyRagdoll.BeginHold` poses all the bones kinematic, with the colliders on, so a bullet still finds the body.
  `LoosenHold` (new in `IRagdollBody`) makes the body limp when the throw starts. The release and the slam drop it limp
  as before.
- `TelekinesisLift.Holder`: the body turns to face her.

## Proof

- PlayMode: `RagdollTests` 10/10 (the lift, the floaters, the walls, the throws), plus the new
  `Lift_Chokes_UprightFacingHer_HandAtTheThroat_LegsKick_TheThrowGoesLimp` (upright 0.96, facing 1.00, hand to the
  throat 0.105 m, foot range 0.26 m, feet 1.16 m over the floor) and `TheChokeVariants_AllComeInTwelveLifts_NeverTwiceInARow`.
- Bot: `tools/unity.sh record AiTest Main_Menu choke 300`, PASS 5/5. Clips: `choke_1..4.mp4` (four variants),
  `choke_throw.mp4`, in `~/MEGA/glorified/renders/devlog/clips/latest/`.

## Rulings

- Round 284 (Bruno: "Keep the gun"): a choked enemy keeps his gun or his shield. Only the free hand goes to
  the throat.
- All numbers are PROPOSED.

## 2026-11-21: the clown shoes

Bruno: "the chars have clown shoes when they are lifted". The cause: the foot aim took a 90 degree ankle as the rest,
but these rigs stand at 99 degrees. It then pointed the toes 40 to 55 degrees past that, so the foot bent about 62
degrees from standing, and the stiff boot mesh stretched. The fix: `ChokeHold` takes each leg's standing ankle from the
animation (the first animated frame, then a 2 s average; the bind pose has 87 degrees). The toes point down from that
angle, at most `MaxPoint` = 25 degrees. Test: standing 99 degrees, bent at most 21 degrees when lifted (it was 62).
`RagdollTests` fails above 33 degrees. The choke bot also shoots the feet up close, standing and lifted.
The bot (2026-11-21 19:39, PASS 11/11): bent 9 to 22 degrees in the four leg patterns (Bicycle 9, Flutter 18, Thrash 17, Dangle 22).
