# The room surfaces of the Act1 slice (floor 2)

Round 290 (Bruno, 2026-11-20): "one of the reasons it's easy to get lost is because rooms look the same". Each room now
has its own floor, walls, ceiling and white of light. The code: `Scripts/Editor/Act1/Act1Art.cs`, `LookOf` (the table)
and `Tiles` (metres for one repeat). The materials: `Art/Shared/Surfaces/M_Shared_<thing>.mat`, a tinted copy for each
room in `Art/Rooms/<room>/`. The textures: T52 (`production/tests/T52_level_textures/README.md`), N21 to N24 made in
round 290 (§3.14 there). The light (round 290, CANON): clean and bright, no horror-movie dark; the dark comes only from
the lamps that a fight breaks. Only W9 and the two corridors keep a soft blue and purple wash.

| Room | Walls | Floor | Ceiling | Light |
|---|---|---|---|---|
| H1 to H5 (the box of the Hold) | clear glass in white steel frames (cold blue) | clear glass over the hall, white frames | `white_panel` | white, a touch of cold blue |
| H4 (the theater) | as the box | `tile_white` | `white_panel` | as the box |
| H6, H7 (landing, gallery) | `black_panel` | `steel_grating` | `black_panel` | cool white |
| H8 (save room) | `white_panel` | `white_panel` | `white_panel` | cool white |
| H9 (office) | `black_panel`, lacquered | `wood_veneer` (walnut) | `black_panel` | warm |
| W2 (north corridor) | `tile_black` | `terrazzo`, light grey | `ceiling_tile` | white, soft blue and purple wash |
| W3 (patient rooms) | `wall_sheet`, mint | `vinyl_speckle` | `ceiling_tile` | warm white |
| W4 (shower room) | `tile_white`, pale blue | `safety_floor`, pale blue | `ceiling_tile` | cool white |
| W5 (south corridor) | `tile_black` | `vinyl_speckle`, blue grey | `ceiling_tile` | white, soft wash |
| W6 (staff lockers) | `painted_plaster`, steel blue | `safety_floor` | `ceiling_tile` | white |
| W7 (therapy gym) | `wall_sheet`, sage | `rubber_floor` | `ceiling_tile` | white |
| W8 (induction suite) | `white_panel` | `tile_white`, cool | `ceiling_tile` | cold white |
| W9 (nurses' station, CANON rounds 83, 88) | `tile_black` | `carpet_felt`, grey | `ceiling_grid` (black, lit lines) | white, blue and purple wash |
| W10 (research office) | `painted_plaster`, cream | `carpet_felt`, warm | `ceiling_tile` | warm |
| W11 (mapping lab) | `white_panel`, cool | `vinyl_speckle`, cool | `ceiling_tile` | cool white |
| W12 (stairwell) | `concrete_block` (T52 N3) | `terrazzo`, mid grey | `panel_concrete` (R7) | white, brighter |
| W13 (security post) | `painted_steel`, slate blue | `vinyl_speckle`, dark grey | `ceiling_tile` | white |
| W14 (day room, CANON rounds 94, 95) | `painted_plaster` in five colours, `board_concrete` frames | `foam_mats` | `board_concrete` | warm, from the roof strips |
| W15 (staff kitchen) | `tile_white`, cream | `safety_floor`, beige | `ceiling_tile` | warm |
| W16 (cold room) | `white_panel`, icy | `safety_floor`, cold grey | `white_panel` | cold blue white |
| W17 (storage) | `painted_plaster`, grey | `safety_floor`, grey | `panel_concrete` | dim white |

New textures of round 290 (Nano Banana Pro, 16,000 tokens each, not yet picked by Bruno): N21 `vinyl_speckle`, N22
`ceiling_tile`, N23 `wall_sheet`, N24 `safety_floor`.
