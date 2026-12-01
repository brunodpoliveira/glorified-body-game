# 2026-12-01: the god cheat and the soldier spin (round 557)

Bruno played Act1 in the editor up to the Dining Hall G18: "the animations after they fire make the soldiers twist and turn
around themselves in a very unnatural way. trying to grab one is hard; i'll need some invincibilty cheat for debvugging as
well. it's hard to both keep track of health and what the soldiers are doing to grab the screenshot".

## 1. The god cheat: Shift+F4

- Shift+F4 turns the god cheat on and off (`DebugKillKey.ToggleGod`). Dev builds and the editor only, as the other debug keys.
  F4 alone still kills her, also with the cheat on (`DebugKillKey.KillHer`; `Health.Kill` passes the cheat).
- While it is on, the debug status line (top left) starts with `GOD`. Each toggle writes a line in the console:
  `[DebugKillKey] Shift+F4: god cheat ON (no damage to her).`
- How: `Health.PlayerGod` (static, so it stays on through a checkpoint reload; a new play session starts with it off).
  `Health.IsGod` is true for her Health only, and `IsInvulnerable` includes it. Every damage path asks `IsInvulnerable`
  (through `TakeDamage` or before it): the shots, the bursts and the shotgun, the melee and the power armour's slap, the
  grenades and the rockets, fire, the laser, the gas and the knock-out of `Drowsiness`, the halon, the brain's strikes, the
  sleepers, the short's own drain. So her HP never drops, and the second wind stays unused. A hit she does not take does
  not throw her (the slap's knock-down needs a hit), as in a dodge.
- The short's drain that falls during the cheat is dropped (`ShortController`): no late damage when the cheat goes off.
- Test: `GodCheatTests` (2 of 2 pass): the training dummy fires 2 shots with the cheat on, HP 150 of 150; a direct 35 and a
  direct 1500 leave 150, she lives, the second wind is still ready; off again, the next shot takes 15 (135 of 150) and a
  direct hit takes HP; on again, F4 kills her. The status line shows `GOD` only while the cheat is on.

## 2. The soldier spin: the fault shown, then fixed

The measurement: the "spin" bot (`Automation/SpinPlaythrough`, `Automation/SpinMeter`; `tools/unity.sh play Act1 Main_Menu spin
1200`). Act 1, the god cheat on, Lucy in G2 (the fireteam) and in G18 (the Dining Hall squad), 45 s in each room, the game
clock fixed at 30 fps. Each frame, each soldier: the root yaw and its rate, where in the frame the root turned (physics,
Update, the animator, LateUpdate), the hips and the shoulders against the root, the brain and gun states, the agent, the
clips, the shots (`spin.tsv`). A close camera at a fixed world angle films each soldier; at each flag the frames from 0.5 s
before to 1 s after go to a contact sheet. Sheets: `~/MEGA/glorified/renders/game/act1_slice/soldier_spin_2026-12-01/`
(`00_now_vs_new.jpg` first).

What it showed (before, 139 shots): in the second after 37 shots the body turned faster than 360 deg/s, up to 2,929 deg/s
(97 degrees in one frame); after 15 shots the chest stayed on her up to 146 degrees off the hips; walks reversed their turn
in one or two frames. Every fast turn was in Update, in the brain's Move phase, with the agent's rotation off. Three causes:

1. The vendor turn. Invector's motor turns the body with `Quaternion.Lerp(rotation, target, 16 * dt)` (rotationSpeed 16 since
   2026-10-24, "a fighter turns fast"): half the angle in one frame at 30 fps. Its target is its own smoothed local input,
   so each turn moved the target, and the walk turned back and forth. After a shot the brain walks to a new spot, so the
   soldier snapped round on the spot (in the Idle clip), then wobbled.
   Fix: `InvectorEnemyBody.TurnBody` turns the body itself in free locomotion: to the agent's desired velocity in a walk, to the
   vendor's RotateTo direction at a stop, at most 300 deg/s (`MaxTurnRate`), 2,400 deg/s2 (`TurnAccel`), and it stops on its
   target. The vendor's own turn is off (`customRotationSpeed` 0) except in a strafe (the drag, the escort). `GB_TURN_GUARD=0`
   gives the vendor turn back.
2. The walk started in the gun's follow-through. Round 534 keeps a single-shot gun up 0.3 s after the shot (`GunRaised`), but
   the brain walked off at once (`HoldsSlot`): the body turned away with the gun and the chest still on her.
   Fix: `SoldierBrain` (the Shoot phase) moves on, ducks or bounds only after `GunRaised` ends.
3. The chest at the start of an aim at her side or behind him. `EnemyGun.AimAlign` measured the yaw from the muzzle: near 180
   degrees it changed sign as the chest turned (the chest whipped from -109 to +63 degrees in two frames), and each of its three
   calls in a frame could take 45 degrees; its "pitch" axis was the side of her line, so with her behind him it rolled him.
   Fix: the yaw goes to her bearing from the root, held within 45 degrees of the root, 45 degrees in all for a frame; the pitch
   turns about the side of the barrel.

After (144 shots): in the second after a shot, 0 shots over 360 deg/s, 0 with the chest over 60 degrees; the worst rate 300
deg/s, the worst chest twist 51 degrees at any time; 0 frames over 360 deg/s of 17,083. A turn of more than 90 degrees in
0.5 s still happens (an about-face at 300 deg/s turns 150 degrees in 0.5 s): the rate is PROPOSED, one constant.

Guard: `SoldierSpinTests` (G2 then G18, 25 s each, 30 fps clock): in the second after each shot, rate at most 360 deg/s,
turn at most 160 degrees in 0.5 s, chest at most 60 degrees, fewer than 3 quick reversals in a second.

OPEN: the root still pivots on planted feet in the Idle clip: in the aim (`DummyShooter.FaceYaw`, 240 deg/s, unchanged) and at
the start of a walk (300 deg/s). The vendor set has no turn-in-place clip in our controller. A turn clip, or a slower pivot, is
Bruno's call.

Tests: `SoldierSpinTests` 1 of 1 (46 shots: worst rate 300 deg/s, chest 47 degrees, 0 quick reversals over the limit),
`GunHoldAuditTests` 16 of 16 (not strict). The audit now shows 6 fault frames in the aim of `soldier_shotgun` and 6 of
`power_armour` (none before, round 534): at the start of the telegraph the barrel is up to 48 degrees off her for 0.09 s,
because the chest no longer turns more than 45 degrees off the hips; the root turns to her at 240 deg/s and the barrel is on
her before the shot. The armour's slap faults are as before (its free arm, by design).
