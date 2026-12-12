# 2026-11-27: the grenade launcher in one material (round 481)

Round 476 found it: the imported grenade launcher (W4b, the gun of `soldier_grenades`) had 11 materials and 33 maps
(88 MB). Each material is one draw in each pass (depth, colour, each shadow map). Every other gun has 1 or 2.

## What changed

- `tools/weapon_atlas.sh grenade_launcher` (Blender through the kit wrapper, then Unity):
  1. The stock FBX, its 33 maps and its manifest entry go to the record,
     `~/MEGA/glorified/renders/tests/T51_stock_props/unity_weapons/grenade_launcher/atlas/stock/`.
  2. `tools/weapon_atlas.py` packs the 334 UV islands of the 11 materials into one square (no turn, one scale for all:
     0.944 of the old texel density). It copies each map into the atlas with a Cycles emission bake (no light).
     The seams do not change, so the vertex count stays (4,584 in Blender).
  3. The manifest entry gets one material, `M_Shared_grenade_launcher_atlas`, with 3 maps of 1024 (BC7, mips).
  4. `StockWeapons.BuildAll`, then `InvectorEnemyFactory.BuildEnemyPrefabs -gbKinds soldier_grenades`.
- `tools/weapons_stock.json`: `"atlas": 1024` on the grenade launcher. `tools/weapons_stock.sh` calls the atlas step
  after its maps step, so a new stock import does not bring back the 11 materials.
- The old 11 materials and 33 maps stay in Assets as the record. Nothing uses them.
- `WeaponStills` (editor): seven fixed views of one weapon prefab, for before and after checks.

## Numbers (FigureAudit)

| | before | after |
|---|---|---|
| PF_Weapon_grenade_launcher | 11 materials, 33 textures, 88 MB | 1 material, 3 textures, 8 MB |
| soldier_grenades (whole figure) | 21 materials, 160 MB | 11 materials (6 unique), 16 textures, 80 MB |

Triangles 4,646 before and after. The hold points and the size did not move (less than 0.001 mm).

## Proof

- Sheet: `~/MEGA/glorified/renders/tests/T51_stock_props/unity_weapons/grenade_launcher/atlas/grenade_launcher_atlas_sheet.png`
  (before, after, difference x4; the mean pixel difference on the gun is 1.2 to 3.0 of 255).
- The holds bot (`play AiTest Main_Menu holds 300`): every soldier_grenades step passes. 127 of 129 in all; the 2 fails
  are the power armour walk frames (not touched here).
- Not measured: the frame time in the editor.
