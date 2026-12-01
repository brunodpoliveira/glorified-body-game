# 2026-11-30: the level faults of Bruno's play (round 553)

Bruno played Act1 in the editor: the W14 show did not start, "the tv should also be mounted onto the wall", "microwave still shows
placeholder microwave when interacted with", "notes on wall should also be readable ... and then it is saved like a note", "signs like
the halon warning should not be collectable" (then: "the halon warning should be clearly readable ... but not interesting enough to be
re-read hence no collection"), "we need to add some short pills through the level".

## What is built

All in `Editor/Act1/Act1PlayFixes.cs`. `Act1World.Build` calls `Rooms` (floor 2, after `Act1Finish.Rooms`) and `World` (after
`Act1Signs.Finish`), so the next BuildAll gives the same level. `Patch` applied it to the saved `Act1.unity` and `Act1_Ward.unity` with
no rebuild (then the NavMesh of each scene again).

- W14, the show: `Trigger_W14_TV` is the east strip of the room, 3.2 x 7.9 m, wall to wall. She enters it through the W2 doorway (east
  wall) and the W6 doorway (south wall). Cause: the trigger grew with the room in round 294 and stood 1.1 m north of the W2 doorway.
  The greybox trigger (`DemoNight.W14Tv`) covers the same strip. `InWorldScreen.interactive` stays false: the watch on Interact and her
  log after the end need it false (`InWorldScreen.AfterEnd`).
- W14, the TV: on the north wall, the wall every W14 camera looks at, in the bay of the roof frames west of the crayon code (x -5.25),
  the screen centre at 1.7 m, on a dark bracket 5 cm off the wall. The flat TV mesh has its legs cut off (`SM_flat_tv_wall.asset`).
  The table is gone. The TV's renderers left the baked camera-sight lists (a moved thing must not stay hidden by an old bake). The low
  camera sees the screen square on while she stands in front of it.
- The microwaves (W15, G10, G11): the greybox light panel and lunch box are gone. While it runs, a warm lit quad shows on the door glass
  of the stock model (found on the model: the dark part of its base colour map, cut at the handle; 80 % of it, a dark border stays)
  and a small warm lamp (1.1 m) lights the counter.
- The coffee machines (W15, G10, G11; round 553, Bruno: "add an animation to the cofee machine as well"): `CoffeeRun`. The glass jug of
  the stock coffee maker goes (a mesh copy with no jug, `SM_coffee_maker_no_carafe.asset`), and a stock mug stands on the warming plate
  in its place (its own coffee part goes too, `SM_coffee_mug_empty.asset`). While it runs: the machine's red lamp is on (its own lamp,
  found by its emission map: a quad on the side of the base; the model's emission is off when idle), a thin dark stream runs from the
  drip point (the underside of the filter over the jug's middle) into the mug a beat after the pump and stops just before the mug is
  full, the coffee rises inside the mug (a dark disc of the mug's inside, from its inside floor to the model's coffee level), and steam
  rises from the full mug (`M_Fx_puff` particles). Then she drinks as before: the mug goes for 2 s and comes back empty.
  `Fixture` has three new fields for it (`stream`, `steam`, `runLight`); a machine with none runs as before.
- The wall notes are log pickups (`WallNotes`): the W15 handbook page (`note_w15_handbook`), the W15 pizza box notes
  (`note_w15_pizza`), the G8 IT note (`note_g8_it`), the G16 riser note (`note_g16_riser`). The log words are the words on the paper
  (`SignWords`, the CANON words of DEMO_PLAN §7). The pickup holds the dressed sign as its `Look`, and `ItemPickup.page` is the sign's
  face (its own texture) for the reader's closeup. Item names PROPOSED.
- The signs with reading text are `ReadableSign`s (`ReadableSigns`): Interact reads them, nothing is saved. Named: the halon DANGER
  sign, the HALON LOCKOUT label, the EMERGENCY STOP panel, the hand note under the halon sign, the LODGE CLOSED notice. And every
  other sign of 60 characters or more (not the screens, the coda, the notes, the crayon code): 14 in Act1.
- Five SHORT capsules (`item_red`, PROPOSED places), none in the Hold: the W9 nurses' station counter, the W11 bench, the G5 floor by
  the waiting chairs, the G19 kitchen pass, the U1 floor by the cement mixer.

## Tests

`Tests/PlayMode/Act1PlayFixesTests` (the TV on the wall and seen by a camera, the microwaves with no greybox renderer, the notes and the
readable signs, nothing in front of a W15 log page, the SHORT capsules), and `DemoTests.TheW14Tv_...` now walks her in through the W2
doorway with the pad. Results (2026-12-01): those 5/5; the fixtures, the capsules, the logs, the halon room, the dining hall, the
lift gate 8/8; EditMode `Act1SignTests` 1/1. The coffee (2026-12-01): `Act1PlayFixesTests` (5 with the coffee test) and
`TheFixtures` 6/6 (`TheFixtures` counts the dings from its start now: `Fixture.Dings` is static, and the microwave test ran first). Stills: `~/MEGA/glorified/renders/game/act1_slice/fixes_2026-11-30/`.

Also: the log pages (`Act1Logs.Page`, `RefreshPages`) show the whole log, the pinned box reaches 1.5 cm over the foot of the paper, and
the size shrinks to fit (the L26 email stopped at 360 characters, on the top 40 % of the page). The W15 handbook page moved 0.10 m along
the wall, clear of the door casing (`ClearOfTrim`).
