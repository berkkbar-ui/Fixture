#!/usr/bin/env python3
"""Shortens foreheads: python tools/foreheads.py [NUMBER...], all heads without a number. Run it after heads.py and scalps.py.

The men of the library have their hairline 83 mm above their eyes on average, some 91. That is a forehead of 6 cm over the brows, where a face in balance has a third of its height, 5 at most.
The hairline lies on the photograph, so the photograph is drawn down over the forehead: the hair comes lower, the brows and all below them stay. A head that has it already is left alone.
"""
import json
import struct
import sys
from pathlib import Path
import numpy as np
from PIL import Image

GODOT = Path(__file__).resolve().parents[1] / "godot"
# How high the hairline is over the eyes in millimetres, and by how much it differs from man to man.
HIGH, APART = 70, 1.4
# The rows of the sheet between which it is drawn down: nothing moves above the first and below the last, the brows begin at 455.
TOP, WHOLE, BROWS = 150, 262, 446


def model(n):
    """The points of the skin of a head, where they lie on the sheet, and how high his eyes are."""
    data = (GODOT / "models" / f"Head{n}.glb").read_bytes()
    size = struct.unpack("<I", data[12:16])[0]
    m, body = json.loads(data[20:20 + size]), data[28 + size:]

    def values(i, many):
        a = m["accessors"][i]
        view = m["bufferViews"][a["bufferView"]]
        return np.frombuffer(body, "<f4", a["count"] * many, view.get("byteOffset", 0) + a.get("byteOffset", 0)).reshape(-1, many)
    parts = {m["materials"][p["material"]]["name"]: p["attributes"] for p in m["meshes"][0]["primitives"]}
    eyes = values(parts["Eye"]["POSITION"], 3)
    return values(parts["Head"]["POSITION"], 3), values(parts["Head"]["TEXCOORD_0"], 2), np.median(eyes[np.abs(eyes[:, 0]) > .018, 1])


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def filled(picture, empty):
    """The photograph is cut open over the crown and black between its halves. That gets the hair beside it, mirrored, or it would come down with the rest as a notch."""
    out = picture.copy()
    for row in np.where(empty.any(1))[0]:
        columns = np.where(empty[row])[0]
        left, right = columns.min(), columns.max()
        middle = (left + right + 1) // 2
        for at in range(left, right + 1):
            out[row, at] = picture[row, max(0, 2 * left - at - 1)] if at < middle else picture[row, min(picture.shape[1] - 1, 2 * right - at + 1)]
    return out


def drawn(picture, much, scale):
    """The picture with its hair lower by so many dots of the large sheet, less towards the temples."""
    tall, wide = picture.shape[:2]
    y, x = np.mgrid[:tall, :wide].astype(np.float32)
    row, aside = y * scale, np.abs(x * scale - 1024)
    share = smooth(TOP, WHOLE, row) * smooth(BROWS, WHOLE + 62, row) * smooth(440, 250, aside)
    at = np.clip(y - much / scale * share, 0, tall - 1.001)
    low = at.astype(int)
    part = (at - low)[..., None]
    columns = x.astype(int)
    return picture[low, columns] * (1 - part) + picture[low + 1, columns] * part


def main(men):
    for n in men:
        sheet = GODOT / "textures" / f"head{n}.webp"
        colour = np.asarray(Image.open(sheet).convert("RGBA")).astype(np.float32)
        points, places, eyes = model(n)
        front = (np.abs(points[:, 0]) < .02) & (points[:, 2] < -.04) & (points[:, 1] > eyes + .01)
        rows, heights = places[front, 1] * colour.shape[0], (points[front, 1] - eyes) * 1000
        order = np.argsort(heights)
        hair = np.where(colour[:430, 960:1088, 3].mean(1) > 127)[0].max()
        goal = HIGH + (n * 7 % 5 - 2) * APART
        by_row = np.argsort(rows)
        now = np.interp(hair, rows[by_row], heights[by_row])
        much = np.interp(goal, heights[order], rows[order]) - hair
        if now < goal + 1.5 or much < 6:
            print(f"head{n}: {now:.0f} mm, stays")
            continue
        much = min(much, 78)
        # The cut lies in the middle of the upper rows. Widened by a few dots, as its edge is blurred.
        empty = np.zeros(colour.shape[:2], bool)
        empty[:300, 824:1224] = colour[:300, 824:1224, :3].max(2) < 9
        rows_, columns_ = np.where(empty)
        empty = np.zeros_like(empty)
        for row in np.unique(rows_):
            some = columns_[rows_ == row]
            some = some[np.abs(some - 1024) < 200]
            if len(some) > 2 and np.abs(some - 1024).min() < 12:
                # From the middle outwards, as far as it goes on without a gap.
                line = np.zeros(colour.shape[1], bool)
                line[some] = True
                a = b = some[np.abs(some - 1024).argmin()]
                while line[a - 4:a].any():
                    a -= 1
                while line[b + 1:b + 5].any():
                    b += 1
                empty[max(row - 4, 0):row + 9, a - 7:b + 8] = True
        colour = filled(colour, empty)
        print(f"head{n}: {now:.0f} mm, now {np.interp(hair + much, rows[by_row], heights[by_row]):.0f}")
        Image.fromarray((np.clip(drawn(colour, much, 1), 0, 255) + .5).astype(np.uint8), "RGBA").save(sheet, quality=92, method=6, exact=True)
        relief = GODOT / "textures" / f"head{n}_relief.webp"
        fine = np.asarray(Image.open(relief).convert("RGB")).astype(np.float32)
        half = colour.shape[1] // fine.shape[1]
        fine = filled(fine, empty[::half, ::half])
        Image.fromarray((np.clip(drawn(fine, much, colour.shape[1] / fine.shape[1]), 0, 255) + .5).astype(np.uint8)).save(relief, lossless=True, method=6)


if __name__ == "__main__":
    main([int(a) for a in sys.argv[1:]] or range(36))
