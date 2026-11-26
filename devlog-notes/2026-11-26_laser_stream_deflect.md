# 2026-11-26: the Guard laser stream, its fire and the deflect

Bruno's rulings: rounds 406, 407, 408, 445 and 446 (`~/MEGA/glorified/RULINGS.md`). His words this night: "green beam color.
radius is the side wave".

## What the laser does

1. The suit powers the rifle. It has no magazine (round 406).
2. The rifle aims as every gun does: the same red laser line, the same circle, the same time (DEMO_PLAN §6, item 1). The
   time comes from the difficulty (`DifficultyManager.AttackSeconds`).
3. At the end of the circle the stream starts. It is a hitscan: in each frame the line goes from the muzzle to the first
   thing on it, at once. The first hit on her is in the frame the stream starts.
4. The stream is one continuous line, not bolts. It lasts 5 s (`LaserStream.Seconds`, round 446).
5. The end of the stream starts on the locked point of the telegraph. Then it follows her chest at 1.4 m/s (PROPOSED). A
   run or a dodge takes her out of it. A walk does not.
6. On her: 9 HP a second before the difficulty, in ticks of 0.1 s, and she catches fire (3 HP a second for 2 s). PROPOSED.
   An invulnerable Lucy (a dodge, the second wind) takes no tick.
7. The stream wears down her floor shield. It drops a floater. It ends on another figure, and that figure takes no damage
   (the rule of the enemy bullets).
8. A person who walks into the line makes the shooter cut the stream (the human shield rule).
9. A stagger, a lift, the death or the short stops the stream (`DummyShooter.CancelAim`).

## The fire (round 445)

`Combat/LaserFire.cs` uses the place test, the radius and the fall-off of the mk_warspite shockwave to the sides
(`WaveSides`): 2.5 m on each side of the line, from the floor to 3.4 m, full at the line and a third at the edge. Bruno
picked this radius ("radius is the side wave"), not the 0.75 m corridor. The radius is the same constant, so the two stay equal.

Each tick, every thing in that zone takes heat. At a heat of 1, a thing that burns catches fire (`Combat/ThingFire.cs`):
a breakable of wood or plastic, a prop (a crate, a box), debris, a thing on a table. Metal, glass and plaster do not burn.
The fire is the game's `FireFx` on the top of the thing, for 9 s. It hurts the thing's breakable (6 a second), chars it, and
starts the sprinklers. The living are not in the zone: the stream burns only the person it strikes (the wave's rule: the
blast is for the target). At most 24 fires at once. Numbers PROPOSED.

## The deflect (rounds 407 and 408)

`Player/LaserDeflect.cs`. mk_orzabal cannot return the stream, it can only bend it. The input is the one of the bullet catch:
the defend key with mk_orzabal. A press while a stream is on her raises the dome. If the key is held when the stream starts,
the dome rises in that same frame, before the first hit. The key held keeps the dome up. The release lets it fall.

- The look: the Akira frame (`reference/characters/akira_laser_deflect_tetsuo.png`). A gold dome of force (a sphere cap,
  0.85 m, 0.5 m in front of her chest, shader `GB/ForceDome`): bright rim, bands that flow out, a ring from the contact.
- The stream meets the dome and follows its curve in two strands, one on each side of the contact, to the rim. There each
  strand leaves to the side, away from the muzzle. A strand never goes back to the shooter (its line toward him is always
  negative).
- The strands are hers, as a returned bullet. They hurt and burn the figures they strike (14 HP a second), and they set
  things on fire by the same rule. They never strike her.
- Her feet slide back (0.3 m/s, at most 1.1 m). The floor cracks and throws dust and chips behind her heels.
- The cost: 10 MK at the raise (the catch of a bullet), then 4 MK a second while it bends a stream. A full stream costs
  about 30 MK. With no MK the dome does not rise, or it breaks, and the stream reaches her. PROPOSED.
- While the dome is up she does not walk, she turns to the muzzle, and her aim arm points at it (`PowerArm`). The defend
  key makes no floor shield while the dome is up.

## The look of the beam

`Rendering/LaserBeamFx.cs`. Three lines that face the camera: a white-hot core, a green halo, a wide faint green glow
(Bruno: "green beam color"). The halo shimmers. The stream snaps on in 0.06 s and thins out in 0.15 s. A strand starts in the
gold of the dome and turns green in its first 2 m. At the muzzle: a green glow and light. At the end on a surface: a
white-hot spot, a light, orange sparks, small flame tongues, dark smoke, and a scorch that stays (`LaserScorch`, at most 500;
a fresh one glows orange for 3 s). The scorches are not in the saves yet.

Sounds (PLACEHOLDER, `tools/laser_sfx_placeholder.py`): `laser_stream` (the hum at the gun), `laser_burn` (the sizzle at the
end), `laser_deflect` (the dome).

## The code

- `Enemy/DummyShooter.cs`: `Attack.Stream` (the laser's attack), `Stream`, `Hunted`, `SetStreamAim`, `UpdateStream`.
- `Enemy/LaserStream.cs`: the stream (added to the shooter at its first stream).
- `Player/PsychicPowers.cs`: the dome input after the bullet catch, `Deflecting`, `DeflectSource`, `ReportDeflect`.
- `Combat/DamageType.cs`: `EnemyLaser`, appended.
- The muzzle: the stream starts at `DummyShooter.Muzzle`, so it starts at the T66 rifle's `muzzle` point (EnemyGun sets it).

## The test room and the proof

- LASER TEST (`Editor/LaserTestSetup.cs`, the TEST ROOMS column): the soldier_laser kind on the north side, a passive guard
  south-west of her (where the left strand goes), two tables, a barricade and three crates round her start.
  Batch: `tools/unity.sh exec GlorifiedBody.Editor.LaserTestSetup.BuildLaserTest`.
- Tests: `LaserTests` (4). Bot: `tools/unity.sh play LaserTest Main_Menu laser 300`.

## Results (2026-11-26, night)

- `LaserTests`: 4 of 4 pass (run `runs/20261126-041429-test-playmode-888946`).
- The bot `laser`: 13 of 13 steps pass (run `runs/20261126-042146-play-891337`). The numbers of that run:
  the aim to the stream 1.00 s (every gun: 1.00 s), the first hit after 0.000 s, the stream 5.00 s with 50 ticks on her,
  12 things on fire (2 tables, 2 crates, 8 things on the tables), the dome up in the frame the stream started, 0 hits on her
  in the bent stream, the worst cosine of a strand toward the shooter -0.56, 0 strand hits on him and 17 on the bystander
  (he lost 39 HP), she slid 1.10 m, the deflect cost 30 MK, with no MK no dome, and his brain fights with it (4 streams).
- Shots: `~/MEGA/glorified/renders/game/laser_stream/` (8 shots and `playthrough.json`). `laser_06_deflect_side.png` is the
  Akira view: the stream bends on the gold dome, one strand goes up and one hits the bystander.

## Faults found on the way

1. Every fire of the game drew white squares since round 399: `M_Fx_flame.mat` had no texture. `FxAssets.Make` looked for
   `T_Fx_flame.png`, and the file is `T_Fx_flame_8x8.png`. Fixed in `FxAssets`. Only `M_Fx_flame.mat` changed (the builder
   also wrote the other five materials, with only serializer noise, so I put them back).
2. The laser hits on her made blood sprays and wounds (That Individual took `EnemyLaser` as a bullet). A laser burns: it is
   in the burn rule of `ThatIndividualGoreRules` now (no blood), and in the burn gap of `CombatSounds` (no hurt sound at
   each tick).
3. The first run set 68 pieces of debris on fire, each with a light. A fire ends when its thing breaks, so debris does not
   catch fire now.
4. The dark lines on Lucy in the shots are the cracks in her own texture (`lucy_bare_basecolor.png`), not a laser mark.

## OPEN for Bruno

1. The numbers (all PROPOSED): 9 HP a second on her, the 1.4 m/s track, her burn, 14 HP a second for a strand, 10 MK to
   raise the dome and 4 MK a second to hold it, the 1.1 m slide, the 9 s fire of a thing.
2. Does she catch fire in the stream (now yes, 2 s), or is the stream damage enough?
3. The HUD has no icon for the stream next to the telegraph circle (the shotgun and the pod gun have none either).
4. The scorch marks are not in the saves.
5. The sounds are PLACEHOLDERS.
