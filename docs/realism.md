# Real football and FIFA 18 against ours

What real life measures, what FIFA 18 shows and what our game does, read on 26 and 29 December 2026. Only official documents, papers, league statistics, EA's own pages
and known publications count here. It replaces `fifa18.md`, half of whose sources were fan sites and patch lists that nobody could check. No footage could be
watched. What is said about the looks of FIFA 18's menus and match display comes from pictures in published reviews, which were looked at and are not in this
repository, everything else from its makers' and reviewers' words.

## The gaps, by what a player notices first
| # | | Real life | FIFA 18 | Ours before | Ours now | Still open |
|---|---|---|---|---|---|---|
| 1 | Faces | Measured heads, below | Star players from scans, the others made by hand | Twelve variations of the scan of one man, with one skin for all | 36 men with skin and hair from photographs, on necks and shoulders at measured heights | Fewer faces than FIFA, and nobody known |
| 2 | Match camera | Exactly on the halfway line, 12 to 15° above the centre spot, it only turns [1] | Broadcast cameras | 18.7° high, slid along the pitch with the play | It travels along the pitch with the play and keeps the ball and the nearest players in sight, because the owner found the fixed one bad at following. "Television" in the settings is still the fixed one | |
| 3 | Light in the shade | A lit pitch throws light back up | Cinematic grading, true positions of the sun [2] | A fixed colour, at night a third of what a lit pitch returns | Worked out from what falls on the grass | No light that bounces between the stands |
| 4 | Movement | Push-off 7.4 to 7.8 N/kg | A pose from motion capture chosen for every frame [3] | Captured gaits, blended, with key poses on top | Livelier captured walks and runs, four ways of carrying oneself, gestures, six celebrations. A push-off of 7.8 N/kg for a man who is 75 at everything, and up to 9.8 for the quickest starter, so that 90 clearly beats 60 | The largest gap left: FIFA's data base is far larger |
| 5 | Mirror images | Ball, boots and eyes show the lit stands | yes | Only the sky | The stadium from the middle of the pitch | People are not in it |
| 6 | Atmosphere | 8 microphones for the stadium, more by the pitch [4] | Chants by region, crowds in high resolution [2] | Four chants, four calls, all from the middle | From where they happen | The whistle is made by formula; kicks, tackles and the crowd are recorded |
| 7 | Faces of the crowd | All ages | High resolution [2] | Eight drawn people on cards | Sixteen from 18 to 70, four times as sharp | Still cards: they do not turn |
| 8 | People at the line | Coaches of 40 to 60 in suits or tracksuits | yes | Footballers in shorts | Tracksuits, grey hair, folded arms | Their faces are those of players |

## Heads
Distances in millimetres, mean and standard deviation. The first column decides, the others check it.

| | US men of 18 to 29 [5], spread [6] | Spaniards, 22 years [7] | Czechs, 20 to 40 [8] | Iranians, 18 to 25 [9] | Mean of the scans [10] |
|---|---|---|---|---|---|
| Root of the nose to chin | 118.2 ± 7.0 | 120.4 ± 8.2 (from the nasion) | 108.0 (to the pogonion) | 122.7 ± 10.1 | 124.2 |
| Cheekbones | 141.5 ± 6.9 | | 118.4 (other points) | 130.9 ± 4.4 | 144.1 |
| Jaw corners | 119.2 ± 10.4 | 113.5 ± 6.2 | | 111.9 ± 6.7 | 122.8 |
| Width of the nose | 34.3 ± 4.1 | 36.6 ± 3.3 | 34.7 | 33.1 ± 4.9 | 41.5 |
| Length of the nose | 50.5 ± 4.1 | 56.9 ± 4.5 | 53.9 | 47.4 ± 9.8 | 56.8 |
| Mouth | 48.6 ± 4.2 | 51.1 ± 4.8 | 51.3 | 44.3 ± 11.3 | 50.7 |
| Lips, height | | 13.1 ± 3.8 | 14.7 | | 19.2 |
| Between the pupils | 62.9 ± 3.6 | | | | 63.9 |

- African-American men differ from white ones by 7.6 mm more nose, 3.7 mm more mouth and 3.4 mm more between the pupils [5].
- **What makes a face 23 and not 15 or 40** [8]: from the teens to the twenties a man's nose grows by 3 mm and his face by 2 mm, his chin and brow stand out furthest between 20
  and 40, his lips lose a millimetre and a half, and the opening of his eyes shrinks from 10.4 to 9.8 mm. After 40 the nose widens, the lips thin out and the jaw line breaks up.
  The definitive male shape is there after puberty [11].
- **For us:** the heads are 36 men of Microsoft's Rocketbox library (MIT), which its makers modelled as different people: 21 photographs, 15 of which a second man has with other hair, other brows, another skull and a chin of his own. Earlier heads were computed from the table above: from the
  mean of scans, then from one man's scan pulled to these distances. Each number was right and the men still looked like relatives, so the table only checks now.
  Measured at the same places of all sheets, the library's cheeks and jaws are 12 to 17 mm wider than the average of the table and its noses 8 mm longer. Until 0.6.1 `NARROW` and `SHORT` in
  `heads.py` took all of that off, and the sculpture's jaw came on top. Every number was right again, and chins looked alike: the likeness of a finished chin to the man's own was .55 in its
  width. Now they take off a third at most, and it is above .9. The owner saw at once what the table did not: a photograph has to lie on the bones it was taken of. The lids open 11 mm instead of 11.9.

The skull, on US men of 18 to 29 with 62 to 92 kg (1647 men of ANSUR II, public file, computed on 2026-12-31 [31]):

| | Real men, mm | The library's skulls in our size (104 %) with their hair |
|---|---|---|
| Width | 153.6 ± 5.2 | 165.8 ± 7.0 |
| Depth, brow to back | 198.6 ± 6.7 | 214.0 ± 7.6 |
| Ear to crown | 131.4 ± 6.0 | not comparable, see below |
| Eyes to crown | not in the file | 121.8 ± 3.7 |
| Girth of the neck | 385.5 ± 16.9 | |
| Length of the ear | 62.7 ± 4.0 | 54.4 ± 4.1, on the library's own ears |

- **One man for each head:** 36 of these men, drawn so that together they differ as much as all of them do (`SKULL` in `heads.py`), lend our heads their differences from the average. The average
  itself is the library's. Skulls pulled towards the average made relatives of everybody, and the owner saw it at once.
- **Do not measure a skull from the middle of the ear.** The army measures from the tragus. The difference is 15 mm: taken for a fault of the library and corrected, it pressed all skulls flat.
- **Chin:** the profile turns by 129 degrees between the lower lip and the chin [32], where ours turned by 152 to 165. Under the chin it turns by 100 to 117 degrees, and from there to the throat
  it is 37 to 40 mm [32][33].
- **Profile** [35]: from the brow over the root of the upper lip to the chin it bends by 12 to 14 degrees (± 4). Ours bent by up to 19. `profiled` in `heads.py` brings the outliers back.
- **Beards** [34]: 80 to 110 hairs to a square centimetre on the upper lip, 70 to 120 in the middle of the chin, 20 to 40 on the lower cheek. An approximate overview that names no study.

## Neck and shoulders
Heights above the ground in centimetres, for men of the US army with a mean height of 175.6 [22], brought to the 181.8 of our first body.

| | Measured | For 181.8 | Ours |
|---|---|---|---|
| Chin | 152.4 | 157.8 | 157 to 158 |
| Seventh vertebra of the neck | 151.9 | 157.2 | covered by the collar |
| Top of the shoulder | 144.3 | 149.4 | 150.2 |
| Upper end of the breastbone | 143 | 148.0 | covered by the collar |

## Skin
Light passes the epidermis, whose melanin absorbs it (1.3 to 6 % of its volume in light skin, 18 to 43 % in dark), is scattered in the dermis, whose blood absorbs green and blue
(0.2 to 7 %), and comes back [12] [13] [14]. That gives .30 and .05 at 550 nm for light and dark skin. The painted skins of the heads run from about .08 to .34 in green.

## Ball and play
| | Real life | Ours |
|---|---|---|
| Hardest instep shots | 18 to 35 m/s [15] | power shots inside that range |
| Curled free kicks | 24 m/s with 106 rad/s of spin [16] | lift and drag from filmed free kicks |
| Drag | drops to about a third between 10 and 18 m/s | the same |
| Passes that arrive | 78.9 % (2016/17) to 83.7 % (2024/25) in the Premier League [17] | 78 % |
| Passes in a match | 880 to 945 in some 56 minutes of play [17] [18], 16 a minute | 24 a minute, because eight minutes stand for ninety |
| Goals from shots | 10.3 % since 2003/04, 11.9 % in 2023/24, Premier League [27] | 12.6 %, give or take 1.5, penalties apart |
| Shots from outside the penalty area | 31.7 % in 2024/25 [28] | 34 % |
| Fouls that bring a card | 2.7 to 3.7 yellow cards a match up to 2022/23, 4.2 in 2023/24 [29], for some 20 fouls [30]: 13 to 21 % | 20 %, give or take 4 |

## How the ball meets the grass, the frame and a body
Every contact follows Newton's law of impact with friction (`Ball.Hit` in `Physics.cs`): a push of (1 + e) times the speed at which they meet, and friction of at most μ times that push. Two
fifths of the slip as a change of speed end it. The ball is a thin shell of 0.43 kg and 11 cm, moment of inertia 2/3 m R².

| | Formula | Value | Where it comes from |
|---|---|---|---|
| A kicked ball on the grass slides | dv/dt = -μ g, R dω/dt = 1.5 μ g, until v = ω R at 3/5 of the first speed | μ = 0.42 | not measured for a football as far as I could find. Chosen so that passes are as fast on average as in real matches (table below); other balls on turf have 0.3 to 0.6 |
| Then it rolls | dv/dt = -1.15 m/s² - drag | 1.15 m/s² | FIFA's roll test, 4 to 10 m from a ramp of 1 m |
| Drag, in the air and on the grass | 0.053 · C · v², C from 0.45 to 0.17 between 10 and 18 m/s | | wind tunnels, see above |
| Spin in the air | dω/dt = -0.0019 · v · ω: at 25 m/s a third is left after 21 s | | scaled from golf balls and baseballs, for which wind tunnels give 20 to 25 s at 45 m/s ([Nathan](https://baseball.physics.illinois.edu/spindown-rev1.pdf)), by size, mass and moment of inertia. A football's own torque was measured at Loughborough, but the numbers are not open. Until now it lost its spin five times as fast |
| Bounce on the grass | e = 0.68 - 0.012 · speed, at least 0.45 | | FIFA's rebound test, 0.6 to 1 m from 2 m |
| Post and bar | e, μ | 0.7, 0.4 | FIFA's rebound on steel gives 0.8 for a drop of 2 m; a hard shot loses more. The rest is by feel |
| Boot | v = (M (1 + e) · foot + (m - e M) · ball) / (M + m) | M = 2.29 kg, e = 0.7 | instep kicks: 2.29 ± 0.19 kg, 0.67 to 0.75, ball 1.39 to 1.48 times as fast as the foot [24]. Ours: 1.43 |
| Forehead | the same | M = 5 kg, e = 0.7 | 0.7 ± 0.11 for standing headers [25]; the mass of a head with a stiff neck is an estimate |
| Shins, thighs, chests, gloves | e, μ | 0.4, 0.4 | no source found, by feel |

## Passes and saves
| What | Real | Ours |
|---|---|---|
| Speed with which a pass leaves the foot | 16.2 m/s on average, matches of one Swedish club [23] | along the ground 11, 15, 18 and 21 m/s for 6, 12, 20 and 30 m |
| Shots on target that are saved: all, from inside, from outside the penalty area | 69, 60, 85 % [26] | 66 % of all in matches. By distance and level see `Keeping`: at Professional 66, 76 and 77 % of a person's shots into a corner from 12, 16 and 20 m |

## Television
- 42 cameras at the World Cup of 2022, eight of them for slow and four for very slow motion [4] [19]. The director of its final wants fewer cuts away from the main camera, because
  the picture is sharp enough to see the players, and often one slow replay is enough [20]. Ours cuts only when play stops.
- Floodlights: 4200 to 6200 K [21], and the cameras are balanced to them. Ours are white for that reason; they were bluish.

## What could not be found
How FIFA 18's ordinary players look close up, in numbers: only words. Lengths and order of FIFA 18's replays. Measured spectra of referees' whistles.

## Sources
1. UEFA, [Regulations of the Champions League 2025/26, E.2.1](https://documents.uefa.com/r/Regulations-of-the-UEFA-Champions-League-2025/26/E.2.1-Main-cameras-Online). FIFA asks for the halfway line too: [Stadium guidelines 6.2](https://publications.fifa.com/fr/football-stadiums-guidelines/technical-guideline/main-user-groups/media-and-broadcast/)
2. EA, [FIFA 18 Immersive Atmospheres](https://ea.com/games/fifa/news/fifa-18-immersive-atmospheres)
3. EA, [Real Player Motion Technology](https://ea.com/games/fifa/news/fifa-18-real-player-motion-technology); [Gamereactor, first look](https://www.gamereactor.eu/fifa-18-first-look/)
4. Sports Video Group, [World Cup 2022 coverage](https://www.sportsvideo.org/2022/11/18/fifa-world-cup-2022-overview-of-fifa-world-cup-match-coverage-plans)
5. Zhuang et al., Ann. Occup. Hyg. 54 (2010) 391, [CDC](https://stacks.cdc.gov/view/cdc/187926)
6. Zhuang and Bradtmiller, [Survey of US respirator users](https://nap.nationalacademies.org/resource/11815/Anthrotech_report.pdf), 2005, table 8
7. Menéndez López-Mateos et al., BMC Oral Health 2019, [PMC6714104](https://pmc.ncbi.nlm.nih.gov/articles/PMC6714104)
8. Sci. Rep. 12 (2022) 21821, [PMC9759541](https://pmc.ncbi.nlm.nih.gov/articles/PMC9759541)
9. Iranian students, [PMC5878156](https://pmc.ncbi.nlm.nih.gov/articles/PMC5878156). Some of its values contradict each other, so it only serves as a check
10. University of Southern California, [ICT-FaceKit](https://github.com/USC-ICT/ICT-FaceKit), measured on the mean head
11. 1555 people of 3 to 25 years, [PMC4841054](https://pmc.ncbi.nlm.nih.gov/articles/PMC4841054)
12. S. L. Jacques, [Skin Optics](https://omlc.org/news/jan98/skinoptics.html), Oregon Medical Laser Center
13. S. Prahl, [Haemoglobin](https://omlc.org/spectra/hemoglobin/summary.html), Oregon Medical Laser Center
14. J. Biomed. Opt. 25 (2020) 085003, [PMC7443711](https://pmc.ncbi.nlm.nih.gov/articles/PMC7443711/table/t001)
15. Review of instep kicks, [PMC3786235](https://pmc.ncbi.nlm.nih.gov/articles/PMC3786235)
16. University of Sheffield, [Surface geometry and trajectories](https://eprints.whiterose.ac.uk/98036/1/J_2010_The%20effect%20of%20surface%20geometry%20on%20soccer%20ball%20trajectories%20%28accepted%20version%29.pdf)
17. Premier League with Opta, [passes by season](https://www.premierleague.com/en/news/4426039/opta-analyst-on-long-balls-long-throws-key-tactical-trends-spotted-in-2025-26-season)
18. Opta Analyst, [ball in play in the top five leagues](https://theanalyst.com/2024/10/playing-styles-top-five-european-leagues-stats)
19. FIFA, [cameras for the video referee](https://ipt.fifa.com/innovation/world-cup-2022/video-assistant-referee-var)
20. SVG Europe, [Laurent Lachand on directing the final](https://www.sportsvideo.org/2022/12/15/live-from-fifa-world-cup-in-conversation-with-world-cup-final-director-laurent-lachand/)
21. UEFA, [Stadium Lighting Guide 2023, colour temperature](https://documents.uefa.com/r/UEFA-Stadium-Lighting-Guide-2023-2023/Colour-temperature-Online)
22. Gordon et al., 2012 Anthropometric Survey of U.S. Army Personnel, NATICK/TR-15/007, 2014: men
23. [Controlling ball progression in soccer](https://arxiv.org/pdf/2210.16474). Taken from the summary of a search: the paper cannot be opened from here
24. Studies of instep kicks, [PMC4234773](https://pmc.ncbi.nlm.nih.gov/articles/PMC4234773) and [PMC3786235](https://pmc.ncbi.nlm.nih.gov/articles/PMC3786235). Taken from the summary of a search: the papers cannot be opened from here
25. Conference on Biomechanics in Sports, [restitution of a headed ball](https://ojs.ub.uni-konstanz.de/cpa/article/view/3900/3617), from a summary as well
26. Soccerment, [The Vitruvian Goalie](https://soccerment.com/?p=4641), from a summary as well
27. Premier League with Opta, [shot conversion](https://www.premierleague.com/news/4027257)
28. Opta Analyst, [shots in the Premier League 2024/25](https://theanalyst.com/articles/premier-league-2024-25-shot-data)
29. Opta Analyst, [yellow cards and suspensions](https://theanalyst.com/eu/2024/10/do-premier-league-suspension-rules-need-changing)
30. Premier League, [fouls in 2018/19](https://www.premierleague.com/news/1225606)
31. US Army, ANSUR II, 2012, public file of the men, [copy](https://github.com/senihberkay/US-Army-ANSUR-II), computed with the men of 18 to 29
32. Tables of the profile of the lower face, [PMC4598381](https://pmc.ncbi.nlm.nih.gov/articles/PMC4598381/table/T2), from the summary of a search
33. Japanese men with a normal bite, [throat length and angle](https://www.jstage.jst.go.jp/article/jjjd1991/9/2/9_2_37/_article/-char/en), from a summary as well
34. [Beard hair: structure and density](https://www.keratin.com/hair-biology/beard-hair-biology-structure-density-growth-rate), from a summary as well
35. Turkish and European-American young adults with well balanced faces, [convexity of the face](https://media.dent.umich.edu/labs/mcnamara/files/Ethnic%20differences%20in%20the%20soft%20tissue%20profiles%20of%20Turkish%20and%20European%E2%80%93American%20young%20adults%20with%20normal%20occlusions%20and%20well-balanced%20faces.pdf), from a summary as well
