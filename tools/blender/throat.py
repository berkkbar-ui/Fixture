"""The jaw and the neck of a man, on heads that are finished. The jaw: an edge from the ear to the chin with a corner in it, a cheek that goes in above and a neck that goes in below. The neck: the two muscles from behind the ears to the breastbone, the Adam's apple, and the hollows between them. The necks of the sculpt are as smooth as a
column, and a head stands on one like a bust.

    python throat.py GLB...        changes these models of heads in place, once: a mark in the file keeps it from happening twice

heads.py does the same to every head that it writes. Only points and the directions they face change, so faces, pictures and expressions stay as they are.
"""
import json
import struct
import sys
import numpy as np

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
    return much / 1000 * ramp(jaw, jaw - .28, up) * ramp(-.75, -.35, n[:, 1])


def jawed(v, n):
    """Which way each point goes for the edge of the jaw, in metres, in the same places. Every head has the sculpt under its face, so its edge lies within a few millimetres of one line."""
    x, y, z, side = np.abs(v[:, 0]), v[:, 1], v[:, 2], np.sign(v[:, 0])
    # Where the skin turns from his cheek to his neck: how high that is below the mouth, and how far back it rises to the ear.
    turns = (n[:, 0] * side > .15) & (np.abs(n[:, 1] + .45) < .18) & (x > .012) & (y > 1.58) & (y < 1.70)
    low = np.median(y[turns & (z > -.125) & (z < -.09)]) - 1.612
    rises = np.median(z[turns & (z > -.08) & (z < -.045) & (np.abs(y - 1.648 - low) < .012)]) + .060
    line = np.array([(-.150, 1.604), (-.128, 1.601), (-.104, 1.605), (-.070 + rises, 1.622), (-.056 + rises, 1.650), (-.050 + rises, 1.680)]) + (0, low)
    # How far each point is from that line seen from the side: above 0 on the face, below it on the neck.
    q, far, above = np.c_[z, y], np.full(len(v), 9.), np.zeros(len(v))
    for a, b in zip(line, line[1:]):
        way = b - a
        t = np.clip((q - a) @ way / (way @ way), 0, 1)
        off = q - a - t[:, None] * way
        gap = np.linalg.norm(off, axis=1)
        above = np.where(gap < far, np.sign(way[0] * off[:, 1] - way[1] * off[:, 0]), above)
        far = np.minimum(far, gap)
    d = far * above * 1000
    bump = lambda at, wide: np.exp(-((d - at) / wide) ** 2)
    corner = np.exp(-((z - line[3, 0]) / .012) ** 2 - ((y - line[3, 1] - .003) / .013) ** 2)
    # The edge, the neck under it, the cheek over it between the back teeth and the mouth, and the corner below the ear.
    much = 2.0 * bump(2, 8) - 3.6 * bump(-14, 9) + 1.7 * corner - 2.0 * bump(26, 13) * ramp(-.122, -.100, z) * ramp(-.052, -.072, z)
    # From the corner to the chin it gets narrower.
    much = much - x * 1000 * .055 * ramp(-.066, -.115, z) * ramp(-26, -6, d) * ramp(36, 12, d)
    much = much * ramp(1.674, 1.660, y - low) * ramp(.0, .35, n[:, 0] * side) * np.maximum(ramp(.026, .044, x), ramp(1.630, 1.612, y - low) * ramp(.004, .030, x))
    out = np.zeros_like(v)
    # The light that shines through skin in the game softens every edge again.
    out[:, 0] = much * 1.4 / 1000 * side
    # The chin comes forward a little and has a flat front, under a hollow below the lip.
    chin = 1.6 * np.exp(-(x / .018) ** 2 - ((y - low - 1.612) / .010) ** 2) - .6 * np.exp(-(x / .014) ** 2 - ((y - low - 1.6275) / .0045) ** 2)
    out[:, 2] = -chin * 1.3 / 1000 * ramp(.1, .5, -n[:, 2])
    return out


def change(path):
    data = open(path, "rb").read()
    size = struct.unpack("<I", data[12:16])[0]
    model, body = json.loads(data[20:20 + size]), bytearray(data[20 + size + 8:])
    done = model["asset"].setdefault("extras", {})
    if done.get("throat") and done.get("jaw"):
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
        if not done.get("jaw"):
            new = new + jawed(v, n)
        own = n + facing(new, faces) - before
        own /= np.maximum(np.linalg.norm(own, axis=1, keepdims=True), 1e-9)
        body[place:place + new.size * 4] = new.astype("<f4").tobytes()
        body[turn:turn + own.size * 4] = own.astype("<f4").tobytes()
        box = model["accessors"][part["attributes"]["POSITION"]]
        box["min"], box["max"] = new.astype("<f4").min(0).tolist(), new.astype("<f4").max(0).tolist()
    done["throat"] = done["jaw"] = True
    head = json.dumps(model, separators=(",", ":")).encode()
    head += b" " * (-len(head) % 4)
    with open(path, "wb") as f:
        f.write(struct.pack("<III", 0x46546C67, 2, 28 + len(head) + len(body)) + struct.pack("<II", len(head), 0x4E4F534A) + head + struct.pack("<II", len(body), 0x004E4942) + bytes(body))
    return True


if __name__ == "__main__":
    for path in sys.argv[1:]:
        print(path, "changed" if change(path) else "was done before")
