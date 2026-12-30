"""What the drapes of garment.py become in the game: the garment as he stands, how far each pose moves it, and pictures of its folds.

    blender -b --python folds.py                 all garments, to build/character/WHICH.npz and godot/textures/folds_WHICH_POSE.png
    blender -b --python folds.py -- shirt        one of them. With "shapes" behind it, the shapes alone

A picture holds the direction of the cloth against the plain mesh of the game (red and green) and how deep a place lies (blue). The game blends the pictures and the
shapes by what arms and legs do, see AthleteCloth.cs.
"""
import sys
from functools import cache
from pathlib import Path
import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import garment, kit, rig, sculpt
from mesh import nearest, normals, ramp, rims, smooth
from sculpt import BUILD

OUT = Path(__file__).resolve().parents[2] / "godot" / "textures"
SIZE = dict(shirt=2048, long=2048, shorts=1024)
POSES = ("stand", "run", "up", "crouch")


def links(v, faces):
    """The edges as pairs of points, and for each point where they lead: the other end, the number of the edge and its length."""
    ends = np.unique(np.sort([(f[i], f[(i + 1) % len(f)]) for f in faces for i in range(len(f))], axis=1), axis=0)
    out = {}
    for k, (a, b) in enumerate(ends.tolist()):
        far = np.linalg.norm(v[a] - v[b])
        out.setdefault(a, []).append((b, k, far)), out.setdefault(b, []).append((a, k, far))
    return ends, out


def seam(v, lead, start, end, off):
    """The edges of the shortest way between two points, where a detour from the line costs more: off is how far each point lies from it, in metres. Steps across the way
    cost most, so that a seam keeps to one column of the mesh."""
    import heapq
    far, back, queue = {start: 0.}, {}, [(0., start)]
    main = (v[end] - v[start]) / np.linalg.norm(v[end] - v[start])
    while queue:
        cost, i = heapq.heappop(queue)
        if i == end:
            break
        if cost > far[i]:
            continue
        for y, k, long in lead[i]:
            more = cost + long * (1 + 30 * (off[i] + off[y]) + 12 * max(0, .7 - abs((v[y] - v[i]) @ main) / long))
            if more < far.get(y, 1e9):
                far[y], back[y] = more, (i, k)
                heapq.heappush(queue, (more, y))
    out = []
    while end != start:
        end, k = back[end]
        out.append(k)
    return out


def cuts(which, v, faces, kind, p):
    """The edges, the numbers of those where the pieces of the pattern are sewn together, and of these the ones down the sides."""
    ends, lead = links(v, faces)
    loops, out, sides = [np.array(loop) for loop in rims(faces)], [], []
    if which == "shorts":
        out += np.where((np.abs(v[ends][:, :, 0]) < 4e-3).all(1))[0].tolist()
        waist = max(loops, key=lambda loop: v[loop][:, 2].mean())
        for j, side in enumerate((-1, 1)):
            hem = next(loop for loop in loops if np.sign(v[loop][:, 0].mean()) == side and v[loop][:, 2].mean() < .8)
            line = np.interp(v[:, 2], (.60, .80, .95, 1.05), (-.012, .004, .024, .030))
            off = np.abs(v[:, 1] - line) + np.where(v[:, 0] * side < .05, 1, 0)
            start, end = waist[np.argmin(off[waist])], hem[np.argmax(v[hem][:, 0] * side - 3 * np.abs(v[hem][:, 1] - line[hem]))]
            sides += seam(v, lead, int(start), int(end), off)
            middle = np.where(np.abs(v[:, 0]) < 4e-3)[0]
            start, end = middle[np.argmin(v[middle, 2])], hem[np.argmin(v[hem][:, 0] * side + 3 * np.abs(v[hem][:, 1] - line[hem]))]
            out += seam(v, lead, int(start), int(end), np.abs(v[:, 1] - np.interp(v[:, 2], (.60, .84), (line[end], v[start, 1]))))
        return ends, np.unique(out + sides), np.unique(sides)
    neck = max((loop for loop in loops if abs(v[loop][:, 0].mean()) < .05), key=lambda loop: v[loop][:, 2].mean())
    hem = min(loops, key=lambda loop: v[loop][:, 2].mean())
    for j, side in enumerate((-1, 1)):
        sleeve, trunk = ({i for f, k in zip(faces, kind) if (k == j + 1) == own for i in f} for own in (True, False))
        hole = np.array(sorted(sleeve & trunk))
        out += [k for k, (a, b) in enumerate(ends.tolist()) if a in sleeve and a in trunk and b in sleeve and b in trunk]
        a, b = p[f"Arm{j}"], p[f"Fore{j}"]
        way = (b - a) / np.linalg.norm(b - a)
        up = np.array([0, 0, 1.]) - way * way[2]
        up /= np.linalg.norm(up)
        down = (v - a) @ way
        aside = v - a - down[:, None] * way
        pit = hole[np.argmin(aside[hole] @ up)]
        # Under the arm to the end of the sleeve, and down the side to the hem.
        cuff = np.array([i for i in next(loop for loop in loops if set(loop.tolist()) <= sleeve)])
        front = np.cross(way, up)
        end = cuff[np.argmin(aside[cuff] @ up + 2 * np.abs(aside[cuff] @ front))]
        inside = np.array([i in sleeve for i in range(len(v))])
        out += seam(v, lead, int(pit), int(end), np.abs(aside @ front) + np.where(aside @ up > 0, 1, 0) + np.where(inside, 0, 9))
        line = np.interp(v[:, 2], (1.10, v[pit, 2]), (.030, v[pit, 1]))
        off = np.abs(v[:, 1] - line) + np.where(v[:, 0] * side < .05, 1, 0) + np.where(np.isin(np.arange(len(v)), list(trunk)), 0, 9)
        end = hem[np.argmin(np.abs(v[hem][:, 1] - .030) + np.where(v[hem][:, 0] * side < 0, 9, 0))]
        sides += seam(v, lead, int(pit), int(end), off)
        # Along the top of the shoulder to the neck.
        top = hole[np.argmax(v[hole, 2] - 2 * np.abs(v[hole, 1] + .004))]
        end = neck[np.argmin(np.abs(v[neck][:, 1] - .012) + np.where(v[neck][:, 0] * side < 0, 9, 0))]
        out += seam(v, lead, int(top), int(end), np.abs(v[:, 1] - .004) + np.where(np.isin(np.arange(len(v)), list(trunk)), 0, 9))
    return ends, np.unique(out + sides), np.unique(sides)


def apart(faces, ends, cut):
    """Numbers the pieces that hang together when the seams are open."""
    number = {tuple(e): k for k, e in enumerate(ends.tolist())}
    closed, near = set(cut.tolist()), {}
    for i, f in enumerate(faces):
        for k in range(len(f)):
            e = number[tuple(sorted((f[k], f[(k + 1) % len(f)])))]
            if e not in closed:
                near.setdefault(e, []).append(i)
    lead = [[] for _ in faces]
    for q in near.values():
        if len(q) == 2:
            lead[q[0]].append(q[1]), lead[q[1]].append(q[0])
    piece, count = np.full(len(faces), -1), 0
    for i in range(len(faces)):
        if piece[i] < 0:
            stack, piece[i] = [i], count
            while stack:
                for y in lead[stack.pop()]:
                    if piece[y] < 0:
                        piece[y] = count
                        stack.append(y)
            count += 1
    return piece


def pattern(which):
    """The garment laid flat: a place on the kit sheet for each corner of its faces, in the order of garment.shirt or garment.shorts. Pieces: 0 the front, 1 the back, 2 and 3
    the sleeves; of the shorts 0 and 1 the front of the left and the right leg, 2 and 3 the back."""
    import bpy
    if which == "shorts":
        v, faces, w, kind = garment.shorts()
        p = sculpt.joints()
    else:
        v, faces, w, kind, p = garment.shirt(which == "long")
    ends, cut, side = cuts(which, v, faces, kind, p)
    raw = apart(faces, ends, cut)
    middle = np.array([v[list(f)].mean(0) for f in faces])
    piece = np.zeros(len(faces), int)
    for k in range(raw.max() + 1):
        mine = raw == k
        x, y = middle[mine][:, 0].mean(), middle[mine][:, 1].mean()
        piece[mine] = (x > 0) + 2 * (y < .02) if which == "shorts" else kind[mine][0] + 1 if kind[mine][0] else int(y < .03)
    if raw.max() != 3:
        raise SystemExit(f"The pattern of the {which} falls into {raw.max() + 1} pieces: {np.bincount(raw)}")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    obj = garment.shape(bpy, "flat", v, faces)
    mesh = obj.data
    number = {tuple(e): k for k, e in enumerate(ends.tolist())}
    closed = set(cut.tolist())
    for edge in mesh.edges:
        edge.use_seam = number[tuple(sorted(edge.vertices[:]))] in closed
    mesh.uv_layers.new(name="Sheet")
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.unwrap(method="ANGLE_BASED", margin=.0)
    bpy.ops.uv.minimize_stretch(iterations=60)
    bpy.ops.object.mode_set(mode="OBJECT")
    flat = np.empty(len(mesh.loops) * 2)
    mesh.uv_layers["Sheet"].data.foreach_get("uv", flat)
    flat, start = flat.reshape(-1, 2), 0
    sheet = []
    for f in faces:
        sheet.append(flat[start:start + len(f)].copy())
        start += len(f)
    for k in range(4):
        mine = np.where(piece == k)[0]
        at = np.concatenate([sheet[i] for i in mine])
        x = np.concatenate([v[list(faces[i])] for i in mine])
        size = sum(np.linalg.norm(cross(v[list(faces[i])])) for i in mine) / sum(abs(crossed(sheet[i])) for i in mine)
        # Where the middle of this piece belongs, as artwork and numbers know it.
        if which == "shorts":
            goal = np.stack(kit.leg(x[:, 0], x[:, 2], k), 1)
            trust = ramp(.17, .03, np.abs(np.abs(x[:, 0]) - .12)) * ramp(.95, .80, x[:, 2]) + 1e-3
        elif k < 2:
            goal = np.stack(kit.torso(x[:, 0], x[:, 2], bool(k)), 1)
            trust = ramp(.11, .03, np.abs(x[:, 0])) * ramp(1.40, 1.32, x[:, 2]) + 1e-4
        else:
            j = k - 2
            a, b = p[f"Arm{j}"], p[f"Fore{j}"]
            down = sculpt.along(x, a, b)
            way = (b - a) / np.linalg.norm(b - a)
            out = x - a - down[:, None] * way
            up = np.array([0, 0, 1.]) - way * way[2]
            up /= np.linalg.norm(up)
            ahead = np.cross(way, up)
            ahead = ahead * np.sign(ahead[1])
            angle = np.arctan2(out @ ahead, out @ up)
            goal = np.stack((.25 + .5 * j + angle * .060 / kit.SPAN * (1 if j else -1), kit.SHOULDER - .075 - down / kit.SPAN / (kit.LONG if which == "long" else 1)), 1)
            trust = ramp(1.2, .4, np.abs(angle)) * ramp(.0, .06, down) + 1e-4
        moved = aligned(at, goal, trust, np.sqrt(size) / (kit.LEGS if which == "shorts" else kit.SPAN))
        n = 0
        for i in mine:
            sheet[i] = moved[n:n + len(faces[i])]
            n += len(faces[i])
    sewn(which, faces, sheet, piece, ends, cut, side)
    return v, faces, w, sheet, piece


# Up to how far from a seam seams_WHICH.png tells the distance, in metres.
REACH = .064


def sewn(which, faces, sheet, piece, ends, cut, side):
    """A picture of the distances to the nearest seam (red), to the seam down the side (green) and to the end of a sleeve, a leg or the shirt (blue)."""
    import cv2
    from PIL import Image
    from scipy.ndimage import distance_transform_edt
    size, metres = SIZE[which], kit.LEGS if which == "shorts" else kit.SPAN
    number = {tuple(e): k for k, e in enumerate(ends.tolist())}
    count = np.zeros(len(ends), int)
    rows = []
    for f, s, k in zip(faces, sheet, piece):
        for i in range(len(f)):
            e = number[tuple(sorted((f[i], f[(i + 1) % len(f)])))]
            count[e] += 1
            rows.append((e, k, s[i], s[(i + 1) % len(f)]))
    cut, side, best = set(cut.tolist()), set(side.tolist()), np.ones((size, size, 3), np.float32)
    whole, filled = 8, np.zeros((size, size), bool)
    dots = lambda q: np.round(np.array(q) * size * whole).astype(np.int32)
    for k in range(4):
        area = np.zeros((size, size), np.uint8)
        for f, s, own in zip(faces, sheet, piece):
            if own == k:
                cv2.fillPoly(area, [dots(s).reshape(-1, 1, 2)], 255, shift=3)
        area = cv2.dilate(area, np.ones((25, 25), np.uint8)) > 0
        area &= ~filled
        filled |= area
        for channel in range(3):
            lines = np.full((size, size), 255, np.uint8)
            for e, own, a, b in rows:
                edge = count[e] == 1
                if own == k and (e in cut if channel == 0 else e in side if channel == 1 else edge):
                    # The neck and the waist are no hems.
                    if channel == 2 and (which == "shorts" and (a[1] + b[1]) / 2 > .20 or which != "shorts" and (a[1] + b[1]) / 2 > .6):
                        continue
                    cv2.line(lines, tuple(dots(a).tolist()), tuple(dots(b).tolist()), 0, 1, cv2.LINE_8, 3)
            if lines.min() == 0:
                far = distance_transform_edt(lines) / size * metres / REACH
                best[..., channel][area] = np.minimum(far, 1)[area]
    small = cv2.resize(best, (size // 2, size // 2), interpolation=cv2.INTER_AREA)[::-1]
    Image.fromarray((np.clip(small, 0, 1) * 255 + .5).astype(np.uint8)).save(OUT / f"seams_{which}.png", optimize=True)


def cross(q):
    """Twice the area of a flat piece in space, as a direction."""
    return sum(np.cross(q[i] - q[0], q[i + 1] - q[0]) for i in range(1, len(q) - 1))


def crossed(s):
    return s[:, 0] @ np.roll(s[:, 1], -1) - np.roll(s[:, 0], -1) @ s[:, 1]

def aligned(at, goal, trust, grow):
    """The flat piece turned, moved and if need be flipped to where it belongs, in its true size."""
    trust = trust / trust.sum()
    best = None
    for flip in (1, -1):
        q = at * (flip, 1)
        a, b = q - trust @ q, goal - trust @ goal
        u, s, vt = np.linalg.svd((a * trust[:, None]).T @ b)
        turn = u @ np.diag((1, np.sign(np.linalg.det(u @ vt)))) @ vt
        put = a @ turn * grow + trust @ goal
        off = trust @ ((put - goal) ** 2).sum(1)
        if best is None or off < best[0]:
            best = (off, put)
    return best[1]


def finer_sheet(sheet, faces, v, levels):
    """The sheet of the finer levels, and their faces."""
    out = [(v, faces, sheet)]
    for _ in range(levels):
        out.append(garment.subdivide(*out[-1]))
    return out


@cache
def undone(which, name):
    """Turns of the bones in a pose."""
    p = sculpt.joints()
    return sculpt.bent(p, **garment.POSES[name])


def sleeved(long, v, faces):
    """Which points of a shirt, as cut or finer, belong to a sleeve. Finer faces follow the order of those they come from."""
    _, first, _, kind, _ = garment.shirt(long)
    size = np.array([len(f) for f in first])
    if len(faces) != len(first):
        each = len(faces) / size.sum()
        assert each == round(each), (len(faces), size.sum())
        kind = np.repeat(np.repeat(kind, size), int(each))
    out = np.zeros(len(v), bool)
    out[np.unique(np.concatenate([np.array(f) for f, k in zip(faces, kind) if k]))] = True
    return out


def carried(which, v, faces, w, p, pose=None):
    """The weights of the cloth: those of the skin below it, evened out so that nothing tears where a limb leaves the trunk."""
    skin, own = sculpt.body(1), sculpt.finer(sculpt.weights(), 1)
    at = rig.BONES.index
    # pose: how he stands under it, if not as the sculpt does.
    under = skin.v if pose is None else sculpt.posed(skin.v, own, p, sculpt.bent(p, **pose))[0]
    if which == "shorts":
        parts = (sculpt.WAIST, sculpt.PELVIS, *sculpt.THIGH)
    else:
        parts = (sculpt.TORSO, sculpt.WAIST, sculpt.PELVIS, *sculpt.THIGH, *sculpt.UPPER) + (tuple(sculpt.LOWER) if which == "long" else ())
    pool = skin.points(*parts)
    out = nearest(v, under[pool], own[pool], 10)
    if which != "shorts":
        # A wide shirt hangs as near to the arm as to the ribs. What is sewn to the trunk goes with the trunk.
        loose = ~sleeved(which == "long", v, faces)
        ribs = skin.points(sculpt.TORSO, sculpt.WAIST, sculpt.PELVIS, *sculpt.THIGH)
        out[loose] = nearest(v[loose], under[ribs], own[ribs], 10)
    for j in (0, 1):
        # Cloth hangs from the thigh and does not know about the knee.
        thigh = at(f"Thigh{j}")
        for bone in ("Quad", "Knee", "Leg", "Calf"):
            out[:, thigh] += out[:, at(bone + str(j))]
            out[:, at(bone + str(j))] = 0
        if which == "shirt":
            for bone in ("Elbow", "Fore", "Twist"):
                out[:, at(f"Biceps{j}")] += out[:, at(bone + str(j))]
                out[:, at(bone + str(j))] = 0
    # The tail of the shirt lies on the thighs and follows them, a little less than the shorts do.
    if which != "shorts":
        for j in (0, 1):
            out[:, at("Hips")] += out[:, at(f"Thigh{j}")] * .12
            out[:, at(f"Thigh{j}")] *= .88
    z = v[:, 2]
    even = ramp(1.06, .96, z) * ramp(.70, .82, z) if which == "shorts" else np.maximum(ramp(1.05, .97, z), ramp(1.22, 1.32, z) * ramp(1.52, 1.42, z) * .7)
    out = smooth(out, faces, 40 if which == "shorts" else 30, even)
    out[out < .003] = 0
    # Four bones at most hold a point.
    fifth = np.sort(out, axis=1)[:, -5][:, None]
    out = np.maximum(out - fifth, 0) + 0.
    return out / out.sum(1, keepdims=True)


def raster(places, values, size, fill):
    """Values at the corners of faces with four of them, four rows for each, as a picture. Its colours go on a little beyond the edge of every piece."""
    from scipy.ndimage import distance_transform_edt
    at, value = np.concatenate(places).reshape(-1, 4, 2) * size, np.concatenate(values).reshape(-1, 4, values[0].shape[1])
    long = np.maximum(np.linalg.norm(at - np.roll(at, 1, 1), axis=2).max(1), np.linalg.norm(at[:, 0] - at[:, 2], axis=1))
    total, count = np.zeros((size * size, value.shape[2])), np.zeros(size * size)
    steps = np.ceil(long * 1.5).astype(int) + 1
    for k in np.unique(np.ceil(np.log2(np.maximum(steps, 2)))).astype(int):
        some = np.where(np.ceil(np.log2(np.maximum(steps, 2))) == k)[0]
        # As many samples in each face as it needs for every point of the picture to get one or more.
        s = (np.arange(2 ** k) + .5) / 2 ** k
        x, y = (q.ravel() for q in np.meshgrid(s, s))
        share = np.stack(((1 - x) * (1 - y), x * (1 - y), x * y, (1 - x) * y))
        for part in np.array_split(some, max(1, len(some) * 4 ** k // 4_000_000)):
            spot = np.einsum("nca,cs->nsa", at[part], share).reshape(-1, 2).astype(int)
            here = np.einsum("nca,cs->nsa", value[part], share).reshape(-1, value.shape[2])
            good = ((spot >= 0) & (spot < size)).all(1)
            pixel = spot[good, 1] * size + spot[good, 0]
            count += np.bincount(pixel, minlength=size * size)
            for c in range(value.shape[2]):
                total[:, c] += np.bincount(pixel, here[good, c], size * size)
    out = (total / np.maximum(count, 1)[:, None]).reshape(size, size, -1)
    far, (i, k) = distance_transform_edt(count.reshape(size, size) == 0, return_indices=True)
    out = out[i, k]
    out[far > 24] = fill
    return out[::-1]

def ironed(v, faces):
    """Without the creases that are finer than a finger is wide. Polyester springs open again and never crumples like paper, which cloth on a computer does wherever it is pushed
    together."""
    edge = np.isin(np.arange(len(v)), [i for loop in rims(faces) for i in loop])
    return smooth(v, faces, 14 if len(v) > 60000 else 2, np.where(edge, .25, .95))


def bake(which, pictures=True):
    """Shapes and pictures of one garment."""
    from PIL import Image
    v0, faces0, w0, sheet0, piece0 = pattern(which)
    p = sculpt.joints()
    names = [n for n in POSES if (BUILD / f"{which}-{n}.npz").exists()]
    first = np.load(BUILD / f"{which}-{names[0]}.npz")
    levels = len(first["sizes"]) - 1
    steps = finer_sheet(sheet0, faces0, v0, levels)
    sizes = [len(s[0]) for s in steps]
    assert sizes == first["sizes"].tolist(), "The cut has changed since it was draped"
    game, mesh_faces, mesh_sheet = len(steps[1][0]), steps[1][1], steps[1][2]
    fine_faces, fine_sheet = steps[-1][1], steps[-1][2]
    shapes, relief = {}, {}
    w = carried(which, first["v"][:game].astype(float), mesh_faces, w0, p, garment.POSES["stand"])
    if which != "shorts":
        # Below the armpit the trunk of the shirt goes with the ribs alone and the sleeve with the arm alone. They hang side by side, and either would be drawn out into points when the arm moves away.
        of = np.repeat(piece0, [len(f) for f in faces0])
        trunk, sleeve = (np.unique([i for f, k in zip(mesh_faces, of) if (k < 2) == own for i in f]) for own in (True, False))
        trunk, sleeve = np.setdiff1d(trunk, sleeve), np.setdiff1d(sleeve, trunk)
        at, keep = rig.BONES.index, np.zeros(len(w))
        keep[trunk] = ramp(1.415, 1.325, first["v"][:game][trunk, 2])
        arms = [at(b + j) for b in ("Arm", "Biceps", "Elbow", "Fore", "Twist", "Hand") for j in "01"]
        given = w[:, arms].sum(1) * keep
        w[:, arms] *= (1 - keep)[:, None]
        low = ramp(1.28, 1.18, first["v"][:game][:, 2])
        w[:, at("Chest")] += given * (1 - low)
        w[:, at("Ribs")] += given * low
        own = np.zeros(len(w))
        own[sleeve] = ramp(1.40, 1.34, first["v"][:game][sleeve, 2])
        rest = np.setdiff1d(np.arange(w.shape[1]), arms)
        given = w[:, rest].sum(1) * own
        w[:, rest] *= (1 - own)[:, None]
        for j, side in enumerate((-1, 1)):
            w[:, at(f"Biceps{j}")] += given * (np.sign(first["v"][:game][:, 0]) == side)
        soft_ = np.zeros(len(w))
        soft_[trunk] = ramp(1.20, 1.28, first["v"][:game][trunk, 2]) * ramp(1.46, 1.40, first["v"][:game][trunk, 2]) * .6
        w = smooth(w, mesh_faces, 6, soft_)
        fifth = np.sort(w, axis=1)[:, -5][:, None]
        w = np.maximum(w - fifth, 0)
        w /= w.sum(1, keepdims=True)
    for name in names:
        fine = ironed(np.load(BUILD / f"{which}-{name}.npz")["v"].astype(float), fine_faces)
        # The mesh of the game takes the broad shape, and the picture the rest.
        broad = smooth(fine, fine_faces, 24 if levels > 2 else 6, np.full(len(fine), .9))[:game]
        shapes[name] = garment.unposed(broad, w, p, undone(which, name))
        relief[name] = (broad, fine)
    np.savez_compressed(BUILD / f"{which}.npz", faces=np.array(mesh_faces), sheet=np.array(mesh_sheet), w=w, piece=np.repeat(piece0, [len(f) for f in faces0]), names=np.array(names),
                        cut=first["cut"], **{"v_" + n: s for n, s in shapes.items()})
    if not pictures:
        return
    piece = np.repeat(np.repeat(piece0, [len(f) for f in faces0]), 4 ** (levels - 1))
    corners = [np.where(piece == k)[0] for k in sorted(set(piece.tolist()))]
    flat = np.array([list(f) for f in fine_faces])
    places = [np.concatenate([fine_sheet[i] for i in c]) for c in corners]
    who = [flat[c].ravel() for c in corners]
    for name, (broad, fine) in relief.items():
        # The plain surface of the game mesh at every fine point: its direction and that of the sheet's axes on it.
        n0 = normals(broad, mesh_faces)
        t0 = tangents(broad, mesh_faces, mesh_sheet)
        n, t = n0, t0
        level = 1
        while level < levels:
            step = steps[level]
            both = garment.subdivide(np.zeros((len(step[0]), 3)), step[1], step[2], False)
            n, t = (carry(a, step[1]) for a in (n, t))
            level += 1
        n /= np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-9)
        own = normals(fine, fine_faces)
        # Deep places see less of the sky: how far a point lies under the mean of its surroundings.
        deep = np.zeros(len(fine))
        near = fine
        for rounds, much in ((6, .55), (30, .45)):
            near = smooth(near, fine_faces, rounds, np.ones(len(fine)))
            deep += much * ((near - fine) * own).sum(1)
        # The sheet's axes differ from piece to piece, so a point on a seam has one for each.
        values = []
        for k, c in enumerate(corners):
            local = piece_axes(broad, mesh_faces, mesh_sheet, piece0, faces0, k)
            tk = local
            for level in range(1, levels):
                tk = carry(tk, steps[level][1])
            tk = tk - n * (tk * n).sum(1, keepdims=True)
            tk /= np.maximum(np.linalg.norm(tk, axis=1, keepdims=True), 1e-9)
            bk = np.cross(n, tk)
            up = np.maximum((own * n).sum(1), .25)
            i = who[k]
            values.append(np.stack(((own * tk).sum(1)[i], (own * bk).sum(1)[i], np.clip(deep[i] * 160, -1, 1)), 1))
        picture = raster(places, values, SIZE[which], (0, 0, 0))
        xy = picture[..., :2] / np.maximum(1, np.linalg.norm(picture[..., :2], axis=2, keepdims=True) / .95)
        out = np.concatenate((xy * .5 + .5, .72 - .28 * picture[..., 2:]), 2)
        Image.fromarray((np.clip(out, 0, 1) * 255 + .5).astype(np.uint8)).save(OUT / f"folds_{which}_{name}.png", optimize=True)
        print("baked", which, name, flush=True)


def carry(values, faces):
    """Values per point on the next finer level."""
    corners = np.array([(f[i], f[(i + 1) % len(f)]) for f in faces for i in range(len(f))])
    edges = np.unique(np.sort(corners, axis=1), axis=0)
    size = np.array([len(f) for f in faces])
    flat = np.concatenate([np.array(f) for f in faces])
    middle = np.zeros((len(faces), values.shape[1]))
    np.add.at(middle, np.repeat(np.arange(len(faces)), size), values[flat])
    return np.concatenate((values, values[edges].mean(1), middle / size[:, None]))


def tangents(v, faces, sheet):
    """Where the sheet goes to the right, on the surface, at each point. All faces have four corners."""
    f, s = np.array(faces), np.array(sheet)
    a, b = v[f[:, 1]] - v[f[:, 0]], v[f[:, 3]] - v[f[:, 0]]
    d, e = s[:, 1] - s[:, 0], s[:, 3] - s[:, 0]
    way = (a * e[:, 1:] - b * d[:, 1:]) * np.sign(d[:, 0] * e[:, 1] - e[:, 0] * d[:, 1])[:, None]
    out = np.stack([np.bincount(f.ravel(), np.repeat(way[:, k], 4), len(v)) for k in range(3)], 1)
    return out / np.maximum(np.linalg.norm(out, axis=1, keepdims=True), 1e-9)

def piece_axes(v, faces, sheet, piece0, faces0, k):
    of = np.repeat(piece0, [len(f) for f in faces0])
    mine = [i for i in range(len(faces)) if of[i] == k]
    return tangents(v, [faces[i] for i in mine], [sheet[i] for i in mine])


if __name__ == "__main__":
    chosen = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for which in [w for w in chosen if w != "shapes"] or [w for w in ("shorts", "shirt", "long") if (BUILD / f"{w}-stand.npz").exists()]:
        bake(which, "shapes" not in chosen)
