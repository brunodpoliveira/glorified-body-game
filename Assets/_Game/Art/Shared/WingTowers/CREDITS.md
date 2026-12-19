# Credits: the patient wing and the towers (test T90)

This folder holds the new textures and models of the act 1 expansion (the patient wing P1 to P5, the lifts, the two
towers and the sky bridge). Made by `~/MEGA/glorified/production/tests/T90_wing_towers_assets/` on 2026-12-18. Every
file here can be in this public GPL repository.

## Poly Haven models, CC0 1.0 (no credit required)

All of them come from [Poly Haven](https://polyhaven.com), as glTF with 1k maps. Each model stands on y = 0 and has
its metal and smoothness map packed for URP Lit.

| Files | Title | Authors | Source | Licence | Changes |
|---|---|---|---|---|---|
| `SM_WT_tall_mirror` | "Ornate Mirror 01" | James Ray Cock | [https://polyhaven.com/a/ornate_mirror_01](https://polyhaven.com/a/ornate_mirror_01) | CC0 1.0 | decimated from 14246 to 7999 triangles, scaled by 2.4, maps at 1024 |
| `SM_WT_lounge_armchair` | "Modern Arm Chair 01" | Vibrant Nordic | [https://polyhaven.com/a/modern_arm_chair_01](https://polyhaven.com/a/modern_arm_chair_01) | CC0 1.0 | decimated from 8916 to 8000 triangles, maps at 1024 |
| `SM_WT_leather_chair` | "Mid Century Lounge Chair" | Kuutti Siitonen | [https://polyhaven.com/a/mid_century_lounge_chair](https://polyhaven.com/a/mid_century_lounge_chair) | CC0 1.0 | scaled by 0.85, maps at 1024 |
| `SM_WT_leather_sofa` | "Sofa 02" | Kirill Sannikov | [https://polyhaven.com/a/sofa_02](https://polyhaven.com/a/sofa_02) | CC0 1.0 | maps at 1024 |
| `SM_WT_nightstand` | "Classic Nightstand 01" | Kirill Sannikov | [https://polyhaven.com/a/ClassicNightstand_01](https://polyhaven.com/a/ClassicNightstand_01) | CC0 1.0 | maps at 512 |
| `SM_WT_side_table` | "Side Table 01" | James Ray Cock | [https://polyhaven.com/a/side_table_01](https://polyhaven.com/a/side_table_01) | CC0 1.0 | maps at 512 |
| `SM_WT_card_drawers_wood` | "Vintage Wooden Drawer 01" | James Ray Cock | [https://polyhaven.com/a/vintage_wooden_drawer_01](https://polyhaven.com/a/vintage_wooden_drawer_01) | CC0 1.0 | scaled by 0.7, maps at 1024 |
| `SM_WT_steel_desk` | "Metal Office Desk" | Ulan Cabanilla | [https://polyhaven.com/a/metal_office_desk](https://polyhaven.com/a/metal_office_desk) | CC0 1.0 | maps at 1024 |
| `SM_WT_notebook` | "Binder Notebook" | DaDrood | [https://polyhaven.com/a/binder_notebook](https://polyhaven.com/a/binder_notebook) | CC0 1.0 | decimated from 18077 to 8000 triangles, maps at 512 |
| `SM_WT_dining_chair` | "Dining Chair 02" | James Ray Cock | [https://polyhaven.com/a/dining_chair_02](https://polyhaven.com/a/dining_chair_02) | CC0 1.0 | decimated from 22013 to 8000 triangles, maps at 1024 |
| `SM_WT_round_table` | "Round Wooden Table 01" | Ulan Cabanilla | [https://polyhaven.com/a/round_wooden_table_01](https://polyhaven.com/a/round_wooden_table_01) | CC0 1.0 | decimated from 8640 to 8000 triangles, scaled by 0.75, maps at 1024 |
| `SM_WT_picture_frame` | "Fancy Picture Frame 01" | Rob Tuytel, Rico Cilliers | [https://polyhaven.com/a/fancy_picture_frame_01](https://polyhaven.com/a/fancy_picture_frame_01) | CC0 1.0 | maps at 512. Only the frame and the weave of the canvas: the painting is our own work |
| `SM_WT_suite_bed` | "Gothic Bed 01" | Kirill Sannikov | [https://polyhaven.com/a/GothicBed_01](https://polyhaven.com/a/GothicBed_01) | CC0 1.0 | decimated from 18745 to 8000 triangles, maps at 1024 |
| `SM_WT_vase` | "Ceramic Vase 01" | James Ray Cock | [https://polyhaven.com/a/ceramic_vase_01](https://polyhaven.com/a/ceramic_vase_01) | CC0 1.0 | decimated from 10296 to 8000 triangles, maps at 512 |
| `SM_WT_coffee_table` | "Coffee Table Round 01" | Ulan Cabanilla | [https://polyhaven.com/a/coffee_table_round_01](https://polyhaven.com/a/coffee_table_round_01) | CC0 1.0 | maps at 1024 |
| `SM_WT_coffee_cart` | "Coffee Cart 01" | Joe Seabuhr | [https://polyhaven.com/a/CoffeeCart_01](https://polyhaven.com/a/CoffeeCart_01) | CC0 1.0 | decimated from 27659 to 8000 triangles, scaled by 0.5, maps at 1024 |
| `SM_WT_credenza` | "Modern Wooden Cabinet" | Patrik Pangerl | [https://polyhaven.com/a/modern_wooden_cabinet](https://polyhaven.com/a/modern_wooden_cabinet) | CC0 1.0 | decimated from 24976 to 8000 triangles, maps at 1024 |

## Our own work

- `Surfaces/`: tileable textures. The colour maps are pictures made with Nano Banana Pro through RFab, then made
  tileable and given a normal map by the T52 method. The emission and metal maps come from the colour map by script.
- `Signs/`: signs, plates and papers. A Python script draws them (`signs.py`). The words come from `DEMO_PLAN.md`.
- `Props/picture_frame/T_WT_picture_art_*`: the two paintings (a railroad, a dam). Pictures made with Nano Banana Pro
  through RFab, put on the canvas map of the frame by script (`art.py`).
- `Surfaces/T_WT_rain_*`: the rain layers. `rain.py` cuts the streaks out of the rain glass picture and draws the drops.
- `Shapes/`: models built by a Python script (`shapes/models.py`), on one atlas with one material (`M_WT_shapes`).

## Fonts in the baked textures

The fonts are not in the game. They are only drawn into the textures, which their licences allow.

| Font | Licence |
|---|---|
| Roboto Condensed, Arimo, EB Garamond (the game fonts) | Apache 2.0, Apache 2.0, OFL 1.1 |
| Caveat | SIL OFL 1.1 |
| Permanent Marker | Apache 2.0 |
| Special Elite | Apache 2.0 |
| Courier Prime | SIL OFL 1.1 |
