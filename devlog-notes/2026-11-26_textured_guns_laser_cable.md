# 2026-11-26: the textured armour gun M5, the Guard laser rifle M4 and its cable

Bruno, round 453: "Yes, both" (the M4 laser rifle and the M5 armour gun after the five fixes of round 451).
Round 447: "the cable should be a physics object".

## What is in the game

1. **The armour gun M5 (T57)** replaces the flat M4. 16,834 triangles, 0.46 x 1.82 x 1.024 m. One material
   `M_armour_gun` with the three 1024 maps of `renders/tests/T57_armour_gun/textured_v3/` (BaseColor, MetallicSmoothness,
   Normal), and the lens `M_armour_gun_lens` with its red emission. The hold points are the same as M4. The four
   flat materials of M4 are gone. `power_armour_guns` and `power_armour` carry it.
2. **The Guard laser rifle M4 (T66)** is new: `Art/Shared/Weapons/laser_rifle/PF_Weapon_laser_rifle.prefab`.
   10,224 triangles, 0.092 x 0.876 x 0.271 m. One textured material and a flat dark lens with no emission. The points:
   grip, support, muzzle (the stream starts here), trigger, cable.
3. **The enemy kind `soldier_laser`**: the T49 soldier holds the rifle. The Guard of act 2 is not modelled yet. The
   kind is in no room. It is only in the holds bot lineup. `DummyShooter.Weapon.Laser` fires a PLACEHOLDER shot.
4. **The cable** (`Enemy/GunCable.cs`): 25 links of the 6 cm link model (1.5 m, CANON since his answer), from the rifle's "cable"
   point to a socket on a PLACEHOLDER battery pack. The pack is a dark box under the chest bone, 0.24 x 0.30 x 0.10 m,
   with no collider.

## How the cable works

- It is a verlet rope, not a chain of rigid bodies. The gun moves by code each frame (EnemyGun), and a joint chain
  between two animated ends shakes and breaks loose. The rope is solved after the gun takes its pose (order 40).
- Each joint has inertia and gravity. Each link keeps its 6 cm. The floor and a capsule round the torso (the hips to
  the upper chest, 0.17 m) push the joints out. Up to 4 small steps a frame, the ends move across the steps.
- The damping takes only the swing against the holder's own motion. The first try damped against the world, and the
  cable trailed straight out behind a running soldier.
- A jump of an end (a teleport) lays the cable down again. When the ends are more than 1.3 times the cable length
  apart, the plug comes out of the rifle and the cable hangs from the pack (CANON since his answer).

## The tools

- `tools/weapons_textured.sh [armour_gun|laser_rifle]`: Blender (`tools/weapon_textured_fbx.py` on the
  `<prefix>_textured.blend`, the "atlas" UVs), the maps (checked against `renders/selected/game_files/models/`), the
  manifest entry, then `StockWeapons.BuildAll`. `tools/armour_gun.sh` calls it.
- After it: `InvectorEnemyFactory.BuildEnemyPrefabs -gbKinds power_armour_guns,power_armour,soldier_laser`, restore
  `Assets/_Game/AI/FSM_GB_Soldier.asset`, `HoldCalibration.Build`, the holds bot.
- `StockWeapons`: a flat emission from the manifest, the "cable" point, a `cable_link` entry adds the GunCable look.
- The holds bot: `GB_HOLD_KINDS=a,b` puts only those kinds in the lineup (a fit of one new gun leaves the other fits as
  they are). New checks `soldier_laser_cable_rest|aim|walk|drop` and their shots.

## Proof

| Run | What | Result |
|---|---|---|
| `20261126-025204-exec-846917` | `StockWeapons.BuildAll` | CLEAN, 9 of 9 prefabs, 0 problems |
| `20261126-025543-exec-852874` | the enemy prefabs of the 3 kinds | CLEAN, 3 of 3 |
| `20261126-030109-exec-858773` | `HoldCalibration.Build` | CLEAN. The laser grip: the thumb tip 1.4 cm from the gun, the fingers 0.9 to 1.6 cm. The other entries do not change. |
| `20261126-030447-play-861808` | `GB_HOLD_FIT=1 GB_HOLD_KINDS=soldier_laser`, the holds bot | the fit of the low ready, the aim and the strike |
| `20261126-032730-play-872168` | the holds bot, all 14 kinds, no fit | CLEAN, 109 of 112 |

In the last run:
- `power_armour_guns_hold`: the barrel 1.4 degrees off the aim (the limit 6). `power_armour_hold`: 0.2 degrees.
- `soldier_laser_hold`: 0.0 degrees, both hands 0.0 degrees from their grips.
- The cable: the worst link stretch 0.4 % at rest, 0.3 % at the aim, 6.7 % in the walk, 0.0 % after the drop. No joint
  inside the torso.

The 3 fails are one fault that this work did not cause: `soldier_gas_strike_arms`, `soldier_grenades_strike_arms`,
`soldier_laser_strike_arms`. The left "Arm Twist In-Out" muscle reads 1.25 to 1.44 at the strike, over the bot's
limit. It moves between kinds from run to run (the gas soldier only, then the grenade soldier and the laser soldier,
then all three). The hold entries of the gas and grenade soldiers did not change. The last full run with 100 of 100 was
`20261124-201206-play-111661`, before commit f67b56d4 and the uncommitted work of other sessions. Not looked into.

Shots: `~/MEGA/glorified/renders/game/weapons_r453/` (11 shots: the armour gun at rest and at the aim, the laser rifle
in the hands, the cable at rest, at the aim, in the walk and after the drop).

## Not built (rounds 407, 445, 446)

The laser stream: a hitscan stream for 5 s, the normal telegraph, only mk_orzabal deflects it, and it sets things on
fire in the radius of the mk_warspite wave. The `Attack.Shot` line in `DummyShooter.RangedAttackOf` is the place for it.

## Bruno's answers (2026-11-26)

1. The cable length, 1.5 m (25 links): "it looks right to me". CANON.
2. The plug comes out of the rifle when the gun falls farther than the cable reaches: "the plug comes out". CANON.
3. The red lens of the armour gun (the Blender emission, strength 3): "no, it's good to me" (not too bright). CANON.
4. The strike arm twist fails go to a new session.

## The cable walk flake, fixed (2026-11-26, afternoon)

Bruno: "Yes, fix it here". The walk check failed in some runs: the worst stretch went from 0.6 to 26 % over ten runs, and
in the bad runs the cable flew out at the height of the pack instead of a hang.

The cause: the bot's frames take about 4 ms, with a frame of 0.1 to 0.3 s at each shot. In that long frame the holder
walks up to 0.5 m. The rope took the move of the ends in the CURRENT step off the joint speed, so after a long frame the
whole carry of that frame stayed in the joints as their own speed, and the cable flew out. An offline model of the rope
with such frames (scratch only) gave the same: 10 to 21 % of stretch, one seed with the cable at the pack height.

The fix (`GunCable.Step`):
- The swing of a joint is its last move less the move the ends gave it in that SAME step, scaled to the time of this step.
- The damping is for a step of 1/120 s at any frame rate (`damping` to the power of the step time x 120).
- `Lay()` settles its curve with 120 sweeps (the curve had links of unequal length: 33 % for two frames after a lay).

A direct solve of the whole chain (one tridiagonal system) also took the stretch to 0.0 %, but it made a V with a kink at
rest and did not stop the fling. It is not in the code.

| Run | Rest | Aim | Walk | Drop |
|---|---|---|---|---|
| `20261126-131924-play-949705` | 0.5 % | 0.2 % | 0.7 % | 0.3 % |
| `20261126-132126-play-951134` | 0.5 % | 0.5 % | 0.6 % | 0.1 % |
| `20261126-132524-play-953488` | 0.5 % | 0.5 % | 0.7 % | 0.1 % |

The third run is DIRTY only for a compile error in `Editor/Act1/Act1CameraSight.cs`, another session's file in work. The
bot now also names the worst link. Shots: `~/MEGA/glorified/renders/game/weapons_r453/cable_fix/` (the U loop to the knees
at rest, at the aim and in the walk).
