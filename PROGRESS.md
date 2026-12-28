# Progress

What a fresh session has to know, and no more. Older history is in the commits and in CHANGELOG.md. Keep this file under two pages: replace what is no longer true instead of adding to it.

## Now: 0.5.0, released
Published from main on 28 December 2026 as `v0.5.0`, tested by Build 52339561085. The branch `claude/epic-ride-bwzmtk` is ahead of it by the check `Chance` (buttons at random). Two machines, Linux and Windows, have played whole matches over Epic with a package of this version. No Mac has tried it: GitHub gave none. What is in it, and why:
- **Controls.** Aim, power, finesse, low shots and fakes can change again until the boot is at the ball, and balls that come in high or bounce are played first time again. The scenario `Buttons` checks all of it with real button presses.
- **Play.** Loosened tests and deleted checks are back as they were in 0.4.4, except the through balls in `Assistance`: the reason stands there. Keepers side-step as in 0.4.4: the new turning had made them save 32 of 32. `Netplay.Protocol` is 16.
- **Bodies.** Two men no longer run through each other (trunks closer than 15 cm in 1.6 % of pictures, 5.9 before, 5.1 in 0.4.4).
- **Movement.** Kicks, headers, chest and first touch are new clips: the recorded men sat down into their kicks. Walking legs straighten.
- **Name and look.** The game is called Fixture since 0.5.0, before that Football Kick Off. Settings are read once from the folder of the old name (`Settings.Load`). The new look is described in AGENTS.md. The owner chose it, step by step: keep to it.
- **Every screen.** The picture fills any shape (`Lens`, `Painter.All`), pages and match display stay in the middle.
- **Clock.** A half starts when the ball is kicked, as Law 8 has it. Until then the first match display names the main buttons.
- **Speed.** The graphics card was the limit, not the processor: every one of 37 people was drawn eight times over for every shadow map. Now a man in the wide picture has a light body and throws his shadow from one simple mesh (`Light`, `AthleteLook.Fit`), floodlights need one map each, and shadows are softened by a fixed amount. `Resolution` lowers the points of the stadium when the card cannot keep up. `--cost` measures all of it, `--parts` says what costs how much.
- **Work.** `tools/setup.sh`, `tools/check.py`, `motions.py -- draw`, quick films, and these instructions.

Measured with this version, the computer against itself: 0.88, 1.19, 1.48 and 1.74 goals a match at 3, 4, 5 and 6 minutes a half (aim 0.94, 1.22, 1.61, 1.90), the clubs between 47 and 52 % of the goals, a side rated 85 with 69 % against one rated 75. A pass leaves the boot 133 ms after a press of 100 ms, a shot after 200 ms (0.4.4: 225 and 300).

## Weak points, the worst first
- Nobody has played it with a hand on the keys. Every judgement of feel is from programs that press buttons.
- No frame rate is known: no machine here has a graphics card.
- Faces are uneven in close-ups, shirts are stiff, hands hardly move. From the television camera it does not show.
- 33 heads for 72 players, all of them white at the owner's wish, although names such as Okafor, Mbeki and Ishikawa are among the players.
- Goalkeepers' dives and the tackles are keyed poses and not recordings.
- Godot 4.8 can end the game when the thread that mixes the sound is held up for two whole pictures while it reads a volume (`AudioServer::_mix_step`). Seen twice in some 60 runs with random buttons, at hundreds of pictures a second on machines with too much to do, never otherwise. `StadiumAudio.Turn` makes it rarer.
- The targets for goals come from an old measurement of this game and not from football.
- The history of the repository is 800 MB, because models and pictures were committed over and over. A clone with `--depth 1` avoids it.

## Decided, do not open again
- Clubs, players and brands are invented. No tournament, career, transfers or card packs. No commentary.
- The heads come from Microsoft's Rocketbox (`heads.py`), short normal hair, men between 19 and 26. More smoothing looks like wax.
- The television camera stands on the halfway line and only turns, as UEFA wants it.
- No smoothing over time (TAA, FSR 2): it drags a trail behind the ball. No ray tracing over the pitch: nobody sees it from the stand.
- The worker pool is drained before the game closes (`Game.Closing`), or Godot can hang.
- .NET comes out of Microsoft's container image (`tools/setup.sh`), because its download server is blocked on the cloud machines. Pictures are drawn there by the processor.
- The packages of a Build are sealed, because the game holds Epic's client keys and the repository is public.
- A Mac with Apple's processor is not asked for: GitHub never gave one.
