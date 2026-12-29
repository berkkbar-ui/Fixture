#!/usr/bin/env python3
"""Makes the pictures of the pitch from photographs of real lawn: godot/textures/grass.jpg, grass_normal.jpg and ground.jpg.

    python tools/turf.py

Grass005 of ambientCG (CC0) is a lawn as short as a pitch. grass.jpg holds how each place differs from the mean of the lawn, a fifth as large, so that the shader alone decides what
colour the pitch has. Whatever is broader than a tuft is taken out of it, or the eye would see it repeat. ground.jpg holds what a pitch looks like from the stand, worked out
and without an end: red patches of growth a stride wide, green tufts, blue specks of dry blades.
"""
import sys
import urllib.request
import zipfile
from pathlib import Path
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter

ROOT = Path(__file__).resolve().parents[1]
SOURCE, OUT = ROOT / "build" / "sources" / "ambientcg", ROOT / "godot" / "textures"
SIZE, PART = 2048, 5.


def fetch(name):
    folder = SOURCE / name
    if not folder.exists():
        folder.parent.mkdir(parents=True, exist_ok=True)
        request = urllib.request.Request(f"https://ambientcg.com/get?file={name}_2K-JPG.zip", headers={"User-Agent": "asset-fetch/1.0"})
        kept = folder.with_suffix(".zip")
        kept.write_bytes(urllib.request.urlopen(request).read())
        zipfile.ZipFile(kept).extractall(folder)
    return folder


def linear(a):
    return np.where(a > .04045, ((a + .055) / 1.055) ** 2.4, a / 12.92)


def display(a):
    a = np.clip(a, 0, 1)
    return np.where(a > .0031308, 1.055 * a ** (1 / 2.4) - .055, a * 12.92)


def save(a, name, quality=93):
    Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)).save(OUT / name, quality=quality)
    print(name, (OUT / name).stat().st_size // 1024, "KiB", flush=True)


def lawn():
    folder = fetch("Grass005")
    read = lambda kind: np.asarray(Image.open(next(folder.glob(f"*_{kind}.jpg"))).convert("RGB").resize((SIZE, SIZE), Image.LANCZOS), np.float32) / 255
    colour = linear(read("Color"))
    broad = np.stack([gaussian_filter(colour[..., k], 46, mode="wrap") for k in range(3)], 2)
    detail = colour / np.maximum(broad, 1e-3)
    # The hollows between the blades are a little deeper than a photograph under a grey sky shows them.
    level = detail.mean(2, keepdims=True)
    detail = detail / level * level ** 1.25
    detail /= detail.mean((0, 1))
    save(display(detail / PART), "grass.jpg")
    normal = read("NormalGL")
    normal[..., :2] -= np.stack([gaussian_filter(normal[..., k] - .5, 60, mode="wrap") for k in (0, 1)], 2)
    save(normal, "grass_normal.jpg")


def ground(size=1024):
    dice = np.random.default_rng(11)
    f = np.fft.fftfreq(size)[:, None], np.fft.rfftfreq(size)[None]
    r = np.hypot(*f) * size

    def field(low, high, power):
        a = np.fft.irfft2(np.fft.rfft2(dice.standard_normal((size, size))) * np.where((r >= low) & (r <= high), 1 / np.maximum(r, 1) ** power, 0), (size, size))
        return a / a.std()
    even = lambda a, much: np.clip(.5 + a * much, 0, 1)
    save(np.stack((even(field(2, 80, 1.5), .17), even(field(24, 420, .7), .17), even(np.maximum(field(60, 500, .3) - .6, 0) - .15, .30)), 2), "ground.jpg", 92)


if __name__ == "__main__":
    ground(), lawn()
