# 2026-11-17: the T51 stock weapons in the hands, and the shield strike

Bruno: "yes, stock shield and scalpel first", then "once the grip is fixed, import the guns into the game as well", then
on the shots: "the shield trooper ... has the hand covering the pistol entirely" and "both hands need to go lower to grip
the weapon correctly".

## 1. The shield strike regression: no commit caused it

The bot `holds` failed `soldier_shield_strike_clear` (and at times `guard_shield_strike_clear`) after 14:00. The first
guess was a commit between `93cf9f5` and `295ebe9`. That is not the cause:

- No commit in that range changes the pose code. They change the sound effects, the menus and the gun audio source.
- The check took one sample of the strike: a wait of 0.12 s, then the three shots, then the check. From the run logs,
  that sample fell 0.24 to 0.46 s after the swing started. The swing is 0.35 s. The time changed with the frame speed.
  The passes at 01:37 sampled early, the fails at 14:52 to 15:14 sampled late.
- The late swing did cut the shield. The vendor arm swing was not the only cause: the vendor punch clip turns his chest
  about 70 degrees to his left, and the right shoulder goes into the shield.

**The check now samples every frame** of the wind-up and the swing (`HoldsPlaythrough.StrikeSamples`,
`EnemyGun.SwingPhase`). It is stricter than before, not looser: the old check saw one frame. The first run with it, on the
old pose and the vendor shield: `guard_shield` 2 of 337 frames cut (from swing 0.89), `soldier_shield` 2 of 256 (from
0.86), `labworker_knife` 2 of 74 (0.95, the old check never saw it).

**The fix:**

- A strike behind a shield and a knife strike no longer start the vendor punch (`EnemyGun.OnMelee`). The arm swing (the
  shield kinds) and the sword poses (the knife) are the strike. The log showed the cause: at the cut frame the chest
  stood 70 degrees from his front and the head 15 degrees (the face check now prints both turns).
- The face check also prints where the cut is (right, ahead, up from the head).

## 2. The T51 stock weapons

`tools/weapons_stock.sh` (Blender through the kit wrapper, then the maps, the credits and Unity):

- `tools/weapons_stock_blender.py` runs the stock-prop import (`props_stock_blender.py`, not changed) and adds the hold
  points as empties: `grip`, `muzzle`, `support` (the left hand on a long gun), `forearm` (the shield's cuff).
  `tools/weapons_stock.json` holds the points in the source file's coordinates, read from measured views.
- `StockWeapons.BuildAll` makes `Assets/_Game/Art/Shared/Weapons/<thing>/PF_Weapon_<thing>.prefab`: the root at the
  grip, the model under it, the points as its children. Credits: `Assets/_Game/Art/Shared/Weapons/CREDITS.md` (7 CC BY
  4.0 lines).
- `InvectorEnemyFactory` puts them on the kinds (`StockGun`, `StockKnife`, `StockShield`). A gun keeps the vendor
  gun's root: it is Invector's Handler in the palm, so the measured holds (`hold_offsets.asset`) still fit. The vendor
  meshes go, the stock model goes under the root with its grip at the root and its barrel along +z. The vendor muzzle
  (with the flash, the smoke and the light) moves to the stock muzzle, and `leftHandIK` moves to the stock support point.

| Weapon | Pick | Kinds | Size | Grip to muzzle |
|---|---|---|---|---|
| pistol | W1a | guard, toll guard, lab worker, soldier pistols; both shield kinds | 0.19 m | 0.165 m |
| assault_rifle | W2b | soldier_rifle | 0.90 m | 0.654 m |
| shotgun | W3a | soldier_shotgun | 0.95 m | 0.688 m |
| grenade_launcher | W4b | soldier_grenades | 0.73 m | 0.484 m |
| gas_launcher | W5a | soldier_gas | 0.80 m | 0.456 m |
| scalpel | W6c | labworker_knife | 0.16 m | 0.113 m (grip to tip) |
| riot_shield | W7a | guard_shield, soldier_shield | 0.95 m | - |

- The power armour keeps the vendor guns (no T51 pick, Bruno: leave the armour).
- W2b and W5a lie with the muzzle down once the rig is off: `pre_turn` 90 degrees about X.
- On the shotgun the left hand holds the rear of the pump: the left arm of the T49 soldier did not reach the middle (3.2 cm short).
- The stock model is the first child of the root of the gun. Else the first `Renderer` under the gun was a flash
  particle: `EnemyGun.Drop` sized the collider of a dropped gun by it, and `EnemyMoraleTests.Care_...` read the gun 9.29 m
  from his hand (the test failed until this fix).

## The hands on the grips

The first grip points put the bore 5.5 cm over the palm point. The glove then covered the pistol (Bruno). The bot now
measures the gloves (`HoldsPlaythrough.Fists`: the skinned vertices of each hand, in the frame of the gun):

| Glove | Under the point | Over the point |
|---|---|---|
| soldier, right (grip) | 2.6 cm | 13.1 cm |
| soldier, left (support) | 0.7 cm | 13.0 cm |
| guard, right | 2.4 cm | 10.1 cm |
| lab worker, right | 3.4 cm | 7.1 cm |
| toll guard, right | 6.0 cm | 7.9 cm |

The T49 gloves are about 15 cm tall and the point sits near their bottom. So each grip and support point now sits half a
glove under the middle of what the hand holds. The middle of the glove is on the pistol grip or the wrist of the stock (right hand),
and on the fore-end or the pump (left hand). The bore is now about 10 cm over the grip point of the pistol, as the vendor
pistol had (10.3 cm). The shots: the slide, the receivers and the pump show over the gloves.
- The shield: the black shield with the window (one of three in the file, PROPOSED). Its faces look to +Y in the file,
  not -Y as the T51 README says: turn 180. The window is a cutout (3.5 % of its area), so the shield casts a shadow.
- The scalpel has the NoAI mark. It was measured by numbers only (the blade is the thin end). Nobody looked at a
  picture of it here. The clean scalpel of the two (the other has blood).

## 3. The shield on the real cuff

The real cuff is 16.5 cm left of the handle, 1 cm from the back. The old carry pose fit a guessed cuff (7 cm left, 6 cm
back), and the forearm missed the real one by 12 to 15 cm. Now (`EnemyGun.SupportHandOff`, `EnemyShield.CuffLine`):

- The upper arm goes from the shoulder along a line in his frame (`RestElbowLine`, `AimElbowLine`), one upper arm long.
- The forearm goes from that elbow through the cuff to the handle, one forearm long. So the forearm lies on the cuff
  for any shield with `grip` and `forearm` points.
- His upper arm is too short to hold a level forearm far enough ahead and also left of the pistol arm. So the forearm
  turns back toward his body by 20 degrees at rest and 25 in the aim (`RestStrapBack`, `AimStrapBack`). The shield's
  face then looks that much to his left. PROPOSED.

## Proof

- Bot `holds` (AI TEST), the final prefabs: PASS, 26 of 26 (`runs/20261117-203025-play-447813/`). The strike, every
  frame: `guard_shield` 316 frames clear, `soldier_shield` 246, `labworker_knife` 174. The rest, walk and aim of both
  shield kinds: the wrist on the handle 0.000 m, the forearm on the cuff 0.000 m. Every gun 0.0 degrees from Invector's
  grip, and the barrel within 1 degree of the aim (the shotgun 3.9, a pass).
- The same 26 of 26 in the three runs before it, with the per-frame check (`20261117-195056`, `-202330`, `-202619`).
- PlayMode `EnemyAiTests`, `ArmedCivilianTests`, `HumanShieldTests`, `RagdollTests`, `CharacterTests`, `BatonTests`,
  `CivilianEscortTests`, `EnemyMoraleTests`, `ShotSoundTests`, `FloorShieldTests`: 89 of 89
  (`runs/20261117-201213-test-playmode-440946/`). That run used the grip points before the last move down. Bruno
  stopped the run on the final points, so the final points have the bot only.
- Shots, before and after at the same angles: `~/MEGA/glorified/renders/game/stock_weapons_2026-11-17/`.

## Still open

- The shield pick (one of three in W7a) and the strap turn back (20 and 25 degrees): PROPOSED.
- The T51 README, section "The Blender check", says W7a faces -Y. The file says +Y. For the T51 record.
- No finger bones: the glove is the grip. Next (Bruno: "yes, add the finger bones"): finger bones on the armed
  classes, so Invector's clips curl the fingers round the grip.
- W8a (the 40 mm round) and W9a (the smoke canister) are not in the game yet: the rounds in flight are the vendor ones.
