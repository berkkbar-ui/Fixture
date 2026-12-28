"""Draws the mark of the game and everything made of it. Needs numpy and pillow, and the typefaces of tools/fonts.py.

    python tools/icon.py

Writes godot/icon.png            the icon of the program, 512 pixels
       godot/splash.png          what stands on the screen while the game starts
       godot/textures/mark.png   the mark alone, for the menus and the graphics of a match
       godot/textures/logo.png   mark and name without a ground, for the first page
       docs/logo.png             mark and name, for README.md

The mark is a K at full speed: an upright, and a blade folded out of one strip that shoots off it. The slant is that of the type beside it.
"""
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
# Each pixel is the mean of FINE by FINE.
FINE = 4
SLANT = np.tan(np.radians(10))


def rgb(text):
    return np.array([int(text[i:i + 2], 16) / 255 for i in (0, 2, 4)])


# COAL and CHALK are those of Palette.cs. Its GRASS lies in the middle of the blade.
COAL, CHALK = rgb("0b0d11"), rgb("f3f4f6")

# The mark in a box from 0 to 1 before it is slanted. Each part: its corners, and from where to where which colours run across it.
WIDE, UPRIGHT, SPLIT, STRIP = 1.06, .27, .062, .30
X0 = UPRIGHT + SPLIT
PARTS = [
    ([(0, 0), (UPRIGHT, 0), (UPRIGHT, 1), (0, 1)], (0, 0), (0, 1), ("ffffff", "c4ccd8")),
    ([(X0, .5), (WIDE - STRIP - .04, 0), (WIDE - .04, 0), (X0 + STRIP, .5)], (X0, .5), (WIDE, 0), ("2fae55", "4cc45c", "a6ee62")),
    ([(X0, .5), (X0 + STRIP, .5), (WIDE, 1), (WIDE - STRIP, 1)], (X0, .5), (WIDE, 1), ("0c5a30", "1b8745", "37b358")),
]


def surface(w, h, colour=None):
    out = np.zeros((h * FINE, w * FINE, 4))
    if colour is not None:
        out[:] = [*colour, 1]
    return out


def grid(paint):
    y, x = np.mgrid[0:paint.shape[0], 0:paint.shape[1]]
    return (x + .5) / FINE, (y + .5) / FINE


def mark(paint, left, top, high):
    """The mark, as high as that. Returns where its lower right corner is."""
    at = lambda p: np.array([left + (p[0] + (1 - p[1]) * SLANT) * high, top + p[1] * high])
    x, y = grid(paint)
    for corners, start, end, colours in PARTS:
        shape = Image.new("1", (paint.shape[1], paint.shape[0]))
        ImageDraw.Draw(shape).polygon([tuple(at(p) * FINE) for p in corners], fill=1)
        inside = np.array(shape)
        a, way = at(start), at(end) - at(start)
        share = np.clip(((x - a[0]) * way[0] + (y - a[1]) * way[1]) / (way @ way), 0, 1)[inside]
        stops = np.array([rgb(c) for c in colours])
        paint[inside, :3] = np.stack([np.interp(share, np.linspace(0, 1, len(stops)), stops[:, i]) for i in range(3)], -1)
        paint[inside, 3] = 1
    return left + WIDE * high


def picture(paint):
    """Averaged in light as it adds up, so that edges come out even."""
    h, w = paint.shape[0] // FINE, paint.shape[1] // FINE
    small = paint.reshape(h, FINE, w, FINE, 4)
    alpha = small[..., 3:].mean((1, 3))
    colour = (small[..., :3] ** 2.2 * small[..., 3:]).mean((1, 3)) / np.maximum(alpha, 1e-6)
    # Clear pixels are light, or a smaller copy of the picture would get dark edges.
    colour = np.where(alpha > 0, colour ** (1 / 2.2), CHALK)
    # A little noise, less than one step of brightness, keeps soft shades free of bands.
    noise = np.random.default_rng(1).random((h, w, 1)) if np.unique(colour[0].round(4)).size > 3 else .5
    return Image.fromarray(np.concatenate([np.clip(colour * 255 + noise, 0, 255), alpha * 255 + .5], -1).astype(np.uint8))


def light(paint, cx, cy, reach, strength=1.):
    """Coal that is lit from the upper left."""
    x, y = grid(paint)
    far = np.clip(np.hypot(x - cx, y - cy) / reach, 0, 1)[..., None]
    return COAL + (rgb("2a3340") - COAL) * strength * (1 - far) ** 2


def type_(image, text, x, baseline, capitals, colour, space=0., draw=True):
    """Type whose capitals are so many pixels high, with some space between its letters in shares of its size. Returns where it ends."""
    size = capitals / .686
    face, pen = ImageFont.truetype(ROOT / "godot" / "fonts" / "Title.ttf", size), ImageDraw.Draw(image)
    for i, letter in enumerate(text):
        if draw:
            pen.text((x, baseline), letter, font=face, fill=tuple(int(c * 255 + .5) for c in colour), anchor="ls")
        x += face.getlength(text[i:i + 2]) - face.getlength(text[i + 1:i + 2]) + space * size
    return x - space * size


def lockup(w, h, high, ground=None):
    """Mark and name side by side in the middle. ground: coal, lit coal, or nothing.
    Without a width it is as wide as it has to be."""
    big, small, gap = high * .60, high * .225, high * .30
    probe = Image.new("RGB", (8, 8))
    wide = type_(probe, "KICK OFF", 0, 0, big, CHALK, -.012, draw=False)
    span = type_(probe, "FOOTBALL", 0, 0, small, CHALK, draw=False)
    all_ = WIDE * high + gap + wide + SLANT * high * .4
    w = w or round(all_ + 8)
    left, top = (w - all_) / 2, (h - high) / 2
    paint = surface(w, h, COAL if ground else None)
    if ground == "lit":
        paint[..., :3] = light(paint, w * .28, -h * .1, w * .8, .8)
    x = mark(paint, left, top, high) + gap
    out = picture(paint)
    if ground:
        out = out.convert("RGB")
    type_(out, "KICK OFF", x, top + high, big, CHALK, -.012)
    # FOOTBALL runs the whole width of the line below it.
    line = top + small
    space = (wide - span - .06 * high) / 7 / (small / .686)
    type_(out, "FOOTBALL", x + (high - small) * SLANT, line, small, rgb("a2a8b3"), space)
    return out


if __name__ == "__main__":
    icon = surface(512, 512)
    x, y = grid(icon)
    # A tile with round corners, 10 pixels from the edge, and the mark in its middle.
    corner, high = 112, 300
    tile = np.hypot(np.maximum(np.abs(x - 256) - 246 + corner, 0), np.maximum(np.abs(y - 256) - 246 + corner, 0)) < corner
    icon[tile] = np.concatenate([light(icon, 120, 40, 560), np.ones((*tile.shape, 1))], -1)[tile]
    mark(icon, 256 - (WIDE + SLANT * .8) * high / 2, 256 - high / 2, high)
    picture(icon).save(ROOT / "godot" / "icon.png")
    alone = surface(320, 256)
    mark(alone, 4, 4, 248)
    picture(alone).save(ROOT / "godot" / "textures" / "mark.png")
    lockup(0, 208, 200).save(ROOT / "godot" / "textures" / "logo.png")
    lockup(1200, 300, 150, "flat").save(ROOT / "godot" / "splash.png")
    lockup(1280, 360, 160, "lit").save(ROOT / "docs" / "logo.png")
