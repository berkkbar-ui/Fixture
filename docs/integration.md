# Integrating the two Fixture previews

Use a separate checkout. Keep the two source workspaces intact. This is a rehearsal against an intermediate graphics commit, not a release.

## Baselines

- Common v0.5.1 commit `eb58466cf4e2c3f375e4c03a76f7ad70ad5cea50`.
- Local branch `gameplay` at `c67acc2` preserves the 63 paths in the gameplay manifest, including binaries. Its Godot C# build succeeded. Five Determinism tests passed on Windows x64. The protocol is 18. Preserve hashes for a graphics-only merge.
- Local branch `graphics-checkpoint` at `f195e1b` has partial artwork. Later uncommitted edits and running asset jobs are excluded.
- Local branch `integration` starts from gameplay. It holds the workflow changes. Keep these through integration.

## Before combining

Obtain the final graphics commit and its handoff. Check for untracked generated assets, incomplete jobs, zero-byte files, invalid .import records, missing licences and local-only paths. Keep original source and checkpoint recoverable. Rehearse with `git merge-tree --write-tree --name-only integration <graphics-commit>` before the actual merge. Recheck the changed file list and branch ancestry.

## Overlap found at f195e1b

There are 12 shared paths and 10 conflicts. Use this as a review list, never as a blanket overwrite rule.

| Area | Decision |
| --- | --- |
| AthleteLook.cs and AthletePose.cs | Combine kit and posture work with gameplay contact and reach. Preserve the three-argument Weigh call and its hand-occupancy conditions in AthleteCompany.cs. |
| Ground/Stadium.cs | Keep graphics lighting and atmosphere compatible with gameplay settings, time of day and scenario hooks. |
| shaders and textures | Review blades, crowd, skin, turf and turf include together with both grass JPGs and their import records. Check for obsolete gameplay shader references. |
| Clubs.cs and Rig.cs | Git resolved these two automatically. Keep both Bands and Decided. Confirm joint names and transformations at runtime. |

Also retain both GC.KeepAlive calls in Light.cs. The graphics branch touches Motion.cs and src/FootballSim.Tests/Assets.cs. Inspect those separately. The checkpoint adds four helper joints to 51 motion joints. Verify the expected 55-joint layout, mapped channels and TPose in the final models before accepting the test change. Keep motion generators compatible. Merge credits and licence packaging together.

## Acceptance

1. Build C# and complete a clean Godot import. Check logs, start an actual match and inspect shirts, arms, elbows, knees, hands, feet and contact in motion. Verify all squads and keepers.
2. Compare gameplay fingerprints with the isolated gameplay build. Run Assets, Determinism, NetplayTests and the Posture, Everyone, Arms and Buttons scenarios. Run the full suite once on the combined candidate. Report unavailable platforms and online credentials separately.
3. Compare the same turn, receive and shot with gameplay and the same frames with graphics. Check all three lighting conditions. Record native resolution, GPU, quality and competing load.
4. Export and launch locally. Hand over the playable path, changes, risks and evidence. Keep the footedness and referee fixes separate from the visual merge so their simulation changes remain attributable.
