# Rounds 320 to 337: the Xavier charge pose, mk_sargon and mk_estate (2026-11-21)

## The charge pose (round 320, CANON)

Bruno: "her pose when charging up should be closer to the one the symbol in orzabal does, and the xmen charles xavier ref
(if still saved) does: that is, the palm extended and the other arm is contracter, the index and moiddle finger extended
touching the side of her temple". Reference: `~/MEGA/glorified/reference/generic/graphics/hud_orzabal_pose_ref.jpg`.

- Before: `Player/PowerArm` (2026-11-09) posed the humanoid muscles over the animation while she charges or holds a thing:
  the aim arm out at shoulder height, palm to the locked target; the other arm hung at her side (a small muscle solver).
- Now: the aim arm is the same (it still follows the lock and the floater). The other arm bends up, the elbow out to its
  side, the fingertip on the side of her head at the temple, the fingers up, the palm to her head
  (`PowerArm.TouchTemple`): a two-bone reach on the bones after the humanoid pose, half of the hand's twist given to the
  forearm. The temple point comes from the skin of the head, measured once for each model (`MeasureHead`): her head bone
  is at the base of the skull and she wears the T27 Crown (a helmet, 35 cm of skin over the bone), so the fingertip goes
  to the side of the Crown at 58 % of its height. The fingertip is the skin point farthest along the fingers
  (`MeasureTip`).
- The hands: Lucy's T49 models (`lucy_bare`, `lucy_guard`) have NO finger bones (22 humanoid bones, mitten hands). So
  only the arm and the hand placement change. `TempleFixed` has the finger muscles (index and middle out, ring, little
  and thumb curled) for a rig that has fingers; on her models they do nothing.
- Every power: the pose runs while any circle fills (mk_sargon and mk_estate too) and while she holds a thing.
- Tests: `PowersAndBarsTests.AssertStance` checks the temple hand (fingertip within 2 cm of the temple, over the
  shoulder, elbow out, fingers up). Bot: `tools/unity.sh play TrainingRoom Main_Menu chargepose 300` (fixed camera and
  close views, both outfits).

## mk_sargon (rounds 320, 322, 323, 324, CANON)

- Key 5 (`GameAction.PowerSargon`), flag `mk_sargon_unlocked` (end of act 2, never in the demo), `power_sargon`.
- Hold the attack key: the circle fills in 1.2 s (PROPOSED) with the charge pose; a full circle starts the short as built
  (`ShortController.Begin`: the freeze and the pain, 10 s, 25 shocks of 19.2, about half her HP, the second wind, no
  shock on a boss). A part circle fizzles at no cost; the defend press cancels. No MK: it works with every bar empty.
- With the flag, the SHORT bar never rises (`PsychicStats.AddShort`), no short starts by itself
  (`PsychicPowers.TryStartShort`), and the HUD hides the SHORT row. The MK row hides while it is selected.
- HUD: the yellow symbol `Resources/UI/Hud/UI_power_sargon.png` (take J).
- Room: SARGON TEST (`Editor/SargonTestSetup.BuildAll`, `Debug/SargonTestStart`): the flag, every bar empty, mk_sargon
  selected; a soldier, a guard and a lab worker in the short's reach, a power armour boss stand-in out of it; the
  figures wake by a switch. Tests `SargonTests`; bot `play SargonTest Main_Menu sargon 300`.
- OPEN: may she start it at low HP? Now yes, and it can kill her (the short as built). Does the start keep the pain and
  the scream now that she controls it? Now yes.

## mk_estate (rounds 325 to 334, 337, CANON)

- Key 6 (`GameAction.PowerEstate`), flag `mk_estate_unlocked` (end of act 3, never in the demo), `power_estate`.
- Hold the attack key: a short circle (0.6 s, PROPOSED) with the charge pose; a full circle takes, from every dead body
  in her room (`Player/Estate.Drain`), the HP the feed gives for it (the feed table by rank, civilians most) and 40 MK a
  body (PROPOSED), shared to the four bars (`PsychicStats.ShareMk`: equal parts, a full bar passes its part on). Free: no
  MK, no HP (round 337). A body gives once (`FeedableBody.Drained`) and turns grey (placeholder). A red streak goes from
  each body into her (`EstateStreak`, placeholder). The living give nothing.
- The room: the Room volume she stands in (`Room.At`, the volumes the cameras and RoomTracker use); a body counts when its
  hips are in it. With no volume: 10 m (PROPOSED).
- It replaces the feed: with the flag, no body shows "Feed on the body?" and `Feeding.Begin` refuses.
- HUD: the light red symbol #FF5A5A `Resources/UI/Hud/UI_power_estate.png`, no MK row. "NO DEAD TO DRAIN" when the room has
  nothing left (PROPOSED words).
- Room: ESTATE TEST (`Editor/EstateTestSetup.BuildAll`, `Debug/EstateTestStart`): E1 with four bodies (a nurse, an armed lab
  worker, a soldier, a guard) and a living guard, E2 next door with one body. She starts at 30 HP of 150 (the guard outfit),
  every bar at 10, mk_estate selected. The room also raises mk_sargon_unlocked (act 4 comes after it). Tests `EstateTests`;
  bot `play EstateTest Main_Menu estate 300`.

## Results (2026-11-21, night)

- Play mode: 74 of 74 (`EstateTests`, `SargonTests`, `PowersAndBarsTests`, `BrainFightTests.TheFight_Begins`, `HudTests`,
  runs/20261121-032542-test-playmode-139465). After the last pose and room changes: `SargonTests` 6/6, `EstateTests` 5/5,
  `OnePose` and the brain stance 2/2.
- The pose: fingertip 0.0 cm from the temple point, 0.19 m over the shoulder, the elbow 0.15 m out and 0.06 m under the
  shoulder (the pole `TempleElbow` (1, 0.25, 0): a higher pole put the elbow straight over the shoulder, a lower one hung it
  at her chest).
- mk_sargon: 150 HP to 72 (52 %), 26 shocks of 19.2, every bar still 0, SHORT 0; the boss stand-in 250 to 250.
- mk_estate: 4 bodies (nurse 40, armed lab worker 30, soldier 20, guard 20 = 110 HP), HP 30 to 140, each bar 10 to 50; the
  body next door and the living guard keep their 20. A bar at 95: 100, 61.7, 61.7, 61.7 (none of the 160 MK lost).
- Frames: `~/MEGA/glorified/renders/game/r320_charge_pose_sargon_estate/` (charge_pose, sargon, estate).
- Faults: a drained body only darkens (the tint multiplies its texture; a red uniform stays dark red, not grey). The dead
  figures' last lines go on for some seconds over the drain. The temple hand is a flat mitten: no two-finger shape without
  finger bones in her models.

## Round 339: mk_sargon is refused at low HP

Bruno: "Refuse at low HP". It never kills her.
- The line: the drain of one whole short (`ShortController.FullSelfDrain`): half her maximum over 25 shocks, times the shocks
  the loop really fires (26: the float steps of 10 s at 0.4 s), so 78 of 150, 52 of 100. At or under it, the press is refused
  (`PsychicPowers.SargonHpTooLow`), when the circle starts and again at the release: no HP, no short, no freeze. The HUD says
  "HP TOO LOW" (PROPOSED words) and the refusal sound plays (`Sfx.Refuse`, as "NOT ENOUGH MK").
- The second wind: with mk_sargon unlocked, every short is hers, and its drain stops at 1 HP (`ShortController.Shock`), so the
  drain never takes the second wind and never kills her, even when an enemy's hits take her HP during it. An enemy's hit can
  still kill her.
- Tests: `SargonTests.Sargon_AtOrUnderTheLine_IsRefused_AndCostsNothing`, `Sargon_JustOverTheLine_Starts_AndSheEndsAlive`,
  `Sargon_AHitDuringIt_TheDrainStillStopsAt1Hp`. Frame: `sargon/pose_02_sargon_refused_hp_too_low.png`.

## Round 340: the temple arm, the shoulder down

Bruno: "the temple pose is clearly breaking her arm; she should have the shoulders going down so the forearm can go back to
the head without looking weird".
- `TempleFixed` "Shoulder Down-Up" 0.35 (a shrug) to -0.4; the upper arm starts down (`TempleArmDownUp` -0.3); the elbow pole
  `TempleElbow` (0.35, -1, 0.25): under the shoulder, a little out and forward. The hand contact a little down and back
  (`TempleHeight` 0.52, `TempleDepth` 0.45) and the fingers more in to the head (`TempleFingers` (0.85, 0.1, 0.65)).
- lucy_bare: the elbow 0.15 m under the shoulder, 0.22 m out, 0.04 m forward; the forearm rises along her side to the helmet.
  `AssertStance`: the elbow at least 0.08 m under the shoulder, not more than 0.2 m in front of it.
- lucy_guard (not in a test): the elbow 0.04 m under the shoulder, 0.26 m out. Turning the fingers in (0.45 to 0.65) did not
  lower it. Its wrist is near straight over the shoulder, so the elbow circle has no low point there.
- SARGON TEST and ESTATE TEST raise mk_edgar_unlocked too: the HUD reads 1 2 3 4 5 (6).
- Fault found: `ProjectSettings/EditorBuildSettings.asset` went back to the committed file at 11:45 (not by this session), and
  the two rooms left the build list. `SargonTestSetup.BuildSargonTest` (CleanBuildSettings) put them back. Commit the file with
  the rooms, or the next restore drops them again.

## Round 340, later: the elbow forward, on both outfits (CANON)

Bruno: "Yes, fix guard"; then "maybe by pointing the elbow more forward rather than at a 90 degree angle it'll look more
natural"; then "it'll look more natural in both cases".
- The pole `TempleElbow` is (0.3, -1, 0.7): in front of the body, under the shoulder, a little out.
- lucy_guard: the contact goes down the side of the helmet until the elbow is 0.09 m under the shoulder (`FitTempleDrop`,
  1 cm steps, at most 10 cm, measured once for each model): 7 cm on lucy_guard, 0 on lucy_bare.
- Numbers (bot and tests): lucy_bare: the elbow 0.11 m under the shoulder, 0.21 m out, 0.13 m forward, the contact 0 cm down;
  lucy_guard: 0.10 m under, 0.24 m out, 0.06 m forward, the contact 7 cm down. Both: the fingertip 0.0 cm from the contact,
  the forearm's middle 0.31 to 0.33 m out from the head (it does not cross the face).
- `AssertStance` runs on both outfits (`OnePose_InTheGuardOutfit_TheTempleElbowIsUnderTheShoulderToo`): the elbow at least
  0.08 m under the shoulder, 0.05 to 0.4 m in front of it, the forearm beside the head.
- Before and after: `renders/game/r320_charge_pose_sargon_estate/charge_pose/before_after/`.

## Round 356: the elbow well forward, the forearm slanting down

Bruno: "elbow forward and forearm going down and at an angle as well" (the 0.13 m and 0.06 m forward were too small to see).
- `TempleElbow` (0.12, -0.33, 0.94): the elbow's target, on that line from the shoulder at the upper arm's length.
  `FitTempleDrop` takes, once for each model, the contact drop (0 to 10 cm) that puts the elbow nearest that target.
- `TempleFingers` (0.8, -0.35, 0.45): the fingers go up and back along the forearm's slant, so the wrist sits in front of and
  under the contact. This was the step that let the elbow come forward and down; a drop alone put the hand at the jaw.
- `TempleDepth` 0.55: the contact a little toward the front of the side of the head. `MaxTempleDrop` 0.10 (Bruno's 6 to 10 cm).
- Numbers: lucy_bare: 0.13 m under the shoulder, 0.00 m out, 0.24 m forward, the forearm 39 to 40 degrees from vertical,
  the contact 0 cm down. lucy_guard: 0.09 m under, 0.02 m out, 0.25 m forward, the forearm 68 to 69 degrees, the contact
  10 cm down.
- `AssertStance` (both outfits): under at least 0.08 m, forward 0.18 to 0.4 m, out more than -0.05 m, the forearm 25 to 80
  degrees from vertical, the forearm beside the head, the fingertip 0.1 m or more over the shoulder.
- Fault: lucy_guard's fingertips sit at the bottom edge of the helmet (the jaw and the collar), its forearm nearly level.
- Frames: `charge_pose/`, and `before_after/after2_*`.

## Round 365: lucy_guard has its own temple fingers (CANON)

Bruno: "Own guard fingers".
- `PowerArm.TempleProfile` (contact height and depth, finger way, most drop, elbow line), chosen by the model's class
  (`LucyModel.Current`) at each Bind: `BareTemple` (the round 356 values, unchanged) and `GuardTemple` (height 0.62, depth
  0.70, fingers (0.8, -0.35, 0.15), elbow (0.12, -0.6, 0.94), at most 4 cm down).
- Bot `play TrainingRoom Main_Menu templesweep 600`: 48 guard profiles, one line of numbers each. Its numbers differ from the
  test's stance (another lock and standpoint), so the pick was checked in the test.
- Numbers (test): lucy_bare: 0.13 m under, 0.00 out, 0.24 forward, forearm 39 degrees, 0 cm down. lucy_guard: 0.13 m under,
  0.03 out, 0.23 forward, forearm 33 degrees, 4 cm down, the fingertip 0.16 m over the helmet's lower edge (0.38 of the
  head's height over the head bone).
- The guard test adds: the drop at most 4 cm, the forearm at most 60 degrees from vertical, the fingertip at least 0.14 m
  over the helmet's lower edge (`PowerArm.HeadBottom`, `TempleTipOverHeadBottom`).
- Fault: the guard fingertips sit at cheek level on the side of the helmet, under the eye slot (lucy_bare's are at about the
  same level). A higher contact turned the forearm near upright (21 to 25 degrees).
- Frames: `charge_pose/`, `before_after/after3_lucy_guard_front.png`, `after3_lucy_guard_side.png`.
