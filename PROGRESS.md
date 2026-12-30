# Where the work stands

Replace what is no longer true instead of adding to it, and keep this under two pages. History is in Git and CHANGELOG.md.

**0.6.0 is out** (30 December 2026, commit `bc8843d`). Its packages have played each other over Epic, with 20 more matches between two machines (run 52761727320, after the release). Next is 0.6.1. Nobody has played 0.6.0 with a gamepad in the hands: every judgement of feel comes from programs.

## Open, worst first

1. **Balls that are received get lost.** Of open balls that reached their man his side still has so many after a second (4 matches each, so give or take several points; `Assistance` with 192 matches says 61.4 +- 0.7 for lofts and an idle thumb, limit 84):

   | | 0.5.1 idle | 0.6.0 idle | 0.5.1 shields | 0.6.0 shields | 0.5.1 runs clear | 0.6.0 runs clear |
   |---|---|---|---|---|---|---|
   | Pass to feet | 91 % | 72 % | 96 % | 93 % | 97 % | 95 % |
   | Through ball | 75 % | 67 % | 90 % | 87 % | 93 % | 88 % |
   | Chipped | 71 % | 37 % | 80 % | 63 % | 56 % | 53 % |
   | Lofted | 88 % | 62 % | 92 % | 82 % | 78 % | 73 % |

   Two things in one: a man without orders hardly protects the ball any more, and high balls are harder to keep whatever one does. Decide what an idle thumb should mean, then let the test ask it of a hand that steers as well. 0.6.0 went out with this described as "a little more often".
2. **Joints snap** in turns and at touches: knees above all, see `Everyone`. The clips alone bend the knees far less, so `Plant` in `AthleteFeet.cs` adds both crouch and snaps. Tried without success: softer springs, no foot lock, no clearance, no sinking of the hips. Next: limit the jerk of knee and hip on the solved leg in `Weigh`, except for feet that carry or land. It was 18.6 a player and minute, limit 10, and 13.3 before the new recordings. Related: walkers have both feet in the air for 18 % of the time (limit 2), runners squat at 8 m/s (`Posture`).
3. **One foot too often** (the owner's impression). Follow a mirrored receive, carry and shot. Look whether slow central touches always go right in `Legs.FreeFoot`.
4. **Advantage is waved on too quickly** (the owner's impression): 100 ticks for advantage, 170 for a stoppage. Reproduce a late challenge with control lost, a loose ball, an attack that goes on and a quick restart.
5. **Speed on High** on an RTX 2060 at 1920x1080: 95 pictures a second in the afternoon, 80 in the evening, 73 at night, where 11.5 % of the pictures take longer than 16.7 ms. Not a steady 60.
6. **Matches between computers** (`Realism`, the last three of these were hidden until the tests named all that they find): World Class makes no better chances than Professional, and not clearly better ones than Amateur. 6.5 % of the fouls are booked, real referees book about 16. 37 % of the standing tackles are won, limit 40. .25 goals a minute over all lengths instead of .28, fewest at twice four and twice six minutes.
7. **Kick preview** is missing in part of the moments in a longer half (`Markers`). **Bodies** in a duel overlap now and then (`Arms`). Substitutes on the bench have a forearm in the chest.
8. `Assembly` counts hands 15 cm inside a trunk or thigh. That is the end of its search: it takes an open hem for the inside. The measure needs another method before its figures mean anything.
9. **Ratings** without enough effect: Acceleration, Rush, Vision, and Parrying not proven.
10. **Pages** for kick-off, online, team, settings, pause and result still have the old light style. Crowd songs lack words for the new clubs; a voice model would have to be downloaded.
11. **A rare error between Godot and .NET**: `Handle is not initialized` in `ScriptManagerBridge.SetGodotObjectPtr`, once in some 150 runs of the game on 30 December (`Everyone`, run 52771284077), never in 35 more here. Hypothesis from the source of 4.8: the engine frees an object while .NET's finalizer lets go of the same one. Godot catches it and the game went on. It is not excused on purpose. Build now keeps the whole output of scenarios that fail: look there at what came just before.

What fails today and is excused, with its figures: `tools/known.txt`.

## Not verified

- macOS (no machine has come yet), a real gamepad, a match between two homes, ARM64 with a picture.
- Frame rates since the last change of the grass. Cloud machines have no graphics card.
