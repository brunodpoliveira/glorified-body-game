# 2026-11-28: her comment on a gun (rounds 483 to 485, 508)

Bruno: "Yes, build it"; "and the line shows only the first time; then the interaction is gone"; "once in the whole playthrough"
(round 508, CANON).

## What is built

- `Interaction/GunComment`: the Interact key on a gun shows the row `Dropped_Gun` of `game/examine.csv` ("There's a pulse ring
  somewhere that this answers to, and nothing else is going to wake it."), a message with no question and no item: never a pickup.
  The first time she tries any gun raises the story flag `gun_comment_seen` (in the save); after that no gun takes the key.
- `EnemyGun.Drop` (the cowering guard, the armed lab worker, the shield man's pistol) and the death of an armed figure (the gun
  stays in the dead hand) put it on the gun. Not on a knife or an agent's power.
- The key finds it by the list of interactables, not by physics, so the debris layer of a dropped gun does not matter.
- The dead body: the gun has the feed's priority and a reach of 0.7 m (the feed reaches 1.6 m from the hips). The nearer one takes
  the key: by the hand, the gun; by the hips, the feed. After the first comment the gun gives way to the feed for good. The scan
  (C5) is not on the Interact key, so it does not clash.
- The game reads `Resources/Lines/examine.csv`, a copy of the writer's file (`Editor/ExamineLinesSetup`, run by
  `Act1World.BuildAll`; a player build cannot read the writers' folder).

## Tests

`tools/unity.sh test playmode GunCommentTests` (AiTest): the cowering guard's dropped gun shows the line, a second try and another
gun show nothing, nothing goes into the inventory, the flag is in the save and a load gives it back; a dead soldier's gun shows the
line and the feed on the body still works. `tools/unity.sh test editmode ExamineLinesTests`: the copy is the writer's file.

## Open

A body restored by a load (no death event) gets no comment on its gun. With the flag of the playthrough this matters only before
her first try.
