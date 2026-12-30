# Research

Research a decision when being wrong would cost more than finding out, and stop as soon as another source would no longer change what you do.

## Standards

1. **Write down the decision first**: what you will do differently depending on the answer. No such difference, no research.
2. **Go to the origin.** Rules: IFAB. Football as played: FIFA Training Centre, UEFA technical reports, Opta and league statistics. Bodies and balls: peer-reviewed papers. Pictures and animation: SIGGRAPH, GDC, the makers' talks. Tools: Godot, Microsoft, Apple, GitHub documentation or source code of the version we use. Fan sites, forums and summaries by a search engine only lead there.
3. **Read the passage itself** and note its date and version. If only a summary could be read, say so beside the figure.
4. **Ask whether it applies**: grown professionals or schoolboys, ninety minutes or our eight, their engine or ours.
5. **Look for what contradicts it.** A figure that sets a limit in a test or changes play for good needs a second independent source, or is marked as a choice.
6. **Name the kind**: *fact* (a source measured or decrees it), *observation* (we measured it, with sample and conditions), *hypothesis* (not tested yet), *preference* (a choice for how the game should feel). Never pass off one as another. A real figure is no aim by itself: a cut in 108 ms is quicker than any human's, and chosen.
7. **Turn it into an experiment**: the moment, the measure, the figure expected, and what would refute it. Measure before and after in the game. Keep only what holds there.
8. **Record it in a line** where it will be needed: a source beside the constant, figures of football in [realism.md](realism.md), everything else below. Direct link, date read, what followed.

A cloud machine reaches few sites. `raw.githubusercontent.com` serves the documentation of Godot (`godotengine/godot-docs`), GitHub (`github/docs`) and .NET (`dotnet/docs`) as source.

## Findings

| Read | What | Kind | What followed |
|---|---|---|---|
| 2026-12-30 | A workflow for a pull request builds the merge with the base, not the head commit ([GitHub](https://github.com/github/docs/blob/main/content/actions/reference/workflows-and-actions/events-that-trigger-workflows.md)) | fact | Publish refuses such runs: their packages belong to no commit |
| 2026-12-30 | `gh release create` without `--target` tags the newest state of the default branch ([source](https://github.com/cli/cli/blob/trunk/pkg/cmd/release/create/create.go)) | fact | Publish names the commit that it checked |
| 2026-12-30 | Anybody can read a cache through a pull request; a cache made by one never reaches main ([GitHub](https://github.com/github/docs/blob/main/content/actions/reference/workflows-and-actions/dependency-caching.md)) | fact | Only imported assets are cached, never the compiled game with Epic's keys |
| 2026-12-30 | 2026/27: five-second countdown for delayed throw-ins (then to the other side) and goal kicks (then a corner), ten seconds for a substituted player to leave ([IFAB](https://downloads.theifab.com/downloads/changes-to-the-laws-of-the-game-202627?l=en), from a search summary: the document could not be opened from here) | fact, to be read | Hypothesis: none is needed, since takers and substitutes here never dawdle. `SetPieces.NobodyCanHoldUpTheMatchByNotTakingAKick` covers it |
