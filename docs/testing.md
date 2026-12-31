# What the checks prove, and what they do not

## In steps

| When | What | Takes |
|---|---|---|
| While working | `python3 tools/check.py NAME ...`, or without names for what the changes touch | seconds to two minutes |
| Before a merge | Build on the branch: everything, on every system | nine to eleven minutes, depending on the machines, and some four more for the game after a change of assets |
| Before a release | Epic with the packages of that run | half an hour |

All output is in `build/check/NAME.txt`. The figures that tests print are there even if they pass: read them after a change to play, for a limit that still holds can hide a large step.

## Repeating a failure

A match is its seed, its setup and its commands, so every failure can be played again. The tests name seed and tick. `tools/Lab -- trace SEED TICKS` prints every decision, `--stills=live:TICK --seed=N` and `--film` show it, and `tools/Lab -- replay FILE` plays an online match that came apart.

Seeds repeat the match, not the threads of the engine. What fails once and passes the next time is a fault that has not been found: write down the message and the run in PROGRESS.md before starting Build again. The artifacts of a failed Build hold the whole output of its scenarios.

## Coverage

| Area | Checked by | Blind to |
|---|---|---|
| Control | `Response`, `Buttons`, `Moves`, `Dribbling` | How it feels. The hand is a program that knows what it wants and never hesitates |
| Ball and bodies | `Flight`, `Contact`, `Body`, `Moving` | |
| Passing, shooting | `Assistance`, `AssistanceLimits`, `Passing`, `Shooting`, `Ratings` | `Assistance` lets go of the stick after the first touch: *kept* says what a ball does by itself, not what somebody makes of it |
| Computer, tactics | `Pressing`, `Teamwork`, `Coaching`, `Realism` | Whether it looks sensible. Good averages can hide foolish moments: watch possessions |
| Keepers | `Keeping`, `Saves` | |
| Set pieces, breaks | `SetPieces`, `DeadBalls`, `Restarts` | |
| Referee | `Refereeing`, `Fouled` | Whether an advantage was worth it |
| Animation | `Held` (a person who holds a kick), all others watch the computer: `Everyone`, `Posture`, `Arms`, `Assembly`, `Ragged` (uneven pictures), `Strikes`, `Tackles`, `Header`, `Skills` | Anything that is wrong and not in the list of measures. Only pictures and films show that |
| Picture | `Cameras`, `Crowd`, `look.py`, and `pictures.py` for pixels: black, burnt or shaded pictures with either renderer | Whether it is beautiful: faces, light and grass are judged by eye |
| Practice pitch | `Practices`, `Drills` | |
| Pages | `Menus`, `Orders`, `Colours`, `Levels` | |
| Whatever nobody thought of | `Mash` presses anything anywhere: `--mash=SEED --pictures=N` | Whether what happens makes sense. It only finds errors |
| Weak graphics cards | `Adaptive` | Real ones: the times are invented |
| Online | `NetplayTests`, `Hostile`, `LobbyTests`, `RoomTests`, `Networked`, workflow Epic | Real homes and routers |
| Repeatable, fair | `Determinism` on five kinds of machine, `Fairness` | macOS, until a Mac comes |
| Speed | `Speed` (memory per tick), `Lab -- speed`, `--cost`, `--cost=hud`, `--pace` | Frame rate: no cloud machine has a graphics card |
| Packages | Smoke run of the exported game on Windows and Linux, `mac.py`, Epic | Older systems and drivers |

## Figures from many matches

- A limit holds only if it holds for the whole 99 % interval (`Proof.cs`). Matches are the independent witnesses and not the passes in them.
- Before changing a sample compare error² x time. Thinning the moments of `Assistance` out over more matches was tried on 30 December 2026 (24 matches with a moment every 40 ticks against 48 with one every 120) and gained nothing: moments of a match hardly resemble each other there. Cut work whose result nobody reads instead, and prove with a fingerprint that what is read stays the same.
- Several limits in one test go into `Proof.Each`, or the first that fails hides the rest.
- GitHub's machines differ: a tick took from 7.5 to 11.8 µs on six of them in one run. Each part of the simulation prints its processor and the cost of a tick first. Compare times only together with that.
- Never tune the game until a figure fits, nor the sample. Find the moment behind the figure and repair that.

## Known failures

`tools/known.txt` lists what a release ships with, each with the figure of today. Something else that goes wrong in the same test, or a figure that gets worse, is a new failure. Up to the release of 0.6.0 the list named only the test: "fast lobs get away a little more often" stood for 61 % kept where 84 are asked for, and four more limits that did not hold were never printed, because the test had stopped at the one before.
