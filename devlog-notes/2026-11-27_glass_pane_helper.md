# 2026-11-27: the window helper and the glass crack (T73, rounds 487 to 492)

Bruno: "editing the frosted glass texture to be sharper and with more lines" (round 487); "A, spider web" (round 490);
"the texture showing up is contingent on it being hit" (round 489); "a helper class for windows: destructible and invincible
windows" (round 491); "the glass is built on those" (round 492).

## What is built

- The decal: T73 A, the spider web, made by `~/MEGA/glorified/renders/tests/T73_glass_crack/crack_decal.py` from a copy of the G5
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

## The sweep (Bruno: "do a sweep to ensure that all glass stuff is under this glasspane class")

Every pane of glass in the builders goes through one `GlassPanes` call: `OuterWindow` (Invincible, a lock target, her comment: W9,
G18), `SealedWindow` (Invincible, her comment: the H7 gallery, the H6 arch, the G9b glass, the G13b glass blocks), `HoldGlass`
(Invincible, nothing else: the Hold's glass walls and floor, the booth's side panes, the H5 airlock door), `VisionPanel`
(Destructible, 30: the W3 door panels), `BoothDoor` (Destructible, two blasts), `PodWindow` (an invisible pane on the window of each
W16 pod, the pod's renderer its look). A flat face gets no collider: the wall behind it takes the hit, and a hit within 0.35 m of the
glass is a hit on the glass (`GlassPane.PaneAt`). The glass props (`Breakable.Kind.Glass`: the cabinets, the monitors) keep their own
break, and a hit on one puts the decal on it (`GlassPane.CrackProp`, up to 4; not the chandelier).

## Round 501 (Bruno: "it needs to be clearer somehow; it's barely visible even on the closeup")

A2: the web of A with lines 3 times thicker, a brighter core, a stronger dark edge, a milky crushed zone of 19 % at the impact point.
The crack grows with the pane (0.35 to 0.8 m). The material glows at 140 % of its texture, white-grey. The mip chain: Kaiser, bias
-0.5, coverage kept.

## Tests

`tools/unity.sh test playmode GlassPaneTests` (3 tests), the glass tests of `HoldTests`, and the guard
`tools/unity.sh test editmode GlassPaneSceneTests` (Act1 and Act1_Ward): it fails when a glass renderer that draws is not on the helper
and not on its allow list (debris, shards, table glasses, light panels, the mirror, screens, the stock props).

## Faults and lessons

1. The first `PatchScenes` run hung in batch mode before its first log line (0 % CPU, 28 min). The crack material was made with
   `Directory.CreateDirectory` plus `AssetDatabase.CreateAsset` in a folder the asset database did not know, then `SaveAssets`. Now:
   `AssetDatabase.CreateFolder`, `SaveAssetIfDirty` for the one material, and a log line for each step. It runs in 2 to 3 min.
2. A PlayMode census of the glass missed most props: the room cull turns off the renderers of the rooms she does not see. The guard
   reads the saved scene in EditMode instead.
3. `scratchpad/cscheck/cscheck.py` compiles both assemblies with Unity's own compiler and the scratch files in place, in 20 s. Two
   compile errors of mine reached the shared project before it existed.
4. A thin-line decal disappears at 8 to 10 m with plain mip maps (the average alpha is 3 %). `mipMapsPreserveCoverage` keeps it.
