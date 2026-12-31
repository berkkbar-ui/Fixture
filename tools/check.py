#!/usr/bin/env python3
"""Checks the game. Builds once, then runs everything asked for side by side, one process for each test class and scenario.

    python tools/check.py                     what the files touch that differ from main, without the slow ones, which it names
    python tools/check.py all                 everything a merge needs
    python tools/check.py Tackling Everyone   these test classes and scenarios
    python tools/check.py list                what there is, with the seconds it took last time

Prints a line for each and the output only of what failed, and says whether it failed the last time too. What known.txt names is shown and does not count. The whole output is in build/check, one file each.
"""
import ctypes
import json
import os
import re
import subprocess
import sys
import time
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

from known import judge, mended

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "build" / "check"
TIMES, LAST = OUT / "times.json", OUT / "last.json"
# A minute's worth of patience: what takes longer than this many seconds is left out unless it is asked for.
SLOW = 45
# Where nothing has run yet these are taken to be slow: seconds on four processors with others beside them.
USUAL = {"Assistance": 350, "AssistanceLimits": 350, "Pressing": 450, "Realism": 450, "Tackling": 350, "Keeping": 220, "Fairness": 130, "Ratings": 120, "NetplayTests": 80, "Moving": 70, "Hostile": 55}

TESTS = sorted(name for file in (ROOT / "src/FootballSim.Tests").glob("*.cs") if "[Fact]" in (text := file.read_text("utf-8")) or "[Theory]" in text
               for name in re.findall(r"^(?:public |internal |sealed )*class (\w+)", text, re.M))
SCENARIOS = re.search(r"Action\[\] all = \[(.*?)\]", (ROOT / "godot/Checks/Scenarios.cs").read_text("utf-8"), re.S)[1].replace(",", " ").split()
OTHERS = ["Smoke", "Mash", "Publish"]

# What to look at after a change to a file: the first line that fits counts.
TOUCHED = [
    (r"src/FootballSim\.Core/(Netplay|Recording|Lobby|Room|Wan|Wire)", ["Determinism", "NetplayTests", "LobbyTests", "RoomTests", "Networked"]),
    (r"src/FootballSim\.(Core|Tests)/", [*TESTS, "Buttons", "Everyone", "Saves"]),
    (r"godot/(Footballers|motion|models)/|tools/(blender/|build\.py)", ["Assembly", "Ragged", "Everyone", "Arms", "Posture", "Strikes", "Tackles", "Header", "Saves", "Skills"]),
    (r"godot/(Interface|fonts)/", ["Menus", "Colours", "Orders", "Levels", "Adaptive", "Drills"]),
    (r"godot/Broadcast/", ["Cameras", "Replays", "Highlights", "Replaced", "Fouled"]),
    (r"godot/Sound/", ["Sounds"]),
    (r"godot/Ground/", ["Crowd", "Smoke"]),
    (r"godot/(Controls|Game|Online|Settings)", ["Buttons", "Orders", "Networked", "Restarts", "Mash"]),
    # A file of scenarios is checked by those that are in it, every other part of the game by a goal.
    (r"godot/", ["Smoke"]),
    (r"(tools|\.github|releases)/|CHANGELOG", ["Publish"]),
]


def changed():
    git = lambda *a: subprocess.run(["git", *a], cwd=ROOT, capture_output=True, text=True).stdout.split("\n")
    base = next((b for b in ("origin/main", "main") if git("rev-parse", "--verify", "-q", b)[0]), "HEAD")
    files = {*git("diff", "--name-only", base), *git("ls-files", "--others", "--exclude-standard")} - {""}
    names = []
    for file in files:
        if file.startswith("godot/Checks/Scenarios") and (ROOT / file).exists():
            names += [s for s in SCENARIOS if f"private void {s}()" in (ROOT / file).read_text("utf-8")]
        names += next((checks for pattern, checks in TOUCHED if re.match(pattern, file)), [])
    names = list(dict.fromkeys(names))
    slow = [n for n in names if times.get(n, 0) >= SLOW]
    if slow:
        print(f"Left out because they are slow, run them before a merge: {' '.join(slow)}")
    return [n for n in names if n not in slow]


def command(name):
    game = ["godot", "--headless", "--path", "godot"]
    if name in TESTS:
        return ["dotnet", str(ROOT / ".build/FootballSim.Tests/bin/Release/net11.0/FootballSim.Tests.dll"), "-noColor", "-class", "FootballSim.Tests." + name]
    if name in SCENARIOS:
        return [*game, "--", "--scenarios=" + name]
    if name == "Mash":
        return [*game, "--fixed-fps", "60", "--", "--mash=1"]
    return [*game, "--fixed-fps", "30", "--", "--smoke"] if name == "Smoke" else [sys.executable, "tools/test_publish.py"]


def run(name):
    home, log, start = OUT / "home" / name, OUT / f"{name}.txt", time.time()
    home.mkdir(parents=True, exist_ok=True)
    # Every game has a user folder of its own, or they would write over each other's settings.
    env = {**os.environ, **({} if name in TESTS else {"HOME": str(home), "XDG_DATA_HOME": str(home), "XDG_CONFIG_HOME": str(home), "XDG_CACHE_HOME": str(home), "APPDATA": str(home)})}
    try:
        with open(log, "w", encoding="utf-8") as out:
            code = subprocess.run(command(name), cwd=ROOT, env=env, stdout=out, stderr=subprocess.STDOUT, stdin=subprocess.DEVNULL, timeout=1200).returncode
    except subprocess.TimeoutExpired:
        code = "after 20 minutes"
    times[name] = round(time.time() - start, 1)
    before = {True: ", passed last time", False: ", failed last time too", None: ""}[passed.get(name)] if code else ""
    text = log.read_text("utf-8", "replace")
    for line in mended(text, name if name in TESTS else ""):
        print(f"  MENDED, take it out of known.txt: {line}", flush=True)
    verdict = judge(text) if code else None
    if verdict and not verdict[1]:
        code = 0
        print("".join(f"  known {name}: {k}\n" for k in verdict[0]), end="", flush=True)
    passed[name] = code == 0
    print(f"  {'ok  ' if code == 0 else 'FAIL'} {name} ({times[name]:.0f} s{before})", flush=True)
    return code == 0


def room():
    """How many can run at once: a game takes a processor and a gigabyte, and a computer that swaps its memory to the disk is slower than one that waits."""
    free = 1e12
    if os.name == "nt":
        class Memory(ctypes.Structure):
            _fields_ = [("size", ctypes.c_ulong), ("load", ctypes.c_ulong), *[(n, ctypes.c_ulonglong) for n in ("total", "free", "a", "b", "c", "d", "e")]]
        memory = Memory(size=ctypes.sizeof(Memory))
        ctypes.windll.kernel32.GlobalMemoryStatusEx(ctypes.byref(memory))
        free = memory.free
    elif hasattr(os, "sysconf") and "SC_AVPHYS_PAGES" in os.sysconf_names:
        free = os.sysconf("SC_AVPHYS_PAGES") * os.sysconf("SC_PAGE_SIZE")
    return max(1, min(os.cpu_count() or 2, int(free / 1.1e9)))


def stale():
    """Whether Godot has yet to read a picture, a model or a typeface that has changed."""
    seen = ROOT / "godot/.godot/imported"
    if not seen.exists():
        return True
    last = max((f.stat().st_mtime for f in seen.iterdir()), default=0)
    return any(f.stat().st_mtime > last for kind in ("textures", "models", "fonts", "sounds") for f in (ROOT / "godot" / kind).rglob("*") if f.suffix not in (".import", ".txt"))


def build(names):
    steps = []
    if any(n in TESTS for n in names):
        steps.append(["dotnet", "build", "src/FootballSim.Tests", "-c", "Release", "-v", "q"])
    if any(n in SCENARIOS or n in ("Smoke", "Mash") for n in names):
        steps.append(["dotnet", "build", "godot/Fixture.csproj", "-v", "q"])
        if stale():
            steps.append(["godot", "--headless", "--path", "godot", "--import"])
    for step in steps:
        done = subprocess.run(step, cwd=ROOT, capture_output=True, text=True, encoding="utf-8", errors="replace")
        if done.returncode:
            sys.exit(f"{' '.join(step)}\n{done.stdout}{done.stderr}")


if __name__ == "__main__":
    os.environ.update(GODOT_SILENCE_ROOT_WARNING="1", DOTNET_CLI_TELEMETRY_OPTOUT="1", TESTINGPLATFORM_TELEMETRY_OPTOUT="1")
    OUT.mkdir(parents=True, exist_ok=True)
    times = USUAL | (json.loads(TIMES.read_text()) if TIMES.exists() else {})
    passed = json.loads(LAST.read_text()) if LAST.exists() else {}
    known, asked = [*TESTS, *SCENARIOS, *OTHERS], sys.argv[1:]
    unknown = {n for _, checks in TOUCHED for n in checks} | set(asked) - {"all", "list"}
    if unknown - set(known):
        sys.exit(f"There is no {', '.join(sorted(unknown - set(known)))}. See: python tools/check.py list")
    if asked == ["list"]:
        for name in known:
            print(f"{name:14} {'test' if name in TESTS else 'scenario' if name in SCENARIOS else 'other':9} {times.get(name, '')}")
        sys.exit()
    names = known if asked == ["all"] else asked or changed()
    if not names:
        sys.exit("Nothing that differs from main has a check. Everything: python tools/check.py all")
    start = time.time()
    build(names)
    # The longest go first, so that none is left alone at the end.
    jobs = room()
    print(f"{len(names)} checks, {jobs} at a time", flush=True)
    with ThreadPoolExecutor(jobs) as pool:
        names.sort(key=lambda n: -times.get(n, 999))
        results = dict(zip(names, pool.map(run, names)))
    TIMES.write_text(json.dumps(times, indent=1, sort_keys=True))
    LAST.write_text(json.dumps(passed, indent=1, sort_keys=True))
    failed = [n for n, ok in results.items() if not ok]
    for name in failed:
        lines = [l for l in (OUT / f"{name}.txt").read_text("utf-8", "replace").splitlines() if l.strip()]
        wrong = [l for l in lines if re.search(r"FAIL|failed|ERROR|rror:|Exception|Assert|Expected|Actual|broke off", l)]
        print(f"\n{name}\n" + "\n".join("  " + l[:240] for l in (wrong or lines)[-25:]))
    print(f"\n{len(names) - len(failed)} of {len(names)} passed in {time.time() - start:.0f} s" + (f". Failed: {' '.join(failed)}" if failed else ""))
    sys.exit(bool(failed))
