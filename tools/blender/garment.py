"""Shirt and shorts: cut with room for the body, and draped on it once by Blender's own cloth, offline.

    blender -b --python garment.py -- drape shorts stand     one garment in one pose, to build/character/shorts-stand.npz
    blender -b --python garment.py -- drape shirt stand      needs the shorts of the same pose
    blender -b --python garment.py -- see stand,run                  pictures of what there is

A garment begins as the part of the sculpt that it covers, let out to the width of its cut. It is cut for arms that are half raised, as real shirts are, so folds
gather when they come down. Each finer level of its mesh keeps the points of the coarser one at the front of the list, so what the fine cloth does can be carried back.
"""
import sys
from functools import cache
from pathlib import Path
import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import kit, rig, sculpt
from mesh import nearest, normals, ramp, rims, smooth
from sculpt import BUILD, HAND, HEAD, LOWER, NAPE, PELVIS, SHIN, THIGH, TORSO, UPPER, WAIST

# Heights on the sculpt, which is 1.80 m tall: the hem of the shirt at the front, how much longer its back is, the hem of the shorts, and where the shirt stops lying
# on the body and hangs.
HEM, TAIL, SHORT, HANG = .872, .022, .640, 1.330
# From the shoulder joint to the end of a sleeve, and how wide shirt, sleeves and the legs of the shorts are there, once around: size M of today's match kits.
SLEEVE, CHEST, CUFF, LEG = .212, 1.150, .425, .700
LONG = .52
# How far his arms are raised in the cut, in degrees from how the sculpt holds them.
RAISED = 24


def subdivide(v, faces, sheet, round_=True):
    """One step finer. Points: the old ones, one for each edge, one for each face. round_ moves them as Catmull and Clark do, borders along themselves."""
    corners = [(f[i], f[(i + 1) % len(f)]) for f in faces for i in range(len(f))]
    key = np.sort(np.array(corners), axis=1)
    edges, of = np.unique(key, axis=0, return_inverse=True)
    of = of.ravel()
    n, m = len(v), len(edges)
    size = np.array([len(f) for f in faces])
    start = np.r_[0, np.cumsum(size)]
    flat = np.concatenate([np.array(f) for f in faces])
    face_of = np.repeat(np.arange(len(faces)), size)
    middle = np.zeros((len(faces), 3))
    np.add.at(middle, face_of, v[flat])
    middle /= size[:, None]
    edge = v[edges].mean(1)
    count = np.bincount(of, minlength=m)
    out = v.copy()
    if round_:
        both = np.zeros((m, 3))
        np.add.at(both, of, middle[face_of])
        inner = count == 2
        fine = np.where(inner[:, None], (edge * 2 + both) / 4, edge)
        rim = np.zeros(n, bool)
        rim[edges[~inner].ravel()] = True
        valence = np.bincount(edges.ravel(), minlength=n)
        q, r = np.zeros((n, 3)), np.zeros((n, 3))
        faces_at = np.bincount(flat, minlength=n)
        np.add.at(q, flat, middle[face_of])
        np.add.at(r, edges[:, 0], edge), np.add.at(r, edges[:, 1], edge)
        k = np.maximum(valence, 1)[:, None]
        moved = (q / np.maximum(faces_at, 1)[:, None] + 2 * r / k + (k - 3) * v) / k
        along = np.zeros((n, 3))
        np.add.at(along, edges[~inner][:, 0], v[edges[~inner][:, 1]]), np.add.at(along, edges[~inner][:, 1], v[edges[~inner][:, 0]])
        out = np.where(rim[:, None], v * .75 + along * .125, moved)
        edge = fine
    points = np.concatenate((out, edge, middle))
    new, uv = [], []
    for f in range(len(faces)):
        a, c = start[f], size[f]
        s = np.asarray(sheet[f], float)
        hub = s.mean(0)
        for i in range(c):
            back = (i - 1) % c
            new.append((flat[a + i], n + of[a + i], n + m + f, n + of[a + back]))
            uv.append(np.array([s[i], (s[i] + s[(i + 1) % c]) / 2, hub, (s[back] + s[i]) / 2]))
    return points, [tuple(map(int, f)) for f in new], uv


def trim(v, faces, w, field, near=.004):
    """Takes off whatever lies where the field is negative, in a straight line through the faces."""
    field = np.where(np.abs(field) < near, 0, field)
    points, weights, value, made, out = list(v), list(w), list(field), {}, []
    for f in faces:
        if max(field[list(f)]) <= 0:
            continue
        row = []
        for i, a in enumerate(f):
            b = f[(i + 1) % len(f)]
            if field[a] >= 0:
                row.append(a)
            if field[a] * field[b] < 0:
                e = (min(a, b), max(a, b))
                if e not in made:
                    t = field[a] / (field[a] - field[b])
                    made[e] = len(points)
                    points.append(v[a] + (v[b] - v[a]) * t), weights.append(w[a] + (w[b] - w[a]) * t), value.append(0.)
                row.append(made[e])
        if len(row) > 2:
            out.append(tuple(row))
    used = np.unique(np.concatenate([np.array(f) for f in out]))
    index = np.full(len(points), -1)
    index[used] = np.arange(len(used))
    return np.array(points)[used], [tuple(int(index[i]) for i in f) for f in out], np.array(weights)[used]


def reach(points, height, middle, angles, slab=.012):
    """How far the convex outline of the points around a height reaches in each direction around (0, middle)."""
    from scipy.spatial import ConvexHull
    q = points[np.abs(points[:, 2] - height) < slab][:, :2] - (0, middle)
    hull = ConvexHull(q)
    way = np.stack((np.sin(angles), np.cos(angles)))
    n, off = hull.equations[:, :2], -hull.equations[:, 2]
    toward = n @ way
    return np.where(toward > 1e-3, off[:, None] / np.maximum(toward, 1e-3), 9).min(0)


ANGLES = np.arange(144) * np.pi / 72 - np.pi


def around(r, angles=ANGLES):
    """The length of a closed line that reaches r in each direction."""
    q = np.stack((np.sin(angles) * r, np.cos(angles) * r), 1)
    return np.linalg.norm(np.roll(q, -1, 0) - q, axis=1).sum()


def raised():
    """The sculpt with his arms as the shirt is cut for: points of the base, and joints."""
    b, p, w = sculpt.body(), sculpt.joints(), sculpt.weights()
    turn = sculpt.bent(p, Arm0=(0, RAISED, 0), Arm1=(0, -RAISED, 0))
    return sculpt.posed(b.v, w, p, turn)


@cache
def shirt(long=False):
    """The cut of the shirt around his raised arms: points, faces, weights of the skin below it, which part each face is (0 body, 1 and 2 the sleeves), and joints."""
    b, w = sculpt.body(), sculpt.weights()
    v, p = raised()
    parts = {TORSO: 0, WAIST: 0, UPPER[0]: 1, UPPER[1]: 2} | ({LOWER[0]: 1, LOWER[1]: 2} if long else {})
    # Four faces inside the mouth and the ears carry the mark of the trunk as well.
    chosen = [i for i, s in enumerate(b.sets) if s in parts and b.v[list(b.faces[i])][:, 2].max() < 1.56]
    faces, kind = [b.faces[i] for i in chosen], np.array([parts[b.sets[i]] for i in chosen])
    used = np.unique(np.concatenate([np.array(f) for f in faces]))
    index = np.full(len(v), -1)
    index[used] = np.arange(len(used))
    faces = [tuple(int(index[i]) for i in f) for f in faces]
    body, body_faces = v, [b.faces[i] for i in range(len(b.faces))]
    v, w = v[used], w[used]
    # The end of the sleeves, by the length along the arm.
    side = np.where(v[:, 0] < 0, 0, 1)
    down = np.zeros(len(v))
    for j in (0, 1):
        mine = side == j
        down[mine] = sculpt.along(v[mine], p[f"Arm{j}"], p[f"Fore{j}"])
        if long:
            past = sculpt.along(v[mine], p[f"Fore{j}"], p[f"Hand{j}"])
            whole = np.linalg.norm(p[f"Fore{j}"] - p[f"Arm{j}"])
            down[mine] = np.where(past > 0, whole + past, np.minimum(down[mine], whole))
    arm = np.zeros(len(v), bool)
    arm[np.unique(np.concatenate([np.array(f) for f, k in zip(faces, kind) if k]))] = True
    length = LONG if long else SLEEVE
    centre = lambda f: v[list(f)].mean(0)
    before = {tuple(np.round(centre(f), 5)): k for f, k in zip(faces, kind)}
    v, faces, w = trim(v, faces, w, np.where(arm, length - down, 1.))
    # A face that was cut belongs to the sleeve it came from.
    kind = np.array([before.get(tuple(np.round(v[list(f)].mean(0), 5)), 1 if v[list(f)][:, 0].mean() < 0 else 2) for f in faces])
    side = np.where(v[:, 0] < 0, 0, 1)
    sleeve = np.zeros(len(v), bool)
    sleeve[np.unique(np.concatenate([np.array(f) for f, k in zip(faces, kind) if k]))] = True
    trunk = np.zeros(len(v), bool)
    trunk[np.unique(np.concatenate([np.array(f) for f, k in zip(faces, kind) if not k]))] = True
    out = normals(v, faces)
    # Everywhere a little off the skin.
    v = v + out * .006
    # Below the chest it falls straight from the widest place above. What the arms cover of the ribs does not count.
    ribs = body[np.unique(np.concatenate([np.array(b.faces[i]) for i, s in enumerate(b.sets) if s in (TORSO, WAIST, PELVIS, *THIGH)]))]
    ribs = dense(ribs, b, (TORSO, WAIST, PELVIS, *THIGH), body)
    middle = .030
    heights = np.arange(HANG + .06, HEM - .06, -.01)
    r = np.array([reach(ribs, z, middle, ANGLES) for z in heights]) + .010
    full = np.array([around(x) for x in r])
    # Every row is let out to the width of the chest, and no row is narrower than the one above by more than a little.
    want = np.interp(heights, (HEM, 1.10, HANG, HANG + .05), (CHEST * 1.0, CHEST * .985, CHEST, CHEST))
    widest = np.maximum.accumulate(r, 0)
    r = np.maximum(r, widest - .030)
    full = np.array([around(x) for x in r])
    r = r * np.maximum(want / full, 1)[:, None]
    for _ in range(4):
        r[1:-1] = (r[:-2] + 2 * r[1:-1] + r[2:]) / 4

    def hang(x):
        angle = np.arctan2(x[:, 0], x[:, 1] - middle)
        row, turn = np.clip((heights[0] - x[:, 2]) / .01, 0, len(heights) - 1.001), (angle + np.pi) / (np.pi / 72)
        i, k = row.astype(int), turn.astype(int)
        fr, fk = row - i, turn - k
        at = lambda a, c: r[a, c % 144]
        far = (at(i, k) * (1 - fk) + at(i, k + 1) * fk) * (1 - fr) + (at(i + 1, k) * (1 - fk) + at(i + 1, k + 1) * fk) * fr
        return np.stack((np.sin(angle) * far, middle + np.cos(angle) * far, x[:, 2]), 1)
    only = trunk & ~sleeve
    share = ramp(HANG + .035, HANG - .045, v[:, 2])[:, None] * only[:, None]
    v = v * (1 - share) + hang(v) * share
    # Rows of cloth from the waist to the hem.
    low = max((loop for loop in rims(faces)), key=lambda loop: -v[loop][:, 2].mean())
    ring, start = v[low], len(v)
    level = ring[:, 2].mean()
    rows = max(2, round((level - HEM) / .030))
    angle = np.arctan2(ring[:, 0], ring[:, 1] - middle)
    bottom = HEM - TAIL * ramp(.35, -.55, np.cos(angle))
    made = []
    for k in range(1, rows + 1):
        t = k / rows
        made.append(hang(np.c_[ring[:, :2], ring[:, 2] * (1 - t) + bottom * t]))
    n = len(low)
    at = lambda k, i: low[i % n] if k == 0 else start + (k - 1) * n + i % n
    faces += [(at(k, i + 1), at(k, i), at(k + 1, i), at(k + 1, i + 1)) for k in range(rows) for i in range(n)]
    kind = np.r_[kind, np.zeros(rows * n, int)]
    v = np.concatenate((v, *made))
    w = np.concatenate((w, nearest(np.concatenate(made), body, sculpt.weights(), 6)))
    sleeve, trunk = np.r_[sleeve, np.zeros(rows * n, bool)], np.r_[trunk, np.ones(rows * n, bool)]
    # Sleeves are tubes that lie on top of the arm and hang free below it.
    for j in (0, 1):
        a, c = p[f"Arm{j}"], p[f"Fore{j}"]
        mine = np.where(sleeve & (np.sign(v[:, 0]) == (-1, 1)[j]))[0]
        x = v[mine]
        t = sculpt.along(x, a, c)
        way = (c - a) / np.linalg.norm(c - a)
        aside = x - a - t[:, None] * way
        up = np.array([0, 0, 1.]) - way * way[2]
        up /= np.linalg.norm(up)
        far = np.linalg.norm(aside, axis=1)
        wide = (.30 if long else CUFF) / 2 / np.pi
        # The middle of the tube lies lower than that of the arm.
        goal = aside / far[:, None] * wide * 1.0 - up * (wide - .050 if not long else .003)
        much = ramp(.02, .13, t)[:, None]
        if long:
            much = much * ramp(.30, .22, t)[:, None]
        v[mine] = a + t[:, None] * way + aside * (1 - much) + np.where(much > 0, goal, 0) * much
    v = smooth(v, faces, 5, np.where(np.isin(np.arange(len(v)), [i for loop in rims(faces) for i in loop]), 0, .8))
    return v, faces, w, kind, p


def clear(v, faces, body, body_faces, room, rounds=4):
    """Moves whatever is in the skin, or nearer to it than room, out of it, and evens the cloth around such places."""
    from mathutils.bvhtree import BVHTree
    tree = BVHTree.FromPolygons(np.asarray(body, float).tolist(), body_faces)
    edge = np.isin(np.arange(len(v)), [i for loop in rims(faces) for i in loop])
    for k in range(rounds):
        moved = np.zeros(len(v))
        out = v.copy()
        for i, x in enumerate(v):
            at, n, _, far = tree.find_nearest(x.tolist(), .08)
            if at is None:
                continue
            at, n = np.array(at), np.array(n)
            height = (x - at) @ n
            # Beyond the rim of an open surface nothing lies under the cloth: the nearest place is the rim, and not below it.
            if height < room and np.linalg.norm(x - at - height * n) < .005:
                out[i], moved[i] = at + n * room, 1
        v = smooth(out, faces, 1, np.where(edge, 0, .5)) if k < rounds - 1 else out
    return v


def dense(points, b, sets, v):
    """The points of some parts and the middles of their edges and faces, so that thin slices hold enough of them."""
    out = [points]
    for f, s in zip(b.faces, b.sets):
        if s in sets:
            q = v[list(f)]
            out += [q.mean(0)[None], (q + np.roll(q, 1, 0)) / 2, q * .75 + np.roll(q, 1, 0) * .25, q * .25 + np.roll(q, 1, 0) * .75]
    return np.concatenate(out)


@cache
def shorts():
    """The cut of the shorts: points, faces, weights and which leg each face is on (0 left, 1 right)."""
    b, w, v, p = sculpt.body(), sculpt.weights(), sculpt.body().v, sculpt.joints()
    parts = (WAIST, PELVIS, *THIGH)
    faces = [f for f, s in zip(b.faces, b.sets) if s in parts]
    used = np.unique(np.concatenate([np.array(f) for f in faces]))
    index = np.full(len(v), -1)
    index[used] = np.arange(len(used))
    faces = [tuple(int(index[i]) for i in f) for f in faces]
    skin, v, w = v, v[used], w[used]
    # The waistband sits on the hip bones, under the navel.
    band = 1.045
    v, faces, w = trim(v, faces, w, np.minimum(band - v[:, 2], v[:, 2] - SHORT))
    v = v + normals(v, faces) * .006
    crotch = min(p["Hips"][2] - .075, .87)
    side = np.where(v[:, 0] < 0, 0, 1)
    # Each leg is a tube around its thigh that widens towards the hem.
    legs = dense(skin[b.points(PELVIS, *THIGH)], b, (PELVIS, *THIGH), skin)
    for j in (0, 1):
        sign, a, c = (-1, 1)[j], p[f"Thigh{j}"], p[f"Leg{j}"]
        axis = lambda z: a[:2] + (c - a)[:2] * ((z - a[2]) / (c[2] - a[2]))[:, None]
        own = legs[np.sign(legs[:, 0]) == sign]
        own = np.c_[own[:, :2] - axis(own[:, 2]), own[:, 2]]
        heights = np.arange(crotch + .02, SHORT - .03, -.01)
        rows = np.array([reach(own, z, 0, ANGLES, .014) for z in heights]) + .008
        full = np.array([around(x) for x in rows])
        want = np.interp(heights, (SHORT, crotch), (LEG, max(LEG + .03, full[0])))
        rows = rows + ((np.maximum(want, full) - full) / 2 / np.pi)[:, None]
        for _ in range(3):
            rows[1:-1] = (rows[:-2] + 2 * rows[1:-1] + rows[2:]) / 4
        # The legs leave each other room.
        inward = np.sin(ANGLES) * -sign
        room = (np.abs(axis(heights)[:, 0]) - .006)[:, None] / np.maximum(inward, 1e-3)
        rows = np.where(inward > .05, np.minimum(rows, np.maximum(room, rows * .55)), rows)
        mine = np.where((side == j) & (v[:, 2] < crotch + .02))[0]
        x = v[mine]
        out = x[:, :2] - axis(x[:, 2])
        angle = np.arctan2(out[:, 0], out[:, 1])
        row, turn = np.clip((heights[0] - x[:, 2]) / .01, 0, len(heights) - 1.001), (angle + np.pi) / (np.pi / 72)
        i, k = row.astype(int), turn.astype(int)
        fr, fk = row - i, turn - k
        at = lambda q, s: rows[q, s % 144]
        far = (at(i, k) * (1 - fk) + at(i, k + 1) * fk) * (1 - fr) + (at(i + 1, k) * (1 - fk) + at(i + 1, k + 1) * fk) * fr
        place = axis(x[:, 2]) + np.stack((np.sin(angle), np.cos(angle)), 1) * far[:, None]
        share = ramp(crotch + .015, crotch - .05, x[:, 2])[:, None]
        v[mine, :2] = x[:, :2] * (1 - share) + place * share
    # The seat is cut loose, and the crotch hangs two fingers lower than the body.
    seat = ramp(1.02, .94, v[:, 2]) * ramp(crotch - .06, crotch, v[:, 2])
    v = v + normals(v, faces) * (.012 * seat)[:, None]
    fork = ramp(.050, .015, np.abs(v[:, 0])) * ramp(crotch - .05, crotch - .01, v[:, 2]) * ramp(crotch + .07, crotch + .02, v[:, 2])
    v[:, 2] -= .022 * fork
    edge = np.isin(np.arange(len(v)), [i for loop in rims(faces) for i in loop])
    v = smooth(v, faces, 6, np.where(edge, 0, .8))
    kind = np.array([0 if v[list(f)][:, 0].mean() < 0 else 1 for f in faces])
    return v, faces, w, kind


# The poses in which cloth is draped, as turns of the bones in degrees: see sculpt.bent. Sprinting is the left leg ahead with the right arm.
POSES = dict(
    stand=dict(Clav0=(0, -7, 0), Clav1=(0, 7, 0), Arm0=(0, -8, 0), Arm1=(0, 8, 0), Fore0=(12, 0, 0), Fore1=(12, 0, 0)),
    run=dict(Clav0=(0, -7, 0), Clav1=(0, 7, 0), Thigh0=(72, 0, 0), Leg0=(-85, 0, 0), Thigh1=(-22, 0, 0), Leg1=(-35, 0, 0), Spine=(-4, 0, 6), Chest=(-4, 0, 8), Arm0=(-48, -8, 0), Fore0=(80, 0, 0), Arm1=(42, 4, 0), Fore1=(85, 0, 0)),
    up=dict(Clav0=(0, 14, 0), Clav1=(0, -14, 0), Arm0=(0, 112, 0), Arm1=(0, -112, 0), Fore0=(20, 0, 0), Fore1=(20, 0, 0)),
    crouch=dict(Hips=(-22, 0, 0), Spine=(-12, 0, 0), Ribs=(-8, 0, 0), Thigh0=(62, 4, 0), Thigh1=(62, -4, 0), Leg0=(-62, 0, 0), Leg1=(-62, 0, 0), Arm0=(28, 14, 0), Arm1=(28, -14, 0), Fore0=(40, 0, 0), Fore1=(40, 0, 0)))


def drape(which, name, quick=True):
    """What Blender's cloth looks like on him in a pose. It goes into the pose with his skin, so that it surrounds every limb from the start, is pushed out of the body, and then comes to
    rest: with 8 mm between its points, which is as fine as folds in polyester get. "fine" adds a second run with 4 mm."""
    from folds import carried
    v, faces, *_ = shorts() if which == "shorts" else shirt(which == "long")
    b, p = sculpt.body(1), sculpt.joints()
    steps = [(v, faces, [np.zeros((len(f), 2)) for f in faces])]
    for _ in range(2 if quick else 3):
        steps.append(subdivide(*steps[-1]))
    first = {} if which == "shorts" else dict(Arm0=(0, RAISED, 0), Arm1=(0, -RAISED, 0))
    turn = sculpt.bent(p, **POSES[name])
    man = sculpt.posed(b.v, sculpt.finer(sculpt.weights(), 1), p, turn)[0]
    below = None if which == "shorts" else np.load(BUILD / f"shorts-{name}.npz")
    # From how it is cut to how the sculpt stands, and from there into the pose.
    cut, mid = steps[2][:2]
    still = cut if which == "shorts" else unposed(cut, carried(which, cut, mid, None, p, first), p, sculpt.bent(p, **first))
    start = sculpt.posed(still, carried(which, still, mid, None, p), p, turn)[0]
    start = clear(start, mid, man, b.faces, .005, 6)
    if below is not None:
        start = clear(start, mid, below["mid_v"], below["mid"].tolist(), .004)
    out = settle(which, start, mid, cut, man, below, 26, 7, True)
    kept = dict(mid_v=out, mid=np.array(mid)) if which == "shorts" else {}
    if not quick:
        # What was cut stays the measure of the finer cloth, or it would forget how wide it is.
        cut, fine = subdivide(cut, *steps[2][1:])[0], subdivide(out, *steps[2][1:])[0]
        fine = clear(fine, steps[3][1], man, b.faces, .004, 2)
        out = settle(which, fine, steps[3][1], cut, man, below, 12, 6, False)
    np.savez_compressed(BUILD / f"{which}-{name}.npz", v=out, faces=np.array(steps[-1][1]), sizes=np.array([len(s[0]) for s in steps]), cut=steps[1][0], **kept)
    print("kept", which, name, [len(s[0]) for s in steps], flush=True)


def unposed(v, w, p, turn):
    """The points of a posed garment as they would be on the sculpt: what the bones did to each of them is taken back."""
    at = {}
    for bone in rig.BONES:
        up = rig.PARENT.get(bone)
        at[bone] = p[bone] if up is None else at[up] + turn[up] @ (p[bone] - p[up])
    m = np.zeros((len(v), 3, 4))
    for i, bone in enumerate(rig.BONES):
        some = np.where(w[:, i] > 0)[0]
        if len(some):
            whole = np.concatenate((turn[bone], (at[bone] - turn[bone] @ p[bone])[:, None]), 1)
            m[some] += whole * w[some, i][:, None, None]
    return np.linalg.solve(m[:, :, :3], (v - m[:, :, 3])[..., None])[..., 0]

def settle(which, v, faces, cut, man, below, last, quality, self_):
    """Some pictures long the cloth, whose own size is that of cut, comes to rest from v on the skin and on the shorts. self_: whether it lies on itself as well."""
    import bpy
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.fps = 30
    b = sculpt.body(1)
    # Whatever cannot touch the cloth stays out.
    keep = (TORSO, WAIST, PELVIS, *THIGH, *UPPER, *LOWER, HEAD, NAPE, 8) if which != "shorts" else (WAIST, PELVIS, *THIGH, *SHIN, TORSO)
    skin = [f for f, s in zip(b.faces, b.sets) if s in keep]
    used = np.unique(np.concatenate([np.array(f) for f in skin]))
    index = np.full(len(b.v), -1)
    index[used] = np.arange(len(used))
    solid(shape(bpy, "man", man[used], [tuple(int(index[i]) for i in f) for f in skin]), .003)
    if below is not None:
        solid(shape(bpy, "under", below["mid_v"], [tuple(f) for f in below["mid"].tolist()]), .002)
    cloth = shape(bpy, "cloth", v, faces)
    cloth.shape_key_add(name="Basis", from_mix=False)
    size = cloth.shape_key_add(name="cut", from_mix=False)
    size.data.foreach_set("co", np.asarray(cut, float).ravel())
    size.value = 0
    pins = cloth.vertex_groups.new(name="pin")
    for i, much in pinned(which, cut).items():
        pins.add([i], much, "REPLACE")
    # A hem is folded over and stitched twice, which makes it stiffer than the cloth.
    from scipy.spatial import cKDTree
    edge = np.concatenate([cut[loop] for loop in rims(faces) if which == "shorts" and cut[loop][:, 2].mean() < .8 or which != "shorts" and cut[loop][:, 2].mean() < 1.42])
    firm = ramp(.022, .010, cKDTree(edge).query(cut)[0])
    hems = cloth.vertex_groups.new(name="hem")
    for i in np.where(firm > .01)[0]:
        hems.add([int(i)], float(firm[i]), "REPLACE")
    settings = cloth.modifiers.new("cloth", "CLOTH")
    s, c = settings.settings, settings.collision_settings
    s.vertex_group_bending, s.bending_stiffness_max = "hem", 6
    s.vertex_group_structural_stiffness, s.tension_stiffness_max, s.compression_stiffness_max = "hem", 40, 40
    s.quality, s.mass, s.air_damping = quality, .16, 2.0
    s.rest_shape_key = size
    s.bending_model = "ANGULAR"
    s.tension_stiffness = s.compression_stiffness = 20
    s.shear_stiffness, s.bending_stiffness = 8, 1.4
    s.tension_damping = s.compression_damping = 8
    s.shear_damping, s.bending_damping = 6, .4
    s.vertex_group_mass, s.pin_stiffness = "pin", 1.2
    c.collision_quality, c.distance_min = 2, .0025
    c.use_self_collision, c.self_distance_min, c.self_friction = self_, .0020, 4
    settings.point_cache.frame_start, settings.point_cache.frame_end = 1, last
    scene.frame_start, scene.frame_end = 1, last
    for frame in range(1, last + 1):
        scene.frame_set(frame)
    shown = cloth.evaluated_get(bpy.context.evaluated_depsgraph_get()).data
    q = np.empty(len(shown.vertices) * 3, np.float32)
    shown.vertices.foreach_get("co", q)
    return q.reshape(-1, 3).astype(float)

def pinned(which, v):
    """What holds a garment where it is: the elastic of the waist, and the collar on the neck. A little for the collar, or it would slide off a shoulder."""
    if which == "shorts":
        much = ramp(1.012, 1.030, v[:, 2])
    else:
        p = sculpt.joints()
        far = np.hypot(v[:, 0], v[:, 1] - .015)
        much = ramp(.118, .096, far) * (v[:, 2] > 1.40) * .9
    return {int(i): float(much[i]) for i in np.where(much > .01)[0]}


def shape(bpy, name, v, faces):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(np.asarray(v, float).tolist(), [], [tuple(map(int, f)) for f in faces])
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def solid(obj, thick):
    obj.modifiers.new("solid", "COLLISION")
    obj.collision.thickness_outer, obj.collision.thickness_inner = thick, .02
    obj.collision.cloth_friction, obj.collision.damping = 6, .4


def see(names, out="garments.png", angles=(25, 100, 200), **more):
    import look
    figures = []
    b, p, w = sculpt.body(1), sculpt.joints(), sculpt.finer(sculpt.weights(), 1)
    for name in names:
        if name == "cut":
            v = sculpt.posed(b.v, w, p, sculpt.bent(p, Arm0=(0, RAISED, 0), Arm1=(0, -RAISED, 0)))[0]
            s, q = shirt(), shorts()
            made = []
            for x, colour in ((s, (.03, .09, .38)), (q, (.7, .7, .7))):
                f, g, u = x[0], x[1], [np.zeros((len(f), 2)) for f in x[1]]
                f, g, u = subdivide(f, g, u)
                made.append((clear(f, g, v, b.faces, .006), g, colour))
            figures.append([(v, b.faces, (.42, .27, .20)), *made])
            continue
        v = sculpt.posed(b.v, w, p, sculpt.bent(p, **POSES[name]))[0]
        figure = [(v, b.faces, (.42, .27, .20))]
        for which, colour in (("shorts", (.62, .62, .62)), ("shirt", (.03, .09, .38))):
            file = BUILD / f"{which}-{name}.npz"
            if file.exists():
                d = np.load(file)
                from folds import ironed
                figure.append((ironed(d["v"].astype(float), d["faces"]), d["faces"], colour, .75))
        figures.append(figure)
    look.clay(figures, BUILD / out, angles=angles, **more)


if __name__ == "__main__":
    what = sys.argv[sys.argv.index("--") + 1:]
    if what[0] == "drape":
        drape(what[1], what[2], "fine" not in what)
    elif what[0] == "see":
        # What to look at from near: the height of its middle and how much around it is seen.
        near = dict(legs=((0, 0, .80), .62), chest=((0, 0, 1.22), .86)).get(what[3]) if len(what) > 3 else None
        see(what[1].split("+"), what[2] if len(what) > 2 else "garments.png", (-20, 60, 200), **(dict(close=near, wide=560, high=560) if near else {}))
