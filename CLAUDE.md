@AGENTS.md

## Claude Code

- Search first, then read excerpts. Keep long output in a file under `build/` and look at the lines that decide something.
- Run independent jobs side by side unless they fight over processors, imports or output files. Measure nothing while something else runs.
- Commit and push before a session can end: its machine goes away, and nothing that is not pushed survives it.
