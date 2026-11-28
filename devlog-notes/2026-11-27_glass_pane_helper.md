# 2026-11-27: the window helper and the glass crack (T73, rounds 487 to 492)

Bruno: "editing the frosted glass texture to be sharper and with more lines" (round 487); "A, spider web" (round 490);
"the texture showing up is contingent on it being hit" (round 489); "a helper class for windows: destructible and invincible
windows" (round 491); "the glass is built on those" (round 492).

## What is built

- The decal: T73 A, the spider web, made by `~/MEGA/glorified/renders/T73_glass_crack/crack_decal.py` from a copy of the G5
  foyer panel texture (`T_Shared_painted_steel_BaseColor`: the panels carry painted steel, not glass). In the game:
  `Art/Shared/Decals/T_Shared_glass_crack.png` (1024, clamped, mip maps that keep the coverage of the thin lines) and
  `Resources/Decals/M_GlassCrack.mat` (URP Lit, see-through, two-sided, queue 3010).
- `Destruction/GlassPane`: one pane of glass, Destructible or Invincible. A hit puts the decal at its point on the face, turned at
  random, and plays `glass_crack`; more hits add cracks up to 8. The hits: `Breakables.HitCollider` (bullets, lasers, thrown
  bodies; also a hit on a wall within 0.35 m behind the glass), `Breakables.Splash` (blasts, explosions), `HitEventBus` (a power
  aimed at the pane), `OnCollisionEnter` (a body that is not kinematic, 4 N s or more). Destructible: health, or a count of direct
  blasts; the break is `DestructionFx.Break(Glass)`. Invincible: never breaks.
- `Interaction/GlassPaneComment`: her comment on an invincible pane, the rows `Outer_Window` and `Outer_Window_Cracked` of
  `game/examine.csv`. The point of the key follows her along the glass.
- `Editor/Destruction/GlassPanes`: the one call. `Make(parent, name, centre, rotation, size, kind, ...)` builds a box of glass;
  `Fit(gameObject, kind, ...)` puts the logic on glass a builder made. Window glass: unlit, 7 % cold tint (the lit Hold glass
  showed the reflection probe over the W9 window and hid the yard). `PatchScenes` applies it to the saved `Act1` and `Act1_Ward`.
  `Stills` renders the cracks at the fixed cameras.
- Wired: W9 yard window (`DemoNight.Yard`, Invincible, a lock target), H4 booth door (`DemoHold`, Destructible, health 400, two
  blasts; `GlassDoor` follows the pane; the white bar is gone), G18 Dining Hall window (`Act1DiningWindow.Build`, Invincible).

## Tests

`tools/unity.sh test playmode GlassPaneTests` (3 tests) and the glass tests of `HoldTests`. The level test fails when a pane of glass
has no helper; the panes whose kind waits on Bruno are in `GlassPaneTests.KindOpen`.

## Faults and lessons

1. The first `PatchScenes` run hung in batch mode before its first log line (0 % CPU, 28 min). The crack material was made with
   `Directory.CreateDirectory` plus `AssetDatabase.CreateAsset` in a folder the asset database did not know, then `SaveAssets`. Now:
   `AssetDatabase.CreateFolder`, `SaveAssetIfDirty` for the one material, and a log line for each step. It runs in 2 to 3 min.
2. A thin-line decal disappears at 8 to 10 m with plain mip maps (the average alpha is 3 %). `mipMapsPreserveCoverage` keeps it.
