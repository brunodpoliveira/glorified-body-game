# 2026-12-01: the game-over music (round 556)

Bruno played Act1 to the Dining Hall G18: "on game over screen music continues playting and through the loading screen as
well". The rule: the death screen is silent except the sting, and the loading screen after a death is silent until the
level's own music starts in play. (His second point, a generated video on the game-over screen, is his own later work.)

## The fault, measured (`Tests/PlayMode/GameOverMusicTests`, before the fix)

- The cause: `MusicDirector.Decide` reads a hold first. The Dining Hall set piece holds the music (`RoomScore` ->
  `MusicDirector.SetPiece`, hold = Score), so the game-over state never reached the director.
- Death in the G18 set piece: the music state stayed Score. The entry and the fight loop played at 1.000 (the Music
  slider at 1.00) for the full 4.5 s of the death screen.
- "Restart from latest checkpoint": the loading screen (21.3 s) played the set piece at 1.000 for its first 6.2 s, until
  the old scene went (`RoomScore.OnDestroy` -> `Hold(null)`). The room tone of the dead room hummed at 0.220 for the
  whole load.
- Death in a plain fight (the combat track) or with no fight (ambient): the music went to Silent, but it faded over the
  normal 2 s (0.34 at 1.0 s), under the sting.

## The fix (`Audio/MusicDirector.cs`)

- `StepDeath`, each frame on the game-over screen: drops the hold, the score, a set piece request and the arc request.
  The set piece stops as when she leaves the room, then the music fades out as Silent.
- `DeathFadeSeconds` 0.5 s (PROPOSED): the fade out on the death screen (the normal fade is 2 s).
- `afterDeath`: from the game-over screen until the next level is in play (or the menu). The loading screen after a
  death decides Silent (it kept the old state before) and the room tone is at 0.
- No change in the loading screen, the death flow or the GameManager.

## After the fix

- The death screen: silent from 0.5 s in all three cases (set piece, fight, no fight).
- The loading screen: silent for all of it (25.0 s after the set piece, 24.7 s from the beginning), room tone 0.
- In play again: the level's music starts (Ambient in H1).
- Tests: GameOverMusicTests 3/3, with SetPieceMusicTests, DeathMenuSaveTests, DeathScreenTests, MenuMusicTests,
  MusicArcTests, MusicScopeTests, SoundSystemTests: 28/28. The last GameOverMusicTests run: 3/3.

## How the test measures

- Each frame: every music source of the director that plays, is heard (the listener pause) and whose play position moves.
  Its level is its volume (the director puts the Music slider in it). Any other clip of 20 s or more that plays counts too.
  The room tone is apart.
- Batch Unity has no audio output: `GetOutputData` reads 0 for every source, so it cannot prove a sound.
- A source after a scheduled stop can keep `isPlaying` true for a while (the ambient and tension tracks cut at the set
  piece's entry read 0.46 to 0.59 for up to 1 s after the death, before and after the fix). The position check leaves
  them out.
