# Handoff

**Repository** `C:\Users\berk3\Documents\Codex\2026-12-29\i-have\work\integration`, **branch** `visual-overhaul`, **commit** `9353739`. Local only: nothing pushed, version still 0.6.0. **Playable build** `C:\Users\berk3\Documents\Codex\2026-12-29\i-have\work\integration\dist\Scores-Windows\Scores.exe`.
The game is called **Scores** now. The folder, the project files and the folder of saved settings keep the name Fixture, so that saved teams carry over.

Start a session with `. .\tools\session\env.ps1` (Git, Godot, Blender and Python are not on the path without it).

## Done on this branch
- **Name and icon.** `tools/icon.py` draws the icon for Windows, macOS and Linux, the picture of the start and the mark beside the name. Approved by the owner: pitch 76 x 57 % of the icon, centred, green `#3b913b` to `#1d6426`. Do not change it.
- **Start.** No black bars: the window grows only with the first page. `Interface/Entrance.cs` leads the name from the middle to its place on the page in 0.8 s. The page under it already listens, and nothing waits for it.
- **Pages and match display** in the calm style (`Palette`, `Painter`, `Icon`, `Hud*`, `HomeScreen`): home page, score, names, half time, line-up.
- **Clubs.** Montblau, Torrenera, Sturmhafen, Valdoro, with new names for all 72 players, grounds, kits and colours. `tools/crests.py` draws the crests (final) and a version without letters for small sizes.
- **Players.** Own shade of hair, wider spread of builds, long sleeves under some shirts, bodies and heads that fit each other, natural stance of the captains before kick-off.
- **Light** from the pitch on stands, seats and crowd (`spill.gdshaderinc`). **Scripts** `tools/build.py`, `check.py`, `look.py`.

## Checks
Passed on 30 December 2026: `Colours`, `Menus`, `Buttons`, `Orders`, and the match engine's `Determinism` (5), `NetplayTests` (20) and `Fairness` (2). The build was started for real: full screen and green from
the first picture to the page, no black. Its folder belongs together: copy all of it, not only the program.
Failed, see below: `Everyone`, `Posture`, `Arms`. Not run on the final state: the rest of `python tools\check.py all`, a match online between two machines, macOS and Linux.

## Open, most important first
1. **Legs.** Joints still jerk: 18.6 snaps a player and minute in `Everyone`, the limit is 10 and the owner wants next to none. The clips alone bend the knees far less than the result, so `Plant` in `AthleteFeet.cs` adds both crouch and snaps.
   Tried without success: softer springs (27 to 29 snaps), no foot lock (21.6 and feet slide), no clearance (30.4), no sinking of the hips (33). Next: limit the angular jerk of knee and hip on the solved leg in `Weigh`, which leaves out feet that carry or land.
2. **Walks** sometimes have both feet in the air (`Everyone` fails on that too), and players run a little too low (`Posture`).
3. **Sitting players** on the bench have up to 10 cm of a forearm in the chest, and men who stand close sometimes overlap (`Arms`).
4. **60 FPS** at 1920 x 1080 on High: not reached. This build does 57 in the evening on an RTX 2060 (17.5 ms on average, the card needs 16.4). Before the new turf and light it was 65 in the afternoon, 60 in the evening and 59 at night. The card then ran at 86 to 87 degrees and slowed itself down.
5. **Other pages** (kick-off, online, team, settings, pause, result) still have the old light style. The change strip of Torrenera gives the home page a grey side.
6. **Crowd songs** still have no words for the new clubs. A voice model would have to be downloaded, which needs the owner's yes.
7. `Icon.cs` draws Lucide icons: put its licence (ISC, with parts under MIT from Feather) into `CREDITS.txt` in place of Material Icons, and remove `fonts/Icons.ttf`. Do this before anything is published.
8. Known from before: `Markers` (the way of a kick shows late in a longer half), three of five `Realism` tests, 14 findings in `Assembly`, `tools/test_publish.py`.

---

## Graphics overhaul: handoff

> Merged with the gameplay branch on 30 December 2026. The state of the combined game is in [PROGRESS.md](PROGRESS.md); this is the graphics branch's own handoff, and its paths are those of that workspace.

Branch `graphics-overhaul`, base v0.5.1 (`eb58466`). Local commits only, nothing pushed. Owner's rules: judge by rendered result from the gameplay camera and close up, no more research, no restart of the
character pipeline, no exaggerated claims.

## Set up a session
`. C:\FixtureGraphics\toolbox\env.ps1` puts Git, Godot, Blender and Python on the path and gives two helpers: `Invoke-Blender script.py args` and `Invoke-Game args`. All of `C:\FixtureGraphics` is
permanent: `toolbox` (tools, Python packages), `sources` (downloads), `reference` (photos and FIFA 18 / PES 2021 pictures, never commit these), `scratch` (test scripts), `userdata`.

## Commands
| What | Command |
|---|---|
| Build game | `dotnet build godot\Fixture.csproj -v q` |
| Import changed assets | `Invoke-Game --headless --import` (about a minute, needed after every new texture or model) |
| Pictures | `python tools\look.py NAME "live:900,body:900,model:9" hour=0,1,2` to `VisualReview\NAME` |
| Film | `python tools\look.py film NAME "shot:2" from=television fps=30` |
| Players: drapes, limbs, garments, bodies, heads, motions, import | `python tools\build.py` builds what is out of date, `python tools\build.py why` says what that is, `body head:3` only those, `force head:3` in any case |
| Motion library | `Invoke-Blender tools\blender\motions.py build`, then `export` (40 s); `draw Stand,Run sheet.png` shows clips as stick figures |
| Match footage | `python tools\look.py film after 2400 from=television before=1 after=9 size=1920x1080` and `from=pitchside` (6 minutes) |
| Pace | `Invoke-Game -- --pace=20 --quality=2 --size=1920x1080 --hour=2` |
| Checks | `python tools\check.py` |

Run the three asset scripts in the background: they have no time limit, and each ends with "complete" only if every file it makes is new and whole. Stopping one leaves empty files behind, which then
have to be made again. Order after a change to the body: drapes, garments and bodies, heads, import. The untouched v0.5.1 is a worktree in `C:\FixtureGraphics\baseline`, for pictures before and after.
## Done
- Body: Blender Studio's CC0 male (`tools/blender/sculpt.py`), made lean in `ATHLETE`; rig has four helper bones for elbows and knees (55 in all, `Rig.cs`, `rig.py`, `Assets.cs`).
- Garments: cut and draped offline (`garment.py`), baked to normal maps and blend shapes (`folds.py`), mixed at runtime by `Footballers/AthleteCloth.cs` and `cloth.gdshader`.
- Skin of limbs from the sculpt (`limbs.py`), boots, socks, gloves (`footballer.py`), new kit artwork (`textures.py`).
- Pitch from photographed lawn (`tools/turf.py`, `turf.gdshaderinc`), photographed skies (`tools/skies.py`), new light for three hours (`Ground/Stadium.cs`), darker crowd.

## Open
See the list at the end of VisualReview/README.md.

## New sources, all CC0
Blender Studio Human Base Meshes 1.4.1 (blender.org, zip SHA-256 `811F43AC...3B2515`, unpacked to `build/sources/blender`), ambientCG Grass005, Poly Haven `kloofendal_48d_partly_cloudy_puresky` and
`evening_road_01_puresky`. Rocketbox (MIT), MakeHuman (CC0, crowd only) and CMU motion as before.

## For the gameplay session
Shared files touched: `Rig.cs` (helper bones), `AthletePose.cs` (one call to `Drape`, finger curl), `AthleteLook.cs`, `Clubs.cs` (`Bands`), `Assets.cs` (55 joints). `src/FootballSim.Core` is untouched.
