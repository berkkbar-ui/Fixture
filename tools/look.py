#!/usr/bin/env python3
"""Takes pictures of the game, several at once, and lays them side by side.

    python tools/look.py NAME VIEWS [hour=0,1,2] [quality=2] [size=1920x1080] [seed=8] [more options of the game...]
    python tools/look.py now live:900,body:900 hour=0,2
    python tools/look.py sheet OUT.jpg WIDTH [columns=2] A.png B.png ...      pictures with their names in rows, NAME=FILE for another name
    python tools/look.py pairs OUT.jpg WIDTH BEFORE AFTER [body live ...]     every picture that both folders of VisualReview have, side by side
    python tools/look.py film NAME MOVES [from=side] [fps=30] ... a film as MP4

The pictures go to VisualReview/NAME as VIEW-TICK-hHOUR.jpg. Every game that runs has a user folder of its own in build/look, so none writes over another one's
pictures, and the shader cache in it makes the second time quick. Needs godot on the path, and Pillow; films need ffmpeg or imageio-ffmpeg. Without a screen, as on cloud machines,
the processor draws: take size=960x540 quality=0 for a first look, and the workflow Lab for many pictures.
"""
import os
import shutil
import subprocess
import sys
import time
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
REVIEW = ROOT / "VisualReview"
# A machine without a screen has no graphics card either: the processor draws, for a minute or two a picture, all cores at one.
BLIND = sys.platform == "linux" and not os.environ.get("DISPLAY") and not os.environ.get("WAYLAND_DISPLAY")
# Three games at once fit into 6 GB of video memory.
AT_ONCE = 1 if BLIND else 3
START = ["xvfb-run", "-a", "-s", "-screen 0 1920x1080x24", "godot", "--audio-driver", "Dummy"] if BLIND else ["godot"]


def game(slot, options, limit=110):
    """Runs the game with options of its own user folder and returns that folder's pictures and what it said."""
    home = ROOT / "build" / "look" / slot
    data = home / "Godot" / "app_userdata" / "Fixture"
    data.mkdir(parents=True, exist_ok=True)
    for old in data.glob("*.png"):
        old.unlink()
    env = {**os.environ, "APPDATA": str(home), "XDG_DATA_HOME": str(home)}
    # A game that fails in a check goes on failing in every picture and never ends by itself.
    log = home / "said.txt"
    with open(log, "w", encoding="utf-8") as out:
        try:
            code = subprocess.run([*START, "--path", str(ROOT / "godot"), "--", *options], env=env, stdout=out, stderr=subprocess.STDOUT, timeout=limit * (8 if BLIND else 1)).returncode
        except subprocess.TimeoutExpired:
            code = "never ended"
    said = log.read_text("utf-8", "replace")
    # Where Godot keeps user data differs between systems.
    return next((p.parent for p in home.rglob("*.png") if "shader_cache" not in p.parts), data), said, code


def label(picture, text):
    from PIL import ImageDraw, ImageFont
    draw = ImageDraw.Draw(picture)
    try:
        font = ImageFont.truetype(str(ROOT / "godot/fonts/Body.ttf"), 22)
    except OSError:
        font = ImageFont.load_default()
    box = draw.textbbox((12, 10), text, font=font)
    draw.rectangle((box[0] - 8, box[1] - 6, box[2] + 8, box[3] + 6), fill=(0, 0, 0))
    draw.text((12, 10), text, font=font, fill="white")


def sheet(out, width, files, columns=2):
    from PIL import Image
    pictures = []
    for file in files:
        name, _, path = file.rpartition("=")
        picture = Image.open(path).convert("RGB")
        picture = picture.resize((width, round(picture.height * width / picture.width)), Image.LANCZOS)
        label(picture, name or Path(path).stem)
        pictures.append(picture)
    rows = [pictures[i:i + columns] for i in range(0, len(pictures), columns)]
    whole = Image.new("RGB", (width * columns, sum(max(p.height for p in row) for row in rows)))
    y = 0
    for row in rows:
        for i, picture in enumerate(row):
            whole.paste(picture, (i * width, y))
        y += max(p.height for p in row)
    whole.save(out, quality=90)


def stills(name, views, given):
    from PIL import Image
    folder = REVIEW / name
    folder.mkdir(parents=True, exist_ok=True)
    hours = given.pop("hour", "0").split(",")
    rest = [f"--{k}={v}" if v else f"--{k}" for k, v in ({"quality": "2", "size": "1920x1080", "seed": "8"} | given).items()]
    # Each game takes a part of the views, so that all are busy.
    parts = [views.split(",")] if len(hours) >= AT_ONCE else [views.split(",")[i::max(1, AT_ONCE // len(hours))] for i in range(max(1, AT_ONCE // len(hours)))]
    jobs = [(h, i, part) for h in hours for i, part in enumerate(parts) if part]

    def one(job):
        (hour, i, part), missing = job, []
        data, said, code = game(f"s{hour}{i}", [f"--stills={','.join(part)}", f"--hour={hour}", *rest])
        for view in part:
            which, _, tick = view.partition(":")
            file = data / f"still-{which}-{tick or 0}.png"
            if file.exists():
                Image.open(file).convert("RGB").save(folder / f"{which}-{tick or 0}-h{hour}.jpg", quality=93)
            else:
                missing.append(f"no picture of {view}")
        return missing + [line for line in said.splitlines() if "ERROR" in line or "rror:" in line or "FAIL" in line or "Exception" in line or "   at: " in line][:12] + ([f"code {code}"] if code else [])

    ok = True
    with ThreadPoolExecutor(AT_ONCE) as pool:
        for job, wrong in zip(jobs, pool.map(one, jobs)):
            ok &= not wrong
            print(f"  hour {job[0]}: {' '.join(job[2])}" + ("\n    " + "\n    ".join(wrong) if wrong else ""), flush=True)
    return ok


def film(name, moves, given):
    encoder = shutil.which("ffmpeg") or __import__("imageio_ffmpeg").get_ffmpeg_exe()
    folder = REVIEW / name
    folder.mkdir(parents=True, exist_ok=True)
    fps = given.get("fps", "30")
    rest = [f"--{k}={v}" if v else f"--{k}" for k, v in ({"quality": "2", "size": "1280x720", "seed": "8", "fps": fps} | given).items()]

    def one(move):
        slot = "f" + move.replace(":", "-") + given.get("from", "side") + given.get("hour", "0")
        data, said, _ = game(slot, [f"--film={move}", *rest], 600)
        pictures = sorted(data.glob("film-*.png"))
        if not pictures:
            return f"{move}: nothing. {said[-600:]}"
        stem = pictures[0].stem.rsplit("-", 1)[0]
        out = folder / f"{stem[5:]}-{given.get('from', 'side')}-h{given.get('hour', '0')}.mp4"
        subprocess.run([encoder, "-y", "-loglevel", "error", "-framerate", fps, "-i", str(data / f"{stem}-%04d.png"), "-c:v", "libx264", "-crf", "18", "-pix_fmt", "yuv420p", str(out)], check=True)
        frames = folder / f"{stem[5:]}-{given.get('from', 'side')}-h{given.get('hour', '0')}"
        shutil.rmtree(frames, ignore_errors=True)
        frames.mkdir()
        step = max(1, len(pictures) // 8)
        for p in pictures[::step][:8]:
            shutil.copy(p, frames / p.name)
        return f"{out.name}: {len(pictures)} pictures"
    with ThreadPoolExecutor(AT_ONCE) as pool:
        for line in pool.map(one, moves.split(",")):
            print("  " + line, flush=True)


if __name__ == "__main__":
    start = time.time()
    if len(sys.argv) < 3:
        sys.exit(__doc__)
    ok = True
    if sys.argv[1] == "sheet":
        columns = [a[8:] for a in sys.argv[4:] if a.startswith("columns=")]
        sheet(sys.argv[2], int(sys.argv[3]), [a for a in sys.argv[4:] if not a.startswith("columns=")], int(columns[0]) if columns else 2)
    elif sys.argv[1] == "pairs":
        old, new = (REVIEW / a for a in sys.argv[4:6])
        both = [f.name for f in sorted(old.glob("*.jpg")) if (new / f.name).exists() and (not sys.argv[6:] or any(f.name.startswith(a) for a in sys.argv[6:]))]
        if not both:
            sys.exit(f"{old} and {new} have no picture in common")
        sheet(sys.argv[2], int(sys.argv[3]), [f"{when} {Path(name).stem}={folder / name}" for name in both for when, folder in (("before", old), ("after", new))])
    else:
        moving = sys.argv[1] == "film"
        name, what, *more = sys.argv[2:] if moving else sys.argv[1:]
        given = {k: v for k, _, v in (a.partition("=") for a in more)}
        ok = (film if moving else stills)(name, what, given) is not False
    print(f"{time.time() - start:.0f} s")
    sys.exit(not ok)
