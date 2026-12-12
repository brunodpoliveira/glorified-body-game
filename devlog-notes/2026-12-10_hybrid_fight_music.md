# 2026-12-10: the music of the hybrid fight in W16

RULINGS round 713 (Bruno): T80 take `r712_j1_jungle_breaks_b_1` (pure synths, jungle breakbeats, taiko and gongs) is the
music of the hybrid fight, "put that in the game, and do the proper processing". The play rules are those of round 675
(DEMO_PLAN §10.5c item 10).

## The files

`tools/hybrid_music_import.sh` copies the T80 cut (`~/MEGA/glorified/renders/tests/T80_hybrid_fight/game/`, 170.00 BPM, 48 kHz,
24-bit, one gain) to `Assets/_Game/Resources/Audio/Music/_setpiece/W16/`, with the names of the Dining Hall set piece:
`entry` (8 bars, 11.29 s), `entry_muffled` (round 714), `fight_loop` (56 bars, 79.06 s), `fight_loop_muffled` (the same loop at 400 Hz low-pass,
-6 dB), `end` (4 bars, 5.65 s). The full track stays in the renders folder. `MusicImport` sets the import (Vorbis in
memory, preloaded, 48 kHz kept), as for every music file.

## The rules in the game

`HybridFightMusic` (Scripts/Audio) goes on the W16 `ColdTrap` at each scene load (no scene edit). It plays the files
through the set piece code of the Dining Hall (`MusicDirector.SetPiece`).

1. The wake of the hybrid (the glass break): the entry starts at once (0.1 s, the schedule lead), not on the next bar line
   of the music before it, because the file opens on a hit. The fight loop follows on the entry's last bar line.
2. While she lives, the set piece holds the music: the act 1 track and the violin stop, and a threat does not bring the
   combat state back.
3. Lucy in W11 with the fire door W11-W16 jammed: the muffled loop plays. It starts with the loop at the same time and
   plays at zero level until it is needed, so the two stay on the same sample. The switch is a 0.4 s crossfade (PROPOSED).
4. Her death: the end on the next bar line of the loop, then the normal music on its last bar line. Lucy leaves W11 for any
   room that is not W16: the music fades out (2 s, muffled if it was muffled), and the room's music comes back.

## The proof

The training room tests (`HybridFightMusicTests`): the entry 0.121 s after the wake, the loop at +8.000000 bars, the violin
stopped, the state Score through a threat; muffled and clear in step; the end on a loop bar line; the fade when she
leaves. The level test (`HybridFightMusicLevelTests`) runs the same chain in Act1 with the real trap, hybrid and door.
EditMode: `HybridMusicKitTests` (the bar grid of the four files).

## Round 714: it starts again when she comes back

Bruno: "Yes, restart it". When Lucy comes back into W16 or W11 while the hybrid lives, the music starts again from the
entry, then the loop on its bar line, as at the wake. Into W11 behind the jammed door it starts muffled. For that, the
entry got a muffled copy too: `hybrid_entry_muffled.wav`, made by `production/tests/T80_hybrid_fight/scripts/muffle.py`
(a 4th-order low-pass at 400 Hz, -6 dB; on the loop this filter gives the existing muffled loop to -22 dB of residual).
It plays in step with the entry, as the muffled loop does with the loop. Not while it plays (W16 and W11 are one place for
the music), and never after her death.

## A fix in the set piece code (the Dining Hall too)

`GameOverMusicTests` (death in the Dining Hall set piece) failed 3 times in a row with this work and passed once without
it. The cause is older than this work, and the timing decides if it shows. When a set piece starts during a crossfade,
the track that fades out is cut on the entry's bar line but keeps its level. If she dies before that bar line (up to one
bar, 2.9 s), it played on at about 0.68 into the death screen. Now the cancel stops every source that the set piece cut
and nothing holds, and while a set piece plays, a cut source gives its slot back once its cut time is past.

## Open

- A wake with Lucy in W11 or W16 only: she cannot be elsewhere when the trap springs.
