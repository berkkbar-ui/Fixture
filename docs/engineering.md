# Fixture engineering reference

Use only the relevant section. Work from the repo root. Use the versions pinned in global.json and godot/Fixture.csproj. Inspect tools already available before installing anything. In a fresh Linux environment review tools/setup.sh. Use a short Windows path for Godot caches.

## Gameplay and online

- The 120 Hz simulation in src/FootballSim.Core accepts Command inputs. Keep Godot in the presentation layer. Use DetMath and MathGame and the match RNG. Avoid per-tick allocation. Use Ball.After for predictions.
- Include new state in Snapshot and Restore. Account for Tape.Rewind in presentation. Keep iteration symmetric via InTurn and team-relative coordinates. Check AI predictions against actual player motion. Preserve late aim and button intent.
- When rules change incompatibly, coordinate a single protocol change for the release. Check replays and repeatability before renewing expected hashes. Document intentional differences. Visual changes alone must preserve hashes.
- Use the existing Proof helpers when a statistical claim matters. Describe sample, conditions and uncertainty. A wide interval justifies more samples only when it can change a decision. Diagnose outcomes through actual play.
- Start with a relevant class such as Response, Fairness, Moving, Hostile, NetplayTests or Determinism. For example, run `dotnet run -c Release --project src/FootballSim.Tests -- -class '*Determinism'`. Use `python tools/check.py list` for scenarios and `python tools/check.py all` for complete integration checks with the required dependencies.

## Godot and art

- Build with `dotnet build godot/Fixture.csproj`. Wait for generators to finish. Check for empty assets and invalid import records. Run `godot --path godot --headless --import` to completion. Save logs and inspect errors before launching. Never truncate a running import pipeline. Separate session caches and preserve shader caches.
- Capture a representative view with `godot --path godot -- --stills=live:900,model:9 --quality=2 --size=1920x1080 --seed=8`. Use `--film=shot:2,turn:1 --fps=30 --seed=8` to inspect motion. Verify input response in normal play too.
- On hardware measure a warmed full match with `--pace=20 --quality=2 --size=1920x1080`. Record actual render scale, hardware and competing load. Treat software rendering as a functional check only.
- Keep Godot worker_pool/max_threads at least 4. Use unique instance_index values across materials on a mesh. Commit source assets, generator changes, .import and .uid metadata. Exclude caches, downloaded sources and local builds.
- For rig changes inspect tools/blender, godot/Footballers and the asset tests together. Rebuild dependent heads after collar changes. Preserve motion channels and TPose. Verify generated models before expanding a batch.
- Record attribution in CREDITS.txt and ship applicable licences through tools/package.py. Never commit reference photos, secrets or proprietary SDK files.
