# Combining the graphics overhaul with the gameplay overhaul

Base of both: v0.5.1, commit `eb58466`. Branch `graphics-overhaul`. `src/FootballSim.Core`, `src/FootballSim.Online`, `Netplay`, controls, rules and `Motions.bin` are untouched, so hashes and the network protocol do not change.

## Take as they are (whole files, no overlap with gameplay)
- `godot/models/`, `godot/textures/`, `godot/shaders/`
- `godot/Ground/` (Stadium, Blades, Occasion new, Crowd shader)
- `godot/Footballers/AthleteCloth.cs` (new), `AthleteBearing.cs` (new), `AthleteLook.cs`
- `tools/blender/`, `tools/turf.py`, `tools/skies.py`, `tools/look.py`
- `CREDITS.txt`

## Merge by hand (small edits in shared files)
| File | What changed | Why |
|---|---|---|
| `Footballers/Rig.cs` | Bones named `Elbow*` and `Knee*` get kind `H` and turn half as far as the joint; `Driver` knows both names | The new bodies have four helper bones |
| `Footballers/AthletePose.cs` | `Bear(p, time);` after `Gait(p, time);`, `if (!p.Holding) OffHimself();` after `rig.Move(shift);`, `Drape(jump ? 0 : dt, jump);` after `Look(p);`, finger curl in the last line | Posture, arms that do not go through the trunk, folds |
| `Checks/Checks.cs`, `Checks/Pace.cs` (new) | `--pace` | Frame times of a running match |
| `Footballers/Motion.cs` | `Bone.Clav(side)` | Used by the posture |
| `Footballers/Clubs.cs` | `Club.Bands` | Width of side panel, cuffs and hem |
| `src/FootballSim.Tests/Assets.cs` | 55 joints instead of 51 | The helper bones |

If the gameplay session replaces the motion library, nothing here has to change as long as the 22 motion bones keep their names and the T-pose. If it replaces the pose pipeline, call `Bear` before action clips are
applied and `Drape` once the rig holds the finished pose: both only read the rig or the pose.

## How to merge
```
git fetch <this folder> graphics-overhaul
git merge --no-commit FETCH_HEAD
```
or apply `graphics-overhaul.patch` (made with `git diff --binary eb58466`) on a clean v0.5.1 and copy the changed gameplay files over it, then redo the table above. Afterwards run
`godot --headless --path godot --import` and `python tools/check.py`.
