# 2026-11-18: our own finger grip on the guns

Bruno asked for a test with the vendor model: "import a placeholder invector model + gun to see if they hold the gun
correctly in the first place". On the shot he said: "there's not a finger even close to the trigger". Then: "yes, let's
build our own grip", and "do this process with the other firearms; the power armor must be left for later".

## 1. The baseline: Invector has no finger grip

`HoldBaseline.Render` puts each subject in the vendor aim clip at the calibration frame. It renders three close-ups of
the right hand into `~/MEGA/glorified/renders/game/hold_baseline_2026-11-18/`.

Run: `tools/unity.sh exec GlorifiedBody.Integration.Invector.Build.HoldBaseline.Render`

- The vendor prefab `AI - Shooter` holds its pistol on the `Handler` at local zero.
- The avatar of the vBot maps no finger bones. Its hand is one modelled fist. So no clip puts a finger on the trigger.
- The IK offsets of Invector (`AI - Shooter@Pistols`) move the IK target of the hand. The gun is a child of the hand,
  so the grip does not change. Also, the prefab `AI - Shooter` links no offset list.
- So the grip of Invector is one point on the hand bone. A person sets it by hand for each model.
- `HoldCalibration` copied that point onto our classes. So our classes copied the bad grip of the vBot.
- With that grip, the palm faced up and left (29 to 46 degrees up). The back of the hand rose over the slide. The fingers
  pointed down under the grip.
- The wrists landed within 2 cm of the wrist of the vBot. The gloves have the size of the vBot fist (about 13 cm). So the
  proportions were not the problem.

## 2. Our own grip (HoldCalibration, one for each stock gun)

Each grip is now for one weapon (`HoldOffsets.Entry.weapon`). The rifle and the shotgun share the vendor set 2. The two
launchers share set 3. But each stock gun has its own grip and its own trigger.

1. **The gun in the hand** (`FingerGrip`), in the aim clip:
   - The palm faces the right side of the grip.
   - The line of the knuckles runs along the grip, which leans back by its rake.
   - The pad of the index finger sits on the trigger.
   - The knuckles sit half a grip and half a finger to the right of the middle plane of the gun.
   - The points come from the mesh of each gun (`HoldBaseline.DumpGuns`, side views): `HoldCalibration.Shapes`.
2. **The hand turn** (`HoldOffsets.handEuler`). The gun keeps the aim of Invector, so the hand turns at the wrist by 43
   to 76 degrees. `EnemyGun.ClipHoldPose` applies the turn.
3. **The fingers** (`FingerPose`, `HoldOffsets.gripFingers`). A search finds three angles for each finger and the thumb:
   the bend of the knuckle, the bend of the two outer joints, and the spread. The search wants these results:
   - The middle, ring and little fingers touch the gun, with their tips on its left side.
   - The pad of the index finger touches the trigger.
   - The last joint and the tip of the thumb lie along the left side, under the slide. No part of the thumb goes over
     the slide (Bruno: "that thumb is mighty crooked").
   - No point of a finger goes into the gun.
   - `GunField` gives the distance to the real mesh of the gun, on a 4 mm grid.
4. **The arm** (`EnemyGun.StraightenWrist`). The arm of the clip was for the grip of the vBot. So the wrist bent by 21
   to 63 degrees on the long guns.
   - The forearm now turns toward the line of the hand until the bend is 20 degrees at most. A real pistol grip has
     about that bend (PROPOSED).
   - The shoulder stays. So the wrist and the gun move, by 10 cm at most. The gun keeps its aim.
   - On a long gun the move steps down (10, 7, 4, 2, 0 cm) until the left arm reaches the support point again. With the
     full move, the left wrist missed the pump of the shotgun by 3.4 cm.

| Gun | Hand turn | Wrist bend, clip arm | In the game (bot) |
|---|---|---|---|
| pistol (guard, toll guard, lab worker, soldier, both shield kinds) | 43 to 59 deg | 21 to 30 deg | 20 deg |
| rifle | 67 deg | 36 deg | 25 deg (the reach of the left arm) |
| shotgun | 76 deg | 47 deg | 41 deg (the reach of the left arm) |
| grenade launcher | 66 deg | 63 deg | 32 deg (the 10 cm limit) |
| gas launcher | 53 deg | 47 deg | 20 deg |

The power armour keeps the grip of the vBot. Its own gun is not modelled yet (Bruno, 2026-11-18).

## 3. The left hand under the fore-end (HoldCalibration.SupportGrip)

On the rifle, the shotgun and the grenade launcher the left hand now has its own support grip:

- The palm lies under the fore-end at the support point (`leftHandIK`). It faces up and about 19 degrees to the right.
  The fingers point forward and a little to the right (PROPOSED).
- The wrist goes where that palm needs it: `HoldOffsets.leftOffset`, from `leftHandIK` in the axes of the gun.
  `leftEuler` holds the turn of the hand.
- The fingers come from the same search as the right hand (`HoldOffsets.leftFingers`): up the right side of the
  fore-end, the tips over its bottom, the thumb along its left side.
- `EnemyGun.LeftOnGrip` applies the place, the turn and the fingers.
- With the clip fingers the left hand hung under the fore-end like a claw. The first search let the fingers bend at
  most 40 degrees one way, so they bent away from the gun. The search now goes 90 degrees each way.
- The gas launcher has an upright front grip, so its left hand has a grip of its own (section 4).
- The two-hand pistol of the lab worker keeps it too: that left hand cups the right hand, not a fore-end.

## 4. The left hand on an upright front grip (HoldCalibration.UprightGrip)

Bruno saw the old left hand of the gas launcher (the palm under the front grip, the fingers open) and said "Yes, do
it" to a grip of its own.

- The left hand holds the front grip as the right hand holds a pistol grip, but mirrored:
  - The palm is on the left side of the grip.
  - The line of the knuckles runs along the grip, with the index knuckle under the barrel.
  - The fingers go round the front of the grip to its right side.
  - The thumb goes round the back of the grip.
- `HoldCalibration.FrontGrips` holds the front grip of each gun: its middle line, the index height and the hand
  numbers. The values come from the mesh (PROPOSED).
- `FingerPose` (upright mode): the fingers bend toward the palm only, and each tip stays at the height of its knuckle.
- The knuckle place along the gun comes from a search (1 cm back to 3 cm forward). The place with the lowest finger
  cost wins. With the place from the mesh alone, the knuckles sat 1.5 cm behind the front face of the grip, and the
  fingers bent back.
- `HoldBaseline.Render` now also shows the left hand of each two-hand gun (`_left_outside`, `_left_inside`,
  `_left_front`). The holds bot adds two close-ups of the left hand (`_aim_left`, `_aim_left_under`).
- The power armour gun (T57, its own session) uses the same upright grip for its fore grip.

## Proof

- Close-ups in the calibration frame, in `hold_baseline_2026-11-18/`:
  - `own5_sheet.jpg`: all eight guns.
  - `own3_fingers_sheet.jpg`: the pistols before the long guns.
  - The steps: `own1` (the gun from the fingers, the barrel up 45 degrees), `own2` (the hand turn), `own3` (the finger
    search), `own4` and `own5` (the long guns, the arm, the thumb).
- Bot `holds` (AI TEST): PASS, 26 of 26 (`runs/20261118-033408-play-69997`).
  - Each gun sits 0.0 degrees and 0.000 m from its grip. Each barrel is within 1.6 degrees of the aim.
  - Each left wrist sits 0.000 m from its support point.
  - The shots: `hold_baseline_2026-11-18/bot_033408/` (right hands only) and `bot_041804/` (with the support grip). The
    sheet `own_grip_in_game.jpg` shows `bot_041804`. It has no knife shot,
    because the scalpel has the NoAI mark.
- The run before the reach steps: 25 of 26. `soldier_shotgun_hold` failed: the left wrist was 3.4 cm off the pump.
- PlayMode after the support grip: 89 of 89 (`runs/20261118-042045-test-playmode-80105`).
- The upright grip: bot `holds` PASS, 26 of 26 at 150 % (`runs/20261118-140257-play-142843`). The gas launcher: the left
  wrist 0.000 m from its target, the left palm (1, 0, 0) and the fingers (0, -0.08, 1) in the axes of the gun.
  The sheet: `hold_baseline_2026-11-18/gas_left_upright_grip.jpg` (shots in `bot_140257/`, `left1/`).
- With the support grip, at the default difficulty (150 %): 24 of 26 (`runs/20261118-041804-play-79513`). Every gun
  hold passes, every left wrist 0.000 m from its target. The two fails are the shield soldier (see Open).

## Open

- The left hand on the two-hand pistol of the lab worker (a cup round the right hand): the turn of the vBot and the
  fingers of the clip.
- The gas launcher: the knuckle search stops at its forward limit (+3 cm). The glove is large for a grip 2.7 cm wide,
  so the fingers go all the way round it.
- The thumb misses its target point by 2 to 8 cm. In the close-ups it lies along the left side of the grip.
- The wrist of the grenade launcher stays at 32 degrees. Its short grip sits 6 cm behind the trigger.
- The wrist of the shotgun stays at 41 degrees. The left arm cannot reach the pump when the gun moves forward.
- The numbers of `Shapes` come from side views (PROPOSED).
- The card test (`ArmedCivilianTests.TheCarrier_DropsTheCard_...`) once read 0.17 m in a full run (the limit is 0.19 m).
  The carrier holds a pistol, so the new arm changes his fall. The next four runs read 0.24 to 0.38 m.

## The shield soldier at 150 % (fixed)

- The cause is not CROSSFIRE itself. At 150 % the room soldiers Soldier_A and Gasser_D see her and make a fire team
  before the lineup. The lineup turns them off (`SetActive(false)`), but `FireTeam.Live` still counted them. So each man
  of the lineup joined that old team. Its last-seen place was the lineup spot (0, 0). The shield soldier walked onto
  that spot and fired suppression at his own feet. The muzzle sits ahead of him, so the gun pointed back through his arm.
- `FireTeam.Live`: a soldier who is turned off is out of the team, like his gun (`DummyShooter.OnDisable`).
- `SoldierBrain.SuppressPlace`: no place nearer than 2.5 m to him (`MinSuppressReach`, PROPOSED). He fires at the place
  only from a distance. Near it, he keeps his aim for her.
- The holds bot at the saved 150 % preset: 26 of 26 (`runs/20261118-124348-play-106557`). The room team formed again,
  and no suppression came.
- PlayMode, the ten enemy classes: 89 of 89 (`runs/20261118-124554-test-playmode-107846`).

## Tests

- PlayMode, the ten enemy classes: 89 of 89 (`runs/20261118-034957-test-playmode-73425`).
- `CharacterTests.TheCast_StandsAlongTheNorthWall_InIdle` read the first skinned mesh of the power armour. Since T55 that
  is a glove (0.78 m). The test now measures all its skinned meshes.
