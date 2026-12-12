# Lucy's heavy armour in Unity, then rigged with her clips (2026-11-21, rounds 368 and 369)

Bruno's words (RULINGS.md round 368): "add the power pack to its back first, then import it into the unity project".
Round 369: "rig it next, with lucy's animations".

## What is in the project now

- `Assets/_Game/Characters/Prefabs/heavy_armour.prefab`: heavy_armour > Model (the FBX at 1:1, 2.70 m) with an Animator:
  its own Humanoid avatar, Lucy's controller `Anim/lucy_bare.controller`, no root motion.
- `Assets/_Game/Characters/HeavyArmour/`: `heavy_armour.fbx`, two map sets at 1024 (`heavy_armour_*` for the suit,
  `heavy_armour_plates_*` for the slabs and the pack: base colour, normal, metal-smoothness), two URP Lit materials,
  `heavy_armour.slabs.json` (the 21 slabs: the fall-off order, the new names, Bruno's source names),
  `heavy_armour.rig.json` (the joints, the bone of each slab), `heavy_armour.parts.json`.
- No catalog row, no outfit, no scene, no script on the prefab: no gameplay hook yet (round 368).

## How it is made (`tools/heavy_armour.sh`)

1. A copy of Bruno's file (`renders/tests/T63_heavy_armour/model/heavy_armour_slabs_detail.blend`; his file is only read).
2. `tools/heavy_armour_blender.py`, the T27 bake method: the TRELLIS.2 mesh (991,000 faces) goes to a bake source of
   300,000, then a 12 mm solidify, an 8 mm voxel remesh and a collapse to 9,000 triangles, new UVs, and Cycles bakes the
   base colour, the metal-rough and the normal from the full surface. The slabs: rotation and scale applied (the four
   mirrored copies come out with their faces the right way), decimated to 13 %, and with the pack they share one atlas
   baked from Bruno's procedural steel (the streaks and the scorch are in the texture now).
3. `tools/heavy_armour_rig.py`: Lucy's 23 bones (the same names and parents as the T53 lucy_bare file), the joints on
   the suit. RIGID PIECES: the mesh is cut along the joint planes (knee, ankle, hip, waist, neck, elbow, wrist), each
   triangle goes to one bone, and the mesh is split between bones, so every vertex follows one bone at weight 1.
   The slabs and the pack are children of bones (slab_bone in `heavy_armour.rig.json`), so a slab can fall off alone.
4. `HeavyArmourAssets.BuildAndShots`: the import, Lucy's Humanoid map (`MapLikeLucy`), the materials, the prefab, the
   shots. `CreateCharacterAssets.BuildAll` calls `HeavyArmourAssets.Build` at its end (it makes a new Lucy controller).

## What went wrong on the way

- The first collapse stopped at 87,000 triangles (9,615 non-manifold edges in the TRELLIS.2 mesh): the voxel remesh fixed it.
- The remesh alone turned the open sheets (the back of the torso, the calves) into bars and holes: the solidify fixed it.
- The static import (`bakeAxisConversion`) faced -z: the rigged import uses the axes of the character FBX files and faces +z.
- Unity's own Humanoid map took the visor slab for an eye and skipped the chest, the upper chest and the toes: the
  suit now takes Lucy's map.
- A batch edit-mode render does not skin the body again: the first clip strip showed the slabs flying off a body at rest.

## Numbers

- Triangles in Unity: the base 13,172 (9,000 before the joint cuts), the pack 996, the 21 slabs 9,212 (228 to 964 each),
  23,380 in all (Lucy: about 18,000 and the 2,800 Crown). Height 2.71 m, the feet at -0.005 m.
- Maps: 1024 x 1024, point sampling, compressed (round 305). The base: metal on 8.7 % of the texels. The plates: the
  steel at metal 0.85, smoothness median 0.53 (Bruno's procedural material, baked).
- The rig: 23 bones (Lucy's), 22 Humanoid bones (Lucy's map), 8,213 vertices in Blender, each on one bone. The
  heights of the joints: hips 1.12, knees 0.70, ankles 0.14, waist 1.50, neck 2.12, shoulders 1.93, elbows 1.52,
  wrists 1.00 m.
- Lucy's clips on the suit (`HeavyArmourAssets.AnimShots`, Lucy's controller, Speed 0 / 0.5 / 1, 18 frames): the
  longest edge of the body x1.0000 of its rest length (no stretch), the left thigh turns up to 20.6 degrees in the walk
  and 71.3 in the run. The widest gap between two pieces: the knees 0.4 cm, the elbows 0.2 cm, the wrists 0.1 cm, the
  ankles 0.2 cm; the hands against the thighs 1.9 cm (the remesh had joined them; they come apart in the walk).
- Tests: `HeavyArmourImportTests` (6) and `CharacterImportTests`, 62 of 62 pass
  (`runs/20261121-190400-test-editmode-416487`). The static import before the rig: 59 of 62 (it faced -z; Unity drops 6
  degenerate triangles of the visor), both fixed.

## Proof

`~/MEGA/glorified/renders/tests/T63_heavy_armour/unity_import/shots/`: `heavy_armour_{front,back,side,three_quarter}.png`,
`heavy_armour_lineup_lucy.png` (beside Lucy, 1.70 m), `anim/` (36 frames) and `anim_strip.jpg` (rows: idle front, idle
side, walk front, walk side, run front, run side). The static import: `static_sheet.jpg`. The rig in Blender:
`rig_check/rig_check_sheet.jpg` (a colour for each bone, and a hard test pose).

## Faults and open points

- Lucy's run leans far forward on the suit: from the front the head sinks into the collar and the chest blade comes
  down over the belly. The clips stay
  hers (round 369); a suit run is for Bruno.
- The walk and the run play at Lucy's pace (`ApplyPace` for 1.70 m): the 2.7 m suit would slide its feet at her speed.
- The shoulder pads (slabs 3 and 4) ride the clavicles, the shoulder caps ride the upper arms: a high arm swing can turn
  the cap into the pad.
- A few faces of the plates show white specks: their UVs fall on texels the bake did not reach (smoothness 1).
- The joint heights come from the orthographic views (PROPOSED). The fall-off order is the slab number (PROPOSED).
