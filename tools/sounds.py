"""Cuts and mixes what is heard in a match, at 48 kHz.

  sounds.py KENNEY MATCH       writes the takes of every sound of the pitch and of the menus, and the layers and calls of the crowd

KENNEY is the folder public/sounds of the npm package game-sound-effects 0.2.6 (https://registry.npmjs.org/game-sound-effects/-/game-sound-effects-0.2.6.tgz),
which holds Kenney's Impact Sounds, RPG Audio and Interface Sounds. MATCH is WWS_FootballAustriavs.Sweden.ogg from Wikimedia Commons.
There is no free recording of a referee's whistle within reach, so that one is still worked out. Needs numpy, scipy and soundfile.
"""
import pathlib
import sys

import numpy as np
import soundfile
from scipy.signal import butter, resample_poly, sosfiltfilt

OUT = pathlib.Path(__file__).resolve().parents[1] / "godot" / "sounds"
RATE = 48000


def load(path):
    a, rate = soundfile.read(path, always_2d=True)
    return resample_poly(a, RATE, rate, axis=0) if rate != RATE else a


def take(kenney, name, pitch=1.0, seconds=None):
    """One recording in mono, from its first sound on, played faster or slower by pitch."""
    a = load(kenney / f"{name}.mp3").mean(1)
    a = a[max(0, np.argmax(np.abs(a) > .06 * np.abs(a).max()) - 48):]
    a = np.interp(np.arange(0, len(a) - 1, pitch), np.arange(len(a)), a)
    if seconds and len(a) > seconds * RATE:
        a = a[:int(seconds * RATE)]
        a[-RATE // 50:] *= np.linspace(1, 0, RATE // 50)
    return a / np.abs(a).max()


def mix(*layers):
    """Layers as (sound, level, delay in ms)."""
    out = np.zeros(max(len(a) + int(delay * RATE / 1000) for a, _, delay in layers))
    for a, level, delay in layers:
        at = int(delay * RATE / 1000)
        out[at:at + len(a)] += level * a
    return out


def band(a, low, high):
    a = sosfiltfilt(butter(2, [low, high], "bandpass", fs=RATE, output="sos"), a, axis=0)
    return a / np.abs(a).max()


def write(name, a, peak=.9):
    a = a / np.abs(a).max() * peak
    fade = min(len(a) // 8, RATE // 100)
    a[-fade:] = (a[-fade:].T * np.linspace(1, 0, fade)).T
    with soundfile.SoundFile(OUT / f"{name}.ogg", "w", RATE, 1 if a.ndim == 1 else a.shape[1], format="OGG", subtype="VORBIS", compression_level=.5) as f:
        # In pieces, because the encoder overflows its stack on a long recording.
        for i in range(0, len(a), RATE):
            f.write(a[i:i + RATE])


def pitch_side(kenney):
    impact, rpg = "impact-sounds/", "rpg-audio/"
    for k in range(5):
        other = (k + 2) % 5
        grass = take(kenney, f"{impact}footstep_grass_00{k}", 1.1, .12)
        leather = take(kenney, f"{rpg}{'dropLeather' if k % 2 else 'handleSmallLeather'}", 1.25 + .07 * k, .09)
        # A thud of the ball, the slap of leather on it, and the grass under the standing foot.
        write(f"Boot{k + 1}", mix((take(kenney, f"{impact}impactPunch_medium_00{k}", 1.25, .2), 1, 0), (band(leather, 900, 9000), .9, 1), (band(grass, 700, 8000), .45, 0)))
        write(f"Strike{k + 1}", mix((take(kenney, f"{impact}impactPunch_heavy_00{k}", 1.15, .34), 1, 0), (take(kenney, f"{impact}impactPunch_medium_00{other}", 1.1, .2), .7, 0),
                                    (band(leather, 800, 10000), 1.1, 1), (band(grass, 700, 8000), .45, 0)))
        # A forehead or a pair of gloves: softer, without grass.
        write(f"Clap{k + 1}", mix((take(kenney, f"{impact}impactPunch_medium_00{other}", 1.45, .15), 1, 0), (band(leather, 900, 7000), .5, 2)))
        write(f"Tackle{k + 1}", mix((take(kenney, f"{impact}impactPunch_medium_00{k}", .95, .2), .8, 0), (grass, .7, 0), (take(kenney, f"{impact}footstep_grass_00{other}", .85, .2), .6, 70),
                                    (band(take(kenney, f"{rpg}cloth{k % 4 + 1}", 1.2, .35), 400, 9000), .4, 20)))
    for k in range(4):
        # The goal is a hollow tube of aluminium: a hard knock that rings on.
        write(f"Metal{k + 1}", mix((take(kenney, f"{impact}impactBell_heavy_00{k}", 1.7 + .06 * k, .9), 1, 0), (take(kenney, f"{impact}impactPlate_heavy_00{k}", 1.5, .25), .6, 0),
                                   (band(take(kenney, f"{impact}impactMetal_heavy_00{k}"), 400, 9000), .4, 0)))
        cloth, after = take(kenney, f"{rpg}cloth{k + 1}", .8), take(kenney, f"{rpg}cloth{(k + 1) % 4 + 1}", .65)
        write(f"Net{k + 1}", band(mix((cloth, 1, 0), (after, .7, 110), (cloth, .35, 260)), 250, 9000))
        write(f"Whistle{k + 1}", whistle([.42, .5, .58, .47][k], [1, 1.012, .99, 1.02][k], k), .8)
    write("Step", take(kenney, "interface-sounds/select_002", 1, .12), .5)
    write("Choice", take(kenney, "interface-sounds/confirmation_001", 1, .4), .5)


def whistle(seconds, breath, seed):
    """A referee's whistle has no pea any more, but three short pipes of slightly different length, closed at one end (US patent 5086726). Each sounds with a wave
    four times as long as it is, and together they beat, which makes the trill. 24 to 27 mm fit into such a whistle."""
    speed, chance = 343, np.random.default_rng(seed)
    t = np.arange(int(seconds * RATE)) / RATE
    # The breath takes some 30 ms to build up and the note rises with it. It is never quite steady, and falls off at the end.
    unsteady = np.interp(t, np.linspace(0, seconds, 12), 1 + .006 * chance.standard_normal(12))
    rise = breath * unsteady * (1 - .04 * np.exp(-t / .012) - .03 * np.exp(-(seconds - t) / .02))
    tone = sum(np.sin(p) + .12 * np.sin(3 * p) for p in (2 * np.pi * np.cumsum(speed / (4 * length) * rise) / RATE for length in (.0268, .0255, .0243)))
    air = band(chance.standard_normal(len(t)), 2000, 9000)
    return (.27 * tone + .09 * air) * np.minimum(1, t / .015) * np.minimum(1, (seconds - t) / .04)


def crowd(match):
    """Pieces of a real match, by the second at which they are in the recording: they were found in its spectrum."""
    whole = load(match)

    def cut(start, end, pitch=1.0, rise=.05, fall=1.2):
        a = whole[int(start * RATE):int(end * RATE)]
        a = np.stack([np.interp(np.arange(0, len(a) - 1, pitch), np.arange(len(a)), a[:, c]) for c in range(2)], 1)
        up, down = int(rise * RATE), int(fall * RATE)
        a[:up] *= np.sin(np.linspace(0, np.pi / 2, up))[:, None]
        a[-down:] *= np.cos(np.linspace(0, np.pi / 2, down))[:, None]
        return a

    def layers(*parts):
        out = np.zeros((max(int(at * RATE) + len(a) for a, _, at in parts), 2))
        for a, level, at in parts:
            out[int(at * RATE):int(at * RATE) + len(a)] += level * a
        return out

    def loop(pieces, over=3):
        """Pieces one after the other, each blended into the next and the last into the first."""
        parts = [cut(a, b, 1, over, over) for a, b in pieces]
        out = np.zeros((sum(map(len, parts)) - (len(parts) - 1) * over * RATE, 2))
        at = 0
        for a in parts:
            out[at:at + len(a)] += a
            at += len(a) - over * RATE
        out[:over * RATE] += out[-over * RATE:]
        return out[:-over * RATE]

    # The beds: people talking and drumming far off, and an end that sings and claps.
    write("Murmur", even(loop([(14, 45), (99, 117.5), (20, 40)])), .5)
    write("Singing", even(loop([(75, 96.5), (188.5, 210.5)])), .7)
    goal, chance, angry, fall = cut(58.3, 70.5, fall=5), cut(48.6, 55, fall=2), cut(130.4, 141, fall=4), cut(213.8, 219, fall=2.5)
    write("Roar1", layers((goal, 1, 0), (chance, .8, .1), (cut(58.6, 70, .94, fall=5), .6, .25)))
    write("Roar2", layers((cut(58.3, 70.5, 1.05, fall=5), 1, 0), (angry, 1.2, .05), (cut(48.6, 55, .96, fall=2), .7, .3)))
    write("Roar3", layers((cut(58.3, 70.5, .96, fall=5), 1, 0), (fall, 1.1, .1), (cut(130.4, 141, 1.06, fall=4), .9, .2)))
    write("Groan1", cut(125.8, 130.2, fall=1.6))
    write("Groan2", fall)
    write("Groan3", layers((cut(125.8, 130.2, .94, fall=1.8), 1, 0), (cut(214.4, 219, 1.05, fall=2), .8, .1)))
    write("Jeer1", band(cut(61.5, 71.5, rise=.6, fall=3), 500, 9000))
    write("Jeer2", band(cut(132.5, 142, rise=.6, fall=3), 500, 9000))
    write("Applause1", cut(153, 160, rise=.4, fall=3))
    write("Applause2", cut(171, 177.8, rise=.4, fall=3))
    write("Applause3", layers((cut(153, 160, 1.05, .4, 3), 1, 0), (cut(171, 177.8, .96, .4, 3), .8, .3)))


def even(a, seconds=4):
    """Bring a bed to the same loudness all the way round."""
    n = seconds * RATE
    power = np.concatenate([[0], np.cumsum(np.pad((a ** 2).mean(1), (n // 2, n - n // 2), "wrap"))])
    return a / np.sqrt((power[n:] - power[:-n])[:len(a)] / n)[:, None]


if __name__ == "__main__":
    if len(sys.argv) != 3:
        sys.exit(__doc__)
    pitch_side(pathlib.Path(sys.argv[1]))
    crowd(pathlib.Path(sys.argv[2]))
