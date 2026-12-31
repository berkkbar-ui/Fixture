# Where the work stands

Replace what is no longer true instead of adding to it, and keep this under two pages. History is in Git and CHANGELOG.md.

**0.6.2** is the version in work: French keyboards, two players at one keyboard, Linux without ICU, a steadier picture. The match plays as in 0.6.1. Nobody has played 0.6.0 or later with a gamepad in the hands: every judgement of feel comes from programs. `Lab -- men` compares a winger, a midfielder and a centre-back under the same thumb.

What 0.6.1 taught: every check of bodies watched the computer, which never holds a button. So nobody saw that a held kick threw a man through the air. **Watch people and not only the computer**: `Held` does now, `--stills=kick:TICK` shows it. And every check had sixty even pictures a second, so only a real match over Epic found out what a stutter does. `Ragged` does that now.

## Open, worst first

1. **High balls are harder to keep** than in 0.5.1: with an idle thumb his side has 78 of 100 lofted passes after a second (`Assistance`, limit 84), 61 in 0.6.0. The rest are mostly standing tackles within half a second, by men who arrive with the ball.
2. **Bodies in motion** (`Everyone`, `Posture`): much better since 0.6.1 and close to several limits. Knees of a sprinter are both bent by up to 47 degrees at once (limit 48). Both feet of a walker are in the air for some 2 % of the time (limit 2). Boots slide 1.4 times a player and minute (limit 2), slip .17 m/s (limit .2). What pulls the feet under him (`StandUp`, `Aside`, `weight` in Plant) and what holds them to the grass work against each other: change one and look at all of these.
   In close-ups a few heads have small dark dots along the hairline (`head:5`, `head:12`).
3. **One foot too often** (the owner's impression). Follow a mirrored receive, carry and shot. Look whether slow central touches always go right in `Legs.FreeFoot`.
4. **A practice pitch** for one man and a ball does not exist. Movement has to be enjoyable there, and today it can only be tried in a match.
5. **Advantage is waved on too quickly** (the owner's impression): 100 ticks for advantage, 170 for a stoppage. Reproduce a late challenge with control lost, a loose ball, an attack that goes on and a quick restart.
6. **Speed on High** on an RTX 2060 at 1920x1080: 95 pictures a second in the afternoon, 80 in the evening, 73 at night, where 11.5 % of the pictures take longer than 16.7 ms. Not a steady 60. Since 0.6.2 *Automatic* goes by the slow pictures and should settle at 85 %: measure it there.
7. **Matches between computers** (`Realism`): World Class makes better chances than Professional for the first time (1.30 against 1.13 a match), but not clearly better ones than Amateur. Some 7 % of the fouls are booked, real referees book about 16. 35 % of the standing tackles are won, limit 40; to ask defenders for a better chance before they go in changed nothing but made the higher levels weaker. Goals: .25 to .27 a minute in halves of every length, aim .28.
8. **Bodies** in a duel overlap now and then (`Arms`). Substitutes on the bench have a forearm in the chest.
9. `Assembly` counts hands 15 cm inside a trunk or thigh. That is the end of its search: it takes an open hem for the inside. The measure needs another method before its figures mean anything.
10. **Ratings** without enough effect: Acceleration, Rush, Vision, and Parrying not proven.
11. **On 4:3 and 21:9** pages and match graphics stay within a 16:9 field in the middle, so the score stands away from the corner. Crowd songs lack words for the new clubs; a voice model would have to be downloaded.
12. **A rare error between Godot and .NET**: `Handle is not initialized` in `ScriptManagerBridge.SetGodotObjectPtr`, once in some 150 runs of the game on 30 December (`Everyone`, run 52771284077), never in 35 more here. Hypothesis from the source of 4.8: the engine frees an object while .NET's finalizer lets go of the same one. Godot catches it and the game went on. It is not excused on purpose. Build now keeps the whole output of scenarios that fail: look there at what came just before.

What fails today and is excused, with its figures: `tools/known.txt`.

## Not verified

- macOS (no machine has come yet), a real gamepad, a match between two homes, ARM64 with a picture.
- The automatic picture of 0.6.2 on a real graphics card, and a real keyboard that is not American.
- Frame rates since the last change of the grass. Cloud machines have no graphics card.
