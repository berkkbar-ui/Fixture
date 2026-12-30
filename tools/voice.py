"""Lets the crowd sing the names of the invented clubs, with the speech model Kokoro. Everything else that a crowd does is recorded (see sounds.py).

  voice.py MODEL VOICES        writes a chant for each club
  voice.py                     writes only the clapping of each, without the names, for as long as nobody has recorded them

MODEL and VOICES are kokoro-v1.0.onnx and voices-v1.0.bin from https://github.com/thewh1teagle/kokoro-onnx/releases (model-files-v1.0).
Needs kokoro-onnx, numpy, scipy and soundfile.
"""
import pathlib
import sys

import numpy as np
import soundfile
from scipy.signal import butter, fftconvolve, sosfilt

ROOT = pathlib.Path(__file__).resolve().parents[1]
OUT = ROOT / "godot" / "sounds"
RATE = 24000


def clubs():
    """The names of the clubs, from the file the game reads."""
    return [line.split()[1] for line in (ROOT / "src" / "FootballSim.Core" / "Squads.txt").read_text().splitlines() if line.startswith("club ")]


def trim(a):
    """Cut the silence at both ends, and soften the cuts."""
    loud = np.flatnonzero(np.abs(a) > .012 * np.abs(a).max())
    a = a[max(0, loud[0] - 240):loud[-1] + 1200].copy()
    a[:120] *= np.linspace(0, 1, 120)
    a[-960:] *= np.linspace(1, 0, 960)
    return a


def write(name, a):
    a = np.clip(a, -1, 1).astype(np.float32)
    with soundfile.SoundFile(OUT / f"{name}.ogg", "w", RATE, 1 if a.ndim == 1 else 2, format="OGG", subtype="VORBIS", compression_level=.55) as f:
        # In pieces, because the encoder overflows its stack on a long recording.
        for i in range(0, len(a), RATE):
            f.write(a[i:i + RATE])


def stretch(a, pitch):
    """Play a at another pitch."""
    return np.interp(np.arange(0, len(a), pitch), np.arange(len(a)), a, right=0)


class Stand:
    """A stand full of people. Everybody is one of the model's voices at his own pitch, place, distance and moment."""

    def __init__(self, model, seed):
        self.model, self.chance = model, np.random.default_rng(seed)
        self.voices = [v for v in model.get_voices() if v[0] in "ab"] if model else []

    def takes(self, words, speed):
        """Each voice saying it once."""
        found = []
        for voice in self.voices:
            a, _ = self.model.create(self.chance.choice(words), voice=voice, speed=speed, lang="en-gb")
            a = trim(a)
            found.append(a / np.sqrt(np.mean(a * a)))
        return found

    def add(self, mix, takes, at, people, spread):
        """Everybody says it at about the same moment."""
        for _ in range(people):
            a = takes[self.chance.integers(len(takes))]
            own = 1.08 * np.exp(self.chance.normal(0, .075))
            a = stretch(a, own)
            far = self.chance.uniform(0, 1)
            a = sosfilt(butter(1, 5200 - 3600 * far, fs=RATE, output="sos"), a) * (1 - .75 * far)
            start = int((at + max(-at, self.chance.normal(0, spread)) + .05 * far) * RATE)
            a = a[:max(0, len(mix) - start)]
            pan = self.chance.uniform(.15, .85)
            mix[start:start + len(a), 0] += a * np.sqrt(1 - pan)
            mix[start:start + len(a), 1] += a * np.sqrt(pan)

    def clap(self, mix, at, people, spread):
        for _ in range(people):
            n = int(.03 * RATE)
            a = self.chance.normal(0, 1, n) * np.exp(-np.arange(n) / RATE * self.chance.uniform(150, 260))
            low = self.chance.uniform(700, 1300)
            a = sosfilt(butter(1, (low, low * 2.4), "band", fs=RATE, output="sos"), a) * self.chance.uniform(.3, 1) * 1.6
            start = int(max(0, at + self.chance.normal(0, spread)) * RATE)
            a = a[:max(0, len(mix) - start)]
            pan = self.chance.uniform(.15, .85)
            mix[start:start + len(a), 0] += a * np.sqrt(1 - pan)
            mix[start:start + len(a), 1] += a * np.sqrt(pan)

    def finish(self, name, mix):
        """The echo of the stands, and an even level."""
        n = int(1.76 * RATE)
        echo = self.chance.normal(0, 1, (n, 2)) * np.exp(-np.arange(n) / RATE * 6.9 / 1.1)[:, None]
        echo = sosfilt(butter(1, 2600, fs=RATE, output="sos"), echo, axis=0)
        echo /= np.sqrt((echo ** 2).sum(0))
        wet = np.stack([fftconvolve(mix[:, i], echo[:, i])[:len(mix)] for i in (0, 1)], -1)
        out = sosfilt(butter(2, 140, "high", fs=RATE, output="sos"), .5 * mix + .9 * wet, axis=0)
        out[-2400:] *= np.linspace(1, 0, 2400)[:, None]
        # The loudest hundredth of it may touch the ceiling.
        out = np.tanh(out / np.percentile(np.abs(out), 99) * .8)
        write(name, out)
        print(f"{name}: {len(out) / RATE:.1f} s, {np.sqrt(np.mean(out ** 2)):.2f} loud", flush=True)


def crowd(model):
    stand = Stand(model, 5)
    # The name of the club, then five claps, four times over. Without a model they clap a rhythm of their own from beginning to end.
    beat = .58
    alone = [(0, 1, 2, 2.5, 3, 4, 5, 6, 6.5, 7), (0, .5, 1, 2, 3, 4, 4.5, 5, 6, 7), (0, 1, 1.5, 2, 3, 3.5, 4, 5, 6, 6.5), (0, 1, 2, 3, 3.5, 4, 5, 5.5, 6, 7)]
    for club, rhythm in zip(clubs(), alone):
        mix, takes = np.zeros((int((4 * 8 * beat + 1.2) * RATE), 2)), stand.takes([club + "!"], .82) if model else None
        for i in range(4):
            bar = .15 + i * 8 * beat
            if model:
                stand.add(mix, takes, bar, 150, .05)
            for hit in (2.5, 3.5, 4.5, 5, 5.5) if model else rhythm:
                stand.clap(mix, bar + hit * beat, 120, .028)
        stand.finish(club, mix)


if __name__ == "__main__":
    OUT.mkdir(exist_ok=True)
    if len(sys.argv) > 2:
        from kokoro_onnx import Kokoro
        crowd(Kokoro(sys.argv[1], sys.argv[2]))
    else:
        crowd(None)
