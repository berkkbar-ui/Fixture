# Progress

What a fresh session has to know, and no more. Older history is in the commits and in CHANGELOG.md. Keep this file under two pages: replace what is no longer true instead of adding to it.

## Now: 0.6.0 is built for the owner to play, since 29 December 2026
Not released, not committed, not pushed: this machine has no Git. It is based on commit `eb58466` (0.5.1). Gameplay is frozen until the owner has played it. The graphics are being redone in a separate session.
- **What is new** stands in CHANGELOG.md, how it works, every changed test and everything that is open in docs/movement.md.
- **Given up on purpose**: goals. The aim is .28 a minute, as in real football at twice five minutes, and no longer .94 a match at the shortest length. A match may end as a draw.
- **Protocol** is 18, the fingerprints in `Determinism.cs` are renewed and hold with and without AVX2 and FMA. ARM64 was not tried.
- **Speed** on an RTX 2060 at 1920 x 1080, measured with `--pace=20` while another program used most of the processor: High 14 ms on the graphics card and 50 to 66 pictures a second, so not a steady 60. Medium 8.5 ms and about 100.
- **Next**: what the owner says after playing. Then the joints (scenario `Everyone`), which are the worst of what is open.

## Before: 0.5.1, since 29 December 2026Built from `6c01840` (Build 52560372019, Epic 52562274705 with 20 matches and 2 of the packaged games). The owner's rules hold on: no crash, safe against what comes from outside, causes mended and not symptoms, and no cheating to get a result. No Mac has tried it yet: the workflow Mac keeps asking.
- **Controls.** The Classic layout of FC and one principle: one stick aims, one button acts. What fell away is in CHANGELOG.md, what is left in `Interface/Guide.cs` and docs/guide.md. The menus follow the same rule: directions move, A opens.
- **Aiming.** The match plays a kick on a copy of itself and `Broadcast/Sight.cs` draws the way, so the strip, the ring and the ellipse on the goal are what will happen. That copy can only follow a match with halves of the same length, so each match gets a new one (`Sight.Load`). Dead balls have a mark, moved with the left stick until the ball is struck.
- **One set of rules.** A person's kicks and tackles go through the same code and scatter as the computer's. A level changes what is seen, dared and kept calm (`Grade`), never a delay, a speed or a limit.
- **Duels.** Won by reach, angle, moment and bodies in the way (`Tackles.cs`). A defender follows what he has seen (`Skills.Deceive`), so a feint and a cut work through him.
- **Joints.** Knees snapped because the boot was lifted by its heel at one moment and by its toe at the next, and because arms and boots were sent to two places in one tick. The faster turning in `Physics.cs` was not the cause. A third of the snaps were arms, which now have weight (`Weigh`). Judge snaps and slides over two dozen matches: a single one says anything from 5 to 20.
- **Honest.** `Moving` holds that nobody and no ball is put anywhere while somebody watches. Keepers correct their reading of a shot while they watch it (`Keeper.Misjudged`), and read a penalty from the taker's body and not from his hidden aim (`Penalties.Guess`).
- **Fair.** `Fairness` plays the same dice twice, with the sides swapped and with the ends turned, and wants the mirrored match to the last bit. An exact about-turn once went another way at each end, which is why every turn goes through `MathGame.Turn`. Until 29 December one side acted first in every tick, and men, holes and scatter were chosen by number or along the pitch. Nothing that was measured before had shown it.
- **Proof.** Limits are checked with the 99 % interval of independent matches (`Proof.cs`). That turned down a dozen limits that single figures had passed; the game was mended for them, except for the value of chances, whose limit is 15 % because the season cannot tell more. The step from the first figure to the interval is what found the formations, the passes to a man at a sprint and four stats that did too little.
- **Laws.** Offside survives a rebound from post, keeper or block, a taker touches the ball once, a coin decides who starts a shoot-out, and a foul is booked for its force alone.
- **Outside.** Whatever comes from outside is checked before it is used, and `Hostile` tries it with spoilt packets and recordings. Lobbies are private and entered by their code. Nothing of ours runs inside a callback of Epic's: they fill a queue that `EpicPlayer.Tick` empties. Settings are read line by line, because Godot's own reader builds objects and runs scripts that a file describes.
- **Sound.** Godot 4.8 throws away the old volume of a playing voice one picture later without asking whether the thread that mixes still reads it. `StadiumAudio.Wait` at the beginning of each picture is the cure and must stay. With that thread held up the old way crashed 3 times of 3 and the new one never in 450, and 144 runs of the game on a machine with too much to do all ended well.
- **Speed.** `Course` works out the way of an untouched ball once: 5.4 µs a tick, before 9.8.
- **Protocol** is 17 and has been raised for this version. The hashes in `Determinism.cs` are renewed.

Measured on the final play, 800 matches for each length and 400 for each pair of sides (`tools/Lab`). With so few a figure for goals is sure to .1 and a share to 3 or 4 %:

| | 0.5.1 | Aim |
|---|---|---|
| Goals at 3, 4, 5, 6 minutes a half | 0.89, 1.19, 1.54, 1.77 | 0.94, 1.22, 1.61, 1.90 |
| Goals of a side rated 85 against 75 | 72.7 % | 60 to 75 % |
| Goals of Harbour, Atlas, Union, Rovers | 45.7, 50.9, 53.7, 48.8 % | 45 to 55 % |
| Shots from beyond 20 m | 37 % | under 45 % |
| Shots that go in, own goals and penalties apart | 13 %, give or take 1 | 10 to 12 % in real leagues |
| Open through ball: to him, to an opponent | 64 %, 20 % | |
| Open lofted pass: to him, to an opponent | 53 %, 17 % | |
| Chances of the six formations against each other | 47 to 54 % | 40 to 60 % |

Near an edge, so look there first when play changes: 85 against 75, Harbour and Union, in `Assistance` the through balls that are kept after the first touch, and in `Pressing` the best level against a man who shields the ball. The snaps of joints in `Everyone` are 8 give or take 1.5, and the limit is 10.

## Weak points, the worst first
- Nobody has played it with a hand on the keys. Every judgement of feel is from programs that press buttons.
- No frame rate is known: no machine here has a graphics card.
- Faces are uneven in close-ups, shirts are stiff, hands hardly move. From the television camera it does not show.
- 33 heads for 72 players, all of them white at the owner's wish, although names such as Okafor, Mbeki and Ishikawa are among the players.
- Goalkeepers' dives, the tackles and the falls are made by hand and not recorded.
- The targets for goals are a choice and come from an earlier version of this game, not from football.
- The history of the repository is large (GitHub says 2.5 GB), because models and pictures were committed over and over. A clone with `--depth 1` avoids it. Only rewriting the history would shrink it, and that needs the owner's word.

## Decided, do not open again
- Clubs, players and brands are invented. No tournament, career, transfers or card packs. No commentary.
- The heads come from Microsoft's Rocketbox (`heads.py`), short normal hair, men between 19 and 26. More smoothing looks like wax.
- The television camera stands on the halfway line and only turns, as UEFA wants it.
- No smoothing over time (TAA, FSR 2): it drags a trail behind the ball. No ray tracing over the pitch: nobody sees it from the stand.
- The worker pool is drained before the game closes (`Game.Closing`), or Godot can hang.
- .NET comes out of Microsoft's container image (`tools/setup.sh`), because its download server is blocked on the cloud machines. Pictures are drawn there by the processor.
- The packages of a Build are sealed, because the game holds Epic's client keys and the repository is public.
- Nobody waits for a Mac. GitHub gave none with Apple's processor in some twenty attempts with every label it has (`macos-15`, `macos-26`, `macos-latest`, `xcode-27`), and Intel Macs only three times. `tools/mac.py` checks the package in every Build, and the workflow Mac asks six times a day until one has tried the newest release. It is red only for a fault found on a Mac.
