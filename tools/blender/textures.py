"""Draws the original club kits on the kit sheet, and the worn concrete of the stands.

Needs numpy and Pillow: python tools/blender/textures.py. Writes godot/textures. folds.py, limbs.py, crowd.py, tools/turf.py and tools/skies.py write the rest.
"""
import math
import sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFont

sys.path.insert(0, str(Path(__file__).resolve().parent))
import kit

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "godot" / "textures"
FONT = str(ROOT / "godot" / "fonts" / "Print.ttf")


def save(name, a, **options):
    Image.fromarray(np.clip(np.asarray(a) * 255 + .5, 0, 255).astype(np.uint8)).save(OUT / name, **options)


def soft(a, r):
    """A blur that keeps fractions."""
    f = np.fft.fftfreq(a.shape[0])[:, None], np.fft.rfftfreq(a.shape[1])[None]
    return np.fft.irfft2(np.fft.rfft2(a) * np.exp(-2 * (np.pi * r) ** 2 * (f[0] ** 2 + f[1] ** 2)), a.shape)


# The kit sheet: see kit.py. Panels, cuffs and hems follow the seams and are painted by cloth.gdshader.
SIZE = 2048
PX = SIZE / kit.SPAN


def spot(x, z, back=False):
    """Sheet pixel of a point x metres to the player's right and z metres above the ground."""
    u, v = kit.torso(x, z, back)
    return u * SIZE, (1 - v) * SIZE


class Sheet:
    """Masks: red the second colour, green the trim, blue the print."""
    def __init__(self):
        self.mask = [Image.new("L", (SIZE * 2, SIZE * 2)) for _ in range(3)]
        self.draw = [ImageDraw.Draw(m) for m in self.mask]

    def polygon(self, layer, points, value=255):
        self.draw[layer].polygon([(x * 2, y * 2) for x, y in points], fill=value)

    def both(self, layer, points, value=255, mirrored=False):
        """The same shape on the front and the back, and on both sides of the spine if mirrored."""
        for back in (False, True):
            for side in (1, -1) if mirrored else (1,):
                self.polygon(layer, [spot(x * side, z, back) for x, z in points], value)

    def word(self, text, x, z, height, spacing=0):
        font = ImageFont.truetype(FONT, int(height * PX * 2 / .7))
        cx, cy = spot(x, z)
        width = sum(font.getlength(c) + spacing * 2 for c in text) - spacing * 2
        at = cx * 2 - width / 2
        for c in text:
            self.draw[2].text((at, cy * 2), c, font=font, fill=255, anchor="lm")
            at += font.getlength(c) + spacing * 2

    def sleeves(self, layer, value=255, top=kit.SHOULDER, bottom=0.):
        """Both sleeves between two heights of the sheet."""
        self.draw[layer].rectangle([0, (1 - top) * SIZE * 2, SIZE * 2, (1 - bottom) * SIZE * 2], fill=value)

    def fade(self, layer, low, high, value):
        """The whole width in a colour that is strongest at the lower height and gone at the upper one."""
        steps = 60
        for k in range(steps):
            a, b = low + (high - low) * k / steps, low + (high - low) * (k + 1) / steps
            self.both(layer, [(-.31, a), (.31, a), (.31, b), (-.31, b)], int(value * (1 - k / steps) ** 1.5))

    def collar(self, layer, a=0, b=1, value=255):
        """The collar between two shares of its height."""
        self.draw[layer].rectangle([0, (1 - kit.COLLAR - .034 * b) * SIZE * 2, SIZE * 2, (1 - kit.COLLAR - .034 * a) * SIZE * 2], fill=value)

    def maker(self):
        """The manufacturer's mark on the wearer's right breast: two rising bars, invented for this game."""
        for k in (0, 1):
            self.polygon(2, [spot(x, z) for x, z in ((.074 + .017 * k, 1.332), (.084 + .017 * k, 1.332), (.094 + .017 * k, 1.356), (.084 + .017 * k, 1.356))])

    def save(self, name):
        # Nothing lies hidden under the trim: picture compression would let it shine through.
        self.mask[0] = ImageChops.multiply(self.mask[0], ImageChops.invert(self.mask[1]))
        Image.merge("RGB", [m.resize((SIZE, SIZE), Image.LANCZOS) for m in self.mask]).save(OUT / name, optimize=True)


def kits():
    # Harbour: waves woven into the cloth, tone in tone, that calm down towards the chest.
    s = Sheet()
    for i in range(30):
        z0, rise = .82 + i * .0205, .0085 - .0002 * i
        wave = [(x / 100, z0 + rise * math.sin(x * .24 + i * .55)) for x in range(-32, 33)]
        s.both(0, wave + [(x, z + .0095 - .00020 * i) for x, z in reversed(wave)], max(0, 88 - 3 * i))
    s.fade(1, .82, 1.04, 90)
    s.collar(1)
    s.collar(2, .62, .80)
    s.maker()
    s.word("NORTHGATE", 0, 1.215, .036, 5)
    s.save("kit0.png")
    # Atlas: a dark sash with white edges from the right shoulder to the left hip over a fine rib. The back stays plain behind the name and number.
    s = Sheet()
    for k in range(-26, 27):
        s.both(1, [(k * .0118 - .0007, .80), (k * .0118 + .0007, .80), (k * .0118 + .0007, 1.60), (k * .0118 - .0007, 1.60)], 46)
    for layer, grow, value in ((0, .0065, 255), (1, .0065, 0), (0, 0, 0), (1, 0, 255)):
        s.polygon(layer, [spot(x, z) for x, z in ((.31, 1.640 + grow), (.31, 1.510 - grow), (-.31, .955 - grow), (-.31, 1.085 + grow))], value)
    s.collar(1)
    s.collar(0, .5, 1)
    s.collar(1, .5, 1, 0)
    s.maker()
    # The white edges of the sash stop short of the name.
    s.polygon(0, [spot(x, z) for x, z in ((-.128, 1.172), (.128, 1.172), (.128, 1.250), (-.128, 1.250))], 0)
    s.word("VOLTRA", 0, 1.211, .047, 8)
    s.save("kit1.png")
    # Union: black sleeves and shoulders, and pinstripes that fade out on the chest to leave room for the sponsor.
    s = Sheet()
    for k in range(-9, 10):
        for step in range(30):
            low, high = .80 + step * .02, .82 + step * .02
            tone = int(225 * (1 - min(1, max(0, (low - .88) / .27)) * .85))
            s.both(1, [(k * .030 - .0010, low), (k * .030 + .0010, low), (k * .030 + .0010, high), (k * .030 - .0010, high)], tone)
    s.both(1, [(.05, 1.72), (.098, 1.52), (.150, 1.425), (.205, 1.365), (.31, 1.340), (.31, 1.72)], mirrored=True)
    s.sleeves(1)
    s.collar(1)
    s.collar(1, .55, .75, 0)
    s.maker()
    s.word("MERIDIAN", 0, 1.210, .041, 7)
    s.save("kit2.png")
    # Rovers: one broad hoop for the sponsor between two thin ones, over fine dark lines.
    s = Sheet()
    for z in range(0, 44):
        s.both(1, [(-.31, .82 + z * .0150), (.31, .82 + z * .0150), (.31, .8238 + z * .0150), (-.31, .8238 + z * .0150)], int(78 * (1 - z / 52)))
    hoop = lambda layer, a, b, value=255: s.polygon(layer, [spot(x, z) for x, z in ((-.31, a), (.31, a), (.31, b), (-.31, b))], value)
    hoop(1, 1.105, 1.300, 0)
    for a, b in ((1.150, 1.262), (1.128, 1.137), (1.275, 1.284)):
        hoop(0, a, b)
    s.collar(0)
    s.collar(1, 0, .45)
    s.maker()
    s.word("POLAR", 0, 1.206, .056, 10)
    s.save("kit3.png")
    # Goalkeepers: broken shards that thin out towards the hem, dark forearms.
    s = Sheet()
    rng = np.random.default_rng(3)
    for row in range(26):
        for col in range(-8, 9):
            z, x, w = 1.60 - row * .032, col * .038 + (row % 2) * .019, .038
            tone = int(max(0, 150 - row * 7 - rng.integers(0, 80)))
            s.both(0, [(x, z), (x + w, z), (x + w / 2 + rng.uniform(-.006, .006), z - .032)], tone)
    s.sleeves(1, top=.150)
    s.sleeves(1, top=.168, bottom=.160)
    s.collar(1)
    s.maker()
    s.word("FIXTURE", 0, 1.210, .040, 7)
    s.save("kit4.png")

def concrete(size=1024):
    """Seamless wear in three scales: red broad clouds, green streaks and stains, blue pores and grit."""
    rng = np.random.default_rng(9)
    f = np.fft.fftfreq(size)[:, None], np.fft.rfftfreq(size)[None]

    def field(low, high, stretch=1., power=1.6):
        r = np.hypot(f[0] / stretch, f[1]) * size
        band = np.where((r >= low) & (r <= high), 1 / np.maximum(r, 1) ** power, 0)
        a = np.fft.irfft2(np.fft.rfft2(rng.normal(size=(size, size))) * band, (size, size))
        return np.clip(.5 + (a - a.mean()) / a.std() * .19, 0, 1)
    save("concrete.jpg", np.stack((field(1, 60), field(2, 200, .16, 1.2), field(60, 480, 1, .5)), -1), quality=90)


if __name__ == "__main__":
    OUT.mkdir(exist_ok=True)
    kits(), concrete()
