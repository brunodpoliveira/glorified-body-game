# 2026-12-05: the flight of H7, the shutters of G18, the standing consoles, the chair of W8 (rounds 569 to 575)

Bruno's walk of round 569 asked for five changes in Act 1. Round 570 answered the questions, round 571 fixed the child in the
scan movie (a child of the school, not Lucy), round 572 picked the stock props, rounds 573 to 575 came on the stills.

## What is built

1. The gallery H7 (commit 48d6554e). Four unarmed scientists run from Lucy through the fire door to the save room H8, and the
   door shuts behind them. The three armed scientists and the shield guard stay and fight. Bruno: "a number of scientists run
   away in fear and the ones + guards currently in the room continue to fight". A load keeps them gone. Her lever on the H7 side
   opens the door again, so there is no softlock.
2. The Dining Hall G18 (commit c387c668). When she crosses into the hall, steel roller shutters drop over the glass doors from G2
   and over the kitchen door. A breaker on the mezzanine (a new stair in the north-west corner) powers the shutter panel, and the
   shutters go up for good. The soldiers outside stay outside while the shutters are down.
3. The stock-prop swap of round 572 (commit d0f4a897). The control room consoles of H7 are the standing console P113b: "they have
   to imply the person uses them standing up". The tube control of the landing H6 is a P113b too, with the EXTEND button on its
   keyboard ledge and the TUBE CONTROL sign beside it. Bruno saw it and said the guard desk stood too close ("move either console,
   they're too tightly together"): the desk went to the east wall, by the window over the hall.
4. The control room, lived in (commit b0185c63, round 575: "add more control room bays on this section of the wall and add more
   grebles to make the control room feel more lived in"). Three more P113b bays under the long windows by the door from H6, the
   greeble kit of round 293 on the south wall, mugs, clipboards, binders and phones on the consoles, two chairs pushed back.
5. The induction suite W8 and the computer room W8b (the next commit). The surgery bed is gone. The chair P114c with leather
   straps stands on a red and grey hazard stripe under the gantry of lamps and monitors of P114e, with two P113b consoles. The
   chair is dead with no program: "NO PROGRAM.". The program disc lies on the desk of W8b, a small room north of W8. With the
   disc in, a scan of the chair plays cutscene 04b, every time. The movie shows the code of the keypad on the door to W9.

## The numbers for the video

- The flight: the four runners are in H8 in 1 to 2.7 s, the door jams at about 3 s, the nearest runner comes 7 m from her.
- The shutters: they drop 0.6 s after she comes in; 20 soldiers on the floor outside, none comes in while they are down.
- The frame rule (no near wall or thing fills more than 15 % of a camera's frame) moved cameras all through this work. The tall
  consoles (1.85 m) filled 21 to 44 % of some frames. In W8 one console stands by the head of the chair in the NW corner, and
  one stands by its feet on the east wall (both do not fit west of the gantry). The frame pass moved the W8 cameras that they
  filled: every W8 frame is now 2 to 12 %. W8b is a small room (limit 35 %): its two frames are 21 and 31 %.
- The way to W8b: the NavMesh agent has a radius of 0.5 m. A 1.2 m doorway and a 1.13 m gap between the east console and the
  chair left no NavMesh, so a soldier could not follow her into W8b. The doorway is 1.5 m now, and the east console stands
  0.45 m further south (a 1.46 m gap).

## Captures

All in `~/MEGA/glorified/renders/game/act1_slice/round569/`. The tall stills for the phone: `r572_h6_tall.png`,
`r575_h7_tall.png`, `r569_w8_tall.png`.
