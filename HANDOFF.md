# Graphics overhaul: handoff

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
| Garment drapes | `C:\FixtureGraphics\toolbox\drape.ps1 'shorts:stand+run+crouch;copy:x;shirt:stand+run+up+crouch;long:stand+run+up+crouch'` (three at once, 5 minutes, log in `scratch\drape.log`) |
| Garments, bodies, import | `C:\FixtureGraphics\toolbox\people.ps1 'shorts shirt long'` (2 minutes; without garments only the ten bodies) |
| Heads | `C:\FixtureGraphics\toolbox\heads.ps1` (all 33, 8 minutes) or `heads.ps1 '21 17'`; after deleting `build\character\face.npz` head 24 alone first |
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
