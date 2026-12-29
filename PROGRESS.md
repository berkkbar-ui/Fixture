# Progress

What a fresh session has to know, and no more. Older history is in the commits and in CHANGELOG.md. Keep this file under two pages: replace what is no longer true instead of adding to it.

## Now: 0.5.1, not released
0.5.0 is out and is `main`. 0.5.1 is on the branch `claude/busy-maxwell-n0dz41`. Merging and publishing wait for the owner's word.
- **Controls.** The Classic layout of FC and one principle: one stick aims, one button acts. What fell away is in CHANGELOG.md, what is left in `Interface/Guide.cs` and docs/guide.md. The menus follow the same rule: directions move, A opens.
- **Aiming.** The match plays a kick on a copy of itself and `Broadcast/Sight.cs` draws the way, so the strip, the ring and the ellipse on the goal are what will happen. That copy can only follow a match with halves of the same length, so each match gets a new one (`Sight.Load`). Dead balls have a mark, moved with the left stick until the ball is struck.
- **One set of rules.** A person's kicks and tackles go through the same code and scatter as the computer's. A level changes what is seen, dared and kept calm (`Grade`), never a delay, a speed or a limit.
- **Duels.** Won by reach, angle, moment and bodies in the way (`Tackles.cs`). A defender follows what he has seen (`Skills.Deceive`), so a feint and a cut work through him.
- **Joints.** Knees snapped because the boot was lifted by its heel at one moment and by its toe at the next, and because arms and boots were sent to two places in one tick. The faster turning in `Physics.cs` was not the cause. A third of the snaps were arms, which now have weight (`Weigh`). Judge snaps and slides over two dozen matches: a single one says anything from 5 to 20.
- **Fair.** `Fairness` plays the same dice twice, with the sides swapped and with the ends turned, and wants the mirrored match to the last bit. Until 29 December one side acted first in every tick, and men, holes and scatter were chosen by number or along the pitch. Nothing that was measured before had shown it.
- **Proof.** Limits are checked with the 99 % interval of independent matches (`Proof.cs`). That turned down a dozen limits that single figures had passed; the game was mended for them, except for the value of chances, whose limit is 15 % because the season cannot tell more. The step from the first figure to the interval is what found the formations, the passes to a man at a sprint and four stats that did too little.
- **Laws.** Offside survives a rebound from post, keeper or block, a taker touches the ball once, a coin decides who starts a shoot-out, and a foul is booked for its force alone.
- **Protocol** is 17 and has been raised for this version. The hashes in `Determinism.cs` are renewed.

Measured on the final play, 2000 matches or more each (`tools/Lab`):

| | 0.5.1 | Aim |
|---|---|---|
| Goals at 3, 4, 5, 6 minutes a half | 0.94, 1.28, 1.62, 1.96 | 0.94, 1.22, 1.61, 1.90 |
| Goals of a side rated 85 against 75 | 71.6 % | 60 to 75 % |
| Goals of Harbour, Atlas, Union, Rovers | 47.4, 49.9, 53.3, 48.5 % | 45 to 55 % |
| Shots from beyond 20 m | 40 % | under 45 % |
| Open through ball: to him, to an opponent | 64 %, 20 % | |
| Open lofted pass: to him, to an opponent | 53 %, 16 % | |
| Chances of the six formations against each other | 46 to 53 % | 40 to 60 % |

Near an edge, so look there first when play changes: 85 against 75, Union, in `Assistance` the through balls that are kept after the first touch, and in `Pressing` the best level against a man who shields the ball. The snaps of joints in `Everyone` are 8 give or take 1.5, and the limit is 10.

## Weak points, the worst first
- Nobody has played it with a hand on the keys. Every judgement of feel is from programs that press buttons.
- No frame rate is known: no machine here has a graphics card.
- Faces are uneven in close-ups, shirts are stiff, hands hardly move. From the television camera it does not show.
- 33 heads for 72 players, all of them white at the owner's wish, although names such as Okafor, Mbeki and Ishikawa are among the players.
- Goalkeepers' dives, the tackles and the falls are made by hand and not recorded.
- Godot 4.8 can end the game when the thread that mixes the sound is held up for two whole pictures while it reads a volume (`AudioServer::_mix_step`). Seen twice in some 60 runs with random buttons, at hundreds of pictures a second on machines with too much to do, never otherwise. `StadiumAudio.Turn` makes it rarer.
- One of 1600 pairs of matches with the ends turned differs, by half a millimetre in where one man stands (`Fairness`, pair 1506 after 9850 ticks). Something is rounded differently there. It favours nobody, and the cause is not known.
- The targets for goals come from an old measurement of this game and not from football. Fifteen or sixteen shots in a hundred go in, in real leagues ten to twelve.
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
