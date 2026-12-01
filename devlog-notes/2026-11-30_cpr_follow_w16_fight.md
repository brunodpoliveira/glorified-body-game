# 2026-11-30: the CPR follows the body, and the W16 fight as a player meets it (round 553)

Bruno played Act1: "cpr continues even after body moved"; "trigger the hybrid fight in w16 after conditions are met (I don't recall
them nor do I recall if it has been programmed in)".

## The CPR and a body that moves (`Enemy/CorpseCare`)

- Before: the CPR checked only its 12 s timer. The carer let go of the body, faced its chest once and kneeled in place, so a body
  that slid or rolled away got compressions on the empty floor.
- Now the CPR keeps the point of the chest (`CprAnchor`) when the dropped body has settled (the ragdoll freezes; at most
  `SettleLimit` 2.5 s). The normal settle of the drop does not stop the CPR.
- A chest more than 0.45 m (`MovedLimit`) from that point stops the compressions at once.
- A body that slid or rolled a short way and lies still again: he gets up, walks to it (`Step.Follow`), kneels 0.95 m from the
  chest (`FollowKneel`; the first CPR kneels about 0.74 m) and starts the CPR there. A person doing CPR follows the body. At most
  two follows for one body.
- A body that someone holds or drags (the ragdoll is Held or Dragged), that goes up more than 0.5 m, or that goes more than 2.5 m
  (`FollowLimit`): the care ends. Someone took the body; there is nothing to follow.
- The settled chest more than 1.6 m from him (the drop rolled it away): he follows too.
- Numbers PROPOSED.

## The W16 fight (`Enemy/Sleeper`)

- The trap was built and armed. The play path works: mk_orzabal, hold the defend key in front of the statue copy, it rises 0.8 m,
  the trap springs.
- Two faults found and fixed in `Sleeper`:
  1. The hybrid stood in the hatch bay, 0.9 m over the floor inside the machine's solid. The wake snapped it to the nearest NavMesh
     point (a jump cut). Now it leaps out in a 0.55 s arc onto the floor, then hunts.
  2. The jammed fire door did not hold the sleepers or the hybrid: the leaf does not carve the NavMesh, and a NavMesh agent walks
     through a collider. `Sleeper` is now an `IDoorWaiter`: at a jammed door it stops, faces the leaf and bangs (the door's bang
     sound), and the hybrid says a "goes for the door" line from barks.csv. It never breaks the door (round 188).

## Tests (all pass)

- `EnemyMoraleTests` (AiTest): `Care_TheBodyMoves1mDuringTheCpr_TheCompressionsStop_HeFollowsIt` (stop in 0.01 s, the CPR again
  0.94 m from the chest), `Care_TheBodyGoesFar_TheCareEnds` (3.5 m), `Care_TheBodyLiesStill_TheCprRunsItsFullTime` (12.0 s, 23
  compressions, no follow). `Care_` 5/5; with the care tests of `CivilianTests` 8/8.
- `ColdTrapPlayerTests` (Act1), 1/1: the lift by the defend key springs the trap; the hybrid wakes 3.5 s later in the bay (0.92 m
  over the floor), leaps 2.36 m from the machine's axis onto the NavMesh, strikes her 1.0 s after the landing; the valve stops the
  blast; the lever on the W11 side jams the door; the hybrid stays 0.53 m inside the cold room, 4 bangs, 0 kicks.
- `Act1Tests.LoadWorld` waits 90 s for the Act1 load (it took 53 s on a busy PC).
