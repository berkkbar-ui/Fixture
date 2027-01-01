# Where the work stands

Replace what is no longer true instead of adding to it, and keep this under two pages. History is in Git and CHANGELOG.md.

**0.6.3** is in development. See the [investigation](docs/0.6.3.md) for controls, pass and match comparisons, the new practice drills and release blockers. Nobody has played 0.6.0 or later with a gamepad in the hands: every judgement of feel comes from programs. `Lab -- men` compares a winger, a midfielder and a centre-back under the same thumb.

What 0.6.1 taught: every check of bodies watched the computer, which never holds a button. So nobody saw that a held kick threw a man through the air. **Watch people and not only the computer**: `Held` does now, `--stills=kick:TICK` shows it. And every check had sixty even pictures a second, so only a real match over Epic found out what a stutter does. `Ragged` does that now.

## Open, worst first

1. **High balls** (`Assistance`, limit 84): with an idle thumb his side has some 79 of 100 lofted passes after a second. With nobody within 5 m when it comes it is 98, and with a man 1 to 3 m off 44. Nearly all are lost to a standing tackle after half a second by somebody who was 2.8 m away, and 2.7 of the 21 are no losses but fouls that he won, which the measure counts as lost. A first touch away from whoever is still on his way changed nothing (tried at 4.5 m). Correct the measure before going on.
2. **Bodies in motion** (`Everyone`, `Posture`): much better since 0.6.1 and close to several limits. Knees of a sprinter are both bent by up to 47 degrees at once (limit 48). Both feet of a walker are in the air for some 2 % of the time (limit 2). Boots slide 1.4 times a player and minute (limit 2), slip .17 m/s (limit .2). What pulls the feet under him (`StandUp`, `Aside`, `weight` in Plant) and what holds them to the grass work against each other: change one and look at all of these.
3. **Which foot**: kicks follow the angle since 0.6.2 (`Contact.TheAngleChoosesTheFoot`). Touches of a dribble and first touches are 48 to 52 % right for everybody, so nothing was changed there. Nobody has looked yet at how the new kicks look from close by.
4. **Receiving** now has its own assistance setting. Try the receiving and turning drills with pressure on, especially the difference between holding the pass direction and asking the receiver for a new run.
5. **Advantage**: since 0.6.2 some 45 % of the fouls are waved on, before 68, and one in six of those is called back, before one in 27. Whether that feels right only the owner can say.
6. **Speed on High** on an RTX 2060 at 1920x1080: 95 pictures a second in the afternoon, 80 in the evening, 73 at night, where 11.5 % of the pictures take longer than 16.7 ms. Not a steady 60. Since 0.6.2 *Automatic* goes by the slow pictures and should settle at 85 %: measure it there.
7. **Matches between computers** (`Realism`) produced a 13-goal match in 0.6.3, over the limit of ten. In `Keeping.Chances`, 839 of 6,400 central shots went in off the gloves. Investigate parry speed and direction. The `Markers` scenario saw only 212 of the required 300 held kick ticks. The levels stand apart since 0.6.2 (World Class against Professional 1.58 to 1.20 in chances a match, before 1.30 to 1.13), and against a program of ordinary skill they go +.23, -.13, -.51, -1.18. Some 36 % of the standing tackles are won, limit 40.
8. **Bodies** in a duel overlap now and then (`Arms`). Substitutes on the bench have a forearm in the chest.
9. `Assembly` counts hands 15 cm inside a trunk or thigh. That is the end of its search: it takes an open hem for the inside. The measure needs another method before its figures mean anything.
10. **Ratings** without enough effect: Acceleration, Rush, and Parrying not proven.
11. **On 4:3 and 21:9** pages and match graphics stay within a 16:9 field in the middle, so the score stands away from the corner. Crowd songs lack words for the new clubs; a voice model would have to be downloaded.
12. **A rare error between Godot and .NET**: `Handle is not initialized` in `ScriptManagerBridge.SetGodotObjectPtr`, once in some 150 runs of the game on 30 December (`Everyone`, run 52771284077), never in 35 more here. Hypothesis from the source of 4.8: the engine frees an object while .NET's finalizer lets go of the same one. Godot catches it and the game went on. It is not excused on purpose. Build now keeps the whole output of scenarios that fail: look there at what came just before.

What fails today and is excused, with its figures: `tools/known.txt`.

## Not verified

- macOS (no machine has come yet), a real gamepad, a match between two homes, ARM64 with a picture.
- The automatic picture of 0.6.2 on a real graphics card, and a real keyboard that is not American.
- Frame rates since the last change of the grass. Cloud machines have no graphics card.
