"""The bare man under every kit: the realistic male of Blender Studio's Human Base Meshes (CC0), with the joints of the game's skeleton, skin weights and builds.

    blender -b --python sculpt.py            reads the bundle that sources.py fetched and writes build/character/bs_male.npz
    blender -b --python sculpt.py -- see     draws him in a few poses to build/character/see.png

Axes are those of the game's models: x to his right, y ahead, z up, in metres, soles at 0. The sculptor marked every part of him, down to the links of the fingers, as a
face set, and joints lie where two such parts meet.
"""
import sys
from functools import cache, cached_property
from pathlib import Path
import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))
import rig
from mesh import normals, ramp

ROOT = Path(__file__).resolve().parents[2]
BUILD = ROOT / "build" / "character"
BUNDLE = ROOT / "build" / "sources" / "blender" / "human_base_meshes_bundle.blend"
FILE = BUILD / "bs_male.npz"
TALL = 1.80
# Face sets of the right half, and of the left. A set is named after what it covers.
TORSO, HEAD, PELVIS, WAIST, NAPE = 1, 17, 18, 19, 22
UPPER, LOWER, HAND, THIGH, SHIN, FOOT, BALL = (21, 20), (12, 11), (9, 10), (24, 23), (15, 16), (14, 13), (25, 26)
# From the knuckles outwards: thumb, index, middle, ring, little finger, each as its three links.
FINGERS = (((80, 81, 82), (76, 77, 78), (72, 73, 74), (68, 69, 70), (64, 65, 66)), ((84, 85, 86), (88, 89, 90), (92, 93, 94), (96, 97, 98), (100, 101, 102)))
NAILS = {83, 79, 75, 71, 67, 87, 91, 95, 99, 103}


def extract():
    """Reads the sculpt at three levels of detail."""
    import bpy
    bpy.ops.wm.read_factory_settings(use_empty=True)
    with bpy.data.libraries.load(str(BUNDLE)) as (_, chosen):
        chosen.objects = ["GEO-body_male_realistic"]
    body = chosen.objects[0]
    bpy.context.scene.collection.objects.link(body)
    detail = next(m for m in body.modifiers if m.type == "MULTIRES")
    out = {}
    for level in (0, 1, 3):
        detail.levels = detail.render_levels = level
        bpy.context.view_layer.update()
        shown = body.evaluated_get(bpy.context.evaluated_depsgraph_get())
        mesh = shown.to_mesh()
        v, uv = np.empty(len(mesh.vertices) * 3, np.float32), np.empty(len(mesh.loops) * 2, np.float32)
        loops, total = np.empty(len(mesh.loops), np.int32), np.empty(len(mesh.polygons), np.int32)
        mesh.vertices.foreach_get("co", v), mesh.uv_layers[0].data.foreach_get("uv", uv)
        mesh.loops.foreach_get("vertex_index", loops), mesh.polygons.foreach_get("loop_total", total)
        # He looks towards -y in the bundle.
        out |= {f"v{level}": v.reshape(-1, 3) * (-1, -1, 1), f"loops{level}": loops, f"tot{level}": total, f"uv{level}": uv.reshape(-1, 2)}
        shown.to_mesh_clear()
    sets = np.empty(len(body.data.polygons), np.int32)
    body.data.attributes[".sculpt_face_set"].data.foreach_get("value", sets)
    BUILD.mkdir(parents=True, exist_ok=True)
    np.savez_compressed(FILE, sets=sets, **out)


class Body:
    """v, faces and per-corner uv of one level, and the face set that each face belongs to. flat holds the corners of all faces in one row."""
    def __init__(self, level):
        data = np.load(FILE)
        base = data["v0"].astype(float)
        self.scale, self.floor = TALL / np.ptp(base[:, 2]), base[:, 2].min()
        self.v = (data[f"v{level}"].astype(float) - (0, 0, self.floor)) * self.scale
        self.flat, self.size = data[f"loops{level}"].astype(int), data[f"tot{level}"].astype(int)
        self.start = np.r_[0, np.cumsum(self.size)]
        self.flat_uv = data[f"uv{level}"].astype(float)
        # Every face of a finer level lies in one of the base, corner by corner in their order.
        corners = data["tot0"]
        self.of = np.arange(len(corners))
        for _ in range(level):
            self.of = np.repeat(self.of, corners if len(self.of) == len(corners) else 4)
        self.sets = data["sets"][self.of]

    @cached_property
    def faces(self):
        return [tuple(q) for q in np.split(self.flat, self.start[1:-1])] if len(set(self.size.tolist())) > 1 else [tuple(q) for q in self.flat.reshape(-1, self.size[0]).tolist()]

    @cached_property
    def uv(self):
        return [self.flat_uv[a:b] for a, b in zip(self.start, self.start[1:])]

    @cached_property
    def middle(self):
        """The middle of each face."""
        return np.add.reduceat(self.v[self.flat], self.start[:-1], 0) / self.size[:, None]

    def points(self, *sets):
        return np.unique(self.flat[np.repeat(np.isin(self.sets, sets), self.size)])

# The sculpt is a man who lifts weights: 112 cm around the chest, 36 around the upper arm, shoulders a third of his height across. A footballer of 1.80 m and 75 kg has 97, 30 and
# 27 %. So the sculpt is made leaner before anything else is done with it, by these shares: see PLAIN.
# His fingers are a tenth too short for his palms, and straight to the tip.
# Measured against ANSUR II and de Leva (1996) at 1.80 m: 36 cm between the balls of the shoulders, where the sculpt cut down like that had 33, forearms of 27 cm
# and not 25, hips at .53 of the height, and a neck of 39 cm around.
ATHLETE = dict(legs=.015, fore=.095, shoulders=.015, chest=-.120, waist=-.105, arms=-.19, thighs=-.055, calves=.020, neck=-.16, hands=-.080, reach=.11, slim=-.07, droop=14.)


@cache
def raw(level=0):
    return Body(level)


@cache
def body(level=0):
    """The footballer, with as many points as a level has."""
    b = Body(level)
    w = weights() if level == 0 else finer(weights(), level)
    b.v = built(ATHLETE, b.v, w, raw_joints())[0]
    b.__dict__.pop("middle", None)
    return b


@cache
def joints():
    """Where the footballer's joints are."""
    return built(ATHLETE, raw().v[:1], weights()[:1], raw_joints())[1]


@cache
def raw_joints():
    """Where the joints of the sculpt are. Loops of points between two parts give elbows, wrists and fingers. Hips, shoulders and spine lie deeper: by the proportions of anatomy
    (the ball of the shoulder a hand's breadth inside the arm, that of the hip at .525 of the height)."""
    b = raw()
    points = {s: set(b.points(s).tolist()) for s in set(b.sets.tolist())}
    ring = lambda a, c: b.v[sorted(points[a] & points[c])]
    middle = lambda a, c: ring(a, c).mean(0)
    p = dict(Spine=np.array([0, .004, 1.075]), Ribs=np.array([0, -.004, 1.200]), Chest=np.array([0, -.014, 1.335]), Neck=np.array([0, .002, 1.532]), Head=np.array([0, .038, 1.655]))
    p["Jaw"], p["HeadTop"] = np.array([0, .056, 1.660]), np.array([0, .04, TALL])
    for j, side in enumerate((-1, 1)):
        p[f"Clav{j}"], p[f"Arm{j}"] = np.array([side * .022, .030, 1.470]), np.array([side * .176, -.008, 1.432])
        elbow, wrist = middle(UPPER[j], LOWER[j]), middle(LOWER[j], HAND[j])
        p[f"Fore{j}"], p[f"Hand{j}"] = elbow, wrist
        p[f"Thigh{j}"], knee, ankle = np.array([side * .094, .020, .945]), middle(THIGH[j], SHIN[j]), middle(SHIN[j], FOOT[j])
        # The joint of the knee is behind the middle of the kneecap, two fingers above the line that the sculptor drew.
        p[f"Leg{j}"] = knee + (p[f"Thigh{j}"] - knee) * (.022 / (p[f"Thigh{j}"] - knee)[2])
        p[f"Foot{j}"] = ankle + (0, .012, .010)
        ball = ring(FOOT[j], BALL[j])
        p[f"Toe{j}"] = ball.mean(0) * (1, 1, 0) + (0, .012, .026)
        for f, links in enumerate(FINGERS[j]):
            web, second, third = middle(links[0], HAND[j]), middle(links[1], links[0]), middle(links[2], links[1])
            if f == 0:
                # The thumb starts at the wrist.
                p[f"Finger{j}0"], p[f"Bend{j}0"] = wrist + (web - wrist) * .52, second
            else:
                # Under the bump that one sees on the back of the hand, 10 cm from the wrist and a finger's breadth behind the web.
                p[f"Finger{j}{f}"], p[f"Bend{j}{f}"] = web + (web - second) * .35, second
            p[f"Last{j}{f}"] = third
        p[f"tip{j}"] = b.v[sorted(points[FINGERS[j][2][2]])].min(0) * (0, 0, 1) + b.v[sorted(points[FINGERS[j][2][2]])].mean(0) * (1, 1, 0)
        toes = b.v[np.unique([i for f, s in zip(b.faces, b.sets) if s in ((46,), (36,))[j] for i in f])]
        p[f"ToeTip{j}"] = np.array([toes[:, 0].mean(), toes[:, 1].max(), .015])
        for a, start, end in (("Biceps", "Arm", "Fore"), ("Twist", "Fore", "Hand"), ("Quad", "Thigh", "Leg"), ("Calf", "Leg", "Foot")):
            p[a + str(j)] = (p[start + str(j)] + p[end + str(j)]) / 2
        p[f"Elbow{j}"], p[f"Knee{j}"] = p[f"Fore{j}"].copy(), p[f"Leg{j}"].copy()
    p["Hips"] = (p["Thigh0"] + p["Thigh1"]) / 2
    return p


def along(v, a, b):
    """How far points are from a on the way to b, in metres."""
    way = (b - a) / np.linalg.norm(b - a)
    return (v - a) @ way


def heat(v, faces, p):
    """Blender's own weights, by the heat that each bone would give to the skin, for the bones that bend him."""
    import bpy
    bpy.ops.wm.read_factory_settings(use_empty=True)
    mesh = bpy.data.meshes.new("man")
    mesh.from_pydata(v.tolist(), [], faces)
    man = bpy.data.objects.new("man", mesh)
    bpy.context.scene.collection.objects.link(man)
    import footballer
    helpers = ("Biceps", "Twist", "Quad", "Calf", "Elbow", "Knee", "Jaw")
    bones = [b for b in rig.BONES if not b.startswith(helpers)]
    arm = footballer.skeleton(p, rig.BONES)
    for bone in arm.data.bones:
        bone.use_deform = bone.name in bones
    bpy.ops.object.select_all(action="DESELECT")
    man.select_set(True)
    arm.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.object.parent_set(type="ARMATURE_AUTO")
    w, column = np.zeros((len(v), len(rig.BONES))), {g.index: rig.BONES.index(g.name) for g in man.vertex_groups if g.name in rig.BONES}
    for i, point in enumerate(mesh.vertices):
        for g in point.groups:
            w[i, column[g.group]] = g.weight
    if (w.sum(1) < 1e-3).mean() > .02:
        raise SystemExit("Blender could not find weights for the body")
    return w


@cache
def weights():
    """Who moves each point of the base mesh, for all bones."""
    kept = BUILD / "weights.npy"
    b, p = raw(), raw_joints()
    if kept.exists():
        return np.load(kept)
    w = heat(b.v, b.faces, p)
    from mesh import nearest
    lost = w.sum(1) < 1e-3
    w[lost] = nearest(b.v[lost], b.v[~lost], w[~lost])
    w /= w.sum(1, keepdims=True)
    at = rig.BONES.index
    pairs = np.unique(np.sort([(f[i], f[i - 1]) for f in b.faces for i in range(len(f))], axis=1), axis=0)

    def even(w, much, rounds):
        a, c = np.r_[pairs[:, 0], pairs[:, 1]], np.r_[pairs[:, 1], pairs[:, 0]]
        count = np.bincount(a, minlength=len(w)).clip(1)[:, None]
        for _ in range(rounds):
            total = np.zeros_like(w)
            np.add.at(total, a, w[c])
            w = w + (total / count - w) * much[:, None] * .5
        return w
    # Shoulders and hips bend over a hand's breadth and not in one line.
    big = np.zeros(len(b.v))
    for j in (0, 1):
        for joint, reach in (("Arm", .13), ("Thigh", .15)):
            big = np.maximum(big, ramp(reach, reach * .4, np.linalg.norm(b.v - p[f"{joint}{j}"], axis=1)))
    w = even(w, big, 8)
    # The head and the neck are firm; the neck takes over between the collar and the jaw.
    z, y = b.v[:, 2], b.v[:, 1]
    skull = np.zeros(len(b.v))
    skull[b.points(HEAD, 2, 3, 4, 5, 7, 8, NAPE)] = 1
    top = skull * ramp(1.545, 1.625, z - .35 * np.minimum(y - .10, 0) * -1)
    w = w * (1 - top[:, None])
    w[:, at("Head")] += top
    for j in (0, 1):
        side = np.sign(b.v[:, 0]) == (-1, 1)[j]
        elbow, knee = along(b.v, p[f"Fore{j}"], p[f"Hand{j}"]), along(b.v, p[f"Leg{j}"], p[f"Foot{j}"])
        elbow = np.where(elbow < 0, -along(b.v, p[f"Fore{j}"], p[f"Arm{j}"]), elbow)
        knee = np.where(knee < 0, -along(b.v, p[f"Leg{j}"], p[f"Thigh{j}"]), knee)
        limb = np.isin(np.arange(len(b.v)), b.points(UPPER[j], LOWER[j], HAND[j]))
        leg = np.isin(np.arange(len(b.v)), b.points(THIGH[j], SHIN[j], FOOT[j], BALL[j])) & side
        for mine, far, before, after, half, twist, low in ((limb, elbow, "Arm", "Fore", "Elbow", "Biceps", "Twist"), (leg, knee, "Thigh", "Leg", "Knee", "Quad", "Calf")):
            reach = .052 if half == "Elbow" else .075
            total = w[:, at(before + str(j))] + w[:, at(after + str(j))]
            # In front of the knee and behind the elbow the skin goes round the joint. Behind the knee and in front of the elbow flesh meets flesh in one crease, with no bone between.
            way = (p[after + str(j)] - p[before + str(j)]) / np.linalg.norm(p[after + str(j)] - p[before + str(j)])
            aside = b.v - p[after + str(j)]
            aside -= (aside @ way)[:, None] * way
            inner = ramp(.0, .045 if half == "Knee" else .028, aside[:, 1] * (-1 if half == "Knee" else 1))
            reach = reach * (1 - .72 * inner)
            up, down = ramp(-.004, -1, far / reach), ramp(.004, 1, far / reach)
            up, down = up + (1 - up - down) * inner * (far < 0), down + (1 - up - down) * inner * (far >= 0)
            turn = np.where(mine, total, 0)
            for name, share in ((before, up), (after, down), (half, 1 - up - down)):
                w[:, at(name + str(j))] = np.where(mine, turn * share, w[:, at(name + str(j))])
            # A limb turns about its length bit by bit from its root to its end.
            whole = np.linalg.norm(p[before + str(j)] - p[after + str(j)])
            root = 1 + far / whole
            share = ramp(.10, .75, root)
            w[:, at(twist + str(j))] += w[:, at(before + str(j))] * share
            w[:, at(before + str(j))] *= 1 - share
            end = "Hand" if half == "Elbow" else "Foot"
            share = ramp(.25, .85, far / np.linalg.norm(p[after + str(j)] - p[end + str(j)])) * (1 if half == "Elbow" else .8)
            w[:, at(low + str(j))] += w[:, at(after + str(j))] * share
            w[:, at(after + str(j))] *= 1 - share
        # Links of a finger bend at their joints alone. Its last link goes with the middle one.
        for f, links in enumerate(FINGERS[j]):
            own = b.points(*links, *[n for n in NAILS if n in set(b.sets.tolist())])
            own = own[np.isin(own, b.points(*links, links[2] + 1))]
            bend = along(b.v[own], p[f"Bend{j}{f}"], p[f"Last{j}{f}"])
            share = ramp(-.006, .006, bend)
            w[own] = 0
            w[own, at(f"Bend{j}{f}")], w[own, at(f"Finger{j}{f}")] = share, 1 - share
            if f:
                # The web between the fingers stays with the palm.
                web = ramp(.012, -.004, along(b.v[own], p[f"Finger{j}{f}"], p[f"Bend{j}{f}"]))
                w[own] *= (1 - web)[:, None]
                w[own, at(f"Hand{j}")] += web
        palm = b.points(HAND[j])
        palm = palm[~np.isin(palm, b.points(*[link for links in FINGERS[j] for link in links]))]
        for f in range(1, 5):
            # Knuckles rise with their fingers.
            near = ramp(.020, .006, np.linalg.norm(b.v[palm] - (p[f"Finger{j}{f}"] * .7 + p[f"Bend{j}{f}"] * .3), axis=1)) * .5
            w[palm] *= (1 - near)[:, None]
            w[palm, at(f"Finger{j}{f}")] += near
    w /= w.sum(1, keepdims=True)
    hand = np.zeros(len(b.v))
    for j in (0, 1):
        hand[b.points(HAND[j], *[link for links in FINGERS[j] for link in links])] = .6
    w = even(w, hand, 2)
    w[w < .004] = 0
    w /= w.sum(1, keepdims=True)
    np.save(kept, w)
    return w


def finer(values, level):
    """Values of the base's points on a finer level: subdivision puts its points in the order corners, edges, faces, and says so by the nearest ones here."""
    from mesh import nearest
    return nearest(raw(level).v, raw().v, values, 4)


# How a build differs from the sculpt: the whole height in metres, the share by which the legs are longer, and how much wider shoulders, chest and waist, arms, thighs
# and calves are.
PLAIN = dict(tall=TALL, legs=0., fore=0., shoulders=0., chest=0., waist=0., arms=0., thighs=0., calves=0., neck=0., hands=0., reach=0., slim=0., droop=0.)


def built(spec, v, w, p):
    """Points of the sculpt, with their weights, and the joints as those of a man of another build. Bones change their length and what lies around them its width, and
    the weights blend between the two, as when he moves."""
    spec = PLAIN | spec
    size = spec["tall"] / TALL
    q = {k: x.copy() for k, x in p.items()}
    # Longer legs take from the trunk what they give to the height.
    leg = p["Hips"][2]
    longer = 1 + spec["legs"]
    shorter = (TALL - leg * longer) / (TALL - leg)
    wide = 1 + spec["shoulders"]

    def placed(x):
        z = np.where(x[..., 2] < leg, x[..., 2] * longer, leg * longer + (x[..., 2] - leg) * shorter)
        return np.stack((x[..., 0], x[..., 1], z), -1)
    q = {k: placed(x) for k, x in q.items()}
    # The arms hang from the shoulders and keep their length.
    for j, side in enumerate((-1, 1)):
        move = placed(p[f"Arm{j}"]) - p[f"Arm{j}"] + (side * abs(p[f"Arm{j}"][0]) * spec["shoulders"], 0, 0)
        for k in p:
            if k[:3] in ("Arm", "Bic", "For", "Elb", "Twi", "Han", "Fin", "Ben", "Las", "tip") and k.rstrip("01234")[-1:] and (k[-1] == str(j) and k[:3] not in ("Fin", "Ben", "Las") or k[:3] in ("Fin", "Ben", "Las") and k[-2] == str(j)):
                q[k] = p[k] + move
        q[f"Clav{j}"] = placed(p[f"Clav{j}"])
        # A longer forearm takes the hand along.
        far = (p[f"Hand{j}"] - p[f"Fore{j}"]) * spec["fore"]
        q[f"Hand{j}"] = q[f"Hand{j}"] + far
        q[f"Twist{j}"] = q[f"Twist{j}"] + far / 2
        for k in p:
            if k[:3] in ("Fin", "Ben", "Las") and k[-2] == str(j) or k == f"tip{j}":
                q[k] = q[f"Hand{j}"] + (p[k] - p[f"Hand{j}"]) * (1 + spec["hands"])
        # Fingers grow from their knuckles.
        for f in range(1, 5):
            for k, up in ((f"Bend{j}{f}", f"Finger{j}{f}"), (f"Last{j}{f}", f"Bend{j}{f}")):
                q[k] = q[up] + (p[k] - p[up]) * (1 + spec["hands"]) * (1 + spec["reach"])
    girth = dict(Arm="arms", Biceps="arms", Elbow="arms", Fore="arms", Twist="arms", Thigh="thighs", Quad="thighs", Knee="thighs", Leg="calves", Calf="calves", Spine="waist", Ribs="chest", Chest="chest", Hips="waist")
    share = dict(Elbow=.62, Knee=.45, Twist=.29, Hips=.85, Fore=.52)
    ends = dict(Arm="Fore", Biceps="Fore", Elbow="Hand", Fore="Hand", Twist="Hand", Thigh="Leg", Quad="Leg", Knee="Foot", Leg="Foot", Calf="Foot")
    out = np.zeros_like(v)
    for i, bone in enumerate(rig.BONES):
        some = np.where(w[:, i] > 0)[0]
        if not len(some):
            continue
        name, j = (bone[:-1], bone[-1]) if bone[-1].isdigit() and not bone.startswith(("Finger", "Bend")) else (bone, "")
        grow = 1 + spec[girth[name]] * share.get(name, 1) if name in girth else 1
        x = v[some]
        if name in ends:
            a, b, c, d = p[name + j], p[ends[name] + j], q[name + j], q[ends[name] + j]
            way, new = (b - a) / np.linalg.norm(b - a), (d - c) / np.linalg.norm(d - c)
            t = (x - a) @ way
            aside = x - a - t[:, None] * way
            y = c + (t * np.linalg.norm(d - c) / np.linalg.norm(b - a))[:, None] * new + aside * grow
        elif bone.startswith(("Hand", "Finger", "Bend")):
            # The hand as a whole, about the wrist.
            wrist = "Hand" + bone.lstrip("HandFigerB")[0]
            y = q[wrist] + (x - p[wrist]) * (1 + spec["hands"])
            if name.startswith(("Finger", "Bend")) and name[-1] != "0" and (spec["reach"] or spec["slim"] or spec["droop"]):
                y = finger(spec, x, p, q, name)
        elif bone.startswith(("Foot", "Toe")):
            y = x + q[bone] - p[bone]
        else:
            y = placed(x)
            # Wide shoulders already make a wide chest.
            y[:, 0] *= (wide if name in ("Chest", "Clav") else 1 + spec["shoulders"] * .5 if name == "Ribs" else 1) * (1 + (grow - 1) * (.6 if name in ("Chest", "Ribs") else 1))
            middle = p["Ribs"][1] + .035
            y[:, 1] = middle + (y[:, 1] - middle) * grow
            if name in ("Neck", "Head", "Jaw"):
                y = x + q[bone] - p[bone]
            if name == "Neck":
                y[:, :2] = q[bone][:2] + (0, .012) + (y[:, :2] - q[bone][:2] - (0, .012)) * (1 + spec["neck"])
        out[some] += y * w[some, i][:, None]
    return out * size, {k: x * size for k, x in q.items()}


def finger(spec, x, p, q, bone):
    """Points of a finger, or of its two outer links, longer and slimmer from the knuckle on, and with the last joint a little bent, as in every hand at rest."""
    end, size = ("Bend" if bone.startswith("Finger") else "Last") + bone[-2:], 1 + spec["hands"]
    way = (p[end] - p[bone]) / np.linalg.norm(p[end] - p[bone])
    t = (x - p[bone]) @ way
    aside = x - p[bone] - t[:, None] * way
    # The web and the knuckle keep their width.
    slim = spec["slim"] * (ramp(.012, .032, t) if bone.startswith("Finger") else np.ones(len(t)))
    y = q[bone] + (t * size * (1 + spec["reach"]))[:, None] * way + (aside * size) * (1 + slim)[:, None]
    if end.startswith("Last") and spec["droop"]:
        j = int(bone[-2])
        back = np.cross(p[f"Finger{j}2"] - p[f"Hand{j}"], p[f"Finger{j}1"] - p[f"Finger{j}4"])
        back = back * np.sign(back[0]) * (-1, 1)[j]
        hinge = np.cross(back, way)
        hinge /= np.linalg.norm(hinge)
        turn = np.radians(spec["droop"]) * ramp(-.006, .006, (y - q[end]) @ way)
        r = y - q[end]
        c, s = np.cos(turn)[:, None], np.sin(turn)[:, None]
        y = q[end] + r * c + np.cross(hinge, r) * s + hinge * (r @ hinge)[:, None] * (1 - c)
    return y


def tpose(p):
    """Global rotation of every bone from the sculpt to the T-pose of the motion data: arms level with the palms down, elbows bending forward, legs upright, feet ahead."""
    r = rig.tpose(p)
    for j, side in enumerate((-1, 1)):
        fingers = p[f"Bend{j}2"] - p[f"Hand{j}"]
        # From the little finger to the index: ahead when the palm looks down.
        across = p[f"Finger{j}1"] - p[f"Finger{j}4"]
        hand = rig.frame(np.array([side, 0, 0.]), np.array([0, 1., 0])) @ rig.frame(fingers, across).T
        r[f"Hand{j}"] = hand
        for f in range(5):
            r[f"Finger{j}{f}"] = r[f"Bend{j}{f}"] = hand
        # The sculpt spreads his fingers. In the motion data they lie side by side, a few degrees apart.
        for f in range(1, 5):
            link = hand @ (p[f"Bend{j}{f}"] - p[f"Finger{j}{f}"])
            fan = np.arctan2(link[1], link[0] * side) - np.radians((3, 0, -3, -7)[f - 1])
            c, s = np.cos(-fan * side), np.sin(-fan * side)
            r[f"Finger{j}{f}"] = r[f"Bend{j}{f}"] = np.array([[c, -s, 0], [s, c, 0], [0, 0, 1.]]) @ hand
        # The forearm turns half as far as the hand.
        turn = hand @ r[f"Fore{j}"].T
        r[f"Twist{j}"] = halfway(turn, np.array([side, 0, 0.])) @ r[f"Fore{j}"]
        r[f"Elbow{j}"] = halfway(r[f"Fore{j}"] @ r[f"Biceps{j}"].T) @ r[f"Biceps{j}"]
        r[f"Knee{j}"] = halfway(r[f"Leg{j}"] @ r[f"Quad{j}"].T) @ r[f"Quad{j}"]
    return r


def kneed(v, n, fine=False):
    """What one sees of a knee and the sculptor left out: a kneecap with an edge, a hollow on either side of it, the tendon that leads down from it, and the muscles above it, the inner one
    lower. v: points of the sculpt, n: which way each faces. fine: with what is too small for the points of the game's mesh and goes into the relief of the skin."""
    p, out = joints(), np.zeros(len(v))
    for j, side in ((0, -1), (1, 1)):
        # Outwards, and up from the joint, in centimetres.
        x, z = (v[:, 0] - p[f"Leg{j}"][0]) * side * 100, (v[:, 2] - p[f"Leg{j}"][2]) * 100
        bump = lambda a, b, wide, high: np.exp(-((x - a) / wide) ** 2 - ((z - b) / high) ** 2)
        # A kneecap is a rounded triangle with its tip down.
        half = 2.5 * (1 - .32 * ramp(.5, -2.6, z))
        cap = np.hypot(x / half, (z - .9) / 2.9)
        much = (7.0 * ramp(1.45, .70, cap) - 7.0 * bump(-3.8, -.4, 1.3, 2.0) - 6.0 * bump(3.8, -.4, 1.3, 2.0) + 5.0 * bump(0, -3.6, 1.0, 1.8) - 4.0 * bump(-2.6, -3.8, 1.1, 1.4) - 4.0 * bump(2.6, -3.8, 1.1, 1.4)
                - 5.0 * bump(0, 5.2, 2.8, 1.1) + 7.5 * bump(-3.3, 7.4, 1.9, 2.5) + 5.0 * bump(3.4, 9.6, 1.9, 3.0))
        if fine:
            # The edge of the cap, sharper, and the folds of skin above it that never go away.
            much += 1.1 * ramp(1.20, .88, cap) - .7 * ramp(.16, 0, np.abs(cap - 1.18)) * ramp(-3.5, -1.5, z)
            for k, (up, bow) in enumerate(((3.6, .10), (4.5, .07), (2.7, .12), (-2.9, -.09))):
                much -= (.9 - .15 * k) * np.exp(-((z - up + bow * x * x) / .16) ** 2) * ramp(3.0, 1.2, np.abs(x + .3 * (k - 1)))
        out += much / 1000 * ramp(.1, .6, n[:, 1]) * (np.abs(v[:, 0]) < .3) * (v[:, 0] * side > 0) * (np.abs(z) < 16)
    return v + np.array([0, 1., 0]) * out[:, None]


def legs(v, n, fine=False):
    """The legs of somebody who runs for a living, on those of the sculptor, which are as even as a tube: full calves whose inner half reaches lower than the outer one, a waist under the knee and
    a slim tendon above the heel, thighs that narrow towards the knee, and the knees themselves."""
    p, out = joints(), np.zeros_like(v)
    for j, side in ((0, -1), (1, 1)):
        knee, ankle = p[f"Leg{j}"], p[f"Foot{j}"]
        mine = (v[:, 0] * side > 0) & (np.abs(v[:, 0]) < .3) & (v[:, 2] < .80)
        shin = along(v, knee, ankle) / np.linalg.norm(ankle - knee)
        middle = knee + (ankle - knee) * np.clip(shin, 0, 1)[:, None]
        # Behind the shin lies more of the leg than before it. Above the knee the axis is that of the thigh.
        middle = np.where((shin < 0)[:, None], knee + (p[f"Thigh{j}"] - knee) * (-shin * np.linalg.norm(ankle - knee) / np.linalg.norm(p[f"Thigh{j}"] - knee))[:, None], middle) - (0, .015, 0)
        way = (v - middle) * (1, 1, 0)
        way /= np.maximum(np.linalg.norm(way, axis=1, keepdims=True), 1e-6)
        # From the back of the leg, in degrees: outwards above 0.
        angle = np.degrees(np.arctan2(way[:, 0] * side, -way[:, 1]))
        at = lambda a, wide, t, long: np.exp(-((angle - a) / wide) ** 2 - ((shin - t) / long) ** 2)
        band = lambda t, long: np.exp(-((shin - t) / long) ** 2)
        behind = ramp(150, 70, np.abs(angle))
        much = (19 * at(-36, 44, .34, .115) + 15 * at(34, 40, .27, .105) - 6 * at(0, 13, .40, .10) - 7 * band(.055, .055) - 13 * band(.72, .16) * behind - 3 * band(.70, .14) + 3 * at(75, 30, .46, .10)
                + 8 * at(95, 40, -.34, .13) + 6 * at(-95, 40, -.27, .09) - 8 * at(85, 40, -.085, .07) - 6 * at(-90, 35, -.07, .055) - 7 * at(0, 28, -.03, .07) + 4 * at(55, 16, -.07, .10) + 4 * at(-55, 16, -.07, .10))
        out += way * (much / 1000 * mine * ramp(.95, .84, shin))[:, None]
    return kneed(v + out, n, fine)


def halfway(r, axis=None):
    """Half of a rotation, or of its part about an axis."""
    from scipy.spatial.transform import Rotation
    if axis is None:
        return Rotation.from_rotvec(Rotation.from_matrix(r).as_rotvec() * .5).as_matrix()
    q = Rotation.from_matrix(r).as_quat()
    angle = 2 * np.arctan2(q[:3] @ axis, q[3])
    angle = (angle + np.pi) % (2 * np.pi) - np.pi
    return Rotation.from_rotvec(axis * angle * .5).as_matrix()


def posed(v, w, p, turn, move=(0, 0, 0)):
    """The points after each bone has turned by its global rotation (from the sculpt), as the game bends them."""
    at = {}
    for bone in rig.BONES:
        up = rig.PARENT.get(bone)
        at[bone] = p[bone] + move if up is None else at[up] + turn[up] @ (p[bone] - p[up])
    out = np.zeros_like(v)
    for i, bone in enumerate(rig.BONES):
        some = np.where(w[:, i] > 0)[0]
        if len(some):
            out[some] += ((v[some] - p[bone]) @ turn[bone].T + at[bone]) * w[some, i][:, None]
    return out, at


def bent(p, **local):
    """Global rotations of all bones when some of them turn by (x, y, z) degrees against the one they hang from, about the axes of the world as he stands: +x bends forward
    what hangs down backwards, so a thigh comes up with +x and a knee bends with -x. Helpers follow by themselves."""
    from scipy.spatial.transform import Rotation
    turn = {}
    for bone in rig.BONES:
        up = rig.PARENT.get(bone)
        own = Rotation.from_euler("xyz", local.get(bone, (0, 0, 0)), degrees=True).as_matrix()
        turn[bone] = own if up is None else turn[up] @ own
    for j in (0, 1):
        for half, before, after in (("Elbow", "Biceps", "Fore"), ("Knee", "Quad", "Leg")):
            turn[half + str(j)] = halfway(turn[after + str(j)] @ turn[before + str(j)].T) @ turn[before + str(j)]
    return turn


def see():
    """Him in a few poses, in clay."""
    import look
    b, p, w = body(1), joints(), finer(weights(), 1)
    poses = [dict(), dict(Arm0=(0, 60, 0), Arm1=(0, -60, 0), Fore0=(60, 0, 0), Fore1=(90, 0, 0)),
             dict(Thigh0=(70, 0, 0), Leg0=(-100, 0, 0), Thigh1=(-25, 0, 0), Leg1=(-40, 0, 0), Arm0=(-45, 0, 0), Fore0=(80, 0, 0), Arm1=(40, 0, 0), Fore1=(95, 0, 0)),
             dict(Thigh0=(20, 0, 0), Leg0=(-125, 0, 0), Arm1=(0, -140, 0), Fore1=(20, 0, 0)), dict(tpose=1)]
    shapes = [posed(b.v, w, p, tpose(p) if "tpose" in q else bent(p, **q))[0] for q in poses]
    look.clay([[(v, b.faces, (.42, .27, .20))] for v in shapes], BUILD / "see.png", angles=(35,), wide=420)


if __name__ == "__main__":
    if not FILE.exists():
        extract()
    if "see" in sys.argv:
        see()
