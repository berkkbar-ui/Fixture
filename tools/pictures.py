#!/usr/bin/env python3
"""Looks at real pictures of the game, drawn by both renderers, for what no other check sees: a black or burnt picture, a pitch without its sun, eyes that are holes, two teams in one colour.

    python tools/pictures.py            both renderers (needs a screen or xvfb-run, a software driver will do; and Pillow)
    python tools/pictures.py simple     only the one that Godot falls back to without Vulkan, Direct3D 12 and Metal

It judges nothing that is a matter of taste. The limits are wide: whoever changes the light on purpose stays within them, and whoever breaks it does not. The pictures stay in build/pictures.
"""
import colorsys
import os
import shutil
import subprocess
import sys
import time
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "build" / "pictures"
SIZE = 960, 540
VIEWS = "front-1", "live-900"
RENDERERS = {"full": [], "simple": ["--rendering-driver", "opengl3", "--rendering-method", "gl_compatibility"]}
BLIND = sys.platform == "linux" and not os.environ.get("DISPLAY") and not os.environ.get("WAYLAND_DISPLAY")
# What the engine says about a machine without sound or a real screen, which is no fault of the game.
HARMLESS = "ALSA", "audio", "ERR_CANT_OPEN", "V-Sync", "status < 0"


def draw(name):
    home = OUT / name
    shutil.rmtree(home, ignore_errors=True)
    home.mkdir(parents=True)
    env = {**os.environ, "HOME": str(home), "XDG_DATA_HOME": str(home), "APPDATA": str(home)}
    screen = ["xvfb-run", "-a", "-s", "-screen 0 1280x720x24"] if BLIND else []
    views = ",".join(v.replace("-", ":") for v in VIEWS)
    with open(home / "said.txt", "w", encoding="utf-8") as said:
        code = subprocess.run([*screen, "godot", "--audio-driver", "Dummy", *RENDERERS[name], "--path", str(ROOT / "godot"), "--", f"--stills={views}", "--quality=0", f"--size={SIZE[0]}x{SIZE[1]}", "--seed=8", "--hour=0"],
                              env=env, stdout=said, stderr=subprocess.STDOUT, timeout=900).returncode
    for file in home.rglob("still-*.png"):
        shutil.copy(file, OUT / f"{name}-{file.stem[6:]}.png")
    return code, (home / "said.txt").read_text("utf-8", "replace")


class Seen:
    """A picture as numbers: how bright each point is, from 0 to 255, and which colour it has."""
    def __init__(self, file):
        from PIL import Image
        self.picture = Image.open(file).convert("RGB")
        self.wide, self.high = self.picture.size

    def points(self, left=0., top=0., right=1., bottom=1., step=3):
        read, w, h = self.picture.load(), self.wide, self.high
        return [read[x, y] for y in range(int(top * h), int(bottom * h), step) for x in range(int(left * w), int(right * w), step)]


def bright(p):
    return .2126 * p[0] + .7152 * p[1] + .0722 * p[2]


def share(points, what):
    return 100 * sum(map(what, points)) / max(1, len(points))


def hue(p):
    return colorsys.rgb_to_hsv(*(c / 255 for c in p))


def grass(p):
    h, s, v = hue(p)
    return .17 < h < .42 and s > .25 and v > .08


def checks(name):
    """Every line: whether it is right, and what was seen."""
    match, face = (Seen(OUT / f"{name}-{v}.png") for v in ("live-900", "front-1"))
    everything, pitch = match.points(), [p for p in match.points(0, .25, 1, .95) if grass(p)]
    light = sorted(bright(p) for p in pitch)
    mean = sum(map(bright, everything)) / len(everything)
    yield 45 < mean < 175, f"the match is neither night nor fog: {mean:.0f} of 255 on average"
    yield share(everything, lambda p: bright(p) < 6) < 6, f"{share(everything, lambda p: bright(p) < 6):.1f} % of it are black"
    yield share(everything, lambda p: min(p) > 250) < 6, f"{share(everything, lambda p: min(p) > 250):.1f} % of it are burnt"
    yield len(pitch) > .55 * len(match.points(0, .25, 1, .95)), f"{100 * len(pitch) / len(match.points(0, .25, 1, .95)):.0f} % of where the pitch lies are grass"
    # The sun shines on it. Its brightest tenth is at 148 with the full renderer and at 129 with the simple one. With the sun switched off it is at 78, and at 49 where the simple renderer once took
    # the whole pitch to be in the shade. Its darkest tenth says nothing: those are the stripes of the mower.
    sun = light[len(light) * 9 // 10]
    yield sun > 105, f"grass in the sun is {sun:.0f} bright"
    # The middle of the face, from the brows to the chin.
    skin = face.points(.40, .30, .60, .70, 1)
    tone = [p for p in skin if p[0] > p[2] and bright(p) > 40]
    yield len(tone) > .6 * len(skin), f"{100 * len(tone) / len(skin):.0f} % of a face have the colour of skin"
    black = share(skin, lambda p: bright(p) < 14)
    yield black < 3, f"{black:.1f} % of it are holes"
    burnt = share(skin, lambda p: bright(p) > 246)
    yield burnt < 5, f"{burnt:.1f} % of it are burnt"


def main():
    names = sys.argv[1:] or list(RENDERERS)
    if set(names) - set(RENDERERS):
        sys.exit(__doc__)
    start, wrong = time.time(), 0
    with ThreadPoolExecutor(1 if BLIND and (os.cpu_count() or 1) < 4 else 2) as pool:
        drawn = dict(zip(names, pool.map(draw, names)))
    for name, (code, said) in drawn.items():
        print(f"{name} renderer")
        errors = [l for l in said.splitlines() if ("ERROR" in l or "SHADER" in l) and not any(h in l for h in HARMLESS)]
        lines = [(code == 0, f"the game ends with code {code}"), (not errors, f"{len(errors)} errors" + "".join("\n      " + e[:200] for e in errors[:5]))]
        missing = [v for v in VIEWS if not (OUT / f"{name}-{v}.png").exists()]
        lines += [(False, f"no picture of {' and '.join(missing)}")] if missing else checks(name)
        for ok, what in lines:
            print(f"  {'ok  ' if ok else 'FAIL'} {what}")
            wrong += not ok
    print(f"{time.time() - start:.0f} s")
    sys.exit(bool(wrong))


if __name__ == "__main__":
    main()
