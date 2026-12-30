# Releasing

Build tests the match, plays the game, exports it for Windows, macOS and Linux, packs it and tries the packages. Publish releases the packages of exactly one such run. Nothing is ever published from elsewhere, and a version that is out is never replaced.

1. Set `config/version` in `godot/project.godot`, and write CHANGELOG.md and `releases/vVERSION.md` with the sections *What is new*, *Never tried* and *Known limits*.
2. Push the branch and start Build on it: `gh api -X POST repos/OWNER/REPO/actions/workflows/build.yml/dispatches -f ref=BRANCH`. Repair on the branch until it passes. Note the ID of the run.
3. Start Epic with that ID and 20 matches (`-f "inputs[run]=ID" -f "inputs[matches]=20"`). It plays the packages against each other between two machines. If it cannot run, the notes have to say under *Never tried* that online play over Epic is untried, or Publish refuses.
4. Move main forward to the same commit. Build sees that it has passed and does nothing.
5. Start Publish on main with the ID, first without and then with `publish=true`. It checks that only notes and tools have changed since the tested commit and that every package is whole, with online play and licences in it; it tags the commit that it checked, uploads, and downloads everything again like anybody else.

The packages wait on GitHub for three days, sealed with `EOS_SDK_TOKEN` because the game holds the keys for online play. After that Build has to run again.

A Mac is not waited for: GitHub hardly ever has one. `tools/mac.py` checks the package without one in every Build, and the workflow Mac asks six times a day until a machine has tried the newest release. It is red only for a fault found on a Mac.

Workflows use foreign actions by commit and images by digest; `tools/test_publish.py` holds them to it. `releases/README.md` is ready as a front page should the releases move to a repository of their own.
