#!/usr/bin/env python3
"""Tells the failures that a release ships with from new ones.

    python tools/known.py dotnet test ...     runs it, shows everything and fails for whatever known.txt does not name

known.txt has one failure a line, as an expression that has to fit all of it, and the reason. No limit is changed for them: they go on being
measured and printed. A crash, a failure that nobody listed or one that got worse than its line allows still fails.
"""
import re
import subprocess
import sys
from pathlib import Path

LIST = Path(__file__).with_name("known.txt")
# How a test, the same test under "dotnet test" and a scenario say that they failed, and how many they say there were.
FOUND = re.compile(r"^\s*(?:failed (FootballSim\.Tests\..+?) \([\dhms .]+\)|(FootballSim\.Tests\..+?) \[FAIL\]|(?:\S+ )?FAIL (.+?))\s*$", re.M)
COUNT = re.compile(r"^\s*failed: (\d+)\s*$|\bFailed: (\d+),|^\s*SCENARIOS FAILED \((\d+)\)", re.M)
BROKEN = re.compile(r"\bErrors: [1-9]|^\s*error: [1-9]|Unhandled exception|broke off", re.M)


def reasons():
    lines = [line.split(" # ", 1) for line in LIST.read_text("utf-8").splitlines() if line.strip() and not line.startswith("#")]
    return [(re.compile(what.strip()), why.strip()) for what, why in lines]


def judge(text):
    """The known failures in what a check printed and the new ones. None if it did not come to its end and say how many there were."""
    text = re.sub(r"\x1b\[[\d;]*m", "", text)
    found = [next(filter(None, m)).replace("FootballSim.Tests.", "") for m in FOUND.findall(text)]
    counts = [int(next(filter(None, m))) for m in COUNT.findall(text)]
    if BROKEN.search(text) or not found or counts != [len(found)]:
        return None
    known, new = [], []
    for what in found:
        why = next((why for pattern, why in reasons() if pattern.fullmatch(what)), None)
        (new if why is None else known).append(what if why is None else f"{what} ({why})")
    return known, new


if __name__ == "__main__":
    run = subprocess.Popen(sys.argv[1:], stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, encoding="utf-8", errors="replace")
    lines = []
    for line in run.stdout:
        print(line, end="", flush=True)
        lines.append(line)
    code = run.wait()
    if code == 0:
        sys.exit()
    verdict = judge("".join(lines))
    if not verdict:
        sys.exit(code)
    known, new = verdict
    print("\n".join(["", *("KNOWN " + k for k in known), *("NEW   " + n for n in new)]))
    sys.exit(code if new else 0)