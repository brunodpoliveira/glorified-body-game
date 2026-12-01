# 2026-12-01: the god cheat and the soldier spin (round 557)

Bruno played Act1 in the editor up to the Dining Hall G18: "the animations after they fire make the soldiers twist and turn
around themselves in a very unnatural way. trying to grab one is hard; i'll need some invincibilty cheat for debvugging as
well. it's hard to both keep track of health and what the soldiers are doing to grab the screenshot".

## 1. The god cheat: Shift+F4

- Shift+F4 turns the god cheat on and off (`DebugKillKey.ToggleGod`). Dev builds and the editor only, as the other debug keys.
  F4 alone still kills her, also with the cheat on (`DebugKillKey.KillHer`; `Health.Kill` passes the cheat).
- While it is on, the debug status line (top left) starts with `GOD`. Each toggle writes a line in the console:
  `[DebugKillKey] Shift+F4: god cheat ON (no damage to her).`
- How: `Health.PlayerGod` (static, so it stays on through a checkpoint reload; a new play session starts with it off).
  `Health.IsGod` is true for her Health only, and `IsInvulnerable` includes it. Every damage path asks `IsInvulnerable`
  (through `TakeDamage` or before it): the shots, the bursts and the shotgun, the melee and the power armour's slap, the
  grenades and the rockets, fire, the laser, the gas and the knock-out of `Drowsiness`, the halon, the brain's strikes, the
  sleepers, the short's own drain. So her HP never drops, and the second wind stays unused. A hit she does not take does
  not throw her (the slap's knock-down needs a hit), as in a dodge.
- The short's drain that falls during the cheat is dropped (`ShortController`): no late damage when the cheat goes off.
- Test: `GodCheatTests` (2 of 2 pass): the training dummy fires 2 shots with the cheat on, HP 150 of 150; a direct 35 and a
  direct 1500 leave 150, she lives, the second wind is still ready; off again, the next shot takes 15 (135 of 150) and a
  direct hit takes HP; on again, F4 kills her. The status line shows `GOD` only while the cheat is on.
