"""Draws the mark and the name of the game and everything made of them. Needs pillow, and the typefaces of tools/fonts.py.

    python tools/icon.py

Writes godot/icon.png            the icon of the program, 512 pixels
       godot/splash.png          what stands on the screen while the game starts
       godot/textures/mark.png   the mark alone, white on nothing: the game gives it its colour
       godot/textures/logo.png   mark and name, likewise
       docs/logo.png             mark and name, black on white, for README.md

The mark is the spot where every fixture begins: the centre circle, cut by the halfway line. It has one colour and nothing around it.
"""
from pathlib import Path

from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[1]
# Each pixel is the mean of FINE by FINE.
FINE = 8
PAPER, INK = "#ffffff", "#1d1d1f"
# Mown grass in the light and in the shade, the ground of the icon from top to bottom.
GRASS = (0x4c, 0xc2, 0x5f), (0x1e, 0x93, 0x43)
# How wide the halfway line is in shares of the circle, and the space between mark and name in shares of the height of a capital.
LINE, NEXT = .105, .36
# The mark beside the name is a little taller than its capitals, as a round shape has to be to look equally tall.
ROUND = 1.12
# Letters stand closer the larger they are, in shares of the size.
TRACK = -.022
FACE = ROOT / "godot" / "fonts" / "Title.ttf"


def mark(size):
    """Coverage of the mark, size pixels across."""
    big = Image.new("L", (size * FINE,) * 2, 0)
    pen = ImageDraw.Draw(big)
    pen.ellipse([0, 0, size * FINE - 1, size * FINE - 1], fill=255)
    half = LINE * size * FINE / 2
    pen.rectangle([size * FINE / 2 - half, 0, size * FINE / 2 + half - 1, size * FINE], fill=0)
    return big.resize((size, size), Image.BOX)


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


def lockup(capital, edge=0):
    """Coverage of mark and name side by side."""
    size = round(capital * ROUND)
    letters, down = word(capital)
    out = Image.new("L", (size + round(capital * NEXT) + letters.width + 2 * edge, size + 2 * edge), 0)
    out.paste(mark(size), (edge, edge))
    out.paste(letters, (edge + size + round(capital * NEXT), edge + round((size - capital) / 2 - down)))
    return out


def clear(cover):
    out = Image.new("RGBA", cover.size, "white")
    out.putalpha(cover)
    return out


def on(cover, w, h, ground, colour):
    out = Image.new("RGB", (w, h), ground)
    out.paste(colour, ((w - cover.width) // 2, (h - cover.height) // 2), cover)
    return out


def icon(size=512, edge=20):
    """A tile whose edge bends into its corners without a break: a superellipse of the fifth degree."""
    big, n = Image.new("L", (size * 4,) * 2, 0), 5
    half = size * 2 - edge * 4
    across = [half * (1 - abs(y / half) ** n) ** (1 / n) if abs(y) < half else 0 for y in (k + .5 - size * 2 for k in range(size * 4))]
    pen = ImageDraw.Draw(big)
    for y, x in enumerate(across):
        if x > 0:
            pen.line([size * 2 - x, y, size * 2 + x - 1, y], fill=255)
    shade = Image.linear_gradient("L").resize((size, size), Image.BICUBIC)
    ground = Image.merge("RGB", [shade.point([round(a + (b - a) * i / 255) for i in range(256)]) for a, b in zip(*GRASS)])
    disc = mark(248)
    ground.paste("white", ((size - 248) // 2,) * 2, disc)
    ground.putalpha(big.resize((size, size), Image.BOX))
    return ground


if __name__ == "__main__":
    icon().save(ROOT / "godot" / "icon.png")
    clear(mark(256)).save(ROOT / "godot" / "textures" / "mark.png")
    clear(lockup(128)).save(ROOT / "godot" / "textures" / "logo.png")
    on(lockup(76), 1200, 300, PAPER, INK).save(ROOT / "godot" / "splash.png")
    on(lockup(104), 1280, 360, PAPER, INK).save(ROOT / "docs" / "logo.png")
