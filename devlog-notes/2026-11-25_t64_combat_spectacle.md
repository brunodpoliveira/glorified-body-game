# 2026-11-25: T64, the combat spectacle

Bruno (2026-11-25), verbatim:

```text
1 - plaster/chunks coming off walls, collumns on impact, objects destroyed creating splinters, debris etc; i believe i've sent some matrix screencaps as reference in some other session
1.1 - imported objects like tables, desks, chairs etc should be breakable as well
2 - muzzle flash tests: more over the top to make it read better
2.1 - more over the top gunfire effect: since the weapons are powerful, it makes sense for the sfx to be powerful as well
3 - disable blood fading: spectacle
4 - more over the top smoke effects, and guns leaving over the top smoke
5 - mk_Warspite being a pressure wave it'll cause objects on either side of the blast up to a radius to be damaged and be shaken out of place
all four to give a more spetacular result; look up the matrix and f.e.a.r for more references
```

The references: The Matrix lobby (`~/MEGA/glorified/reference/generic/other/plaster_column_*`, round 355) and the research
note `~/MEGA/glorified/research/gunfight_spectacle_matrix_fear.md` (F.E.A.R.: chunks and dust at each hit, marks that stay,
a haze that hangs after a fight; the flash for one or two frames at a random turn; the gun sound in three layers with its
tail; blood that stays in its own pool).

All numbers are PROPOSED. The stills and their README: `~/MEGA/glorified/renders/T64_spectacle/`.

## One switch, no rebuild

Everything new is in `Assets/_Game/Scripts/Spectacle/` (namespace `GlorifiedBody.Spectacle`) behind `SpectacleFx.Enabled`
(true). The bots set it false to shoot the "now" frame, then true for the "new" frame, from the same game camera. No
scene is rebuilt: the level and the test rooms stay as they are (another session rebuilt Act1 the same evening).

- `SpectacleRig`: one particle system for each kind of effect, world space, filled with `Emit`. A hit allocates nothing
  and each kind has a hard cap for the GTX 1050: 48 stars, 160 jets, 360 sparks, 420 smoke, 420 dust, 90 haze, 260
  chips, 200 splinters. Four pooled flash lights. The smoke, the dust and the haze use a lit alpha-blended particle
  material (an unlit puff glowed white in a dark room in the first stills). Textures: `tools/spectacle_textures.py`
  (procedural, a fixed seed) into `Resources/Spectacle/`.
- `SpectacleFx`: the entry points (`Muzzle`, `RoomHit`, `BreakBurst`, `Explosion`, `Heavy`) and the counters the tests read.
- The hooks in the old code are one or two lines each: `EnemyGun.OnFired`, `EnemyProjectile.HitRoom`,
  `ShotEffects.Explosion`, `DestructionFx.Break`, `PsychicPowers.PressureWave`, `ThatIndividualGoreDriver.TryWallStain`,
  `FloorStains.Lay`.

## Item 3: the blood that faded (found first, then changed)

What faded or went:

| Path | Before | Now |
|---|---|---|
| Wall blood (`ThatIndividualGoreDriver.TryWallStain`). The renderer has no URP decal feature, so a wall stain was a slot of the stain ring | Gone after `stainLifetime` 6 s; the ring of 24 cut it sooner in a fight | A flat stain that stays (`FloorStains.Lay`, its own pool, the save keeps it), twice the old size, with a spray of up to six drops on the same wall |
| Floor stains (`FloorStains`) | Stay, but the oldest went past 300. Act 1 is one scene, so a long play lost its first blood | Cap 1500 (`FloorStains.SpectacleMaxStains`) |
| Body pools (`BodyBloodPool`) | Stay, no cap | Not changed |
| `GoreSettings` (`DA_GoreSettings_Default`) | `maxActiveBloodDecals` 0: `BloodDecalSpawner` never spawns; lifetime 0 | Not changed (it does not run) |
| The sprays (`GruesomeDeathFx` 5 s, the vendor sprays) | They are the burst in the air, not marks | Not changed |
| SkinGore wounds | A render texture on the body: they stay | Not changed |

## Items 2 and 4: the flash and the smoke

`GunSmoke.Fired` (from `EnemyGun.OnFired`) calls `SpectacleFx.Muzzle` with the power of the weapon (pistol 1, rifle 1.3,
shotgun and launchers 1.6, rocket 1.9):
- a star 1.3 m across for a pistol (1.7 m for a rifle) for 35 to 50 ms at a random turn, a hot core over it, 9 to 17 jets
  along the barrel and four side petals, burnt-powder sparks;
- a warm point light, 16 times the power, 9 m, for 40 ms (one or two frames);
- the flame (round 2, after "the flash shape is still small"): a long tongue along the barrel (2.4 m for a pistol) and
  four side petals, over a star 2.2 m across for a pistol (2.9 m for a rifle);
- a heavy puff of 8 to 13 smoke clouds that slows and hangs 4 to 7 s; four haze puffs of 1.2 to 2.2 m that drift off at
  0.15 to 0.4 m/s and hang 22 to 37 s, so a fight's haze spreads over the room (each wall hit and break adds haze too).
  The haze is unlit and dim (a lit sprite caught the hard edge of a spot's cone); many small puffs, not one big sprite
  (a big one cut a hard line where it met the floor: there is no depth texture for soft particles);
- the gun leaves smoke: a wisp from the muzzle each 0.05 s for 4.5 s after the last shot, thicker after a burst.

## Item 2.1: the heavy report (four versions in one evening)

1. Version 1: a sine punch (100 to 40 Hz) on the vendor clips. Bruno: "make the gunshots even louder; also it's too bassy
   at the start, so it's just a weird sound effect that reads more like an error than anything else". The measure
   (`tools/spectacle_sfx_bands.py`, the first 0.35 s): the vendor fire clips are 97 % energy under 120 Hz, a 46 Hz tone
   at the attack, with almost no crack; version 1 made it worse.
2. Version 2: no sine; four layers, the attack in the mids: a crack (a 45 ms noise burst, 1 to 6 kHz, and the vendor clip
   above 1 kHz), the body (the vendor clip high-passed at 100 Hz, +8 dB at 1.8 kHz), a blast (pink noise that decays over
   0.5 s), a thump (brown noise 55 to 200 Hz, 15 ms after the crack, 80 ms, no tone). RMS -3 dB at a -1 dBFS peak.
3. Version 3, after "make all shots a tad lower, they are clipping. rocket shot has a scream after it": peak -3 dBFS, half
   the drive, a softer crack (RMS -5.9 dB). The vendor rocket clip has a motor whine at 1.1 to 1.5 kHz from 0.6 s to 3 s
   (the 1.0 to 1.6 kHz band 14 dB over its neighbours, a peak at 1245 Hz): only its first 0.5 s is kept. In the game a
   report plays at 0.75 and a shot within 0.2 s of others at 0.75 / (1 + n) (`SpectacleFx.ShotVolume`): three rifle
   shots 0.08 s apart summed to +6.5 dBFS at full gain (the vendor clips: +6.0 dBFS, the same fault before T64).
4. Version 4, after "hall echoes a bit too much. i think the shots as-is are good. rocker and launcher sounds like gunshots
   and not a rocket and a grenade being launched": the room pistol and rifle clips of version 3 stay as they are (the
   script rebuilds them only with REBUILD_GUNS=1). The hall guns: a gentler body compressor (it pumped the hall reverb
   up), the tail 6 dB down after 0.3 s and faded out by 2.4 s (tail 0.6 to 3 s: -15.5 to -21.3 dB). The rocket leaves the
   gun chain: an ignition pop, a backblast whoosh (80 to 1200 Hz noise, +6 dB at 220 Hz), a motor roar that falls away in
   0.7 s, the vendor launch body (its first 0.5 s): 21 % under 120 Hz, 69 % 120 to 500 Hz. The grenade launcher: a hollow
   thunk (150 to 400 Hz, 0.13 s), two mechanical clacks, a short tail: 81 % 120 to 500 Hz.

5. Bruno, the last word of the evening: "the pistol and rifle shots look good. the rocket and laucher are still bad. at this
   point, i think we should look for stock sounds or use the invector ones instead", then "i prefer invector's rpg; didn't
   like any launcher sound. skip this for now". So: the pistol and rifle clips (version 3 room, version 4 hall) are
   LOCKED; the rocket plays the Invector takes `RPG@Fire.wav` and `RPG@FireB.mp3`, unprocessed, in both sets
   (`ShotEffects.rocketFireClips` and `hallRocketFireClips`, set by `InvectorEnemyFactory.EnsureShotEffects`), at
   `SpectacleFx.RocketGain` 0.72 (about -3 dBFS); the grenade launcher keeps its T50 takes (`launcherFireClips`,
   `hallLauncherFireClips`): OPEN, Bruno did not like any launcher take (2026-11-25). A new launcher take goes in
   `Assets/_Game/Audio/Weapons/launcher_shot_{1,2}.wav` and `Hall/` (or new names in those two lines of
   `EnsureShotEffects`), then `tools/unity.sh exec GlorifiedBody.Integration.Invector.Build.InvectorEnemyFactory.BuildShotEffects`.
6. The import: the default import (Normalize on, Vorbis) raised the -3 dBFS peak of the heavy clips to about -1.4 dBFS in the
   game. `Editor/Spectacle/SpectacleAudioImport.cs` imports `Resources/Spectacle/Heavy/` with Normalize off and as PCM.

`SpectacleFx.Heavy` swaps the clip by name (`Resources/Spectacle/Heavy/`, `Heavy/Hall/`): one shot is still one sound
(Bruno, 2025-10-25); a clip with no heavy copy (the rocket, the launcher) plays as before at gain 1 (the rocket at RocketGain). Every clip: `renders/T64_spectacle/sfx_levels.tsv` (peak, RMS, the band shares, the tail tone, the
tail RMS). The guns already play at an 8 m full-volume distance (`GameAudio.LoudMinDistance`): not changed. NOT HEARD by
me: Bruno listens to `renders/T64_spectacle/sfx/`.

## Item 1: the walls, the columns, the breaks

- Each bullet on the room (`EnemyProjectile.HitRoom`): a fast puff along the normal and a slow cloud that hangs 3 to 6 s,
  3 to 8 chips (mesh particles that bounce on the room), sparks on metal, splinters on wood, glints on glass, haze.
- `WallDamage`: every hit on a static wall, column, floor or ceiling leaves a pock that stays (a lit alpha-clipped quad,
  500 at most). Hits in one 0.4 m cell tear the facing, five stages: 2 hits 0.4 m, 4 hits 0.65 m, 7 hits 1.0 m, 11 hits
  1.5 m, 16 hits 2.2 m. A tear has depth (`TearMesh`, round 2 after "a sticker with holes"): the lighter concrete core
  (`T_Spec_Core`) set back, and a ragged rim of broken facing 35 mm thick around it, its torn edge lit, a hard shadow
  into the hole. On a box (a column, a wall panel) a tear stays inside the face and a tear larger than the face fills
  it: the column is stripped. Each new stage drops 2, 4, 7, 9 or 12 loose chunks that fall, settle and stay
  (`DebrisPiece`, 260 at most). The plaster is the skin only (DEMO_PLAN §14 item 26, PROPOSED): the collider does not
  change, so a column still stops shots.
- An explosion (`ShotEffects.Explosion`) scours the walls in 3.5 m (16 rays, a tear at once), with a big dust cloud.
- A break (`DestructionFx.Break`): splinters for wood, sparks and steel chips for metal, chunks for plastic, glints for
  glass, a dust cloud for plaster.

## Item 1.1: the imported props break

`PropBreakables.Install` runs at each scene load. In the real level a prop is a greybox box (its collider) with its stock
model beside it under `[Props]`. Each box and model of a listed type is wrapped into a new `Breakable` at run time: the box
and the model are its intact root, the debris is made from the model's bounds and wears the model's own material (planks
and splinters for wood, bent plates and tubes for metal, chunks for plastic, shards for glass). The stable id is
"rt_" + the room path, so the room damage ledger keeps what broke. The old breakable boxes with a model (desks, boxes,
carts, cabinets) keep their cut pieces, which now wear the model's material, not the greybox grey.

Made breakable: Table, Dining_Table, Table_Side, TV_Table, Office_Desk, Terminal_Desk, Host_Stand, Pallet, Flip_Chart,
Chair, Empty_Chair, Security_Chair, Small_Chair, Spare_Small_Chair, Hall_Chair, Bench, Screen_Program_Table,
Waiting_Chairs, Supply_Cart, Trolley, Steel_Tray, Supply, Drain_Cart, Gown_Rack, Camera_Tripod, Ladder, Privacy_Screen,
Drug_Cabinet, Key_Cabinet, Monitor, Clerk_Monitor, Counter_Monitors, Printer, Desktop_Tree, PC, Till, Bucket, Kettle,
Pizza_Boxes (already breakable before: Desk, Box, Cart and the other DemoRoom types).

Left whole, and why: fridges, lockers, racks and shelves, counters (the rule of 2026-11-06 in `DemoRoom`), sinks, showers
and the range (fixed), beds, the surgery table and the cot (heavy steel, the ward beats), the server racks and the tube
console (the story's machines, the button), the halon cylinder (the halon system), the altar, the toll booth, the cars,
the wall boards and the monitor wall (in-world text, the security beat), the TVs (the broadcasts), the radio, the wall
phone, the lamps (their own breakables), the work lights (the brain fight), the padded dummy, the banquettes and the
cement mixer. Any prop with a part of the story (an interaction that is not Examine, a movable prop, a body) stays whole.

The props her powers lift (the level's chairs, hall chairs and dining tables carry a body and a lock, and since 2026-11-25
the model sits under its box) get `PropShatter` instead: the Breakable on the prop itself, so it breaks where it is,
lifted or thrown; at the break its colliders, body and lock go and the debris leaves it. A chair's debris is tubes, bent
plates and chunks. A monitor, a computer, a printer or a till sparks when it breaks. In Act 1: 123 imported props break,
69 of them movable (the bot of 22:56).

Not done: the NavMesh keeps the hole of a broken imported prop (it was baked with the box).

## Item 5: the wave to the sides

`WaveSides.Apply` (called at the end of `PsychicPowers.PressureWave`) adds, out to 2.5 m on both sides of her line:
- every intact breakable takes 45 damage at the line (half at a part charge) down to a third at 2.5 m, up to 3.4 m high
  (the ceiling lamps break);
- every movable thing out of the old 0.75 m corridor, and every dead body, is thrown away from the line, slower farther out;
- every standing imported prop is shaken out of place: a 0.28 s jolt, then 4 to 16 cm away from the line and up to 7
  degrees turned (a static-batched model would not show the move, so it stays; the count is kept);
- the walls and the columns beside the line are scoured (a tear at once), and dust runs out along the floor.
The living are not pushed (the rule of 2026-11-15). No refraction ring (the research: only if it is cheap on the GTX 1050;
not tried).

## The proof

`tools/unity.sh test playmode "SpectacleTests|ShotSoundTests"` (run 20261125-231103), 19 of 19 pass. `SpectacleTests`
(COVER TEST):

| Test | Numbers |
|---|---|
| `Item3_TheBloodOnTheWall_Stays` | before T64: a ring wall stain at 1 s, gone at 8.5 s; T64: 7 wall stains (1 spray + 6 drops) at 1 s, 7 at 12 s; cap 1500 (was 300) |
| `Items2And4_TheMuzzleFlash_TheLight_TheSmokeThatHangs` | star 2.86 m (rifle), 16 jets, light 20.8 then off at 0.2 s, the star gone at 0.2 s, 10 smoke puffs at 2.5 s, 86 haze puffs at 15 s |
| `Items2And21_ASoldiersShot_FlashSmokeAndTheHeavyReport` | 3 shots, 3 flashes, 3 heavy reports (heavy/rifle_shot_2), 14 barrel wisps |
| `Item21_ThreeRifleShots_DoNotSumPastFullScale` | one clip -3.0 dBFS in the game; three in 0.16 s at gains 0.75 / 0.38 / 0.25: -0.3 dBFS (+6.5 dBFS at full gain) |
| `Item1_WallHits_TearThePlaster_TheCoreStillStopsShots` | 12 hits in one spot of the column: stage 4 of 5, 65 chips, 22 loose chunks, 12 pocks at 4 s and at 10 s, the tear stays, the shot still stops at 3.000 m |
| `Item11_AnImportedChairAndTable_Break_WithTheirOwnMaterial` | 3 made (the fridge left whole); a bullet: chair 25 to 13; the grenade breaks the chair (9 pieces), the table (14 pieces, the model's material) and the movable hall chair (its collider, body and debris gone); 112 splinters |
| `Item5_TheWave_HitsBothSides_ShakesAndScours` | before T64: the table and the screen beside the line 15 to 15, 90 to 90, the crate 0.00 m; T64: the table broken, the screen 90 to 53, the crate thrown 1.77 m, the pillar scoured (2 tears) |

The bots (with stills, `renders/T64_spectacle/`): `play CoverTest Main_Menu spectacle 900` (run 20261125-215021, CLEAN)
and `play Act1 Main_Menu spectacle_act1 1500` (run 20261125-230142, CLEAN: 123 imported props breakable, 69 movable; in
G13 4 monitors and 3 office chairs broke). The first level load in Act 1 starts a cutscene (time scale 0): the bot notes it
and puts the game back in play (`SpectaclePlaythrough.Unfreeze`).

NOT PASSING: `BreakableTests.Soldiers_TakeCover_BehindTheBarricades` failed twice ("he fires over it": Rifleman_A at his
spot behind Barricade_2 fired 0 shots in 15 s, then left his cover). I did not find a T64 link (his sight and cover
casts use the Default layer; T64 adds no collider there). NOT CHECKED: the same test on HEAD without T64.

NOT DONE: the NavMesh keeps the hole of a broken imported prop. No refraction ring for the wave. No master-bus limiter (the
overlap scale is in `SpectacleFx.ShotVolume`). No frame-time measure of the haze on the GTX 1050 (up to 320 haze puffs of
3 to 4 m, unlit, alpha 0.075).

## Open for Bruno

1. The grenade launcher sound: no take pleased him (2026-11-25). A stock clip, or keep the T50 takes?
2. The haze: how thick after a fight (now a grey layer in the upper half of the room around the shooter that hangs 22 to 37 s)?
3. The plaster: on which surfaces of the real level (now every static wall, column, floor and ceiling takes pocks; walls
   and columns tear)? DEMO_PLAN §14 item 26 leaves the act OPEN.
4. The imported props left whole (fridges, lockers, racks, counters, beds, story props): any of them to break too?
5. The size of the flame (a star 2.2 m for a pistol, 2.9 m for a rifle) and of the wall blood (twice the old size).
