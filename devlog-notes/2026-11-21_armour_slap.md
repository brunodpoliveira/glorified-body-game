# Rounds 310 to 315: the power armour's slap (2026-11-21)

Bruno: "the power armor melee attack should be a powerful back-hand slap that ragdolls lucy. the power armor should have some
one liners about it when the slap is successful, and the death screen also have hints about it". Then: "he 'arms' the slap as he
sets it up to attack, same logic as the enemies pointing when they gonna fire, then when he attacks he does the rest of the slap"
(the reference `~/MEGA/glorified/reference/characters/power_armour_smack_slap.mp4`).

- Every power armour kind slaps (`DummyShooter.MakeSlapper`, from the id `power_armour_*`): the free LEFT arm (the gun is in the
  right hand). ARMED through the aim and the circle (`EnemyGun.SlapArm`): the forearm across the chest, the hand beside the right
  shoulder, the elbow up and ahead, the chest coiled to his right. At the end of the circle the strike whips out; the hand meets her
  0.12 s later (`SlapContactSeconds`), and the hit, the throw and his line land on that frame. The follow-through: the arm straight
  out at his left, held 0.25 s, then back to the gun.
- The hit: 40 damage (twice the strike, by the difficulty), reach 2.8 m, 80 degrees each side; it starts within 2.2 m. The
  warning is 0.8 of a shot's (a strike's is 0.5).
- She lives: `Player/PlayerKnockdown` builds the ragdoll on her bones, throws her 6.8 m/s along the swing (to his left and away),
  she lies about 1 s, the pose blends back to the animator in 0.6 s, the controls come back (about 1.7 s in all). No hit lands while
  she is down and for 0.3 s after (`Health.SetDownGuard`); no gun starts an aim at her while she is down.
- She dies: the normal death fall with the slap's push (`PlayerDeathFall.PushNext`), killer `power_armour_slap`, its death screen
  and its six death lines (rounds 311 and 315).
- His lines: `slap lands`, `slap kills` (barks.csv, round 311, Bruno's picks).
- Proof: SlapTests 4/4 in AI TEST, the bot `tools/unity.sh play AiTest Main_Menu slap 300` (stills of the armed pose, the
  contact, the follow-through, the floor, the get-up, the fatal fall). Numbers PROPOSED.
