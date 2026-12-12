# 2026-11-18: new gloves with finger bones (T55)

Bruno: "can't we copy-paste the invector dummies' finger bones?", then "New hands first", "create new gloves as
appropriate for all classes that require them", "Yes, rig them", and the hand fit by hand in Blender ("give me the
intact removed glove worker + new gloved hand and i set it up for you manually").

## Why new hands

- No 3D Studio rig has finger bones (RFab gap 23). The T49/T53 rigs have 23 mixamo bones, one for each hand.
- The T53 gloves are one fused piece past the palm, with 7 to 68 vertices past 7 cm. Finger bones on them give only a
  mitten curl.
- The Invector shooter clips carry finger curves. With finger bones in the avatar, the clips curl the fingers.

## The gloves (T55, `~/MEGA/glorified/production/tests/T55_hands/README.md`)

| Glove | Classes |
|---|---|
| H1 brown leather | soldier |
| H1b, H1 in black | guard, toll guard |
| H2b, a green rubber glove (one flat green, the green of the visible cuff) | lab worker |
| H3, an armoured gauntlet | power armour |
| H4, a turnout glove | fireman (he carries an extinguisher or a launcher in the design) |

A Nano Banana Pro picture, then 3D Studio (`make --faces 2000 --texture`, then the detailed texture stage). Each glove
has four separate fingers and a separate thumb.

## The rig: `tools/characters_hands.py`

1. `--setup`: the class without its old gloves (the vertices over half on a hand bone, but a piece that starts farther
   than `--keep-from` from the wrist stays: the hose of the lab worker), with the two new gloves as plain objects.
   Bruno fitted the gloves by hand in these files (`~/MEGA/glorified/renders/tests/T55_hands/manual/`).
2. `--from`: the rig of the gloves as Bruno placed them.
   - The file opens on the clip idle at frame 1, so Bruno fitted to the posed hand. Each glove moves from its posed
     hand bone to the same bone at rest.
   - Each side takes the glove nearest its hand. A glove copied in Blender (a negative scale) works.
   - 15 finger bones a hand, with mixamo names (the auto mapping of Unity finds them). The joints come from the piece
     of the glove of each finger.
   - The weights: one region a vertex (the palm, one finger, the thumb), soft blends at the joints, two passes of
     smoothing between the palm and a finger. Faces that join two fingers past the knuckle go (the thumb tip of the armour
     touches its index finger: 11 faces a hand).
   - The lab worker: `--snap-cuff` (the open edge of the glove onto the open edge of the sleeve, with the weights of the sleeve) and
     `--repaint` (one flat green, a flat normal map).
   - The soldier: `--copy-fit` of the fit of the guard (Bruno: "Copy the guard's fit"). His hand bone sits off his visual
     hand: his own fit put the gun 4 to 5 cm under the palm of the glove, and the curl bent his fingers back. The fit is
     copied in the own frame of the hand (the line of the hand, the thumb line, the back of the hand), because the two rigs give
     their hand bones different rolls.
3. `tools/characters.sh` reads `renders/tests/T55_hands/classes/<class>_t55_game.glb` for the six classes.

Dropped tries, for the record. The nearest two bones of any finger as weights: the curl tore the web. A
squeeze, a stretch and a cut of the new cuff at the old sleeve (a step, a crumpled rim, a gap). The 3D Studio glove has
a base that closes its opening: Bruno cut it on the lab worker and kept it on the armour.

## Proof

- Unity: all six classes map 52 Humanoid bones (the 22 of before and 30 finger bones), by the auto mapping of the importer
  (`CharacterImportSettings.RefreshStaleAvatar` found each avatar stale: a new node `mixamorig:LeftHandIndex1`).
- `HoldCalibration.Build` ran again on the new hands, then `BuildT49EnemyPrefabs` (17 of 17).
- Bot `holds` (AI TEST): PASS, 26 of 26 (`runs/20261118-020147-play-43538`). One run in between failed
  `guard_shield_aims` ("no aim in 30 s", the intermittent step of the T53 note), and the next run passed.
- `EnemyGun.FindHandFrame` reads the frame of a hand from its finger bones when it has them (the middle knuckle, and the
  index and little knuckles). The bind-pose guess turned the shield hand of the soldier palm-out (Bruno: "it is inverted
  when holding onto the shield"). The bot now logs the left palm against the shield: 0 degrees, guard and soldier.
- The free left hand (a one-hand gun) is turned with the fingers along the forearm and the palm to the thigh. Bruno
  saw the free hand of the guard palm-forward.
- The pistol is the size of the vendor pistol (Bruno: "scale the pistol up"): 0.267 m, the bore 10.3 cm over the grip
  point (the vendor: 10.3 cm). The T49 gloves are about 15 cm tall, so the Glock size (0.19 m) sat lost in them.
- Shots: `~/MEGA/glorified/renders/game/t55_hands_2026-11-18/` (`t55_hands_closeups.jpg`, `t55_pistol_0267_closeups.jpg`,
  `run_020147/`). The knife shots are there but not on the sheets: the scalpel has the NoAI mark.

## Open

- The soldier: his pistol grip hangs below his glove, his fingers stay open, and his shield hand is still bent. His
  left free hand sits off target. The guard, with the same glove and fit, grips well. Not yet explained.
- The lab worker: his right hand does not close round the grip as the hand of the guard does (Bruno, 2026-11-18). Not yet
  explained.
- The armour: a thin stretch at the thumb base in a strong curl (x4.7 on a 4 mm edge, 40 degrees on every joint).
- The finger lines sit 17 to 35 degrees off the hand bones (the fit of Bruno). Unity reads the direction of the hand from the
  fingers once they exist, so the hold calibration ran again.
- The palm side of each glove is a guess of 3D Studio.
