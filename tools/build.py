#!/usr/bin/env python3
"""Builds the players of the game from their sources, and only what is out of date: skin, clothes, folds, bodies, heads and motions, then Godot's import.

    python tools/build.py                 everything that is out of date
    python tools/build.py why             what that is, and because of what, without building it
    python tools/build.py body head:3     only these steps, and what they stand on if that is out of date
    python tools/build.py force head:3    these steps even if they are up to date
    python tools/build.py jobs=2          so many programs at once instead of four

A step is out of date if one of its files is missing, if a file it reads has changed, or if the code it runs through has. Of the code only the functions and tables count that
can be reached from where the step begins, without comments: a new colour for one head builds no shirt. A step that fails stops only what stands on it. What each one said
is in build/logs/build. Needs blender and godot on the path (tools/session/env.ps1).
"""
import ast
import hashlib
import json
import os
import subprocess
import sys
import time
from concurrent.futures import FIRST_COMPLETED, ThreadPoolExecutor, wait
from functools import cache
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
CODE, KEPT, GODOT = ROOT / "tools" / "blender", ROOT / "build" / "character", ROOT / "godot"
LOGS, STAMPS = ROOT / "build" / "logs" / "build", ROOT / "build" / "stamps.json"
LIMIT = 1800
GARMENTS, POSES, BODIES, HEADS = ("shorts", "shirt", "long"), ("stand", "run", "up", "crouch"), range(10), range(36)


class Step:
    def __init__(self, name, script, options, entry, after, out, reads=()):
        self.name, self.script, self.options, self.after, self.out = name, script, options, list(after), list(out)
        self.entry, self.reads = entry, list(reads)

    @property
    def command(self):
        return ["blender", "-b", "--factory-startup", "--python-use-system-env", "--python-exit-code", "1", "--python", str(CODE / self.script), "--", *self.options]


def steps():
    man, all_ = [KEPT / "bs_male.npz"], []
    add = lambda *a, **k: all_.append(Step(*a, **k))
    pictures = GODOT / "textures"
    add("limbs", "limbs.py", [], ("limbs", "main"), [], [KEPT / "limbs.npz", pictures / "limbs.png", pictures / "limbs_relief.png"], man)
    for g in GARMENTS:
        for pose in POSES:
            add(f"drape:{g}:{pose}", "garment.py", ["drape", g, pose], ("garment", "drape"), [] if g == "shorts" else [f"drape:shorts:{pose}"], [KEPT / f"{g}-{pose}.npz"], man)
        add(f"folds:{g}", "folds.py", [g], ("folds", "bake"), [f"drape:{g}:{pose}" for pose in POSES], [KEPT / f"{g}.npz", *(pictures / f"folds_{g}_{pose}.png" for pose in POSES)], man)
    worn = ["limbs", *(f"folds:{g}" for g in GARMENTS)]
    for n in [f"{n}{kind}" for n in BODIES for kind in ("", "L") if kind or n not in (4, 9)]:
        add(f"body:{n}", "footballer.py", [n], ("footballer", "dressed", "export"), worn, [GODOT / "models" / f"Body{n}.glb"], man)
    # The first head lays the sculpt over the library's and keeps that for all others.
    add("face", "heads.py", ["24"], ("faces", "laid", "template", "marks"), worn, [KEPT / "face.npz"], man)
    for n in HEADS:
        add(f"head:{n}", "heads.py", [str(n)], ("heads", "export"), [*worn, "face"], [GODOT / "models" / f"Head{n}.glb", pictures / f"head{n}.webp", pictures / f"head{n}_relief.webp"], man)
    add("motions", "motions.py", ["build", "export"], ("motions", "build", "export"), worn, [GODOT / "motion" / "Motions.bin"], man)
    return {s.name: s for s in all_}


# The code

@cache
def module(name):
    """The statements of a script by the names they give a value, and the scripts it imports by the names it has for them and for what is in them."""
    tree = ast.parse((CODE / f"{name}.py").read_text("utf-8"))
    given, scripts, whole = {}, {}, []
    for node in ast.walk(tree):
        if isinstance(node, ast.Import):
            for a in node.names:
                if (CODE / f"{a.name}.py").exists():
                    scripts[a.asname or a.name] = (a.name, None)
        elif isinstance(node, ast.ImportFrom) and node.module and (CODE / f"{node.module}.py").exists():
            for a in node.names:
                if a.name == "*":
                    whole.append(node.module)
                else:
                    scripts[a.asname or a.name] = (node.module, a.name)
    for node in tree.body:
        if isinstance(node, (ast.FunctionDef, ast.ClassDef)):
            names = [node.name]
            if ast.get_docstring(node):
                node.body = node.body[1:] or [ast.Pass()]
        else:
            targets = node.targets if isinstance(node, ast.Assign) else [node.target] if isinstance(node, (ast.AnnAssign, ast.AugAssign, ast.For)) else []
            names = [n.id for t in targets for n in ast.walk(t) if isinstance(n, ast.Name)]
        for n in names:
            given.setdefault(n, []).append(node)
    return given, scripts, whole


@cache
def says(node):
    """What a statement says, whatever its comments and line breaks, and the names in it."""
    return ast.dump(node), {n.id for n in ast.walk(node) if isinstance(n, ast.Name)}, {(n.value.id, n.attr) for n in ast.walk(node) if isinstance(n, ast.Attribute) and isinstance(n.value, ast.Name)}


@cache
def reached(script, *names):
    """Everything that can be run or read from some functions of a script, as text by where it is."""
    found, open_ = {}, [(script, n) for n in names]
    while open_:
        at = open_.pop()
        if at in found:
            continue
        given, scripts, whole = module(at[0])
        nodes = given.get(at[1])
        if nodes is None:
            # Not of this script itself: from another one, or of Python.
            if at[1] in scripts and scripts[at[1]][1]:
                open_.append(scripts[at[1]])
            else:
                open_ += [(w, at[1]) for w in whole if at[1] in module(w)[0] or at[1] in module(w)[1]]
            found[at] = ""
            continue
        found[at] = ""
        for node in nodes:
            text, own, others = says(node)
            found[at] += text
            open_ += [(at[0], n) for n in own]
            open_ += [(scripts[a][0], b) for a, b in others if a in scripts and scripts[a][1] is None]
    return {f"{a}.{b}": hashlib.sha1(text.encode()).hexdigest()[:12] for (a, b), text in found.items() if text}


@cache
def content(path, size, when):
    return hashlib.sha1(Path(path).read_bytes()).hexdigest()[:12]


def of(path):
    return content(str(path), path.stat().st_size, path.stat().st_mtime_ns) if path.exists() else "missing"


# What is out of date

def now(step, all_):
    files = [*step.reads, *(f for a in step.after for f in all_[a].out if f.suffix == ".npz")]
    return {**reached(*step.entry), **{f.relative_to(ROOT).as_posix(): of(f) for f in files}}


def why(step, all_, stamps):
    """Why a step has to be done again, or nothing."""
    gone = [f.name for f in step.out if not f.exists()]
    if gone:
        return "missing: " + ", ".join(gone)
    if step.name not in stamps:
        return "never built by this script"
    old, new = stamps[step.name]["from"], now(step, all_)
    other = sorted(k for k in old.keys() | new.keys() if old.get(k) != new.get(k))
    return "changed: " + ", ".join(other[:4]) + (f" and {len(other) - 4} more" if len(other) > 4 else "") if other else ""


def whole(path, since):
    """What is wrong with a file that a step has written, or nothing."""
    if not path.exists() or path.stat().st_mtime < since - 1:
        return "was not written"
    if path.stat().st_size < 10000:
        return "is empty"
    if path.suffix in (".png", ".webp"):
        from PIL import Image
        try:
            Image.open(path).load()
        except Exception as e:
            return f"cannot be read: {e}"
    return ""


def run(step):
    log, start = LOGS / (step.name.replace(":", "-") + ".txt"), time.time()
    env = {**os.environ, "PYTHONPATH": os.environ.get("BLENDER_PACKAGES", r"C:\FixtureGraphics\toolbox\pylib")}
    if step.name == "face":
        (KEPT / "face.npz").unlink(missing_ok=True)
    # The computer stays usable meanwhile.
    calm = dict(creationflags=subprocess.BELOW_NORMAL_PRIORITY_CLASS) if os.name == "nt" else {}
    with open(log, "w", encoding="utf-8") as out:
        try:
            code = subprocess.run(step.command, cwd=ROOT, env=env, stdout=out, stderr=subprocess.STDOUT, stdin=subprocess.DEVNULL, timeout=LIMIT, **calm).returncode
        except subprocess.TimeoutExpired:
            code = f"not done after {LIMIT // 60} minutes"
    wrong = [f"{f.name} {bad}" for f in step.out if (bad := whole(f, start))]
    if code:
        lines = [l for l in log.read_text("utf-8", "replace").splitlines() if l.strip() and "Blender quit" not in l]
        first = next((i for i, l in enumerate(lines) if "Traceback" in l), max(0, len(lines) - 8))
        wrong.insert(0, f"code {code}\n      " + "\n      ".join(l[:200] for l in lines[first:][-10:]))
    return time.time() - start, wrong


def imported():
    """Godot takes in what is new. Returns what it complained about."""
    home, log = ROOT / "build" / "look" / "import", LOGS / "import.txt"
    home.mkdir(parents=True, exist_ok=True)
    with open(log, "w", encoding="utf-8") as out:
        code = subprocess.run(["godot", "--headless", "--path", str(GODOT), "--import"], env={**os.environ, "APPDATA": str(home), "XDG_DATA_HOME": str(home)}, stdout=out, stderr=subprocess.STDOUT, stdin=subprocess.DEVNULL, timeout=LIMIT).returncode
    return [l.strip()[:200] for l in log.read_text("utf-8", "replace").splitlines() if "ERROR" in l][:6] + ([f"code {code}"] if code else [])


def main(asked):
    all_, start = steps(), time.time()
    jobs = next((int(a[5:]) for a in asked if a.startswith("jobs=")), 4)
    look, force = "why" in asked, "force" in asked
    names = [a for a in asked if a not in ("why", "force") and not a.startswith("jobs=")]
    chosen = {s for s in all_ for n in names if s == n or s.startswith(n + ":")}
    unknown = [n for n in names if not any(s == n or s.startswith(n + ":") for s in all_)]
    if unknown or force and not names:
        sys.exit(f"There is no step {', '.join(unknown)}. The steps: {' '.join(dict.fromkeys(s.split(':')[0] for s in all_))}" if unknown else "force needs the names of steps.")
    stamps = json.loads(STAMPS.read_text("utf-8")) if STAMPS.exists() else {}
    wanted, open_ = set(), list(chosen or all_)
    while open_:
        s = open_.pop()
        if s not in wanted:
            wanted.add(s)
            open_ += all_[s].after

    if look:
        stale = {}
        for s in (s for s in all_ if s in wanted):
            if reason := why(all_[s], all_, stamps):
                stale[s] = reason
            elif on := [a for a in all_[s].after if a in stale]:
                stale[s] = "stands on " + ", ".join(on[:3])
        for s, reason in stale.items():
            print(f"  {s:20} {stamps.get(s, {}).get('seconds', 0):4.0f} s  {reason}")
        print(f"{len(stale)} of {len(wanted)} steps are out of date" if stale else "Everything is up to date")
        return 0

    LOGS.mkdir(parents=True, exist_ok=True)
    # How long it takes from a step to the end of all that stands on it: the longest way goes first.
    way = {}
    for s in reversed(list(all_)):
        way[s] = stamps.get(s, {}).get("seconds", 60) + max((way[t] for t in way if s in all_[t].after), default=0)
    waiting, done, failed, running, built = [s for s in all_ if s in wanted], set(), {}, {}, 0
    with ThreadPoolExecutor(jobs) as pool:
        while waiting or running:
            for s in sorted(waiting, key=lambda s: -way[s]):
                step = all_[s]
                if any(a in failed for a in step.after):
                    waiting.remove(s)
                    failed[s] = "left out, as it stands on " + next(a for a in step.after if a in failed)
                elif all(a in done for a in step.after) and len(running) < jobs:
                    waiting.remove(s)
                    reason = why(step, all_, stamps) or ("asked for" if force and s in chosen else "")
                    if reason:
                        running[pool.submit(run, step)] = s, now(step, all_)
                    else:
                        done.add(s)
                    break
            else:
                if not running:
                    continue
                for job in wait(running, return_when=FIRST_COMPLETED).done:
                    s, came = running.pop(job)
                    seconds, wrong = job.result()
                    print(f"  {'FAIL' if wrong else 'ok  '} {s} ({seconds:.0f} s)" + "".join("\n    " + w for w in wrong), flush=True)
                    if wrong:
                        failed[s] = "failed"
                        stamps.pop(s, None)
                    else:
                        done.add(s)
                        built += 1
                        stamps[s] = {"from": came, "seconds": round(seconds)}
                    STAMPS.write_text(json.dumps(stamps, indent=1, sort_keys=True), encoding="utf-8")
    wrong = []
    if built:
        wrong = imported()
        print(f"  {'FAIL' if wrong else 'ok  '} import" + "".join("\n    " + w for w in wrong), flush=True)
    left = [f"  {s}: {reason}" for s, reason in failed.items() if reason != "failed"]
    print("\n".join(left + [f"{built} of {len(wanted)} steps built in {time.time() - start:.0f} s" + (f". FAILED: {' '.join(s for s, r in failed.items() if r == 'failed')}" if failed else "")]))
    return int(bool(failed or wrong))


if __name__ == "__main__":
    if any(a in ("-h", "--help", "help") for a in sys.argv[1:]):
        sys.exit(__doc__)
    sys.exit(main(sys.argv[1:]))
