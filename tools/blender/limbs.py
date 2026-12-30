"""The bare skin of arms, hands and knees: its place on one sheet, and what the sculptor cut into it as pictures.

    blender -b --python limbs.py        writes build/character/limbs.npz and godot/textures/limbs.png and limbs_relief.png

limbs.png: red how light a place is and green how red, both half as large as they are; blue the pale skin of palms; alpha the nails. The colour itself is that of his face,
see skin.gdshader. limbs_relief.png: the direction of the surface in red and green, how deep it lies in blue.
"""
import sys
from functools import cache
from pathlib import Path
import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import sculpt
from mesh import normals, ramp, smooth
from sculpt import BUILD, FINGERS, HAND, LOWER, NAILS, SHIN, THIGH, UPPER

OUT = Path(__file__).resolve().parents[2] / "godot" / "textures"
SIZE = 2048
FILE = BUILD / "limbs.npz"
# How much more room than its size a part gets: hands are looked at from close by.
ROOM = dict(hand=1.7, arm=1.0, leg=.85)


def region(level):
    """The faces of the right half that can be seen: from the middle of the upper arm to the fingertips, and around the knee."""
    b = sculpt.body(level)
    p = sculpt.joints()
    links = [n for f in FINGERS[1] for n in f] + [n for n in NAILS if n > 83]
    kind = np.zeros(len(b.faces), int)
    middle = b.middle
    down = sculpt.along(middle, p["Arm1"], p["Fore1"])
    kind[np.isin(b.sets, (HAND[1], *links))] = 1
    kind[(b.sets == LOWER[1]) | (b.sets == UPPER[1]) & (down > .11)] = 2
    kind[(np.isin(b.sets, (THIGH[1], SHIN[1]))) & (middle[:, 2] > .40) & (middle[:, 2] < .72)] = 3
    return b, kind


def islands(b, faces):
    """Groups of faces that hang together on the sculptor's own sheets."""
    parent = {}

    def root(a):
        while parent.setdefault(a, a) != a:
            parent[a] = a = parent[parent[a]]
        return a
    key = lambda i, k: (b.faces[i][k], *np.round(b.uv[i][k], 4).tolist())
    for i in faces:
        first = root(key(i, 0))
        for k in range(1, len(b.faces[i])):
            parent[root(key(i, k))] = first
    out = {}
    for i in faces:
        out.setdefault(root(key(i, 0)), []).append(i)
    return list(out.values())


def packed():
    """For every island of the base its turn, size and place on the new sheet: {base face: (matrix, shift)}."""
    b, kind = region(0)
    groups = [g for g in islands(b, np.where(kind > 0)[0])]
    boxes = []
    for g in groups:
        flat = sum(abs(area(b.uv[i])) for i in g)
        true = sum(np.linalg.norm(sum(np.cross(b.v[b.faces[i][k]] - b.v[b.faces[i][0]], b.v[b.faces[i][k + 1]] - b.v[b.faces[i][0]]) for k in range(1, len(b.faces[i]) - 1))) for i in g)
        name = {1: "hand", 2: "arm", 3: "leg"}[int(np.bincount(kind[g]).argmax())]
        size = np.sqrt(true / flat) * ROOM[name]
        at = np.concatenate([b.uv[i] for i in g]) * size
        # Turned so that it is taller than wide.
        turn = np.eye(2) if np.ptp(at[:, 1]) >= np.ptp(at[:, 0]) else np.array([[0, 1.], [-1, 0]])
        at = at @ turn
        boxes.append((np.ptp(at, 0), at.min(0), size * turn, g))
    # Shelves, the tallest first, as large as they fit.
    low, high = .5, 5.
    for _ in range(30):
        scale = (low + high) / 2
        if shelves(boxes, scale) is None:
            high = scale
        else:
            low = scale
    out = {}
    for (size, start, m, g), corner in zip(boxes, shelves(boxes, low)):
        for i in g:
            out[i] = (m * low, corner - start * low)
    print("limbs:", len(groups), "islands,", round(SIZE * low / 1000 / ROOM["arm"] * ROOM["arm"], 2), "points to a millimetre of arm", flush=True)
    return out


def shelves(boxes, scale, gap=.008):
    order = sorted(range(len(boxes)), key=lambda i: -boxes[i][0][1])
    x, y, tall, out = gap, gap, 0, [None] * len(boxes)
    for i in order:
        w, h = boxes[i][0] * scale
        if x + w + gap > 1:
            x, y, tall = gap, y + tall + gap, 0
        if x + w + gap > 1 or y + h + gap > 1:
            return None
        out[i] = np.array([x, y])
        x, tall = x + w + gap, max(tall, h)
    return out


def area(s):
    return s[:, 0] @ np.roll(s[:, 1], -1) - np.roll(s[:, 0], -1) @ s[:, 1]


def placed(level, where):
    """The visible faces of a level with their places on the new sheet, for the right half: numbers of faces, places of their corners, kinds."""
    b, kind = region(level)
    mine = np.where((kind > 0) & np.isin(b.of, list(where)))[0]
    # Four corners for each: only the base has faces of another kind.
    q = b.flat_uv[(b.start[mine][:, None] + np.arange(4)).ravel()].reshape(-1, 4, 2)
    turn, shift = (np.array([where[i][k] for i in b.of[mine]]) for k in (0, 1))
    return b, mine, np.einsum("nkc,ncd->nkd", q, turn) + shift[:, None], kind[mine]


@cache
def sheet():
    """For the game's mesh, the first finer level: numbers of its visible faces on both sides, the places of their corners, and whether each is of a hand."""
    if not FILE.exists():
        raise SystemExit("Run limbs.py first")
    d = np.load(FILE)
    return d["faces"], d["uv"], d["hand"]


def mirrored(b, mine, uv):
    """The same places for the left half. He is the same on both sides, but for a few millimetres."""
    from scipy.spatial import cKDTree
    middle = b.middle
    far, twin = cKDTree(middle).query(middle[mine] * (-1, 1, 1))
    assert far.max() < 6e-3, far.max()
    places = []
    for i, other, u in zip(mine, twin, uv):
        own, his = b.v[list(b.faces[i])] * (-1, 1, 1), b.v[list(b.faces[other])]
        # The corners run the other way round; which one begins is told by where they lie.
        n = len(own)
        turns = [[(k - m) % n for m in range(n)] for k in range(n)]
        places.append(u[min(turns, key=lambda q: np.linalg.norm(own[q] - his, axis=1).sum())])
    return twin.tolist(), places

def main():
    from PIL import Image
    from folds import raster, tangents
    from scipy.ndimage import gaussian_filter
    where = packed()
    b1, mine1, uv1, kind1 = placed(1, where)
    left, uv_left = mirrored(b1, mine1, uv1)
    np.savez_compressed(FILE, faces=np.r_[mine1, left], uv=np.concatenate((uv1, np.array(uv_left))), hand=np.r_[kind1 == 1, kind1 == 1])
    # The plain surface of the game's mesh and the sculptor's finest, both as pictures.
    v1 = sculpt.legs(b1.v, normals(b1.v, b1.faces))
    n1 = normals(v1, b1.faces)
    quads = lambda b, mine: b.flat[(b.start[mine][:, None] + np.arange(4)).ravel()].reshape(-1, 4)
    t1 = tangents(v1, quads(b1, mine1), uv1)
    layers = lambda b, mine, uv, columns: raster([uv.reshape(-1, 2)], [columns[quads(b, mine).ravel()]], SIZE, np.zeros(columns.shape[1]))
    plain = layers(b1, mine1, uv1, np.c_[n1, t1])
    b3, mine3, uv3, _ = placed(3, where)
    faces3 = quads(b3, mine3)
    b3.v = sculpt.legs(b3.v, normals(b3.v, faces3), fine=True)
    n3 = normals(b3.v, faces3)
    # How deep a place lies: how far the smooth surface is above it, in two sizes.
    used, f = np.unique(faces3, return_inverse=True)
    v, f = b3.v[used], f.reshape(-1, 4)
    near, deep = v, []
    for rounds in (12, 60):
        near = smooth(near, f, rounds, np.ones(len(v)))
        deep.append(((near - v) * n3[used]).sum(1) * 1000)
    p = sculpt.joints()
    whole = np.zeros((len(b3.v), 12))
    whole[:, :3] = n3
    whole[used, 3], whole[used, 4] = deep
    # The back of the hand, the joints, the tips and the nails.
    ahead, across = p["Finger12"] - p["Hand1"], p["Finger11"] - p["Finger14"]
    back = np.cross(ahead, across)
    back /= np.linalg.norm(back)
    if back[0] < 0:
        back = -back
    whole[:, 5] = n3 @ back
    knuckles = [p[f"Finger1{k}"] * .85 + p[f"Bend1{k}"] * .15 for k in range(1, 5)] + [p[f"Bend1{k}"] for k in range(5)] + [p[f"Last1{k}"] for k in range(5)]
    whole[:, 6] = np.maximum.reduce([ramp(.017 if k < 4 else .012, .003, np.linalg.norm(b3.v - q, axis=1) - (.012 if k < 4 else .008)) for k, q in enumerate(knuckles)])
    tips = [b3.v[b3.points(link[2])].mean(0) for link in FINGERS[1]]
    whole[:, 7] = np.maximum.reduce([ramp(.022, .008, np.linalg.norm(b3.v - q, axis=1)) for q in tips])
    nails = np.zeros(len(b3.v))
    nails[b3.points(*[n for n in NAILS if n > 83])] = 1
    whole[:, 8] = nails
    whole[:, 9] = np.isin(np.arange(len(b3.v)), b3.points(HAND[1], *[n for q in FINGERS[1] for n in q], *[n for n in NAILS if n > 83]))
    whole[:, 10] = ramp(.075, .02, np.linalg.norm(b3.v - p["Leg1"] - (0, .045, 0), axis=1))
    whole[:, 11] = ramp(.05, .015, np.linalg.norm(b3.v - p["Fore1"] + (0, .035, 0), axis=1))
    fine = layers(b3, mine3, uv3, whole)
    n, t = plain[..., :3], plain[..., 3:6]
    n = n / np.maximum(np.linalg.norm(n, axis=2, keepdims=True), 1e-6)
    t = t - n * (t * n).sum(2, keepdims=True)
    t /= np.maximum(np.linalg.norm(t, axis=2, keepdims=True), 1e-6)
    bi = np.cross(n, t)
    own = fine[..., :3] / np.maximum(np.linalg.norm(fine[..., :3], axis=2, keepdims=True), 1e-6)
    x, y = (own * t).sum(2), (own * bi).sum(2)
    small, large = fine[..., 3], fine[..., 4]
    # On a leg the hollows beside the kneecap are wide and would look like dirt.
    cavity = np.clip(small * 1.6 + large * .25, -1, 1) * (1 - .6 * np.clip(fine[..., 10], 0, 1))
    relief = np.stack((x * .5 + .5, y * .5 + .5, np.clip(.72 - .28 * cavity, 0, 1)), 2)
    empty = np.abs(fine[..., :3]).sum(2) < 1e-6
    relief[empty] = (.5, .5, .72)
    save(relief, "limbs_relief.png")
    dice = np.random.default_rng(3)
    cloud = lambda s: gaussian_filter(dice.standard_normal((SIZE, SIZE)), s, mode="wrap") * s * 3.5
    dorsal, joint, tip, nail, hand, knee, elbow = (np.clip(fine[..., k], 0, 1) if k != 5 else fine[..., k] for k in range(5, 12))
    palm = ramp(-.05, -.55, dorsal) * hand
    top = ramp(.1, .6, dorsal) * hand
    light = 1 - .10 * np.clip(cavity, 0, 1) + .05 * np.clip(-cavity, 0, 1) + .020 * cloud(5) + .025 * cloud(22) + .03 * cloud(80)
    light *= 1 + .08 * palm - .04 * joint * top - .03 * knee - .06 * elbow + .10 * nail
    red = 1 + .08 * joint * top + .06 * tip + .06 * palm + .06 * knee + .08 * elbow + .06 * nail + .06 * np.clip(cavity, 0, 1) + .03 * cloud(9) + .045 * cloud(34)
    out = np.stack((light * .5, red * .5, np.maximum(palm, .6 * nail), nail), 2)
    out[empty] = (.5, .5, 0, 0)
    save(out, "limbs.png")


def save(a, name):
    from PIL import Image
    Image.fromarray((np.clip(a, 0, 1) * 255 + .5).astype(np.uint8)).save(OUT / name, optimize=True)
    print("painted", name, flush=True)


if __name__ == "__main__":
    main()
