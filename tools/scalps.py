#!/usr/bin/env python3
"""Gives men back the hair that heads.py has not found on their photographs: python tools/scalps.py 3 35

Hair that is as fair as the skin under it was taken for skin, so that 6 parts in 10 of the scalp had none, and from close by men had bald patches with dots around them. All sheets have the
same unwrap, so where hair grows is known from the men on whom it was found: it grows wherever most of them have it. There it takes the colour of the hair that was found on this head, and
keeps the light and shade of the photograph. Run it after heads.py for these men, and once: on a whole scalp it changes nothing.
"""
import sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter

SHEETS = Path(__file__).resolve().parents[1] / "godot" / "textures"
# Men whose hair was found from ear to ear.
WHOLE = 0, 2, 4, 7, 12, 14, 18, 24
# Down to which row of the sheet hair can go above the face, at the temples, where it meets the tops of the ears, and behind the ears. The last two begin so many dots from the middle.
# Ears, brows, lips and beards stay as they are.
ABOVE, TEMPLES, BEHIND, SIDE, EARS = 560, 690, 900, 330, 610
# Hair is darker than the skin on which it grows, by this much at least, or it cannot be told from it.
DARKER = .78


def sheet(n):
    return np.asarray(Image.open(SHEETS / f"head{n}.webp").convert("RGBA")).astype(np.float32) / 255


def soft(a, radius):
    return np.asarray(Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(radius))).astype(np.float32) / 255


def scalp(high, wide):
    """1 where hair of the head can grow, 0 on the face and the ears, and soft between them."""
    y, x = np.mgrid[0:high, 0:wide].astype(np.float32)
    off = np.abs(x - wide / 2)
    end = ABOVE + (TEMPLES - ABOVE) * np.clip((off - SIDE) / 50, 0, 1) + (BEHIND - TEMPLES) * np.clip((off - EARS) / 40, 0, 1)
    return np.clip((end - y) / 60, 0, 1)


def main(men):
    grows = np.median([sheet(n)[..., 3] for n in WHOLE], axis=0)
    grows *= scalp(*grows.shape)
    # From the hairline inwards it grows denser over a centimetre, hair by hair. A line looked like a cap.
    grain = np.random.default_rng(3).random(grows.shape).astype(np.float32)
    grain = soft(grain, .9)
    grain = np.clip(.5 + (grain - grain.mean()) / grain.std() * .22, 0, 1)
    dense = np.clip((soft(grows, 24) - .48) / .46, 0, 1)
    dense = np.clip(dense * 1.6 - (1 - dense) * grain, 0, 1)
    for n in men:
        s = sheet(n)
        top = s
        bare = (grows > .5) & (top[..., 3] < .6)
        print(f"head{n}: {100 * bare.sum() / (grows > .5).sum():.0f} % of the scalp without hair")
        if bare.sum() < .05 * (grows > .5).sum():
            continue
        light = top[..., :3] @ np.float32([.3, .59, .11])
        found = (grows > .8) & (top[..., 3] > .9)
        hair = np.median(top[found][:, :3], axis=0)
        # The skin of his forehead, for how dark his hair has to be.
        skin = np.median(s[430:520, 960:1088, :3].reshape(-1, 3), axis=0)
        hair *= min(1, DARKER * (skin @ np.float32([.3, .59, .11])) / (hair @ np.float32([.3, .59, .11])))
        # The strands of the photograph: how much lighter or darker a dot is than its surroundings.
        strands = np.clip(light / np.maximum(soft(light, 24), .02), .55, 1.6)[..., None]
        share = soft(np.where(grows > .5, 1 - top[..., 3], 0), 2)[..., None] * dense[..., None]
        top[..., :3] = top[..., :3] * (1 - share) + hair * strands * share
        top[..., 3] = np.maximum(top[..., 3], dense)
        Image.fromarray((np.clip(s, 0, 1) * 255 + .5).astype(np.uint8), "RGBA").save(SHEETS / f"head{n}.webp", quality=92, method=6, exact=True)


if __name__ == "__main__":
    main([int(a) for a in sys.argv[1:]] or sys.exit(__doc__))
