# Devlog 10: the five clips (2026-12-08, RULINGS round 646 item 5)

All clips are in `~/MEGA/glorified/renders/devlog/clips/latest/`, 1920x1080, 30 fps, with a `<name>_sheet.jpg` beside
each. No clip is in Act1.unity, so no clip has the label "today's level".

| Clip | Length | Room, set-up | What it shows |
|---|---|---|---|
| cast_walk.mp4 | 20.6 s | AI TEST | The eleven classes walk west to east across one fixed camera, one after the other, each at its own walk speed (Lucy 1.6 m/s, the figures 2.0 m/s). Order: Lucy bare, Lucy guard outfit, guard, toll guard, soldier, power armour, lab worker, nurse, patient, lodge staff, fireman. |
| baton_guard.mp4 | 14.7 s | AI TEST, BatonTests | The guard takes the baton, walks at her (lines in the subtitles), runs after her when she runs, walks again when she stops. Her blast hits him, the baton flies, he draws the pistol. |
| escort_lead.mp4 | 8.8 s | KIT TEST, CivilianEscortTests | Soldier_K1 reaches the lab worker and leads it 6.9 s to the safe spot, rifle level, his left hand on its back. The escort line in the subtitle. |
| human_shield.mp4 | 10.6 s | KIT TEST, HumanShieldTests | She holds the lab worker low (0.30 m) between her and Soldier_K2. He holds his fire twice and says "Control, be advised, civilians in the room, I am not clear to engage." She raises the lab worker (1.65 m), he aims and fires. |
| warspite_wave.mp4 | 5.7 s | KIT TEST, WarspiteWaveTests | She charges and blasts across Table_K2 at a crate behind it. The crate on the floor in the line moves 6.1 m, the things on the table fly. |

## How the clips differ from the tests

- The clips film through a bot camera (fixed, or one that follows from the side), with the subtitles over it and no HUD.
  The HUD markers follow the game camera, so they would be in the wrong place. The red ball over a figure is the game's
  lock marker (LockOnController), not a dev mark.
- AI TEST: the bot hides the two low covers and the two pillars in the play scene (the scene file does not change).
- baton_guard: Guard_B carries a shield. From the front the shield stopped her blast ("shield_blocked"), and the guard
  did not draw (a blocked blast on an alerted guard is no "she attacked" in SoldierBrain.Alert, which returns at once
  for an alerted figure). The bot takes the shield away before the clip: the clip shows a pistol and baton guard.
  His health is 1000 in the clip, so the blast does not kill him. Bruno (round 715, 2026-12-11): "a blocked blast is not an
  attack, keep it". The code stays as it is.
- human_shield: Soldier_K1, Guard_K3, Nurse_K5 and Barricade_K2 are off in the clip. The soldier's personality is set to
  "professional". His line is random among his "civilians present" rows; one take said "Sir, don't stand up, ..."
  (a CIV: man row, which does not tell the hold), so the bot takes the clip again, up to four times, until the line has
  no CIV tag.
- warspite_wave: the target is Crate_K2 moved behind the table. The test blasts the nurse; in the first take that was a
  knock-down with blood on a civilian. The key release did not fire the blast in the take kept (the lock), so the bot
  fired it with PsychicPowers.FireAt after the charge.

## How to record again

`Assets/_Game/Scripts/Automation/Devlog10Playthrough.cs`, bots `devlog10_cast`, `devlog10_baton`, `devlog10_escort`,
`devlog10_shield`, `devlog10_wave` (or `devlog10_ai`, `devlog10_kit`):
`tools/unity.sh record AiTest Main_Menu devlog10_cast 900` in a 5G scope, after a compile in its own run. Peak memory
2.9 to 4.4 GB a run.
