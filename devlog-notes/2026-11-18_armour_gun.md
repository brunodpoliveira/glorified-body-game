# 2026-11-18: the gun of the power armour (T57)

Bruno asked for a bespoke gun for the power armour, built in Blender (not in 3D Studio). His words, his answers and
his verdicts are in `RULINGS.md`, round 274 and its addenda. The test: `production/tests/T57_armour_gun/README.md`
in the writing folder.

## 1. The gun

- A stacked-barrel pod: nine barrels in a 3 x 3 square, black gunmetal, 1.82 m long, 13,868 triangles.
- Two hands, as a rifle: a pistol grip with a trigger, an upright fore grip, a short stock at the shoulder.
- A box body with a top rail and a sensor block. A laser box under the pod. Heat vents. The pod slides out at a
  seam with two latches. A power cable from the grip into the stock. No ejection port (the gun is caseless).
- The nine bores are 35 cm deep and black inside (Bruno: "add depth to the gun holes and a black texture").
- A trigger housing 8 cm tall under the receiver (see 3). Bruno: "Approve both".
- Only the Dining Hall armour (`power_armour_guns`) carries it. The launcher armour keeps the vendor gun (round 274).

## 2. The import

`tools/armour_gun.sh`:

1. Blender, through the kit wrapper: `build_gun.py` (the writing folder, T57) writes
   `Assets/_Game/Art/Shared/Weapons/armour_gun/SM_Shared_armour_gun.fbx`. The FBX has the points `grip`, `support`,
   `muzzle`, `laser`, `trigger` and `barrel_0` to `barrel_8`.
2. The entry `armour_gun` in `weapons_manifest.json`: five flat URP Lit materials, no maps, `"bespoke": true`.
   `tools/weapons_stock.sh` now keeps the bespoke entries when it writes the manifest again.
3. `StockWeapons.BuildAll`: `PF_Weapon_armour_gun`, the root at the grip.

`InvectorEnemyFactory.StockGunThing(ArmourGuns)` is `armour_gun`. The vendor muzzle moves to the middle of the pod, and
`leftHandIK` moves to the fore grip. The order after a change of the model: `tools/armour_gun.sh`, then
`InvectorEnemyFactory.BuildT49EnemyPrefabs`, `HoldCalibration.Build` and `BuildT49EnemyPrefabs` again.

## 3. Our own finger grip on a gauntlet

- `HoldCalibration.Holds`: `("power_armour", 2, "ArmourGuns", "power_armour_guns")`. Set 3 (the launchers) keeps the
  grip of the vBot.
- `Shapes["ArmourGuns"]`: the trigger (0, 11, 21.2) cm, the rake 15 degrees, `knuckleSide` 7.6 cm, `halfWidth` 4.8 cm,
  the thumb on the left side under the housing.
- `FrontGrips["ArmourGuns"]`: the left hand round the upright fore grip (`UprightGrip`, made for the gas launcher).
- The T55 gauntlet is about 26 cm across the knuckles, three times the glove of the soldier. `HandScales["power_armour"] = 3`
  sets the finger radius and the margins of `FingerPose` to three times their size.
- `GunField.Build(gun, handScale)`: the gun of a gauntlet gets a larger box (44 x 62 x 115 cm round the grip, to the fore
  grip at 74.5 cm), an 8 mm grid and a 6 cm reach. The glove guns keep the old box.
- In the first fit, the wrist of the gauntlet was 3 cm under the stock. Its thumb root was 8 cm above the bottom of the
  receiver. The trigger housing lowers the grip, the trigger and the guard by 8 cm.

## 4. The barrels fire in turn

`EnemyGun.FindBarrels` reads `barrel_0` to `barrel_8`. `OnFired` moves the flash to the next bore on each shot
(round 274: "Barrels in turn"). A gun with no `barrel_N` keeps its one muzzle.

## 5. The aim of a long gun (EnemyGun.AimAlign)

- The first bot run failed `power_armour_guns_hold`: the barrel was 38.4 degrees off the aim, and the chest turned
  112.7 degrees. Both hands were exactly on their grips.
- The cause: each chest step turned by the angle that the muzzle sees. But a chest turn also moves the muzzle toward
  the target. With the muzzle about 2.3 m ahead of the chest and the target about 3.7 m from it, the step overshot by
  (3.7 + 2.3) / 3.7. Two steps left 38 degrees.
- The fix: each step is multiplied by distance / (distance + lever), before the 45 and 60 degree limits.
- The result: the armour 1.4 degrees, and every other gun at 0.8 degrees or less (the shotgun was 3.1). The chest
  turns less: the rifle soldier 31.5 degrees (was 40.5).

## Proof

- Holds bot `play AiTest Main_Menu holds 600`: PASS, 26 of 26 (`runs/20261118-140240-play-142491`). The armour:
  barrel 1.4 degrees, both hands 0.000 m from their grips. The bot before the aim fix: 25 of 26
  (`runs/20261118-135654-play-139671`).
- PlayMode: 89 of 89 with the usual filter (`runs/20261118-150028-test-playmode-164137`). With DiningHallTests
  added: 92 of 92 (`runs/20261118-152758-test-playmode-174645`).
- One earlier run with DiningHallTests failed `RagdollTests.TheKnees_BendOnlyLikeKnees_InEveryDeath`: two left knees
  bent back (Gasser_D.L 42 degrees, Soldier_A.L 29 degrees), `runs/20261118-143737-test-playmode-155845`. It is NOT
  REPRODUCED: one fail in 24 test logs. The five later runs on the same code pass, with the exact same filter too.
  It is not an order effect of DiningHallTests (DiningHallTests with RagdollTests: 21 of 21). The commit message of
  730ff47 calls it an order effect: that is wrong.
- The close-ups: `HoldBaseline.Render -gbOut ~/MEGA/glorified/renders/game/armour_gun_2026-11-18`. The camera now
  moves back for a gauntlet (a hand over 30 cm tall). The sheet: `armour_gun_hold_sheet.jpg` in that folder.

## Open

- The right thumb misses its target by about 20 cm. It lies across the left side of the grip, low.
- The left-hand shots of the bot (`aim_left`, `aim_left_under`) are too close for the gauntlet.
- The sound of the pod (Bruno: a high electric buzz): MADE on 2026-11-20, PROPOSED (Bruno has not heard it). RFab sound
  effects, 4 takes, 1,200 tokens (T50 README section 13). `PodBuzz` plays the loop `pod_buzz_rfab_1.wav` from the first
  round of the burst to 0.12 s after the last round. Still open: EnemyGun also plays the rifle shots on each round. One
  line in `EnemyGun.OnFired` stops them (`: shooter.WeaponKind == DummyShooter.Weapon.ArmourGuns ? null` before the rifle set).
- The heat vents do not glow (PROPOSED in round 274).
- The laser of the telegraph starts at the muzzle, not at the laser box (`laser` point).
