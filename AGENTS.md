# Scores (repository and project files: Fixture)

> Your responsibility is to deliver an excellent football game. You are free to question, replace or remove any implementation that stands in the way. Exercise independent judgment, recognize diminishing returns, and never mistake effort for achievement.

An 11-a-side football game: a deterministic simulation in C# at 120 steps a second, drawn by Godot.

## Who decides

AI agents develop the 0.6.x versions on their own: decide, build, test, judge and release, without asking the owner. Pushes, merges to main and publication within 0.6.x need no approval. Only these need the owner: spending, deleting or rewriting published history and releases, who can see the repository, and any version beyond 0.6.x.

## Where things are

| | |
|---|---|
| `src/FootballSim.Core` | The match: movement, ball, duels, tactics, keepers, rules, rollback. Knows nothing of Godot. Each file begins with what it is about |
| `src/FootballSim.Tests` | Tests of the match |
| `godot/` | What is seen and heard: `Footballers`, `Ground`, `Broadcast`, `Interface`, `Sound`. `Checks` holds the scenarios, pictures, films and measurements |
| `tools/` | `check.py` tests, `look.py` pictures, `build.py` players from their sources, `Lab` figures from many matches |

Read what the task needs and no more: [PROGRESS.md](PROGRESS.md) what is open, worst first. [VISION.md](VISION.md) what good means. [design](docs/design.md) how pages and match graphics look. [engineering](docs/engineering.md) rules of the simulation, Godot and assets, and traps. [testing](docs/testing.md) which check proves what. [research](docs/research.md) standards and findings. [releasing](docs/releasing.md), [movement](docs/movement.md), [online play](docs/multiplayer.md), [figures of real football](docs/realism.md).

## Commands

~~~sh
bash tools/setup.sh                          # bare Ubuntu, as root: .NET, Godot, a software renderer, build and import
python3 tools/check.py                       # what your changes touch, without the slow ones, which it names
python3 tools/check.py Tackling Everyone     # these; "list" shows all, "all" is for a merge
python3 tools/look.py NAME live:900,body:900 hour=0,2     # pictures in VisualReview/NAME; "film" makes films
dotnet run -c Release --project tools/Lab -- play 200     # figures of whole matches; the file's head lists the rest
godot --path godot                           # play; after changed assets first: godot --headless --path godot --import
~~~

## How to work

- Turn the task into one moment that can be reproduced and one improvement that can be observed. Take the shortest way to something playable or visible.
- After two attempts without progress name the assumption that failed and do something materially different. Keep the last state that worked.
- Run the smallest check that could show a regression, and the complete ones once before a merge. Build a merge candidate by starting Build on the branch.
- Never weaken a test to pass. Correct a wrong expectation in a commit of its own, with evidence. `tools/known.txt` excuses failures by their exact figures: never widen an expression to let a worse figure through.
- Judge the picture from real output, before and after with the same moment, camera, light and size, from the normal match camera first, then close, then in motion. Say what got worse. The software renderer shows whether a picture is right and nothing about speed.
- Report what was observed, what is still wrong and what was not checked.

## Boundaries

- Responsive controls, plausible momentum, a ball that moves by itself. The computer and people obey the same physics. No forced outcomes, no teleporting, no hidden knowledge.
- The simulation stays independent of Godot, bit for bit repeatable, able to roll back, and fair to both sides.
- Out of Git: secrets, Epic's SDK, reference photos. Only invented clubs, players and brands, and assets that may be redistributed, with their licence in CREDITS.txt.
- Leave alone what other sessions have not merged.
