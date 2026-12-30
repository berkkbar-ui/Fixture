"""The sculpt's own head under every man's photograph.

The men of the library (heads.py) have good skin and a different face each, but few points: a skull with corners, ears like cut card and a neck like a pipe. The sculpt has a well made
skull, ears, lids, lips and neck, and only one face. So the sculpt's head is laid over the library's once, point by point, which says what place on the sheet each of its points has.
After that it takes the shape of any of these men, as all their sheets are laid out alike, and keeps its own fine forms.
"""
from functools import cache
import numpy as np
import sculpt
from garment import subdivide
from mesh import Part, corners, nearest, normals, ramp, smooth
from sculpt import BUILD, HEAD, NAPE, TORSO

EARS, SOCKETS, MOUTH = (4, 5), (2, 3), (7, 8)
FILE = BUILD / "face.npz"


@cache
def template():
    """The sculpt's head and neck with a hand's breadth of the trunk below the collar: points, faces, which face set each face has, and the numbers of its points on the sculpt."""
    b = sculpt.body(0)
    mid = b.middle
    rim = (b.sets == TORSO) & (np.hypot(mid[:, 0], mid[:, 1] - .015) < .135) & (mid[:, 2] > 1.42)
    chosen = np.where(np.isin(b.sets, (HEAD, NAPE, *EARS)) | rim & (mid[:, 2] < 1.56))[0]
    used = np.unique(np.concatenate([np.array(b.faces[i]) for i in chosen]))
    index = np.full(len(b.v), -1)
    index[used] = np.arange(len(used))
    return b.v[used].copy(), [tuple(int(index[k]) for k in b.faces[i]) for i in chosen], b.sets[chosen], used


def edges_of(faces):
    flat, size = corners(faces)
    start = np.repeat(np.r_[0, np.cumsum(size)[:-1]], size)
    after = flat[start + (np.arange(len(flat)) - start + 1) % np.repeat(size, size)]
    return np.unique(np.sort(np.stack((flat, after), 1), axis=1), axis=0)


def marks():
    """Places that anybody would find on a face, as points of the template: {name: number}."""
    v, faces, sets, used = template()
    b = sculpt.body(0)
    where = {int(k): i for i, k in enumerate(used)}
    shared = lambda a, c: [where[k] for k in np.intersect1d(b.points(*a), b.points(*c)).tolist() if k in where]
    out = {}
    for j, socket in enumerate(SOCKETS):
        ring = np.array(shared((socket,), (HEAD,)))
        x = np.abs(v[ring, 0])
        out |= {f"inner{j}": ring[x.argmin()], f"outer{j}": ring[x.argmax()], f"upper{j}": ring[v[ring, 2].argmax()], f"lower{j}": ring[v[ring, 2].argmin()]}
        ear = np.array([where[k] for k in b.points(EARS[j]).tolist()])
        out |= {f"eartop{j}": ear[v[ear, 2].argmax()], f"earlow{j}": ear[v[ear, 2].argmin()], f"earback{j}": ear[v[ear, 1].argmin()]}
    lips = np.array(shared(MOUTH, (HEAD, NAPE)))
    out |= {"mouth0": lips[v[lips, 0].argmin()], "mouth1": lips[v[lips, 0].argmax()]}
    middle = lips[np.abs(v[lips, 0]) < .004]
    out |= {"lipup": middle[v[middle, 2].argmax()], "liplow": middle[v[middle, 2].argmin()]}
    front = np.where((np.abs(v[:, 0]) < .004) & (v[:, 1] > .08))[0]
    out["nose"] = front[v[front, 1].argmax()]
    low = front[(v[front, 2] < v[out["liplow"], 2] - .015) & (v[front, 2] > v[out["liplow"], 2] - .06)]
    # The point of the chin: where the profile turns from down to back.
    out["chin"] = low[(v[low, 1] - v[low, 2]).argmax()]
    return {k: int(i) for k, i in out.items()}


def registered(target, triangles, goals, rounds=(60, 30, 15, 8, 4, 2, 1, .5)):
    """Lays the template over a head: every point goes to the surface next to it, and its neighbours go along, less and less stiffly. goals: where marks have to be."""
    from mathutils.bvhtree import BVHTree
    from scipy.sparse import coo_matrix, diags
    from scipy.sparse.linalg import spsolve
    v, faces, _, _ = template()
    # As large as he is, and in the same place, by its marks.
    names = [k for k in goals if not k.startswith("ear")]
    own, his = np.array([v[marks()[k]] for k in names]), np.array([goals[k] for k in names])
    a, c = own - own.mean(0), his - his.mean(0)
    grow = np.sqrt((c ** 2).sum() / (a ** 2).sum())
    start = (v - own.mean(0)) * grow + his.mean(0)
    tree = BVHTree.FromPolygons(target.tolist(), triangles)
    away = normals(target, triangles)
    e = edges_of(faces)
    count = len(v)
    lead = coo_matrix((np.r_[np.ones(len(e)), np.ones(len(e))], (np.r_[e[:, 0], e[:, 1]], np.r_[e[:, 1], e[:, 0]])), (count, count)).tocsr()
    stiff = diags(np.asarray(lead.sum(1)).ravel()) - lead
    x = start.copy()
    held = np.zeros(count)
    aim = np.zeros((count, 3))
    for k in goals:
        held[marks()[k]], aim[marks()[k]] = 40, goals[k]
    ears = np.isin(np.arange(count), [i for f, s in zip(faces, template()[2]) if s in EARS for i in f])
    for much in rounds:
        for _ in range(3):
            n = normals(x, faces)
            close, near = np.zeros((count, 3)), np.zeros(count)
            for i in range(count):
                at, way, face, far = tree.find_nearest(x[i].tolist(), .03)
                if at is None:
                    continue
                way = away[list(triangles[face])].mean(0)
                if way @ n[i] > .5:
                    close[i], near[i] = at, 1 if far < .012 else .2
            # Ears are too different to be laid over each other: they go along with the skull and their marks.
            near[ears] *= .05
            w = near + held
            left = diags(w) + stiff * much
            right = close * near[:, None] + aim * held[:, None] + (stiff * much) @ start
            x = np.stack([spsolve(left.tocsc(), right[:, k]) for k in range(3)], 1)
    return x, start


def laid(face, goals, number):
    """Once and for all: the place on the sheet of every point of the template, its shape on the man it was laid over, and what it has that he has not."""
    x, start = registered(face.v, face.faces, goals)
    from mathutils.bvhtree import BVHTree
    tree = BVHTree.FromPolygons(face.v.tolist(), face.faces)
    v, faces, sets, _ = template()
    places = {}
    for i, q in enumerate(x):
        at, _, f, _ = tree.find_nearest(q.tolist())
        places[i] = (f, shares(np.array(at), face.v[list(face.faces[f])]))
    # The photograph is cut open from the hairline over the crown and down the back of the head, so a point there has two places: that of the half on which its face lies. His left (+x) is the left of the sheet.
    uv = []
    for f in faces:
        side = np.sign(x[list(f)][:, 0].mean())
        row = []
        for i in f:
            g, share = places[i]
            at = np.array(face.uv[g])[:len(share)].T @ share
            if (x[i, 1] < .02 or at[1] > .84) and (at[0] - .5) * side > 0:
                at[0] = 1 - at[0]
            row.append(at)
        uv.append(np.array(row))
    np.savez_compressed(FILE, x=x, start=start, uv=np.array(uv, object), number=number)
    return x, start, uv


def shares(p, q):
    """How much each corner of a triangle has of a point in it."""
    a, b, c = q[:3]
    m = np.stack((a - c, b - c), 1)
    s, t = np.linalg.lstsq(m, p - c, rcond=None)[0]
    out = np.clip([s, t, 1 - s - t], 0, 1)
    return out / out.sum()


def sampled(face, values, at):
    """Values of the points of a man at places of the sheet."""
    from scipy.interpolate import LinearNDInterpolator, NearestNDInterpolator
    place = np.array([c for q in face.uv for c in q])
    who = np.array([i for f in face.faces for i in f])
    place, first = np.unique(np.round(place, 6), axis=0, return_index=True)
    value = values[who[first]]
    out = LinearNDInterpolator(place, value)(at)
    lost = np.isnan(out[:, 0])
    if lost.any():
        out[lost] = NearestNDInterpolator(place, value)(at[lost])
    return out
