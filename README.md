![Scores](docs/logo.png)

# Scores

Scores is an 11-a-side football game for Windows, macOS and Linux with the controls and the presentation of a television match: walk-out, line-ups, replays from several angles, cards, statistics and a stadium that reacts. Play the computer at four levels or a friend, on the same machine or online, over halves of 3, 4, 5 or 6 minutes. Under the picture runs a deterministic simulation at 120 steps a second, in which every pass, shot, tackle and save is a timed physical contact with a ball that drags, spins, bounces and rolls as measured ones do.

![The first page](docs/home.jpg)

![A match in progress](docs/match.jpg)

docs/guide.md is what players get with the game: how to start it, the controls, online play and their data.

## Development

AI agents develop the 0.6.x versions: they plan, build, test, judge and release them. [AGENTS.md](AGENTS.md) has the layout, the commands and the rules, [PROGRESS.md](PROGRESS.md) what is open, [releasing](docs/releasing.md) how a version comes out.

You need the .NET SDK 11.0.101, Godot 4.8 .NET and, to export, its Mono templates. On a bare Ubuntu `bash tools/setup.sh` fetches the first two.

~~~sh
dotnet build godot/Fixture.csproj
godot --headless --path godot --import      # once, takes a few minutes
godot --path godot                          # play
python3 tools/check.py                      # check what your changes touch
~~~

Online play needs Epic's SDK and keys, without which the game builds all the same. The clubs are in src/FootballSim.Core/Squads.txt, which explains itself.

## Rights

Copyright 2026. All rights reserved: see LICENSE.txt. CREDITS.txt lists the work of others in the game and its licences.
