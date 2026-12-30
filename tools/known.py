#!/usr/bin/env python3
"""Tells the failures that a release ships with from new ones.

    python tools/known.py dotnet test ...     runs it, shows everything and fails for whatever known.txt does not name

A line of known.txt is "WHAT => MESSAGE # WHY": expressions that have to fit all of the name and all of the message. A check of a scenario may
have none. A test that found several things wrong (Proof.Each) says them with " | " between, and each needs a line of its own. So a known failure hides neither
another one in the same test nor one that got worse: write the figures of today into the expression, not any figure.
No limit is changed for them. A crash still fails. What is mended is named, so that its line can go.
"""
import re
import subprocess
import sys
from pathlib import Path

LIST = Path(__file__).with_name("known.txt")
# How a test, the same test under "dotnet test" and a scenario say that they failed, and how many they say there were.
FOUND = re.compile(r"^\s*(?:failed (FootballSim\.Tests\..+?) \([\dhms .]+\)|(FootballSim\.Tests\..+?) \[FAIL\]|(?:\S+ )?FAIL (.+?))\s*$", re.M)
PASSED = re.compile(r"^\s*(?:passed FootballSim\.Tests\.(.+?) \([\dhms .]+\)|(?:\S+ )?ok   (.+?))\s*$", re.M)
COUNT = re.compile(r"^\s*failed: (\d+)\s*$|\bFailed: (\d+),|^\s*SCENARIOS FAILED \((\d+)\)", re.M)
BROKEN = re.compile(r"\bErrors: [1-9]|^\s*error: [1-9]|Unhandled exception|broke off", re.M)
# What follows the message.
AFTER = re.compile(r"\n\s*(?:at \S|Stack Trace:|Standard output|Output:)|\n\s*\n")


def plain(text):
    return re.sub(r"\x1b\[[\d;]*m", "", text)


def excuses():
    """Name, message and reason of each line, the first two as expressions."""
    lines = [line.split(" # ", 1) for line in LIST.read_text("utf-8").splitlines() if line.strip() and not line.startswith("#")]
    split = [(*(part.strip() for part in what.partition(" => ")[::2]), why.strip()) for what, why in lines]
    return [(re.compile(name), re.compile(message) if message else None, why) for name, message, why in split]


def failures(text):
    """Name and message of each failure, one for each thing that a test found wrong."""
    marks = list(FOUND.finditer(text))
    for mark, after in zip(marks, [*(m.start() for m in marks[1:]), len(text)]):
        test, name = mark[1] or mark[2], next(filter(None, mark.groups())).replace("FootballSim.Tests.", "")
        rest = AFTER.split(text[mark.end():after], maxsplit=1)[0] if test else ""
        said = " ".join(line.strip() for line in rest.splitlines() if line.strip() and not re.match(r"\s*from .+\.dll", line))
        if not test:
            name, _, said = name.partition(" => ")
        for part in said.split(" | "):
            yield name, part


def judge(text):
    """The known failures in what a check printed and the new ones. None if it did not come to its end and say how many there were."""
    text = plain(text)
    counts = [int(next(filter(None, m))) for m in COUNT.findall(text)]
    found = FOUND.findall(text)
    if BROKEN.search(text) or not found or counts != [len(found)]:
        return None
    known, new = [], []
    for name, said in failures(text):
        why = next((why for what, message, why in excuses() if what.fullmatch(name) and (not said if message is None else message.fullmatch(said))), None)
        what = f"{name}: {said}" if said else name
        (new if why is None else known).append(what if why is None else f"{what} ({why})")
    return known, new


def mended(text, ran=""):
    """The lines of known.txt that this run no longer needs: what they name was looked at and is in order. ran: the test class, if the output names no test that passed."""
    text = plain(text)
    passed, found = [a or b for a, b in PASSED.findall(text)], list(failures(text))
    needed = lambda name, message: any(name.fullmatch(n) and (message is None or message.fullmatch(s)) for n, s in found)
    seen = lambda name: any(name.fullmatch(n) for n in [*passed, *(n for n, _ in found)]) or ran and name.pattern.startswith(ran + r"\.")
    # Another figure than the one that is excused can be a worse one.
    lines = excuses()
    other = lambda name: any(name.fullmatch(n) and not any(w.fullmatch(n) and (m is None or m.fullmatch(s)) for w, m, _ in lines) for n, s in found)
    return [name.pattern + (f" => {message.pattern}" if message else "") for name, message, _ in lines if seen(name) and not needed(name, message) and not other(name)]


if __name__ == "__main__":
    run = subprocess.Popen(sys.argv[1:], stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, encoding="utf-8", errors="replace")
    lines = []
    for line in run.stdout:
        print(line, end="", flush=True)
        lines.append(line)
    code, text = run.wait(), "".join(lines)
    print("".join(f"\nMENDED, take it out of known.txt: {m}" for m in mended(text)))
    if code == 0:
        sys.exit()
    verdict = judge(text)
    if not verdict:
        sys.exit(code)
    known, new = verdict
    print("\n".join(["", *("KNOWN " + k for k in known), *("NEW   " + n for n in new)]))
    sys.exit(code if new else 0)
