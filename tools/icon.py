"""Draws the mark and the name of the game and everything made of them. Needs pillow and numpy, and the typefaces of tools/fonts.py.

    python tools/icon.py

Writes godot/icon.png                the icon of the program, 512 pixels
       godot/Scores.ico              the same for Windows, from 16 to 256 pixels
       godot/Scores.icns             for macOS, with the margin that its icons have
       godot/icons/scores.svg, scores-N.png      for Linux
       godot/icons/mark.svg          the mark alone
       godot/splash.png              what stands on the screen while the game starts
       godot/textures/mark.png       the mark alone, white on nothing: the game gives it its colour
       godot/textures/word.png       the name as it stands beside the mark, likewise
       docs/logo.png                 mark and name for README.md, near-black on white

The mark is a pitch from above in a few white lines of one width with round corners.
"""
from collections import namedtuple
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

ROOT = Path(__file__).resolve().parents[1]
# Each pixel is the mean of FINE by FINE.
FINE = 8
# An icon and what stands on the screen at the start go from ABOVE to BELOW. The colour before that, boot_splash/bg_color in project.godot, is the mean of the two.
WHITE, INK, ABOVE, BELOW = "#ffffff", "#111214", "#3b913b", "#1d6426"
# In shares of the length of the pitch: how wide it is, its lines, all of one width, the turn of its corners, the radius of the centre circle and of the spot, how long the
# penalty areas are and how deep, and the turn of their corners. It is four by three. Beside the name
# its lines are stronger than on an icon, for the sake of the letters.
Pitch = namedtuple("Pitch", "wide line turn circle spot box deep bend")
FINER = .0352
PITCH = Pitch(.75, FINER * .80 / .76, 4 * FINER, 4.75 * FINER, 1.15 * FINER, 12 * FINER, 5 * FINER, 2.4 * FINER)
NAMED = PITCH._replace(line=.0475)
# The same by hand where a line is one or two pixels: how long and wide the pitch is, its lines, how wide the circle is and the spot, and how long and deep the penalty areas are.
SMALL = {16: (12, 10, 1, 6, 0, 0, 0), 24: (18, 14, 2, 8, 0, 0, 0), 32: (24, 18, 2, 10, 2, 0, 0), 48: (36, 28, 2, 16, 4, 14, 7)}
# The capitals are as high as this share of the mark beside them, and the space between them in shares of its height.
CAPITAL, NEXT = .66, .16
# Letters stand a little closer than in text, in shares of the size.
TRACK = -.022
FACE = ROOT / "godot" / "fonts" / "Name.ttf"
# An icon in shares of its side: how long the pitch is from edge to edge of its lines, and how round the corners are. Windows and Linux fill the square, Linux
# but for a narrow margin on large ones. macOS has the shape of its own icons, whose corners begin gently, a tenth of the side empty around it, and a soft shadow.
TALL, ROUND = .76, .21
# What Windows asks for at 100 to 250 per cent in lists, on the taskbar and on the desktop, and the sizes of the icon theme of Linux.
WINDOWS, LINUX = [16, 20, 24, 28, 30, 32, 36, 40, 48, 60, 64, 72, 80, 96, 128, 256], [16, 22, 24, 32, 48, 64, 128, 256, 512]
SHAPES = dict(windows=(0, 2), linux=(1 / 32, 2), macos=(100 / 1024, 3.26))


def mark(size, p=NAMED, share=1.):
    """Coverage of the mark on a square of so many pixels, of which the pitch takes a share. On small ones the lines fall on pixels."""
    fine = FINE if size <= 512 else 4
    s, unit = size * fine, fine if size < 44 else 1
    big = Image.new("L", (s, s), 0)
    pen, snap = ImageDraw.Draw(big), lambda v: round(v / unit) * unit
    side = snap((1 - share) / 2 * s)
    if share < 1 and unit == 1:
        # Four by three to the last part of a pixel, with the same number of them on both sides.
        side = (s - round(share * s / 8) * 8) // 2
    long = s - 2 * side
    line, high = max(unit * (2 if unit > 1 and size >= 19 else 1), snap(p.line * long)), snap(p.wide * long)
    high += (s - high) % (2 * unit)
    # The halfway line has as many pixels on its left as on its right.
    line += (s - line) % (2 * unit) if line > unit else 0
    m = c = s / 2
    half, deep = snap(p.box * long / 2), snap(p.deep * long)
    top = c - high / 2

    def frame(x0, y0, x1, y1, turn, corners=(True,) * 4):
        pen.rounded_rectangle([x0, y0, x1 - 1, y1 - 1], turn, fill=255, corners=corners)
        pen.rounded_rectangle([x0 + line, y0 + line, x1 - line - 1, y1 - line - 1], max(0, turn - line), fill=0, corners=corners)

    def disc(r, fill):
        pen.ellipse([m - r, c - r, m + r - 1, c + r - 1], fill=fill)

    def halfway():
        pen.rectangle([m - line / 2, top, m + line / 2 - 1, top + high - 1], fill=255)

    frame(side, top, s - side, top + high, p.turn * long)
    halfway()
    disc(p.circle * long + line / 2, 255)
    disc(p.circle * long - line / 2, 0)
    # On the smallest there is no room for the penalty areas and for the line inside the circle.
    if long >= 28 * fine:
        halfway()
        for left in (True, False):
            x0, x1 = (side, side + deep) if left else (s - side - deep, s - side)
            frame(x0, c - half, x1, c + half, p.bend * long, (not left, left, left, not left))
    disc(max(unit, snap(p.spot * long)), 255)
    return big.resize((size, size), Image.BOX)


def tuned(size):
    """Coverage of the pitch on a small icon of one of the sizes in SMALL, pixel by pixel."""
    long, wide, line, circle, spot, box, deep = SMALL[size]
    out, m = np.zeros((size, size)), size // 2
    x, y = m - long // 2, m - wide // 2

    def frame(a, b, w, h, corners):
        out[b:b + h, a:a + w] = 255
        out[b + line:b + h - line, a + line:a + w - line] = 0
        # A corner without its last pixels looks round.
        for u, v in corners:
            i, j, up, on = b if v else b + h - 1, a if u else a + w - 1, 1 if v else -1, 1 if u else -1
            if size < 32:
                out[i, j] = 90
                continue
            out[i, j], out[i + up, j], out[i, j + on] = 0, 110, 110
            out[i + line * up, j + line * on] = 150

    frame(x, y, long, wide, [(u, v) for u in (0, 1) for v in (0, 1)])
    # One pixel in the middle of an even number is two at half strength.
    out[y + line:y + wide - line, m - 1:m + 1] = 255 if line > 1 else 140
    v, u = np.mgrid[0:size * FINE, 0:size * FINE] / FINE + .5 / FINE - m
    far = np.hypot(u, v)
    ring = lambda cover: np.asarray(Image.fromarray((cover * 255).astype(np.uint8)).resize((size, size), Image.BOX), float)
    inside, around = ring(far < circle / 2 - line), ring((far < circle / 2) & (far > circle / 2 - line))
    out = np.maximum(out * (1 - inside / 255) if not spot else out, around)
    if spot:
        out[m - spot // 2:m + spot // 2, m - spot // 2:m + spot // 2] = 255
    if box:
        for a in (x, x + long - deep):
            b = m - box // 2
            keep = out[b + line:b + box - line, a + line:a + deep - line].copy()
            out[b:b + box, a:a + deep] = 255
            out[b + line:b + box - line, a + line:a + deep - line] = keep
    return Image.fromarray(out.astype(np.uint8))


def beside(size):
    """Coverage of the name as it follows a mark of this size, with the space before it, and as high as that."""
    capital, high, text = size * CAPITAL * FINE, size * FINE, "Scores"
    points = capital * 1000 / -ImageFont.truetype(FACE, 1000).getbbox("E", anchor="ls")[1]
    face, x = ImageFont.truetype(FACE, points), NEXT * high
    big = Image.new("L", (round(points * 6), high), 0)
    pen, foot = ImageDraw.Draw(big), (high + capital) / 2
    for i, letter in enumerate(text):
        pen.text((x, foot), letter, font=face, fill=255, anchor="ls")
        x += face.getlength(text[i:i + 2]) - face.getlength(text[i + 1:i + 2]) + TRACK * points
    big = big.crop((0, 0, -(-big.getbbox()[2] // FINE) * FINE, high))
    return big.resize((big.width // FINE, size), Image.BOX)


def clear(cover):
    out = Image.new("RGBA", cover.size, "white")
    out.putalpha(cover)
    return out


def logo(size, w, h, ground, ink):
    out, sign, name = Image.new("RGB", (w, h), ground), mark(size), beside(size)
    x, y = (w - size - name.width) // 2, (h - size) // 2
    out.paste(ink, (x, y), sign)
    out.paste(ink, (x + size, y), name)
    return out


def rgb(code):
    return [int(code[i:i + 2], 16) for i in (1, 3, 5)]


def ground(size, kind):
    """Coverage of what the mark stands on, how wide it is, and where it begins."""
    margin, power = SHAPES[kind]
    edge = 0 if kind == "linux" and size <= 48 else round(size * margin)
    side, s = size - 2 * edge, size * FINE
    cover = Image.new("L", (s, s), 0)
    if power == 2:
        ImageDraw.Draw(cover).rounded_rectangle([edge * FINE, edge * FINE, s - edge * FINE - 1, s - edge * FINE - 1], ROUND * side * FINE, fill=255)
    else:
        # The corners reach further along the sides than arcs do, and there is no point at which a side turns into one.
        a = np.linspace(0, np.pi / 2, 361)
        reach, half = .342 * side * FINE, side * FINE / 2
        x, y = (half - reach + reach * f(a) ** (2 / power) for f in (np.cos, np.sin))
        x, y = np.concatenate([x, -x[::-1], -x, x[::-1]]) + s / 2, np.concatenate([y, y[::-1], -y, -y[::-1]]) + s / 2
        ImageDraw.Draw(cover).polygon(list(zip(x, y)), fill=255)
    return cover.resize((size, size), Image.BOX), side, edge


def icon(size=512, kind="windows"):
    """The mark in white on grass green, with light from above, as each system draws its icons."""
    cover, side, edge = ground(size, kind)
    y, x = np.mgrid[0:size, 0:size] + .5
    down, across = np.clip((y - edge) / side, 0, 1), (x - size / 2) / side
    # Smooth from top to bottom, a little lighter where the light falls, and a narrow edge that catches it at the top and loses it at the foot.
    down = down * down * (3 - 2 * down)
    colour = np.array(rgb(ABOVE)) * (1 - down[..., None]) + np.array(rgb(BELOW)) * down[..., None]
    colour += 12 * np.clip(1 - np.hypot(across * 1.1, (y - edge) / side * 1.3), 0, 1)[..., None] ** 2
    if size >= 64:
        solid = np.asarray(cover, float) / 255
        thick = max(1, round(side * .006))
        above, below = (np.clip(solid - np.roll(solid, way * thick, 0), 0, 1)[..., None] for way in (1, -1))
        colour += 26 * above - 14 * below
    noise = np.random.default_rng(1).random((size, size, 1)) - .5
    out = Image.fromarray(np.clip(colour + noise + .5, 0, 255).astype(np.uint8))
    sign = tuned(side) if side in SMALL else mark(side, PITCH if side > 100 else PITCH._replace(line=1.25 * PITCH.line), TALL)
    if size >= 64:
        # The lines lie a little above the grass.
        shade = Image.new("L", (size, size))
        shade.paste(sign, (edge, edge + max(1, round(size * .006))))
        out.paste(tuple(round(v * .5) for v in rgb(BELOW)), (0, 0), shade.filter(ImageFilter.GaussianBlur(size * .014)).point(lambda v: round(v * .26)))
    out.paste(WHITE, (edge, edge), sign)
    out.putalpha(cover)
    if kind != "macos":
        return out
    below = Image.new("L", (size, size))
    below.paste(cover, (0, round(size * 10 / 1024)))
    whole = Image.new("RGBA", (size, size), (0, 0, 0, 0))
    whole.putalpha(below.filter(ImageFilter.GaussianBlur(size * 10 / 1024)).point(lambda v: round(v * .30)))
    return Image.alpha_composite(whole, out)


def svg(size=512, alone=False):
    """The same in lines: for Linux on its ground, and the mark alone."""
    edge = 0 if alone else size * SHAPES["linux"][0]
    side, p = size - 2 * edge, NAMED if alone else PITCH
    long, m = side * (1 if alone else TALL), size / 2
    line, a, b, turn = p.line * long, m - long / 2, m - p.wide * long / 2, (p.bend - p.line / 2) * long
    deep, half = (p.deep - p.line) * long, p.box * long / 2 - line / 2
    paint = "currentColor" if alone else WHITE
    back = "" if alone else f'''<defs><linearGradient id="g" x2="0" y2="1"><stop stop-color="{ABOVE}"/><stop offset="1" stop-color="{BELOW}"/></linearGradient></defs>
<rect x="{edge:g}" y="{edge:g}" width="{side:g}" height="{side:g}" rx="{side * ROUND:.3f}" fill="url(#g)"/>
'''
    box = lambda x, way: (f'<path d="M{x:.3f} {m - half:.3f}h{way * (deep - turn):.3f}q{way * turn:.3f} 0 {way * turn:.3f} {turn:.3f}v{2 * (half - turn):.3f}'
                          f'q0 {turn:.3f} {-way * turn:.3f} {turn:.3f}H{x:.3f}"/>')
    return f'''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {size} {size}">
{back}<g fill="none" stroke="{paint}" stroke-width="{line:.3f}">
<rect x="{a + line / 2:.3f}" y="{b + line / 2:.3f}" width="{long - line:.3f}" height="{p.wide * long - line:.3f}" rx="{p.turn * long - line / 2:.3f}"/>
<path d="M{m:g} {b + line / 2:.3f}v{p.wide * long - line:.3f}"/><circle cx="{m:g}" cy="{m:g}" r="{p.circle * long:.3f}"/>
{box(a + line / 2, 1)}{box(m + long / 2 - line / 2, -1)}
</g>
<circle cx="{m:g}" cy="{m:g}" r="{p.spot * long:.3f}" fill="{paint}"/>
</svg>
'''


def splash(w=1920, h=1080):
    size, x, y = 150, *np.meshgrid(np.linspace(-1, 1, w), np.linspace(0, 1, h))
    # The green of the icon with light from above. The noise of half a step hides the steps between two colours.
    down = (y * y * (3 - 2 * y))[..., None]
    colour = np.array(rgb(ABOVE)) * (1 - down) + np.array(rgb(BELOW)) * down + 12 * np.clip(1 - np.hypot(x * .8, y * 1.2), 0, 1)[..., None] ** 2
    out = Image.fromarray(np.clip(colour + np.random.default_rng(1).random((h, w, 1)), 0, 255).astype(np.uint8))
    name = beside(size)
    x, y = (w - size - name.width) // 2, (h - size) // 2
    out.paste(WHITE, (x, y), mark(size))
    out.paste(WHITE, (x + size, y), name)
    return out


if __name__ == "__main__":
    icons = ROOT / "godot" / "icons"
    icons.mkdir(exist_ok=True)
    icon().save(ROOT / "godot" / "icon.png")
    icon(256).save(ROOT / "godot" / "Scores.ico", sizes=[(n, n) for n in WINDOWS], append_images=[icon(n) for n in WINDOWS[:-1]])
    icon(1024, "macos").save(ROOT / "godot" / "Scores.icns", append_images=[icon(n, "macos") for n in (32, 64, 128, 256, 512)])
    for n in LINUX:
        icon(n, "linux").save(icons / f"scores-{n}.png")
    (icons / "scores.svg").write_text(svg(), encoding="utf-8", newline="\n")
    (icons / "mark.svg").write_text(svg(alone=True), encoding="utf-8", newline="\n")
    clear(mark(256)).save(ROOT / "godot" / "textures" / "mark.png")
    clear(beside(256)).save(ROOT / "godot" / "textures" / "word.png")
    splash().save(ROOT / "godot" / "splash.png", optimize=True)
    logo(152, 1280, 360, WHITE, INK).save(ROOT / "docs" / "logo.png")
