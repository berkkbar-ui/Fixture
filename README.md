![Scores](docs/logo.png)

# Scores

Scores is an 11-a-side football game for Windows, macOS and Linux with the controls and the presentation of a television match: walk-out, line-ups, replays from several angles, cards, statistics and a stadium that reacts. Play the computer at four levels or a friend, on the same machine or online, over halves of 3, 4, 5 or 6 minutes. Under the picture runs a deterministic simulation at 120 steps a second, in which every pass, shot, tackle and save is a timed physical contact with a ball that drags, spins, bounces and rolls as measured ones do.

![The first page](docs/home.jpg)

![A match in progress](docs/match.jpg)

docs/guide.md is what players get with the game: how to start it, the controls, online play and their data.

## Development

AI agents develop the 0.6.x versions (0.6.1, 0.6.2, 0.6.3 and so on). The owner of the repository takes no part in their development: the agents plan, build, test, judge and release them.

The clubs are in src/FootballSim.Core/Squads.txt, which explains itself.

You need the .NET SDK 11.0.101, Godot 4.8 .NET and, to export, its Mono templates. On a bare Ubuntu `bash tools/setup.sh` fetches them.

~~~sh
dotnet build godot/Fixture.csproj
godot --headless --path godot --import      # once, takes a few minutes
godot --path godot                          # play
python3 tools/check.py                      # check what your changes touch
~~~

AGENTS.md describes the layout, the quick ways to see and check a change, the rules of the simulation and the assets. PROGRESS.md says where the work stands. docs/multiplayer.md describes online play. It needs Epic's SDK and keys, without which the game builds all the same.

## Releases

The workflow Build tests the simulation, plays the game, exports it for Windows, macOS and Linux, packs it and tries the packages, on every push to main that changes the game. Publish puts the packages of such a run on the page of releases of this repository, never a build from somewhere else.

1. Set config/version in godot/project.godot, bring CHANGELOG.md up to date and push to main. Write down the ID of the run of Build once it has passed.
2. Start Epic with that ID and 20 matches. Do not wait for a Mac: GitHub hardly ever has one. Every Build checks the Mac package without one (`tools/mac.py`), and the workflow Mac keeps asking by itself and tries the newest release on the first machine that comes.
3. Write releases/vVERSION.md with the sections What is new, Never tried and Known limits.
4. Start Publish with the ID, first without publishing. It checks that nothing but notes and tools has changed since the tested build, and that every package is whole and has online play and all licences in it.
5. Start it again with publishing. It uploads the packages with their SHA-256 and downloads them once more like anybody else. A version that is out is never replaced.

The packages wait on GitHub for three days, sealed with EOS_SDK_TOKEN because the game holds the keys for online play. Publish needs no key of its own. releases/README.md is ready as the front page, should the releases ever move to a repository of their own.

## Rights

Copyright 2026. All rights reserved: see LICENSE.txt. CREDITS.txt lists the work of others in the game and its licences.
