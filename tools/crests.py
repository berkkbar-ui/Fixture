"""Draws the crests of the four invented clubs. Needs pillow, numpy and scipy.

    python tools/crests.py [folder]

Writes crest0.png to crest3.png, 512 pixels each, and small0.png to small3.png, the same without letters for where a crest is no higher than a line or two of
text. Without a folder they go to godot/textures, for the pages, the match display and the shirts.

The rules are those of a badge that is sewn on a shirt 80 millimetres high: flat colours, three or four of them and all the club's own, no line and no gap under a
millimetre, capitals of four or more, and one idea in each.

Montblau: the blue mountain is the line that parts the shield, garnet under blue, over the waves of the bay.
Torrenera: the black tower of the name, with the swallowtails of an Italian town, on the pales of the shirt.
Sturmhafen: the anchor of the harbour, white above the waterline and red below it.
Valdoro: the valley is the V, in gold, with the R between its slopes and the crown of the town over the shield.
"""
import re
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont
from scipy.ndimage import distance_transform_edt

ROOT = Path(__file__).resolve().parents[1]
FACE = str(ROOT / "godot" / "fonts" / "Print.ttf")
# A crest is drawn on 100 by 100 units with the origin in the middle, y downwards. Shapes are arrays that say which points lie inside.
SIZE, FINE = 512, 4
S = SIZE * FINE
UNIT = S / 100
Y, X = (np.mgrid[0:S, 0:S] + .5) / UNIT - 50


def path(d, n=96):
    """The points of a line of straight and curved pieces, written as in SVG: M, L and C with absolute places."""
    out = []
    for sign, numbers in re.findall(r"([MLC])([^MLC]*)", d):
        v = np.array(re.findall(r"-?\d*\.?\d+", numbers), float).reshape(-1, 2)
        if sign != "C":
            out.append(v)
            continue
        for k in range(0, len(v), 3):
            t, at = np.linspace(0, 1, n + 1)[1:, None], out[-1][-1]
            out.append((1 - t) ** 3 * at + 3 * t * (1 - t) ** 2 * v[k] + 3 * t * t * (1 - t) * v[k + 1] + t ** 3 * v[k + 2])
    return np.concatenate(out)


def shape(points, both=False):
    """What lies inside a closed line, or inside one of which only the right half is given."""
    p = path(points) if isinstance(points, str) else np.asarray(points, float)
    if both:
        p = np.concatenate([p, p[::-1] * (-1, 1)])
    out = Image.new("1", (S, S))
    ImageDraw.Draw(out).polygon([tuple(v) for v in (p + 50) * UNIT], fill=1)
    return np.array(out)


def oval(a, b, x=0., y=0.):
    return ((X - x) / a) ** 2 + ((Y - y) / b) ** 2 <= 1


def grown(mask, by):
    """The shape with an edge that lies further out everywhere, or further in."""
    return distance_transform_edt(~mask) <= by * UNIT if by > 0 else distance_transform_edt(mask) > -by * UNIT


def face(height):
    return ImageFont.truetype(FACE, round(height * UNIT / .686))


def spaced(text, font, space):
    """Where the middle of each letter lies, and how long the whole is, in units."""
    at, middles = 0., []
    for i, c in enumerate(text):
        wide = font.getlength(c)
        middles.append(at + wide / 2)
        at += font.getlength(text[i:i + 2]) - font.getlength(text[i + 1:i + 2]) + space * UNIT
    return np.array(middles) / UNIT, (at - space * UNIT) / UNIT


def word(text, height, y, space=0., x=0.):
    """A line of capitals around a point."""
    font, out = face(height), Image.new("L", (S, S))
    middles, long = spaced(text, font, space)
    for c, m in zip(text, middles):
        ImageDraw.Draw(out).text(((x + m - long / 2 + 50) * UNIT, (y + height / 2 + 50) * UNIT), c, font=font, fill=255, anchor="ms")
    return np.asarray(out) > 127


def around(text, height, a, b, foot=False, space=0.):
    """Capitals on an oval, whose line runs through their middle, over its top or, to be read from the left as well, along its foot."""
    font, out = face(height), Image.new("L", (S, S))
    middles, long = spaced(text, font, space)
    t = np.linspace(-np.pi, np.pi, 7201)
    way = np.stack([a * np.sin(t), (b if foot else -b) * np.cos(t)], -1)
    along = np.concatenate([[0], np.cumsum(np.hypot(*np.diff(way, axis=0).T))])
    along -= along[3600]
    box = round(height * UNIT * 3)
    for c, m in zip(text, middles):
        k = np.interp(m - long / 2, along, np.arange(7201))
        at = [np.interp(k, np.arange(7201), way[:, i]) for i in (0, 1)]
        ahead = [np.interp(k + 9, np.arange(7201), way[:, i]) - np.interp(k - 9, np.arange(7201), way[:, i]) for i in (0, 1)]
        glyph = Image.new("L", (box, box))
        ImageDraw.Draw(glyph).text((box / 2, box / 2 + height * UNIT / 2), c, font=font, fill=255, anchor="ms")
        glyph = glyph.rotate(-np.degrees(np.arctan2(ahead[1], ahead[0])), Image.BICUBIC)
        corner = [round((v + 50) * UNIT - box / 2) for v in at]
        out.paste(255, corner, glyph)
    return np.asarray(out) > 127


class Crest:
    def __init__(self):
        self.image, self.cover = np.zeros((S, S, 3), np.uint8), np.zeros((S, S), bool)

    def paint(self, mask, colour):
        self.image[mask] = [int(colour[i:i + 2], 16) for i in (1, 3, 5)]
        self.cover |= mask

    def save(self, name):
        # The colour at the edge is that of the crest and not of the nothing beside it.
        near = distance_transform_edt(~self.cover, return_distances=False, return_indices=True)
        out = Image.fromarray(self.image[near[0], near[1]]).resize((SIZE, SIZE), Image.BOX)
        out.putalpha(Image.fromarray((self.cover * 255).astype(np.uint8)).resize((SIZE, SIZE), Image.BOX))
        out.save(name, optimize=True)


def montblau(small):
    blue, navy, garnet, gold = "#1f3f9f", "#14235c", "#8c1738", "#f0c04a"
    c = Crest()
    whole = shape("M0 -44 L39 -44 L39 -4 C39 22 21 39 0 49", True)
    inner = grown(whole, -4.0 if small else -3.6)
    c.paint(whole, navy), c.paint(grown(whole, -1.3), gold), c.paint(inner, blue)
    # Two peaks with slopes of one angle.
    steep, top = 1.12, -26 if small else -14
    ridge = lambda by: Y > np.minimum(top + steep * np.abs(X - 6), top + 17 + steep * np.abs(X + 15)) + by
    line = 2.6 if small else 1.9
    c.paint(ridge(-line * np.hypot(1, steep)) & inner, gold), c.paint(ridge(0) & inner, garnet)
    # The bay: bars of blue and gold with one and the same wave.
    wave = Y - 1.7 * np.cos(X * 2 * np.pi / 13)
    thick, first = (3.6, 17) if small else (2.5, 20.5)
    for k in range(9):
        c.paint((wave > first + k * thick) & inner, gold if k % 2 == 0 and k < 5 else blue)
    if not small:
        c.paint((Y < -23.6) & inner, gold), c.paint((Y < -25.6) & inner, navy)
        c.paint(word("MONTBLAU", 9.0, -33.2, .95), "#ffffff")
    return c


def torrenera(small):
    black, red, white = "#16161a", "#c4151f", "#ffffff"
    c = Crest()
    c.paint(oval(38.6, 49), black), c.paint(oval(37.2, 47.6), white), c.paint(oval(35.6, 46), black)
    ring = (31.0, 41.4) if small else (23.6, 34)
    c.paint(oval(ring[0], ring[1]), white)
    field = oval(ring[0] - 1.6, ring[1] - 1.6)
    z, ground = (1.36, 17.5) if small else (1.0, 13)
    c.paint(field, white)
    # Five red pales and four black ones under the ground on which the tower stands.
    pale = 2 * (ring[0] - 1.6) / 7
    c.paint(field & (Y > ground), black), c.paint(field & (Y > ground + 1.6) & (np.floor((X + ring[0] - 1.6) / pale) % 2 == 0), red)
    box = lambda x0, y0, x1, y1: (X >= x0 * z) & (X <= x1 * z) & (Y >= ground + y0 * z) & (Y <= ground + y1 * z)
    tower = box(-7.6, -30, 7.6, 0) | box(-10.4, -32, 10.4, -27)
    # The foot and the bracket under the battlement spread with the same slope.
    up = (ground - Y) / z
    tower |= (up >= 0) & (up < 5) & (np.abs(X) / z <= 7.6 + (5 - up) * .62)
    tower |= (up > 23) & (up <= 27) & (np.abs(X) / z <= 7.6 + (up - 23) * .7)
    for x in (-8.2, 0, 8.2):
        # A swallowtail is a block out of which a corner is cut.
        near = np.abs(X / z - x)
        tower |= (near <= 2.2) & (up >= 31) & (up <= 38.4 - 1.5 * (2.2 - near))
    c.paint(tower, black)
    c.paint((oval(2.9 * z, 2.9 * z, 0, ground - 7.4 * z) | box(-2.9, -7.4, 2.9, 0)), white)
    c.paint(oval(1.35 * z, 1.35 * z, 0, ground - 19.8 * z) | box(-1.35, -19.8, 1.35, -14.6), white)
    if not small:
        c.paint(around("A.C. TORRENERA", 6.6, 29.6, 40, space=1.35), white)
        c.paint(around("1901", 6.6, 29.6, 40, True, 1.6), white)
    return c


def sturmhafen(small):
    red, white, navy = "#d2101a", "#ffffff", "#14233f"
    c = Crest()
    c.paint(oval(48.6, 48.6), navy), c.paint(oval(47.2, 47.2), white), c.paint(oval(45.4, 45.4), red)
    r = 39.6 if small else 28.6
    c.paint(oval(r, r), white)
    field = oval(r - 1.8, r - 1.8)
    c.paint(field, navy)
    z = 1.36 if small else 1.0
    x, y = X / z, Y / z
    sea = y - 1.25 * np.cos(x * 2 * np.pi / 11.4) > -5.4
    c.paint(field & sea, white)
    # The anchor: ring, stock, shank, arms on one circle, and flukes that are cut along its radii.
    far = np.hypot(x, y - .6)
    anchor = (np.abs(x) <= 2.1) & (y > -14) & (y < 19)
    anchor |= (np.abs(x) <= 10.6) & (np.abs(y + 9.6) <= 1.9)
    hoop = np.hypot(x, y + 17.6)
    anchor |= (hoop <= 4.9) & (hoop >= 2.1)
    angle = np.degrees(np.arctan2(y - .6, np.abs(x)))
    anchor |= (far <= 18.6) & (far >= 14.2) & (angle > 14)
    a, b = np.radians(14), np.array([np.cos(np.radians(14)), np.sin(np.radians(14))]) * 16.4
    tip = np.array([b[0] + 8.2 * np.sin(a), .6 + b[1] - 8.2 * np.cos(a)])
    out, into = b + b / 16.4 * 6.0 + (0, .6), b - b / 16.4 * 6.0 + (0, .6)
    fluke = shape(np.array([tip, out, into]) * z)
    anchor |= fluke | fluke[:, ::-1]
    c.paint(anchor & field & ~sea, white), c.paint(anchor & field & sea, red)
    if not small:
        c.paint(around("SV STURMHAFEN", 7.4, 36.9, 36.9, space=1.5), white)
        c.paint(around("1896", 7.4, 36.9, 36.9, True, 1.7), white)
    return c


def valdoro(small):
    navy, gold, white = "#1a2150", "#d0941f", "#ffffff"
    c = Crest()
    whole = shape("M0 -21 L33 -21 L33 14 C33 36 18 45.5 0 49", True)
    inner = grown(whole, -3.8)
    c.paint(whole, navy), c.paint(grown(whole, -1.4), gold), c.paint(inner, navy)
    # The slopes begin in the upper corners and meet over the foot.
    slope = 57.5 / 33
    depth = lambda by: Y < -21 + (33 - np.abs(X)) * slope + by
    c.paint(inner & depth(0) & ~depth(-20.5), white), c.paint(inner & depth(-2.9) & ~depth(-17.6), gold)
    c.paint(word("R", 13.0, -9.4), white)
    # The crown: five points between arcs, over a band.
    band, foot = (Y > -29.4) & (Y < -23.4), np.abs(X) <= 21.4 + (-23.4 - Y) * .28
    crown = band & foot
    body = shape([(-22.8, -30.2), (22.8, -30.2), (28.2, -41), (20.2, -36.4), (14.2, -44.2), (7.2, -37.2), (0, -46.4), (-7.2, -37.2), (-14.2, -44.2), (-20.2, -36.4), (-28.2, -41)])
    pearls = np.zeros((S, S), bool)
    for x, y in ((0, -46.6), (14.2, -44.2), (-14.2, -44.2), (28.2, -41), (-28.2, -41)):
        pearls |= oval(2.5, 2.5, x, y)
    crown |= body | pearls
    c.paint(grown(crown, 1.4) & (Y < -21), navy), c.paint(crown, gold)
    c.paint((np.abs(Y + 30.3) < .75) & (np.abs(X) < 23.4), navy)
    if not small:
        for x in (-14, -7, 0, 7, 14):
            c.paint(np.abs(X - x) + np.abs(Y + 26.4) <= 1.9, navy)
    return c


if __name__ == "__main__":
    out = Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / "godot" / "textures"
    for i, crest in enumerate((montblau, torrenera, sturmhafen, valdoro)):
        crest(False).save(out / f"crest{i}.png")
        crest(True).save(out / f"small{i}.png")
