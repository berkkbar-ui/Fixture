# Integration status

Gameplay preview preserved from the v0.5.1 archive. The preview label 0.6.0 is provisional. No release version has been chosen. The local Windows preview supports two people on one PC. Internet play needs a separate authorized Epic setup.

The graphics session is independent. Its checkpoint f195e1b predates the latest body changes. Wait for a complete handoff before combining. See [merge notes](docs/integration.md).

## Owner playtest findings

- Players appear to use one foot too often. Trace a mirrored receive, carry and shot. Compare the selected foot with the boot on screen. Check whether central slow touches always go right in Legs.FreeFoot. Preserve responsiveness.
- The referee waves play on too quickly. Reproduce a late challenge with lost control, a loose ball, a retained attack and a quick restart. Check foul detection separately from advantage and recovery. The preview uses 100 ticks for advantage and 170 for ordinary foul stops at 120 Hz.
- Graphics previews showed stretched underarms, shirt and shorts clipping and broken boots. Recheck the final assets before treating these observations as current.

[Gameplay handoff](docs/gameplay-handoff.md) records earlier decisions and reported measurements. [Movement notes](docs/movement.md) document the implementation. Retain history there and replace stale status here.
