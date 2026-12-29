#!/usr/bin/env python3
"""Makes the skies over the stadium from photographs: godot/textures/sky_afternoon.hdr and sky_evening.hdr.

    python tools/skies.py

Skies of Poly Haven (CC0). Only the upper half is kept. The sun itself is taken out, as the game has a sun of its own that throws shadows, and the light is evened to a mean of one,
so that Stadium.cs alone says how bright an hour is. SUN is where the sun stands in each, for Stadium.cs: how high, and how far around in shares of a turn.
"""
import json
import urllib.request
from pathlib import Path
import cv2
import numpy as np

ROOT = Path(__file__).resolve().parents[1]
SOURCE, OUT = ROOT / "build" / "sources" / "polyhaven", ROOT / "godot" / "textures"
SKIES = dict(afternoon="kloofendal_48d_partly_cloudy_puresky", evening="evening_road_01_puresky")


def fetch(name):
    file = SOURCE / (name + ".hdr")
    if not file.exists():
        SOURCE.mkdir(parents=True, exist_ok=True)
        read = lambda url: urllib.request.urlopen(urllib.request.Request(url, headers={"User-Agent": "asset-fetch/1.0"})).read()
        file.write_bytes(read(json.loads(read(f"https://api.polyhaven.com/files/{name}"))["hdri"]["2k"]["hdr"]["url"]))
    return cv2.imread(str(file), cv2.IMREAD_UNCHANGED).astype(np.float32)


for hour, name in SKIES.items():
    a = fetch(name)
    high, wide = a.shape[:2]
    level = a @ np.float32((.0722, .7152, .2126))
    y, x = np.unravel_index(cv2.GaussianBlur(level, (0, 0), 4).argmax(), level.shape)
    a, level = a[:high // 2], level[:high // 2]
    # The light that falls on level ground, each ring of the sky by its height and its size.
    up = np.pi / 2 - (np.arange(high // 2) + .5) / high * np.pi
    share = np.sin(up) * np.cos(up)
    most = np.percentile(level, 97) * 1.6
    a = a * np.minimum(1, most / np.maximum(level, 1e-6))[..., None]
    mean = ((a @ np.float32((.0722, .7152, .2126))).mean(1) @ share) / share.sum()
    cv2.imwrite(str(OUT / f"sky_{hour}.hdr"), (a / mean).astype(np.float32))
    print(f"{hour}: the sun stands {90 - y / high * 180:.0f} degrees high, {x / wide:.4f} of a turn around", (OUT / f"sky_{hour}.hdr").stat().st_size // 1024, "KiB")
