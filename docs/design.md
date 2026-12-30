# Design

What every page and every sign over a match follows. Colours and measures are in `Palette.cs` and `Painter.cs`; the check `Colours` holds them to their contrast, for four kinds of colour vision.

## Principles

1. **It is a game, not a television.** The score, the replays and the lower titles may look like a broadcast. A menu is a list that answers at once.
2. **The football comes first.** On a page the clubs, the men and the figures are what is large. Over a match everything is as small as it can still be read from a sofa.
3. **Colour belongs to the clubs.** The rest is black, white and grey. A club is its crest on a plain block of its colour, everywhere: before a match, in the score, in the pause, on a man's card. No glow, no colours that run into each other. Yellow and red are for cards and warnings.
4. **White is where you are.** The row under the cursor is white with dark type. It is there at once; where it was fades within a tenth of a second. Nothing grows or floats. Under a mouse a row only gets lighter, because the pointer shows it already.
5. **What says nothing is not there.** No boxes around rows, no signs beside names, no hint for what everybody knows. A thing is said once: what is in a list is not in a bar as well.
6. **Never by colour alone.** Home men are dots and away men diamonds, two players have numbers over their heads, a shot that misses is crossed out.
7. **One way to show a thing.** The table of a match is the same in the pause, at half time and at the end.

## The menus

- **Up and down go through a list. Left and right change what the cursor stands on**, at once, and the picture shows it. The main button does what the row says, or goes on to the next value. There are no lists that open over a page.
- A value in a list has an arrow on either side while it can be changed. Values that stand beside each other (above the pitch on the team page) go on with the main button, because left and right lead from one to the next.
- A page with parts has them in a list at the left and what belongs to one beside it. Right or the main button leads in, back leads out.
- LB and RB turn over the four main pages. Over a match there is only the list of the pause.
- Back is written only where it is not plain, and always with a keyboard and mouse, because it can be clicked.
- The grid: 68 units from the sides, 50 from above and below, on a page of 1600 by 900. Nothing that has to be read is smaller than 19 units, main type is 24.

## Over the match

| Sign | Where | When |
|---|---|---|
| Score and clock | One strip, upper left: the clock, a block of each club, the goals on white | Always, except in replays |
| Advantage, penalty, added time | Beside it | While it is so |
| Crescent on the grass | Under your man, open where the stick points | Always |
| Arrow over the head | The same man | Always |
| Strength of a kick | At his feet | While the button is held, and half a second after |
| Whom a pass would find | Ring under him | While the pass is held |
| Way of the ball, place where it lands, part of the goal | On the grass and in the goal | Only with *Aiming guide*, which is off at first |
| Name, breath, card | Lower corner on your side | Three seconds after a change of man, while he is tired or booked, and while the ball is dead |
| Radar | Bottom centre, steps back when the ball is under it | In play |
| Buttons | Upper right | The first three times a kind of dead ball comes |
| Scorer, card, change | Lower left on the picture itself: crest, name, a rule in the colour of the club | After it has happened |

*Match display* in the settings: **Everything** keeps names of both sides and buttons there all the time, **Balanced** is the table, **Minimal** leaves the score, a name for three seconds and what stands on the grass.

## Cost

What moves with the men (`Hud.quick`) is drawn for every picture. The rest lies on a second board that is drawn again only when something on it changes, and ten times a second for the clock. A card tells its shader only what is new. Put anything new on the calm board unless it follows a man. `--cost=hud` measures it, also without a screen.

## Preference and source

These are choices for how Scores should look (*preference*, see [research](research.md)), made from rendered pictures. Football on Apple TV stands for the score strip, the plain club colours and titles without boxes. Its menus were tried here too, with shelves, glass and rows that grow, and thrown out: they made the game feel like something to watch. PES 2021 stands for a game that is not covered by its own graphics. None of their marks, layouts or pictures are used.
