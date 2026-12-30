# Fixture

An 11-a-side football game: a deterministic simulation in C# (.NET 11) and a Godot 4.8 .NET front end. Real football decides what is right, and FIFA 18 is the level to reach. It has to look and feel like the product of a big company: calm, precise, nothing homemade and nothing that looks made by a machine.

PROGRESS.md says where the work stands and what is decided. What it does not say and this file does not forbid is yours to decide.

## The fast way
~~~sh
bash tools/setup.sh                          # once on a bare Ubuntu: .NET, Godot, a software graphics driver. A minute or two
python3 tools/check.py                       # builds, then checks what your changes touch, side by side. While working
python3 tools/check.py Tackling Everyone     # only these. "list" names them all
python3 tools/check.py all                   # everything. Once, before a push that is meant to be merged
~~~
- **One change, one look, next.** Write the change, run what it touches, look at one picture of it, go on. Do not measure the whole game after every step, and do not write about what can be seen in the code.
- **See it in seconds, not minutes.** The cheapest view that shows the fault is the right one:

| What changed | Look at it with | Takes |
|---|---|---|
| Menus, match display | `godot --path godot -- --stills=home,settings,live:900 --flat` | 5 s |
| A clip | `python tools/blender/motions.py -- draw Shot,Header sheet.png` (stick figures) | 7 s |
| Movement in play | `godot --path godot -- --film=shot:2,turn:1 --alone --fps=30 --seed=8` | 30 s |
| A face, a kit | `... --stills=face:900 --studio` | 1 min |
| How a match runs on a real card | `... --pace=20 --quality=2 --size=1920x1080` | 1 min |
| Speed | `... --cost=900 --quality=2 --hour=2`, with `--parts` for what costs how much, with `--headless` for our own work on the processor. Compare with the old code on the same machine, never quote it as a frame rate | 1 min each |
| Light, grass, stadium | `... --stills=live:900,goal:200 --quality=2 --seed=8` | 5 min without a graphics card |

  Without a screen put `xvfb-run -a` in front. Pictures land in the user data folder (`~/.local/share/godot/app_userdata/Fixture`). Do not delete its `shader_cache`: filling it again costs minutes. `Checks/Stills.cs` and `Checks/Film.cs` list all views and moves.
- **Chance**: a limit holds only if luck cannot explain it. `Proof.cs` works out the 99 % interval from independent matches or scenes, and all of it has to be inside the limit (`Within`, `Above`, `Below`). A figure without its error says nothing: 80 matches at four minutes give 1.25 goals, give or take .12. If a proof fails because the interval is wide, play more; if it fails because of its middle, mend the game.
- **Balance**: `dotnet run -c Release --project tools/Lab -- play 400 240` gives goals, shots and passes in a minute; `-- clubs`, `-- rated 85 75`, `-- passes 20 0` and `-- speed` the rest.
- Run independent things at the same time. Stop when the picture is right: a second round of polish needs a reason somebody would notice while playing.

## Limits that hold
- No money, no paid or larger runners.
- No force-push, no deleted branches, no work thrown away, no change to who can see the repository.
- Merging into main and publishing need the owner's word. No pull request unless asked.
- No keys and nothing of Epic's SDK in the repository, in public files or in a chat.
- No EA assets, real clubs, brands or players' faces, no reference pictures in the repository. Only free sources that allow passing on: each goes into CREDITS.txt, and its licence into `tools/package.py`.
- A red check is mended at its cause. A test is never loosened, skipped or deleted to get it green. If football shows that the test is wrong, correct it in a commit of its own that says why.
- Say plainly what failed and what was not tried, also in release notes. No frame rate is claimed for a real PC: the machines here have no graphics card.

## Where things are
- `src/FootballSim.Core`: the match, in metres and seconds at 120 ticks a second. `Match` is one partial class, one file per subject. `Netplay`, `Recording`, `Lobby`, `Room` are for play over a network, `Ratings` says what a player is, `Squads.txt` holds the clubs. Grep `Stat.Name` to see what a stat does.
- `src/FootballSim.Tests`: tests by subject; `Scenes.cs` sets up situations. `Fairness`, `Moving` (nobody is ever put somewhere) and `Hostile` (what comes from outside) hold rules for the whole game. `new Match(seed)` plays with men who are 75 at everything.
- `src/FootballSim.Online`: Epic Online Services, needs `tools/sdk.py`.
- `godot/Footballers`: `Athlete` is one man, one file per subject; `AthletePose.cs` gives the order in which a pose comes about. `Motion` reads the clips.
- `godot/Broadcast`: `Tape` records what is shown, `Director` and `BroadcastCamera` choose the pictures, `Foresight` plays a moment ahead so that bodies can prepare.
- `godot/Interface`: `Palette` has all colours, `Painter` all shapes and type, `Menu` the frame of a page, `Screens` one file per page, `HudPlay` and `HudStory` the match display.
- `godot/Ground` the stadium, `godot/Sound` what is heard, `godot/Checks` the scenarios, stills and films.
- `tools/blender` makes models, textures and clips, `tools/icon.py` the logo, `tools/fonts.py` the fonts. `tools/sounds.py` and `tools/voice.py` the sounds. `docs/realism.md` holds measurements of real football with sources, `docs/fc27.md` how EA rates players.

## The simulation
- **Nobody cheats.** The computer knows what it could see, not what a hidden order says. Nobody and no ball is put anywhere while somebody watches: whoever has to be somewhere goes there. A figure from real football is a target, one measured in this game is not.
- Core never refers to Godot. The front end reads a match and writes to it only through `Command`. Whatever it remembers from tick to tick must follow `Tape.Rewind`, because an online match goes back many times a second.
- The same setup and commands give the same match on every processor: `DetMath` and `MathGame`, never `MathF.Sin` or `Vector2.Lerp`, and chance only from the match's own generator. A tick allocates nothing, and where the ball will be comes from `Course` (`Ball.After`), which works it out once. New state is copied by `Snapshot` and `Restore`.
- The computer plays through the same kicks, contacts and limits as a person. Difficulty changes its reactions and judgement, not physics. At whatever a stat controls, 90 clearly beats 60.
- **Fair to the last bit.** `Fairness` plays the same dice with the sides swapped and with the ends turned and wants the mirrored match. So never loop over the 22 from 0 to 21 where the first one gets something (`InTurn` begins with the side that has the ball), never compare positions without the direction of play, and scatter along the way somebody plays and not along the pitch.
- **When play changes on purpose**: raise `Netplay.Protocol` once for the version, and renew the hashes in `Determinism.cs` once at the end, not after every step. Say in CHANGELOG.md that results change.
- Balance to aim at: .28 goals a minute, so that twice five minutes bring as many as a real match (1.7, 2.2, 2.8 and 3.4 at 3, 4, 5 and 6 minutes a half), every club with 45 to 55 % of the goals, a side rated 85 with 60 to 75 % against one rated 75.
- **Controls answer first.** What a button does is decided as late as possible: aim, power and style may change until the boot is at the ball. The scenario `Buttons` holds this.

## The look
- **Brand**: Fixture, in the manner of Apple, and football at first sight. The mark is a piece of pitch: centre circle, halfway line, spot (`tools/icon.py`). One typeface, Inter.
- **The standard of every page**, set by `HomeScreen`: the live stadium fills the picture, dark at the edges (`Screen.Dim`) or out of focus behind dark glass (`Frosted`). Large white type on it, and light glass (`Paint.Glass`) under everything that is chosen or read. Rows that belong together touch and share one surface, buttons are capsules, and the main pages have one bar of tabs. Grass green is the only tint and means "chosen". Other colours belong to the clubs, the cards and good or bad figures.
- **Over a match** the same in small: white capsules, crests, no blocks of colour.
- **What looks made by a machine, and is out**: dark blue or black pages with one neon accent, gradients for show, glow, outlined rounded boxes in rows of three, icons on tiles, small spaced capitals over headings, slanted type, a line that explains what a word already says.
- **Movement**: weight on a foot that stays where it stands, a standing leg that stretches through a kick, arms that swing bent. Never judge it by a still.
- **People**: grown men who differ as people do. Chin to collarbone about 5.5 % of a man's height, shoulders at 82 %. If something is wrong, look for the cause in the base and not in the details.
- Compare the new picture with the old one side by side. If you have to look for the improvement, it is none.

## Code
One subject per file, one fact in one place, no dead code, no swallowed errors. The build reports what nobody uses (`.globalconfig`), and on GitHub it stops there. A constant says its unit and its source, or that it was tuned by feel. A comment says why.

## Assets
`python tools/blender/sources.py mpfb cmu` fetches what the clips need (seconds), without names it fetches everything (1.6 GB). The scripts need Python 3.13 with `bpy`, `numpy`, `scipy`, `pillow`; each says in its first lines what it reads and writes.
- **Clips**: change `moves.py`, look with `motions.py -- draw`, then `motions.py` builds `Motions.blend` and `Motions.bin` (12 s). Clips made by hand in Blender: `motions.py -- export`.
- **Heads** (`heads.py`), **bodies** (`footballer.py`): all bodies share the first one's neck. After a change to the collar build bodies first, heads after.
- Instance uniforms share one table for all materials of a mesh: each name has its own `instance_index`.
- Commit `.import` and `.uid` files, not `.godot`, `.build` or `build`.
- `threading/worker_pool/max_threads` in `project.godot` stays at 4 or more, or Godot 4.8 can wait for itself for ever.
