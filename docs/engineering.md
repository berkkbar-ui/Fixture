# Engineering

Use the section you need. Versions are pinned in `global.json`, `godot/Fixture.csproj` and `tools/setup.sh`.

## The match

- `src/FootballSim.Core` takes a `Command` for each side at 120 Hz and knows nothing of Godot. Use `DetMath`, `MathGame` and the dice of the match, never `MathF` for sines or a clock. No allocation per tick. Ask `Ball.After` where a ball will be.
- New state belongs into `Snapshot`, `Restore` and `Checksum`. The picture has to survive going back (`Tape.Rewind`).
- Nobody goes first: iterate with `InTurn`, work in coordinates of the team, turn with `MathGame.Turn`. `Fairness` finds the rest.
- The computer may use only what it could have seen, and predicts with the same legs that it runs with.
- Tune levels by `Feel.Somebody` against each of them and not only against each other: two computers can be far apart and feel alike. A level may change what somebody sees, thinks, dares and where he stands, never legs, reactions or dice.
- A change that plays differently needs a new `Netplay.Protocol` once for each release and new fingerprints in `Determinism`, after a look at replays. A change of the picture alone must leave both as they are.

## Godot

- Wait for generators to finish before importing, and never cut an import short: it leaves empty files. Give parallel runs a user folder each (`check.py` and `look.py` do).
- Keep `worker_pool/max_threads` at 4 or more. The workers are drained before the game closes (`Game.Closing`), or Godot can hang.
- `StadiumAudio.Wait` at the start of each picture has to stay: Godot 4.8 frees the old volume of a voice that its sound thread may still read. Without it the game crashed 3 times of 3 under load.
- Both `GC.KeepAlive` in `Light.cs` have to stay: .NET threw away a table that the engine was still reading.
- `physics_jitter_fix` is .1 because the game places everything between two ticks itself. Worked out with the engine's clock: with one picture in ten late, .5 puts a tenth of them more than 4 ms off, .1 none in a thousand, and 0 lets a wobble of the clock through.
- Where there is neither Vulkan nor Direct3D 12 nor Metal, Godot falls back to its Compatibility renderer (`Shaders.Simple`). It takes everything beyond the first of several shadow maps to be in the shade, has more contrast, and knows no FSR, SMAA or subsurface scattering. Look at both after a change of light: `python3 tools/pictures.py`.
- `InvariantGlobalization` has to stay, or the game needs ICU on Linux and writes numbers in the language of the system.
- A match asks for the place of a key (`PhysicalKeycode`) and the menus for what it says: `Controls.Pressed`.
- `instance_index` is unique across the materials of a mesh.
- On hardware measure a warm match: `--pace=20 --quality=2 --size=1920x1080 --hour=2`, with the name of the card, the real render scale and what else ran.

## Players and other assets

- `python3 tools/build.py why` says what is out of date, `build.py` builds it: limbs, drapes, folds, bodies, heads, motions, import. It needs Blender 5.3; where there is none, the package `bpy` 5.3 from PyPI does the same with a small script named `blender` on the path that runs what follows `--python`. Bodies come twice, `Body3` with short sleeves and `Body3L` with long ones. After a change to the collar the heads follow.
- After `heads.py` run `tools/scalps.py 3 35`, as hair as fair as the skin is not found on their photographs, and then `tools/foreheads.py` for the same heads: it draws the hairline down to 7 cm above the eyes.
- The rig has 55 bones, four of them helpers at elbows and knees that turn half as far as the joint. `Rig.cs`, `rig.py` and `Assets.cs` agree on them. Keep `TPose` and the names, times and feet of the clips.
- Order of a pose: `Gait`, `Bear`, actions, `Weigh`, `Look`, `Drape`, `Face`. `Bear` comes before clips of actions, `Drape` once the pose is finished. Pass the fields of `BodyFrame` by name: by position a tired man once became a stride.
- Commit the source, the generator, `.import` and `.uid` together. Credits go into CREDITS.txt, licences through `tools/package.py`.

## Decided, with reasons

- No tournaments, careers, transfers or commentary.
- The icon and the crests are final: the owner approved them.
- No smoothing over time (TAA, FSR 2): it drags a trail behind the ball. No ray tracing over the pitch: nobody sees it from the stand.
- Heads come from Microsoft's Rocketbox, men between 19 and 26 with short hair. More smoothing looks like wax.
- Goals: .28 a minute, as in real football at twice five minutes. A match may end as a draw.
- The folder of settings keeps the name Fixture, so that teams carry over.
- Cloud machines cannot reach Microsoft's downloads, so .NET comes out of Microsoft's container image (`tools/setup.sh`).
- The history of the repository is about 3 GB, because models were committed over and over. Clone with `--depth 1`. Shrinking it means rewriting history, which needs the owner.
