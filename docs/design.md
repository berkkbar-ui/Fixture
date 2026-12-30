# Design

What every page and every sign over a match follows. Colours and measures are in `Palette.cs` and `Painter.cs`; the check `Colours` holds them to their contrast, for four kinds of colour vision.

## Principles

1. **The football comes first.** On a page the clubs, the men and the figures are what is large. Over a match everything is as small as it can still be read from a sofa.
2. **Night, lit by two clubs.** Every page is the same dark ground with the light of the home side from the upper left and of the away side from the upper right. That is the only decoration. It is strong on the first page and faint where small type stands in it.
3. **One lime thing.** Lime is what most people came for on a page, or what is live now (advantage, added time). Two lime things on a page mean that one of them is wrong. The best figures of a man may use it, because there it is a grade.
4. **White is where you are.** With keys or a gamepad the row under the cursor turns white with dark type, so that it is seen across a room. Under a mouse it only lightens, because the pointer shows it already.
5. **What says nothing is not there.** A sign over the match comes because something has happened and goes by itself. It fades; it does not fly in.
6. **Never by colour alone.** Home men are dots and away men diamonds, two players have numbers over their heads, a shot that misses is crossed out.
7. **One way to show a thing.** The figures of a match look the same at half time, in the pause and after the match. A value opens the same list everywhere.

## Over the match

| Sign | Where | When |
|---|---|---|
| Score and clock | One line, upper left | Always, except in replays |
| Advantage, penalty, added time | Lime, beside it | While it is so |
| Ring on the grass | Under your man, points where the stick does | Always. It closes in on a man you have just taken over |
| Arrow over the head | The same man; hollow over the one a switch would take | Always; hollow only in defence |
| Strength of a kick | At his feet, below the ring | While the button is held, and half a second after |
| Whom a pass would find | White ring under him, bright while the pass is held | With the ball |
| Name, breath, card | Lower corner on your side | Three seconds after a change of man, while he is tired or booked, and while the ball is dead |
| Radar | Bottom centre, steps back when the ball is under it | In play |
| Buttons | Upper right | The first three times a kind of dead ball comes |

*Match display* in the settings: **Everything** keeps names of both sides and buttons there all the time, **Balanced** is the table, **Minimal** leaves the score, a name for three seconds and what stands on the grass.

## Cost

What moves with the men (`Hud.quick`) is drawn for every picture. The rest lies on a second board that is drawn again only when something on it changes, and ten times a second for the clock. A card tells its shader only what is new. Put anything new on the calm board unless it follows a man. `--cost=hud` measures it, also without a screen.

## Preference and source

These are choices for how Scores should look (*preference*, see [research](research.md)), made from rendered pictures. Apple Sports stands for one thing at a time and large figures, FotMob for the order of what matters about a match, PES 2021 for a game that is not covered by its own graphics. None of their marks, layouts or pictures are used.
