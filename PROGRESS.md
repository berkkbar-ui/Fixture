# Progress

Written so that a fresh session can go on from this file and AGENTS.md alone. Evidence is in the commits, the tests and the runs on GitHub. Trust none of it without a look.

## 0.5.0 (28 December 2026, branch `cursor/play-feel-050-4677`)
- Codex reviewed 0.4.4 and left no branch. This version is the play fixes from that review.
- Tackle while their pass is travelling. A pending kick expires instead of renewing. Protocol 15.
- A cut keeps some grip for the new way. After 0.40 s a 75 turns 0.31 m the new way, where 0.4.4 went none. The hold sets the ball again when it lengthens the backswing.
- A kick starts on the press. Through balls look for a runner. Receivers keep more of the stick except on a through ball. A free-kick run-up still takes the power of the hold.
- Restart drops a waiting kick. Defenders do not press the taker before the dead ball is struck.
- Taking a man on, measured again: straight 35 beaten and 114 tackled, round 109 and 69, of 240.
- Through balls kept 83 % after the first touch, against 85 % before.
- Over 80 matches: 0.81, 1.09, 1.52 and 1.77 goals at 3, 4, 5 and 6 minutes. The 3-minute figure is under the 0.94 target of AGENTS.md.
- No new clips for first touches, tackles or keepers.

## 0.4.4 (27 December 2026, branch `improve/play`)
- A person can tackle on every level: when he runs at the carrier the computer takes 54, 40, 28 or 18 ticks to answer, from Beginner to World Class, and then makes the same choice as before.
- Ground passes leave at most 26 m/s, lofted balls 28. A long ball needs a reason. He does not shoot with his back to the goal.
- A through ball goes to a man ahead of the ball who is running on, into space past the last defender.
- Beginner and Amateur keepers react later and misread more. Professional stays at the measured save rate.
- CPU shots pick from five places across the goal. `Netplay.Protocol` is 14: match results change.
- Over 80 matches of each length: 1.04, 1.21, 1.54 and 1.76 goals at 3, 4, 5 and 6 minutes.

## 0.4.3 (27 December 2026, released; branch `claude/exciting-tesla-149alk`)
- **One press played two passes** in 0.4.2: in 14 of 22 passes and 9 of 21 through balls the receiver played the ball on with the same press. `Game.Follow` only dropped a press if the man who kicked was still selected, and a
  pass hands the buttons over in the same tick. That was always wrong, but a press lives for 18 ticks and a kick used to take 19, so it never showed. Since 0.4.2 a kick takes 15.
- No check saw it, because they gave their orders to the match and went round `Game.Follow`. The scenario `Buttons` now plays whole matches with the keyboard through the game (`Once`): 0 of 46 since the mend.
- Only the picture's side of the game changed: match results, reference hashes and `Netplay.Protocol` are those of 0.4.2.
- Epic 52131190535 failed because the Online matches and the packaged games used the same lobby codes. The second packaged match still played through. Mac 52131184019 never got a machine: GitHub cancelled both jobs after 15 minutes.

## 0.4.2 (27 December 2026, merged and released at the owner's word; branch `claude/exciting-tesla-149alk`)
The owner's list: computer, tackling, keepers, dribbling, passing, physics, floating ball, animation, pace, menus, sound, collar. Before is 0.4.1, after is this branch. Results of matches change, so
`Netplay.Protocol` is 13 and 0.4.1 cannot play this version online.
- **Computer**: an idle carrier is challenged within 2 s in 66, 84, 84, 91 % of cases from Beginner to World Class (was 24, 30, 34, 30); interceptions of the passes it could reach 56, 62, 70, 76 % (was 43, 47, 38, 37).
  Looking two passes ahead was measured at 51 % of the expected goals against a side that does not, which is no difference.
- **Tackling**: from the front 72 to 82 % won (58 to 67), from behind 21 to 33 % (24 to 28), ball kept afterwards 70 to 75 % (60 to 68), 3.4 to 4.8 fouls a match (7.4 to 9.5), 16 to 27 % of them booked (64 to 71).
- **Referee**: of 1200 halves 9 end with a shot in the air and 1 during an attack (was 5 and 48 of 240). Play stands still for 1.4 s after a foul, 1.5 s after offside and 3.5 s for a card.
- **Keepers**: a Professional saves 72, 82 and 85 % from 12, 16 and 20 m, Beginner 33, 52, 59, World Class 86, 94, 94. They were tuned to the events of real matches in an open data set whose terms ask for its owner's
  logo wherever numbers from it are shown. The owner wants nobody else's logo, so docs/realism.md no longer shows them and names other sources.
- **Dribbling**: turn of 90 degrees at a jog .98, .86, .78 s for men of 60, 75, 90 (was 1.52, 1.32, .83), at a sprint about 1.0 s (was 1.43 or never), 180 degrees at a sprint 1.2 s.
- **Passing** with a keyboard: to the man who was meant 82 % on the ground (76), 70 % through (66), 59 % chipped (45), 57 % loft (53); they arrive with 10.2 m/s (8.3); the kick comes 15 ticks after the button (19).
  A pass towards nobody goes as far as the button was held, 12 to 35 m; it used to be hit at some man 30 m away and ran 52 to 57 m. A flatter lob would reach 64 % instead of 55, but it comes in at 10.7 m/s and
  `Assistance.WhatArrivesIsNoHarderToControl` wants less than 9, a number from the old game and not from football. No test of `Flight` is against it: these notes were wrong about that.
- **Shooting**: an empty goal is hit 96 to 99 times of 100 from 8 to 19 m (68 to 76). Who takes a pass without an order takes it away from the nearest opponent and holds it there for a second and a half.
- **Floating ball**: nothing moves the ball but a contact. No jump above .13 m along the ground or .07 m in height (was .78 and 1.1 m). The boot meets it within 3 cm in the picture.
- **Animation**: a foot planted outside the turn, lean and push-off for every sharp turn (`Player.Cut`, `Athlete.TrackCut`). Made in code from the clips that exist. **No new clips** for first touches, tackles and keepers.
  Joints snap 9 times a player and minute (limit 10; 17 before the turns were drawn). Forcing the stride onto the planted foot within a few ticks made it 295 and broke dribbling and passing: steps only hurry a little.
- **Restarts**: goal kick 2.3 s after it is given (3.0), free kick far from goal 2.0 (2.9), throw-in 2.8 (3.1), corner 5.0 (5.2).
- **Balance**: 1.28 goals at 4 minutes a half over 400 matches after the last change. The other lengths, the clubs and 85 against 75 were last measured one change earlier: .78, 1.41 and 1.72 goals at 3, 5 and 6 minutes
  and 74.6 % for the better side (limit 75). The owner wanted the release and no more measuring.
- **Tests changed with the owner's permission**, all limits as before: `Flight.TurfPassesTheRollAndTheReboundTest` starts with a ball that rolls already, `Moves.AKeeperPutsTheBallDownToPlayOn` gives the ball half a
  second to drop, and the programmed attacker of the scenario `Networked` shoots from 18 m instead of 26, because a match without a goal has no replay to look at.
- **A substitute and the picture**: drawing him, also in a replay, wiped what `Athlete.Memory` held of the man on the pitch, so that the tape of an online match differed. `Tape.Load` clears it now, once a match.
- **Not checked for this version, at the owner's word**: the Mac (`mac.yml`), matches between two machines (`epic.yml`) and the first touch on film.
- "Handle is not initialized", seen in two Builds: Godot 4.8 loaded a body or head while .NET threw its old copy away. `Athlete.Model` keeps them loaded.
- **Arms** make room for the two nearest men and not only one, since two defenders close in at once: inside somebody in 1.73 of 1000 pictures (limit 2; 2.36 before).
- **Menus**: every page and the match display like the home screen. **Commentary** is gone at the owner's word. **Sounds** are recordings with several takes; the whistle is still computed, and nobody has listened: they were judged by their spectra.

## 0.4.1 (26 December 2026, released; branch `claude/upbeat-ritchie-6peucm`)
Nothing is merged or released before the owner has seen it: first the home screen, at the end pictures of the players up close.
### In 0.4.1
- **Player models, finished properly**: faces, necks, hair, eyes, hands, body proportions, posture and kits.
- **Home screen**: no tabs, no pictures on the tiles, smooth and clean tiles, the player well lit and not covered. The menus are to feel like FIFA 21, dark, clean and modern, in colours and a style of our own. Play itself stays aimed at FIFA 18.
- **Match balance**: goals and shares of the clubs within the targets of AGENTS.md.
- **Two bugs**: a replay named whoever had come on for the scorer; online, orders of the bench were lost when the line lagged, and the wrong man was replaced.
- The full check comes last: every test and scenario, Build, Epic both ways, the speed comparison with 0.4.0, texts.
### The heads (26 December 2026, by the owner)
- 33 men, all white, at the owner's wish. 21 are the library's own (`MEN` in `sources.py`); 12 are mixed (`MIXED` in `heads.py`: whose skin, whose shape and how much of it, whose
  brows), as the library has no more young ones. 33 to 36 are not in the game and only lend hair, brows or shape.
- Short normal hair for everybody: no curls, dreadlocks, afros or mops. `HAIR` gives a man the skull, ears, neck and hair of another one.
- Proportions come from measurements (`NARROW`, `SHORT`, `JAWS`, `OPEN`; docs/realism.md). Everyone keeps his own differences.
- Not older than 26: folds beside the mouth, bags and grey stubble are shallower (`YOUNG`, `FOLDS`, `SHAVED`). But masculine: strong brows and jaws and a trace of stubble stay. More
  smoothing than this looked like wax, and the owner said so.
- The look at rest is balanced, neither stern nor soft (`EASE`). Brows further down were too stern. A smile and pressed lips at rest thinned and pulled the mouths: turned down.
- Shadows make the face. Against the green light from below, `head.gdshader` turns the normals of what slopes down upwards, but only in the eye sockets, and a little at the upper lip
  and the wings of the nose. Over the whole face it took away jaw, nose and lips, and everybody looked like dough: turned down.
- The relief of the library also holds the broad shape of its own heads. On ours it made grey dents in the cheeks and crooked mouths, so only what is fine stays there (`cheek`, `even`).
- The eyes are to look awake, nobody clueless: lids at 10.1 mm on average, no white above or below the iris, a dark line at the roots of the lashes, one small glint, inner ends of the
  brows not drawn up (`CALMER`). Brows and lids do not count as hair in the sheets, or they take the dye and get edges in blocks; the green light from the grass is kept out of the sockets.
- Tried and taken back: hair as strands in thin layers over the head. It blurred the photographed hair and grew on the ears.
- Necks: `necked` and `throat` carry the colour of the lower face on over the neck. Its foot has the weights of the collar (`follows`), or skin comes over the edge of the shirt.
### The full check so far
- Build 52023140072 found 11 failures that the pictures did not show. Causes: legs that stay almost straight while running made knees jerk twice as often (`Plant`: straight only at
  rest); hands on knees with too little bend; orange and lime alike for the colour-blind (`Amber`); on the first page Down led past Play online, so it now stands in the middle.
- After that Build 52030069591 (567dfc4) passed whole: 257 unit tests, all scenarios, the trial match, the packages on Windows and Linux, the simulation on ARM.
- Epic 52031482879 and 52031480976, both ways between Windows and Linux: 20 matches each ended with the same score and checksum on both machines, poor lines included, and the
  packaged games of that Build played each other.
- Epic 52082419008 lost match 19 on 27 December: after a gap in one direction the side that ran ahead had 104 commands unconfirmed and a packet held 101, so the other refused them all.
  0.4.0 has this too. Now `Unconfirmed` follows from `Horizon` and `Delay`, and `AGapInOneDirectionIsBridged` watches over it. Epic now plays four matches at a time, all parts at once.
- Mac 52031484746: the package passed on an Intel Mac. GitHub had no machine with Apple's processor, as every time before; the run counts as failed only for that.
- Time for a picture against 0.4.0, drawn by the processor, television camera, 1280 x 720: in play Low 963 against 966 ms, Medium 2082 against 2145, High 4815 against 4388 (10 % more);
  a scorer close up Low 1768 against 1749, Medium 4483 against 4193 (7 % more), High 13250 against 13128. The limit is 15 %.
### Moved to 0.4.2 by the owner
- Refactoring of the whole code.
- Better turns.
- The referee.
- A smarter computer.
### To know
- `Netplay.Protocol` is 11: play has changed since 0.4.0, and the two versions cannot play each other.
- Balance on GitHub (600 and 400 matches each): 0.86 to 0.90, 1.21 to 1.25, 1.51 to 1.58 and 1.85 to 1.87 goals at 3, 4, 5 and 6 minutes a half, about 3 % under the targets
  and within the scatter; every club 49 to 51 % of the goals; 68 % for 85 against 75. The golden hashes were renewed after that.

## The owner's instructions (26 December 2026, 00:31 to 00:40 in Istanbul; they replace everything before)
**The job.** Finish 0.4.0 and release it entirely alone: no questions, no approvals, no choices between pictures. Whatever would have been asked is researched, decided and
written down here in one line with its reason. Work silently and send one report at the very end, or if nothing at all can go on. Commit and push often.

**The goal is real-life realism, and FIFA 18 is the benchmark** (not FIFA 21 as before). Real life decides what is right. FIFA 18 decides the level to reach and how it feels to
play, faces and TV presentation included. FIFA 13 is the least that will do (01:43). Research every area in detail before building it: faces of men aged 19 to 26, skin, eyes, hair, movement, ball physics, tactics, match
statistics, TV cameras and replays, stadium light by day and night, sound. No numbers from memory. Rank the gaps between real life, FIFA 18 and ours by what a player notices
most, and work from the top. Build only what can be seen, heard or felt.

**Every part of the game is to be modern, beautiful and a pleasure to play** (01:41): improvements all the way through, menus included, no shortcuts and nothing half good.

**Sources.** Only very reputable ones count: official documentation, IFAB, FIFA and league statistics, papers and universities, EA's own pages, well-known sports, game and
technology publications. Forums, wikis, fan sites and unknown videos may give a lead, never proof. Important numbers need two independent sources, with links. Downloads only from
the official source or an official registry (NuGet, PyPI, the project's own GitHub releases), with a clear licence. If there is no good source, say so.

**The heads, fundamentally.** Not compact, long, round, narrow, soft or hard, but realistic. Start from the whole head: skull, jaw, neck, ears, then eyes, nose and mouth in the
right place and size, then skin and hair. If the base is wrong, replace it. Proportions come from published measurements of real men aged 19 to 26 with their natural spread and
different backgrounds, and every head lies within the real range in all of them together. The twelve differ as real people do: some longer, some rounder, some broader, nobody
extreme, nobody to one recipe. Good-looking, not rugged, waxy or childish, all twelve of one quality. Check front, three-quarter, side and from behind, bald first and then with
hair, next to real photos and FIFA 18; then alive: blinking, looking around, shouting, smiling, in the match and in a replay. The test: would someone take this for a photo or a
TV picture of a real young footballer at first glance? If not, find what gives it away and mend that cause. Hair, eyes, skin and shaved head may stay if they still look real.

**Then, in this order:** 1. the hang on closing and whatever else is broken. 2. TV presentation: coaches, substitutes, crowd, replays that show the goal. 3. Picture: bounced
light, reflections in ball and boots, calmer edges with no trail behind the ball, haze at night; each goes in or gets a short reason why not. 4. Efficiency, all the way through.

**Efficiency.** Measure 904f03b against the latest commit: same machine, same views, Low, Medium and High. Low no slower, High at most 15 % slower; if over, make it cheaper
before adding more. Know the cost of every new visual feature, expensive ones on High only. Also memory, start-up, package size, cost of a tick and the slowest frames (goals,
replays, cuts). The test machines have no graphics card: never claim a frame rate for a real PC.

**Judging.** Harder than the owner would. If an approach fails twice, change the approach. If a second, really different one fails too, keep the best result, name the gap in the
report and move on. Never in circles, and nothing is good because one is tired of it.

**Release 0.4.0 as a beta without asking, once all of this is true for one commit on main:** 1. Build is green: every test, all systems, packaged games, no errors at 30, 60 and
120 fps. 2. Epic is green on every job, Windows and Linux hosting in turn, packaged games included. 3. Goals and club balance measured again and within the targets, speed limits
met. 4. The game closes cleanly every time. 5. `releases/v0.4.0.md` is true line by line and names what was never tried on a real machine. Then `publish.yml` from main with that
Build's id, first without publish, then with it, and check the public page and the downloads. If a point fails, mend it, never publish around it. A visual gap that is named does
not block the beta. A broken, slow or out-of-sync game does.

**Never, not even to finish:** spend money or use paid or "large" runners, delete branches, change who can see a repository, discard uncommitted work, force-push, loosen, skip or
delete a test, lower a target, put keys or Epic's SDK in the repository, a public artifact or the chat, use EA assets, a real player's face, real clubs or brands, put reference
pictures in the repository, break online sync, change match results without saying so. If the job needs one of these, leave that part out and tell the owner at the end.

**Access.** The owner cannot follow manual steps, only press a button that the app shows. If there is no button, find another allowed way or leave it out and note it here. Never
get around a refusal, never ask for more than the job needs. The keys for Epic and for publishing are secrets of GitHub Actions; the workflows use them.

**Code standard, for everything touched** (replaces the older M2). Mathematical, scientific, clean, logical. Physics, movement, probabilities and proportions come from a formula or
measured data, with formula, units and source in one line. Every constant has a name, a unit and a reason; what is tuned for feel says so. Prove it against a known result, a
measurement or a limit case, with enough samples and the uncertainty. Same input, same output; calculation apart from drawing, input, files and network; one function one thing,
one fact one place; no dead code, duplicates, special cases that hide a bug, swallowed errors or temporary fixes. The simplest correct solution, comments say why. Clean what is
touched anyway, then the worst places (`footballer.py`, `AthletePose.cs`, `Checks.cs`, `Decisions.cs`). Cleaning keeps checksums identical and is no slower. A wrong formula whose
mend changes results is a commit of its own, explained, measured again, with `Netplay.Protocol` raised. Small commits, and the release does not wait for beauty.

**Speed of the work.** Anything in this project that slows development may be changed without asking: code, assets, scripts, tools, workflows, structure, notes, older rules about
how to work, with the reason in one line. Commit before every larger change or deletion. Tests may get faster or better, never weaker; a wrong test is corrected with the reason
in the commit. While working run only what a change affects, everything before the release. Keep logs and output short.

**The report at the end:** what is released, the pictures and one goal clip with all three replays, what is still below FIFA 18, what failed, what was skipped, what nobody could
test.

## Decisions, one line each
- .NET 11.0.101 comes from Ubuntu's own archive (26.10, in a root of its own), because Microsoft's download site is blocked here and conda-forge is no official source.
- The unit tests and Lab run on GitHub's free machines (`build.yml` and `lab.yml` on this branch), because nuget.org is blocked here and there is no button to allow it.
- The heads leave MakeHuman for ICT-FaceKit (University of Southern California, MIT licence): a head with ears, neck, teeth, eyes and lashes, 100 shapes measured from scans of
  real people and 53 expressions. Tuned numbers on a MakeHuman head failed in every round, and there the variation between people is drawn, here it is measured.

- The heads are done: twelve men drawn from measured spreads (`docs/realism.md`), judged from the front, three quarters, the side and with a smile, bald and with hair.
- The hang on closing was the engine's: its worker pool waits for ever if it is told to end while work is queued. The game now drains the queue first (`Game.Closing`), and
  every check ends with a full queue on purpose. Before 3 of 3 hung, now 5 of 5 close,
  and so did every packaged game in four runs of Epic.
- With two or three worker threads the engine could also block before its first picture (4 of 4 on a machine with two cores), so the project asks for eight.
- The television camera stands on the halfway line, 14.6° above the centre spot, and only turns: UEFA's rule. It used to slide along the pitch.
- Bounced light is in: the shade is lit by what falls on the grass and comes back. No ray tracing or probes over the pitch: the gain cannot be seen from the stand.
- Mirror images are in on Medium and High: one picture of the stadium from the middle of the pitch, for the ball, the boots and the eyes. People are not in it.
- Haze at night is in as plain fog. No beams of light through it: they cost a pass over the whole picture, and a broadcast on a clear night shows none.
- Edges stay with MSAA and SMAA. The engine's smoothing over time (TAA, FSR 2) drags a trail behind a fast ball, which is what the owner did not want.
- Pictures are drawn here by the processor, since the ones drawn on GitHub cannot be downloaded from here (its storage is blocked and there is no button for it).
- The whistle is worked out from the three pipes of a referee's whistle. No free recording from an official source could be reached.

- Whoever only stands folds his arms or puts his hands on his hips (captains on the page of the teams, coaches), instead of standing like a dummy.
- Coaches and substitutes wear tracksuits, made in the shaders from the parts of the kit, because a model of its own would cost memory for two seconds of picture.
- The crowd is drawn anew: sixteen people from 18 to 70 instead of eight, four times the resolution, no emblems of MakeHuman on their shirts, no hair over their eyes.
- Efficiency against 904f03b, same machine and view, drawn by the processor. Television view: Low 2.48 and 2.54 s then, 2.50 and 2.43 s now; Medium 4.48 and 4.46 s; High
  26.9 and 29.7 s (+10 %, with the new camera, which shows more of the stand). A face that fills the picture at High: +6 %. Low had become 3 % slower, so it draws two shadow
  maps instead of four and coarser bodies. Graphics memory at Low 404 and 434 MB, the three packages 587 and 633 MB, work per picture and slowest pictures the same.

## Found false or open on 26 December
- The repository with the source is public, not private as noted below under P. The packages of a Build are sealed, so nothing of Epic lies open.
- Run 51824197816 of Epic failed: its packaged games passed, the test program crashed on Linux. The mend, 37dbbe9, has held in
  four runs since, both ways: 51869408390, 51869410247, 51890681591 and 51890683554, sixteen matches and the packaged games, every checksum the same.
- Goals and balance after the penalty changed (Lab 51851159350, and again 51889769193 on main): goals .94, 1.22, 1.61 and 1.90, clubs 45.1 to 50.3 %, 85 against 75 72.7 %, a tick 8.74 µs without memory.
  All within the targets, and nothing in the simulation has changed since.
- Vibration and sound from where it happens are checked now (scenario `Sounds`): every kick is heard from where the ball was played, and every shot shakes the right pad.

## To do
- [x] Research with sources in `docs/realism.md`, ranked. `docs/fifa18.md` is gone: half of it rested on fan sites
- [x] The hang on closing
- [x] **Heads:** new base, twelve men, skin, eyes, hair, expressions
- [x] **TV:** three replays that show the goal, seen in a film of one; coaches, substitutes and crowd made new
- [x] **Picture:** bounced light, reflections in ball and boots, calmer edges, haze at night
- [x] **Efficiency:** 904f03b against now on Low, Medium and High; memory, package, slowest frames
- [x] Epic both ways on the final commit bafa45a with the packages of Build 51896099569: 51897147210 and 51897148992, both green
- [x] 0.4.0 is out as a beta since 26 December 2026, 09:14, with the packages of run 51896099569 (Publish 51907631340). On 26 December at 09:08 the owner agreed to it: every version so far is here, and `RELEASES_TOKEN` may only read
  football-kick-off (run 51899373451). The workflow now uses its own token.
- [x] The Mac package started and played on a Mac with an Intel processor (Mac 51907459594), without a screen
- Apple's processor: not asked for any more. GitHub gave none to any run so far.

## Done
- **O3** (before X4 and the penalty changed the match): 20 full matches in a row between Windows and Linux on ARM64 over Epic, 5 of them on a poor line, every checksum the same on both (run 51815171305).
- **H1 to H4**: three looks tried, and the sash with the crest is in, because it alone is about the player's own club. Home screen, studio at the choice of teams,
  code, break, ready, rematch. A mode more is one line more.
- **O2, P2, X2, H5 to H7**: the packaged games played each other over Epic with Windows as host and as guest, four matches with the squad break stayed the same on both, and
  every game ended with exit code 0. **Run 51824199960 passed, but run 51824197816 failed:** its packaged games passed, while the test program crashed on Linux, because it ended
  itself while Epic's service was running. The mend (37dbbe9) has never been tried over Epic, so this counts only once a run on the final build is green.
- **X4**: defenders need 0.30 s down to 0.18 s by level to see a kick, and misread some. Close to goal they guess instead. It changes match results on purpose: goals .94, 1.22,
  1.61 and 1.90 at 3 to 6 minutes a half (at most 8% under the baseline), clubs 45.1% to 50.3%, 85 against 75 72.7%, penalties 77%, fouls 1.34 instead of 1.47.
- **T6**: 23.0% of normal and 20.9% of power shots from 18 m go in, over 4000 of each.
- **Research**: how FC 27 handles stats (`docs/fc27.md`).
- **S Stats**: 44 players with permanent stats, positions, roles and strengths. Clubs even to within 46 to 54%, 85 against 75 scores 71%, goals within 5 to 8% of the baseline.
- **A Animation**: joint jerks 49 → 9 per player per minute, feet that slide 6.9 → 0.9, at least three forms of shots, tackles, falls and celebrations.
- **F, V, C**: 20 of 20 random close-ups without a fault, the five largest gaps in presentation closed, every move in the guide tested on keyboard and controller.
- **T Shooting**: power shot, free-kick and penalty markers, computers score 78% of penalties.
- **U Menus**: contrast 4.5 : 1, colours for colour blindness, every row with keyboard, controller and mouse.
- **P Pipeline**: Windows, macOS and Linux packages, no errors at 30, 60 and 120 fps.
- **Y Shortcuts**: checks that could pass on failure, swallowed errors and forced exits are gone, and two bugs behind them mended. What stays, and why, is said where it stands
  in the code (`Settings.Tested`, `Controls.Pretended`, `Foresight.Blind`).
- **X Code review**: late answers from Epic (X1), a file for a match that came apart (X3), pinned images and actions (X5).
- **Security**: false clocks in packets and a host who sends another match than the agreed one are refused, and whoever does not take a kick within 15 seconds has it taken by
  the computer, each with a test. The build fails if a token gets into a package. No key or token was found in the repository, its
  history or the logs of the two builds searched. The game itself holds Epic's client keys, as Epic intends, and they allow no more than a player needs.
- **L**: licences, credits, privacy, first launch, no free code signing to be had.

## Left out, and why
- Seen and not mended: at night a fine pattern of dots in the shadows under noses and chins in close-ups, and folded shorts that show under the coaches' trousers.
- M4 (new voices, fonts, recordings) and "nothing from before 2026": dropped by the owner.
- Proof on Apple's processors: not asked for any more. The Mac package is built and named as untested.
- Tournament, career, transfers, player growth, card packs, substitutes: not wanted.

Baseline (69a3a76), 400 matches with 4-minute halves: goals 1.35, xG 0.96, shots 9.86, corners 1.45, fouls 1.53, penalties .07. Goals of the old rules with today's
generator: 0.99, 1.32, 1.72, 2.05 at 3, 4, 5 and 6 minutes a half.
