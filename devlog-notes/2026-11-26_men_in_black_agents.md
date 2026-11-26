# 2026-11-26: the three men in black in the game

Bruno's rulings: rounds 405, 431, 442, 443, 445 and 455 (`~/MEGA/glorified/RULINGS.md`), and `DEMO_PLAN.md` §14
"Men in black". The models: T68 (`~/MEGA/glorified/production/tests/T68_agent_base/README.md`), PROPOSED art.
Everything here is PROPOSED. The agents are in no room of the demo: AGENT TEST only.

## The import

- `tools/characters.sh` reads the three T68 game files (`ONE_FILE`: `agent_warspite`, `agent_erebus`, `agent_orzabal`).
  Each file has the body (9,000 triangles, its own paint), the mirror lenses, the props of the power and the coat. Each
  mesh gets its own map set and its own material, so each agent keeps his own coat colour (round 442).
- `CreateCharacterAssets.BuildAgents`: the three classes at 1.85 m (the files are 1.00 m), Humanoid, the prefabs, the
  catalog rows.
- `InvectorEnemyFactory`: the kinds `agent_warspite`, `agent_erebus`, `agent_orzabal` (the Invector AI body, the
  SoldierBrain, the ragdoll, 150 HP, rank Heavy for the morale: they never run). No gun: `DummyShooter.Weapon.Power`.
- `AgentTestSetup.BuildAgentsAndRoom` does the three steps after `tools/characters.sh`. Then restore
  `Assets/_Game/AI/FSM_GB_Soldier.asset`.

## The behaviour

1. **The street** (`Enemy/AgentDraw.cs`): unaware, he walks back and forth with the box of roses under his left arm.
2. **The draw** (rounds 431, 443): at his first alert he stops, brings the box round, the box bursts at 0.35 s, the lid
   and 12 roses fly as debris, the box falls, the weapon is out at 1.0 s. No aim can start before (`DummyShooter.Sheathed`).
   The Warspite gauntlets travel in the box (round 431): hidden until the box opens. The Erebus fins and the Orzabal
   crest are part of the suit and stay in view.
3. **The power** (`Enemy/AgentPower.cs`): the aim and the circle of every gun (the HUD circle on her), at 0.6 of the
   gun time: 0.9 s on the default, her full circle is 1.5 s. His right hand glows in the capsule colour while it runs.
   At the end the power lands at the locked point at once:
   - mk_warspite: a wave along the line. 52.5 damage (hers: 35), she is thrown down (7 m/s along the line, 2.5 up), the
     side wave reaches 3.5 m (hers: 2.5 m). Cover on the line takes it.
   - mk_erebus: a fire burst at the point. 7.5 at once and a burn of 9 a second for 4 s (hers: 5, 6 a second). Wood and
     plastic out to 3.5 m catch fire.
   - mk_orzabal: she is lifted and thrown (7 m/s up, 4 away) and takes 60 (hers: 40). The loose things out to 2.5 m fly up.
   A side step out of the line or off the point in the circle dodges it.
4. **The coat** (`Characters/CoatCloth.cs`, round 455): Unity Cloth on the coat mesh. The skin weights are the rest skin.
   The collar, the shoulders and the sleeves are pinned; the chest and the back have 4 cm of slack; the skirt swings,
   up to 32 cm at the hem. Capsules on the spine, the upper arms and the thighs keep it out of the body (radius from the
   nearest coat vertex at rest, less 1 cm). The sleeves are pinned within 16 cm of the arm bones, so the cloth cannot push
   them out through the forearm props. The FBX puts the coat mesh on a node of scale 100 under the root's 1.85; the coat goes
   on a new node with a world scale of 1 (a copy of the mesh in metres, the bind poses moved by the same change), so the
   max distances are in metres. The FBX coat hides.
   OPEN: the particle readings of Unity Cloth (`Cloth.vertices`) did not map to a known space, so no test proves the swing
   or the body capsules particle by particle. The proof is the shots and the bounds of the drawn coat (on the hips, 0.73 to
   0.86 x 1.34 to 1.36 x 0.95 m).
5. **No voice yet:** BarkVoice gives an agent the group "agent", which has no rows: he is silent. Before, he took the power
   armour's lines.

## Tests and the bot

- `tools/unity.sh test playmode AgentTests` (AGENT TEST): the import, the cloth set-up, the draw before any aim, each power,
  the dodge. A -nographics run does not skin the meshes, so the cloth's movement is measured by the bot.
- `tools/unity.sh play AgentTest Main_Menu agents 400`: the street, the coats in the walk, the draw, the three powers, with
  shots (`runs/<run>/shots/agents_*.png`).

Results (2026-11-26): AgentTests 7 of 7 (run `20261126-150941-test-playmode-6439`), bot `agents` 16 of 16 (run
`20261126-152009-play-9038`). Shots: `~/MEGA/glorified/renders/game/agents_2026-11-26/`.

## Placeholders

- The box of roses: grey primitives. The hook: a prefab at `Resources/Agents/PF_rose_box` replaces it (a child "Lid",
  children "Rose*").
- No draw animation: the box moves by code; the arms play the vendor clips.
- The sounds: the stock blast, fire, lift and throw sounds.
- No death screen row and no barks for the agents (the writers).
