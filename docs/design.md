# Design

What every page and every sign over a match follows. Colours and measures are in `Palette.cs` and `Painter.cs`; the check `Colours` holds them to their contrast, for four kinds of colour vision.

## Principles

1. **The football comes first.** On a page the clubs, the men and the figures are what is large. Over a match everything is as small as it can still be read from a sofa.
2. **Colour belongs to the clubs.** The rest is black, white and grey. A club is its crest on a plain block of its colour, everywhere: before a match, in the score, in the pause, on a man's card. No glow, no colours that run into each other. Yellow and red are for cards and warnings.
3. **White is where you are.** What stands under the cursor is white with dark type and a little larger; a club keeps its colour and gets a white line. It is there at once, and where it was fades within a tenth of a second. Under a mouse it only gets lighter, because the pointer shows it already.
4. **What says nothing is not there.** No hint for what everybody knows, and nothing said twice on a page.
5. **Never by colour alone.** Home men are dots and away men diamonds, two players have numbers over their heads, a shot that misses is crossed out.
6. **One way to show a thing.** The score and the figures of a match are the same in the pause, at half time and at the end.

## The menus

- The first page is one view over the stadium: who plays whom, *Kick off* and both line-ups on rounded buttons, and a row of six tiles for the clubs and how the match is played. Both captains stand at the right.
- Pressing a tile puts its choices in the place of the row. What the cursor stands on is seen at once in the picture, a press keeps it, and back leaves all as it was.
- The settings are one list with a heading for each part. It moves along with the cursor. The main button opens a value and confirms it, and back leaves it as it was, so scrolling never changes anything.
- A direction only moves the cursor.
- The pause, half time and the end of a match have the same page: the score where the names were, what can be done under it, the line of its time with goals and cards, and seven figures.
- LB and RB lead along the capsule at the top, on the main pages and over a match.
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

These are choices for how Scores should look (*preference*, see [research](research.md)), made from rendered pictures. Football on Apple TV stands for the score strip, the plain club colours and titles without boxes. The owner chose the menus on 30 December 2026 from three versions: these, those of 0.6.0, and plain lists without tiles. PES 2021 stands for a game that is not covered by its own graphics. None of their marks, layouts or pictures are used.
