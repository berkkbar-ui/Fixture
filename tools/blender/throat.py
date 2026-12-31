"""The neck of a man, on heads that are finished: the two muscles from behind the ears to the collar bones, the Adam's apple and the hollow under it. Without them a neck is a
column, and a head stands on one like a bust. An edge along the jaw was made here as well once. It gave everybody the same clenched jaw.

    python throat.py GLB...        changes these models of heads in place, once: a mark in the file keeps it from happening twice

heads.py does the same to every head that it writes. Only points and the directions they face change, so faces, pictures and expressions stay as they are.
"""
import json
import struct
import sys
import numpy as np

# How high the top of a head is over the ground on the first body, in metres. What is above that keeps two fifths of it: nobody has a tower of a head, and the tallest goalkeeper stays under 1.95.
CROWN = 1.8185

KINDS = {5121: np.uint8, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}


def ramp(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def facing(v, faces):
    """Which way each point faces, those in one place together."""
    same = np.unique(np.round(v, 5), axis=0, return_inverse=True)[1].ravel()
    n = np.zeros((same.max() + 1, 3))
    flat = np.cross(v[faces[:, 1]] - v[faces[:, 0]], v[faces[:, 2]] - v[faces[:, 0]])
    for k in range(3):
        np.add.at(n, same[faces[:, k]], flat)
    n = n[same]
    return n / np.maximum(np.linalg.norm(n, axis=1, keepdims=True), 1e-12)


def shaped(v, n, neck, head):
    """How far each point goes outwards, in metres. v: points with y up and the face towards -z, n: which way they face, neck and head: the heights of those joints."""
    long = head - neck
    up = (v[:, 1] - neck) / long
    # The middle of the neck leans forward with it.
    rows = np.linspace(-.4, .3, 8)
    mid = [np.median([v[near, 2].min(), v[near, 2].max()]) if (near := np.abs(up - r) < .06).sum() > 6 else np.nan for r in rows]
    known = ~np.isnan(mid)
    lean = np.polyfit(rows[known], np.array(mid)[known], 1)
    back = v[:, 2] - np.polyval(lean, np.clip(up, -.6, .8))
    angle = np.degrees(np.arctan2(np.abs(v[:, 0]), -back))
    bump = lambda a, wide, h, high: np.exp(-((angle - a) / wide) ** 2 - ((up - h) / high) ** 2)
    # The muscle runs from the ear to the notch between the collar bones.
    line = np.interp(up, [-.45, .15, .75], [12, 48, 98])
    along = ramp(-.6, -.3, up) * ramp(.85, .5, up)
    near = lambda off, wide: np.exp(-((angle - line - off) / wide) ** 2) * along
    much = (4.6 * near(0, 11) - 3.0 * near(24, 13) * ramp(.6, .1, up) - 2.8 * near(-21, 10) * ramp(-.3, 0, up)
            + 5.0 * np.exp(-(v[:, 0] / .0085) ** 2 - ((up - .20) / .085) ** 2) * (angle < 60) - 1.6 * np.exp(-(v[:, 0] / .012) ** 2 - ((up - .02) / .07) ** 2) * (angle < 60)
            + 3.0 * bump(140, 26, -.15, .30) + 2.2 * ramp(.05, -.35, up))
    # Not the jaw above it, which reaches lower the further to the front it is, and whose underside faces down.
    jaw = np.interp(angle, [0, 60, 100], [.42, .55, .85])
    # A seventh of it: in low sun the two muscles stood out like cords, as if he strained.
    return .14 * much / 1000 * ramp(jaw, jaw - .28, up) * ramp(-.75, -.35, n[:, 1])


def laid(hair, scalp, away):
    """Points of loose hair nearer to the scalp: each keeps its place on it, and those that stood furthest off come closest to 1 cm."""
    out = np.empty_like(hair)
    for i, p in enumerate(hair):
        # Where on the head it belongs: a few points around the nearest one, or neighbours would jump apart.
        d = ((scalp - p) ** 2).sum(1)
        near = np.argpartition(d, 8)[:8]
        w = 1 / (d[near] + 1e-6)
        base, n = (scalp[near] * w[:, None]).sum(0) / w.sum(), (away[near] * w[:, None]).sum(0)
        n /= np.linalg.norm(n)
        off = (p - base) @ n
        out[i] = p - n * (off - .0015 - .0085 * np.tanh(max(off, 0) / .014))
    return out


def change(path):
    data = open(path, "rb").read()
    size = struct.unpack("<I", data[12:16])[0]
    model, body = json.loads(data[20:20 + size]), bytearray(data[20 + size + 8:])
    done = model["asset"].setdefault("extras", {})
    if done.get("throat") and done.get("crown") and done.get("loose"):
        return False

    def values(i):
        a = model["accessors"][i]
        view, kind, many = model["bufferViews"][a["bufferView"]], KINDS[a["componentType"]], dict(SCALAR=1, VEC2=2, VEC3=3, VEC4=4)[a["type"]]
        assert "byteStride" not in view or view["byteStride"] == many * np.dtype(kind).itemsize
        return np.frombuffer(body, kind, a["count"] * many, view.get("byteOffset", 0) + a.get("byteOffset", 0)).reshape(-1, many).copy(), view.get("byteOffset", 0) + a.get("byteOffset", 0)

    height, nodes = {}, model["nodes"]
    above = {c: i for i, n in enumerate(nodes) for c in n.get("children", [])}
    for i, n in enumerate(nodes):
        at, k = 0, i
        while k is not None:
            at, k = at + nodes[k].get("translation", [0, 0, 0])[1], above.get(k)
        height[n.get("name")] = at
    for part in model["meshes"][0]["primitives"]:
        if model["materials"][part["material"]]["name"] != "Head":
            continue
        (v, place), (n, turn), faces = values(part["attributes"]["POSITION"]), values(part["attributes"]["NORMAL"]), values(part["indices"])[0].reshape(-1, 3)
        before, new = facing(v, faces), v.astype(float)
        if not done.get("throat"):
            new = new + n * shaped(v, n, height["Neck"], height["Head"])[:, None]
        if not done.get("crown"):
            top = v[:, 1].max()
            low = lambda y: np.minimum(0, CROWN + .4 * (top - CROWN) - top) * ramp(top - .085, top - .004, y)
            new[:, 1] += low(v[:, 1])
        own = n + facing(new, faces) - before
        own /= np.maximum(np.linalg.norm(own, axis=1, keepdims=True), 1e-9)
        body[place:place + new.size * 4] = new.astype("<f4").tobytes()
        body[turn:turn + own.size * 4] = own.astype("<f4").tobytes()
        box = model["accessors"][part["attributes"]["POSITION"]]
        box["min"], box["max"] = new.astype("<f4").min(0).tolist(), new.astype("<f4").max(0).tolist()
    if not done.get("loose"):
        # Loose hair was made for the taller skull of the library and stood off this one by up to 28 mm. It lies on it by a finger's breadth at most.
        for part in model["meshes"][0]["primitives"]:
            if model["materials"][part["material"]]["name"] == "Strands":
                v, place = values(part["attributes"]["POSITION"])
                v = laid(v.astype(float), new, own).astype("<f4")
                body[place:place + v.size * 4] = v.tobytes()
                box = model["accessors"][part["attributes"]["POSITION"]]
                box["min"], box["max"] = v.min(0).tolist(), v.max(0).tolist()
    done["throat"] = done["crown"] = done["loose"] = True
    head = json.dumps(model, separators=(",", ":")).encode()
    head += b" " * (-len(head) % 4)
    with open(path, "wb") as f:
        f.write(struct.pack("<III", 0x46546C67, 2, 28 + len(head) + len(body)) + struct.pack("<II", len(head), 0x4E4F534A) + head + struct.pack("<II", len(body), 0x004E4942) + bytes(body))
    return True


if __name__ == "__main__":
    for path in sys.argv[1:]:
        print(path, "changed" if change(path) else "was done before")
