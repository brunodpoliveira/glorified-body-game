# THE GLORIFIED BODY (the game): read first

A tank-control horror game in Unity 6, a refinement of Galerians (PS1, 1999). Lucy, a young adult woman with no
memory and three psychic powers, escapes the cult's lab. Started 2026-10-20 (the pivot from the video series).

- **Design (CANON):** `/home/pc/MEGA/glorified/DEMO_PLAN.md` (the rules, the map, the beats, the
  puzzles, what waits on Bruno). If the code and this file disagree, the file wins, or you ask Bruno.
- **World and story:** `/home/pc/MEGA/glorified/LORE.md`, and the lines in `DEMO_SCRIPT.md` there.
  Bruno's words by round: `RULINGS.md`. The old `03_GAME_DESIGN.md` and the bible are in its `archive/`
  (consolidated 2026-11-06).
- **Art rules, read before any art work:** `~/MEGA/glorified/production/ART_LESSONS.md`.
- **Asset lessons, full detail:** `/home/pc/MEGA/glorified/production/tests/T15_3d_set/LESSONS_LEARNED.md`.
- **Agents:** `glorified-body-game` builds the game, `glorified-body-writer` writes the story, the cutscenes, the
  barks and the devlog scripts. Bruno decides.

## State

- 2026-10-20: steps 1, 2 and 3 done. Step 1: the project at the repo root (public GitHub repo, GPL-3.0), the
  menu loop and the batch harness. Step 2: tank controls with a dodge, fixed cameras per room, auto-lock with a
  target switch. Step 3: the circle charge with BLAST, FIRE and TELEKINESIS, the HP / NALCON / SHORT bars, the
  short, the drugs, a capsule dummy shooter with the canon telegraph, the greybox HUD.
  Proof: 34 EditMode tests, 59 PlayMode tests, the structural bot (24 steps) and the look bot (19 steps), see
  `devlog-notes/`.
  The step 1 kill volume (the dark box at the east wall) is out of the room since 2026-10-21: Bruno walked into
  it and died (`devlog-notes/2026-10-21_kill_volume.md`). The bot and the tests kill through `Health`.
- 2026-10-21, the cast in the engine (`devlog-notes/2026-10-21_characters.md`): the nine T19 models are in the
  room. `tools/characters.sh` (Blender, GLB to FBX plus a 1024 base colour, the figure turned to +z) then
  `CreateCharacterAssets.BuildAll` (Humanoid import, matte URP materials, the Lucy and Enemy animator
  controllers with Invector clips as placeholder poses, prefabs, the catalog in `Resources/Characters/`). Lucy
  (lucy_bare, 1.70 m) stands on her root with a 1.7 m controller, the dummies wear the guard and the soldier, the
  other six stand along the north wall. Body points in `Characters.Body` (chest 1.2, muzzle 1.3). The T19 walk
  and run clips travel in the source: `tools/characters_clips.py` measures each clip into `<class>.clips.json`,
  the import reads it and gives the travel to the root motion (not applied), so every clip plays in place
  (Bruno's morning check: "her model slides back"). A new class needs its measurement file, or the EditMode
  test `CharacterImportTests` fails.
- Adjustments after Bruno's two plays (2026-10-20, `devlog-notes/2026-10-20_adjustments1.md` and `_adjustments2.md`):
  the dodge is directional (Space plus a direction key, or a double tap). The press is forgiving (Bruno,
  2026-10-21, `devlog-notes/2026-10-21_dodge_input.md`): a press inside the cooldown waits 0.5 s and fires when
  the dodge is ready, a direction key up to 0.1 s after Space aims the dash, the key pressed last wins, the
  double tap window is 0.4 s. Debug keys F5 to F9: fill the SHORT
  bar, start the short, refill her, nalcon -25 / +25. A full SHORT bar holds until a short or a drug (CANON), and
  with a full bar the attack or the defend press starts the short at once. The short lasts 16 s, she walks slowly
  (no run, no dodge), same damage per shock, half her HP. The telegraph circle is on the HUD over her, with an
  edge arrow for a shooter outside the frame, and `Cam_SouthWest` looks along the south wall so the arrow shows
  in the room. Telekinesis: a held enemy turns with her, a second press throws it where she faces (both hurt),
  and RMB catches a bullet near her and sends it back (props and the floor shield later). FIRE ignites only at a
  full charge, a part charge is a flash that breaks the aim. The HUD warns on low HP, low nalcon and high SHORT
  (icon, "!", word, three beeps once). The second wind: the first lethal hit leaves her at 1 HP, invulnerable
  2.5 s, once. Nude outfit nalcon recharge 2 per second.
  OPEN for Bruno: difficulty as percentages (easy 100, normal 150, hard 200, custom). Drugs and HP: see 2026-10-30. Later (Bruno, 2026-10-21): the Invector FSM AI with "move or shoot, never
  both", props from free assets or Invector's placeholder weapons, the psychic scan (a clue from an object), the
  logs (grab and read).
- 2026-10-22, step 4 built, the look test (`devlog-notes/2026-10-22_look_test.md`): `LookTest.unity` is the
  Gallery of floor 1 (16 x 8 m concrete, planters, columns, conduits, the steel door, the gear panels, hard
  spots and wall washers, ambient near black), Lucy, a soldier and a guard, three fixed cameras with zones.
  `LookTestSetup.BuildLookTest` makes the renderers (GB_Full: a character stencil mark plus the 32-level Bayer
  dither on the background, GB_Expensive: plus ambient occlusion, GB_Plate: the plate blit plus the room as
  depth only), the Simple Lit materials, the texture imports and the scene. `LookDirector` (F3 cycles since the
  morning, a label at the top left) swaps greybox / real time / plate: the plate is the room rendered once per camera into a
  720p texture, the characters drawn over it (`PlateBlitFeature`, Render Graph). The URP assets carry the look
  for the whole game: render scale 2/3 (720p of 1080p), linear upscale, hard shadows only, per-pixel spots.
  Textures: `tools/look_textures.sh` (RFab Nano Banana, 1024 px, mirror wrap) with
  `tools/look_textures_procedural.py` as the fallback (RFab gap 11: the default model draws scenes). F11 in the
  training room loads the look test room. Shots for Bruno's pick: `~/MEGA/glorified/renders/game/look_test/`.
- 2026-10-22, the second look test (`devlog-notes/2026-10-22_look_test2.md`), after Bruno's morning rulings
  (F10 is the editor's menu key, 2K textures and clarity, the relief painted in the texture and subtle greebles
  on concrete, a camera for every section): `LookTest2.unity` is the skylight corridor of T12 GALLERY_v3 plus
  the recovery room and the therapy gym of T18, with seven cameras; the Gallery got a fourth camera
  (Cam_Corner), skirting, a steel band, grilles and a junction box. `LookTestSetup.BuildAll` builds both,
  `BakeAll` bakes the bounce light (lightmaps indirect only, probes; the spots stay live and hard). Four
  dressings on F3: Greybox, RealTime (no bounce, the ruling), RealTimeBaked, Plate (bounce, ambient occlusion).
  F11 cycles the look rooms. The textures are 2K from Nano Banana Pro (`--res 2k`, $0.32 each, 66 MB in git),
  trilinear, aniso 8. The shadow atlas is 4096 (eleven spots in 2048 were halved). The PlayMode coverage test
  (every floor point in the frame of its zone's camera) runs on both rooms.
- 2026-10-22, THE PICK (`devlog-notes/2026-10-22_look_pick.md`): "real time with the baked bounce looks the
  best; the pure plates lose char shadows and aren't that much better image-wise". So: every room is lit live
  by hard spots with the bounce baked (`LookTestSetup.BakeAll` per look scene; a game room needs its bake
  too), the plate stays in the look test as a reference. The frame is 1080p (`LookDirector.LookRenderScale`
  1). The LOOK option (Options > Display, `SettingsManager.LookQuality`, `LookQualityApplier` on the gameplay
  systems): Authentic (GB_Full: the dither, no anti-aliasing) or Clear (the stock renderer, MSAA 4x, SMAA).
  Lucy is on the Player layer and every figure on the Enemy layer in every room (the stencil mark). Skylight
  shafts point straight down, the ferns stay crossed cutout cards. Bruno's rule: "we want the vibes of the
  look, but we don't need to be clamped by the same tech limitations; we can cheat".
  OPEN for Bruno: the darkness level, the texture scale.
- 2026-10-22, step 5, the tutorial mode (`devlog-notes/2026-10-22_tutorial.md`; Bruno's order: "tutorial
  mode, a test log, psychic scan (one test image, one test video), props, fsm ai"; his rulings of the day in
  `03_GAME_DESIGN.md` §11: exp levels with civilians worth more, the firemen farm, the short shocks one enemy
  at a time, retreat by rank). `Tutorial.unity` (`TutorialSetup.BuildTutorial`, then `BakeTutorial`) is the
  therapy gym (the shared `LookTestSetup.BuildTherapyGym`) with four padded targets (`Target_1..3`,
  `Target_Gun` with a DummyShooter off until its step), a capsule, three cameras. `TutorialDirector` runs
  eleven steps on the player's own actions (walk, run, dodge, switch, blast, fire, lift_throw, catch, capsule,
  short, complete), `TutorialPromptUI` shows the presenter's placeholder line and the hint with the bound
  keys, F2 skips. The TUTORIAL button in the main menu. `TutorialDrive` plays it through the virtual pad for
  the test and the bot (`play Tutorial Main_Menu tutorial 400`). `CameraCoverage` is the shared coverage
  check. The later features add a step each.
- 2026-10-22, the Interact and Scan keys (`devlog-notes/2026-10-22_interact_scan.md`): E interacts (an item asks
  "Take it?" first: E takes, S leaves; a log opens for reading), F scans (a picture or a clip fills the screen),
  separate keys (Bruno). `ItemInventory` with slots from the outfit (nude 4, guard 8, PROPOSED), `Interactor`,
  `PsychicScanner`, `Scannable`, `ItemPickup`, `ItemDefinition` (`Scripts/Interaction/`), `InteractionUI` on
  every room. Placeholders: the test log (`Resources/Items/item_test_log.asset`), the scan picture and clip
  (`Assets/_Game/Scan/`, ffmpeg cards, the clip VP8 webm because the Linux editor has no H.264). The tutorial
  has 14 steps (log, scan_image, scan_video added). The look rooms' cameras follow the game-room coverage rule
  (1.2 m near skip) now. Bruno's words on the presenter's lines: refine them after the scan step.
- 2026-10-22, night, the inventory (`devlog-notes/2026-10-22_inventory.md`): I opens an overlay that pauses the
  game (`GameState.Inventory`, only its keys pass `GameManager.AllowsAction`), after the Galerians item screen
  (`InventoryUI`). Key items (keys, logs, the injector) take no slot; grabbables (objects, every drug) take one
  each; `DrugInventory` draws on the item slots. `DrugPickup` is gone: pills are `ItemPickup`s that ask first.
  `Interactable` is the base of `ItemPickup` and `LockedDoor` (a message without the key, a question with it).
  The tutorial gym has a test key, a locked door with a closet (a red pill, its own camera). Pickups are unlit
  (`ItemAssets`, after Resident Evil 4). The scan reaches 1.5 m. Tutorial: 17 steps. FOR LATER (§12 of the
  design): nalcon becomes MK, the power names mk_warspite / mk_erebus / mk_orzabal / mk_edgar, Telekinesis holds
  until thrown, slammed or hit, Fire damages only at a full charge, MK at 50 percent or more doubles damage and
  charge speed.
- 2026-10-22, late, the combat block (`devlog-notes/2026-10-22_combat_block.md`): Telekinesis holds with no
  timer until a short press throws it, a full charge on it slams it (`PsychicPowers.TrySlam`, full cost, full
  damage), or another enemy's hit drops it unhurt (`TelekinesisLift.Release`, the enemy bullet hook, the hit
  bus). Fire hurts only at a full charge; a part charge only stuns. The MK boost: nalcon at 50 percent or more
  doubles damage and charge speed (`PsychicPowers.IsBoosted`, the HUD tick and "x2"). The inventory asks
  before it uses a drug. Tutorial: 18 steps (a slam step), targets 400 HP. Tests hold nalcon at 45 with the
  regen paused for the base numbers.
- 2026-10-22, late, the names and the props (`devlog-notes/2026-10-22_props.md`): on screen the bar is MK and
  the powers are mk_warspite, mk_erebus, mk_orzabal (display strings only; the code keeps Blast, Fire,
  Telekinesis, Nalcon; the drug NALCON keeps its name). Props: `LockOnTargetable.IsProp` / `IsHeavy`. The
  auto-lock never picks a prop; the target switch reaches props only while mk_orzabal is selected
  (`LockOnController.IncludeProps`, set by `PsychicPowers`); a thrown prop hurts the enemy it hits and the lock
  goes back to an enemy; a heavy target refuses the lift at no cost ("TOO HEAVY" on the HUD). Crates
  (`PropAssets.Crate`, unlit, `tools/prop_crate_texture.py`): two in the training room, one in the gym.
  Tutorial: 19 steps (a prop step). The tutorial drive walks to the door through the lane west of the bars.
- 2026-10-23, the short on one enemy (`devlog-notes/2026-10-23_short_one_enemy.md`): every shock of the short
  hits one victim, the nearest live enemy in the radius, until it dies (design §11.4, after Bruno's report that
  all enemies took equal damage). `LockOnTargetable.IsShockImmune` for the bosses (heavy and shock immune; the
  power armour is only heavy). A thrown or slammed prop breaks (single use, `PropPiece`).
- 2026-10-23, the FSM AI (`devlog-notes/2026-10-23_fsm_ai.md`): Invector's AI body (`vControlAI`, NavMeshAgent,
  root motion, the vendor shooter animator) on the T19 models, built by `InvectorEnemyFactory` (editor code in
  `Scripts/Integration/Invector/Editor/`), driven by our FSM asset `Assets/_Game/AI/FSM_GB_Soldier.asset` (Idle,
  Engage, Search; it opens in Invector's FSM window). The Engage state runs the custom action "Move Or Shoot"
  (`GbEngageAction`), which hands the fight to `SoldierBrain` (`Scripts/Enemy/`, behind `IEnemyBody`): walk to a
  firing spot, stop, aim with the `DummyShooter` telegraph gun (hold-fire gate, line of sight), fire, walk again,
  never both. `InvectorEnemyBody` bridges our Health (the real one), the lift (suspend), the stagger, the death
  (Invector's `removeComponentsAfterDie` must stay OFF: it destroys every MonoBehaviour), near awareness 6 m,
  the brace during the aim. `AiTest.unity` (`AiTestSetup.BuildAiTest`, the AI TEST button): three soldiers,
  the power armour heavy. Proof: `EnemyAiTests`, the "ai" bot (`play AiTest Main_Menu ai 300`).
  Midday (Bruno: guns, effects, sounds, "the enemies weren't this dumb"): `EnemyGun` (the vendor `AI_Handgun`
  stripped of scripts, at the right hand every frame, turned by its muzzle; flash, smoke, light, fire and aim
  sounds), `ShotEffects` (`Resources/Effects/shot_effects.asset`: clips, `impactConcrete`), a tracer trail and a
  wall impact on every enemy bullet. Awareness: `EnemyAlert` and `SoldierBrain.Alert` (sight, hurt, a power hit
  within 12 m, a shot or an alert within 25 m); alerted soldiers keep a fixed Invector target (Warspite's rule)
  and pick firing spots with a clear line. FSM: Idle <-> Engage on `GbAlertedDecision`.
  Bruno's test: 7 of 7 checks passed.
- 2026-10-24, the weapons (`devlog-notes/2026-10-24_weapons.md`): `DummyShooter` attack kinds (`Weapon`, `Attack`):
  pistol shot, rifle burst (3 rounds), frag grenade (`EnemyGrenade`, a red floor ring), gas grenade (a green ring,
  `GasCloud` poison, the masked enemies immune), rocket (`EnemyRocket`), melee within 1.8 m. Every kind takes a
  slot and the telegraph. The time from the laser to the attack by difficulty (presets' `attackSeconds` 1.5 / 1.0
  / 0.8, `restSeconds` 2). `EnemyShield` (`IFrontGuard`): the front stops mk_warspite, mk_erebus and returned
  bullets ("BLOCKED"), the lift tears it away. mk_orzabal's catch takes a rocket (25 MK, it steers back), a
  grenade (15 MK), a bullet, in that order. HUD attack icons next to the circle and on the edge arrows. Alerted
  soldiers run or sprint, never walk. The lock marker floats over the target's meshes (the 2.6 m armour hid it).
  AI TEST: `Soldier_A` rifle, `Guard_B` shield + pistol, `Armour_C` frag + rockets, `Gasser_D` gas.
  `Assets/_Game/Effects/GasCloud_Smoke.prefab` is vendor data: git-ignored, the factory makes it.
- 2026-10-24, night (`devlog-notes/2026-10-24_night.md`): `EnemyMorale` (§11.4 shock with `Bark` lines, §11.5
  fear by rank: guards retreat and cower at 3, soldiers and heavies never), `CorpseCare` (Bruno: CPR and the drag
  of a body; a colleague tends a body when he has not seen her for 3 s; placeholder poses, RFab gap 13),
  `GoreBootstrap` (the GoreManager and the That Individual driver in every gameplay room, their debug keys
  removed), `GruesomeDeathFx` (a gruesome kill bursts the head, `HeadStump`; only figures with an animator bleed),
  the Gore option (Off / Low / Full). Tutorial: 21 steps (grenade: leave the red ring; shield: flank `Target_2`).
- 2026-10-24, his review (`devlog-notes/2026-10-24_ragdoll.md`): `EnemyRagdoll` on every soldier but the heavies
  (11 bones from `HumanoidRagdoll`, editor code; Unity's ragdoll wizard does not run in batch), on the BodyPart
  layer, kinematic and colliders off while animated. The lift holds the floater limp by the hips; a throw (it steers
  to its target) and a slam drop it limp, and the struck enemy falls too (2.5 s); a full mk_warspite knocks a
  soldier down 2.5 s; he stands up with the vendor `StandUp@FromBack/Belly` clips; a dead body freezes when it
  settles. `IRagdollBody` / `RagdollBodies.IsDown` suspend the brain, the gun and the shield. Gore: the head burst
  only for a kill by the short; a full mk_warspite kill (and the telekinesis and explosions, PROPOSED) cuts a limb
  (`BoneStump`, the vendor `goreLimb-prefab`); `HitInfo.Charge`; `BodyBloodPool` grows a dark pool under a dead
  body (`GoreLimbSetup.Assign` fills the profile). `AiTest.unity` and its NavMesh are git-ignored: build them with
  `AiTestSetup.BuildAiTest`. Studies (not built): `2026-10-24_study_breakable_cover.md`, `2026-10-24_study_gore.md`.
- 2026-10-24, evening, his answers to both studies:
  - Gore (`devlog-notes/2026-10-24_gore_answers.md`): the short and mk_orzabal kills burst the head. A full
    mk_warspite kill and an explosion (a returned grenade or rocket, explosion damage now) cut a forearm or a whole
    arm at random. The piece flies off (`SeveredLimb`: the skinned mesh baked, the limb's triangles; the character
    meshes are readable now). Gore Low: no cut. The body pools have no limit.
  - Breakable cover (`devlog-notes/2026-10-24_breakable_cover.md`), namespace `GlorifiedBody.Destruction`: barricades
    (1.2 m: they stop her powers, the soldiers shoot over them and take cover behind them), tables with items
    (`Greeble`), plaster patches, Realtime lamps with a fake bounce. All of it is collateral damage. The pieces are
    cut in the editor (`BoxFracture`, `BreakableAssets`) and lie on the new Debris layer (slot 19). A broken room
    stays broken (`RoomDamageLedger`: kept when she leaves, dropped on a restart). The surge of the short pops the
    lamps near her. A thrown body arcs down to the chest of the target. The COVER TEST room (`CoverTestSetup`, local
    only like the AI test room) and its "cover" bot. Tutorial: 22 steps (cover: break the barricade in front of
    `Target_3`). His answers: a dark room is only a look (no mechanic), the thrown arc stays, the sprays are the
    vendor's textured ones (`GoreSprayLook`, smoothness capped at 0.55). OPEN: the sound source (RFab gap 14).
- 2026-10-24, late, his first manual test of the day (`devlog-notes/2026-10-24_test_feedback.md`): long guns in both
  hands, one flash per shot, melee warning half a shot's, floor blood that stays
  (`FloorStains`), F12 makes the care count her as unseen, tall screens for her cover, weaker tables beside the
  barricades, a thrown body breaks any cover, the tutorial is a safe room (no damage, MK full) with one dummy per
  weapon step, Q opens the drug choice (E asks, E takes), the short step cannot soft-lock.
- 2026-10-24, night, his re-test (`devlog-notes/2026-10-24_retest.md`): a long gun sits on the right shoulder
  (`EnemyGun.Shoulder`: the butt in the shoulder pocket, the barrel on the aim or at a low ready, both arms by
  two-bone IK with the elbows down). The retreat releases the aim's brace (a braced guard ran in place). The
  tutorial's log step counts a read on the inventory screen, and the capsule step gives a capsule when hers is
  gone. FOR LATER (Bruno): the gun floats during the CPR (sling it on the back).
- 2026-10-25, the civilians and the death screen (`devlog-notes/2026-10-25_civilians_death_screen.md`):
  `CivilianBrain` (unarmed `labworker` and `nurse`, no gun): it runs from her with a scream (the scream alerts the
  armed ones), cowers, begs when she comes near or when every route out passes her (`EnemyNav.TryEscape`).
  `EnemyMorale` talks to `IFearful` (the soldier and the civilian brains). The auto-lock skips a civilian, the switch
  reaches one (`LockOnTargetable.IsCivilian`, PROPOSED). CIVILIAN TEST room (`CivilianTestSetup`, local only) and the
  "civilians" bot. Killer ids are `<class>_<weapon>` (`DummyShooter.KillerIdFor`); the death screen looks up the
  whole id, then the class, then the fallback; `DeathScreenSetup` fills it from the writer's `death_screens.csv` plus
  placeholders; a grey card shows the picture note and the killer id, the voice line is a caption. Camera zones are
  on "Ignore Raycast": on Default they blocked the Invector sight line (no enemy saw her inside a zone).
  His answers: keep the lock skip, the 25 m scream, the id form; the writer's lines may go public.
- 2026-10-25, afternoon (`devlog-notes/2026-10-25_civilians2_sounds_short.md`): civilians are Wary first (they walk
  backward, facing her, to 6 m), and run and cower only after a kill they see or a hurt (`CivilianBrain.Panic`).
  `Tremble` (noise turns over the clip) when wary, cowering, begging. `CorpseCare` takes any `ICarer`: the nurse
  tends a body in her sight, a lab worker only unseen. The care barks are the writer's. One sound per event:
  `ShotEffects.SpawnSilent` turns off the vendor prefabs' own sources (the impact clip opens with a gunshot), one
  family of shots per gun. The short starts when the bar fills during a held charge. STUDIES (not built):
  `2026-10-25_study_wall_lean_shock_pain.md`. FOR LATER: replace the placeholder fire and shock effects.
- 2026-10-25, evening (`devlog-notes/2026-10-25_poses_short_pain.md`): only a kill makes a civilian run (a hurt alerts).
  No collars on lab workers. RFab fear presets (`afraid`, `scared_01`, `scared_02`) on the lab worker:
  `Models/labworker_fear.fbx`, played over the controller by `PoseOverride` from `Resources/Characters/pose_clips`
  (`CreateCharacterAssets.BuildPoseClips`). Each civilian has a pose variant: crouch, wall lean (`WallLean`: level rays
  find the wall, the skeleton moves back to it), self-hug, shaking stance. The short's start freezes the game 0.6 s
  while Lucy plays a pain clip; each shock arcs to its victim (`ShockArc`), zaps (`Resources/Audio/short_zap.wav`,
  placeholder), stuns it (`IStaggerable`, civilians too) and jolts it (`Tremble.Jolt`).
- 2026-10-25, late (`devlog-notes/2026-10-25_slide_and_migraine.md`): a civilian on its wall slides down to the floor
  within 5 m (the RFab `hurt` sit, a 0.8 s blend) and begs from there within 3 m. The short's start: the world freezes
  2.5 s (`ShortController.StartFreeze`), Lucy holds her head (RFab `frustrated_02` on Lucy, 0.5 s to 3.0 s, from
  `Models/lucy_pain.fbx`) and screams (`Resources/Audio/lucy_scream.wav`, placeholder), and the shocks start after the
  freeze. Bots wait for the world before a key press (`BotClock.WaitWorld`).
- 2026-10-25, night (`devlog-notes/2026-10-25_night_drag_plea_subtitles_saves.md`): the drag makes the dead body limp
  (`EnemyRagdoll.BeginDrag`, a hand at the shoulders, the legs trail) and it freezes again at the CPR. Half the
  civilians beg with both hands up (`PleaHands`, humanoid muscles, numbers from `PoseProbe` sheets; it keeps the hips
  in place: `SetHumanPose` moves the body). `WallLean` acts only over a playing Animator (on a limp body it sank the
  hips through the floor). NavMesh step height 0.4 m (`NavAgentSettings.Ensure` before every room bake; 0.75 m made
  desks into steps). SUBTITLES (`Scripts/Subtitles/`): every spoken line at the bottom, yellow with a black outline,
  "SPEAKER: words" (`Speaker` from the cast names), barks and the death line included, a Timeline track for
  cutscenes, Options > Display on/off and size. SAVES (`Scripts/Saving/`): save machines (`SavePoint`, 3 manual
  slots, `SaveMenuUI`), checkpoints (`CheckpointPoint`, 1 auto slot; a manual save and a load count too, PROPOSED),
  RETRY loads this game's checkpoint, CONTINUE / LOAD GAME on the main menu, JSON files with a version, batch runs
  write to `saves_batch`. Rooms place them with `SaveAssets`; the training room has one of each.
- 2026-10-25, late night (`devlog-notes/2026-10-25_surface_sounds_gore_saves.md`): SURFACE SOUNDS (Bruno: the bullet
  hit "sounds like metal-on-metal"; it was Invector's knife clip on every surface). `Surfaces.Of(collider)`: an intact
  breakable's kind, else the material name (concrete words first), default Concrete; `ShotEffects.surfaces` holds
  Invector's five impact prefabs and the sounds (concrete made by `tools/impact_sfx.py`, the rest Kenney CC0 in
  `Assets/_Game/Audio/Impacts/`). One sound per hit: an intact breakable's chip plays its surface. His answers: a save
  and a load count as the checkpoint (kept), no tutorial save step. BODIES AND GORE IN THE SAVES (`RoomGore`): the
  dead keep their pose, stumps, dropped shield, cut arms, floor stains and pools; a load kills them again quietly
  (no witness, no care, no new pool), the Gore option of the moment applies. Training dummies vanish at death.
- 2026-10-26 (`devlog-notes/2026-10-26_exp_and_sweeps.md`): EXP LEVELS (design §11.2): `ExperienceRules` (PROPOSED:
  civilians pay most), `PsychicStats` credits her kills from the hit bus (the hit in the frame of the death,
  `Health.DeathFrame`; each body once), a level adds 10 HP and 10 % power damage (`PsychicPowers.DamageScale`), "LV n"
  and "LEVEL n" on the HUD, the exp in the save. Three sweeps (`devlog-notes/2026-10-26_sweeps/`): no music and no voice
  system yet, the demo lacks room travel, scripted events, voice, cutscenes and a room kit, 39 seams between systems.
  Seam fixes with tests (`SystemSeamTests`): a pause or the inventory during the short's freeze stopped the game for
  good (the freeze now waits), a drug in the death beat revived her, a save of a missing room hung the load. The
  exterior light: the same method with a Mixed directional sun (study only). His answers to the 2026-10-25 points:
  keep, keep, no, no.
- 2026-10-26, night, THE SOUND SYSTEM (`devlog-notes/2026-10-26_sound_system.md`, `Scripts/Audio/`, no scene change:
  `AudioHost` "[GameAudio]" starts with the game): channels SFX / Music / Voice / UI with their sliders (Voice is
  new), one 3D curve, the pause and the inventory and the death screen pause the world sounds, the listener on Lucy
  (`ListenerRig`), `MusicDirector` (Ambient / Tension / Combat / Menu, crossfades, `Resources/Audio/Music/<room key>/`
  else `_placeholder/`, `RoomMusic` for a sector key, a room tone), `Voice.Say` / `Voice.PA` (`Resources/Voice/<id>`
  or the subtitle alone, `voice_missing` in the log; barks go through it), `Sfx` events (one folder each in
  `Resources/Audio/Sfx/`; steps, dodge, powers, hits, falls, UI, doors, pickups, scan, saves). Placeholders:
  `tools/audio_placeholders.py` (numpy music and hums, Kenney CC0 packs). Tests: `SoundSystemTests` (7), the AI room's
  Tension test. Bruno's answers: exp numbers yes, a civilian kill does not fill SHORT, build the sound system, the
  exterior test and the demo ranks 1 to 5 next ("all isolated systems ... tested and fine-tuned").
- 2026-10-26, night, THE EXTERIOR LOOK (`devlog-notes/2026-10-26_exterior_look.md`): `LookTestExterior.unity`
  (`ExteriorLookSetup.BuildExterior`, `BakeExterior`, F11): the yard, one Mixed directional sun (live, hard), the sky
  and the bounce baked at 4 texels a metre (`GB_ExteriorBake.lighting`), fog, seven fixed cameras (an open area needs
  one per 10 m cell), `FixedCamera.shadowDistance` (`Rendering/ShadowDistance` restores the asset's 40 m on a new
  room). A room face shows its front to -z at no rotation.
- 2026-10-26, night, ROOM TRAVEL (`devlog-notes/2026-10-26_room_travel.md`): `RoomExit` (a trigger past a doorway:
  the next scene and the entry id, an optional story flag), `RoomEntry` (an ISpot), `WorldState` (her state crosses,
  each room she leaves keeps its dead with their bodies, taken items, open doors; a save holds every room,
  `SaveData.rooms`; the menu clears it), `ScreenFade`. `SaveSystem.CapturePlayer/CaptureRoom/ApplyPlayer/ApplyRoom`.
  Test rooms in git: `TravelTest_A`, `TravelTest_B` (`TravelTestSetup`), `TravelTests` (4). A builder must load the
  character catalog after it opens a new scene (the new scene unloads the prefab links).
- 2026-10-26, night, SCRIPTED EVENTS AND CUTSCENES (`devlog-notes/2026-10-26_scripted_events_cutscenes.md`,
  `Scripts/Story/`): `ScriptedSequence` (steps: wait, say, PA, flags, show/hide, alert, wait dead, SHORT, music, cutscene,
  hold her; once, by its done flag), `ScriptTrigger`, `FlagGate`, `StoryFlags.OnChanged`, `CutsceneAsset` (stills with
  a pan, video, one line a shot) and `CutscenePlayer` (`GameState.Cutscene`: time stops, only Interact passes = skip).
  Test room in git: `ScriptTest` (the ultimatum of §9.3, a gate, the test cutscene), `ScriptTests` (5).
- 2026-10-26, night, THE ROOM KIT (`devlog-notes/2026-10-26_room_kit.md`): `InvectorEnemyFactory.BuildEnemyPrefabs`
  (eight kinds in `Resources/Enemies/`, git-ignored, vendor data), `EnemySpawn` markers (the figure replaces the marker
  at load, same name and path: a room with enemies holds no vendor data), `RoomKit` (boxes, NavMesh, spawns, exits,
  entries, sequences, triggers), `CameraCoverage` reads box floors. `KitTest` in git: 3 armed, 2 civilians, cover,
  items, save, checkpoint, a door to TRAVEL B; `KitTests` (5). AI/COVER/CIVILIAN TEST use markers now (0 vendor refs)
  and are in git since 2026-10-26 (Bruno). AFTER A VENDOR IMPORT: run `BuildEnemyPrefabs` once.
- 2026-10-26, night, five more seams (`devlog-notes/2026-10-26_seams_part2.md`): the second wind on game time,
  subtitles hidden under the pause and the inventory, the scream caption only for the freeze, per-room statics reset,
  the URP asset's MSAA restored at the end of play. The main menu: the test rooms in their own right column (KIT,
  SCRIPT, TRAVEL TEST added).
- 2026-10-26, day, his answers (`devlog-notes/2026-10-26_answers_difficulty.md`): the AI/COVER/CIVILIAN rooms in git; a
  short drops the floater at once; a hurt soldier comes back full and calm after a load or a return (only the dead are
  saved); a log page or a scan stops the world (`GameState.Reading`: only Interact, Back, Scan pass, the clip plays on
  real time). THE DIFFICULTY: presets 100 / 150 / 200 % (no easy/normal/hard) or a custom set of modules in two
  sections, HARDER and EASIER (`DifficultyModuleDefinition.section`, `exclusiveGroup`, `presets`; 16 assets from
  `CreateDifficultyModules`). The total is 100 plus the modules; 150 % (the old normal) is the default. One screen
  (`DifficultyMenuUI`) for the main menu and the pause. Enemy damage on her goes through `DifficultyManager.EnemyDamage`;
  `PsychicStats` reads the HP, MK and SHORT scales and ONE-HIT WONDER. Batch runs ignore the saved choice (150 %).
  On screen the drug NALCON is the MK CAPSULE (code ids stay `Nalcon`/`nalcon`).
- 2026-10-27, REACTIONS AND PHYSICAL DEATHS (`devlog-notes/2026-10-27_reactions_and_physical_deaths.md`). Delirium
  (active ragdoll) is a BLOCKER: its tuning is GTA IV data, locked to a GTA IV file (`/home/pc/delirium-spike/REPORT.md`).
  Every death falls as a ragdoll from the living pose (`EnemyRagdoll`: the push of the killing hit, muscles that fade,
  shock convulsions, fire writhing; the armour has a death-only ragdoll; Lucy: `PlayerDeathFall`, the death screen waits
  1.6 s). `HumanoidRagdoll` runs in the game now; its joint sign was wrong since 10-24 (knees bent backward): fixed,
  test `TheKnees_BendOnlyLikeKnees_InEveryDeath`. Bruno's rule: "use invector clips for everyone, for all animations
  that are applicable; we only generate the ones that invector does not have". `HitReactions`: the vendor small and
  big hits from the attacker's side (`IEnemyBody.Flinch(from, big)`), a step, a limp (`IEnemyBody.SetAnimatorSpeed`:
  vAIMotor writes `animator.speed` every frame), a shock spasm and a fire panic in code (Invector has no clip), a jolt
  under a fear pose. Lucy flinches on an upper-body "Hit" layer. The RFab hit clips are out of the game. Bot
  `play AiTest Main_Menu reactions 400` (record mode for clips).
- 2026-10-29, THE ARMED LAB WORKERS (`devlog-notes/2026-10-29_armed_civilians.md`, the sweep's rank 6; Bruno: the story
  docs are out of date, so names and numbers are PROPOSED): kinds `labworker_knife` (`DummyShooter.Weapon.Knife`, melee
  only, `SoldierBrain.Rusher` runs at her, the vendor short sword at 0.32 m as the knife) and `labworker_pistol` (both hands,
  `EnemyGun.SetHold` shake, `DummyShooter.AimSpread` 0.35 m), rank `ArmedCivilian` (fear limit 3, `Tremble` nerves).
  `EnemyGun` runs at order 30 (after `Tremble`). A carried item: `EnemySpawn.drop` (a hidden pickup of the room) gives
  the figure an `ItemCarrier`: a copy hangs on the belt while it lives, and at the death it lies beside the body, clear of the limbs. The saves count hidden pickups
  (`ItemPickup.Taken`). LAB TEST room (`LabTestSetup`, in git), `ArmedCivilianTests` (8), bot `play LabTest Main_Menu lab 300`.
- 2026-10-30, DRUGS, FEEDING, THE WARD (`devlog-notes/2026-10-30_drugs_feeding_ward.md`, Bruno: "the only form to regain hp
  is by feeding on fallen enemies"): each drug does one thing (`PsychicPowers.UseDrug`: MK CAPSULE `Nalcon` fills MK,
  SHORT CAPSULE `Red` takes half the SHORT bar and ends a short, SECOND WIND PILL `DFelon` rearms the second wind; no drug
  gives HP; a drug with nothing to do stays). NO HP REGEN in any outfit, a level gives no HP, MENDING doubles the feed.
  `FeedableBody` (every figure) + `Feeding` (Lucy, vendor `Crouch_Idle`): Interact on a body, HP by rank (civilian 40,
  armed civilian 30, heavy 30, soldier/guard 20), once per body, a hit stops it, `BodyState.feedTaken` in the saves. Rank
  10: `PatientBrain` (kind `patient`: stays in bed, one line), a scan on a person (`EnemySpawn.scanImage`, at the chest),
  `FateFlag` (`<fate>_killed/_spared/_scanned`, `RoomExit.OnLeaving`). WARD TEST room (`WardTestSetup`), `WardTests` (9),
  bot `play WardTest Main_Menu ward 400`. Later that night (his answers): the feed sprays blood (`Feeding.Bleed`, the gore
  driver's `PlayForCheck`), witnesses react (`EnemyMorale.SeeFeed`, placeholder lines), a tutorial "feed" step (23 steps,
  record the tutorial with a 900 s limit). The armour knee test failed in about half the runs until the locked hinges of 2026-10-31; it passed in every run since (checked 2026-11-03).
  His answers after his manual test: rank 11 (fire, firemen) is NOT in the demo, rank 14 on hold, the short starts at
  the attack press and lasts 16 s (as built), the tutorial goes into the story path, the writer makes the death
  screens. A restart of a room puts back the story flags she came in with (`SaveSystem`, the ward's mark stayed up).
- 2026-10-31, THE MAP (`devlog-notes/2026-10-31_map.md`, Bruno: "the map will start hidden, and being revealed
  room-by-room unless the player picks up a floor plan item; key places ... are to marked"): M opens it
  (`GameAction.Map`, `GameState.Map` stops the room), A and D change the floor. `Scripts/Map/`: `MapAtlas`
  (`Resources/Map/map_atlas.asset`), `MapKnowledge` (a room shows when she is or was in it, `WorldState`, or when she
  carries a floor plan, `ItemKind.Map` + `ItemDefinition.mapFloor`; no save data of its own), `MapScreen` ("[Map]",
  one object for the game). Key places: locked doors red/green, items, logs, saves. `MapAtlasSetup.BuildAtlas` reads
  each room scene (objects named "...Floor", exits, doors, pickups, save machines) from its layout table: RUN IT after
  a room changes, and a demo room needs a line there. Opening a scene unloads the atlas: read the rooms first.
  Test floors: TRAINING, TEST FLOOR 1 (TRAVEL A with a test log, TRAVEL B with the floor plan, KIT), TEST FLOOR 2
  (WARD, LAB). Tutorial: 24 steps (map). `MapTests` (7), bot `play TravelTest_A Main_Menu map 300`.
- 2026-10-31, THE AUDIO LOGS (`devlog-notes/2026-10-31_audio_logs.md`, Bruno: "collected and listened to while walking
  around; it automatically pauses when combat begins; music goes down to almost nothing"; it plays again "once the
  player un-pauses it"; replay from the inventory): `ItemKind.AudioLog` (`audioClip`, `tapeLines` with times and
  speakers), `Audio/TapePlayer.cs` on "[GameAudio]" (plays on through a door, its own clock on game time, the label at
  the top right, the lines as subtitles), the music at `TapePlayer.MusicLevel` 8 % (`MusicDirector.DuckFactor`),
  MusicState.Combat pauses it and only the inventory's Interact plays it again. `ItemPickup.Spawn` makes a pickup in
  play. Placeholder clip: `tools/tape_placeholder.py`; `ItemAssets.TestTape`; TRAVEL A has `Tape_Travel`. Tutorial: 25
  steps (tape). `AudioLogTests` (4), bot `play TravelTest_A Main_Menu tape 300`.
  FOR LATER (Bruno): replace the temp audio, music, SFX and graphics with the real ones; refine the character models
  and the texture placement.
- 2026-10-31, day, his answers: save machines stay on the map, the tape music stays at 8 %, a tape key yes; "all of it,
  then check the animation errors" (PC free all day). Built and committed, not pushed:
  - The tape key T (`GameAction.Tape`), not in a fight. IN-WORLD SCREENS (`devlog-notes/2026-10-31_screens_tape_key.md`):
    `Interaction/InWorldScreen.cs` (one video for many faces, 3D sound on Voice, stops with the world, subtitles within
    12 m, ducks the music, pauses a tape; no clip = a greybox card), `InteractKind.Act` (no question),
    `StepKind.Screen`. SCREEN TEST room (`ScreenTestSetup`), placeholder clip `tools/screen_placeholder.sh` (ffmpeg +
    flite). The gym CRT faces faced into their boxes since 10-22: fixed in `BuildTherapyGym`.
  - THE OUTFIT CHANGE (`devlog-notes/2026-10-31_outfit_change.md`): `OutfitLocker`, `OutfitChange` (keeps the damage, the
    grabbables over the limit fall at her feet), `LucyModel.Wear` (`OutfitProfile.modelClass`, also on a load or a door),
    the HUD outfit name, `StepKind.Outfit` (the Crown grab). OUTFIT TEST room. `RoomMusic` has its own file (it loaded
    as a missing script); `RoomKit.Music`. Map: TEST FLOOR 3.
  - THE FLOOR SHIELD (`devlog-notes/2026-10-31_floor_shield.md`): mk_orzabal + the defend key held = a full circle tears
    a slab out of the floor (`Combat/FloorShield.cs`, 80 HP, 30 MK), a held prop (throw, slam), bullets stop on it, a
    scar stays. Tutorial: 26 steps (floor_shield). Bot "shield" (AI TEST).
  - SEAM SWEEP 3 and THE ANIMATION CHECK (`devlog-notes/2026-10-31_seams_and_animation.md`): nine seams fixed with tests
    that failed first (`RoomSeamTests`: RETRY at the door, a cutscene or a death in a door fade, the short at a door, a
    tape after a load, the death fall); knees and elbows are locked hinges (`HumanoidRagdoll.Hinge`; enemy prefabs
    built again); the gun hangs on the back in the care (`EnemyGun.Sling`); the pistol grip sits in the fist. The
    harness flags a missing exec method. Bots "cpr", "holds".
  OPEN for Bruno: in those notes.
- 2026-10-31, afternoon, his answers (`devlog-notes/2026-10-31_answers_cpr_rifle.md`): a short goes on in the next room
  (`ShortController.GoOn`, `PlayerState.shortLeft`); a cutscene in a doorway stays off; the locker warns and keeps the
  uniform when she carries too much, the key X (`GameAction.Drop`) drops a thing from the inventory; the room saves the
  floor items (`FloorItem`) and the shield scars (`FloorScar`). THE CPR AND DRAG: RFab has no such motion (gap 13), so
  the vendor `Pick_Down` held at 0.42 s (a kneel) plus the arms as humanoid muscles (`CorpseCare.CprArms`, from a
  `PoseProbe` sheet; `ClipProbe` measures a clip), the drag hands on the shoulders by the two-bone reach. THE RIFLE ARMS:
  the wrists 6 cm behind and 4 cm under the grips, the right elbow down (bot "holds" measures it).
- 2026-10-31, evening, four pieces the demo beats need (`devlog-notes/2026-10-31_demo_pieces.md`): the FEED LOCK
  (`Feeding.Locked`: `feed_locked` up and `feed_unlocked` not; a log raises a flag on reading, `ItemDefinition.readFlag`),
  HIDERS (`EnemySpawn.hides`, `CivilianBrain.SetHider`: silent, whispers at 4.5 m, begs at 2 m, never runs), THE
  BULLETIN (`Story/Bulletin.cs`, `StepKind.Bulletin`, by `PsychicStats.People`, every person she killed, saved), WALL
  SIGNS (`RoomKit.Sign`). The brain fight is for later, built separately (Bruno). The push needs Bruno's hand (the
  session may not run `git push`).
- 2026-10-31, night, THE PLAYER BUILD AND THE DEMO GREYBOX (`devlog-notes/2026-10-31_player_build_demo_greybox.md`):
  `tools/unity.sh build release|dev [linux|windows]` (`Editor/PlayerBuild.cs`, 2 h limit, output in `builds/`, out of
  git and MEGA); a release has the menu, training, tutorial and the Demo_* rooms; `GameBuild.Dev` (editor, development
  build or `-gbDev`) gates the debug keys and the TEST ROOMS column. The triage marks a run that did not end DIRTY.
  THE DEMO: 22 rooms in plan metres (`Scenes/Demo/Demo_<id>.unity` until 2026-11-02, now one world scene, `Editor/Demo/`: `DemoRoom` the kit, `DemoWard`
  W1 to W12, `DemoPublic` G1 to G9 and U1, `DemoContent` the logs and the writers' cutscene lines as subtitles), the
  map floors "THE WARD" and "THE PUBLIC FLOOR". START loads the demo (W1); TRAINING ROOM is dev only since 2026-11-02 (the
  top of the TEST ROOMS column, not in a release). NO BLIND SPOTS (Bruno): each camera cell searches its pose by the coverage rule
  (`CameraCoverage.Sees`) and splits while it misses any point; `DemoTests` fails on one point out of frame (G5 has
  16 cameras, U1 13). A room change: run its BuildAll, then `MapAtlasSetup.BuildAtlas`. Proof: `DemoTests` (4), bot
  `play Demo Main_Menu demo 900` (one shot a camera). `FlagSwitch` (a switch that raises a flag),
  `ScriptedSequence.runOnStart`, `StepKind.EndDemo`.
  TBD (Bruno): a second way past the W11 stair card, a bit out of the way, that lets her go on without the ward
  sister's death. He reports on the cameras after his playthrough.
- 2026-10-31, night, THE WEB AND WINDOWS BUILDS (`devlog-notes/2026-10-31_web_windows_builds.md`, Bruno: itch.io first):
  `tools/unity.sh build release web|windows|linux`. Both bots pass in all three players (web: `node tools/web_bot.mjs
  <build> demo|tutorial <dir>`, headless Chrome; Windows: Wine; the bots quit a player at the end). Web: clips play by
  URL (`Core/VideoClips.Assign`, copied to StreamingAssets for the build only), the template keeps the saves
  (`autoSyncPersistentDataPath`), Standalone's defines (`PlayerBuild.SyncWebDefines`), no pointer lock, no QUIT,
  `WebTexturePostprocessor` (DXT for the web only), every timer from a clip length through `GameAudio.Length`. A
  release hides the debug line and the debug keys of How to Play. 90 MB on itch.io. A BUILD RUNS IN ITS OWN systemd
  SCOPE (9 GB): the web IL2CPP step once took 4.7 GB and the OOM stopped the whole Devin app. Every build switches the
  editor back to Linux. OPEN for Bruno: the manual web check (§5 of the note), code signing for Windows.
- 2026-11-01, evening, THE REMAKE LOOK TEST, T26 (`devlog-notes/2026-11-01_remake_look.md`, restarted: the first pass had
  the white room and the navy guard). The guard and Lucy's disguise wear the T24 light kit in the game
  (`guard_basecolor.png`, `lucy_guard_basecolor.png`). `RemakeLook.unity` (`RemakeLookSetup.Build`, then `.Bake`): W1 in
  the act 1 black look, profile A (the current look) and profile B (ten switches, `RemakeDirector`, F3) in one scene,
  the full-mesh 3D Studio guard in B (`RemakeBodySwap`), bot `play RemakeLook Main_Menu remake 1500`. Static batching
  is off in that scene (a batch broke the bake swap). OPEN for Bruno: the pick (the note's last section).
- 2026-11-02, his answers (`devlog-notes/2026-11-02_answers_knees_card_talk.md`): the CPR kneels on BOTH knees
  (`CorpseCare.CprLegs`, leg muscles over the vendor kneel; the care test measures the knees); the floor shield works
  on every floor; the map stays plain boxes; a tape paused by a screen waits for the tape key (no autoplay); no code
  signing. THE CARD BY A WORD: the Interact key on a living, unarmed civilian who carries an item asks for it
  (`Interaction/CarrierTalk.cs`, added by `EnemySpawn`), the second way past the W11 stair card. FOR THE SECOND PASS
  (not built): backtracking and more rooms and puzzles, his list in `DEMO_PLAN.md` §12.
- 2026-11-02, THE CORNER MAP (`devlog-notes/2026-11-02_corner_map.md`, Bruno: "opening the map does not pause the game,
  and shows the player's location"; his pick: a corner map, she moves): M shows `MapScreen` in the top left corner and
  the game goes on (no `GameState.Map` any more); her dot moves every frame; the key places draw again on a change
  (`MapScreen.Draws`); it stays on through a door and hides under the pause, the inventory, a page, a cutscene and the
  death; the arrow keys change the floor (`GameAction.MapPreviousFloor`, `MapNextFloor`). Tests that need a stopped
  world use the inventory.
- 2026-11-02, THE TRAINING ROOM IS DEV ONLY (`devlog-notes/2026-11-02_training_room_dev_only.md`, Bruno: "remove the
  training room, or set it to dev only"): its button is the first of the TEST ROOMS column, and
  `PlayerBuild.ReleaseScenes` leaves the scene out. The tests and the bots still use the room.
- 2026-11-02, THE W1 SCIENTIST AND THE DOORWAYS (`devlog-notes/2026-11-02_scientist_and_doorways.md`): the scientist
  waits in the corridor behind the door and talks first (`ScriptStep.Approach`, `SoldierBrain.ScriptHold`: no sight
  alert, he walks to a point and turns to her; the script's Alert, a hit or a power ends it). A demo exit fills its
  doorway (`DemoRoom.Doorway`), not the end of the stub.
- 2026-11-02, ONE WORLD (`devlog-notes/2026-11-02_one_world.md`, Bruno: "i want all the map to be built and loaded up
  in one go, we just cull rendering"): the demo is ONE scene, `Scenes/Demo/Demo.unity` (`DemoWorld.BuildAll`, then
  `MapAtlasSetup.BuildAtlas`), loaded once by START; the room scenes `Demo_W1`.. are gone. A room is a root with a
  `Room` (`Scripts/Rooms/`); `RoomTracker` finds her room, raises `OnChanged`, culls the far rooms' drawing (colliders
  stay). Doorways open into the next room (no stubs, no exits); shared walls are built once (`WallLedger`). Floor 1 is
  at `DemoWorld.Floor1Offset` (12.5, -4, -31); the stair room S1 (a ramp) joins W12 to G1 (his pick: a real stair).
  One NavMesh: enemies chase her through doors (his pick); hearing reaches her room and next door (`Room.Hear`), a
  heard death, a whisper and a care search stay in one room (`Room.Same`); lock-on needs a line in the world. RETRY:
  the retry point moves when she walks into a room (`SaveSystem.OnRoomChanged`). Save version 2 (`visited`). The music,
  the map, `runOnStart` beats, fate flags and `FlagGate.waitUnseen` follow her room. FMV: the skip key opens a menu
  (PAUSED, RESUME, SKIP; `CutscenePlayer.MenuOpen`), `ScriptStep.Give(itemId)`, the W1 beats are FMV slots
  (`DemoScripts.Fmv`; a clip at `Assets/_Game/Cutscenes/<id>.webm` becomes the cutscene). The scientist waits in W2 and
  talks first (`ScriptStep.Approach`). Bot `play Demo Main_Menu demo 900`. FOR LATER: flanking (§13.1).
- 2026-11-03, FIRE DOORS AT CHOKEPOINTS (`devlog-notes/2026-11-03_doors.md`, Bruno: "only certain doors that can open
  and close in selected chokepoints on the map ... a lever that closes+ locks/jams the door shut (justified by them being
  firebreaks)"; a normal doorway has no door): `Interaction/FireDoor.cs` (open at the start; a lever on each side,
  `DoorLever`, jams it and opens it again; a yellow bar across each face while jammed), the leaf a 100 HP breakable
  (`Destruction/DoorLeaf.cs`: enemy kicks, explosions and her powers' splash; not the enemy bullets or the short). At a
  jammed door `SoldierBrain` (`Enemy/IDoorWaiter.cs`) stands and swings: soldiers kick (25), the power armour hits (50),
  guards and scientists bang; the enemies never pull a lever. Card doors stay `LockedDoor`. The demo has three: W2-W5,
  W5-W7, G2-G5 (his pick). `new Door(..., fire: true, pocket: ±1)` in a room spec builds one (`BreakableAssets.Door`).
  The saves keep jammed doors (`RoomState.jammed`). DOOR TEST room (`Demo/DoorTestSetup`, five rooms), `DoorTests` (11),
  bot `play DoorTest Main_Menu doors 300`. Fixed on the way: the card door leaf and the CRT bodies of the demo stood at
  twice their place (a local position under a placed parent: the W12 stair card stopped nothing); a held lock drops
  after 1 s out of her sight in the world (`LockOnController.LostSightSeconds`).
- 2026-11-03, NO DITHER (`devlog-notes/2026-11-03_no_dither.md`, Bruno: "since we're reformulating the art style, you
  may remove the dithering effect"): the Dither pass, its CharacterStencil pass, the shader and the material are gone
  (`LookTestSetup.RemoveDither`).
- 2026-11-03, THE GRAPHICS OPTIONS (`devlog-notes/2026-11-03_graphics_options.md`, Bruno: "the usual knobs and changes
  that most games allow"): `Rendering/GraphicsOptions.cs` (the store, the presets Low/Medium/High/Ultra/Custom, the
  apply). Display: display mode, resolution, VSync, frame rate limit, brightness (a volume). Graphics: render scale,
  anti-aliasing (Off, FXAA, SMAA, MSAA 2x/4x/8x), texture quality, filtering, shadows (Off to Ultra, hard only),
  ambient occlusion. High is the default. The LOOK option and "Rain Effects" are gone; the game draws with the stock
  renderer. `LookQualityApplier` keeps its name (every room holds it) and applies the options. Batch runs use their own
  keys (`batch_gfx_`). `GraphicsOptionsTests` (4).
- 2026-11-03, night, FLANKING (`devlog-notes/2026-11-03_flanking.md`, DEMO_PLAN 13.1, Bruno: "guards would try to face
  her head-on, soldiers and power armor flank her"): `Enemy/FlankBoard.cs` holds the sides of a fight (the axis from her
  to the first flanker; the flanks first, then her back, then the corners: two take opposite sides, the pinch).
  `SoldierBrain.Style`: soldiers and the power armour flank (they circle her at range, 60 degrees a move, and a spot in
  her view costs 8 m), guards and the pistol scientist keep to their line (head-on), the knife runs to her side.
  The mouse turns her (`SettingsManager.MouseTurn`, Mouse Sensitivity degrees a unit; Bruno: "have it actually do
  something"). Fixed on the
  way: a spot lies inside the weapon's distances (`DummyShooter.MinAttackDistance`), the brain asks the gun for melee
  reach (`DummyShooter.HerInReach`). `FlankingTests` (2), `ArmedCivilianTests.TheKnife_ComesInFromHerSide`. Numbers
  PROPOSED.
- 2026-11-03, night, the backlog sweep: the armour knee test was already fixed (2026-10-31); the patient test counts her
  own lines (`Bark.CountOf`); the gas cloud test camera leaves out the figures. Manual list for the morning:
  `devlog-notes/2026-11-03_manual_tests.md` (33 steps).
- 2026-11-04, THE OPENING (`devlog-notes/2026-11-04_opening.md`, Bruno: "it needs to start on the curscene right away";
  "the second cutsene triggers even before i leave the room"): `ScriptedSequence.startsBlack` + `ScreenFade.Cover` (black
  from the first frame, no game frame before the wake). 2026-11-05 (his pick): the W1 door is a fire door, shut at the start
  (`FireDoor.startsJammed`, `leverFlag`). At the door it opens, the scientist talks in the doorway, steps in, it shuts
  behind him (`ScriptStep.DoorOpen`, `DoorJam`, `AlertAlone`), the fight is in W1, her lever opens the way on. The three of
  W2 (one pistol, two knives) wait behind it (`EnemySpawn.heldUntilFlag`, `SoldierBrain.ScriptHoldUntil`).
- 2026-11-05, THE SECOND ROOM (same note, Bruno: "add a second room that the first scientist will be in ... a
  mini-tutorial/safe space"): W1 (x 0..8, z 19..26) is the quiet room, no enemy, no beat after the wake, 5.2 m to the plain
  doorway. W1B, TREATMENT ROOM (x 1..7, z 14..19, the old footprint): the scientist behind a privacy screen (no line from W1),
  a wall-to-wall trigger just past the doorway, the talk, then he attacks. `FireDoor_W1B_W2` stays shut through it, her lever
  opens it after the talk (`demo_w1b_scientist`), the three of W2 behind it. `ScriptStep.DoorOpen` and `DoorJam` are gone.
  His answer: no control hints in W1.
- 2026-11-05, THE FLOATER AND WALLS (`devlog-notes/2026-11-05_floater_walls_capsules.md`, Bruno: "the soldier that floats can
  phase through walls"): `TelekinesisLift.HangMove` sweeps the hang move, a wall stops it and it slides, the hold goes on;
  `Obstacle` also sweeps the middle line. Two MK capsules in W1B fall in the talk (`FlagGate`, `demo_w1b_capsules`). FOR LATER
  (Bruno, `DEMO_PLAN.md` §13.5): one pose for every power, one arm up with the palm out, and with mk_orzabal the arm follows
  the floater.
  His answer: a floater left behind does not drop.
- 2026-11-05, after his playthrough (`devlog-notes/2026-11-05_exits_feed_cutscene_end.md`): THE EXIT RULE (Bruno: "i also need to see the
  exits"): the camera of the floor in front of a doorway shows that doorway (`CameraCoverage.SeesExit`, `Room.exits`, `DemoRoom.BestPose`),
  0 of 48 out of view. THE FEED opens by cutscene 02b (`W2_Chart` when the three die, `W5_Chart` if she runs past them, `ScriptStep.StopIfFlag`);
  the chart is no floor item. The bulletin closes by itself after 12 s, with a hint. Kind `soldier_shield`. The cowering guard is the fear rule, as
  designed. FOR LATER (`devlog-notes/2026-11-05_study_squad_ai.md`, `DEMO_PLAN.md` §13.6, Bruno: "they need to be ... an organized team"): Invector
  has no team AI, so a `FireTeam` on `FlankBoard` with the v2 level design.
  Later that day: a figure that cowers says a line within 4 m (`SoldierBrain.CowerLine`, `barks.csv` `cower_*`) and drops its weapon and shield
  (`EnemyGun.Drop`, Bruno: "cowering figure drop its weapon").
- 2026-11-05, night, THE FLOORPLAN V2 (`devlog-notes/2026-11-05_floorplan_v2.md`, Bruno: "you can get started on the v2 map";
  the writer's `game/act1_map_v2.py`, `DEMO_PLAN.md` §3.4): twelve rooms in greybox (`Editor/Demo/DemoV2.cs`: W13 to W17,
  G9b to G15), the doors of the map (two loops: G10 and G13), G6 and G8 moved to make room. The fixtures of round 30
  (`Interaction/Fixture.cs`: microwave, coffee machine, toilet, faucet; placeholder sounds from `tools/fixture_placeholders.py`).
  The conference room beat (`Interaction/NameCard.cs`, cutscene 07b as black and text cards with sounds, `CutsceneAsset.Shot.sound`,
  the flag `demo_g12_card`, "Encore." in U1 under a flag gate). Two older faults fixed: the cull keeps the wall pieces drawn
  (a shared wall vanished with its builder), and every wall-mounted sign stands 0.17 m off the room line (it stood inside the
  0.3 m wall). A NavMesh rule for the dressing: the agent is 0.5 m, so an aisle needs 1.2 m and a gap between chairs 0.9 m or
  less (1.0 m makes a sliver island). `DemoV2.NavMeshReport` prints the mesh per room. `FloorplanV2Tests` (4).
  OPEN for Bruno: in the note.

- 2026-11-06, COVER THAT FINDS ITSELF (`devlog-notes/2026-11-06_cover_scan_prop_types.md`, Bruno: "adding them manuially one by one is a
  non-starter"; "add some prop types"): `Enemy/CoverMap.cs` scans the live NavMesh at the first need (rays at 0.7 m and 1.35 m: low cover, corners; 512
  spots in 48 ms). `SoldierBrain`: `Phase.Duck` between shots, `DummyShooter.FromCover`, `LockOnTargetable.InCover` (a thing on her line stops her power while
  he hides). `DemoRoom.Prop` makes fifteen types breakable by name (`BreakableAssets.PropBox`). The whole PlayMode suite takes 31 minutes: run it with
  `GB_BATCH_TIMEOUT=5400`. The writer's folder is now `/home/pc/MEGA/glorified`.

- 2026-11-06, night, THE FIRE TEAM (`devlog-notes/2026-11-06_fire_team.md`, DEMO_PLAN §13.6): `Enemy/FireTeam.cs`: the soldiers of a fight take turns in two elements,
  one moves, one holds and fires (`SoldierBrain.BoundNow`), a wanted range of 8 m and no spot under 5 m, the writer's calls (`barks.csv`, `team_*`), the last two fall back.
  Not built: suppression, search in pairs. Numbers PROPOSED.

- 2026-11-07, MK_ORZABAL (`devlog-notes/2026-11-07_orzabal_cost_throw_drop.md`): a left press lifts the lock at once, `PsychicPowers.LiftCost` on anything, with either button. A release on a held thing throws it, and the cost, the damage and the speed go with the charge (`TryLaunch(charge)`); a short press is the least charge; a full circle slams. A right press drops a box or a crate (`TelekinesisLift.IsBox`), never an enemy or the slab (a misclick). mk_edgar: a part circle stuns and costs by the charge; on a floater it does nothing and costs. The wheel switches the lock, and with mk_orzabal and a thing in the air it raises that thing. A dead body with no throes froze one frame after a drop (`EnemyRagdoll`, since 10-27): fixed. A bot result is in `playthrough.json`: the triage line does not read it. EDGAR TEST starts with its AI off: `EnemySpawn.passiveUntilFlag`, a switch wakes the figures. mk_edgar has a limit by rank (`Dominated.LimitFor`: a civilian and a puzzle figure have none), a warning, a snap on his knees, no second take (`MindSnapped`); a soldier or the armour needs 50 % HP or less; the one she holds is an ally (`LockOnTargetable.IsAlly`): the switch reaches him, the auto-lock skips him. The order to a switch has a HUD prompt and a violet lamp, and it needs a NavMesh route (`Dominated.SwitchInReach`). FOR LATER (Bruno): men in black, one enemy type for each of her powers, not in act 1; Lucy speaks after she takes a mind (a task for the writer, `DEMO_PLAN.md` before §15). Numbers PROPOSED.

- 2026-11-08, his four reports and the fixed floor shield (`devlog-notes/2026-11-08_four_reports_fixed_shield.md`): the card door leaf is not static (static batching drew it shut). Every demo room has a ceiling (`DemoRoom.Ceiling`: no collider, no shadow). `Rooms/RoomSight.cs` scans each fixed camera: a gap check (`DemoTests.NoCamera_SeesAnotherRoom_ExceptThroughADoorway`) and the rooms it sees (`FixedCamera.sees`, `DemoWorld.Sight` at the end of `BuildAll`, `DemoWorld.Resight` on the saved world); `RoomTracker` draws only those rooms and hers. AFTER A WALL OR CAMERA CHANGE IN THE DEMO: run `Resight` or `BuildAll`, or `TheCull_...` fails on stale lists. The frame was CPU, not drawing: idle carers searched the scene each frame (7 ms), now four times a second. A hit on her drops what she holds. The floor shield is a fixed wall (Bruno: "it should be fixed in place"): it bends up on its near edge, stays until it breaks, one for each press. `DemoTests.TheFrame_Profile` (explicit) measures a demo frame. Numbers PROPOSED.
- 2026-11-08, night, three systems in isolation (Bruno: "focus on what still needs to be built + tested in isolation"; no PuppetMaster for now):
  THE CODE ROTATION (`devlog-notes/2026-11-08_code_rotation_isolated.md`): `LockedDoor.rotatedFlag/enrolledFlag/reader`, `CodeTerminal`, `KeypadUI`
  (four digits, the world stops), CODE TEST. THE DARK ROOM (`2026-11-08_dark_room_isolated.md`): `Rendering/Darkness` (lit materials leave the sun's
  rendering layer; the unlit greybox takes a tint and a monitor glow; `Emissive` keeps its colour), `Rooms/DarkRoom`, `UpsBank`/`UpsUnit` (NET, REC,
  ACCESS), `FlagSwitch.requiredFlag/waitingText`, DARK TEST. THE BRAIN FIGHT, a first slice (`2026-11-08_brain_fight_isolated.md`): `Scripts/Boss/`
  (`BrainFight`, `Grabber`, `BrainNode`), `UI/BrainHud`, BRAIN TEST. None of the three is in the demo yet. OPEN for Bruno: the examine text for
  objects (P7 lets Lucy speak once in act 1), the fallback subtitle label "VOICE" (round 50 gave it to the core's voice). Numbers PROPOSED.
- 2026-11-08, day, Bruno's manual tests of the three systems (notes `2026-11-08_code_rotation_backtrack.md`,
  `_examine_and_ward_rotation.md`, and the later sections of `_dark_room_isolated.md`, `_brain_fight_isolated.md`):
  THE CODE ROTATION is a backtracker: the code is 8675309 (the keypad takes the code's length), `Story/CodeRotation`
  rotates the codes after the card opened two doors, and `LockedDoor.rotatesOnTry` on the way on. IN THE DEMO: the ward
  sister's card opens W3 and W10, the W12 stair door rotates at the first try, W13 has the terminal, W14 the code.
  THE COMMON INTERACTION: `Interaction/Examinable` on every `DemoRoom.Prop` (a placeholder line by type, the writer's
  `game/examine.csv` replaces them), containers (`DemoRoom.Container`), the lowest focus priority, no hint
  (`Interactable.ShowsHint`). The test tape lies in KIT TEST. DARK ROOM: the alarm lasts 5 s with a countdown on the
  unit displays, and the lights come back after the monitors (`DarkRoom.SetLit`, `litFlag`). THE BRAIN FIGHT: an aim
  that starts far and follows at 1.4 m/s, a lock, a 2 s charge, a stagger at 30 damage in the charge; one body with
  600 HP at the eye camera, a bar on its HUD, the default lock (`LockOnTargetable.IsPreferred`); the MK bars and the
  charge circle stay (the circle on her for a target off the screen); a grabber winds up and lunges at a fixed point;
  its own track (`MusicDirector.Score(clip, fight: true)`, placeholder `tools/boss_music_placeholder.py`). A throw rises
  to a high target (`TelekinesisLift.HighTarget`). `DemoWorld.BuildAll` takes the sight lists from the saved scene.
  Devlog brief for episodes 11 and 12: `~/MEGA/glorified/devlog/ep11/BRIEF.md`. OPEN: the coda poster test failed 1
  of 4 runs. Numbers PROPOSED.
- 2026-11-09, the four isolated items (`devlog-notes/2026-11-09_isolated_items.md`): the brain's death screen hint
  follows the new fight (the writer's CSV; `DeathScreenSetup.Build` also brought the writer's test-room screens in);
  `Dominated.SayCore` (the core's voice under VOICE at the take, the order, the snap); `Player/Drowsiness` (4 s in the
  soldiers' gas knocks her out, killer `soldier_gas`, it waits while she is invulnerable: a knock-out of a god-mode
  Lucy crashed AI TEST); `Player/PowerArm` (one pose for every power: the arm on the target's side, palm out, follows
  the floater; `PsychicPowers` adds it). Numbers PROPOSED.
- 2026-11-09, night, the five demo items (`devlog-notes/2026-11-09_night_demo_items.md`): B1 and B2 on the map floor THE
  BRAIN (`Editor/Demo/DemoBrain.cs`, the U1 Crown beat cuts to B1, B2 to X1); the dark room in G9 and G9b
  (`Editor/Demo/DemoDark.cs`, the order under the W9 counter and in G8); L19 (W9, its end unlocks the feed: an audio log
  raises `readFlag` at its end) and L20 (W11); the writer's backlog rows in the code. The full check found four faults:
  `RoomSight` ties at a corner (the room the ray is in wins), a bullet or a blast on an invulnerable Lucy raised a hit and
  dropped the floater (no hit now), `ItemCarrier.SettleMargin`, the cover bot's barricade. OPEN: the fireteam search test
  (the pair-walk ratio, 1 failure in 3 runs) and the R1 coda poster test are flaky.
- 2026-11-10, the rest of the demo list while Bruno was at an event (notes `2026-11-10_route_switch_planters.md`,
  `_the_night.md`, `_dining_hall.md`): THE ROUTE SWITCH (code silver jams the W5 to W9 fire door, `FireDoor.jamFlag`, one
  lever on the W9 side, `Door.LeverRoom`). THE PLANTERS of G2 move by mk_orzabal (`DemoRoom.Planter`), a planter in a
  doorway holds it against guards, a soldier kicks it away (`Interaction/DoorStop`); the save keeps moved props
  (`MovableProp`, `RoomState.props`). DE HOMEM-CRISTO. THE NIGHT: G10 at Christmas (the tree, `Rendering/Blink`, L25,
  L26), the scan C10 plays cutscene 07c (`Scannable.cutscene`), L24/L27/L28/L29, the radio of G10 and the TV of R1
  (`Interaction/Broadcast`: the R1 report ends by the bulletin's band, the poster beat waits for it), the W14 TV (N2),
  the card RAVEN first in cutscene 01. THE DINING HALL: G18 east of G2, G19 its kitchen, the second fireteam on a post
  until the duty key (`EnemySpawn.leashUntilFlag`, `SoldierBrain.LeashUntil`, a post fights only with its post in
  `FireTeam.Join`), its track (`Audio/RoomScore`), the release needs the key (`FlagSwitch.missingText`), L30 to L34. The
  service exit opens into G9b, not G9 (G9 has no free wall); Bruno: "it should open into g9b". THE YARD (Bruno: "add
  placeholder vans / background"): the W9 window is in its east wall now (`DemoNight.Yard`: a sill, a pane collider), and
  outside, 4 m down, the yard, a fence, two grey vans with the gear, lamps, a night backdrop, all with no collider.
  Numbers PROPOSED.
- 2026-11-10, afternoon, THE HALON ROOM (`devlog-notes/2026-11-10_halon_room.md`, Bruno: "create the halon room now"):
  G17b FACILITIES off G19 (L15, the LOCKOUT key switch), G17 SERVER ROOM (`Editor/Demo/DemoHalon.cs`), L16 in G12. The box
  wall is a heavy lock target; a full circle of mk_erebus lights it (`Interaction/HalonSystem`): LOCKOUT first = it burns
  with no horn; else the horn, the door seals (a fire door with no lever, `Door.LeverRoom = "none"`), 30 s, ABORT on the
  panel (`HalonAbort`) or the halon: she passes out, killer `halon`. His answers: keep the places and the numbers, the
  cage holds one of each.
- 2026-11-10, evening (`devlog-notes/2026-11-10_flaky_tests_and_lines.md`, `_manual_tests.md`): the fireteam search test
  was flaky because of an AI fault: the second man's spot beside the first swung with his walk and snapped next to the
  first, and the walker shoved his partner for seconds. `FireTeam.Beside` picks it once per leg, 1.1 m clear: both walk
  2 to 4 % of the frames, 6 legs in 25 s. The R1 poster test: not reproduced in 11 runs, on watch. The writer's round
  113 lines replace the last PLACEHOLDER barks (the night manager, the G10 hiders found, the fighters' feed, the guard's
  retreat), and L18 counts one of each. Manual list for Bruno: 41 rows.
- 2026-11-11, the W14 TV (`devlog-notes/2026-11-11_w14_tv_watch.md`, Bruno: "she is meant to watch the cutscene from where
  the player started to interact with it and she'll only say this line at the end of the broadcast"): `InWorldScreen.watchable`
  (Interact on a playing screen = the lines left as a cutscene made at run time, the show goes on from there after a skip),
  `InWorldScreen.endComment` (her text by itself at the end, in the room; `Interactor.ShowMessage`, `Interactable.MessageTime`).
- 2026-11-11, the floater in a charge (`devlog-notes/2026-11-11_floater_stays_in_charge.md`, Bruno: "the enemy floating should
  stay put until i let go or fully charge"): while the charge key is held, the floater does not turn with her
  (`PsychicPowers.UpdateHeld`, `StaysWhenSheTurns`); she still turns to the lock.
- 2026-11-12, the tape in the inventory (`devlog-notes/2026-11-12_tape_plays_in_inventory.md`, Bruno: "audio logs should play if player
  on inventory screen"): in the inventory the tape sound passes the listener pause and its clock runs on real time
  (`TapePlayer.PassesThePause`); it goes on after the close; the pause menu still stops it. Bruno: "subtitles show": in
  the inventory only the tape line shows, above the panels, and at the top over a log page (`SubtitleUI.PlaceShown`).

- 2026-11-13, rounds 118 to 123 from the writing chat (`devlog-notes/2026-11-13_hold_dining_music.md`): THE HOLD, map v3
  (`Editor/Demo/DemoHold.cs`): H1 to H9 and the tube HT replace W1 and W1B (H6 and the box 5 m north of the writer's
  drawing, H7 6 m deep). She starts in the upright frame (`Interaction/UprightRestraint`, `StepKind.Restraint`: MK 0,
  SHORT 90, Interact 12 times); the runner of H2 (`CivilianBrain.SetEscape`), the guards open the door
  (`FireDoor.openFlag`); the booth of H4 (`GlassDoor`: two blasts, or `FireAlarm` on a full mk_erebus); L36 unlocks
  the feed, L19 no longer does; the gurney ride (`GurneyRide`: Interact, walk keys, 40 MK, no landing over the gap,
  `PitReturn`); EXTEND, the scan C11, the card denied then given (`CarrierTalk.giveAfterFlag`, `AskTalk`); KNIGHT in
  H5 (`StopUnlessFlag`, `WaitRoom`, `StepKind.Feast`), the first feed is 02b (`Story/FirstFeed`); H7 the arena, H8 the
  save, the hidden door shuts behind her (`jamFlag`), H9 opens into W2. Tests and bots free her with
  `UprightRestraint.FreeAll`; the wake flag is `demo_h1_wake`. THE DINING HALL: six soldiers (two shields, two
  `soldier_grenades`, two `soldier_shotgun`: a wedge telegraph, 7 pellets), at three standing the
  `power_armour_guns` steps out (`Story/HeavyArrival`; the sweep laser, 12 rounds). G11: L14 and L37. THE MUSIC: two
  states of one piece keep the sample (`MusicDirector.SamePiece`); placeholders from T41
  (`tools/music_states_placeholder.sh`). AFTER A VENDOR IMPORT: `BuildEnemyPrefabs` makes 15 kinds now. Tests:
  `HoldTests` (13), `DiningHallTests` (3). The search music counts hunters in her room and the rooms next door only (`MusicDirector.InSearchScope`, `MusicScopeTests`). Round 130: a man on a post holds it while she is outside it (`SoldierBrain.HoldsPost`). The death screen reads the writer's `death_lines.csv` (`moreLines`, `DeathMenuUI.PickLine`). The brain row of the writer's `death_screens.csv` is cut (unquoted commas):
  the writer quoted it the same day (63 of 63 EditMode). Numbers PROPOSED.
- 2026-11-13, THE BARK BOOK (`devlog-notes/2026-11-13_bark_book.md`, rounds 133 to 135, the spec `~/MEGA/glorified/dialogue/takes/barks_v2/GAME_NOTES.md`):
  the game reads the writer's `game/barks.csv` (enemy, personality, situation, line, direction). `BarkBookSetup.Build` copies it to
  `Resources/Barks/barks.csv` (AFTER THE WRITER CHANGES IT: run it; `DemoWorld.BuildAll` runs it). `Enemy/BarkBook` finds the rows (the
  personality's, else the empty personality's; a nurse takes her nearest situation, a lab worker the scientist's), `Enemy/BarkVoice` is one
  person's enemy and personality (given at the spawn, PROPOSED weights and confused curve): a guard who panics is broken, the staff turn
  afraid when she kills or hurts someone in their sight. One deck a situation: "plays first" first, no repeat, a PLACE row only in its room.
  `BarkBook.Asked` lists every pair the code asks for; `BarkBookTests` checks each has rows for every personality. No copied lines in the
  code now. NOT WIRED: `reloads` (no reload), `armour_call` (cut in round 135).
  THE BATON (Bruno: "he strikes"): an overconfident guard with a pistol walks at her with the baton (`SoldierBrain.BatonOut`,
  `EnemyGun.SetBaton`, `DummyShooter.MeleeOnly`) and strikes in reach, runs after her when she runs, and draws the gun when she
  attacks (a hurt, a lift, a power hit he hears, a death in his sight). `BatonTests` (4). In batch runs the baton stays off
  (`SoldierBrain.BatonEnabled`). Numbers PROPOSED.
- 2026-11-13, night, rounds 137 to 146 (`devlog-notes/2026-11-13_rounds_137_138.md`): THE CODA CHOICE (`StepKind.Choice`,
  `SkipUnlessFlag`, `DemoScripts.ScriptPart`): the mk_edgar key takes the attendant (branch A), a walk to the back door leaves him
  (branch B, `coda_attendant_called`, saved for act 2); in branch B Queen's first line and the flashback play at her first take in R2
  (`Domination.FirstTakeFlag`). THE ART LOGS (`Interaction/ArtLog`, `Editor/Demo/DemoArt`): A1 to A5 are audio logs, the beat after the
  first, the gear's own line only when the gear is not first (`TapeLine.skipIfFlag`); the W14 text is an audio log
  (`InWorldScreen.endLog`). THE WRITER'S STRINGS read from the files: call 1C, the bulletin (`BulletinSetup.Build`, Resources/Writer),
  cutscene 03's GUARD under the PA (`StepKind.Aside`), the R1 TV (`DemoNight.N1b`, her ID photo a PLACEHOLDER). THE DEATH LINES by the
  killer's personality (`DeathMenuUI.SetKiller`, `PickLine`). THE PLAN'S TEXT (`Editor/Demo/DemoPlan`): 25 signs, 23 logs and 10 scan
  cards from `DEMO_PLAN.md` §7 to §9, the EMERGENCY STOP and THEATER of round 142, signs shrink to fit. AFTER THE WRITER CHANGES A FILE
  THE GAME READS: run `DemoWorld.BuildAll` (it copies the barks and the bulletin too), then `MapAtlasSetup.BuildAtlas`.
- 2026-11-14, rounds 147 and 148, Bruno's picks (`devlog-notes/2026-11-14_proposals_147_148.md`):
  G5 is THE FOYER, round (a ring of panels in the old square, solid corners with a corridor from each of the nine spoke doors,
  `DemoPublic.FoyerSolid`), Modesty in the centre with her art log A8, a new spoke door into G13, an entry camera. G13b, THE MAIN
  ENTRANCE: a passage under a triangular glass roof, the shutters down (LOCKDOWN), a camera down its axis. G12: green banker's
  lamps and a low camera down the table (the homage to Network). `DemoForeground`: cameras with a thing in the foreground in
  W14, G3, W9, G4, G10, G18. THE ART PUZZLE (`Story/PlinthPuzzle`): four copies on wheeled plinths (planter-style props,
  their art logs A6 to A9) on bases I to IV around Modesty; mk_orzabal carries them; Puritas, Tuccia, Modesty, the Veiled
  Christ raises `demo_g5_plinths`. THE LIFT (`Interaction/LiftRide`): its door on the north-west arc opens on that flag, the car
  holds two capsules and a delivery note (PLACEHOLDER), and it rides to a landing in W2 and back. The cameras of G5 look up from
  the floor at Modesty and the skylight (Bruno), G12's camera sits at the tabletop, G13b's near the floor. Open: the shortcut doors.
- 2026-11-14, THE SHORTCUT DOORS (`devlog-notes/2026-11-14_shortcut_doors.md`, Bruno: "build them"): S1 G12 to G17
  (`FireDoor_G12_G17`, the bar on the G17 side, it works only after the boxes burn: the horn still seals the server room)
  and S3 W14 to W6 (`FireDoor_W6_W14`, the bolt on the W14 side; W6 is 1 m longer to the north). Fire doors, shut at the
  start, no kick breaks them (`DemoV2.ShortcutS1`, `ShortcutS3`). S2 is the lift of the foyer.
- 2026-11-14, NO CELL CAMERA OVER A TALL THING (`devlog-notes/2026-11-14_camera_over_tall_things.md`, Bruno: the H1 filter box
  "dissapears depending on view"): `Cam_H1_04` hung over the 2 m frame and the frame hid the box. `DemoRoom.OverATallThing`
  (nothing over 1.4 m within 0.15 m under a cell camera); seven cameras moved; `DemoTests.NoCellCamera_HangsOverATallThing`.
- 2026-11-14, THE COMBAT MUSIC KIT (`devlog-notes/2026-11-14_combat_music_kit.md`, Bruno: "v4, drum break"): the demo's piece is
  `Resources/Audio/Music/_demo/` (WAV, `tools/music_kit_import.sh`, import settings `Editor/MusicImport.cs`): the T41 states for
  exploration and search, the T43 theme for combat, the drum break and the payoff. The director looks in the room's folder, then
  `_demo`, then `_placeholder`. Every track starts on the DSP clock (`PlayScheduled`), so the bar lines are known (84 BPM). After
  12 bars of combat (`ArcAfterBars`, PROPOSED) or `MusicDirector.StartArc()`: the break on the next bar line, the payoff 4 bars
  later, the theme from its bar 1 after 14 more. `SamePiece` accepts 2 samples of difference. Tests: `MusicKitTests` (EditMode, 3),
  `MusicArcTests` (PlayMode, 4, about 2 minutes of real-time music; they need the audio clock).
  2026-11-15, THE T44 TRACK replaces it (`devlog-notes/2026-11-15_combat_music_t44.md`, Bruno: "yes, hunted a works"): the same
  director, the T44 files (the states are the theme low-passed and the theme with no drums), **83 BPM** (`MusicDirector.Bpm`), a
  24-bar payoff (`PayoffBars`). The T43 kit stays in the history (`b7e4ef7`).
  2026-11-15, THE DINING HALL SET PIECE (`devlog-notes/2026-11-15_dining_hall_setpiece_music.md`, Bruno: "Still B"): files by event in
  `Resources/Audio/Music/_setpiece/G18/` (`tools/setpiece_import.sh`, 165 BPM). `RoomScore` plays them through
  `MusicDirector.SetPiece` (`MusicDirector.SetPiece.cs`): the entry on the next combat bar line, the fight loop, the armour
  (`HeavyArrival` calls `SetPieceCue(Armour)`), the end at the last kill, then the states on its last bar line. A room with no
  files keeps the single track. Test: `SetPieceMusicTests` (PlayMode, 3, about 1 minute of real-time music).
  2026-11-16, THE MENU MUSIC (`devlog-notes/2026-11-16_menu_music_t45.md`, Bruno: "carol d is the best"): T45 Carol D in
  `Resources/Audio/Music/_menu/menu.wav` (`tools/menu_music_import.sh`, 51 bars at 85 BPM, one loop). Test: `MenuMusicTests`.
  2026-11-16, THE MAIN MENU, FINAL ART (T46, round 173; `~/MEGA/glorified/production/tests/T46_main_menu/README.md`): one row of
  symbols after Ace Combat 3 (START or CONTINUE with a save, LOAD, ADVANCED, EXIT); ADVANCED is a second row (NEW GAME with a
  save, DIFFICULTY, OPTIONS, TUTORIAL, HOW TO PLAY, CREDITS, BACK; Escape goes back). `MenuSymbol` tints the selected symbol
  orange with its label (Roboto Condensed at 64 %) and a blue rule. Art in `Resources/UI/Menu/`, the five fonts in
  `Resources/UI/Fonts/` (`MainMenuUI.HeadFont`, `ProfileFont`). The background `UI_menu_background.png` is a STAND-IN: the
  final one is a render of the final hospital model (Bruno). The other screens (options, difficulty, load) keep the old look.
  Round 174: the logo is the round 16 box logo as is (`UI_menu_logo.png`). A NEW GAME plays `MainMenuUI.NewGameIntro`
  (2.6 s: the stripes `UI_menu_stripes.png` grow from the logo box to the whole screen, the background fades to black,
  then the load); CONTINUE and LOAD do not. Bot `play Main_Menu Main_Menu intro 120` (checks, no shots: a camera-mode
  render of the growing stripes crashes the batch editor, exit 139; the game draws the menu in overlay mode).

- 2026-11-14, THE BOOTH, THE GURNEY, THE SURF (`devlog-notes/2026-11-14_booth_gurney_surf.md`, Bruno: "i don't see a nurse behind the
  theather control room", "the gurney is invisible", "the player needs to ride the gurney themselves"): the H4 booth panes and door are glass
  (`DemoRoom.Glass`), and `Cam_H4_booth` looks in at the nurse. The gurney's pieces stood 36 m away (`RoomKit.Box` takes a local position).
  `Interaction/Rideable` replaces `GurneyRide`: the Interact key climbs her on and down, the defend key held with mk_orzabal lifts the thing
  under her feet with her on it (`PsychicPowers.TryRide`), the walk keys steer it, the release sets it down (not over a gap). The gurney and
  every `PropAssets.Box` ride. A message of the Interactor locks her feet: put a hint for a free walk in the hint line. FOR LATER: a bigger gap
  in the Hold. Numbers PROPOSED.

- 2026-11-15, TWO VOICES AT MOST, L38 AND L39, MORE HINTS (`devlog-notes/2026-11-15_two_voices_logs_hints.md`, Bruno: "two people can bark
  at a time, no more"; "never two nurses, two soldiers etc at the same time"): `Bark.Say` plays only when fewer than two others speak and
  none of its archetype (`BarkVoice.Enemy`); `Bark.SayForced` (an answer to the player, a story beat) always plays and cuts the oldest
  voice. A test that needs free voices calls `Bark.ResetVoices`. L38 in G13 and L39 in W13 (round 154); a plan "(by hand)" reads "By hand:",
  and the builders of L25 to L29 and L37 no longer repeat the cell's notes. `DeathScreenContent.Entry.moreHints` (a second CSV row of a
  killer adds one); the human shield hint is one of the shooting soldiers' hints (round 163).

- 2026-11-15, THE HUMAN SHIELD, THE FACE PLANT, THE CIV TAG (`devlog-notes/2026-11-15_human_shield_face_plant.md`, rounds 161 and 162):
  `Enemy/HumanShield.Covering` (a clear line of fire, Bruno's picks: guards and soldiers neither aim nor fire when a live person, standing or held, stands within 1 m of the line top down and the line passes between its feet and head; not within 1.5 m of the gun; `DummyShooter.HeldForShield`,
  the `civilians present` barks), `EnemyRagdoll.EndHoldFacePlant` (a full slam goes limp at the top and lands head first), the `CIV:` tag
  (`BarkRow.civ`, `BarkVoice.Next(situation, civ)`, `CivilianBrain.CivKind`). Tests: `HumanShieldTests` (KIT TEST). Numbers PROPOSED.

- 2026-11-15, THE ESCORT (`devlog-notes/2026-11-15_escort.md`, round 160): `Enemy/CivilianEscort` on every soldier (`SoldierBrain.Awake`): in a
  fight, with a teammate near, he leads a living civilian near her to a spot away from her, walking backward behind it, facing her, the rifle
  raised, his left hand on its back (since 2026-12-13 `CivilianEscort` poses the arm itself through `HumanArm`, inside human joint limits, `devlog-notes/2026-12-13_escort_arm.md`). Both brains use their care phase; `SoldierBrain.StopCare` ends a corpse care or an
  escort. The barks `escorts a civilian` and `civilians present` (CIV tag). A speaker on a forced line cannot start a gated one. Tests:
  `CivilianEscortTests` (KIT TEST). Numbers PROPOSED.

- 2026-11-15, THE THEATER REWORK AND THE 12 M GAP (`devlog-notes/2026-11-15_theater_rework_gap.md`, Bruno: "every power has its chance to
  shine"): the gurney stands in H4 by the door (`DemoHold.Gurney`, a lock target that never breaks, `LockOnTargetable.unbreakable`); the H3-H4
  fire door jams behind her (`hold_h4_locked`) and nothing breaks it (`FireDoor.canBreak` false stops her powers too); fire on the nurse or the
  drapes opens both doors (`hold_h4_release`), two blasts or the thrown gurney break the glass (`GlassDoor`), the booth's button opens the door.
  The gap is 12 m (`DemoHold.TubeX0/X1`; H6 and H7 6 m further west), a floor sign and `Cam_H5_gap`. Stevens' note goes into her inventory
  at the end of his speech in H3 (round 752; `ScriptStep.Give` with a notice); the map stays on the printer of H9. A ridden thing is never culled
  (`RoomTracker.Travels`). Soldiers skip firing spots with a person on the line (`SoldierBrain.PersonOnLine`). Numbers PROPOSED.

- 2026-11-15, THE SHORT'S TARGETS, THE WARSPITE WAVE (`devlog-notes/2026-11-15_short_targets_warspite_wave.md`): with no enemy in reach, a
  shock breaks the nearest lamp, else knocks a table thing off (`ShortController.ShockAThing`); mk_warspite pushes every movable thing in a
  corridor to the target or the cover, 0.75 m to each side, floor to 2.2 m (`PsychicPowers.PressureWave`, `WarspiteWaveTests`). KIT TEST: 4 lamps, 3 tables, 2 crates. Enemy shots and every splash
  push crates, boxes and debris too (`Breakables.Push`, `Breakables.Blast`). FOR LATER: a laser weapon on the wave's logic that burns, and she
  can only deflect it. The demo's breakable lamps come last (memory `gb-breakable-lamps-last`). Numbers PROPOSED.

- 2026-11-15, THE HOLD'S GUARDS (`devlog-notes/2026-11-15_hold_guards_baton.md`, Bruno: "the guards in the hold all have shields, which is too
  quick of an escalation"): the H3 guards and the W5 guards carry a baton and a pistol (`EnemySpawn.baton`, `SoldierBrain.AlwaysBaton`), the H7
  arena guard keeps his shield, the coda's guard has the pistol only. NOT TESTED (Bruno tests by hand).

- 2026-11-15, TWO ROOMS MORE IN THE HOLD (`devlog-notes/2026-11-15_hold_rooms_roofs.md`, Bruno: "the short lasts long enough to kill
  the nurse"; "the short kills the scientist with the card every time"; his pick: "run out of reach"): H1 and H2 stand 4 m further east,
  H2b STORES between H2 and H3, H3b SCRUB ROOM between H3 and the theater, H4 is 11 x 7 m (z 42 to 49). The card carrier's door opens at
  the first scientist's death (`hold_h2_runner_out`), he cowers behind the linen shelf, it shuts behind him (`hold_h2_runner_shut`); the
  guards open it again. `FireDoor.openFlag`/`jamFlag` take flags with commas. `GlorifiedBody > Scene View > Hide Roofs` (Scene view only)
  and no MIS banner (`Editor/SceneViewTools.cs`). Room names PLACEHOLDER. Numbers PROPOSED.

- 2026-11-15, MOVABLE THINGS OUT OF THE BAKE, THE DINING HALL AT 24 X 13 M (`devlog-notes/2026-11-15_navmesh_movables_dining_hall.md`, Bruno:
  "physic objects on the ground are interpreted by the autopath creator for ai as a permanent obstacle"): `PropAssets.OutOfTheBake` (a
  `NavMeshModifier` out of the bake, a carve where it rests) on the crate, the box, the planter and the statue copy. The cover map keeps a
  point only on the live NavMesh (`CoverMap.LiveTolerance`: the triangulation does not show the carves). A leashed soldier holds his place
  when the move point is outside his room (`SoldierBrain.Go`). G18 is x 35 to 59, z 0 to 13, 6 m high, the lodge door at x 50
  (`DemoDining.LodgeDoor`). A soldier refuses a firing spot when the walk to it passes within 2.5 m of her (`SoldierBrain.RoutePassesHer`:
  a flanker's walk cut through her and ended in a butt strike). NOT RUN: the shotgun test and the fight classes with it. Numbers PROPOSED.

- 2026-11-15, THE ROUND CHAPEL, THE DEV START, THE TUBE CONSOLE (`devlog-notes/2026-11-15_round_chapel_dev_start_tube.md`, Bruno: "the chapel
  room is also circular"; "get the player dragged to the dining hall"): G4 is a ring of panels (radius 3.6 m, solid corners, `DemoPublic.SolidCells`
  shared with the foyer), the altar on three round steps in the centre, a screen of brass flakes, a skylight disc, six pews in an arc, the gear and
  the verse on the west arc. DEMO: DINING HALL in the TEST ROOMS column (`DebugTools/DevRoomStart`: the demo, no opening, the F7 refill, in G18).
  The H6 EXTEND button sits on a console (TUBE CONTROL); the tube already starts retracted in play (a `FlagGate`). G13b has no beat, and it is a
  hall of 16 x 8 m now (Bruno: "wider and larger"; x -12 to 4, z -8 to 0, the ridge at 7.2 m).
- 2026-11-15, THE EDITOR MENU (`devlog-notes/2026-11-15_editor_menu.md`, Bruno: "keep only the useful ones for a production pipeline"):
  `GlorifiedBody/` has seven groups (Demo, Content, Gore, Checks, Scene View, Player Build, Test Rooms), 35 entries. The look tests, T26, T38
  and the dither have no menu entry now; their methods stay for `tools/unity.sh exec`. A new builder goes into its group with a priority.
- 2026-11-16, THE ENTRANCE INTO THE FOYER (`devlog-notes/2026-11-16_entrance_into_foyer.md`, Bruno: "the hallway is attached to the circular
  foyer"): G13b is x -4 to 12, z -9 to 0, and opens into G5 by the west spoke; G2 and G7 open into it. G13 ADMISSIONS is a side room south of
  it (x -4 to 4, z -16 to -9, one door). The hall's low camera stands by the shutters and looks into the foyer. NOT COMPILED, NOT RUN.
- 2026-11-16, THE GURNEY WITH NO CLIMB KEY (`devlog-notes/2026-11-16_gurney_step_softlock.md`, Bruno: "the interact to go on top of it must go";
  his pick: lower it over the gap): no key reaches a `Rideable`. Over a gap the carry's wheel lowers a box until its top is level with the floor
  (`TelekinesisLift.LowestHeight`), and the walk key steps her onto it from the carry or the left-press lift: the hold becomes the ride
  (`PsychicPowers.TryBoard`), which rises over the floor she stepped from (`Rideable.StartRide(stats, floorY)`). A gurney lost in
  the gap before EXTEND ends the game (`Interaction/LostProp`, killer `softlock_gurney`, its death screen: run Build Death Screen Content). The
  pits of the Hold and G16 have no death volume (`PitReturn`). `DevRoomStart` parks the figures of every other room. NOT COMPILED, NOT RUN.
- 2026-11-16, THE HALL CAMERAS (`devlog-notes/2026-11-16_dining_hall_crowd_cameras.md`, Bruno: "too many tight angles from up looking down";
  "the 180 rule"): G18 has five authored cameras (`DemoDining.Cameras`, `RoomSpec.AuthoredCameras`: no cells), all looking south or west, chosen
  by an offline search on the scene's colliders (0 of 1006 points out of frame, both exits, 0 flips; the cells had 21 cameras and 22 flips).
  All five are static (Bruno: "no camera moves during normal gameplay"; a scripted establishing move is fine; the brain eye is the
  exception). Open: the doorway cuts (the G2 glass doors flip), part of the whole-demo
  180 check on his signal. NOT COMPILED, NOT RUN. NOT COMPILED,
  NOT RUN (Bruno's RAM): run `DemoWorld.BuildAll`, `MapAtlasSetup.BuildAtlas`, then `DemoTests`. Numbers PROPOSED.

- 2026-11-18, THE REAL LEVEL STARTS, THE ACT1 SLICE (`devlog-notes/2026-11-18_act1_slice.md`, rounds 276 to 280):
  `Scenes/Act1/Act1.unity` is floor 2 (the Hold and the ward, W2 to W17) with the stair S1 as its end (a wall at its foot).
  `Act1World.BuildAll` reuses the greybox room code: `Act1Layout` (the table: a piecewise warp of x and z, rooms x1.5,
  corridors 3 to 4 m, the tube 2.4 m, W16 14 m deep, `Heights` W14 6 m) stretches every room and door; `DemoRoom.Warp`
  (null in Demo) runs each Dress in the greybox frame and `Act1Warp` moves what it made (wall strips, doorways, groups);
  `Act1Cameras` puts back the 81 greybox cameras of Demo.unity at their stretched corners (round 279: same turn, height,
  lens; no cell search, no 180 pass) and ADDS 19 where the coverage rule needs one; `Act1Art` and `Act1Details` dress it
  from the concepts and their notes (round 277: the glass box, the round ribbed tube and its collar, the Font with six
  arms, the ward tile, W14 tall). Live light only, NO BAKE (round 280); the ward has strong blue and purple wall washers
  (round 278). The walk mode (round 280): TEST ROOMS > ACT 1: WALK (`Story/Act1WalkMode.cs`; bot `act1walk`). Tests:
  `Act1Tests` (the 180 rule fails: 13 pairs, open for Bruno), bots `act1`, `act1walk`. Shots:
  `~/MEGA/glorified/renders/game/act1_slice/` (early3: each camera beside its greybox shot). The layout JSON for the map:
  `Resources/Map/act1_layout.json`; the plan: `tools/act1_plan.py`. Demo.unity is not changed. Rounds 281 and 282: every
  box with a stock model shows it (out-of-proportion ones stretch), every greybox colour is a tinted T52 texture, every
  light is a breakable lamp (`BreakableAssets.Lamp`, new optional aim, panel size, glow and housing; defaults unchanged),
  only the H5 lockdown light is not. The walk mode shows the room and camera and saves a review frame with INSERT to
  `renders/game/act1_slice/review/` (`Story/Act1WalkReview.cs`). ROUND 285 (Bruno: "rooms are now too large in general;
  please rebuild them on their original size"): every band of `Act1Layout` is 1.0, so every room and camera is at its
  greybox size and pose (one added camera, Cam_H7_add0); Act1Tests 6 of 6, the 180 rule passes. The T54 unique props are
  in (`tools/props_stock.json` "T54" entries; `tools/restraint_split.py` cuts the H1 frame into frame, cage, drain line,
  straps; `Act1Unique` wires them to the break-free beat in Act1 only; the save machine, the collar computer, the card,
  the sign plates; the planter and the altar as prefabs). ROUNDS 286 TO 288 (notes `devlog-notes/2026-11-19_act1_true_sizes.md`):
  every prop keeps its stock model at ONE EVEN SCALE to a real size (`Act1Art.Place`, `EvenScale`; never a new model, never a
  stretch on one axis; Bruno, round 287: "these objects were meant to be resized, not replaced"); a long box takes a row of
  models (shelves, seats, lockers, monitors, prep tables). Only the W14 child's low table is built (`Act1Primitives`, Bruno
  kept it). The W9 counter lamp is the stock P98e `desk_lamp`; P98b `banker_lamp` is imported for G12, not placed (round 288).
  Round 289: H3, the H4 booth, W10 and W13 take the plain desk P99d `plain_desk` (1.40 x 0.60 x 0.76 m, scale 1); the
  things on a desk follow onto its top. H9 keeps the cubicle (`office_desk`, 2.7 x 1.8 x 2.6 m): `Act1Art.BestSpot` looks
  for a fully clear place along a wall; with none it stands at its box with the greybox desk box as its collider. The box's
  collider takes the size of what shows (`Fit`, `Solid`); the NavMesh is baked again after the art. `Act1Art.RealSizes` is the
  size table; each build writes act1_sizes.tsv, act1_moves.tsv and act1_changes.tsv to its run folder. The reflection probes
  are Custom, rendered alone (`Act1World.BakeProbes`, `Scenes/Act1/Act1_Probes/`; no lightmap bake). The walk mode sets the
  ambient to (0.13, 0.121, 0.195) (`Act1WalkMode.Ambient`); the game keeps 0.03. No lamp hangs within 1.1 m of a lens
  (`Act1Art.ClearOfLens`). The gap: three breakable work lamps on rods from the hall roof (`Act1Details.GapLamps`). The walk
  label is at the top right. The `act1walk` bot also shoots every camera with her beside the main prop and Bruno's 11 review
  frames again; `python3 -I tools/act1_true_size_sheets.py <run> resized` copies them to `renders/game/act1_slice/resized/`.

- 2026-11-20, ROUND 290, PHASE 1 OF THE WHOLE LEVEL (`devlog-notes/2026-11-20_r290_phase1.md`, Bruno's walk of 2026-11-20): twelve
  groups, one commit each. The gurney is empty (`tools/gurney_empty.py`); the W14 roof of leaning concrete frames and light strips,
  no plants; the dummies fit by the bust (`Act1Art.Dummy`: bust and stand of P53a, the head top at 1.75 m); the H6 console in light
  grey with a lit EXTEND button; Lucy's bare-foot steps; a box collider on every floor prop (`Act1Art.Colliders`); the sounds of
  fire, water and electricity (`FireAlarm` bell and sprinklers, `BreakableLight` crackles, `Audio/AmbientLoop` hums and the W4
  shower); the W4 mirror the Silent Hill way (`[Mirror]` at scale -1, `Rendering/MirrorDouble`, `RoomFace.uvOffset`); H9 and W16
  grown into free floor (`Act1Layout.Grow`, a one-way camera grid `Act1Cameras.Grid` for the 180 rule); the Hold (a bellows tube
  of clear plastic, cold blue, clear glass; the control room of P108b, P110a and the P109 greebles, the H7 guard at the station);
  each ward room its own surfaces and light (`Assets/_Game/Art/Rooms/README.md`, textures N21 to N24); W16 the cold room v2 (the
  pods P104a, freezers P105a, racks P106b and P106c, the panel P107f; the vent valve and the statue copy built). The T51 round 12
  picks are in (round 293). The base light of the level is 0.2 (no near-black ambient). The walk bot shoots Bruno's 12 frames
  of 2026-11-20 again and the focus shots (`Act1Playthrough.Focus`). Shots: `renders/game/act1_slice/r290/`.

- 2026-11-20, ROUND 294 (`devlog-notes/2026-11-20_r294_cold_room_round.md`): W16 IS ROUND (`Editor/Act1/Act1ColdRoom.cs`, a partial of
  `Act1Details`): a round wall of 5.8 m about (1, -24) in the 14 x 13 m rect, the corners solid (convex colliders, no renderer), a 5 m
  ceiling, the entry from the W11 fire door; the built machine at the centre (0.82 of its first size) with a hatch bay; 8 pods P104a in
  niches, the window glass and the bed out, a T53 patient posed still in each; eight cameras round the ring all looking the same way round
  (`Act1Cameras.Round`, zones in 0.5 m cells, the entry camera south of the entry). THE HYBRID: `tools/characters.sh cryo_hybrid`,
  `CreateCharacterAssets.BuildHybrid` (one class: material, controller, prefab with the feet under the root, catalog row; no AI), still in
  its idle in the hatch bay. THE COLD: textures N25 to N27 (`frost_panel`, `frost_floor`, `frost_steel`), `Rendering/RoomFog` (a haze while
  she is in W16), a low particle mist. THE TREMBLE (PROPOSED): `Player/ColdTremble` (flag `ColdTremble.Enabled`), naked in W16 only; the
  bot's `tremble_study`. W14 IS 14 x 8 m (`Act1Layout.Grow`; H9 8.5 x 5 m): the ribs stand in the wall and lean in 1.1 m, a foam pad on each
  foot, a grid of four cameras at 3.4 m looking north (`Grid(..., camY)`) and the kept low camera (`Act1Cameras.Keep`). Quick stills with
  no play mode: `Act1Stills.W16` / `.W14` (runs/stills/). Shots: `renders/game/act1_slice/r294/`.

- 2026-11-20, ROUND 295, THE WHOLE LEVEL (`devlog-notes/2026-11-20_r295_whole_level.md`, the sweep state in
  `devlog-notes/2026-11-20_sweep_progress.md`; Bruno: "act1 dot unity to point towards the whole level"): `Act1.unity` holds all 58
  rooms (floor 2, S1 open at its foot, floor 1, U1, B1, B2, X1, R1 to R3). `Act1_Ward.unity` is the ward slice for quick tests.
  `Act1World.BuildAll` builds both, then run `Act1World.BakeAllProbes` in a FRESH session (a probe bake in the build session broke
  URP's light clusters, "sub array range"). The rooms below the stair build at their plan place with the greybox code (cells,
  180 pass), take the art there (`Act1Art.DressRooms`, `Act1Lower`, `Act1Words`), drop a lens a prop blocks
  (`Act1Cameras.DropBlocked`), get coverage cameras, then move by `DemoWorld.Floor1Offset`. Each scene has its own generated meshes
  (`Act1Details.MeshFolder`: the ward slice in `Act1_Greybox/Ward`) and its own size report (`ward_act1_sizes.tsv`). Looks of the 29
  rooms: `Act1Art.LookOf` (STAND-INS where T52 has no pick). Walk: `play Act1 Main_Menu act1walk 3600` (the islands by a jump),
  `play Act1_Ward Main_Menu act1walk 1500`. Sheets: `tools/act1_group_sheet.py <run> <group> <rooms>` to
  `renders/game/act1_slice/r295/<group>/`. Map: `game/act1_map_v3.py` (and `--candidates`). THE COLD ROOM TRAP (`Story/ColdTrap`,
  `Enemy/Sleeper`, `Editor/Act1/Act1Trap`): the Modesty copy leaves its cart in W16, the blast blocks the door, the alarm, eight
  sleepers and the hybrid wake (Sleeper: a simple NavMesh brain, no Invector), the valve (flag `w16_valve`) stops it. THE FETCH
  AND THE FUSE ROOM (PROPOSED rooms): copies in G4, G12, G3 (behind the fuse door) and W16; the fuse room G16 (`FuseLock`,
  `LockedDoor.Close`, the breaker flag `g16_breaker_on`). ROUND 297: the softlock restores her strapped in the H1 frame
  (`UprightRestraint.Restrap`, 4 presses, PROPOSED). The walk mode turns ColdTrap and FuseLock off.
- 2026-11-21, ROUNDS 310 TO 315, THE SLAP (`devlog-notes/2026-11-21_armour_slap.md`): every power armour kind slaps with its free
  LEFT arm (`DummyShooter.MakeSlapper`, `EnemyGun.SlapArm`): ARMED through the aim and the circle, then the strike, the hit 0.12 s
  later (`SlapContactSeconds`). A slap she lives through throws her as a ragdoll and she gets up (`Player/PlayerKnockdown`, the
  guard `Health.SetDownGuard`, no aim at her while she is down); a fatal one falls with its push (`PlayerDeathFall.PushNext`),
  killer `power_armour_slap`. Barks `slap lands` / `slap kills` (round 311). Tests `SlapTests`; bot `play AiTest Main_Menu slap 300`.
- 2026-11-21, ROUNDS 320 TO 337, THE XAVIER POSE, MK_SARGON, MK_ESTATE (`devlog-notes/2026-11-21_charge_pose_sargon_estate.md`):
  `PowerArm` keeps the aim arm and now bends the other arm up, the elbow out, the fingertip on the side of her head
  (`TouchTemple`, two-bone reach; the temple from the head skin with the Crown, `MeasureHead`). Her models have no finger
  bones. MK_SARGON: key 5, flag `mk_sargon_unlocked`, a full circle starts the short as built, no MK; with the flag no SHORT
  bar and no auto short. MK_ESTATE: key 6, flag `mk_estate_unlocked`, a full circle takes the feed HP and 40 MK a body
  (`PsychicStats.ShareMk`) from the dead in her Room volume (`Player/Estate`), free (round 337), the feed prompt goes. Both
  flags stay off in the demo. Rooms SARGON TEST, ESTATE TEST (`SargonTestSetup.BuildAll`, `EstateTestSetup.BuildAll`); tests
  `SargonTests`, `EstateTests`; bots `play TrainingRoom Main_Menu chargepose`, `play SargonTest Main_Menu sargon`,
  `play EstateTest Main_Menu estate`. A new power: `PowerKind` grows at the end; a power with no bar uses `PsychicStats.HasBar`.
- 2026-11-26, THE TEXTURED GUNS AND THE CABLE (`devlog-notes/2026-11-26_textured_guns_laser_cable.md`, round 453: "Yes, both"): the armour
  gun is M5 (T57, the textured atlas, the red lens, the same points), the Guard laser rifle M4 (T66) is new, with the kind `soldier_laser`
  (the T49 soldier as a stand-in, in no room; `DummyShooter.Weapon.Laser` fires a PLACEHOLDER shot). `Enemy/GunCable` (round 447): a verlet
  chain of 25 links of 6 cm (1.5 m, Bruno: "it looks right to me") from the rifle's "cable" point to a PLACEHOLDER pack on the chest bone;
  a gun that falls too far pulls the plug out (his pick). The red lens stays as is. `tools/weapons_textured.sh` (Blender
  from the `_textured.blend`, the maps, the manifest, `StockWeapons.BuildAll`); then `BuildEnemyPrefabs -gbKinds ...`, restore
  `FSM_GB_Soldier.asset`, `HoldCalibration.Build`, the holds bot (`GB_HOLD_KINDS` limits the lineup). Holds bot 109 of 112: the 3 strike arm
  twist fails are not from this work. Numbers PROPOSED.
- 2026-11-26, night, THE LASER STREAM (`devlog-notes/2026-11-26_laser_stream_deflect.md`, rounds 406, 407, 408, 445, 446; Bruno: "green
  beam color. radius is the side wave"): `Weapon.Laser` fires `Attack.Stream` (`Enemy/LaserStream`): the normal aim and circle, then a
  5 s hitscan stream from the muzzle (the first hit in the frame it starts), its end follows her chest at 1.4 m/s, no magazine. It burns
  her, wears down her floor shield, ends on a figure unhurt. The fire (`Combat/LaserFire`, `ThingFire`): the place test, radius and
  fall-off of `WaveSides` (2.5 m); wood, plastic, props and table things catch fire, debris does not. The deflect (`Player/LaserDeflect`,
  shader `GB/ForceDome`): mk_orzabal and the defend key (the catch's input) raise a gold dome; the stream bends into two strands to the
  sides, never back at the shooter; they burn the figures they strike; she slides back, the floor cracks; 10 MK + 4 MK/s. The look:
  `Rendering/LaserBeamFx` (white core, green halo, scorches that stay, `LaserScorch`). `DamageType.EnemyLaser` does not bleed. LASER
  TEST room (`LaserTestSetup`), `LaserTests` (4), bot `play LaserTest Main_Menu laser 300`. Fixed on the way: every fire drew white
  squares since round 399 (`FxAssets` missed `T_Fx_flame_8x8.png`). Numbers PROPOSED.
- 2026-11-26, THE STRIKE ARM TWIST (`devlog-notes/2026-11-26_strike_arm_twist.md`): a gun with its own fitted strike plays
  no vendor punch (`EnemyGun.OnMelee`: the punch turned his shoulders to 50 degrees on the way back and twisted the left
  arm to 1.53), and the left elbow hint blends by the strike weight (`LeftOnGrip`). The bot reads the twist on every frame
  of the strike (`SampleTwists`). The fit calls of the holds bot are under `#if UNITY_EDITOR` (a player build failed). The
  strike has no chest turn now: Bruno checks the look. Holds bot 112 of 112, two runs.
- 2026-11-26, THE T70 GUARD SOLDIER (`devlog-notes/2026-11-26_t70_guard_import.md`, round 468; Bruno: "import it and have it hold
  the laser rifle"): the class `guard_soldier` ("NATIONAL GUARD", 1.80 m, `CreateCharacterAssets.BuildGuardSoldier`) from
  `final_radio/guard_t70_game_unity.glb` (`tools/guard_t70_glb.py` on the blend: the rig shown, one copy of each clip, each clip
  over its Root), then `tools/characters.sh guard_soldier`. The kind `soldier_laser` keeps its name and holds the T66 rifle on
  this class (Invector's grip: no finger bones). The cable goes into a port on the right of his own pack (`InvectorEnemyFactory.ModelPort`:
  the `guard_pack` mesh, rigid on Spine2; a class with no pack mesh keeps the placeholder). The PRC-152 radio is CC BY 4.0:
  `Characters/CREDITS.md` (read by `tools/credits_build.py`). Bot `play LaserTest Main_Menu guard 300` (`GuardPlaythrough`).
  The arm fit runs on a rig with no finger bones now (`EnemyGunFit.FitCost`: no wrist bend). Holds bot (`GB_HOLD_KINDS=soldier_laser`)
  13 of 13 after the aim fix ("Yes, fix the aim": the fit tests about 3000 trunk points, `FitTrunkPoints`; the holds bot's
  `GB_HOLD_FIT=aim` fits the aim only). The same night, Bruno's gloss pick "C, by
  material. And close the gaps": the body map C (plastic tubes and faceplate, matte armour), the back holes closed in the
  blend. The look test he used: bot `play Act1 Main_Menu gloss 900` (`GlossPlaythrough`, `GB_GLOSS_DIR`, `GB_GLOSS_CAMS`,
  `GB_GLOSS_ASSET=1`): the same game-camera still with each map, on the renderer's own material copy.

## Rules

1. Unity 6000.3.15f1 (installed at `/home/pc/Unity/Hub/Editor/6000.3.15f1`). Start it only through `tools/unity.sh`
   (RAM gate, one batch slot shared with Warspite, run folders in `runs/`). One batch Unity at a time. Close the
   editor before a batch run.
   - **Never write a wait loop before a Unity job** (Bruno, 2026-11-18: "this is happening very frequently"). `tools/unity.sh`
     waits for its slot itself (`flock` on `~/.warspite-locks/batch.lock`, "waiting for slot 'batch'"). Start the job
     at once, in the background when it is long.
   - `pgrep -f PATTERN` also finds the shell that runs it, because the pattern is in that shell's own command line. So
     `while pgrep -f "Unity -batchmode"; do sleep; done` never ends. To test for a process, put one letter of the
     pattern in brackets: `pgrep -af '[E]ditor/Unity'`. To test the slot: `flock -n ~/.warspite-locks/batch.lock true`
     (exit 0 = free).
2. `.megaignore` keeps Library, Temp, Logs, UserSettings, builds, `runs/` and the vendor folders out of MEGA. Keep
   it. Renders and captures go in `~/MEGA/glorified/renders/game/`.
3. Keyboard and mouse only for now. Render pipeline: URP. Input: the legacy Input Manager with the KeyCode remapper.
4. Packages (Bruno, 2026-10-20): Invector Shooter + FSM AI templates and Gore System URP (That Individual), imported
   from `~/.local/share/unity3d/Asset Store-5.x/` with `tools/unity.sh import`, plus Warspite2's gore and Invector
   bridge folders. PUBLIC REPO: the paid packages and `MiddlewareForInvectorTemplate` never enter git (see
   `.gitignore`). Check `git ls-files` before a commit. Never commit secrets. Push only when Bruno says so.
   **Commit and push only with Bruno's authorization (Bruno, 2026-12-08):** this replaces the auto-commit rule of
   2026-11-27. Keep finished work in the working tree and say which files are not committed. When Bruno authorizes a
   commit, commit only the files of that task: other sessions edit this repo too.
   A headless import does not add Invector's scripting defines: `ProjectSettings.asset` carries
   `INVECTOR_BASIC;INVECTOR_MELEE;INVECTOR_SHOOTER;INVECTOR_AI_TEMPLATE;MIS;MIS_FSM_AI` for Standalone.
5. Every mechanic has a play-mode test in the training room that runs in batch mode (`tools/unity.sh test playmode`).
   The bot (`tools/unity.sh play TrainingRoom Main_Menu structural 300`) proves the whole loop and saves shots.
6. Scenes and data assets come from editor code (`MenuLoopSetup`, `CreateDifficultyModules`), never from hand-edited
   YAML. Game code lives in `Assets/_Game/Scripts/<Subsystem>/`, namespace `GlorifiedBody.<Subsystem>`. Only
   `GlorifiedBody.Integration.Invector` may `using Invector.*`. No asmdefs (the vendor code has none).
7. Writing style for anything Bruno reads: ASD-STE100.
8. Every step ends with a note in `devlog-notes/` and the shots Bruno can open, checked at full size first.
9. The game is RFab's dogfood (Bruno, 2026-10-22). Every RFab bug, limit or missing piece found while building
   goes the same day as one row in `/home/pc/MEGA/glorified/production/RFAB_GAPS.md`,
   with the evidence file. The RFab agent works that list.
10. NO PLAYER BUILDS (Bruno, 2026-11-14: "stop the compile to windows,linux,web etc; if the agent can't auto-play them that
   means an error occurred"), until the demo is published on itch.io and Steam: no `tools/unity.sh build`. Editor batch runs,
   the tests and the bot play tests stay. Test cadence (Bruno, 2026-11-06): during a round, run only the test classes of the changed code and the bots of that feature. Run the whole PlayMode suite and all the bots once, before a push or overnight (about 50 minutes). Only the tutorial bot walks the whole tutorial, so it runs before every push.

- 2026-11-16, THE LOCK ON (`devlog-notes/2026-11-16_lock_nearest_marker_silhouette.md`, Bruno: "an option to lock onto the nearest target";
  "the indicator is hidden behind walls"): `GameAction.LockNearest` (the wheel click) locks the nearest enemy; the marker draws over everything
  (`Resources/Shaders/GB_OnTop`); a hidden target shows a red silhouette (`Player/LockSilhouette`, `GB_Silhouette`, ZTest Greater, only when the
  lines from the camera to its chest and head are blocked). NOT COMPILED, NOT RUN.
- 2026-11-16, THE OFF-SCREEN ARROWS (`devlog-notes/2026-11-16_offscreen_arrows_alerted.md`, Bruno: "it should be visible always, when they're in
  alert"): an enemy out of the frame has a pale arrow while alerted and on her (`PlayerHud.AlertedOnHer`: not dead, not cowering, not searching,
  his team has not lost her), orange at the aim, red at the telegraph; 8 arrows. NOT COMPILED, NOT RUN.
- 2026-11-16, THE SHORT IS 10 S (`devlog-notes/2026-11-16_short_10s.md`, Bruno: "make it 10 seconds, it deals the same damage both to the player
  and the enemies overall"): `ShortController.Seconds` 10 and `DamageToOthersTotal` 480 (25 shocks of 19.2), half her HP as before; constants
  now (the scenes kept their serialized 16 s). NOT COMPILED, NOT RUN.
- 2026-11-16, THE TEST ROOMS TRIMMED (`devlog-notes/2026-11-16_test_rooms_trimmed.md`, Bruno: "remove all redundant debug rooms"): the TEST ROOMS
  column holds TRAINING, DEMO: DINING HALL, AI, KIT, BRAIN, PHYSICS; the other test rooms stay for the tests and bots. The look test scenes
  (LookTest, LookTest2, LookTestExterior, RemakeLook, RemakeLookBright, ArkhamLook, ArkhamLookBright), their setups, directors and bots, and F11
  are deleted; `LookTestSetup` and `LookDirector` stay (the tutorial, the test-room builders). The look-test lines above are history.
- 2026-11-16, THE HOLD FIXES (`devlog-notes/2026-11-16_card_scan_on_him.md`): a carried box turns about the vertical and a long one goes end on
  (`TelekinesisLift.AlignLong`: the gurney through a doorway); the airlock card's text and the landing door's sign say what it opens; the scan C11
  is on the card carrier of H2 (`EnemySpawn.scanFlag`, Bruno: the backtrack was "too obtuse"): ask, scan him, ask again. The card door is a
  locked glass door in the airlock H5 (Ignore Raycast), with a scannable reader (C11) beside it; the landing's door is open. NOT COMPILED, NOT RUN.
- 2026-11-16, START ASKS FOR THE TUTORIAL (`devlog-notes/2026-11-16_tutorial_prompt.md`, Bruno: "play tutorial first (Recommended) yes/no"): until
  `Systems/TutorialRecord` is set (the end of the tutorial, PlayerPrefs `tutorial_done`; batch runs use `batch_tutorial_done` and never ask), START
  asks; YES plays the tutorial and then starts the game. NOT COMPILED, NOT RUN.
- 2026-11-16, THE CROSSING IN THREE SHOTS (`devlog-notes/2026-11-16_crossing_shots.md`, Bruno: a close-up of the drop notice after the door
  opens, "then a side angle and front-facing towards the destination"): `Cam_H5_drop` (zone after `hold_airlock_open`, `LockedDoor.openedFlag`,
  `ExtraCamera(..., zoneFlag)`), `Cam_HT_side` (in the hall, the rails on Ignore Raycast, `RoomSight` skips the gap check of a camera outside its
  room), `Cam_H6_front`. The tube's doorways skip the exit rule (`Door.ExitShot`, `Room.Exit.noShot`). NOT COMPILED, NOT RUN.
- 2026-11-16, THE SURF IS PLAIN PHYSICS (`devlog-notes/2026-11-16_surf_plain_physics.md`, Bruno: "no special treatment on the gurney"; his picks
  "mouse moves it", "hold stays put"): a held prop keeps its place in the world (`TelekinesisLift` anchor; the mouse and the wheel move it), she walks
  onto it, and a moving prop under her feet carries her (`TankController.PlatformDelta`). `TryBoard`, `TryRide` and `Handover` are gone; `Rideable`
  is only the travel marker now. Three old ride tests are on `Ignore`. NOT COMPILED, NOT RUN. The gurney lines above (TryBoard, the ride) are history.
- 2026-11-16, RESTART AND THE HOLD (`devlog-notes/2026-11-16_hold_checkpoint_softlock_restart.md`): Restart and Retry read "Restart from latest
  checkpoint" and load only checkpoints; the hidden room save (`SaveSystem.OnRoomChanged`) is gone, so with none the demo starts over. A checkpoint
  at the H6 EXTEND console (by `hold_tube_out`). The softlock plays a cutscene (PLACEHOLDER), then the gurney is back and she stands in the airlock
  (`LostProp`; no death). The theater's table and gurney swapped; a held prop she stands on stays under the room's ceiling
  (`TelekinesisLift.HighestHeight`). `TankController.StickToProp`, off, for his playtest. NOT COMPILED, NOT RUN.
- 2026-11-16, THE LOCK IS THE AIM OF A THROW (same note as the surf, Bruno: "as consistent as possible"): while she holds a thing the lock leaves it
  for the nearest enemy (`LockOnController.AimAwayFromHeld`, `IsHeld`), Tab and the wheel click reach only enemies, and a throw goes to the locked
  enemy; with no lock, the 25-degree cone of her facing, else straight ahead. NOT COMPILED, NOT RUN.
- 2026-11-16, A ROOM'S FIGHT STAYS IN ITS ROOM (`devlog-notes/2026-11-16_concourse_crowd.md`, Bruno: "10+ enemies" in G2, "enemies from the foyer are
  coming in"): a soldier hears an alert, a shot or a power hit in his own room only (`SoldierBrain`, `Room.Same`; it was `Room.Hear`, next door too).
  He still chases her when he sees her. NOT COMPILED, NOT RUN.
- 2026-11-16, night, THE 180 RULE OVER THE DEMO (`devlog-notes/2026-11-16_rule_180.md`, Bruno: "check the entire demo for 180 violations, and
  add that as a rule for future camera additions"): `Automation/ScreenDirection` (the cuts on a 0.5 m grid of every floor and doorway; a flip:
  her walk is at least half sideways on both screens, right on one and left on the other). `DemoWorld.ScreenDirections` repairs the cell cameras
  in `BuildAll` (`DemoRoom.Repose`, else `DemoRoom.Split`; never a lost floor point, exit or doorway frame); a camera placed by hand must pass by
  itself (`[Rule180] left:` in the build log). `DemoTests.NoCut_FlipsHerScreenDirection_AndNoCameraMoves` (and no camera turns but `Cam_B1_eye`).
  The first check: 69 pairs flip; now 0, 209 cameras. G18 has `Cam_G18_bay_north`. The coverage check skips points within her radius (0.3 m)
  of a solid; the tube HT is `Room.open` (no gap check). The flip share 0.5 is PROPOSED.
- 2026-11-16, night, the full suite (`devlog-notes/2026-11-16_night_suite_faults.md`): the human shield counted the figure a gun
  aims at (a dominated man never fired at his colleagues): `HumanShield.Covering` skips the target. Three tests follow the lock
  that leaves a held thing. PlayMode 536 (4 on `Ignore`), 25 bots: all pass after the fix (the changed classes run again).
- 2026-11-16, FIVE CORRECTIONS (`devlog-notes/2026-11-16_five_corrections.md`): THE DEATH SCREEN is full screen, after the
  Arkham games: the killer's catalog model alone (`UI/DeathStage`, layer 29, 2000 m under the world, a footlight from the
  floor, rims, a grey glow, a low camera), his line, the hint, then the reload of the latest checkpoint by itself; E skips
  (`GameManager.AllowsAction` lets Interact pass in the game over), Escape opens a small menu. URP DROPS A RENDERING LAYER
  WITH NO NAME (only "Default" has one): a light on another layer reaches nothing (`Darkness.DarkLayer` 2 too, NOT FIXED).
  No lines under a scan (`SubtitleUI`), Options > Display > Interaction Hints (on), a stun cuts the figure's line
  (`Bark.Silence`, `Voice.Stop`; the gun's own drops use `DummyShooter.DropAim`). THE SECURITY CARD replaces the airlock and
  stair cards: code silver rotates the codes (`CodeRotation.rotateOnFlag`, no PA), Lucy says it at the first refusal
  (`LockedDoor.rotatedLine`, PLACEHOLDER), the ward sister's key opens W13 (`office_key`), the terminal enrols the card.
  NOT RUN: the build of the demo and the tests (Bruno's manual test). Numbers PROPOSED.
- 2026-11-16, THE GREYBOX IS DONE (Bruno: "we've enough to actually start bvuilding the actual level"; "we'll start removing
  placeholder gfx, sfx et al from this point on"): the backup is the git tag `greybox-2026-11-16`. His pick: the real level
  is a NEW scene beside `Demo.unity` (`Scenes/Act1/Act1.unity`, PROPOSED), with the same room ids. `Demo.unity` stays with
  its tests and bots. The names and folders for the asset agents: `~/MEGA/glorified/production/ASSET_NAMES.md`. The dark
  room's layer: `Editor/RenderingLayerNames` names rendering layer 1 "Dark"; monitors use `Darkness.LightOnlyTheDark`.
- 2026-11-16, THE T49 MODELS (`devlog-notes/2026-11-16_lucy_t49.md`, rounds 175 and 178): `lucy_bare` (the body and the T27
  Crown `crown_t27` with its own material), `guard`, `patient` and `nurse` are the T49 models (2048 maps). `tools/characters.sh`
  reads a one-file class from `ONE_FILE` and carries one map set for each mesh (`characters_basecolor.py --maps`:
  `<class>_basecolor|_normal|_ms`, a part as `<class>_<node>_*`); a T19 class keeps the base colour only.
  `CreateCharacterAssets`: a map set gives a material with the normal map and the smoothness from the map, a part gets its
  own material, every prefab carries its character layer (Player or Enemy: a new mesh node had no layer override in the
  scenes), `CharacterImportSettings.RefreshStaleAvatar` maps the Humanoid again after a model swap. Bot
  `play Tutorial Main_Menu lucy 300` (`LucyModelPlaythrough`). The foot slide: closed by round 179, see the next item.
- 2026-11-16, T49 BATCHES 2 AND 3 AND THE CLIP PACE (`devlog-notes/2026-11-16_t49_batches_2_3.md`, rounds 179 and 181):
  `lucy_guard` (the body and the T27 Crown), `lodge_staff` (NIGHT MANAGER, G19) and `toll_guard` (TOLL GUARD, R3, replaces
  the navy guard), then `labworker` (the suit keeps its baked gloss), `soldier`, `fireman` and `power_armour` (round 183,
  2.90 m, the white plates keep their gloss) are T49 models: all eleven classes. "Speed up the clips": `characters_clips.py` writes `ground` (the planted toe against the
  hips), and `CreateCharacterAssets.ApplyPace` plays the walk and the run of each T49 controller at the game speed /
  (`ground` x height): Lucy at the TankController speeds (walk x1.38), the figures at the Invector AI speeds
  (`ClassPace`, 2.0 and 3.0 m/s). AFTER A MODEL SWAP: `InvectorEnemyFactory.BuildT49EnemyPrefabs` (an old enemy prefab
  keeps the old mesh; `Resources/Enemies/` is not in git). The AI body plays the vendor animator, not the class clips.
  Bot `play Tutorial Main_Menu lucy 600`: every T49 class on a treadmill. Round 185: the armour is rigged again straight
  (`renders/tests/T49_characters/power_armour_rerig/power_armour_t49_game.glb`, 8,974), so `CharacterImportSettings.TurnedRigs`
  is empty; `CharacterImportSettings.Lifts` lifts its clips (-0.01: the idle stood 4.2 cm in the floor, now 2.4). THE PACE
  FROM THE BOT (round 185, Bruno: "From the bot reading"): `ApplyPace` takes the speed of the feet in play at x1 from
  `Assets/_Game/Characters/pace_from_bot.json` (`tools/characters_pace.py <lucy run> ...` adds the bot's treadmill readings
  as samples; then `BuildAll`, then a new bot run). The treadmill windows hold whole cycles. The soldier's helmet fin is flat (round 183 file). THE
  LONG-GUN SUPPORT HAND: the T49 soldier's left arm (0.498 m, the T19 one 0.527 m) stopped 7.2 cm short of the gas
  launcher's grip; `EnemyGun.Protract` turns the left clavicle forward (at most 20 degrees, only when the straight arm is
  short). The bot `holds` logs the arm, the reach, the shoulder turn and the pump.
  Round 184: the `guard` class is the new T49 guard (`renders/tests/T49_characters/guard_t27/guard_t49_game.glb`, 8,999).
- 2026-11-17, THE T53 MAPS (`devlog-notes/2026-11-17_t53_maps.md`, round 215, Bruno: "import all 11"): every class takes
  `renders/tests/T53_texture_refine/<class>/<class>_t53_game.glb` (`tools/characters.sh` `ONE_FILE`): new 2048 maps and UVs, the
  same rig, clips and pace. `characters_basecolor.py --maps` writes one map set for each MATERIAL (the body `<class>`, a
  part on one mesh `<class>_<node>`, a material on more meshes `<class>_<material>`) and `Models/<class>.parts.json` (node
  to stem); `CreateCharacterAssets.BuildPrefab` reads it. A material with no metal-rough map gets a flat `_ms` from its
  factors; no normal map stays none. An RGBA base colour (glTF MASK or BLEND: the nurse's `chest_patch`, the armour's
  `waist_gear`) is a decal: alpha clip 0.5, both faces, the alpha-test queue (`CharacterImportSettings.HasAlpha`,
  `CutoutAlpha`). The soldier: body `guard_game` (8,866) and the S10 gas mask (`eyepiece_rim_*`, `eyepiece_lens_*`,
  `mask_filter`, `mask_valve`, `mask_speech_disc`, 100 % on the head; materials `soldier_eyepiece_rim`,
  `soldier_eyepiece_lens`, `soldier_mask_fittings`). Lucy's Crown: the same files as T49. Then `BuildAll`,
  `BuildT49EnemyPrefabs` (17), restore the scenes.
- 2026-11-17, THE STALE AVATARS AND THE INVECTOR HOLDS (`devlog-notes/2026-11-17_stale_avatar_neck.md`,
  `2026-11-17_invector_holds.md`). The guard's "REAL thin neck": a new FBX under the old node names kept the old
  reference pose; `AvatarIsStale` now compares the reference positions too (more than 1 %), `BuildAll` maps a stale
  avatar again. OPTION B (Bruno: "Yes, build B"): in the aim, Invector's upper-body clip sets the arms, the gun sits in the
  right hand by Invector's grip (`HoldOffsets`, `Resources/Characters/hold_offsets.asset`, measured on the vBot by
  `HoldCalibration.Build`), the chest turns so the barrel follows the aim point, `vIKSolver` puts the left hand on
  `leftHandIK`. The low ready stays procedural with the same grip; a one-hand gun's left hand goes to the shield or down.
  The knife: the blade along the forearm, the handle in the palm. AFTER A MODEL SWAP OR A NEW ARMED CLASS: run
  `HoldCalibration.Build` (add the class to `HoldCalibration.Holds`), then the bot `play AiTest Main_Menu holds 600`
  (every armed kind in a lineup, shots `holds_<n>_<kind>_{rest,aim}_*`). Tune a class in the asset's tune fields.
  THE SHIELD AND THE KNIFE (`devlog-notes/2026-11-17_shield_and_knife.md`, Bruno: "Yes, fix them first"): the shield
  rides the left forearm (`EnemyShield.HoldOn`: the handle at the wrist, the cuff on the forearm, its frame from its
  mesh; `vIKSolver` carries the arm), in rest, walk, aim and the strike. The knife takes Invector's one-hand sword
  poses on the class's rig (`HoldOffsets` upper body 0: rest, wind-up, thrust) and the sword's grip; the knife model's
  `grip` and `muzzle` points drive it, so a stock knife drops in. The bot `holds` also walks and strikes the shield and
  knife kinds and checks nothing cuts the body or crosses the face (`Clear`).
- 2026-11-17, THE T51 STOCK WEAPONS (`devlog-notes/2026-11-17_stock_weapons_shield_strike.md`, Bruno: "stock shield and
  scalpel first", "import the guns", "both hands need to go lower"): `tools/weapons_stock.sh` (the stock-prop Blender
  step plus the hold points) -> `Assets/_Game/Art/Shared/Weapons/<thing>/PF_Weapon_<thing>.prefab`, the root at the grip,
  the children `grip`, `muzzle`, `support`, `forearm` (`StockWeapons.BuildAll`, credits in that folder's CREDITS.md).
  `InvectorEnemyFactory.StockGun` keeps the vendor gun's root (the Handler: `hold_offsets.asset` still fits), removes the
  vendor meshes, and moves the vendor muzzle, flash and `leftHandIK` to the stock points; `StockKnife` (the scalpel, NoAI:
  numbers only), `StockShield`. The power armour keeps the vendor guns. A grip or support point sits half a T49 glove
  (5 to 6 cm) under the middle of what the hand holds (`HoldsPlaythrough.Fists` measures the gloves). THE SHIELD rides the
  real cuff: the forearm from the elbow through the cuff to the handle (`EnemyShield.CuffLine`, `RestElbowLine`, the
  strap turned back 20/25 degrees, PROPOSED). THE STRIKE CHECK samples every frame of the wind-up and the swing (one
  frame-time-dependent sample passed or failed by chance: no commit caused the 14:52 fail). No vendor punch behind a
  shield or with the knife (it turned his chest 70 degrees into the shield and the face). AFTER A NEW WEAPON MODEL: its
  points in `tools/weapons_stock.json`, `tools/weapons_stock.sh`, `BuildT49EnemyPrefabs`, restore
  `Assets/_Game/AI/FSM_GB_Soldier.asset` (regenerated), then the bot `holds`.
- 2026-11-18, night, OUR OWN FINGER GRIP (`devlog-notes/2026-11-18_own_finger_grip.md`, Bruno: "yes, let's build our own
  grip", "do this process with the other firearms"): the vBot has no finger bones, so its `Handler` is no grip to copy
  (`HoldBaseline.Render` shows it). `HoldCalibration` now finds a grip for each stock gun (`HoldOffsets.Entry.weapon`):
  the gun from the fingers (`FingerGrip`, the points in `Shapes`), the hand turn at the wrist (`handEuler`), the fingers
  round the real mesh (`FingerPose`, `GunField`, `gripFingers`). `EnemyGun.StraightenWrist` brings the arm in line (20
  degrees of bend at most, the wrist moves 10 cm at most). The left hand under the fore-end of the rifle, shotgun and
  grenade launcher (`SupportGrip`, `leftOffset`, `leftFingers`). The power armour keeps the vBot grip. OPEN: the gas
  launcher's left hand; the shield soldier aims behind himself under CROSSFIRE (the default 150 % preset).
- 2026-11-24, THE ARMS ON THE GUNS (`devlog-notes/2026-11-24_arm_holds.md`, Bruno: "one of his arms twisted into a weird
  shape", "the hands are clearly not holding the gun"): the low ready, the aim and the strike of each gun come from a
  search on the figure (`EnemyGun.RunFit`, `EnemyGunFit.cs`, editor only; the numbers in `hold_offsets.asset`: `rest*`,
  `aim*`, `strikeUp`, `strikeDown`). `RestArms` / `AimArms` / `StrikePose` play them; a one-hand pistol's low ready is the
  aim arm lowered (`LowerGun`). `ArmTwist` spreads the hand's roll on the forearm (no twist bones). The shield sits 5 cm
  ahead of the wrist (`EnemyShield.HandAt`). The bot `holds` checks both arms at rest, walk, aim, raised and strike
  (`Arms`). AFTER A NEW GUN, MODEL OR HAND FIT, after `HoldCalibration.Build`: the bot with `GB_HOLD_FIT=1`
  (`GB_BATCH_TIMEOUT=3000 GB_HOLD_FIT=1 tools/unity.sh play AiTest Main_Menu holds 2400`), then without it. This replaces
  the shoulder pocket low ready of 2026-11-17.
  EVERY power armour holds the pod gun (the launcher kind too, it fires from it); the bot checks the firearm of each kind.
  `InvectorEnemyFactory.BuildEnemyPrefabs -gbKinds a,b` builds some kinds only (then restore `FSM_GB_Soldier.asset`).
  `ChokeHold` takes the root's scale: a lifted body hangs about 0.4 m higher than from 2026-11-20 to then (the hostage test).
- 2026-11-18, THE T55 HANDS (`devlog-notes/2026-11-18_t55_hands_fingers.md`, Bruno: "New hands first", "Yes, rig them"):
  the soldier, guard, toll guard, lab worker, power armour and fireman wear new 3D Studio gloves with 15 finger bones a
  hand (mixamo names: Unity maps 52 Humanoid bones, so Invector's clips curl the fingers). `tools/characters_hands.py`:
  `--setup` (the class without its old gloves, the new gloves as plain objects) for Bruno's fit by hand in
  `~/MEGA/glorified/renders/tests/T55_hands/manual/`, then `--from` (the rig as he placed them; the file opens on idle, so a
  glove moves from the posed hand to the rest hand). `tools/characters.sh` reads `renders/tests/T55_hands/classes/`.
  `EnemyGun.FindHandFrame` reads the hand frame from the finger bones when they exist. The pistol is the vendor size,
  0.267 m. AFTER A NEW HAND FIT: `--from`, `tools/characters.sh`,
  `CreateCharacterAssets.BuildAll`, `HoldCalibration.Build`, `BuildT49EnemyPrefabs`, the bot `holds`.
- 2026-11-06, day, MK AS AMMUNITION (`devlog-notes/2026-11-06_mk_ammo_short_death_search.md`, Bruno: "that basically makes mk an ammo counter and the pills clips"): one MK bar for each power
  (`PsychicStats.Mk(kind)`; `Nalcon` reads the selected bar; only that bar shows on the HUD), no recharge, one capsule for each power (`DrugType.Nalcon`, `NalconFire`, `NalconLift`). Every point of MK spent fills
  SHORT (`ShortPerMkPoint`). A short can kill her (killer id `short`, its own death screen row); a second wind saves her and ends the short. SCARCITY and DEEP WELL change the cost. `FireTeam`: suppression
  (`DummyShooter.SuppressPoint`, 1.5 s with no line), the team knows only what it saw (`LastSeen`), the search in pairs (`Phase.Search`, 8 s). `Story/TeamReinforcement.cs`: the four of G2 dead and sector C released = a
  second fireteam of four after 20 s. Bot `play Demo Main_Menu team 300`. Numbers PROPOSED.

- 2026-11-06, afternoon and evening (`devlog-notes/2026-11-06_autofire_inventory_carry_edgar.md`, `2026-11-06_coda.md`): a full circle fires by itself, the defend key cancels a charge. The inventory has three lists (W S scroll, A D change the list, S no longer closes). THE MOUSE CARRY: mk_orzabal, hold the defend key to lift a prop, the mouse moves it, the wheel raises it, a release drops it, no MK (`TelekinesisLift.SteerBy`, `PropAssets.Box`, `PressurePlate`, PHYSICS TEST). MK_EDGAR: key 4, a full circle only, 75 MK, 6 m, the target kneels (`KneelPose`), civilians and puzzle figures at full HP, guards need damage, bosses never (`Enemy/Domination.cs`, `Dominated`, `SentSwitch`, EDGAR TEST, flag `mk_edgar_unlocked`); before the flag the capsule is UNKNOWN CAPSULE. A short that takes the second wind goes on with no more HP loss. The TUTORIAL is grey boxes with no bake, 34 steps, an annex. G16 has a gap a crate fills (`PitReturn`). THE CODA (`Editor/Demo/DemoCoda.cs`): X1, R1, R2, R3 on the map floor THE ROAD, the title at its end. This demo is not the final demo. Devlog brief: `~/MEGA/glorified/devlog/ep07/BRIEF.md`. Numbers PROPOSED.

- 2026-11-06, night (`devlog-notes/2026-11-06_last_hit_and_the_physics_step.md`, Bruno: "any hit that would kill the player will first degrade them to 1 hp"): a lethal hit from above 1 HP leaves her at 1 HP with 0.5 s of invulnerability (`Health.LastHpInvulnerableSeconds`), the next one takes the second wind or kills her; `Health.Kill()` goes past the rule. The gas smoke is white. A STOP WRITES ONLY THE TIME SCALE: `Time.fixedDeltaTime = 0` threw a landing body 149 m up; never write it. OPEN: `TheFireteam_Bounds` failed in 1 run of 9 (37 % against 35 %, cause not proved). FOR LATER (his annotations, in the design): firemen with CO2 grenades, the computer room with halon (G17).
- 2026-11-06, night, the pistol hold (same note, Bruno: "the scientist with the gun is holding the weapon wrong"): `EnemyGun.PistolHold` (the forearm along the barrel, a low ready at rest, a lab worker's left hand under the grip; every pistol). AFTER A MODEL SWAP: run the `holds` bot in AI TEST and LAB TEST, and `ArmedCivilianTests`; a rig with finger bones needs a finger curl (none exists). FOR LATER (Bruno): power armour loadouts, "some power armor troopers carry a minigun, others a laser gun, others a rocket; all of them can lob rockets".
- 2026-11-06, night, the baked guard (same note): `T27BakedCharacters.RehearseSwap` runs the enemy tests on `t27_guard`. Its bind pose faces away from the root, so `HumanoidRagdoll.BodyFront` and `EnemyGun.FindHandFrame` read the facing from the skeleton. AFTER A MODEL SWAP: read `[RagdollTests] the worst knee` in the log; `TheKnees` stops at the first bad knee.

- 2026-11-11, THE ARKHAM KNIGHT LOOK TEST, T38 (`devlog-notes/2026-11-11_arkham_look.md`, a TEST): `ArkhamLook.unity` and `ArkhamLookBright.unity` (copies of the T26 rooms, `ArkhamLookSetup.Build`), profile AK = B-game + eight switches (`ArkhamDirector`, F3), the Shader Graph sample rain floor (`tools/ak_import_weather.py`; `Assets/Samples/` stays out of git), a LUT fitted to the reference numbers (`tools/ak_lut.py`). Bots `record ArkhamLook Main_Menu arkham 1500` and `play ArkhamLook Main_Menu arkham_time 600`. Never put an Arkham Knight picture in this repo. Run 2 (Bruno: "Fix the 4 faults"): the accents on rendering layer 4 (never the walls), a thin warm rim, no lift in the exposure (the LUT has a highlight curve and guards). SINCE T38 THE RECORDER DRAWS THE HUD AFTER THE POST-PROCESSING (`FrameRecorder.SaveWithHud`: the HUD canvases through their own camera, composited on black and white), as the game does: clips of every bot changed, the HUD no longer takes the grade. A script-made URP Lit material with emission needs `BakedEmissive`, or URP drops `_EMISSION` on a later import. OPEN for Bruno: which switches, which rooms.
- 2026-11-18, the Machina Ex Deus cabinet (`devlog-notes/2026-11-18_machina_cabinet.md`): `Prefabs/Props/PF_Machina_cabinet.prefab` (`ArcadeCabinetSetup.Build`) is the stock cabinet P84a with the T56 attract loop on its CRT. Interact shows the loop full screen with the world stopped (`ArcadeCabinet`). A level places the prefab and turns it about up only. Her words after the view (`afterText`) wait on the writers.
- 2026-11-18, THE CHOKE (round 283, `devlog-notes/2026-11-18_orzabal_choke.md`): a body that mk_orzabal holds no longer hangs limp. `ChokeHold` (added by `EnemyRagdoll.Awake` on every humanoid ragdoll) poses it upright, facing her, a hand at the throat, the legs kicking: procedural, 12 variants from a shuffled bag plus random beats of the arms. A gun or shield hand hangs. All bones kinematic with colliders while it chokes; `IRagdollBody.LoosenHold` makes it limp when the throw starts. Bot `record AiTest Main_Menu choke 300`. A choked enemy keeps his gun (round 284, CANON: "Keep the gun").
- 2026-11-21, LUCY'S HEAVY ARMOUR (rounds 368 and 369, `devlog-notes/2026-11-21_heavy_armour_import_rig.md`; Bruno: "then
  import it into the unity project", "rig it next, with lucy's animations"): `Characters/Prefabs/heavy_armour.prefab`
  (2.71 m, 23,380 triangles: base 13,172, pack 996, 21 slabs) from `tools/heavy_armour.sh` (Blender:
  `heavy_armour_blender.py` bakes the T63 file the T27 way, `heavy_armour_rig.py` gives it Lucy's 23 bones as RIGID
  PIECES; Unity: `HeavyArmourAssets.BuildAndShots`). Its own folder `Characters/HeavyArmour/` (not `Models/`: no clips),
  its own Humanoid with Lucy's map (`MapLikeLucy`: Unity's own map took the visor slab for an eye), Lucy's
  `lucy_bare.controller`. Each slab and the pack are children of a bone (`heavy_armour.rig.json`), the fall-off order is
  `heavy_armour.slabs.json` (slab_15 to slab_21 are Bruno's copies, PROPOSED). `CreateCharacterAssets.BuildAll` calls
  `HeavyArmourAssets.Build` at its end (a new Lucy controller). NO GAMEPLAY HOOK: no catalog row, no outfit, no scene.
  Tests `HeavyArmourImportTests`; proof `HeavyArmourAssets.AnimShots` (renders/tests/T63_heavy_armour/unity_import/shots/).
  A BATCH EDIT-MODE RENDER DOES NOT SKIN AGAIN: set `forceMatrixRecalculationPerRender`, or the body stays at rest while
  its bone children move.
- 2026-11-21, THE HEAVY ARMOUR RIG FIXES (round 374, `devlog-notes/2026-11-21_heavy_armour_rig_fixes_r374.md`; Bruno: "do
  the fixes and test them. run no bake probes"): the suit plays its OWN controller copy `HeavyArmour/heavy_armour.controller`
  (Build copies `lucy_bare.controller`, `LeanClips` puts half-pitch copies of her walk and run in it, `TunePace` sets the
  pace with the least foot slide); its avatar keeps `LeanScale` 0.4 of her spine and nod range; the shoulder caps ride the
  clavicles; the bakes are dilated; the base atlas is pieces by axis (`tools/heavy_armour_uv_report.py`). Measures:
  `HeavyArmourMeasure.Report -gbTag <tag>`. Lucy's model, clips and controller do not change.
- 2026-11-25, T64, THE COMBAT SPECTACLE (`devlog-notes/2026-11-25_t64_combat_spectacle.md`; Bruno: plaster and chunks off the
  walls and columns, imported props that break, over-the-top flash, smoke and gun sound, blood that does not fade, mk_warspite
  hits both sides; The Matrix and F.E.A.R.): all of it is `Scripts/Spectacle/` behind `SpectacleFx.Enabled` (the bots shoot
  "now" with it off). No scene rebuild: `PropBreakables.Install` wraps the imported props of a listed type into Breakables at
  each scene load (model beside or under its box; a prop she can lift gets `PropShatter`, on the prop itself; the left-out
  types and why are in `PropBreakables.LeftOut`). Pooled emitters
  (`SpectacleRig`, hard caps), pocks and five-stage plaster tears with depth that stay (`WallDamage`, `TearMesh`; the collider
  never changes), the flame and the barrel smoke (`GunSmoke` from `EnemyGun.OnFired`; the vendor flash is off while it is on),
  the side wave (`WaveSides` from `PsychicPowers.PressureWave`), wall blood as `FloorStains` (cap 1500). The gun clips:
  `tools/spectacle_sfx.sh` (no sine, the attack in the mids; `tools/spectacle_sfx_bands.py` measures) into
  `Resources/Spectacle/Heavy/` (pistol and rifle LOCKED by Bruno; imported with Normalize off, PCM: `SpectacleAudioImport`);
  the rocket plays the Invector RPG takes, the grenade launcher its T50 takes (OPEN, no take pleased Bruno). Tests `SpectacleTests` (COVER TEST), bots `play CoverTest Main_Menu spectacle 900` and
  `play Act1 Main_Menu spectacle_act1 1500`; sheets `tools/spectacle_sheets.sh`; stills `~/MEGA/glorified/renders/tests/T64_spectacle/`.
  Round 2 (Bruno's answers, same night): the haze is capped (2 puffs a 2 m cell) and gone 40 to 60 s after the last shot;
  every wall and column tears (`WallDamage.Tearable`: not glass, wood, boards, cloth, frames, fixtures) and no tear covers a
  sign or a note (`Attachments`); the heavy props break too, health by size (`PropBreakables.Heavy`, exceptions in
  `LeftOut`); a note on a prop falls with it; wall blood 4 times bigger, lit. Numbers PROPOSED. A broken prop opens the
  NavMesh (2026-11-26, `Editor/Act1/Act1NavProps`: the breakable props carve their hole while they stand; `NavPropTests`).
- 2026-11-27, T72, THE HONEYCOMB WINDOW OF THE DINING HALL (`devlog-notes/2026-11-27_t72_dining_window.md`; Bruno: "it has a honeycomb
  viewing window that it Is not implemented"): `Editor/Act1/Act1DiningWindow.cs` (`Build` at the end of `Act1Rooms399.G18`; `Run
  -gbSave 1` applies it to the saved Act1.unity, safe to run again, then run the G18 sight bake). The south wall of G18 east of the kitchen
  (every hall camera looks south or west): concrete hexagons onto a walled garden at blue hour, six brass up-lights, a planter. A GARDEN
  BEHIND GLASS SHOWS ITS OWN LIGHT (emission): URP keeps only the extra lights nearest the camera. A LIT GLASS PANE IN A ROOM OF MANY LAMPS
  VEILS WHAT IS BEHIND IT: the pane is URP Unlit at 7 % (`M_G18_window_glass`). Not on the window helper of round 492 yet.
- 2026-12-01, round 557, THE GOD CHEAT AND THE SOLDIER SPIN (`devlog-notes/2026-12-01_god_cheat_soldier_spin.md`, Bruno: "the animations after
  they fire make the soldiers twist and turn around themselves"; "i'll need some invincibilty cheat"): Shift+F4 toggles the god cheat
  (`Health.PlayerGod`, in `IsInvulnerable`; GOD on the status line; F4 still kills). The spin bot (`play Act1 Main_Menu spin 1200`,
  `Automation/SpinMeter`) measured up to 2,929 deg/s and 146 degrees of chest twist after a shot. Fixes: `InvectorEnemyBody.TurnBody`
  turns the body in free locomotion (300 deg/s, 2,400 deg/s2; the vendor Lerp is off, `GB_TURN_GUARD=0` restores it); the brain moves
  on after the gun's follow-through (`GunRaised`); `EnemyGun.AimAlign` yaws to her bearing from the root (45 degrees in all a frame)
  and pitches about the barrel's side. Guard: `SoldierSpinTests`. OPEN: the pivot on planted feet (aim 240 deg/s, walk start 300).
- 2026-12-04, THE AIRLOCK SIGNS, THE CARD READERS, UNLIT PICKUPS (`devlog-notes/2026-12-04_hold_signs_readers_pickups.md`, Bruno: "the
  placards near the hold are behind/below the glass", "make the signs bigger", "the 100ft drop placard is also behind the glass", "have card
  reader accept card", "card readers final object", "the interactable objects should have no lighting, just like the physics objects"):
  `Editor/Act1/Act1HoldFixes.cs` (`World` in the build after `Act1PlayFixes.World`; `Patch` for the saved scenes). SECURITY CARD REQUIRED and
  SEALED ride the H5 glass door (`Door_HT/Leaf/Leaf_Signs/Gate_Door_Shut`, SEALED under `Gate_Lockdown_Door`), inside the ring's opening;
  `Gate_Door_Shut` hides them when `hold_airlock_open` is up (the open leaf leaves them in the air). The tube warning is on the north glass
  panel. All are whole in `Cam_H5_00`. The floor sign `Sign_Gap` lies 2 mm on `Glass_Floor`, and the `Floor_Frame_` bars
  stop at its edges. The airlock door's reach is its reader (`LockedDoor.point`, range 1.4, the new `LockedDoor.priority` 2: the gurney
  took the key). Every card reader is the stock `door_keypad` with an LED (`<reader>_Model`, `<reader>_Led`; the box keeps its collider);
  `LockedDoor` colours any reader, red then green. Every pickup material is URP Unlit, as the crates (`Act1Logs.PickupMaterial`,
  `Act1HoldFixes.UnlitPickups`); screens and text stay. Tests: `Act1HoldFixesTests`, `EditMode/Act1SignTests`.
  The round door (same note, Bruno: "final object for the placeholder red alarm + vertical struts", "the edge of the wall has this
  black material", "why is there a seam on this part of the tube?"): two stock `warning_beacon` (P112a) on brackets on the side walls
  ("move them to the side walls") replace `Lockdown_Lamp`; `Gate_Lockdown/Beacon_*_On` lights a lamp and turns a red spot (`Spinner`). `Wall_W_Round` (a round hole, radius
  1.40) fills the ring's square; the old `Wall_W_*` boxes keep their colliders with renderers off, and the lintel and edge posts are
  off. The leaf is a disc (`H5_Door_Leaf_Round`, no casings); it slides 2.96 m into `Door_HT_Pocket` outside the cell.
  `Act1Details.TorusNormals` gives every torus mesh its normals from its shape: the copied first column made a seam.
- 2026-12-07, ROUNDS 633 AND 634, THE SECURITY CARD IS WITH THE NURSE OF THE H4 BOOTH (Bruno: the short usually killed the scientist
  with the card). `DemoHold.H4`: the nurse carries the card (`drop`, `giveAfterFlag` = `hold_c11`, the scan C11 on her); the runner of H2
  keeps his run, cower and lines, nothing more. The scan C11 on her and on the H5 reader has one caption (`DemoHold.C11Text`, the clip
  is not made: round 592). Round 634 (CANON, no hatch): `CarrierTalk.askSide` (`EnemySpawn.askSide`) = `Booth_Glass_W`, so the Ask
  reaches her only from inside the booth, after the alarm opened its door (the fire on the drapes); the fire on her kills her and she
  drops the card in the booth (2 full circles kill her). Round 637 (CANON): the scan reaches her through the
  closed glass from the Theater side (`EnemySpawn.scanRange`, `DemoHold.NurseScanRange` 2.2 m on her scan only; at the glass she is 1.65 m away). Her deny and give lines: `h2_deny_card` / `h2_give_card`, her own rows of
  barks.csv (round 638, CANON; the runner's rows stand in only when a nurse row is missing). Saved scenes: `tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Round633.Patch`. Tests: `HoldTests`
  (`TheCard_TheNurseHasIt_...`, `TheCard_FireOnTheNurse_...`).
- 2026-12-09, ROUND 672, THE STAND-IN SURFACES (Bruno: "Yes, go ahead"): three new T52 ceilings (N28 to N30, Nano Banana Pro, maps in
  `renders/tests/T52_level_textures/maps/`, copied by `tools/shared_surfaces.py`): `chapel_ceiling` (G4, black granite coffers, 3.6 m),
  `ceiling_tile_dark` (G9, 2.4 m), `server_ceiling` (G9b, 2.4 m), in `SharedSurfaces.All` and `Act1Art.Tiles`, set in `Act1Art.LookOf`. The 16
  other stand-ins of the manifest are the picks (comments only). G4 keeps the light well of round 399 (white rim, lit disc); no lamp change
  (round 655 OPEN). Saved scenes: `tools/unity.sh exec GlorifiedBody.Editor.Act1.Act1Round672.Patch` (the material and tile size of
  `[Surfaces]/Face_Ceiling`, safe to run again); edit renders of the ceilings: `Act1Round672.Stills` (no game camera of G4 shows its
  ceiling). Proof: `renders/game/act1_slice/r672_ceilings/`.
- 2026-12-10, ROUND 713, THE HYBRID FIGHT MUSIC (T80 J1 b, the play rules of round 675; `devlog-notes/2026-12-10_hybrid_fight_music.md`):
  `tools/hybrid_music_import.sh` copies the T80 cut (170 BPM) to `Resources/Audio/Music/_setpiece/W16/` (entry, fight_loop,
  fight_loop_muffled, end). `HybridFightMusic` goes on the W16 `ColdTrap` at each scene load (no scene edit) and plays it through
  `MusicDirector.SetPiece`: her wake starts the entry at once (`SetPieceMusic.StartNow`), the loop follows on its bar line, the set
  piece holds the music over the act 1 track and the violin; Lucy in W11 behind the jammed `FireDoor_W11_W16` hears the muffled twin
  of the loop (`MusicDirector.SetPieceMuffle`, same start, 0.4 s crossfade); her death plays the end on the next bar line; Lucy out of
  W11 and W16 fades it out; her return while the hybrid lives starts it again from the entry, muffled behind the jammed door (round
  714, `entry_muffled`). The set piece cancel now stops the cut track that faded out (a death in the first bar played it on).
  Proof: `HybridFightMusicTests`, `HybridFightMusicLevelTests` (PlayMode), `HybridMusicKitTests` (EditMode).
- 2026-12-18, ROUND 752, THE INTRO (`devlog-notes/2026-12-18_r752_intro.md`, stills `~/MEGA/glorified/renders/game/act1_slice/r752_intro/`):
  no nurse walk (`WakeTableau` deleted; the frame takes Interact at once; the booth nurse stays in H4; the Theater shows the end state:
  `Theater_Tray_Laid`, the Font turned, `Theater_Clipboard`). Stevens speaks in H3 when both guards die (`DemoHold.StevensSteps`, beat
  `H3_Stevens`, flag `demo_h3_stevens`): subtitles over play, no lock, his note at the end. The frame (`Act1Round752`): the board on her
  back, the head pads behind her helmet, three leather straps round her body (`Restraint_Body_Straps`, wrists, chest, hips), fitted to
  her idle; `UprightRestraint.placeHer` puts her root where they were fitted. Saved scenes: `tools/unity.sh exec
  GlorifiedBody.Editor.Act1.Act1Round752.Patch`. Proof: `Round752Tests`, `HoldTests`, the bot `wake`.
- 2026-12-18, ROUND 778, THE GREYBOX OF THE ACT 1 EXPANSION (`devlog-notes/2026-12-18_r778_wing_towers_greybox.md`, Bruno: "accepted,
  start greyboxing now"; stills `~/MEGA/glorified/renders/game/act1_slice/r778_wing_towers/`): `Editor/Act1/Act1Wing*.cs` (six files,
  one class; `Act1World.BuildAll` ends with `Act1Wing.World`; on the saved scenes `tools/unity.sh exec
  GlorifiedBody.Editor.Act1.Act1Wing.Patch -gbScene both -gbSave 1`, a run with no `-gbSave 1` is dry: routes, stills in
  `runs/stills/wing/`, a dump). THE WING on floor 1: P0 (the lobby behind `FireDoor_P0_G24`, the glass back door of the clinic, 4 m
  wide: at 2 m no camera passed the frame rule), P1 the corridor, P2, P3 (save), P4 (the executive on `P4_Bed`), P5, and W16 moved
  whole with a half turn to the west end of P1 (`FireDoor_P1_W16`, `HybridFightMusic.CorridorId` P1). The ward slice `Act1_Ward.unity` has no
  cold room now. The old place of W16 is a storage
  hall of W17 (a cage, the rolling shelves `Interaction/RailShelf`, PROPOSED). The old conference room is G25 THE OPEN OFFICES (CANON,
  round 788); the id G12 is the conference room on tower 1. THE TOPS stand far east (x 150..166, z -72..-20, y 52: E1, E5, G12, E2,
  E3, E4) and the records floor T2b at y 26; the lifts T1 and T2 in G13b and the fire stair are fades (`LiftRide`, with `cargo`: what
  stands in the car rides too; no NavMesh link). THE GATES: `Story/SquadFallen` (`act1_g18_fallen`) opens the wing and shows four
  soldiers (`act1_wing_open`); `Interaction/PalmReader` reads the executive within 1.8 m, alive or dead (`Interaction/BedRider` keeps
  him on the bed she carries), flag `act1_t1_palm`; `Interaction/DeskSafe` + `UI/SafeKeypadUI` (code 7349, the digits on the keys, the
  scan C14 on the mirror too dim to read: round 783) hold the DUTY KEY and L56, the beat `E3_Duty_Key` raises `demo_duty_key_taken`:
  T2 opens, four soldiers in G13b, two guards on E2 (they appear when she steps onto the bridge: `FlagGate.waitUnseen`). The hook of
  G19 is empty (the new L34). THE SECTOR C DOOR (round 785, Bruno: "yes, always four at the door"): `Story/DoorPost`
  `G5_Sector_C_Hold` keeps four soldiers at four spots in front of the U0 door in G5 after `sector_c_released` (a living man of the
  first G2 team goes to his spot, a new man fills a dead man's spot, nobody appears in her view, the first new man has the grenade
  launcher); `TeamReinforcement` stays in Demo.unity only. E4: three power armours; T2b: four guards; U0: `Boss/TunnelGrabbers` (fixed
  mouths, no NavMesh agent). Logs L50 to L67, scans C14 to C17 (audio logs show their brief). THE SIGN WORDS are round 788
  (`Act1Wing.Signs.cs`; rounds 789 and 790: the P4 name card, L58); a new plate takes the T59 look by `Act1Signs.DressNew` (rows for
  the wing in `Act1Signs.Rows`; E rooms are brass). THE CAMERAS: `Act1Wing.CameraMend` runs the camera rules on the new rooms in their
  place in the level, and the frame rule on G13b, G24 and U0 (`FrameOnlyRooms`), then the exit rule on a room with an exit out of view
  (`Act1Cameras.ExitsAndFrames`). A low camera of W16 keeps its pose: a point it does not frame goes to a standing camera by a
  small zone (`LowCameraSteps`). The patch ends with the sight lists of every camera (`Act1World.SightAll`). THE NAVMESH PROOF: `tools/unity.sh exec
  GlorifiedBody.Editor.Act1.Act1Wing.NavProof` writes `runs/stills/wing/nav_proof.tsv` and `.json`; `python3 -I
  tools/act1_wing_nav_plan.py <json> <folder>` draws the plans. Map floors THE TOWERS, THE RECORDS FLOOR (`Act1Wing.MapSpecs`).
  `Act1World.BakeProbes(scene, folder, only)` bakes the probes of some rooms (`Act1Wing.ColdProbe`). Tests `Act1WingTests` (8),
  `SectorDoorTests` (4); `DemoTests.TheFourDie_...` is on `Ignore` (round 785: the level has no `TeamReinforcement`). The level loads in 26 to 64 s in play on a busy PC: a level test waits 240 s. NOT RUN: a full `BuildAll`
  with the hook. Numbers PROPOSED.
- 2026-12-18, ROUNDS 791 AND 792, THE RAIN AND THE SIRENS BY ROOM (`devlog-notes/2026-12-18_outside_mix.md`, Bruno: "they sirens
  should be louder when on the entrance, the rain louder when on the skybridge. so the sound effects need to be separate so volume
  mixing can be done smoothly"): `Audio/OutsideMix` (one object under "[GameAudio]", no scene change) has three 2D loops on the SFX
  channel (`rain_glass_loop`, `rain_wall_loop`, `sirens_far_loop`) and fades each to the level of her room in 2 s of real time
  (`RoomTracker.OnChanged`). The levels are data: `Resources/Audio/outside_mix.asset` (`OutsideMixTable`; `tools/unity.sh exec
  GlorifiedBody.Editor.OutsideMixSetup.Build` adds missing rows and keeps the others, `-gbReset 1` writes all again). A room with no
  row is silent. Each layer plays at volume 1 (the T91 loops come at -20 LUFS), so the number of a room alone is the mix. The sirens wait until she is or was on floor 1 (`RoomTracker.Visited`, no flag). The six T91 files of round 794 are in `Resources/Audio/Sfx/<key>/`
  (a missing file is no error). The single sounds (`siren_burst`, `ambulance_far`, `thunder_far`) play each 30 to 90 s where their layer
  sounds. Tests `OutsideMixTests` (7), `OutsideMixLevelTests` (1). Numbers PROPOSED.