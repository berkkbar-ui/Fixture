"""Draws the mark and the name of the game and everything made of them. Needs pillow, and the typefaces of tools/fonts.py.

    python tools/icon.py

Writes godot/icon.png            the icon of the program, 512 pixels
       godot/splash.png          what stands on the screen while the game starts
       godot/textures/mark.png   the mark alone, white on nothing: the game gives it its colour
       godot/textures/word.png   the name as it stands beside the mark, likewise
       docs/logo.png             mark and name on white, for README.md

The mark is the place where every fixture begins: the middle of a pitch from above, with the halfway line, the centre circle and the spot left out of a tile.
"""
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
# Each pixel is the mean of FINE by FINE.
FINE = 8
# Palette.cs has the same: Ink, Grass, Turf and Mown.
PAPER, INK, GRASS, TURF, MOWN = "#ffffff", "#1d1d1f", "#18763a", "#2f7d46", "#35884d"
# The two halves of the icon, brighter because it stands alone among others.
HALVES = "#1f8b45", "#2a9f53"
# In shares of the tile: how wide the chalk is, how far the middle of the circle's line is from the spot, and how large that is across.
LINE, CIRCLE, SPOT = .072, .285, .165
# The mark is so much taller than the capitals beside it, and the space between them in shares of its height.
TALL, NEXT = 1.45, .24
# Letters stand closer the larger they are, in shares of the size.
TRACK = -.022
FACE = ROOT / "godot" / "fonts" / "Title.ttf"


def tile(size):
    """Coverage of a square whose edge bends into its corners without a break: a superellipse of the fifth degree."""
    big, half, n = Image.new("L", (size * FINE,) * 2, 0), size * FINE / 2, 5
    pen = ImageDraw.Draw(big)
    for y in range(size * FINE):
        x = half * (1 - abs((y + .5 - half) / half) ** n) ** (1 / n)
        pen.line([half - x, y, half + x - 1, y], fill=255)
    return big.resize((size, size), Image.BOX)


def chalk(w, h, across, line=LINE, spot=SPOT):
    """Coverage of the lines on a picture whose tile would be so many pixels across. The halfway line runs from edge to edge."""
    big = Image.new("L", (w * FINE, h * FINE), 0)
    pen, x, y, s = ImageDraw.Draw(big), w * FINE / 2, h * FINE / 2, across * FINE
    for r, fill in ((CIRCLE + line / 2, 255), (CIRCLE - line / 2, 0), (spot / 2, 255)):
        pen.ellipse([x - r * s, y - r * s, x + r * s - 1, y + r * s - 1], fill=fill)
    pen.rectangle([x - line * s / 2, 0, x + line * s / 2 - 1, h * FINE], fill=255)
    return big.resize((w, h), Image.BOX)


def mark(size):
    return ImageChops.multiply(tile(size), ImageChops.invert(chalk(size, size, size)))


def word(capital):
    """Coverage of the name with capitals so many pixels high. Its upper edge is that of the capital."""
    size = capital * FINE * 1000 / -ImageFont.truetype(FACE, 1000).getbbox("F", anchor="ls")[1]
    face, x = ImageFont.truetype(FACE, size), 0
    big = Image.new("L", (round(size * 5), round(capital * FINE * 1.3)), 0)
    text, pen = "Fixture", ImageDraw.Draw(big)
    left = -face.getbbox("F", anchor="ls")[0]
    # The dot of the i reaches above the capital.
    down = round(capital * FINE * .12)
    for i, letter in enumerate(text):
        pen.text((left + x, down + capital * FINE), letter, font=face, fill=255, anchor="ls")
        x += face.getlength(text[i:i + 2]) - face.getlength(text[i + 1:i + 2]) + TRACK * size
    big = big.crop((0, 0, -(-big.getbbox()[2] // FINE) * FINE, big.height // FINE * FINE))
    return big.resize((big.width // FINE, big.height // FINE), Image.BOX), down / FINE


def beside(size):
    """Coverage of the name as it follows a mark of this size, with the space before it, and as high as that."""
    capital = size / TALL
    letters, down = word(capital)
    out = Image.new("L", (round(size * NEXT) + letters.width, size), 0)
    out.paste(letters, (round(size * NEXT), round((size - capital) / 2 - down)))
    return out


def clear(cover):
    out = Image.new("RGBA", cover.size, "white")
    out.putalpha(cover)
    return out


def logo(size, w, h):
    out, name = Image.new("RGB", (w, h), PAPER), beside(size)
    x, y = (w - size - name.width) // 2, (h - size) // 2
    out.paste(GRASS, (x, y), mark(size))
    out.paste(INK, (x + size, y), name)
    return out


def mown(w, h, strip, colours):
    """Grass from above, mown one way and the other on the two sides of the halfway line."""
    out = Image.new("RGB", (w, h))
    pen = ImageDraw.Draw(out)
    for i in range(-(w // strip), w // strip + 1):
        pen.rectangle([w // 2 + i * strip, 0, w // 2 + (i + 1) * strip - 1, h], fill=colours[i % 2 == 0])
    return out


def icon(size=512, edge=20):
    small = size - 2 * edge
    ground, cover = Image.new("RGB", (size, size), HALVES[0]), Image.new("L", (size, size), 0)
    ground.paste(mown(small, small, small, HALVES), (edge, edge))
    ground.paste("white", (edge, edge), chalk(small, small, small))
    cover.paste(tile(small), (edge, edge))
    ground.putalpha(cover)
    return ground


def splash(w=1920, h=1080):
    """As the change to a replay looks when it is shut: see Wipe in HudStory.cs."""
    out, unit, across = mown(w, h, w // 8, (TURF, MOWN)), w / 1600, w / 1600 * 210 / CIRCLE
    out.paste("white", (0, 0), chalk(w, h, across, 14 * unit / across, 48 * unit / across))
    return out


if __name__ == "__main__":
    icon().save(ROOT / "godot" / "icon.png")
    clear(mark(256)).save(ROOT / "godot" / "textures" / "mark.png")
    clear(beside(192)).save(ROOT / "godot" / "textures" / "word.png")
    splash().save(ROOT / "godot" / "splash.png", optimize=True)
    logo(152, 1280, 360).save(ROOT / "docs" / "logo.png")
