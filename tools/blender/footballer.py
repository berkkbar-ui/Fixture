"""Builds the skinned bodies: skin, kit and boots on the skeleton of rig.py. Their heads come from heads.py.

    blender -b --python footballer.py               all bodies
    blender -b --python footballer.py -- 0 4        chosen ones

Before it: sources.py, sculpt.py (the man), limbs.py (his skin), garment.py and folds.py (what he wears). Each body is written to godot/models/BodyN.glb.
Every body wears the same garments, let out and taken in with the build, so the pictures of the folds fit all of them.
"""
import sys
from functools import cache
from pathlib import Path
from types import SimpleNamespace
import numpy as np
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import garment, kit, limbs, rig, sculpt
from mesh import PLAIN, Part, beyond, border, compact, corners, cut, hem, nearest, normals, pick, ramp, refine, rims, smooth, trimmed

ROOT = Path(__file__).resolve().parents[2]
SLOTS = ["Skin", "Hand", "Shirt", "Shorts", "Socks", "Boots"]
SOLE, STUD = .007, .011       # the plate under the foot, and the studs below that
SOCK = .452                   # where the socks end, below the knee

# Stature in metres, and how he differs from the sculpt: see PLAIN in sculpt.py. Footballers are lean, so the strongest are not far from the slightest. The motion clips are made
# on the first one, and every head is made for his neck: the game sizes it for the others, see crowned() and Attach in AthleteLook.cs. 4 and 9 are goalkeepers: long sleeves and gloves.
# Shoulders, chests and arms are a little stronger than the average of men that tall: footballers train them, and under a loose shirt narrow shoulders looked like those of a boy.
BODIES = [
    dict(tall=1.80, chest=-.03, arms=-.04, thighs=-.03, calves=-.03),                                                      # the usual midfielder
    dict(tall=1.87, legs=.018, shoulders=.050, chest=.000, waist=-.02, arms=-.055, thighs=-.06, calves=-.05),              # tall and athletic
    dict(tall=1.70, legs=-.025, shoulders=.005, chest=-.010, arms=-.075, thighs=-.01, calves=.0, neck=-.03),               # small and light
    dict(tall=1.89, shoulders=.065, chest=.050, waist=.04, arms=.035, thighs=.02, calves=.0, neck=.06),                    # a powerful centre back
    dict(tall=1.90, legs=.012, shoulders=.050, chest=.010, arms=-.005, keeper=True),
    dict(tall=1.77, legs=.025, shoulders=-.010, chest=-.050, waist=-.05, arms=-.125, thighs=-.11, calves=-.10, neck=-.05), # a slender winger
    dict(tall=1.74, legs=-.030, shoulders=.050, chest=.040, waist=.04, arms=.025, thighs=.04, calves=.03, neck=.05),       # compact, with strong legs
    dict(tall=1.83, shoulders=.065, chest=.040, waist=-.01, arms=.025, thighs=.0, calves=-.02, neck=.04),                  # powerful
    dict(tall=1.91, legs=.035, shoulders=.020, chest=-.050, waist=-.05, arms=-.115, thighs=-.11, calves=-.10, neck=-.04),  # tall and slender
    dict(tall=1.92, legs=.020, shoulders=.040, chest=-.010, waist=-.02, arms=-.045, thighs=-.05, keeper=True),
]

# What poses do to the cloth, as the game mixes it: see AthleteCloth.cs.
SHAPES = ["ShirtRunL", "ShirtRunR", "ShirtUpL", "ShirtUpR", "ShirtBow", "ShortsRunL", "ShortsRunR", "ShortsBow"]


# The sculpt has slim hands, and sculpt.py made their fingers longer for the palms they grow from. Next to a real footballer's they looked like a pianist's: a hand of 18 cm for a man of 1.80 m,
# a little under the usual 19.4 (ANSUR II), because fingers that hang and spread look longer than they are, and fingers as thick as a man's who works with them.
HANDS = dict(hands=.0, reach=-.23, slim=.10)


def build_of(number):
    """How his build differs from that of the first."""
    return HANDS | {k: x for k, x in BODIES[number].items() if k != "keeper"}


def crowned(number):
    """How much larger his head is than that of the first. Heads hardly grow with the height of a man (in ANSUR II a share of .35 of how both vary: 1.4 % for 10 cm), and a
    little with his build."""
    spec = sculpt.PLAIN | build_of(number)
    return 1 + .14 * (spec["tall"] - sculpt.TALL) + .15 * spec["neck"]


def fitted(number, v, w):
    """Points on the sculpt as they are on a body, whose neck is as large as his head."""
    spec = build_of(number)
    out, q = sculpt.built(spec, v, w, sculpt.joints())
    size = spec["tall"] / sculpt.TALL
    near = ramp(.200, .105, np.linalg.norm(out - q["Neck"], axis=1))[:, None]
    return out + (out - q["Neck"]) * (crowned(number) / size - 1) * near


@cache
def stand(number):
    """The whole skin of a body, coarse, and its joints."""
    spec = build_of(number)
    p = sculpt.built(spec, sculpt.body().v[:1], sculpt.weights()[:1], sculpt.joints())[1]
    if number:
        first = stand(0)[1]
        p.update({b: p["Neck"] + (first[b] - first["Neck"]) * crowned(number) for b in ("Head", "Jaw", "HeadTop")})
    # A knee turns about the round ends of the thigh bone, nearer to the kneecap than the middle of the leg that sculpt.py takes: from further back its front swings out like a ball.
    for j in (0, 1):
        for b in ("Leg", "Knee"):
            p[f"{b}{j}"] = p[f"{b}{j}"] + (0, .012, 0)
    return fitted(number, sculpt.body().v, sculpt.weights()), p


def worn(which, number):
    """A garment on a body, with what each pose does to it. Its other half runs in step with the first, so running on the other leg is the same in a mirror."""
    d = np.load(sculpt.BUILD / f"{which}.npz")
    w, names = d["w"], d["names"].tolist()
    faces, sheet = [tuple(f) for f in d["faces"].tolist()], [q for q in d["sheet"]]
    shape = {n: d["v_" + n] for n in names}
    v = fitted(number, shape["stand"], w)
    from scipy.spatial import cKDTree
    twin = cKDTree(d["cut"]).query(d["cut"] * (-1, 1, 1))[1]
    moves, mine = {}, "Shorts" if which == "shorts" else "Shirt"
    change = lambda q: fitted(number, q, w) - v
    if "run" in shape:
        moves[mine + "RunL"], moves[mine + "RunR"] = change(shape["run"]), change(shape["run"][twin] * (-1, 1, 1))
    if "crouch" in shape:
        moves[mine + "Bow"] = change(shape["crouch"])
    if "up" in shape and mine == "Shirt":
        left = ramp(.04, -.04, shape["stand"][:, 0])[:, None]
        moves["ShirtUpL"], moves["ShirtUpR"] = change(shape["up"]) * left, change(shape["up"]) * (1 - left)
    return Part(mine, v, faces, sheet, list(sheet), w, moves=moves)


def skin(number, keeper):
    """Arms, hands and knees."""
    b, w = sculpt.body(1), sculpt.finer(sculpt.weights(), 1)
    chosen, uv, hand = limbs.sheet()
    v, p = b.v, sculpt.joints()
    # What lies under the sleeve and the shorts gives way.
    down = np.where(v[:, 0] < 0, sculpt.along(v, p["Arm0"], p["Fore0"]), sculpt.along(v, p["Arm1"], p["Fore1"]))
    arm, n = np.abs(v[:, 0]) > .17, normals(v, b.faces)
    v = sculpt.legs(v, n)
    under = np.where(arm & (v[:, 2] > 1.0), ramp(.195, .165, down), ramp(.615, .650, v[:, 2]) * (np.abs(v[:, 0]) < .25))
    v = v - n * (.005 * under)[:, None]
    w = w.copy()
    for j in (0, 1):
        # Under the top of the sock the skin moves with it.
        shin, *above = [rig.BONES.index(f"{n}{j}") for n in ("Leg", "Knee", "Quad", "Thigh")]
        share = ramp(SOCK + .030, SOCK + .010, v[:, 2])
        w[:, shin] += w[:, above].sum(1) * share
        w[:, above] *= (1 - share)[:, None]
    v = v - n * ((.0012 * ramp(SOCK + .010, SOCK - .004, v[:, 2]) + .0068 * ramp(SOCK - .006, SOCK - .026, v[:, 2])) * (np.abs(v[:, 0]) < .3))[:, None]
    out = []
    for slot, mask in (("Skin", ~hand), ("Hand", hand)):
        faces = [b.faces[i] for i in chosen[mask]]
        # The second sheet says what this is: 0 a hand, a half an arm, 1 a leg.
        what = [np.tile((0. if slot == "Hand" else 1. if b.middle[i][2] < .8 else .5, 0.), (4, 1)) for i in chosen[mask]]
        out.append(compact(Part(slot, v.copy(), faces, list(uv[mask]), what, w.copy())))
    for part in out:
        part.v = fitted(number, part.v, part.w)
    if keeper:
        glove(out[1], number)
    return out


def glove(part, number):
    """A padded glove with a strap. The sheet holds the distance from the wrist and how much a point faces out from the back of the hand."""
    p = stand(number)[1]
    part.v = smooth(part.v, part.faces, 3, np.ones(len(part.v)))
    outward, v = normals(part.v, part.faces), part.v
    place = np.zeros((len(v), 2))
    for j in (0, 1):
        mine = (v[:, 0] < 0) == (j == 0)
        way = p[f"Finger{j}2"] - p[f"Hand{j}"]
        way = way / np.linalg.norm(way)
        back = np.cross(way, p[f"Finger{j}1"] - p[f"Finger{j}4"])
        back = back / np.linalg.norm(back)
        back = back * np.sign(back[0] * (-1 if j == 0 else 1))
        along = (v - p[f"Hand{j}"]) @ way
        thick = .0060 + .0050 * ramp(.02, -.02, along) + .0025 * ramp(.03, .07, along) * ramp(.11, .08, along)
        v = np.where(mine[:, None], v + outward * thick[:, None], v)
        place = np.where(mine[:, None], np.stack((along / .25 + .25, (outward @ back) * .5 + .5), 1), place)
    part.v = v
    part.sheet = [[tuple(place[i]) for i in f] for f in part.faces]


def socks(number):
    """Knitted tubes with a guard under the front and a turned band below the knee. They lie on the skin of the sculpt and bend with it."""
    b, w, p = sculpt.body(1), sculpt.finer(sculpt.weights(), 1), sculpt.joints()
    mid = b.middle
    low = np.where((np.isin(b.sets, (*sculpt.SHIN, *sculpt.FOOT))) & (mid[:, 2] < SOCK + .03) & (mid[:, 2] > .050))[0]
    faces, n = [b.faces[i] for i in low], normals(b.v, b.faces)
    height = (b.v[:, 2] - p["Foot1"][2]) / (SOCK - p["Foot1"][2])
    guard = ramp(.22, .38, height) * ramp(.84, .70, height) * np.clip(n[:, 1], 0, 1) ** 1.5
    band = ramp(.88, .905, height)
    # Thin inside the boot, so that it never comes through.
    v = sculpt.legs(b.v, n) + n * (-.0085 * ramp(.124, .098, b.v[:, 2]) + .0030 * ramp(.085, .125, b.v[:, 2]) + .0055 * guard + .0022 * band)[:, None]
    from garment import trim
    v, faces, w = trim(v, faces, w, SOCK - v[:, 2])
    # At the top it holds on to the shin alone, so that its edge stays level when the knee bends, and in the boot to the foot alone.
    w = w.copy()
    for j in (0, 1):
        shin, foot = rig.BONES.index(f"Leg{j}"), rig.BONES.index(f"Foot{j}")
        above = [rig.BONES.index(f"{n}{j}") for n in ("Knee", "Quad", "Thigh")]
        w[:, shin] += w[:, above].sum(1)
        w[:, above] = 0
        mine = np.sign(v[:, 0]) == (1 if j else -1)
        firm = np.where(mine, ramp(.150, .095, v[:, 2]), 0)[:, None]
        only = np.zeros(w.shape[1])
        only[foot] = 1
        w = w * (1 - firm) + only * firm
    # What the boot hides need not be there.
    hidden = lambda f: v[list(f)][:, 2].max() < .072 or v[list(f)][:, 1].min() > p["Foot0"][1] + .050 and v[list(f)][:, 2].max() < .105
    faces = [f for f in faces if not hidden(f)]
    part = compact(Part("Socks", v, faces, [np.zeros((len(f), 2)) for f in faces], [np.zeros((len(f), 2)) for f in faces], w))
    part.uv = []
    for f in part.faces:
        q = part.v[list(f)]
        j = 0 if q[:, 0].mean() < 0 else 1
        t = (q[:, 2] - p[f"Foot{j}"][2]) / (p[f"Leg{j}"][2] - p[f"Foot{j}"][2])
        middle = p[f"Foot{j}"] + (p[f"Leg{j}"] - p[f"Foot{j}"]) * t[:, None]
        # Seen from the outside of either leg the same way round.
        angle = np.arctan2((q[:, 0] - middle[:, 0]) * (1 if j else -1), q[:, 1] - middle[:, 1])
        angle = np.where(angle - angle[0] > np.pi, angle - 2 * np.pi, np.where(angle - angle[0] < -np.pi, angle + 2 * np.pi, angle))
        part.uv.append([(.5 + a / (2 * np.pi), h) for a, h in zip(angle, (q[:, 2] - p[f"Foot{j}"][2]) / (SOCK - p[f"Foot{j}"][2]))])
    part.sheet = list(part.uv)
    tops = []
    for loop in rims(part.faces):
        q = part.v[loop]
        if q[:, 2].mean() > .3:
            tops.append(loop)
            away = (q.mean(0) - q) * (1, 1, 0)
            hem(part, loop, away / np.linalg.norm(away, axis=1, keepdims=True) * .8, np.array([0, 0, -1.]))
    part.v = fitted(number, part.v, part.w)
    # The top edge is knitted round and lies level, whatever the leg under it is like: it keeps its tilt and loses its waves, and what is close below it comes along.
    from scipy.spatial import cKDTree
    for loop in tops:
        q = part.v[loop]
        flat = np.c_[q[:, :2], np.ones(len(q))]
        off = flat @ np.linalg.lstsq(flat, q[:, 2], rcond=None)[0] - q[:, 2]
        far, near = cKDTree(q).query(part.v)
        part.v[:, 2] += off[near] * ramp(.030, .006, far)
    return part


# Along a boot, from the back of the heel to the tip: how many sections, and how many points in the half of one: over the plate, and from there to the laces.
SECTIONS, PLATE, UPPER_ = 38, 5, 15
# Where the plate ends in the first sheet, from 0 in the middle of the sole to 1 at the laces: boots.gdshader knows it as well.
RIM = .30


def boots(number):
    """Football boots. Not drawn tight around a bare foot, but built as on a last: sections across it from heel to toe, each with a plate that has an edge of its own, a wall and an
    instep, wide enough for the foot everywhere. The first sheet holds how far along the boot a place lies and how far around it, from the laces over the outside and the sole to
    the inside. Laces lie at 2 and more along it."""
    b, p = sculpt.body(1), sculpt.joints()
    v, faces, uv, weight = [], [], [], []
    for j, side in enumerate((-1, 1)):
        toes = [n for n in range(27, 46)] if j else [n for n in range(46, 64)]
        foot = b.v[b.points(sculpt.FOOT[j], sculpt.BALL[j], sculpt.SHIN[j], *toes)]
        foot = foot[foot[:, 2] < .150]
        root = p[f"Foot{j}"]
        ahead = (p[f"ToeTip{j}"] - root) * (1, 1, 0)
        ahead /= np.linalg.norm(ahead)
        aside = np.array([ahead[1], -ahead[0], 0]) * side
        s, t, h = (foot - root) @ ahead, (foot - root) @ aside, foot[:, 2]
        back, tip = s[h < .06].min() - .005, s.max() + .010
        ball = (p[f"Toe{j}"] - root) @ ahead
        # What the foot needs, on even steps: its middle, half its width and its height.
        x = np.linspace(back + .016, tip - .026, 28)
        rows = [(np.abs(s - a) < .010) for a in x]
        lows = [(t[r & (h < .050)].min(), t[r & (h < .050)].max()) for r in rows]
        middle, half = np.array([(a + c) / 2 for a, c in lows]), np.array([(c - a) / 2 for a, c in lows]) + .0045
        high = np.array([h[r & (np.abs(t - m) < .016)].max() for r, m in zip(rows, middle)]) + .0055
        even = lambda q, n: np.polynomial.Polynomial.fit(x, q, n)
        middle, half, high = even(middle, 4), even(half, 6), even(high, 6)
        tongue, opened = .046, back + .004
        inside = lambda a: np.clip(a, x[0], x[-1])
        # The instep of the boot runs straighter down to the toes than that of the foot, and ends lower at the ankle.
        top_ = lambda a: min(high(inside(a)), .086 - .42 * max(a - .046, 0) + .012 * ramp(.09, .20, a))
        # The edge of the opening: up at the heel, low at the ankle, and up to the tongue.
        rim_ = lambda a: np.interp(a, (back, back + .018, back + .045, .012, .034, tongue), (.084, .080, .066, .066, .076, top_(tongue)))

        def ankle(a):
            """Half the width of the leg in the opening, and where its middle is."""
            near = (np.abs(s - np.clip(a, back + .016, tongue - .006)) < .010) & (np.abs(h - rim_(a)) < .012)
            lo, hi = (t[near].min(), t[near].max()) if near.sum() > 3 else (middle(a) - .02, middle(a) + .02)
            return (hi - lo) / 2 + .0030, (hi + lo) / 2
        share = np.linspace(0, 1, SECTIONS)
        at = back + (tip - back) * ((1 - np.cos(share * np.pi)) / 2 * .62 + share * .38)
        start, wide = len(v), 2 * (PLATE + UPPER_) + 1
        spots = []
        for a in at:
            u = (a - back) / (tip - back)
            # Seen from above both ends are round: the heel a half circle, the toe longer and lower.
            heel, toe = np.clip((back + .030 - a) / .030, 0, 1), np.clip((a - tip + .062) / .062, 0, 1)
            plan = np.sqrt(max(0, 1 - heel ** 2.2)) * max(0, 1 - toe ** 2.4) ** .5
            w, m = half(inside(a)) * plan, middle(inside(a))
            low = -SOLE + .011 * ramp(.70, 1.0, u) ** 2 + .003 * ramp(.10, 0, u)
            edge = low + .0072 + .0035 * ramp(.10, 0, u) + .0030 * ramp(.86, 1, u)
            top = top_(a)
            top = edge + (max(top, .038) - edge) * max(0, 1 - np.clip((a - tip + .040) / .040, 0, 1) ** 2.2) ** .5
            half_ring = [(q * w, z) for q, z in ((0, low), (.45, low), (.80, low + .0006), (.965, low + .0026), (1.0, edge - .0006))]
            free = a < tongue
            if free:
                leg, shift = ankle(a)
                leg *= np.sqrt(max(0, 1 - np.clip((a - tongue + .020) / .020, 0, 1) ** 3)) * np.sqrt(max(0, 1 - np.clip((opened + .026 - a) / .026, 0, 1) ** 2))
                leg = min(leg, w) if a < back + .030 else leg
                # Open all the way, so that no two points of its edge become one.
                leg = max(leg, .003) if a > back + 1e-6 else 0
            for k in range(UPPER_ + 1):
                q = k / UPPER_
                angle = q * np.pi / 2
                # Closed: over the instep in a curve that is a little squarer than a circle.
                over, up = np.cos(angle) ** .86, np.sin(angle) ** .92
                closed = np.array([w * .985 * over, edge + (top - edge) * up])
                if free:
                    z = edge + (rim_(a) - edge) * q
                    bend = q * q * (3 - 2 * q)
                    wall = np.array([w * .985 * (1 - bend) + leg * bend + .0025 * plan * np.sin(q * np.pi), z])
                    turn = ramp(tongue - .012, tongue, a)
                    closed = wall * (1 - turn) + closed * turn if a > tongue - .012 else wall
                if free and a > back + 1e-6:
                    closed[0] = max(closed[0], .0012)
                half_ring.append(tuple(closed))
            half_ring = np.array(half_ring)
            lean = lambda z: (shift - m) * np.clip((z - edge) / max(rim_(a) - edge, 1e-6), 0, 1) if free else 0 * z
            # The back of the heel is round from the side as well: full above the plate, drawn in below the edge.
            push = lambda z: heel * (.0045 * ramp(.034, .075, z) + .0050 * ramp(.055, .088, z) + .003 * ramp(.012, -.004, z))
            ring = np.concatenate((half_ring[::-1] * (-1, 1), half_ring[1:]))
            for q, z in ring:
                spots.append((a, q, z))
                v.append(root * (1, 1, 0) + ahead * (a + push(z)) + aside * (m + q + lean(z)) + (0, 0, z))
                bend = ramp(-.018, .018, a - ball)
                row = np.zeros(len(rig.BONES))
                row[rig.BONES.index(f"Toe{j}")], row[rig.BONES.index(f"Foot{j}")] = bend, 1 - bend
                weight.append(row)
        # Around it: 0 at the laces of the inside, a half in the middle of the sole, 1 at the laces of the outside, as the shader has it the other way round.
        r = np.r_[np.linspace(0, RIM - .005, PLATE), np.linspace(RIM + .005, 1, UPPER_ + 1)]
        around = np.r_[.5 + r[::-1] / 2, .5 - r[1:] / 2]
        turn = lambda f, c: (f, c) if side > 0 else (f[::-1], c[::-1])
        for i in range(SECTIONS - 1):
            for k in range(wide - 1):
                f = (start + i * wide + k, start + (i + 1) * wide + k, start + (i + 1) * wide + k + 1, start + i * wide + k + 1)
                along = [(at[n] - back) / (tip - back) for n in (i, i + 1, i + 1, i)]
                f, c = turn(f, [(a, around[n]) for a, n in zip(along, (k, k, k + 1, k + 1))])
                faces.append(tuple(f)), uv.append(c)
        # Laces: flat bands across the tongue, each from one side to the other and a little ahead.
        points = np.array(v[start:start + SECTIONS * wide]).reshape(SECTIONS, wide, 3)
        away = normals(np.array(v), faces)[start:start + SECTIONS * wide].reshape(SECTIONS, wide, 3)
        rows = np.array(weight[start:start + SECTIONS * wide]).reshape(SECTIONS, wide, -1)

        def surface(a, q, field):
            """A value at a place of the instep: how far along, and how far from its middle to the outside or the inside, -1 to 1 over a quarter of the ring."""
            i = np.clip(np.searchsorted(at, a) - 1, 0, SECTIONS - 2)
            g = (a - at[i]) / (at[i + 1] - at[i])
            k = abs(q) * 7
            n = int(min(k, 6))
            pick_ = lambda i: field[i, n if q < 0 else wide - 1 - n] * (1 - k + n) + field[i, n + 1 if q < 0 else wide - 2 - n] * (k - n)
            return pick_(i) * (1 - g) + pick_(i + 1) * g
        first, last = tongue + .004, tongue + .068
        for n in range(6):
            a0 = first + (last - first) * n / 5
            for way in (-1, 1):
                count, steps = len(v), np.linspace(-1, 1, 9)
                reach_ = .62 - .10 * n / 5
                for q in steps:
                    a = a0 + way * q * .0050
                    for d, lift in ((-.0024, .0008), (0, .0024), (.0024, .0008)):
                        v.append(surface(a + d, q * reach_, points) + surface(a, q * reach_, away) * (lift + (.0009 if way > 0 else 0))), weight.append(surface(a, q * reach_, rows))
                for i in range(8):
                    for k in range(2):
                        f = (count + i * 3 + k, count + i * 3 + 3 + k, count + i * 3 + 4 + k, count + i * 3 + 1 + k)
                        f = np.array(f)
                        q = np.array([v[z] for z in f])
                        if np.cross(q[2] - q[0], q[3] - q[1]) @ surface(a0, 0, away) < 0:
                            f = f[::-1]
                        faces.append(tuple(int(z) for z in f)), uv.append([(2 + (z - count) // 3 / 8, (z - count) % 3 / 2) for z in f])
    v = np.array(v)
    part = Part("Boots", v, faces, uv, list(uv), np.array(weight))
    weld(part)
    # The edge of the opening has a thickness and goes down inside.
    for loop in rims(part.faces):
        q = part.v[loop]
        if q[:, 2].mean() > .055 and len(loop) > 20:
            away = (q.mean(0) - q) * (1, 1, 0)
            hem(part, loop, away / np.maximum(np.linalg.norm(away, axis=1, keepdims=True), 1e-6) * .9, np.array([0, 0, -1.]))
    studs(part, p, -SOLE - STUD)
    part.v = fitted(number, part.v, part.w)
    return part

def weld(part, near=5e-4):
    """Points in the same place become one."""
    from scipy.spatial import cKDTree
    from scipy.sparse import coo_matrix
    from scipy.sparse.csgraph import connected_components
    pairs, count = cKDTree(part.v).query_pairs(near, output_type="ndarray"), len(part.v)
    group = connected_components(coo_matrix((np.ones(len(pairs)), (pairs[:, 0], pairs[:, 1])), (count, count)), False)[1]
    index = np.unique(group, return_index=True)[1][group]
    rows = [(f, u, s) for f, u, s in zip(part.faces, part.uv, part.sheet)]
    part.faces, part.uv, part.sheet = [], [], []
    for f, u, s in rows:
        f = [int(index[i]) for i in f]
        keep = [k for k in range(len(f)) if f[k] != f[k - 1]]
        if len({f[k] for k in keep}) > 2:
            part.faces.append(tuple(f[k] for k in keep)), part.uv.append([tuple(u[k]) for k in keep]), part.sheet.append([tuple(s[k]) for k in keep])
    return compact(part)


def finished(part, number, p, skin_, long=False):
    """The hems of a shirt, turned inside, and its collar: a band of rib that stands up along the neck. Returns the edge of the collar and the way it stands."""
    collar = None
    for loop in rims(part.faces):
        q = part.v[loop]
        centre = q.mean(0)
        if centre[2] > p["Neck"][2] - .08 and abs(centre[0]) < .05:
            # Even, whatever the cloth did to it.
            for _ in range(6):
                q = (np.roll(q, 1, 0) + 2 * q + np.roll(q, -1, 0)) / 4
            # It lies near the neck all the way round, and the cloth beside it comes along.
            out = facing(q, skin_)
            from scipy.spatial import cKDTree
            pool = cKDTree(skin_[0])
            gap = np.array([((x - skin_[0][near]) @ o).mean() for x, o, near in zip(q, out, pool.query(q, 4)[1])])
            for _ in range(4):
                gap = (np.roll(gap, 1) + 2 * gap + np.roll(gap, -1)) / 4
            move = -out * np.clip(gap - .004, 0, .020)[:, None] * .8
            far, close = cKDTree(q).query(part.v)
            part.v = part.v + move[close] * ramp(.055, 0, far)[:, None]
            q = q + move
            part.v[loop] = q
            out = facing(q, skin_)
            up = p["Head"] - p["Neck"]
            up = up - (out @ up)[:, None] * out
            up /= np.linalg.norm(up, axis=1, keepdims=True)
            collar = q.copy(), up
            rings = [q + out * a + up * b for a, b in ((.0014, .001), (.0018, .006), (.0010, .0140), (-.0006, .0172), (-.0028, .0162), (-.0044, .005))]
            border(part, loop, rings, lambda k, i: (i / len(loop), kit.COLLAR + .003 + .028 * k / 6))
        elif abs(centre[0]) > .15:
            j = 0 if centre[0] < 0 else 1
            way = p[f"Hand{j}"] - p[f"Fore{j}"] if long else p[f"Fore{j}"] - p[f"Arm{j}"]
            way = way / np.linalg.norm(way)
            out = centre - q
            out = out - (out @ way)[:, None] * way
            hem(part, loop, out / np.linalg.norm(out, axis=1, keepdims=True) * .7, -way)
        else:
            out = (centre - q) * (1, 1, 0)
            hem(part, loop, out / np.linalg.norm(out, axis=1, keepdims=True) * .7, np.array([0, 0, 1.]))
    return collar


# What he is held against to see what his clothes cover: the poses they were draped in with their shapes, and the ends of what his joints do.
REACHES = [(dict(), {}), (garment.POSES["stand"], {}), (garment.POSES["run"], dict(ShirtRunL=1, ShortsRunL=1)), (garment.POSES["up"], dict(ShirtUpL=1, ShirtUpR=1)), (garment.POSES["crouch"], dict(ShirtBow=1, ShortsBow=1)),
           (dict(Arm0=(-85, 0, 0), Arm1=(60, 0, 0), Fore0=(110, 0, 0), Fore1=(20, 0, 0), Thigh0=(-30, 0, 0), Leg0=(-110, 0, 0), Thigh1=(85, 0, 0), Leg1=(-10, 0, 0)), dict(ShirtRunR=1, ShortsRunR=1)),
           (dict(Arm0=(0, 80, 0), Arm1=(0, -80, 0), Fore0=(0, 0, 0), Fore1=(130, 0, 0), Thigh0=(20, 35, 0), Thigh1=(20, -35, 0), Leg0=(-120, 0, 0), Leg1=(-60, 0, 0)), {})]


def forearms(part, number):
    """Which faces of his skin lie below the elbows, and which on the upper arms."""
    p, flat = stand(number)[1], np.array([f[:4] for f in part.faces])
    middle = part.v[flat].mean(1)
    past = np.where(middle[:, 0] < 0, sculpt.along(middle, p["Fore0"], p["Hand0"]), sculpt.along(middle, p["Fore1"], p["Hand1"]))
    # The second sheet tells an arm from a leg.
    arm = np.array([.25 < q[0][0] < .75 for q in part.sheet])
    return arm & (past > -.02), arm & (past <= -.02)


def sleeved(part, p):
    """Which faces of an arm lie in the upper half of a short sleeve."""
    middle = np.array([part.v[list(f)].mean(0) for f in part.faces])
    out = np.zeros(len(middle), bool)
    for j, side in enumerate((-1, 1)):
        far = sculpt.along(middle, p[f"Arm{j}"], p[f"Fore{j}"]) / np.linalg.norm(p[f"Fore{j}"] - p[f"Arm{j}"])
        out |= (middle[:, 0] * side > 0) & (np.abs(middle[:, 0]) > .1) & (middle[:, 2] > 1) & (far < .45)
    return out


def seen(bare, over, p, whole=None):
    """His skin without what cloth, gloves and boots cover in every one of these poses. What shows in a single one of them stays, and a row of faces around it."""
    from mathutils.bvhtree import BVHTree
    hidden = np.ones(len(bare.faces), bool)
    flat = np.array([f[:4] for f in bare.faces])
    for pose, much in REACHES:
        turn = sculpt.bent(p, **pose)
        v = sculpt.posed(bare.v, bare.w, p, turn)[0]
        x, faces, count = [], [], 0
        for q in over:
            x.append(sculpt.posed(q.v + sum((q.moves[k] * a for k, a in much.items() if k in q.moves), np.zeros_like(q.v)), q.w, p, turn)[0])
            faces += [tuple(i + count for i in f) for f in q.faces]
            count += len(q.v)
        tree = BVHTree.FromPolygons(np.concatenate(x).tolist(), faces)
        middle, out = v[flat].mean(1), np.cross(v[flat[:, 2]] - v[flat[:, 0]], v[flat[:, 3]] - v[flat[:, 1]])
        out /= np.maximum(np.linalg.norm(out, axis=1, keepdims=True), 1e-12)
        for i in np.where(hidden)[0]:
            hidden[i] = tree.ray_cast((middle[i] - out[i] * .004).tolist(), out[i].tolist(), .09)[0] is not None
    for _ in range(2):
        shown = np.zeros(len(bare.v), bool)
        shown[np.unique(flat[~hidden])] = True
        hidden &= ~shown[flat].any(1)
    if whole is not None:
        hidden = (hidden | whole[1]) & ~whole[0]
    keep = np.where(~hidden)[0]
    print(f"  skin: {len(keep)} of {len(hidden)} faces show in some pose", flush=True)
    return compact(Part(bare.slot, bare.v, [bare.faces[i] for i in keep], [bare.uv[i] for i in keep], [bare.sheet[i] for i in keep], bare.w))


def reaching(part, number):
    """The lower half of long sleeves. A drape hangs well from the shoulders, but around an elbow and a forearm it crumples, and smoothing it for the game draws its end in by a hand's breadth.
    So from the middle of the upper arm on the sleeve is a tube that lies a finger's width over his own arm, goes along with its bones and ends in a straight cuff at the wrist."""
    skin_, p = stand(number)
    weights, at = sculpt.weights(), rig.BONES.index
    arms = ("Arm", "Biceps", "Elbow", "Fore", "Twist")
    for j in (0, 1):
        a, b, c = p[f"Arm{j}"], p[f"Fore{j}"], p[f"Hand{j}"]
        upper, lower = np.linalg.norm(b - a), np.linalg.norm(c - b)
        ways = (b - a) / upper, (c - b) / lower

        def middle(s):
            """The middle of the arm so many metres from the shoulder, round the elbow and not over a corner, and the way it goes there."""
            on = ramp(-.05, .05, s - upper)[:, None]
            way = ways[0] * (1 - on) + ways[1] * on
            first, second = a + ways[0] * s[:, None], b + ways[1] * (s - upper)[:, None]
            return first * (1 - on) + second * on, way / np.linalg.norm(way, axis=1, keepdims=True)

        def seat(x):
            """How far along the arm points lie, how far from its middle and in which direction around it."""
            s = np.where(sculpt.along(x, b, c) > 0, upper + sculpt.along(x, b, c), np.minimum(sculpt.along(x, a, b), upper))
            m, way = middle(s)
            aside = x - m
            aside = aside - (aside * way).sum(1)[:, None] * way
            ahead = np.cross(way, (0, 0, 1.))
            ahead /= np.linalg.norm(ahead, axis=1, keepdims=True)
            up = np.cross(ahead, way)
            return s, np.linalg.norm(aside, axis=1), np.arctan2((aside * up).sum(1), (aside * ahead).sum(1))

        # His arm as a table: how thick it is by centimetres along it and by twelfths of a turn, smoothed as cloth would lie over it.
        own = np.where(weights[:, [at(n + str(j)) for n in (*arms, "Hand")]].sum(1) > .6)[0]
        s, far, turn = seat(skin_[own])
        own, far, turn, s = own[s < upper + lower + .015], far[s < upper + lower + .015], turn[s < upper + lower + .015], s[s < upper + lower + .015]
        rows, cols = np.arange(.10, min(upper + lower + .02, s.max() - .005), .01), np.arange(24) * np.pi / 12 - np.pi
        thick = np.zeros((len(rows), len(cols)))
        for r, q in enumerate(rows):
            near = np.argsort(np.abs(s - q))[:60]
            for k, angle in enumerate(cols):
                share = np.exp(-(np.angle(np.exp(1j * (turn[near] - angle))) / .30) ** 2) + 1e-9
                thick[r, k] = (far[near] * share).sum() / share.sum()
        for _ in range(5):
            thick[1:-1] = (thick[:-2] + 2 * thick[1:-1] + thick[2:]) / 4
            thick = (np.roll(thick, 1, 1) + 2 * thick + np.roll(thick, -1, 1)) / 4

        def around(s, turn, clear):
            """Points on the sleeve, so far along the arm and in such a direction from its middle."""
            r, k = np.clip((s - rows[0]) / .01, 0, len(rows) - 1.001), ((turn + np.pi) % (2 * np.pi)) / (np.pi / 12)
            i, n, fr, fk = r.astype(int), k.astype(int) % 24, r % 1, k % 1
            arm = (thick[i, n] * (1 - fk) + thick[i, (n + 1) % 24] * fk) * (1 - fr) + (thick[i + 1, n] * (1 - fk) + thick[i + 1, (n + 1) % 24] * fk) * fr
            m, way = middle(s)
            ahead = np.cross(way, (0, 0, 1.))
            ahead /= np.linalg.norm(ahead, axis=1, keepdims=True)
            return m + (arm + clear)[:, None] * (ahead * np.cos(turn)[:, None] + np.cross(ahead, way) * np.sin(turn)[:, None])

        # The drape goes over into the tube on the upper arm, and is cut off straight above the elbow.
        ends, last = .215, upper + lower - .010
        mine = np.where((part.w[:, [at(n + str(j)) for n in (*arms, "Hand")]].sum(1) > .5) & (np.sign(part.v[:, 0]) == (-1, 1)[j]))[0]
        s, far, turn = seat(part.v[mine])
        share = ramp(.10, .20, s)[:, None]
        part.v[mine] = part.v[mine] * (1 - share) + around(s, turn, .013) * share
        for moved in part.moves.values():
            moved[mine] *= 1 - share
        part.w[mine] = part.w[mine] * (1 - share) + nearest(part.v[mine], skin_[own], weights[own], 6) * share
        field = np.ones(len(part.v))
        field[mine] = ends - s
        part = trimmed(part, field)

        # From there on even rings lead round the elbow to a straight cuff.
        centre = middle(np.array([ends]))[0][0]
        loop = min(rims(part.faces), key=lambda q: np.linalg.norm(part.v[q].mean(0) - centre))
        _, _, first = seat(part.v[loop])
        first = np.unwrap(first)
        even = first[0] + np.arange(len(loop)) * 2 * np.pi / len(loop) * np.sign(first[-1] - first[0])
        steps = np.linspace(ends, last, round((last - ends) / .013) + 1)[1:]
        rings = [around(np.full(len(loop), q), first + (even - first) * min((k + 1) / 5, 1), np.interp(q, (ends, upper, upper + .10, last), (.013, .012, .011, .009))) for k, q in enumerate(steps)]
        edges = {(f[i], f[i - 1]): (q[i], q[i - 1]) for f, q in zip(part.faces, part.uv) for i in range(len(f))}
        edges |= {(b_, a_): (y, x) for (a_, b_), (x, y) in edges.items()}
        old, new = len(part.uv), len(part.v)
        border(part, loop, rings, lambda k, i: (last - ([ends, *steps][k]), -1.))
        # On the sheet they go on below the drape, as far as there is a sleeve on it.
        for k in range(len(rings)):
            for i in range(len(loop)):
                here, there = edges[loop[i], loop[(i + 1) % len(loop)]]
                low = lambda q, k: (q[0], q[1] + (.02 - q[1]) * k / len(rings))
                part.uv[old + k * len(loop) + i] = [low(there, k), low(here, k), low(here, k + 1), low(there, k + 1)]
        part.w[new:] = nearest(part.v[new:], skin_[own], weights[own], 6)
        for moved in part.moves.values():
            moved[new:] = 0
    return part


@cache
def build(number, fine=True, long=False):
    """Everything about one body, with short sleeves or with long ones: its parts, its joints, the edge of its collar with the way it stands up, and the bare skin under it all."""
    keeper = BODIES[number].get("keeper", False)
    v, p = stand(number)
    p, b, w = dict(p), sculpt.body(), sculpt.weights()
    trunk = [f for f, s in zip(b.faces, b.sets) if s in (sculpt.TORSO, sculpt.HEAD, sculpt.NAPE, 7, 8, sculpt.WAIST)]
    skin_ = v, normals(v, b.faces)
    pool = np.unique(corners(trunk)[0])
    skin_ = skin_[0][pool], skin_[1][pool]
    parts = skin(number, keeper)
    shirt = worn("long" if long else "shirt", number)
    if long:
        shirt = reaching(shirt, number)
    collar = finished(shirt, number, p, skin_, long)
    below = worn("shorts", number)
    for loop in rims(below.faces):
        q = below.v[loop]
        if q[:, 2].mean() < .8 * p["Neck"][2] / kit.NECK:
            away = (q.mean(0) - q) * (1, 1, 0)
            hem(below, loop, away / np.linalg.norm(away, axis=1, keepdims=True) * .7, np.array([0, 0, 1.]))
    # What the shirt covers is drawn in, or it comes through as soon as he leans forward.
    line = .868 * p["Hips"][2] / sculpt.joints()["Hips"][2]
    below.v = below.v - normals(below.v, below.faces) * (.017 * ramp(line + .006, line + .050, below.v[:, 2]))[:, None]
    parts += [shirt, below, socks(number), boots(number)]
    # Under long sleeves his arms stay whole from the elbows to the hands: they go along with the cloth, and a cuff that slips shows a wrist and not a hole.
    # Far up in a short sleeve nobody sees one, and there it would come through where the cloth is tight over a raised arm.
    whole = forearms(parts[0], number) if long else (np.zeros(len(parts[0].faces), bool), sleeved(parts[0], p))
    parts[0] = seen(parts[0], parts[1:], p, whole)
    down = np.array([0, 0, min(q.v[:, 2].min() for q in parts)])
    for q in parts:
        q.v = q.v - down
    ring, up = collar
    return SimpleNamespace(parts=parts, p={k: x - down for k, x in p.items()}, collar=(ring - down, up), skin=(v - down, b.faces, w))


def facing(q, skin_):
    """Which way the skin nearest to each point faces."""
    away = skin_[1][np.argsort(((skin_[0][None] - q[:, None]) ** 2).sum(2), axis=1)[:, :6]].mean(1)
    return away / np.linalg.norm(away, axis=1, keepdims=True)

# How far the middle of an iris stands outwards of the line of sight, in radians: 4 to 5 degrees in people. Without it a man who looks straight ahead seems
# to squint.
KAPPA = .045


def eyes(balls, v, skin):
    """The part of both eyeballs between and just behind the lids. The unwrap holds angles from straight ahead, to the right and up, so that the shader can
    turn the iris. The sheet holds how far a place is above the lower lid and below the upper one, in radians as well, and the red of its colour how far
    along the slit it lies, from the inner corner to the outer: lashes throw a shadow, tears stand on the lower lid, and the inner corner is flesh."""
    from mathutils.bvhtree import BVHTree
    tree = BVHTree.FromPolygons(v.tolist(), skin)
    across = np.array([-.30, -.08, 0, .05, .10, .18, .28, .40, .52, .64, .76, .87, .95, 1, 1.08, 1.30])
    out, faces, uv, lids, shade, facing = [], [], [], [], [], []

    def towards(a, b):
        r = np.hypot(a, b)
        return np.array([a, 0, b]) * (np.sin(r) / r if r else 1) + np.array([0, np.cos(r), 0])
    for centre, radius in balls:
        turn, start, seen = np.sign(centre[0]), len(out), []
        for a in np.arange(-1.2, 1.21, .03):
            clear = []
            for b in np.arange(-.75, .76, .03):
                at = centre + towards(a * turn, b) * radius
                if np.hypot(a, b) < 1.35 and tree.ray_cast((at + (0, .0002, 0)).tolist(), (0, 1, 0), .06)[0] is None:
                    clear.append(b)
            if len(clear) > 1:
                seen.append((a, clear[0], clear[-1]))
        seen = np.array(seen)
        inner, outer = seen[0, 0] - .015, seen[-1, 0] + .015
        s = (seen[:, 0] - inner) / (outer - inner)
        low, up = (np.polyval(np.polyfit(s, seen[:, k], 4), np.clip(across, 0, 1)) for k in (1, 2))
        up = np.maximum(up, low + .02)
        for i, share in enumerate(across):
            a, tall = inner + share * (outer - inner), up[i] - low[i]
            for b in (low[i] - .35, low[i], low[i] + min(.05, .2 * tall), low[i] + .33 * tall, low[i] + .6 * tall, up[i] - min(.10, .25 * tall), up[i], up[i] + .40):
                n = towards(np.clip(a, -1.4, 1.4) * turn, b)
                out.append(centre + n * radius)
                facing.append(n)
                uv.append(((a - KAPPA) * turn / 4 + .5, b / 4 + .5))
                lids.append((b - low[i], up[i] - b))
                shade.append((np.clip(share, 0, 1), 1, 1))
        rows = 8
        for i in range(len(across) - 1):
            for k in range(rows - 1):
                f = [start + i * rows + k, start + (i + 1) * rows + k, start + (i + 1) * rows + k + 1, start + i * rows + k + 1]
                faces.append(tuple(f if turn < 0 else f[::-1]))
    w = np.zeros((len(out), len(rig.BONES)))
    w[:, rig.BONES.index("Head")] = 1
    return Part("Eye", np.array(out), faces, [[uv[i] for i in f] for f in faces], [[lids[i] for i in f] for f in faces], w, np.array(shade), facing=np.array(facing))

def studs(part, p, floor):
    """Twelve moulded studs under each boot."""
    # To the outside of the foot, and ahead of the ankle.
    spots = [(-.020, .004), (.022, .004), (-.018, -.034), (.018, -.034), (-.030, .095), (.036, .088), (-.031, .128), (.036, .122), (-.022, .160), (.022, .152), (.002, .108), (.000, .142)]
    v, w = [part.v], [part.w]
    count = len(part.v)
    for j in (0, 1):
        at, foot, toe = p[f"Foot{j}"], rig.BONES.index(f"Foot{j}"), rig.BONES.index(f"Toe{j}")
        ahead = (p[f"ToeTip{j}"] - at) * (1, 1, 0)
        ahead /= np.linalg.norm(ahead)
        aside = np.array([ahead[1], -ahead[0], 0]) * (1 if j else -1)
        for x, y in spots:
            ring = [(np.cos(a), np.sin(a)) for a in np.arange(6) * np.pi / 3]
            spot = at * (1, 1, 0) + aside * x + ahead * y
            top = [(spot[0] + .0078 * c, spot[1] + .0078 * s, floor + STUD + .004) for c, s in ring]
            tip = [(spot[0] + .0048 * c, spot[1] + .0048 * s, floor) for c, s in ring]
            v.append(np.array(top + tip))
            row = np.zeros((12, len(rig.BONES)))
            row[:, toe if (spot - p[f"Toe{j}"]) @ ahead > 0 else foot] = 1
            w.append(row)
            for i in range(6):
                k = (i + 1) % 6
                part.faces.append((count + i, count + 6 + i, count + 6 + k, count + k))
            part.faces.append(tuple(count + 6 + i for i in reversed(range(6))))
            for f in part.faces[-7:]:
                part.uv.append([(.5, .5)] * len(f))
            count += 12
    part.v, part.w = np.concatenate(v), np.concatenate(w)
    part.sheet = part.uv


def skeleton(p, bones=rig.BONES):
    data = bpy.data.armatures.new("Rig")
    obj = bpy.data.objects.new("Rig", data)
    bpy.context.scene.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode="EDIT")
    end = dict(Hips="Spine", Spine="Ribs", Ribs="Chest", Chest="Neck", Neck="Head", Head="HeadTop")
    for j in (0, 1):
        end.update({f"Clav{j}": f"Arm{j}", f"Arm{j}": f"Fore{j}", f"Biceps{j}": f"Fore{j}", f"Fore{j}": f"Hand{j}", f"Twist{j}": f"Hand{j}", f"Hand{j}": f"Finger{j}2",
                    f"Thigh{j}": f"Leg{j}", f"Quad{j}": f"Leg{j}", f"Leg{j}": f"Foot{j}", f"Calf{j}": f"Foot{j}", f"Foot{j}": f"Toe{j}", f"Toe{j}": f"ToeTip{j}", f"Elbow{j}": f"Hand{j}", f"Knee{j}": f"Foot{j}"})
    for b in bones:
        bone = data.edit_bones.new(b)
        bone.head = Vector(p[b])
        bone.tail = Vector(p[end[b]]) if b in end else bone.head + (Vector((0, .05, -.02)) if b == "Jaw" else Vector(p["tip" + b[-2]] - p["Hand" + b[-2]]) * .3)
        if rig.PARENT.get(b) in bones:
            bone.parent = data.edit_bones[rig.PARENT[b]]
    bpy.ops.object.mode_set(mode="OBJECT")
    return obj


def pose_from(obj, rotation, hips=None):
    """Pose the armature from global rotations relative to the rest pose."""
    placed = {}
    for b in rig.BONES:
        bone = obj.pose.bones[b]
        rest = bone.bone.matrix_local
        parent = rig.PARENT.get(b)
        head = rest.translation
        if parent:
            head = placed[parent] @ (obj.data.bones[parent].matrix_local.inverted() @ rest).translation
        elif hips is not None:
            head = Vector(hips)
        placed[b] = Matrix.Translation(head) @ (Matrix(rotation[b].tolist()).to_4x4() @ rest.to_3x3().to_4x4())
        relative = placed[b] if not parent else placed[parent].inverted() @ placed[b]
        local = rest if not parent else obj.data.bones[parent].matrix_local.inverted() @ rest
        bone.rotation_mode = "QUATERNION"
        bone.matrix_basis = local.inverted() @ relative
    return placed


def crease(mesh, slot, height):
    """The turned edges of the socks and the collar are sharp. Loose cloth must not be: cloth.gdshader moves it along its normals, and two of them
    in one place would tear it open there. height is that of each face on the kit sheet."""
    kit_faces = (slot == SLOTS.index("Socks")) | (slot == SLOTS.index("Shirt")) & (height > kit.COLLAR)
    n = np.empty(len(mesh.polygons) * 3, np.float32)
    mesh.polygons.foreach_get("normal", n)
    n, seen = n.reshape(-1, 3), {}
    sharp = np.zeros(len(mesh.edges), bool)
    for face in np.where(kit_faces)[0]:
        for e in mesh.polygons[face].loop_indices:
            e = mesh.loops[e].edge_index
            if e in seen:
                sharp[e] = n[seen[e]] @ n[face] < .5
            seen[e] = face
    mesh.attributes.new("sharp_edge", "BOOLEAN", "EDGE").data.foreach_set("value", sharp)


def assemble(parts, p, slots, bones=rig.BONES, expressions=()):
    """One mesh with a material slot per piece, skinned to a new armature. Returns both."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.fps = 30
    v = np.concatenate([q.v for q in parts])
    faces, uv, sheet, slot, offset = [], [], [], [], 0
    for q in parts:
        faces += [tuple(i + offset for i in f) for f in q.faces]
        uv += [c for f in q.uv for c in f]
        sheet += [c for f in q.sheet for c in f]
        slot += [slots.index(q.slot)] * len(q.faces)
        offset += len(q.v)
    mesh = bpy.data.meshes.new("Footballer")
    mesh.from_pydata(v.tolist(), [], faces)
    for name, data in (("UVMap", uv), ("Sheet", sheet)):
        mesh.uv_layers.new(name=name).data.foreach_set("uv", np.array(data, float).ravel())
    if any(q.shade is not None for q in parts):
        shade = np.concatenate([np.ones((len(q.v), 3)) if q.shade is None else q.shade for q in parts])
        mesh.color_attributes.new("Shade", "FLOAT_COLOR", "POINT").data.foreach_set("color", np.c_[shade, np.ones(len(shade))].astype(np.float32).ravel())
    for name in slots:
        mesh.materials.append(bpy.data.materials.new(name))
    mesh.polygons.foreach_set("material_index", slot)
    mesh.shade_smooth()
    if "Shirt" in slots:
        crease(mesh, np.array(slot), np.array([np.mean([c[1] for c in f]) for q in parts for f in q.sheet]))
    if any(q.facing is not None for q in parts):
        # Where the direction is zero, that of the surface stays.
        mesh.normals_split_custom_set_from_vertices(np.concatenate([np.zeros_like(q.v) if q.facing is None else q.facing for q in parts]).tolist())
    obj = bpy.data.objects.new("Footballer", mesh)
    scene.collection.objects.link(obj)
    if expressions:
        obj.shape_key_add(name="Basis", from_mix=False)
    for name in expressions:
        key = obj.shape_key_add(name=name, from_mix=False)
        key.data.foreach_set("co", (v + np.concatenate([q.moves.get(name, np.zeros_like(q.v)) for q in parts])).ravel())
        key.value = 0
    groups = {b: obj.vertex_groups.new(name=b) for b in bones}
    offset = 0
    for q in parts:
        w = q.w.copy()
        # Four bones at most hold a point. What the fifth has is taken from all: simply dropping it tears the cloth where the fourth and the fifth change places.
        w = np.maximum(w - np.maximum(np.sort(w, axis=1)[:, -5][:, None], .004) * (w > 0), 0) if w.shape[1] > 4 else w
        w /= w.sum(1, keepdims=True)
        for i, b in zip(*np.nonzero(w)):
            groups[rig.BONES[b]].add([int(i) + offset], float(w[i, b]), "REPLACE")
        offset += len(q.v)
    arm = skeleton(p, bones)
    obj.parent = arm
    obj.modifiers.new("Armature", "ARMATURE").object = arm
    return obj, arm


def dressed(number, long=False):
    """A body with the T-pose, which tells the game how each of its bones relates to the shared motion data. Returns the armature and the joints."""
    him = build(number, long=long)
    slots = [{"Hand": "Glove"}.get(s, s) if BODIES[number].get("keeper") else s for s in SLOTS]
    for q in him.parts:
        q.slot = slots[SLOTS.index(q.slot)]
    obj, arm = assemble(him.parts, him.p, slots, expressions=SHAPES)
    pose_from(arm, sculpt.tpose(him.p))
    action = bpy.data.actions.new("TPose")
    arm.animation_data_create().action = action
    for b in rig.BONES:
        arm.pose.bones[b].keyframe_insert("rotation_quaternion", frame=0)
    bpy.context.scene.frame_start = bpy.context.scene.frame_end = 0
    return obj, arm, him.p


def export(name, obj):
    """What stands in the scene, for the game."""
    bpy.ops.export_scene.gltf(filepath=str(ROOT / "godot" / "models" / (name + ".glb")), export_format="GLB", export_yup=True, export_apply=False,
                              export_animations=True, export_animation_mode="ACTIONS", export_optimize_animation_size=False, export_force_sampling=False,
                              export_materials="EXPORT", export_image_format="NONE", export_tangents=False, export_vertex_color="ACTIVE", export_influence_nb=4,
                              export_def_bones=False, export_morph=True, export_morph_normal=True, export_try_sparse_sk=True, export_rest_position_armature=True)
    print(name, len(obj.data.vertices), "vertices", len(obj.data.polygons), "faces", flush=True)


if __name__ == "__main__":
    # 3 is the third body with short sleeves, 3L the same with long ones.
    chosen = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for name in chosen or [f"{number}{kind}" for number in range(len(BODIES)) for kind in ("", "L") if kind or number not in (4, 9)]:
        export(f"Body{name}", dressed(int(name.rstrip("L")), name.endswith("L"))[0])
