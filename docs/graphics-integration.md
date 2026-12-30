# Combining the graphics overhaul with the gameplay overhaul

Base of both: v0.5.1, commit `eb58466`. Branch `graphics-overhaul`. `src/FootballSim.Core`, `src/FootballSim.Online`, `Netplay`, controls and rules are untouched, so hashes and the network protocol do not change. The motion library is new: see below.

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
| `Footballers/AthletePose.cs` | `Bear(p, time);` after `Gait(p, time);`, `Drape(jump ? 0 : dt, jump);` after `Look(p);`, finger curl in the last line | Posture, folds |
| `Checks/Checks.cs`, `Checks/Pace.cs` (new) | `--pace` | Frame times of a running match |
| `Checks/Scenarios.cs`, `Checks/Assembly.cs`, `Footballers/AthleteForm.cs` (new) | Scenario `Assembly` | Whether every body, kit and goalkeeper is in one piece |
| `Footballers/Motion.cs` | `Bone.Clav(side)` | Used by the posture |
| `Footballers/AthleteGait.cs`, `AthletePose.cs` | `Stands` (three clips) and `Alert` in place of `Stand` and `Ready`; `Ready` is for goalkeepers | Recorded standing |
| `Footballers/AthleteFrame.cs` | `BodyFrame.Tired`, filled with `1 - p.Stamina` | Tired men sink a little |
| `Footballers/AthleteSigns.cs` | Two wrists and one elbow of `Gesture.Fold` | Folded arms for narrower shoulders |
| `Footballers/Clubs.cs` | `Club.Bands` | Width of side panel, cuffs and hem |
| `src/FootballSim.Tests/Assets.cs` | 55 joints instead of 51 | The helper bones |

## The motion library
`godot/motion/Motions.bin` was built again from the recordings by `tools/blender/motions.py`, after three faults in reading them were found: arms 5 to 7 degrees off (rest poses that differ), half of the neck's
movement missing, and knees that some men's markers bend by up to 25 degrees too much. Clips keep their names, times and feet; `Stand2`, `Stand3` and `Alert` are new. If the gameplay branch has its own
`Motions.bin`, do not choose one of the two files: take `bvh.py`, `motion.py` and `moves.py` from here, put its new clips into `moves.py`, and run `motions.py -- build export` once.
If it replaces the pose pipeline, call `Bear` before action clips are applied and `Drape` once the rig holds the finished pose: both only read the rig or the pose.

## How to merge
```
git fetch <this folder> graphics-overhaul
git merge --no-commit FETCH_HEAD
```
or apply `graphics-overhaul.patch` (made with `git diff --binary eb58466`) on a clean v0.5.1 and copy the changed gameplay files over it, then redo the table above. Afterwards run
`godot --headless --path godot --import` and `python tools/check.py`.
