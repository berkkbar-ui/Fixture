#!/usr/bin/env python3
"""Checks the game. Builds once, then runs everything asked for side by side, one process for each test class and scenario.

    python tools/check.py                     what the files touch that differ from main, without the slow ones: a minute or two
    python tools/check.py all                 everything a merge needs
    python tools/check.py Tackling Everyone   these test classes and scenarios
    CHANCE=7 python tools/check.py Chance1    buttons at random, in another order for every number
    python tools/check.py list                what there is, with the seconds it took last time

Prints a line for each and the output only of what failed. The whole output is in build/check, one file each.
"""
import json
import os
import re
import subprocess
import sys
import time
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "build" / "check"
TIMES = OUT / "times.json"
# A minute's worth of patience: what takes longer than this many seconds is left out unless it is asked for.
SLOW = 45

TESTS = sorted(name for file in (ROOT / "src/FootballSim.Tests").glob("*.cs") if "[Fact]" in (text := file.read_text("utf-8")) or "[Theory]" in text
               for name in re.findall(r"^(?:public |internal |sealed )*class (\w+)", text, re.M))
SCENARIOS = re.search(r"Action\[\] all = \[(.*?)\]", (ROOT / "godot/Checks/Scenarios.cs").read_text("utf-8"), re.S)[1].replace(",", " ").split()
OTHERS = ["Smoke", "Publish", "Chance1", "Chance2"]

# What to look at after a change to a file: the first line that fits counts.
TOUCHED = [
    (r"src/FootballSim\.Core/(Netplay|Recording|Lobby|Room|Wan|Wire)", ["Determinism", "NetplayTests", "LobbyTests", "RoomTests", "Networked"]),
    (r"src/FootballSim\.(Core|Tests)/", [*TESTS, "Buttons", "Everyone", "Saves"]),
    (r"godot/(Footballers|motion|models)/|tools/blender/(mo|foot|heads|rig|mesh)", ["Everyone", "Arms", "Posture", "Strikes", "Tackles", "Header", "Saves", "Skills"]),
    (r"godot/(Interface|fonts)/", ["Menus", "Colours", "Orders", "Levels"]),
    (r"godot/Broadcast/", ["Cameras", "Replays", "Highlights", "Replaced", "Fouled"]),
    (r"godot/Sound/", ["Sounds"]),
    (r"godot/Ground/", ["Crowd", "Smoke"]),
    (r"godot/(Controls|Game|Online|Settings)", ["Chance1", "Chance2", "Buttons", "Orders", "Networked", "Restarts"]),
    (r"godot/", ["Smoke"]),
    (r"(tools|\.github|releases)/|CHANGELOG", ["Publish"]),
]


def changed():
    git = lambda *a: subprocess.run(["git", *a], cwd=ROOT, capture_output=True, text=True).stdout.split("\n")
    base = next((b for b in ("origin/main", "main") if git("rev-parse", "--verify", "-q", b)[0]), "HEAD")
    files = {*git("diff", "--name-only", base), *git("ls-files", "--others", "--exclude-standard")} - {""}
    names = []
    for file in files:
        names += next((checks for pattern, checks in TOUCHED if re.match(pattern, file)), [])
    return [n for n in dict.fromkeys(names) if times.get(n, 0) < SLOW]


def command(name):
    game = ["godot", "--headless", "--path", "godot"]
    if name in TESTS:
        return ["dotnet", str(ROOT / ".build/FootballSim.Tests/bin/Release/net11.0/FootballSim.Tests.dll"), "-noColor", "-class", "FootballSim.Tests." + name]
    if name in SCENARIOS:
        return [*game, "--", "--scenarios=" + name]
    if name.startswith("Chance"):
        return [*game, "--fixed-fps", "60", "--", "--profile=chance", "--chance=" + (os.environ.get("CHANCE", "") + name[-1])]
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
    print(f"  {'ok  ' if code == 0 else 'FAIL'} {name} ({times[name]:.0f} s)", flush=True)
    return code == 0


def build(names):
    steps = []
    if any(n in TESTS for n in names):
        steps.append(["dotnet", "build", "src/FootballSim.Tests", "-c", "Release", "-v", "q"])
    if any(n in SCENARIOS or n != "Publish" and n in OTHERS for n in names):
        steps.append(["dotnet", "build", "godot/Fixture.csproj", "-v", "q"])
        if not (ROOT / "godot/.godot/imported").exists():
            steps.append(["godot", "--headless", "--path", "godot", "--import"])
    for step in steps:
        done = subprocess.run(step, cwd=ROOT, capture_output=True, text=True, encoding="utf-8", errors="replace")
        if done.returncode:
            sys.exit(f"{' '.join(step)}\n{done.stdout}{done.stderr}")


if __name__ == "__main__":
    os.environ.update(GODOT_SILENCE_ROOT_WARNING="1", DOTNET_CLI_TELEMETRY_OPTOUT="1", TESTINGPLATFORM_TELEMETRY_OPTOUT="1")
    OUT.mkdir(parents=True, exist_ok=True)
    times = json.loads(TIMES.read_text()) if TIMES.exists() else {}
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
    # A game takes a processor and a gigabyte. The longest go first, so that none is left alone at the end.
    jobs = max(1, os.cpu_count() or 2)
    print(f"{len(names)} checks, {jobs} at a time", flush=True)
    with ThreadPoolExecutor(jobs) as pool:
        names.sort(key=lambda n: -times.get(n, 999))
        results = dict(zip(names, pool.map(run, names)))
    TIMES.write_text(json.dumps(times, indent=1, sort_keys=True))
    failed = [n for n, ok in results.items() if not ok]
    for name in failed:
        lines = [l for l in (OUT / f"{name}.txt").read_text("utf-8", "replace").splitlines() if l.strip()]
        wrong = [l for l in lines if re.search(r"FAIL|failed|ERROR|rror:|Exception|Assert|Expected|Actual|broke off", l)]
        print(f"\n{name}\n" + "\n".join("  " + l[:240] for l in (wrong or lines)[-25:]))
    print(f"\n{len(names) - len(failed)} of {len(names)} passed in {time.time() - start:.0f} s" + (f". Failed: {' '.join(failed)}" if failed else ""))
    sys.exit(bool(failed))
