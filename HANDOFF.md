# Graphics overhaul: handoff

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
| Garment drapes | `C:\FixtureGraphics\toolbox\drape.ps1 'shorts:stand+run+crouch;copy:x;shirt:stand+run+up+crouch;long:stand+run+up+crouch'` (three at once, log in `scratch\drape.log`) |
| Drapes to textures and shapes | `Invoke-Blender tools\blender\folds.py shorts` (`shirt`, `long`; add `shapes` to skip the pictures) |
| Bodies | `Invoke-Blender tools\blender\footballer.py 0 1 2 ...` (2 s each; 4 and 9 are keepers and need `long`) |
| Heads | head 24 first, then `C:\FixtureGraphics\toolbox\heads.ps1` (all 33) |
| Checks | `python tools\check.py` |

Order after a change to the body: drapes, folds, bodies, heads, import.

## Done
- Body: Blender Studio's CC0 male (`tools/blender/sculpt.py`), made lean in `ATHLETE`; rig has four helper bones for elbows and knees (55 in all, `Rig.cs`, `rig.py`, `Assets.cs`).
- Garments: cut and draped offline (`garment.py`), baked to normal maps and blend shapes (`folds.py`), mixed at runtime by `Footballers/AthleteCloth.cs` and `cloth.gdshader`.
- Skin of limbs from the sculpt (`limbs.py`), boots, socks, gloves (`footballer.py`), new kit artwork (`textures.py`).
- Pitch from photographed lawn (`tools/turf.py`, `turf.gdshaderinc`), photographed skies (`tools/skies.py`), new light for three hours (`Ground/Stadium.cs`), darker crowd.

## Unfinished
- Bodies and heads in `godot/models` may be older than the scripts until the order above has been run through once on the lean body.
- `faces.py` / `SCULPTED` in `heads.py`: puts the sculpt's skull and neck under the photo faces. Tried on head 24 in clay only.
- Keepers (Body4, Body9) still need the `long` shirt; until then `folds_long_*` and `seams_long` are copies of the short one.
- Posture: standing is stiff, trunk upright, arms hang evenly. Planned as a small layer after `Gait` in `AthletePose.cs`.
- Not started: performance profile, exported build, integration package, `CREDITS.txt` and `tools/package.py` for new sources, `CHANGELOG.md`.

## Known faults
- Shorts came through the front of the shirt and socks through the boots on the first bodies; fixes are in the scripts, not yet seen in a picture.
- Folds read weakly in the game; colours of kits were too pure (lowered in `cloth.gdshader`).
- People beside the pitch wear a recoloured kit as a tracksuit.

## New sources, all CC0
Blender Studio Human Base Meshes 1.4.1 (blender.org, zip SHA-256 `811F43AC...3B2515`, unpacked to `build/sources/blender`), ambientCG Grass005, Poly Haven `kloofendal_48d_partly_cloudy_puresky` and
`evening_road_01_puresky`. Rocketbox (MIT), MakeHuman (CC0, crowd only) and CMU motion as before.

## For the gameplay session
Shared files touched: `Rig.cs` (helper bones), `AthletePose.cs` (one call to `Drape`, finger curl), `AthleteLook.cs`, `Clubs.cs` (`Bands`), `Assets.cs` (55 joints). `src/FootballSim.Core` is untouched.
