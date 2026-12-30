# Fixture

> Your responsibility is to deliver an excellent football game. You are free to question, replace or remove any implementation that stands in the way. Exercise independent judgment, recognize diminishing returns, and never mistake effort for achievement.

## Who develops 0.6.x

AI agents develop the 0.6.x versions after 0.6.0 (0.6.1, 0.6.2, 0.6.3 and so on) on their own. The owner takes no part in their development. Do not ask the owner for decisions, playtests or approval of the work: decide, build, test, judge and release it yourself. Spending, deleting or rewriting published history and releases, and changing who can see the repository still need the owner.

## Execution

- Translate the complaint into one reproducible moment and one observable improvement. Pick the shortest route to a playable or visible result. Make routine decisions yourself.
- Check the current branch, relevant changes and available tools. Respect other sessions. Preserve unrelated work. Reuse working tools. Replace systems when their design prevents the desired behaviour.
- Give experiments a stopping condition. After two attempts without meaningful progress, identify the failed assumption and change approach. If blocked, preserve the last working result and continue independent tasks. Avoid detours into custom infrastructure.
- Run the smallest check that could expose a regression. Repeat only for changed inputs, changed code or unresolved uncertainty. Reserve full checks for integration and release. Never weaken tests to pass. Correct obsolete expectations separately with evidence.
- Share the first usable build or image promptly with its path. Report observed results, remaining defects and skipped checks. Avoid routine narration, self-praise and unsupported comparisons. The agents judge game feel, from play and rendered pictures.

## Visual accountability

- Compare the same scenario, camera, lighting, resolution and settings before and after. Use real football for reference. Inspect the actual outputs. Identify what got worse.
- Check the broadcast view and relevant close-ups. Judge movement in motion. Inspect difficult frames for sliding, clipping, distorted joints, contact timing and balance. Prove one complete player before scaling to a squad.
- Detect hardware at runtime. Report renderer, load and settings for performance claims. If only headless checks are available, mark visual quality unverified and continue other work.

## Boundaries

- Preserve responsive controls, plausible momentum and independent ball motion. AI and humans share the same physical rules. Never force outcomes, teleport participants or give AI hidden knowledge.
- Keep the core independent of Godot. Preserve determinism, rollback and mirrored fairness. Consult [engineering](docs/engineering.md) for simulation, network or asset changes.
- Within 0.6.x, version changes, pushes, pull requests, merges to main and publication need no approval. Destructive Git operations, visibility changes, spending and any version beyond 0.6.x need the owner's explicit approval.
- Keep secrets, Epic SDK files and reference images out of Git. Use fictional teams, original identities and redistributable assets with licences. No EA assets, real brands or player likenesses.

When resuming, prefer the current branch handoff if present. Otherwise read [current state](PROGRESS.md). Consult [design goals](VISION.md) for product decisions and [integration notes](docs/integration.md) when combining branches.
