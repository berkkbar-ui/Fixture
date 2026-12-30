"""The footballers' motion library: recorded human motion where it exists, keyed moves where it does not.

Clips face +y. Times are seconds from the moment that matters (ball contact, landing). The simulation moves the player,
so one-off moves keep only the hips' movement around that path.
"""
import sys
from functools import cache
from pathlib import Path
import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import bvh, human, sources
from motion import *

RATE = 30


def read(name, step=4):
    return bvh.Recording((human.SOURCES / "cmu" / (name + ".bvh")).read_text(), 1, None, step)


def recording(name, ref, step=4):
    return unbent(mend_ankles(retarget(name, read(name, step), ref)), ref, bias(name.split("_")[0]))


@cache
def bias(subject):
    """By how many degrees the recordings of a man bend his left and his right knee too much. Whoever waits on both feet for a second or more has a leg under him that is all but
    straight. Some of these men show 25 to 30 degrees there, for as long as a minute: their knee joints were put too far forward when the markers were read. What is above 6 degrees
    in their straightest moment of standing is taken for that error, in all recordings of the same man. Nobody else is corrected: how far a runner bends his knees is his own."""
    least = [[], []]
    for t in (read(t) for t in sources.TAKES if t.split("_")[0] == subject):
        p, k = t.position, max(1, int(.5 / t.interval))
        pace = lambda b: np.linalg.norm(p[b][k:, :2] - p[b][:-k, :2], axis=1) / (k * t.interval)
        # Upright and with his arms down: a boxer on guard is meant to have his knees bent.
        hang = np.all([p[s + "ForeArm"][:, 2] - p[s + "Hand"][:, 2] > .08 for s in ("Left", "Right")], 0)[:-k] & (p["Hips"][:-k, 2] > .9 * t.rest["Hips"][2])
        still = np.r_[False, (np.maximum(pace("LeftFoot"), pace("RightFoot")) < .08) & (pace("Hips") < .12) & hang, False].astype(int)
        for a, b in zip(np.flatnonzero(np.diff(still) == 1), np.flatnonzero(np.diff(still) == -1)):
            if (b - a) * t.interval < 1:
                continue
            for j, side in enumerate(("Left", "Right")):
                u, v = p[side + "Leg"][a:b] - p[side + "UpLeg"][a:b], p[side + "Foot"][a:b] - p[side + "Leg"][a:b]
                least[j].append(np.percentile(np.degrees(np.arccos(np.clip((u * v).sum(1) / np.linalg.norm(u, axis=1) / np.linalg.norm(v, axis=1), -1, 1))), 5))
    return [float(np.clip(min(x) - 6, 0, 25)) if x else 0. for x in least]


def unbent(clip, ref, much):
    """Takes the error out of his knees. much: degrees for the left and for the right one. The hips rise until the leg that carries him has lost them; his feet stay where they were."""
    q, o = clip.joints(ref), ref["offset"]
    rise, load = [], []
    for j, less in zip("01", much):
        hip, knee, foot = (q[:, INDEX[b + j]] for b in ("Thigh", "Leg", "Foot"))
        a, b = np.linalg.norm(o[INDEX["Leg" + j]]), np.linalg.norm(o[INDEX["Foot" + j]])
        far = np.linalg.norm(foot - hip, axis=1)
        bend = np.degrees(np.arccos(np.clip((far ** 2 - a * a - b * b) / (2 * a * b), -1, 1)))
        rise.append((np.sqrt(a * a + b * b + 2 * a * b * np.cos(np.radians(np.maximum(bend - less, 0)))) - far) * (hip - foot)[:, 2] / far)
        load.append(foot[:, 2])
    w = np.exp(-(np.array(load) - np.min(load, 0)) / .02)
    rise = (np.array(rise) * w).sum(0) / w.sum(0)
    k = max(1, int(.05 * clip.rate))
    window = np.hanning(2 * k + 3)[1:-1]
    clip.hips = clip.hips + np.convolve(np.pad(rise, k, "edge"), window / window.sum(), "valid")[:, None] * (0, 0, 1)
    return onto(clip, ref, q)

def standing(name, ref, a, b):
    """Somebody who stands and waits, from second a to b of a recording, as a loop: he shifts his weight, looks about and lets his arms hang."""
    c = recording(name, ref)
    c = c.cut(int(a * c.rate), int(b * c.rate))
    c = facing(c, range(len(c)))
    c.hips[:, :2] -= c.joints(ref)[:, [INDEX["Foot0"], INDEX["Foot1"]], :2].mean((0, 1))
    c = poised(level(loop(c, int(.7 * c.rate))), ref)
    return Clip("", np.concatenate((c.rotation, c.rotation[:1])), np.concatenate((c.hips, c.hips[:1])), c.rate, loop=True)


# How a footballer stands at rest: his ankles this far from the middle in metres, his toes turned out and his knees bent by this many degrees, and his arms this much further from
# his sides than the men of the recordings, who wore tight suits and no shorts.
APART, TURNED, BENT, ARMS_OUT = .128, 13, 7, 5


def poised(clip, ref):
    """The men of the recordings waited between two takes, with their feet side by side, a knee given way and the weight hung on one hip. A footballer stands on both legs. His
    feet go to where they belong, his knees over his toes, and the straighter leg carries him. What moves in the recording, breath, sway and glances, stays."""
    clip = clip.copy()
    g, o = clip.rotation, ref["offset"]
    q = clip.joints(ref)
    # The pelvis level and square: most of what it hangs to one side goes, and the spine above it, which made up for that, goes back by half.
    side_ = np.degrees(np.arctan2(-g[:, 0, 2, 0], g[:, 0, 0, 0])).mean()
    round_ = np.degrees(np.arctan2(g[:, 0, 1, 0], g[:, 0, 0, 0])).mean()
    for bone, share in (("Hips", .85), ("Spine", .4)):
        g[:, INDEX[bone]] = euler(0, -side_ * share, -round_ * share) @ g[:, INDEX[bone]]
    feet = [q[:, INDEX["Foot" + j]].copy() for j in "01"]
    ahead = (feet[1][:, 1].mean() - feet[0][:, 1].mean()) / 2
    for j, side in ((0, -1), (1, 1)):
        foot, toe = INDEX[f"Foot{j}"], INDEX[f"Toe{j}"]
        feet[j][:, 0] += side * APART - feet[j][:, 0].mean()
        # One foot a little ahead of the other is how people stand, half a step is not.
        feet[j][:, 1] += side * (np.clip(ahead, -.035, .035) - ahead)
        # Flat on the grass, both of them: a raised heel is what bent the other knee.
        feet[j][:] = feet[j].mean(0) * (1, 1, 0) + (0, 0, ref["ankle"])
        g[:, foot] = g[:, toe] = yaw(np.radians(-side * TURNED))
    middle = (feet[0] + feet[1]) / 2
    hips = clip.hips.copy()
    # Over his feet: the joints of the hips four centimetres ahead of the ankles, and a third of the sway from side to side.
    thighs = (q[:, INDEX["Thigh0"]] + q[:, INDEX["Thigh1"]]) / 2 - hips
    hips[:, 0] = middle[:, 0].mean() + (hips[:, 0] - hips[:, 0].mean()) * .35
    hips[:, 1] += middle[:, 1].mean() + .040 - (hips + thighs)[:, 1].mean()
    a, b = np.linalg.norm(o[INDEX["Leg0"]]), np.linalg.norm(o[INDEX["Foot0"]])
    reach = np.sqrt(a * a + b * b + 2 * a * b * np.cos(np.radians(BENT)))
    high = []
    for j in (0, 1):
        root = hips + g[:, 0] @ o[INDEX[f"Thigh{j}"]]
        flat = np.linalg.norm((root - feet[j])[:, :2], axis=1)
        high.append(feet[j][:, 2] + np.sqrt(reach ** 2 - flat ** 2) - (root - hips)[:, 2])
    hips[:, 2] = np.min(high, 0).mean() + (np.min(high, 0) - np.min(high, 0).mean()) * .5
    clip.hips = hips
    for j, side in ((0, -1), (1, 1)):
        upper, lower = INDEX[f"Thigh{j}"], INDEX[f"Leg{j}"]
        root = hips + g[:, 0] @ o[upper]
        over = np.array([side * np.sin(np.radians(TURNED * .7)), np.cos(np.radians(TURNED * .7)), 0])
        for f in range(len(clip)):
            knee, ankle = limb_ik(root[f], feet[j][f], a, b, over)
            hinge = np.cross(ankle - root[f], over)
            g[f, upper], g[f, lower] = basis(knee - root[f], hinge, (0, 0, -1), (1, 0, 0)), basis(ankle - knee, hinge, (0, 0, -1), (1, 0, 0))
        out = euler(0, -side * ARMS_OUT, 0)
        # The hand turns back by as much, so that it hangs.
        # They waited with their elbows drawn back and bent. Arms at rest hang beside the seam of the shorts.
        up, down = euler(9), euler(-4)
        for bone, turn in (("Arm", out @ up), ("Fore", out @ down), ("Hand", euler(0, -side * ARMS_OUT * .5, 0) @ down)):
            g[:, INDEX[f"{bone}{j}"]] = turn @ g[:, INDEX[f"{bone}{j}"]]
    return clip


def upright(clip, ref, lean, less=0., neck=17.):
    """A walk or a run with the trunk this many degrees ahead of upright on average and the neck this many, and on legs whose knees lose so many degrees of bend. The men of the
    recordings ran over a few metres of floor in a room, bent and with their heads down. The rhythm of the strides, of the shoulders and of the arms stays theirs."""
    if less:
        clip = unbent(clip, ref, (less, less))
    clip = clip.copy()
    g, feet = clip.rotation, clip.joints(ref)
    tilt = lambda q, a, b: np.degrees(np.arctan2(*(q[:, INDEX[b]] - q[:, INDEX[a]])[:, 1:].mean(0)))
    for _ in range(4):
        more = tilt(clip.joints(ref), "Hips", "Neck") - lean
        for bones, share in (("Hips", .35), ("Spine", .7), ("Ribs", 1), ("Chest Clav0 Clav1 Arm0 Arm1 Fore0 Fore1 Hand0 Hand1", 1)):
            for b in bones.split():
                g[:, INDEX[b]] = euler(more * share) @ g[:, INDEX[b]]
    for _ in range(2):
        g[:, INDEX["Neck"]] = euler(tilt(clip.joints(ref), "Neck", "Head") - neck) @ g[:, INDEX["Neck"]]
    # The hips stay over the feet they were over.
    return onto(clip, ref, feet)


# How far the upper arms swing ahead of the trunk and behind it, in degrees. In a walk they hang and swing a little, more to the back than to the front. The faster a man runs, the
# further they go: a sprinter's hand comes up to his chin in front, for which his elbow leaves his side, and passes his hip behind. The recordings were made in a room, where nobody
# lets his arms go, and some of their men never brought an elbow ahead of their ribs.
SWING = dict(Walk=(13, 19), Stroll=(11, 17), WalkBack=(9, 14), Jog=(19, 42), JogBack=(14, 32), Easy=(22, 44), Upright=(24, 46), Loose=(27, 50), Run=(26, 48), Driving=(30, 52), Fast=(33, 56), Sprint=(43, 66))
# How much of his own manner each of them keeps.
MANNER = .25


def armed(clip, ref, name):
    """The arms of a gait swing as far as those of real men at that pace, in the recorded rhythm. What the forearms and hands do at the elbow stays."""
    clip = clip.copy()
    g, (ahead, behind) = clip.rotation, SWING[name]
    goal = np.array([-behind, ahead], float)
    for j in "01":
        q = clip.joints(ref)
        own = swings(q, j)
        ends = np.array([own.min(), own.max()])
        want = goal + MANNER * (ends - goal)
        aim = want[0] + (own - ends[0]) * (want[1] - want[0]) / (ends[1] - ends[0])
        for _ in range(4):
            turn = from_rotvec(np.radians(aim - swings(clip.joints(ref), j))[:, None] * (1, 0, 0))
            for bone in ("Arm", "Fore", "Hand"):
                g[:, INDEX[bone + j]] = turn @ g[:, INDEX[bone + j]]
    return clip


def swings(q, j):
    """How far an upper arm is ahead of the trunk in every frame, in degrees, seen from the side."""
    of = lambda a, b: q[:, INDEX[b]] - q[:, INDEX[a]]
    arm, trunk = of("Arm" + j, "Fore" + j), of("Hips", "Neck")
    return np.degrees(np.arctan2(arm[:, 1], -arm[:, 2]) + np.arctan2(trunk[:, 1], trunk[:, 2]))


def mend_ankles(clip, limit=50):
    """Where a foot marker was lost, the recorded foot flips over. No ankle turns further than limit degrees from rest:
    carry the foot across such frames from the last good one to the next."""
    r = local(clip.rotation)
    for b in (INDEX["Foot0"], INDEX["Foot1"]):
        bad = np.degrees(np.linalg.norm(rotvec(r[:, b]), axis=-1)) > limit
        # The frames next to a flip are on their way into it.
        bad = np.convolve(bad, np.ones(3), "same") > 0
        good = np.flatnonzero(~bad)
        for f in np.flatnonzero(bad):
            after = np.searchsorted(good, f)
            a, c = good[max(after - 1, 0)], good[min(after, len(good) - 1)]
            turn = rotvec(r[a, b].T @ r[c, b])
            r[f, b] = r[a, b] @ from_rotvec(turn * ((f - a) / (c - a) if c > a else 0))
    clip.rotation = world(r)
    return clip


def soften_feet(clip):
    """Some recordings bend the toes upwards all the time. Keep the toes in line with the foot."""
    for j in "01":
        clip.rotation[:, INDEX["Toe" + j]] = clip.rotation[:, INDEX["Foot" + j]]
    return clip


def one_off(clip, ref, contact, before, after, rate=60, path=.3):
    """Cut around the contact frame, face +y and remove the travel that the simulation supplies."""
    a, b = contact - int(before * clip.rate), contact + int(after * clip.rate)
    pad = clip.sample(np.clip(np.arange(a, b + 1), 0, len(clip) - 1))
    h = pad.hips[:, :2]
    k = int(path * clip.rate)
    window = np.hanning(2 * k + 1)
    window /= window.sum()
    ends = np.concatenate((h[0] + (np.arange(-k, 0)[:, None]) * (h[1] - h[0]), h, h[-1] + (np.arange(1, k + 1)[:, None]) * (h[-1] - h[-2])))
    smooth = np.stack([np.convolve(ends[:, i], window, "valid") for i in (0, 1)], 1)
    pad.hips[:, :2] -= smooth
    out = resample(pad, rate) if rate != clip.rate else pad
    out.info = dict(start=-before)
    return out


def kick(name, source, ref, before, after, contact_y=-.06):
    """A recorded kick with the right foot. The ball leaves along +y. It is hit beside the standing foot, where the boot is lowest and
    nearly at its fastest."""
    c = soften_feet(recording(source, ref, 2))
    q = c.joints(ref)
    toe, plant = q[:, INDEX["Toe1"]], q[:, INDEX["Foot0"]]
    speed = np.linalg.norm(np.gradient(toe, axis=0), axis=1) * c.rate
    k = int(speed.argmax())
    # Follow the toe from its fastest point to where it passes the standing foot.
    d = toe[min(k + 3, len(toe) - 1)] - toe[k - 3]
    d = d / np.linalg.norm(d)
    angle = np.arctan2(d[0], d[1])
    c = c.turned(angle, c.hips[k])
    q = c.joints(ref)
    toe, plant = q[:, INDEX["Toe1"]], q[:, INDEX["Foot0"]]
    while toe[k, 1] < plant[k, 1] + contact_y:
        k += 1
    while toe[k - 1, 1] > plant[k - 1, 1] + contact_y:
        k -= 1
    out = one_off(c, ref, k, before, after)
    out.name = name
    return out


def compact(clip, bones, gain):
    """The same move with less swing: every pose of the named bones is brought nearer to the one at contact."""
    r = local(clip.rotation)
    k = int(round(-clip.info["start"] * clip.rate))
    for b in bones:
        i = INDEX[b]
        r[:, i] = r[k, i] @ from_rotvec(rotvec(r[k, i].T @ r[:, i]) * gain)
    clip.rotation = world(r)
    return clip


def struck(clip, ref, power=1.):
    """A kick as a footballer strikes it. The recorded men sit down into theirs: the standing knee stays folded, the pelvis tips back and the spine
    curls over it. Here the standing leg gives a little as it is planted and stretches through the ball, so that the hips come up, the trunk stays long
    and the kicking knee snaps straight before the leg swings up. The standing boot stays where it was, and the kicking one at the ball too.
    power: 0 for a side-footed pass, 1 for a shot, more for one with everything he has."""
    g, was, o = clip.rotation, clip.joints(ref), ref["offset"]
    upper, lower = (np.linalg.norm(o[INDEX[b]]) for b in ("Leg0", "Foot0"))
    # The trunk: how much of the pelvis' backward tilt goes, and what the spine then no longer has to curl. The chest and the head stay.
    pelvis = np.degrees(np.arctan2(-g[:, 0, 1, 2], g[:, 0, 2, 2]))
    tip = np.where(pelvis > 0, pelvis * envelope(clip, (-.30, 0), (-.10, .55), (.30, .55), (.55, 0)), 0)
    for f in range(len(clip)):
        for b, share in (("Hips", 1.), ("Spine", .6), ("Ribs", .25)):
            g[f, INDEX[b]] = euler(-tip[f] * share) @ g[f, INDEX[b]]
    # The bend of the standing knee in degrees that a strike allows, from the plant to the end of the swing.
    bend = np.radians(envelope(clip, (-.24, 60), (-.14, 32), (-.04, 40), (.03, 36), (.12, 20), (.24, 14), (.40, 30), (.55, 60)))
    reach = np.sqrt(upper ** 2 + lower ** 2 + 2 * upper * lower * np.cos(bend))
    now = clip.joints(ref)
    away = np.linalg.norm(now[:, INDEX["Thigh0"], :2] - was[:, INDEX["Foot0"], :2], axis=1)
    lift = was[:, INDEX["Foot0"], 2] + np.sqrt(np.maximum(reach ** 2 - away ** 2, .01)) - now[:, INDEX["Thigh0"], 2]
    lift = np.maximum(lift, 0) * envelope(clip, (-.26, 0), (-.12, 1), (.30, 1), (.50, 0))
    window = np.hanning(9)[1:-1]
    clip.hips[:, 2] += np.convolve(np.pad(lift, 3, "edge"), window / window.sum(), "valid")
    now = clip.joints(ref)
    # Away from the ball the kicking foot goes up with the hips, and after it further.
    free = envelope(clip, (-.16, 1), (-.03, 0), (.03, 0), (.14, 1))
    straight = envelope(clip, (0, 0), (.06, .5 * min(power, 1)), (.16, .5 * min(power, 1)), (.34, 0))
    for f in range(len(clip)):
        for j in "01":
            thigh, shin, foot = (INDEX[b + j] for b in ("Thigh", "Leg", "Foot"))
            root, knee, ankle = now[f, thigh], was[f, shin], was[f, foot]
            to = ankle + (0, 0, (now[f, 0, 2] - was[f, 0, 2]) * free[f] if j == "1" else 0)
            if j == "1" and straight[f] > 0:
                d = to - root
                to = root + d * (1 + straight[f] * ((upper + lower) * .985 / np.linalg.norm(d) - 1))
            pole = knee - (was[f, thigh] + ankle) / 2
            bent, end = limb_ik(root, to, upper, lower, pole)
            g[f, thigh] = rig.swing(knee - was[f, thigh], bent - root) @ g[f, thigh]
            turn = rig.swing(ankle - knee, end - bent)
            g[f, shin] = turn @ g[f, shin]
            if j == "1":
                # The boot goes with the shin except at the ball.
                turn = from_rotvec(rotvec(turn) * free[f])
                g[f, foot], g[f, INDEX["Toe1"]] = turn @ g[f, foot], turn @ g[f, INDEX["Toe1"]]
    return clip


def sprint(run, fast):
    """No free recording is faster than 5.3 m/s. Continue the change from run to fast run to a 8.6 m/s sprint:
    larger hip and arm swing, and a heel that folds up under the body."""
    a, b = local(run.rotation), local(fast.rotation)
    r = np.zeros_like(b)
    for i, bone in enumerate(MBONES):
        mean = orthonormal(b[:, i].mean(0)[None])[0]
        swing = rotvec(mean.T @ b[:, i])
        gain = dict(Thigh=1.30, Leg=1.16, Foot=1.05, Arm=1.30, Fore=1.1, Spine=1.15, Ribs=1.15, Chest=1.15).get(bone.rstrip("01"), 1.0)
        r[:, i] = mean @ from_rotvec(swing * gain)
    out = Clip("Sprint", world(r), fast.hips.copy(), SAMPLES / .48, loop=True, speed=8.6, duration=.48)
    out.hips[:, 2] += .012
    return out


def backwards(cycle_, name):
    """Backward running is close to forward running played in reverse, with an upright trunk."""
    c = cycle_.copy()
    c.rotation, c.hips = c.rotation[::-1].copy(), c.hips[::-1].copy()
    # The left foot has to land at sample 0 again: reversed, it lands where it used to leave the ground.
    c.rotation = np.roll(c.rotation, int(.34 * SAMPLES), 0)
    c.hips = np.roll(c.hips, int(.34 * SAMPLES), 0)
    up = local(c.rotation)
    for b, lean in (("Spine", 5), ("Ribs", 4)):
        up[:, INDEX[b]] = up[:, INDEX[b]] @ euler(lean)
    c.rotation = world(up)
    c.name = name
    return c


def closed(clip, a, b, name, speed):
    """One loop of SAMPLES poses from frame a to frame b, with the seam spread over the loop and the travel removed."""
    one = clip.sample(a + (b - a) * np.arange(SAMPLES + 1) / SAMPLES)
    one.hips -= np.linspace(0, 1, SAMPLES + 1)[:, None] * (one.hips[-1] - one.hips[0])
    one.hips[:, :2] -= one.hips[:, :2].mean(0)
    w = np.linspace(0, 1, SAMPLES + 1)[:, None, None, None]
    gap = one.rotation[:1] @ np.swapaxes(one.rotation[-1:], -1, -2)
    one.rotation = orthonormal((1 - w) * one.rotation + w * (gap @ one.rotation))
    one = one.cut(0, SAMPLES)
    duration = (b - a) / clip.rate
    return Clip(name, one.rotation, one.hips, SAMPLES / duration, loop=True, speed=speed, duration=duration)


def alongside(clip, path):
    """The clip as somebody sees it who moves and turns along its path. The simulation supplies that path, bends included."""
    h, k = clip.hips[:, :2], int(path * clip.rate)
    window = np.hanning(2 * k + 3)[1:-1]
    window /= window.sum()
    ends = np.concatenate((h[0] + np.arange(-k, 0)[:, None] * (h[1] - h[0]), h, h[-1] + np.arange(1, k + 1)[:, None] * (h[-1] - h[-2])))
    way = np.stack([np.convolve(ends[:, i], window, "valid") for i in (0, 1)], 1)
    step = np.gradient(way, axis=0) * clip.rate
    # Somebody who hardly moves has no course: he keeps the last one.
    course, moving = np.unwrap(np.arctan2(step[:, 0], step[:, 1])), np.linalg.norm(step, axis=1) > .8
    course = np.interp(np.arange(len(h)), np.flatnonzero(moving), course[moving])
    out = clip.turned(course, np.concatenate((way, np.zeros((len(h), 1))), 1))
    out.hips[:, :2] -= way
    return out


def timed(clip, marks, rate, path=.12):
    """A clip whose times run through the given pairs of time and recorded frame."""
    times, frames = np.array(marks, float).T
    at = np.interp(times[0] + np.arange(int(round((times[-1] - times[0]) * rate)) + 1) / rate, times, frames) if len(marks) < 3 else \
        pchip(times, frames[:, None], times[0] + np.arange(int(round((times[-1] - times[0]) * rate)) + 1) / rate)[:, 0]
    out = alongside(clip, path).sample(at)
    out.rate, out.info = rate, dict(start=times[0])
    return out


def rounded(clip, harmonics=7):
    """A loop without the knock of its seam: only the first harmonics of every curve are kept."""
    def low(x):
        c = np.fft.rfft(x, axis=0)
        c[harmonics + 1:] = 0
        return np.fft.irfft(c, len(x), axis=0)
    clip.rotation, clip.hips = orthonormal(low(clip.rotation)), low(clip.hips)
    return clip


def facing(clip, frames):
    """Turn the clip so that the player faces +y on average over the given frames."""
    return clip.turned(-np.mean(clip.heading()[frames]), clip.hips[0])


def add(clip, bones, pitch, start=None):
    """Add a forward bend in degrees, one value per frame, shared by the named bones."""
    r = local(clip.rotation)
    for b in bones:
        for f in range(len(clip)):
            r[f, INDEX[b]] = r[f, INDEX[b]] @ euler(-pitch[f] / len(bones))
    clip.rotation = world(r)
    return clip


def level(clip):
    """His head level on average, because where a player looks is up to the game."""
    ahead = clip.rotation[:, INDEX["Head"], :, 1].mean(0)
    clip.rotation[:, INDEX["Head"]] = rig.swing(ahead, ahead * (1, 1, 0)) @ clip.rotation[:, INDEX["Head"]]
    return clip


def envelope(clip, *keys):
    t = clip.info["start"] + np.arange(len(clip)) / clip.rate
    return pchip([k[0] for k in keys], np.array([[k[1]] for k in keys], float), t)[:, 0]


# Key poses. x is right, y ahead, z up. Hands are measured from the shoulder in the chest's frame.
UP = dict(hand0=(-.10, .10, .50), hand1=(.10, .10, .50), elbow0=(-1, .2, 0), elbow1=(1, .2, 0))
CROUCH = dict(hips=(0, -.08, .84), body=(14, 0, 0), bend=(16, 0, 0), head=(-22, 0, 0), foot0=(-.24, .02, .092), foot1=(.24, .02, .092),
              toe0=(0, 14), toe1=(0, -14), knee0=(-.25, 1, 0), knee1=(.25, 1, 0),
              hand0=(-.24, .30, -.26), hand1=(.24, .30, -.26), elbow0=(-1, -.5, -.3), elbow1=(1, -.5, -.3), wrist0=(25, 0, 0), wrist1=(25, 0, 0))
# On his toes and ready to go either way, without squatting.
READY = {**CROUCH, **dict(hips=(0, -.05, .900), body=(9, 0, 0), bend=(9, 0, 0), head=(-13, 0, 0), foot0=(-.20, .02, .092), foot1=(.20, .02, .092),
                          hand0=(-.19, .24, -.34), hand1=(.19, .24, -.34))}
LYING = dict(flat0=(0,), flat1=(0,), toe0=(25, 0), toe1=(25, 0))
RUN = dict(hips=(0, 0, .93), body=(8, 0, 0), bend=(8, 0, 0), head=(-10, 0, 0), foot0=(-.10, .30, .14), foot1=(.10, -.42, .30), toe1=(45, 0),
           hand0=(-.10, -.18, -.38), hand1=(.06, .34, -.18), elbow0=(-.4, -1, .1), elbow1=(.5, -1, -.4))


def dive(name, ref, hips, roll):
    """A save to the keeper's right. Time 0 is full stretch, and from there he falls freely."""
    x, z = hips
    low = z < .5
    land = (-.8 + (.64 + 2 * 9.81 * (z - .2)) ** .5) / 9.81
    fall = lambda t: z - .8 * t - 4.905 * t * t
    down = min(land + .2, .52)
    return keyed(name, ref, [
        (-.42, CROUCH),
        (-.26, dict(hips=(.16, .02, .70 if not low else .62), body=(16, 22, 0), bend=(12, 6, 0), head=(-18, -8, -16), foot1=(.42, .06, .092), foot0=(-.26, 0, .11), toe0=(20, 10),
                    hand0=(-.02, .34, -.10), hand1=(.24, .34, -.12), wrist0=(10, 0, 0), wrist1=(10, 0, 0))),
        (-.12, dict(hips=(x * .55, .04, z * .8 + .12), body=(8, roll * .62, 0), bend=(2, 10, 0), head=(-8, -14, -20), foot1=(.40, .02, .12), toe1=(38, -10),
                    foot0=(-.18, .16, .34), knee0=(.1, 1, .5), flat0=(.3,), hand0=(.10, .34, .26), hand1=(.12, .24, .36), elbow0=(-1, .4, 0), elbow1=(1, .1, -.4))),
        (0, dict(hips=(x, .04, z), body=(4, roll, 0), bend=(-6, 8, 0), head=(0, -14, -14), foot1=(x - .74, -.12, max(.12, z - .34)), foot0=(x - .52, .20, z + .06),
                 knee0=(.6, 1, .2), knee1=(.2, 1, 0), hand0=(.20, .18, .58), hand1=(.04, .10, .60), **LYING)),
        (land * .6, dict(hips=(x + .13, .03, fall(land * .6)), body=(3, roll * .4 + 53, 0), bend=(-2, 0, 0), foot1=(x - .62, -.11, max(.12, fall(land * .6) - .22)),
                         foot0=(x - .45, .18, fall(land * .6) + .12), hand1=(-.04, .14, .53))),
        # Hip, side and shoulder take the ground one after the other, with the lower arm in front of him on the grass.
        (land, dict(hips=(x + .20, .02, .20), body=(2, 86, 0), bend=(0, -8, 0), head=(0, -22, -10), foot1=(x - .58, -.10, .12), foot0=(x - .44, .14, .40),
                    hand0=(.08, .22, .46), hand1=(-.16, .26, .42))),
        (down, dict(hips=(x + .26, 0, .18), body=(-2, 90, 0), bend=(8, -10, 0), head=(-4, -18, 0), foot1=(x - .46, .10, .11), foot0=(x - .34, .30, .27),
                    hand0=(.10, .32, .18), hand1=(-.18, .32, .16))),
        (.72, dict(hips=(x + .16, -.02, .33), body=(24, 52, 0), bend=(16, -14, 0), head=(-10, -12, 0), foot1=(x - .20, -.24, .12), foot0=(x - .10, .28, .10), flat0=(1,), toe0=(0, 10),
                   knee0=(-.2, 1, .4), knee1=(.8, .6, .2), hand1=(.10, .28, -.38), hand0=(-.18, .30, -.24), elbow0=(-1, -.6, 0), elbow1=(.8, -.4, .4))),
        (.92, dict(hips=(x * .6, -.04, .60), body=(30, 16, 0), bend=(20, -4, 0), head=(-26, 0, 0), foot0=(-.16, .20, .092), foot1=(.20, -.34, .16), toe1=(48, 0), flat1=(1,), knee1=(.3, 1, 0),
                   hand1=(.16, .26, -.36), hand0=(-.18, .28, -.28))),
        (1.14, CROUCH),
        (1.36, STAND)], start={**STAND, **CROUCH})


def slide(ref):
    """Slide tackle with the right leg leading. Time 0 is the moment the hip drops."""
    return keyed("Slide", ref, [
        (-.06, RUN),
        (.07, dict(hips=(0, -.04, .60), body=(-16, 6, 0), bend=(14, 0, 0), head=(6, 0, 0), foot1=(.10, .62, .20), foot0=(-.10, -.16, .14), knee0=(-.5, 1, 0),
                   hand0=(-.30, -.16, -.30), hand1=(.34, .22, -.10), toe1=(10, 0), flat1=(.4,), flat0=(.3,), toe0=(30, 0))),
        (.20, dict(hips=(-.02, -.10, .19), body=(-44, -14, 0), bend=(24, 4, 0), head=(14, 0, 0), foot1=(.10, .80, .12), foot0=(-.04, .18, .11), knee0=(-1, .3, .05), knee1=(.1, .3, 1),
                   hand0=(-.26, -.24, -.38), elbow0=(-.6, -.6, .4), hand1=(.40, .20, .06), flat1=(0,), toe1=(-4, 0), flat0=(0,), toe0=(40, 0))),
        (.46, dict(hips=(-.02, -.12, .17), body=(-48, -16, 0), bend=(28, 4, 0), foot1=(.10, .76, .12), hand1=(.36, .26, .02))),
        (.62, dict(hips=(-.02, -.04, .26), body=(-20, -10, 0), bend=(26, 2, 0), head=(4, 0, 0), foot1=(.12, .50, .10), foot0=(-.06, -.04, .11), hand0=(-.22, -.06, -.46), hand1=(.24, .34, -.12))),
        (.78, dict(hips=(0, .06, .52), body=(16, -4, 0), bend=(22, 0, 0), head=(-14, 0, 0), foot1=(.13, .34, .092), flat1=(1,), toe1=(0, -4), knee1=(.2, 1, 0),
                   foot0=(-.12, -.28, .20), knee0=(-.15, 1, -.2), toe0=(70, 0), hand0=(-.18, .16, -.42), hand1=(.18, .30, -.30))),
        (.95, dict(hips=(0, .02, .83), body=(14, 0, 0), bend=(10, 0, 0), foot1=(.13, .10, .092), foot0=(-.12, -.22, .14), flat0=(1,), toe0=(24, 4), hand0=(-.16, .10, -.42), hand1=(.16, .18, -.38))),
        (1.12, STAND)])


def hook(ref):
    """Slide tackle on the left hip and hand: the right leg sweeps across in front."""
    return keyed("Hook", ref, [
        (-.06, RUN),
        (.07, dict(hips=(-.04, -.02, .62), body=(-8, -16, 0), bend=(16, -6, 0), head=(4, 6, 0), foot1=(.30, .52, .16), foot0=(-.08, -.20, .14), knee0=(-.6, 1, 0),
                   hand0=(-.40, -.04, -.34), hand1=(.40, .26, -.06), toe1=(10, -10), flat1=(.4,), flat0=(.3,), toe0=(30, 0))),
        (.20, dict(hips=(-.10, -.10, .19), body=(-30, -46, 0), bend=(26, 14, 0), head=(12, 16, 0), foot1=(.30, .74, .13), foot0=(-.02, .06, .11), knee0=(-1, .2, .05), knee1=(.4, .3, 1),
                   hand0=(-.42, -.08, -.24), elbow0=(-.8, -.5, .4), hand1=(.42, .26, .14), flat1=(0,), toe1=(-4, -20), flat0=(0,), toe0=(40, 0), wrist0=(40, 0, 0))),
        (.40, dict(foot1=(-.12, .80, .13), hips=(-.10, -.12, .18), body=(-32, -48, 0), hand1=(.30, .40, .10))),
        (.58, dict(hips=(-.08, -.08, .24), body=(-14, -34, 0), bend=(28, 8, 0), head=(4, 8, 0), foot1=(-.02, .56, .10), foot0=(-.10, -.10, .11), hand1=(.24, .36, -.12))),
        (.78, dict(hips=(-.02, .04, .50), body=(20, -12, 0), bend=(24, 0, 0), head=(-16, 0, 0), foot1=(.12, .34, .092), flat1=(1,), toe1=(0, -4), knee1=(.2, 1, 0),
                   foot0=(-.12, -.30, .20), knee0=(-.15, 1, -.2), toe0=(70, 0), hand0=(-.22, .20, -.44), hand1=(.18, .30, -.30), wrist0=(0, 0, 0))),
        (.95, dict(hips=(0, .02, .83), body=(14, 0, 0), bend=(10, 0, 0), foot1=(.13, .10, .092), foot0=(-.12, -.22, .14), flat0=(1,), toe0=(24, 4), hand0=(-.16, .10, -.42), hand1=(.16, .18, -.38))),
        (1.12, STAND)])


def spine_way(clip, ref, f):
    """Where somebody who lies points with his head, as a turn from straight ahead."""
    q = clip.joints(ref)[f]
    d = q[INDEX["Neck"]] - q[0]
    return np.arctan2(-d[0], d[1])


def rest_on_grass(clip, ref, loose=.0):
    """Lift or lower every frame until the lowest part of the body touches the grass. loose: seconds at the start in which he may fly."""
    thick = dict(Hips=.12, Spine=.11, Ribs=.11, Chest=.12, Neck=.07, Head=.10, Clav=.06, Arm=.06, Fore=.05, Hand=.035, Thigh=.10, Leg=.065, Foot=ref["ankle"], Toe=.03)
    q = clip.joints(ref)
    need = np.max([thick[b.rstrip("01")] - q[:, i, 2] for i, b in enumerate(MBONES)], 0)
    fly = np.arange(len(clip)) < loose * clip.rate
    need[fly] = np.maximum(need[fly], 0)
    k = max(1, int(.06 * clip.rate))
    window = np.hanning(2 * k + 3)[1:-1]
    clip.hips[:, 2] += np.convolve(np.pad(need, k, "edge"), window / window.sum(), "valid")
    return clip


def up_again(down, up, ref, overlap):
    """Somebody who went down in one clip gets up in another. Both lie on the same side, so he keeps the way his head points. While he gets
    up he turns to face ahead, and he ends where he fell from."""
    turn = spine_way(down, ref, len(down) - overlap) - spine_way(up, ref, 0)
    up = up.turned(turn, up.hips[0])
    up.hips[:, :2] += down.hips[-overlap, :2] - up.hips[0, :2]
    t = np.linspace(0, 1, overlap + 2)[1:-1]
    middle = mix(down.cut(len(down) - overlap, len(down)), up.cut(0, overlap), t * t * (3 - 2 * t))
    r = np.concatenate((down.rotation[:-overlap], middle.rotation, up.rotation[overlap:]))
    h = np.concatenate((down.hips[:-overlap], middle.hips, up.hips[overlap:]))
    out = Clip(down.name, r, h, down.rate, **down.info)
    n, a = len(out), len(down) - overlap
    w = np.clip((np.arange(n) - a) / (n - a - 1), 0, 1)
    w = w * w * (3 - 2 * w)
    last = np.angle(np.exp(1j * out.heading()[-1]))
    out = out.turned(-last * w, np.concatenate((out.hips[:, :2], np.zeros((n, 1))), 1))
    out.hips[:, :2] -= w[:, None] * out.hips[-1, :2]
    return out


def paced(clip, *marks):
    """The clip at 60 poses a second, with each (seconds, frame) reached on time."""
    times, frames = np.array(marks, float).T
    t = times[0] + np.arange(int(round((times[-1] - times[0]) * 60)) + 1) / 60
    out = clip.sample(pchip(times, frames[:, None], t)[:, 0])
    out.rate, out.info = 60, dict(start=times[0])
    return out


def stay(clip, frames=1):
    """The clip where it began: only its first frame's place is taken out, for a man whom the simulation has stopped."""
    out = clip.copy()
    out.hips[:, :2] -= out.hips[:frames, :2].mean(0)
    return out


def fall(ref):
    """Brought down while running: a trip and hands out, flat on the chest, and up again over hands and knees."""
    a = keyed("Fall", ref, [
        (-.04, RUN),
        (.10, dict(hips=(0, .08, .82), body=(30, 4, 0), bend=(14, 0, 0), head=(-20, 0, 0), foot0=(-.10, -.34, .34), foot1=(.10, -.30, .20), toe0=(50, 0), toe1=(40, 0),
                   hand0=(-.20, .38, -.12), hand1=(.20, .40, -.10), wrist0=(35, 0, 0), wrist1=(35, 0, 0), elbow0=(-1, -.3, -.3), elbow1=(1, -.3, -.3))),
        (.26, dict(hips=(.02, .16, .46), body=(62, 8, 0), bend=(-8, 0, 0), head=(-34, 0, 0), foot0=(-.10, -.46, .30), foot1=(.12, -.52, .22), knee0=(-.2, .6, -1), knee1=(.2, .6, -1), **{**LYING, "toe0": (35, 0), "toe1": (35, 0)},
                   hand0=(-.24, .40, -.02), hand1=(.24, .38, .06))),
        (.42, dict(hips=(.04, .22, .17), body=(84, 6, 0), bend=(-14, 0, 0), head=(-30, 0, 0), foot0=(-.08, -.58, .34), foot1=(.14, -.64, .22), hand0=(-.26, .20, .16), hand1=(.24, .18, .20), wrist0=(70, 0, 0), wrist1=(70, 0, 0))),
        (.62, dict(hips=(.04, .26, .14), body=(88, 0, 0), bend=(-6, 0, 0), head=(-16, 0, 0), foot0=(-.10, -.62, .12), foot1=(.12, -.64, .10)))], rate=60)
    b = paced(recording("139_16", ref, 2), (0, 100), (.35, 134), (.75, 172), (1.02, 198), (1.38, 226))
    return rest_on_grass(up_again(a, b, ref, 12), ref, .3)


def tumble(ref):
    """Tripped at a run: over one shoulder, and out of the roll onto the feet."""
    c = alongside(facing(recording("127_23", ref, 2), range(8, 20)), .5)
    return rest_on_grass(paced(c, (-.04, 20), (.55, 57), (1.0, 92), (1.45, 122), (1.92, 150)), ref, .5)


def topple(ref):
    """Knocked over backwards: the feet go, he lands on his seat and rolls up again over one hand."""
    a = facing(recording("90_18", ref, 2), range(20, 36))
    b = recording("140_09", ref, 2)
    a, b = paced(stay(a), (-.04, 40), (.42, 66), (.72, 80)), paced(b, (0, 128), (.35, 178), (.85, 238), (1.3, 292))
    return rest_on_grass(up_again(a, b, ref, 14), ref, .3)


def trip(ref):
    """Caught on the ankle: he pitches over it onto his hands and one knee, stays there for a moment and pushes himself up. Nothing of him but these touches the grass."""
    down = dict(hand0=(-.08, .46, -.16), hand1=(.08, .48, -.14), wrist0=(70, 0, 0), wrist1=(70, 0, 0), elbow0=(-1, -.6, 0), elbow1=(1, -.6, 0))
    return rest_on_grass(keyed("Trip", ref, [
        (-.04, RUN),
        (.10, dict(hips=(0, .10, .86), body=(34, 4, 0), bend=(16, 2, 0), head=(-24, 0, 0), foot0=(-.10, -.40, .30), foot1=(.12, .10, .14), toe0=(56, 0), hand0=(-.24, .40, -.10), hand1=(.24, .40, -.12), elbow0=(-1, -.3, -.3), elbow1=(1, -.3, -.3))),
        (.26, dict(hips=(.01, .12, .60), body=(58, 6, 0), bend=(10, 0, 0), head=(-34, 0, 0), foot0=(-.12, -.56, .16), foot1=(.12, -.22, .12), flat0=(0,), flat1=(.4,), toe0=(50, 0), toe1=(40, 0), knee0=(-.2, .7, -.8), knee1=(.2, 1, -.4), **down)),
        (.40, dict(hips=(.02, .06, .47), body=(72, 4, 0), bend=(8, 0, 0), head=(-30, 0, 0), foot0=(-.13, -.50, .10), foot1=(.13, -.44, .11), flat1=(0,), hand0=(-.08, .50, -.08), hand1=(.10, .51, -.04))),
        (.80, dict(hips=(.02, .02, .45), body=(66, -2, 0), bend=(12, 0, 0), head=(-14, 0, 0), hand0=(-.08, .50, -.12), hand1=(.10, .50, -.10))),
        (1.15, dict(hips=(0, 0, .50), body=(46, -4, 0), bend=(22, 0, 0), head=(-22, 0, 0), foot1=(.13, .16, .092), flat1=(1,), toe1=(0, -6), knee1=(.2, 1, .2), hand0=(-.10, .42, -.26), hand1=(.06, .34, -.30), wrist1=(20, 0, 0))),
        (1.45, dict(hips=(0, .04, .72), body=(26, -2, 0), bend=(20, 0, 0), head=(-20, 0, 0), foot0=(-.12, -.26, .16), toe0=(56, 0), knee0=(-.1, 1, -.2), hand0=(-.16, .18, -.42), hand1=(.14, .24, -.38), wrist0=(10, 0, 0), wrist1=(10, 0, 0))),
        (1.90, STAND)], rate=60), ref, .3)


def swept(ref):
    """The legs are taken from under him to the left: he drops on his right hip and forearm, sits up over them and comes to his feet."""
    return rest_on_grass(keyed("Swept", ref, [
        (-.04, RUN),
        (.10, dict(hips=(.10, .04, .80), body=(10, 26, 0), bend=(10, -8, 0), head=(-6, -10, 0), foot0=(-.30, .10, .30), foot1=(-.12, .22, .22), flat0=(.3,), flat1=(.3,), toe0=(20, 0), toe1=(20, 0),
                   hand0=(-.44, .16, .10), hand1=(.42, .20, -.10), elbow0=(-1, -.2, .1), elbow1=(1, -.3, -.2))),
        (.26, dict(hips=(.26, .02, .38), body=(6, 58, 0), bend=(12, -14, 0), head=(-4, -22, 0), foot0=(-.40, .32, .34), foot1=(-.34, .40, .18), flat0=(0,), flat1=(0,), hand0=(-.36, .26, .16), hand1=(.24, .36, -.22), wrist1=(50, 0, 0))),
        (.38, dict(hips=(.32, 0, .17), body=(0, 68, 0), bend=(16, -20, 0), head=(-6, -24, 0), foot0=(-.36, .44, .24), foot1=(-.32, .46, .12), hand1=(.12, .42, -.16), elbow1=(1, .2, -.6))),
        (.62, dict(hips=(.32, -.02, .15), body=(-6, 62, 0), foot0=(-.26, .42, .13), foot1=(-.24, .30, .11), knee0=(-.2, .5, 1), knee1=(.4, .8, .6), hand0=(-.10, .32, -.30))),
        (1.0, dict(hips=(.26, -.04, .22), body=(4, 40, 0), bend=(22, -12, 0), head=(-10, -10, 0), foot0=(-.08, .36, .10), flat0=(1,), toe0=(0, 6), knee0=(-.2, 1, .5), foot1=(.02, .06, .11), hand0=(-.12, .26, -.34), hand1=(.26, .10, -.36))),
        (1.35, dict(hips=(.10, .06, .52), body=(28, 10, 0), bend=(24, -4, 0), head=(-20, 0, 0), foot0=(-.13, .24, .092), foot1=(.14, -.24, .15), toe1=(56, 0), knee0=(-.1, 1, 0), knee1=(.2, 1, -.2), hand1=(.18, .22, -.40), wrist1=(20, 0, 0), hand0=(-.16, .26, -.32), elbow1=(1, -.6, 0))),
        (1.90, STAND)], rate=60), ref, .3)


def library(ref):
    out = []

    def put(name, clip, **info):
        clip.name = name
        clip.info.update(info)
        out.append(clip)
        return clip

    # Gaits. Sample 0 is the landing of the left foot.
    gait = lambda name, clip: put(name, armed(clip, ref, name))
    walk, jog = cycle(recording("82_12", ref), ref), cycle(recording("02_03", ref), ref)
    easy, fast = cycle(recording("104_37", ref), ref), cycle(recording("78_12", ref), ref)
    gait("WalkBack", upright(level(backwards(walk, "")), ref, 1, 13)), gait("JogBack", upright(level(backwards(jog, "")), ref, 5, 17))
    gait("Sprint", upright(level(sprint(easy, fast)), ref, 11, 0, 19))
    gait("Walk", upright(level(walk), ref, 3, 9)), gait("Jog", upright(level(jog), ref, 6, 17))
    gait("Run", upright(level(easy), ref, 8, 6)), gait("Fast", upright(level(fast), ref, 9, 4, 18))
    # Four other runners: one upright with his arms close, one low and driving, one who throws his arms and shoulders about and one who takes it easy.
    # Every footballer runs a little like one of them. And a walk of somebody who has all the time in the world.
    gait("Upright", upright(level(cycle(recording("35_22", ref), ref)), ref, 5, 8)), gait("Driving", upright(level(cycle(recording("127_07", ref), ref)), ref, 10, 25))
    gait("Loose", upright(level(cycle(recording("104_48", ref), ref)), ref, 8, 7)), gait("Easy", upright(level(cycle(recording("09_01", ref), ref)), ref, 7, 8))
    gait("Stroll", upright(level(cycle(recording("35_01", ref), ref)), ref, 2, 14))
    # Sideways steps to the right.
    c = recording("141_33", ref)
    put("StepRight", upright(level(closed(facing(c, range(57, 95)), 57, 94, "", 1.35)), ref, 3, 5))
    c = recording("78_29", ref)
    put("Shuffle", upright(level(closed(facing(c, range(19, 34)), 19, 34, "", 3.0)), ref, 12, 36))
    # Changes of pace. The time of a start is the stride phase: the right foot lands at .5 and the left one at 1. The time of a stop is what is
    # left of the way to a standstill, when the studs brake at 9 m/s2: the recorded speed at t is -9 t.
    # These men, too, went about it on bent legs in a small room. A footballer brakes and sets off on longer ones, or he looks as if he were about to sit down.
    taller = lambda clip, less: unbent(clip, ref, (less, less))
    put("Start", taller(timed(recording("127_17", ref, 2), [(0, 138), (.5, 161), (1, 185), (1.125, 190)], SAMPLES), 10))
    put("Stop", taller(timed(recording("143_02", ref, 2), [(-.56, 26), (-.40, 37), (-.17, 48), (-.03, 62), (.35, 88)], 60), 14))
    put("Skid", taller(compact(timed(recording("127_05", ref, 2), [(-.42, 32), (-.27, 47), (-.17, 60), (-.05, 73), (.12, 88), (.62, 122)], 60), ("Arm1", "Fore1"), .55), 26))
    # Through a bend to the left. The right foot, on the outside, lands wide.
    c = alongside(recording("127_15", ref, 2), .12)
    c = c.sample(pchip([0, .5, 1], np.array([[20.], [41.], [58.]]), np.arange(SAMPLES + 1) / SAMPLES)[:, 0])
    bend = closed(c, 0, SAMPLES, "", 3.4)
    bend.rotation, bend.hips = np.roll(bend.rotation, SAMPLES // 2, 0), np.roll(bend.hips, SAMPLES // 2, 0)
    put("Bend", taller(level(rounded(bend)), 8))
    # Standing.
    put("Stand", standing("137_28", ref, 26.3, 30.9)), put("Stand2", standing("40_12", ref, 27.1, 30.7)), put("Stand3", standing("41_11", ref, 15.8, 19.0))
    # A footballer who waits for the ball to be put down. Ready is a goalkeeper on his line.
    put("Alert", standing("10_01", ref, 0, 3.4))
    put("Ready", keyed("", ref, [(0, READY), (.55, dict(hips=(.02, -.045, .910), hand0=(-.19, .25, -.33))), (1.1, dict(hips=(-.02, -.05, .898), hand1=(.19, .25, -.33))), (1.6, READY)], start={**STAND, **READY}), loop=True)

    # Kicks with the right foot, time 0 at contact.
    strike = lambda source, before, after, power=1.: struck(kick("", source, ref, before, after), ref, power)
    put("Shot", strike("11_01", .45, .60)), put("Shot2", strike("10_01", .45, .60)), put("Shot3", strike("10_05", .45, .55))
    put("Snap", strike("74_04", .36, .50)), put("Drive", strike("10_02", .45, .55))
    # With everything he has: the leg drawn far back and the arms flung out, then high through the ball.
    wide = ("Thigh1", "Leg1", "Arm0", "Arm1", "Spine", "Ribs")
    back, through = compact(kick("", "10_03", ref, .60, .60), wide, 1.15), compact(kick("", "11_01", ref, .60, .60), wide, 1.2)
    put("Blast", struck(mix(back, through, envelope(back, (-.60, 0), (-.13, 0), (.02, 1), (.60, 1))), ref, 1.2))
    put("Lob", strike("10_06", .45, .55, .6)), put("Pass", struck(compact(kick("", "74_05", ref, .36, .45), ("Thigh1", "Leg1", "Foot1", "Toe1"), .6), ref, .3))
    # Volley: the shot, hit waist high with the trunk falling away.
    v = strike("11_01", .45, .60)
    lift = envelope(v, (-.45, 0), (-.16, 6), (0, 26), (.2, 18), (.6, 0))
    r = local(v.rotation)
    for f in range(len(v)):
        r[f, INDEX["Thigh1"]] = euler(lift[f] * 1.3, 0, 0) @ r[f, INDEX["Thigh1"]]
        r[f, INDEX["Spine"]] = r[f, INDEX["Spine"]] @ euler(lift[f] * .7, -lift[f] * .5, 0)
    v.rotation = world(r)
    put("Volley", v)
    # Headers: a recorded standing jump. The elbows go up and ahead for the lift, the back arches and one knee comes up; then he pulls his arms back and
    # throws forehead and chest through the ball. The recorded man folds in half after it, which is taken out.
    c = facing(recording("118_20", ref), range(20))
    k = int(c.hips[:, 2].argmax())
    head = one_off(c, ref, k, .55, .62, rate=60)
    arch = envelope(head, (-.55, 0), (-.30, 6), (-.11, -26), (-.05, -20), (.04, -4), (.10, -16), (.18, -28), (.30, -14), (.50, 0))
    add(head, ("Spine", "Ribs", "Chest"), arch), add(head, ("Neck", "Head"), envelope(head, (-.30, 0), (-.11, -12), (-.04, -8), (.04, 12), (.14, 0), (.35, 0)))
    r, knee = local(head.rotation), envelope(head, (-.36, 0), (-.16, 34), (-.04, 24), (.06, 0), (.16, -14), (.30, 0))
    for f in range(len(head)):
        r[f, INDEX["Thigh1"]] = euler(knee[f]) @ r[f, INDEX["Thigh1"]]
        r[f, INDEX["Leg1"]] = r[f, INDEX["Leg1"]] @ euler(-max(knee[f], 0) * .7)
    head.rotation = world(r)
    arms = keyed("", ref, [
        (-.55, dict(hand0=(-.16, -.22, -.38), hand1=(.16, -.26, -.36))), (-.34, dict(hand0=(-.18, -.10, -.40), hand1=(.18, -.14, -.38))),
        (-.15, dict(hand0=(-.24, .36, .02), hand1=(.28, .30, -.06), elbow0=(-1, .1, -.1), elbow1=(1, .1, -.1))),
        (-.05, dict(hand0=(-.30, .30, -.04), hand1=(.34, .20, -.12))), (.06, dict(hand0=(-.34, -.02, -.26), hand1=(.32, -.10, -.28), elbow0=(-.8, -.8, .2), elbow1=(.8, -.8, .2))),
        (.20, dict(hand0=(-.29, .12, -.27), hand1=(.31, .06, -.26))), (.38, dict(hand0=(-.26, .20, -.30), hand1=(.28, .16, -.30))), (.62, STAND)], rate=60)
    put("Header", mix(head, arms.sample(np.linspace(0, len(arms) - 1, len(head))), np.array([[float(b[:-1] in ("Clav", "Arm", "Fore", "Hand"))] for b in MBONES]).T.repeat(len(head), 0)))
    put("Nod", keyed("", ref, [
        (-.34, {}), (-.12, dict(hips=(0, -.06, .93), body=(-4, 0, 0), bend=(-20, 0, 0), head=(-14, 0, 0), foot1=(.12, .20, .092), foot0=(-.13, -.16, .11), toe0=(18, 6),
                                hand0=(-.26, .30, -.18), hand1=(.28, .20, -.24), elbow0=(-1, -.3, -.2), elbow1=(1, -.3, -.2))),
        (0, dict(hips=(0, .06, .95), body=(6, 0, 0), bend=(10, 0, 0), head=(12, 0, 0), hand0=(-.24, .0, -.36), hand1=(.26, -.12, -.34), elbow0=(-.7, -1, 0), elbow1=(.7, -1, 0))),
        (.12, dict(bend=(18, 0, 0), body=(8, 0, 0), head=(6, 0, 0), hand0=(-.24, -.10, -.36), hand1=(.24, -.18, -.34))), (.45, STAND)], rate=60))
    # Receiving. The elbows hang bent beside him, one arm a little higher than the other.
    put("Chest", keyed("", ref, [
        (-.32, {}), (-.10, dict(hips=(0, .02, .92), body=(-6, 0, 0), bend=(-22, 0, 0), head=(26, 0, 0), foot1=(.13, .18, .092), foot0=(-.14, -.18, .11), toe0=(16, 8),
                                hand0=(-.30, .20, -.24), hand1=(.27, .10, -.30), elbow0=(-1, -.6, -.1), elbow1=(.9, -.9, 0))),
        (.03, dict(hips=(0, -.03, .89), bend=(-16, 0, 0), hand0=(-.33, .16, -.22))),
        (.22, dict(bend=(12, 0, 0), body=(4, 0, 0), hips=(0, 0, .92), head=(16, 0, 0), hand0=(-.24, .16, -.34), hand1=(.22, .02, -.40))), (.5, STAND)], rate=60))
    put("Trap", keyed("", ref, [
        (-.26, {}), (-.06, dict(hips=(-.07, 0, .935), body=(4, -4, 0), bend=(8, 0, 0), head=(16, 0, 0), foot1=(.12, .38, .16), toe1=(-14, -38), knee1=(.7, 1, 0),
                                hand0=(-.27, .18, -.30), hand1=(.21, -.10, -.40), elbow0=(-.9, -.8, 0))),
        (.05, dict(foot1=(.12, .26, .13), hips=(-.06, -.02, .925))), (.22, dict(foot1=(.13, .06, .12), hips=(-.02, 0, .95), hand0=(-.20, .16, -.38), hand1=(.18, .04, -.43))), (.4, STAND)], rate=60))
    # Defending.
    put("Stab", keyed("", ref, [
        (-.16, dict(hips=(0, 0, .88), body=(10, 0, 0), bend=(10, 0, 0), head=(-6, 0, 0), foot0=(-.16, .02, .092), foot1=(.16, -.14, .12), toe1=(20, 0), hand0=(-.30, .20, -.24), hand1=(.30, .10, -.28))),
        (-.02, dict(hips=(.02, .16, .76), body=(4, -4, 0), bend=(20, 0, 0), foot0=(-.14, -.10, .11), toe0=(18, 0), foot1=(.14, .74, .13), toe1=(-8, -30), knee1=(.3, 1, 0), hand0=(-.36, .26, -.16), hand1=(.36, -.10, -.24))),
        (.08, dict(hips=(.02, .20, .74), foot1=(.14, .78, .11))), (.24, dict(hips=(0, .06, .84), foot1=(.15, .32, .11), foot0=(-.14, -.16, .11), bend=(12, 0, 0))), (.44, STAND)], rate=60))
    # A long lunge with the back knee near the grass, and a square block with the inside of the foot.
    put("Lunge", keyed("", ref, [
        (-.16, dict(hips=(0, 0, .86), body=(12, 0, 0), bend=(12, 0, 0), head=(-8, 0, 0), foot0=(-.14, .04, .092), foot1=(.14, -.20, .14), toe1=(28, 0), hand0=(-.30, .24, -.22), hand1=(.30, -.02, -.30))),
        (-.02, dict(hips=(0, .24, .68), body=(12, -8, 0), bend=(24, -4, 0), head=(-14, 4, 0), foot0=(-.13, -.30, .15), toe0=(52, 0), knee0=(-.1, 1, -.5), foot1=(.10, .88, .12), toe1=(-6, -16), knee1=(.2, 1, 0), hand0=(-.34, .34, -.10), hand1=(.40, -.20, -.18))),
        (.08, dict(hips=(0, .28, .66), foot1=(.10, .92, .11))), (.26, dict(hips=(0, .14, .74), body=(16, -2, 0), foot1=(.13, .50, .092), toe1=(0, -4), foot0=(-.13, -.26, .15), hand1=(.34, .06, -.26))), (.48, STAND)], rate=60))
    put("Block", keyed("", ref, [
        (-.16, dict(hips=(-.02, 0, .84), body=(12, 0, 0), bend=(14, 0, 0), head=(-8, 0, 0), foot0=(-.20, .04, .092), toe0=(0, 14), foot1=(.18, -.10, .12), toe1=(16, -20), hand0=(-.40, .20, -.20), hand1=(.40, .16, -.22))),
        (-.02, dict(hips=(-.08, .08, .76), body=(8, -8, 0), bend=(20, -4, 0), head=(-6, 4, 0), foot0=(-.22, .0, .092), foot1=(.12, .52, .13), toe1=(-6, -66), knee1=(.9, .8, 0), hand0=(-.46, .20, -.08), hand1=(.46, .04, -.14))),
        (.08, dict(hips=(-.06, .10, .76), foot1=(.10, .56, .12))), (.24, dict(hips=(-.02, .04, .84), foot1=(.16, .24, .11), toe1=(0, -20), knee1=(.4, 1, 0), bend=(12, 0, 0))), (.44, STAND)], rate=60))
    put("Slide", slide(ref)), put("Hook", hook(ref)), put("Fall", fall(ref)), put("Tumble", tumble(ref)), put("Topple", topple(ref))
    put("Trip", trip(ref)), put("Swept", swept(ref))
    # The toe stretched out at a ball that is almost gone, and the block tackle: the side of the foot square behind the ball, the knee and the weight over it.
    put("Poke", keyed("", ref, [
        (-.16, dict(hips=(0, 0, .87), body=(10, 0, 0), bend=(10, 0, 0), head=(-8, 0, 0), foot0=(-.14, .06, .092), foot1=(.12, -.16, .14), toe1=(24, 0), hand0=(-.24, .24, -.28), hand1=(.28, .0, -.32))),
        (-.02, dict(hips=(-.02, .22, .72), body=(-6, 8, 0), bend=(20, 4, 0), head=(4, -6, 0), foot0=(-.15, -.20, .12), toe0=(36, 6), knee0=(-.3, 1, -.2), foot1=(.12, .94, .12), toe1=(18, 0), flat1=(.6,), knee1=(.1, 1, .2), hand0=(-.44, .10, -.06), hand1=(.40, .12, -.16))),
        (.07, dict(hips=(-.02, .26, .71), foot1=(.13, .97, .12))), (.24, dict(hips=(0, .12, .80), body=(10, 2, 0), bend=(14, 0, 0), foot1=(.14, .46, .10), flat1=(1,), toe1=(0, -4), foot0=(-.13, -.24, .13), hand0=(-.30, .16, -.24), hand1=(.30, .10, -.28))), (.46, STAND)], rate=60))
    put("Front", keyed("", ref, [
        (-.16, dict(hips=(0, -.02, .87), body=(14, 0, 0), bend=(12, 0, 0), head=(-10, 0, 0), foot0=(-.15, .10, .092), toe0=(0, 16), foot1=(.15, -.24, .20), toe1=(24, -20), hand0=(-.34, .26, -.18), hand1=(.34, -.02, -.26))),
        (-.02, dict(hips=(-.02, .16, .78), body=(20, -6, 8), bend=(16, -2, 0), head=(-16, 2, 0), foot0=(-.16, .08, .092), foot1=(.06, .46, .12), toe1=(-4, -64), knee0=(-.3, 1, 0), knee1=(.8, .9, 0), hand0=(-.46, .14, -.10), hand1=(.40, .16, -.14))),
        (.08, dict(hips=(0, .22, .78), body=(22, -4, 4), foot1=(.06, .54, .12))), (.26, dict(hips=(0, .14, .85), body=(12, 0, 0), foot1=(.13, .32, .10), toe1=(0, -18), knee1=(.3, 1, 0), foot0=(-.13, -.18, .13), toe0=(24, 6), hand0=(-.26, .20, -.28), hand1=(.28, .08, -.30))), (.46, STAND)], rate=60))
    # Over somebody who slides in: off the right foot, both knees up, and down on the left.
    put("Hurdle", keyed("", ref, [
        (-.26, RUN), (-.14, dict(hips=(0, .02, .92), body=(6, 0, 0), bend=(6, 0, 0), foot1=(.11, -.26, .16), toe1=(60, 0), foot0=(-.12, .30, .46), flat0=(.3,), toe0=(10, 0), hand0=(-.24, .10, -.24), hand1=(.30, .36, -.06))),
        (0, dict(hips=(0, 0, 1.22), body=(16, 0, 0), bend=(18, 0, 0), head=(-10, 0, 0), foot0=(-.13, .44, .66), foot1=(.15, -.06, .62), knee1=(.4, 1, 0), flat1=(.2,), toe1=(40, 0), hand0=(-.42, .16, .02), hand1=(.40, .26, .04), elbow0=(-1, -.4, 0), elbow1=(1, -.4, 0))),
        (.16, dict(hips=(0, .02, .98), body=(12, 0, 0), foot0=(-.11, .26, .16), flat0=(1,), toe0=(-6, 0), foot1=(.13, .04, .46), hand0=(-.36, .06, -.14), hand1=(.34, .22, -.12))), (.36, RUN)], rate=60))
    # Side on to a man behind him: wide and low, the near arm out against his chest and the ball under the far foot's guard.
    put("Guard", keyed("", ref, [
        (0, dict(hips=(0, -.06, .84), body=(6, -10, 24), bend=(16, 4, 10), head=(-8, 0, -20), foot0=(-.26, -.12, .092), toe0=(0, 24), foot1=(.22, .20, .092), toe1=(0, -10), knee0=(-.5, 1, 0), knee1=(.3, 1, 0), hand0=(-.44, -.06, -.12), elbow0=(-1, -.3, .3), hand1=(.24, .22, -.28), elbow1=(1, -.5, 0))),
        (.6, dict(hips=(.02, -.08, .83), hand0=(-.45, -.09, -.10))), (1.2, dict(hips=(0, -.06, .84), hand0=(-.44, -.06, -.12)))], start={**STAND}), loop=True)
    put("Stumble", keyed("", ref, [
        (0, RUN), (.10, dict(hips=(.04, .06, .86), body=(20, 12, 0), bend=(16, 6, 0), head=(-16, 0, 0), foot1=(.18, .30, .13), foot0=(-.10, -.30, .22), toe0=(40, 0), hand0=(-.46, .16, -.04), hand1=(.40, .22, -.10))),
        (.26, dict(hips=(.02, .04, .88), body=(16, -4, 0), bend=(14, -4, 0), foot0=(-.16, .28, .12), toe0=(0, 0), foot1=(.14, -.26, .18), toe1=(36, 0), hand0=(-.36, .20, -.20), hand1=(.40, .06, -.16))), (.5, RUN)], rate=60))
    # Goalkeeping. Dives go to the right.
    put("DiveLow", dive("", ref, (.52, .34), 80)), put("DiveMid", dive("", ref, (.56, .78), 72)), put("DiveHigh", dive("", ref, (.48, 1.12), 52))
    put("Catch", keyed("", ref, [
        (-.34, CROUCH), (-.08, dict(hips=(0, 0, .94), body=(2, 0, 0), bend=(-4, 0, 0), head=(-8, 0, 0), hand0=(-.02, .36, .20), hand1=(.02, .36, .20), wrist0=(30, 0, 0), wrist1=(30, 0, 0))),
        (0, dict(hand0=(.02, .38, .16), hand1=(-.02, .38, .16))), (.18, dict(hips=(0, -.02, .90), bend=(14, 0, 0), hand0=(.08, .26, -.18), hand1=(-.08, .26, -.18), wrist0=(50, 0, 0), wrist1=(50, 0, 0))), (.6, dict(hips=(0, 0, .95), bend=(6, 0, 0), body=(0, 0, 0)))], start={**STAND, **CROUCH}, rate=60))
    put("Gather", keyed("", ref, [
        (-.30, CROUCH), (0, dict(hips=(0, -.10, .52), body=(34, 0, 0), bend=(40, 0, 0), head=(-20, 0, 0), foot0=(-.16, .10, .092), foot1=(.14, -.30, .16), toe1=(52, 0), knee1=(.3, 1, -.2), hand0=(.06, .22, -.44), hand1=(-.06, .22, -.44), wrist0=(-20, 0, 0), wrist1=(-20, 0, 0))),
        (.22, dict(hips=(0, -.06, .66), body=(20, 0, 0), bend=(34, 0, 0), hand0=(.08, .24, -.26), hand1=(-.08, .24, -.26), wrist0=(50, 0, 0), wrist1=(50, 0, 0))), (.62, {**STAND, **dict(hand0=(.08, .26, -.18), hand1=(-.08, .26, -.18), wrist0=(50, 0, 0), wrist1=(50, 0, 0), bend=(8, 0, 0))})], start={**STAND, **CROUCH}))
    put("Hold", keyed("", ref, [(0, dict(hand0=(.08, .26, -.18), hand1=(-.08, .26, -.18), wrist0=(50, 0, 0), wrist1=(50, 0, 0), bend=(8, 0, 0))), (.8, dict(bend=(6, 0, 1))), (1.6, dict(bend=(8, 0, 0)))]), loop=True)
    put("Punch", keyed("", ref, [
        (-.42, CROUCH), (-.20, dict(hips=(0, -.02, .78), bend=(18, 0, 0), hand0=(.02, .20, .02), hand1=(-.02, .20, .02))),
        (0, dict(hips=(0, .10, 1.24), body=(4, 0, 0), bend=(-6, 0, 0), foot0=(-.14, -.10, .40), foot1=(.14, .16, .56), toe0=(50, 0), toe1=(40, 0), hand0=(.10, .30, .46), hand1=(-.10, .30, .46))),
        (.26, dict(hips=(0, .10, .86), body=(10, 0, 0), bend=(12, 0, 0), foot0=(-.16, .02, .092), foot1=(.16, .12, .092), toe0=(0, 6), toe1=(0, -6), hand0=(-.26, .30, .0), hand1=(.26, .30, .0))), (.55, STAND)], start={**STAND, **CROUCH}, rate=60))
    put("Roll", keyed("", ref, [
        (-.50, dict(hand0=(-.1, .3, -.2), hand1=(.06, .3, -.3))), (-.22, dict(hips=(0, -.06, .84), body=(12, 0, -14), bend=(16, 0, -20), foot0=(-.13, .30, .092), foot1=(.13, -.36, .16), toe1=(44, 0), hand1=(.16, -.42, -.28), hand0=(-.24, .34, -.20))),
        (0, dict(hips=(0, .16, .70), body=(30, 0, 4), bend=(26, 0, 14), head=(-24, 0, 0), hand1=(.06, .28, -.46), hand0=(-.36, -.02, -.20))), (.18, dict(hand1=(.02, .50, -.04), hips=(0, .18, .74))), (.6, STAND)], rate=60))
    # The ball leaves from behind and over the head with both feet on the ground.
    put("Throw", keyed("", ref, [
        (-.62, {**UP, **dict(hand0=(.10, .24, .40), hand1=(-.10, .24, .40), foot1=(.12, .10, .092), foot0=(-.13, -.20, .11), toe0=(16, 0))}),
        (-.22, dict(hips=(0, .02, .90), body=(-8, 0, 0), bend=(-30, 0, 0), head=(10, 0, 0), hand0=(.12, -.22, .30), hand1=(-.12, -.22, .30), elbow0=(-.4, .6, 1), elbow1=(.4, .6, 1), foot0=(-.13, -.30, .15), toe0=(34, 0))),
        (0, dict(hips=(0, .12, .92), body=(10, 0, 0), bend=(12, 0, 0), head=(-4, 0, 0), hand0=(.10, .22, .48), hand1=(-.10, .22, .48))),
        (.16, dict(bend=(34, 0, 0), hand0=(.0, .52, .02), hand1=(.0, .52, .02), wrist0=(-30, 0, 0), wrist1=(-30, 0, 0))), (.6, STAND)], rate=60))
    # Skill moves with the right foot, time 0 in the middle of the move.
    put("Stepover", keyed("", ref, [
        (-.24, RUN), (-.08, dict(hips=(-.06, .02, .86), body=(8, -8, 0), bend=(12, -4, 0), foot0=(-.16, .02, .092), foot1=(-.04, .42, .22), toe1=(0, 0), hand0=(-.40, .16, -.18), hand1=(.40, .06, -.18))),
        (.04, dict(foot1=(.22, .52, .22), hips=(.02, .02, .84), body=(8, 6, 0))), (.16, dict(foot1=(.34, .18, .11), hips=(.10, .02, .82), body=(10, 14, 0), bend=(12, 6, 0))), (.34, dict(hips=(-.02, .02, .88), body=(12, -10, 0), foot0=(-.20, .32, .12), foot1=(.18, -.20, .14))), (.5, RUN)], rate=60))
    put("Feint", keyed("", ref, [
        (-.22, RUN), (0, dict(hips=(.16, .02, .80), body=(12, 20, 0), bend=(14, 8, -10), head=(-8, -10, -10), foot1=(.42, .14, .092), foot0=(-.12, -.10, .13), toe0=(24, 0), hand0=(-.42, .20, -.10), hand1=(.36, -.04, -.22))),
        (.20, dict(hips=(-.06, .04, .84), body=(12, -16, 0), bend=(12, -6, 8), head=(-8, 6, 6), foot0=(-.34, .24, .11), toe0=(0, 0), foot1=(.24, -.24, .16), toe1=(36, 0), hand0=(-.36, -.02, -.22), hand1=(.40, .20, -.14))), (.42, RUN)], rate=60))
    put("Drag", keyed("", ref, [
        (-.24, RUN), (-.04, dict(hips=(-.04, -.02, .88), body=(2, -4, 0), bend=(8, 0, 0), head=(14, 0, 0), foot0=(-.14, -.02, .092), foot1=(.10, .44, .27), toe1=(6, 0), hand0=(-.40, .12, -.20), hand1=(.34, .10, -.24))),
        (.14, dict(foot1=(.11, .06, .25), hips=(-.05, -.08, .87))), (.30, dict(foot1=(.13, -.24, .16), toe1=(24, 0))), (.46, STAND)], rate=60))
    put("Touch", keyed("", ref, [
        (-.16, {}), (0, dict(hips=(-.03, 0, .94), foot1=(.10, .34, .15), toe1=(24, 0), hand0=(-.22, .20, -.36), hand1=(.20, 0, -.42))), (.2, STAND)], rate=60))
    # A full turn over the ball, to the left, out of a recorded spin.
    c = recording("78_13", ref)
    h = c.heading()
    c = c.turned(-h[0], c.hips[0])
    spin = one_off(c, ref, 19, .60, .75, rate=60)
    put("Spin", spin)

    # Emotions. A back flip, a whirl round in the air, a leap for joy out of a deep crouch, and somebody who cannot believe his luck.
    put("Flip", one_off(facing(recording("87_03", ref, 2), range(40)), ref, 78, .56, .74))
    put("Whirl", one_off(facing(recording("75_09", ref, 2), range(60)), ref, 94, .50, .80))
    put("Leap", one_off(facing(recording("02_04", ref, 2), range(10)), ref, 68, .95, 1.05))
    c = recording("79_69", ref, 2)
    put("Happy", paced(stay(facing(c, range(40))), (0, 44), (4.6, 320)))
    fists = dict(hand0=(-.16, .30, .16), hand1=(.16, .30, .16), elbow0=(-1, .1, -.5), elbow1=(1, .1, -.5))
    put("Joy", keyed("", ref, [
        (0, dict(hips=(0, 0, .90), bend=(16, 0, 0), hand0=(-.18, .20, -.30), hand1=(.18, .20, -.30))),
        (.24, dict(hips=(0, 0, 1.16), bend=(-10, 0, 0), foot0=(-.14, -.12, .34), foot1=(.14, .02, .30), toe0=(45, 0), toe1=(45, 0), **UP)),
        (.48, dict(hips=(0, 0, .86), bend=(6, 0, 0), foot0=(-.18, .06, .092), foot1=(.18, -.04, .092), toe0=(0, 8), toe1=(0, -8), **fists)),
        (.74, dict(hips=(0, .02, .95), bend=(-12, 0, 0), head=(-14, 0, 0), hand0=(-.42, .10, .30), hand1=(.42, .10, .30))),
        (1.0, dict(hips=(0, 0, .88), bend=(10, 0, 0), head=(-6, 0, 0), **fists)), (1.3, dict(hips=(0, .02, .95), bend=(-12, 0, 0), hand0=(-.42, .10, .30), hand1=(.42, .10, .30))),
        (1.6, dict(hips=(0, 0, .90), bend=(16, 0, 0), hand0=(-.18, .20, -.30), hand1=(.18, .20, -.30), foot0=(-.13, 0, .092), foot1=(.13, 0, .092)))]), loop=True)
    put("Wings", keyed("", ref, [(0, dict(bend=(0, 10, 0), hand0=(-.52, .04, .16), hand1=(.52, .04, -.10), elbow0=(-.2, -1, 0), elbow1=(.2, -1, 0))),
        (.6, dict(bend=(0, -10, 0), hand0=(-.52, .04, -.10), hand1=(.52, .04, .16))), (1.2, dict(bend=(0, 10, 0), hand0=(-.52, .04, .16), hand1=(.52, .04, -.10)))]), loop=True)
    put("Knees", keyed("", ref, [
        (-.10, RUN), (.16, dict(hips=(0, 0, .52), body=(-14, 0, 0), bend=(-6, 0, 0), foot0=(-.16, -.36, .12), foot1=(.16, -.36, .12), knee0=(-.3, 1, -.3), knee1=(.3, 1, -.3), toe0=(80, 0), toe1=(80, 0), hand0=(-.40, .10, .10), hand1=(.40, .10, .10))),
        (.36, dict(hips=(0, -.06, .47), body=(-18, 0, 0), bend=(-16, 0, 0), head=(-14, 0, 0), hand0=(-.44, .02, .30), hand1=(.44, .02, .30))), (1.6, dict(hand0=(-.40, .06, .34), hand1=(.40, .06, .34))),
        (2.1, dict(hips=(0, .02, .56), body=(12, 0, 0), bend=(10, 0, 0), head=(0, 0, 0), foot1=(.14, .26, .092), toe1=(0, 0), knee1=(.1, 1, 0), hand0=(-.2, .2, -.3), hand1=(.16, .28, -.3))), (2.5, STAND)]))
    put("Despair", keyed("", ref, [
        (0, {}), (.5, dict(hips=(0, 0, .94), bend=(14, 0, 0), head=(24, 0, 0), hand0=(.02, .10, .20), hand1=(-.02, .10, .20), elbow0=(-1, .5, .3), elbow1=(1, .5, .3), wrist0=(40, 0, 0), wrist1=(40, 0, 0))), (1.5, dict(bend=(18, 0, 0), head=(28, 0, 0))),
        (2.2, dict(hips=(0, 0, .945), bend=(12, 0, 0), head=(20, 0, 0), hand0=(-.08, .05, -.36), hand1=(.08, .05, -.36), elbow0=(-1, -.4, 0), elbow1=(1, -.4, 0), wrist0=(0, 0, 0), wrist1=(0, 0, 0))), (3.4, dict(bend=(14, 0, 2), head=(24, 0, 4)))]))
    put("Clap", keyed("", ref, [(0, dict(hand0=(.10, .34, .04), hand1=(.02, .34, .04), elbow0=(-1, 0, -.6), elbow1=(1, 0, -.6))), (.17, dict(hand0=(-.06, .34, .08), hand1=(.14, .34, .08))), (.34, dict(hand0=(.10, .34, .04), hand1=(.02, .34, .04)))]), loop=True)
    put("Point", keyed("", ref, [(0, {}), (.3, dict(hand1=(.10, .52, .14), elbow1=(.6, -.4, -.8))), (.9, {}), (1.3, STAND)]))
    # A goalkeeper's or defender's raised arm appeal.
    put("Appeal", keyed("", ref, [(0, {}), (.25, UP), (1.0, {}), (1.4, STAND)]))
    return out
