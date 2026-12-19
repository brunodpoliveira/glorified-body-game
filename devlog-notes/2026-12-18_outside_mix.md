# 2026-12-18: the rain and the sirens, mixed by room (rounds 791 and 792)

Bruno, 2026-12-18: "how is the rain pitter patter and police, sirens etc soundscape generation? they sirens should be
louder when on the entrance, the rain louder when on the skybridge. so the sound effects need to be separate so volume
mixing can be done smoothly".

Bruno, the same day, on the siren sound: "for the sirens: they'll have this slight sci-fi touch, near future? i don't
want a stereotypical cop car siren". This is a brief for the sound files (T91). The mixer does not change.

## What the game does now

- `Audio/OutsideMix.cs` is one object for the game, under "[GameAudio]". No scene holds it.
- It has three layers. Each layer is one 2D loop on the SFX channel: `rain_glass_loop`, `rain_wall_loop`,
  `sirens_far_loop` (folders in `Resources/Audio/Sfx/`).
- The table `Resources/Audio/outside_mix.asset` (`Audio/OutsideMixTable.cs`) gives each room a level for each layer.
- When her room changes (`RoomTracker.OnChanged`), each layer goes to the level of the new room in 2 s.
- The fade runs on real time, as `RoomLoop` does. The pause still mutes the layers, because they are world sounds.
- A room with no row is silent: each layer goes to 0.
- A layer with no file makes no source and no warning. Its level still moves.

## The gate of the sirens

The sirens start when she first comes to floor 1. Before that, the siren layer is 0 in every room.

The mixer uses no story flag. It reads the rooms she was in (`RoomTracker.Visited`, which the save keeps). The table
lists the floors that open the sirens: `demo_1`, `act1_towers`, `act1_records`.

## The single sounds

`siren_burst`, `ambulance_far` and `thunder_far` play at a random gap of 30 to 90 s of game time. A siren sound plays
only where the siren layer is above 0, and thunder only where a rain layer is above 0. Each plays at the level of its
layer. A layer that fades out in a room with no row plays no single sound. With no file, the mixer counts the sound and plays nothing.

## The room table (PROPOSED, for Bruno to tune by ear)

The first seven rows are the levels of round 791. The other rows are my proposal: each room of the build with glass to
the outside, and the rooms that open on the entrance hall.

| Room | Rain on glass | Rain on the wall | Sirens | Why |
|---|---|---|---|---|
| G13b, the entrance hall | 40 % | 0 | 100 % | The glass roof, the street at the shutters (round 791) |
| E2, the sky bridge | 100 % | 0 | 35 % | Glass walls and a glass roof (round 791) |
| E1, E5, G12, E3, E4 | 0 | 50 % | 20 % | The tower tops (round 791) |
| T2b, the records floor | 0 | 30 % | 10 % | Half the height of the tower, no window |
| G5, the foyer | 50 % | 0 | 30 % | Its skylight, a door on the entrance hall |
| G18, the Dining Hall | 45 % | 0 | 15 % | Its skylights and the honeycomb window |
| G4, the chapel | 35 % | 0 | 0 | Its skylight disc |
| P1, the wing corridor | 30 % | 0 | 15 % | The window at its east end |
| W9, the nurses' station | 30 % | 0 | 25 % | The window on the yard. The sirens wait for floor 1 |
| G20, G7, G1 | 0 | 15 % | 45 % | No window. They open on the entrance hall |
| G24, G13 | 0 | 10 % | 30 % | No window. They open on the entrance hall |

Every other room has no row. The car park X1 keeps its own rain loop (`x1_rain`, round 303).

To tune a level, open `Assets/_Game/Resources/Audio/outside_mix.asset` in the Inspector and change the number. The
asset also holds the fade time, the volume of each layer at 100 % and the gap of the single sounds. The three volumes
are 1: the T91 loops come at one loudness (-20 LUFS), so the number of a room alone is the mix.
`GlorifiedBody > Content > Build the Outside Sound Mix` adds a missing row and keeps the rows that stand.
`tools/unity.sh exec GlorifiedBody.Editor.OutsideMixSetup.Build -gbReset 1` writes every row again from the code.

## Proof

| Run | What | Result |
|---|---|---|
| `20261218-235339-test-playmode-479572` | `OutsideMixTests` | 7 of 7 pass |
| `20261218-225557-test-playmode-464438` | `OutsideMixLevelTests` (the real level) | 1 of 1 passes |
| `20261218-222250-exec-453217` | `OutsideMixSetup.Build -gbReset 1` | the table with 19 rooms in 11 groups |

`OutsideMixTests` checks these facts in a small world of four rooms, with its own table:

1. The levels are the row of her room.
2. A room change is a fade with no jump: no step larger than a twentieth, half way after 1 s, there after 2 s. A second
   change in the middle of a fade goes on from the level of the moment.
3. The sirens stay at 0 until her first room of floor 1. After that, the ward has its siren level too.
4. A room with no row is silent, and the volume of each sound source follows its level.
5. A missing sound file gives no error.
6. A single sound plays only for a layer that the room has.
7. The table of the game has the sirens at 100 % in the entrance hall and the rain at 100 % on the sky bridge.

`OutsideMixLevelTests` loads the level: no sirens in the Hold, rain and no sirens at W9, the sirens at 100 % by a fade
in the entrance hall, the rain at 100 % on the sky bridge.

Two faults that the tests found, both in my code, both fixed: a wrong number in the test of the half fade, and a single
sound that played for 2 s after she walked into a room with no row.

## Round 794: the six sounds are in the game (2026-12-19)

Bruno picked the six T91 sounds (round 794: "B, the two-tone", "glass 3, wall 3, thunder 1"). I copied each file from
`renders/tests/T91_rain_sirens_sfx/ready/<key>/` to `Assets/_Game/Resources/Audio/Sfx/<key>/`, with no change:

| Key | File | Length |
|---|---|---|
| `rain_glass_loop` | `rain_glass_loop_rfab_3.ogg` | 27.08 s |
| `rain_wall_loop` | `rain_wall_loop_rfab_3.ogg` | 28.38 s |
| `sirens_far_loop` | `sirens_far_loop_rfab_7.ogg` | 26.40 s |
| `siren_burst` | `siren_burst_rfab_5.ogg` | 3.19 s |
| `ambulance_far` | `ambulance_far_rfab_5.ogg` | 8.00 s |
| `thunder_far` | `thunder_far_rfab_1.ogg` | 7.14 s |

Each file is mono OGG Vorbis at 44.1 kHz. Unity imports them with the settings of `sprinkler_loop`. No code changed.

Run `20261219-011553-test-playmode-495844`: `OutsideMixTests` 7 of 7, `OutsideMixLevelTests` 1 of 1, `SoundSystemTests`
7 of 7. The level test has new checks: one mono file for each of the six keys, the siren loop and the glass rain loop
play as 2D loops in the entrance hall, and on the sky bridge the rain is louder than the sirens.

No ear check by me: a batch run has no ears. Bruno hears the mix in the editor: START, then walk to the entrance hall.

## Not done

- The tune of the levels by ear. The numbers of the table are the first numbers of round 791 and my proposal.
- No option in the menu. The layers follow the SFX slider.

Numbers PROPOSED.
