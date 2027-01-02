"""Hands for everyone: one hand with real proportions and joints, posed however it's needed and then skinned in a single piece, so there are soft
webs between the fingers and no seams at the knuckles or the wrist. guns.py makes the first person hands from it, and runner.py the runner's own.

It's made as the left hand with its wrist at the origin: x to the thumb, y to the knuckles, z out of the back. A Hand is then put somewhere by
saying which way its knuckles and its thumb point. Lengths are metres.
"""
import math

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

from kit import finish

FINGERS = (   # the knuckle, the three bones and how thick it is at each end, from the forefinger
    ((.0300, .0880, .0035), (.041, .027, .020), .0142, .0118),
    ((.0095, .0930, .0065), (.045, .030, .021), .0146, .0120),
    ((-.0115, .0890, .0050), (.041, .028, .021), .0140, .0116),
    ((-.0310, .0790, .0000), (.033, .021, .018), .0126, .0104))
THUMB = ((.021, .022, -.011), (.041, .034, .026), .0185, .0138)
WRIST, FLAT = .0290, .84   # how thick the wrist is, and how much flatter than it's wide


def unit(v):
    v = np.asarray(v, float)
    return v / np.linalg.norm(v)


def melt(a, b, k):
    """The nearer of two shapes, run together within k of each other."""
    h = np.maximum(k - np.abs(a - b), 0) / k
    return np.minimum(a, b) - h * h * k * .25


def bone(p, a, b, ra, rb):
    """How far points are from a round bone that gets thinner."""
    a, b = np.asarray(a, float), np.asarray(b, float)
    d = b - a
    t = np.clip(((p - a) @ d) / max(d @ d, 1e-12), 0, 1)
    return np.linalg.norm(p - a - t[..., None] * d, axis=-1) - (ra + (rb - ra) * t)


# ---------- What can be held ----------

def bar(radius, along=(0, 0, 1)):
    along = unit(along)
    return lambda p: np.linalg.norm(p - (p @ along)[..., None] * along, axis=-1) - radius


def globe(radius):
    return lambda p: np.linalg.norm(p, axis=-1) - radius


RAYS = [Vector(v).normalized() for v in ((.57, .61, .55), (-.71, .22, .67), (.12, -.83, .54))]


class Solid:
    """Real models, in metres over `big`, for a hand that's made that much bigger afterwards. Call it with points for how far off it is, which is less than nothing inside."""

    def __init__(self, objs, big=1.0, many=9000):
        verts, tris = [], []
        depsgraph = bpy.context.evaluated_depsgraph_get()
        for o in objs:
            mesh = o.evaluated_get(depsgraph).to_mesh()
            mesh.calc_loop_triangles()
            start = len(verts)
            verts += [(o.matrix_world @ v.co) / big for v in mesh.vertices]
            tris += [[start + i for i in t.vertices] for t in mesh.loop_triangles]
            o.to_mesh_clear()
        self.tree = BVHTree.FromPolygons(verts, tris)
        corners = np.array(verts)[np.array(tris)]
        size = np.linalg.norm(np.cross(corners[:, 1] - corners[:, 0], corners[:, 2] - corners[:, 0]), axis=-1)
        dice = np.random.default_rng(7)
        which = dice.choice(len(tris), many, p=size / size.sum())
        a, b = dice.random((2, many, 1))
        a, b = np.where(a + b > 1, 1 - a, a), np.where(a + b > 1, 1 - b, b)
        c = corners[which]
        self.points = c[:, 0] + a * (c[:, 1] - c[:, 0]) + b * (c[:, 2] - c[:, 0])   # all over it

    def __call__(self, p):
        p = np.asarray(p, float)
        return np.array([self.off(Vector(q)) for q in p.reshape(-1, 3)]).reshape(p.shape[:-1])

    def off(self, q):
        far = self.tree.find_nearest(q)[3]
        return -far if self.holds(q) else far

    def holds(self, q):
        """Whether a point is inside any of its parts, which overlap: a ray from there goes out through more skins than it comes in by. Two rays out of three, as one can slip between two triangles."""
        return sum(self.leaves(q, way) for way in RAYS) >= 2

    def leaves(self, q, way):
        out = 0
        for _ in range(80):
            at, normal, _, _ = self.tree.ray_cast(q, way)
            if at is None:
                break
            out += 1 if normal.dot(way) > 0 else -1
            q = at + way * 1e-5
        return out > 0


def slab(half, centre=(0, 0, 0), round_=.014, lean=0):
    """A rounded box. lean tips its top forwards, in degrees."""
    a = math.radians(lean)
    turn = np.array(((1, 0, 0), (0, math.cos(a), math.sin(a)), (0, -math.sin(a), math.cos(a))))
    half = np.asarray(half, float) - round_

    def far(p):
        q = np.abs((p - np.asarray(centre)) @ turn.T) - half
        return np.linalg.norm(np.maximum(q, 0), axis=-1) + np.minimum(q.max(axis=-1), 0) - round_
    return far


# ---------- The hand ----------

class Hand:
    """knuckles and thumb are the ways those point, and at is where `middle` of the hand goes. Call curl or hold for the fingers, then thumb."""

    def __init__(self, knuckles=(0, 1, 0), thumb=(1, 0, 0), at=(0, 0, 0), middle=(0, 0, 0), left=False, thick=1.0):
        f = unit(knuckles)
        t = unit(np.asarray(thumb, float) - f * np.dot(thumb, f))
        u = np.cross(t, f) * (1 if left else -1)
        self.axes = np.array((t, f, u))    # rows, from the hand's own to the world's
        self.at = np.asarray(at, float) - np.asarray(middle, float) @ self.axes
        self.thick = thick
        self.fingers, self.thumbs, self.fore = [], None, None

    def out(self, p):
        return np.asarray(p, float) @ self.axes + self.at

    def into(self, p):
        return (np.asarray(p, float) - self.at) @ self.axes.T

    def finger(self, i, bends, splay=0):
        (at, longs, ra, rb), angle, p = FINGERS[i], 0, np.array(FINGERS[i][0])
        out, s = [p], math.radians(splay)
        for bend, long in zip(bends, longs):
            angle += math.radians(bend)
            p = p + long * np.array((math.sin(s) * math.cos(angle), math.cos(s) * math.cos(angle), -math.sin(angle)))
            out.append(p)
        return out

    def curl(self, *bends, splay=(0, 0, 0, 0)):
        """Degrees at the three joints, the same for every finger or one set each."""
        sets = bends if isinstance(bends[0], (tuple, list)) else [bends] * 4
        self.fingers = [self.finger(i, b, s) for i, (b, s) in enumerate(zip(sets, splay))]
        return self

    def seat(self, solid, press=.0015, most=.12):
        """Moves the palm along the way it faces until it's against something, a little squashed."""
        way, far = -self.axes[2], 0.0
        home = self.at - way * most
        for step in (.006, .001, .0002):
            while far < most * 2:
                self.at = home + way * (far + step)
                if self.palm(self.into(solid.points), False).min() < -press:
                    break
                far += step
        self.at = home + way * far
        return self

    def close(self, thing, most=(88, 104, 62), least=(-14, 0, 2), squeeze=.0015, splay=(0, 0, 0, 0), only=range(4)):
        """Like hold, for something any shape: each joint closes from open until its bone or what's after it touches."""
        fingers = list(self.fingers) or [None] * 4
        for i in only:
            _, longs, ra, rb = FINGERS[i]
            bends = []
            for j in range(3):
                r = self.thick * (ra + (rb - ra) * (j + 1) / 3) - squeeze
                best = least[j]
                for bend in np.arange(least[j], most[j] + 1, 3):
                    path = self.finger(i, bends + [bend] + [0] * (2 - j), splay[i])
                    a, b = path[j], path[j + 1]
                    if thing(self.out([a + (b - a) * k for k in (.3, .55, .8, 1)])).min() < r:
                        break
                    best = bend
                bends.append(float(best))
            fingers[i] = self.finger(i, bends, splay[i])
        self.fingers = fingers
        return self

    def hold(self, thing, most=(88, 104, 62), least=(-12, 0, 4), squeeze=.0015, splay=(0, 0, 0, 0)):
        """Wraps each finger round something as far as it goes. thing(points) is how far they are from it."""
        self.fingers = []
        for i in range(4):
            _, longs, ra, rb = FINGERS[i]
            bends = []
            for j in range(3):
                r = self.thick * (ra + (rb - ra) * (j + 1) / 3) - squeeze
                for bend in np.arange(most[j], least[j] - 1, -2):
                    path = self.finger(i, bends + [bend] + [0] * (2 - j), splay[i])
                    a, b = path[j], path[j + 1]
                    if thing(self.out([a + (b - a) * k for k in (.25, .5, .75, 1)])).min() >= r:
                        break
                bends.append(float(bend))
            self.fingers.append(self.finger(i, bends, splay[i]))
        return self

    def thumb(self, *through, on=None, world=False, lift=0.0):
        """Towards three places, for its two joints and its tip. on(points), if there is one, is what it lies on."""
        start, longs, ra, rb = THUMB
        p, out = np.array(start), [np.array(start)]
        for j, (goal, long) in enumerate(zip(through, longs)):
            goal = self.into(goal) if world else np.asarray(goal, float)
            r = self.thick * (ra + (rb - ra) * (j + 1) / 3) * .96 + lift
            for _ in range(40):
                q = p + unit(goal - p) * long
                if on is None or j == 0:
                    break
                short = r - float(on(self.out([q]))[0])
                if short < 1e-4:
                    break
                e = 1e-4
                push = np.array([float(on(self.out([q + d]))[0]) - float(on(self.out([q - d]))[0]) for d in np.eye(3) * e])
                goal = q + unit(push + 1e-12) * short
            p = q
            out.append(p)
        self.thumbs = out
        return self

    def arm(self, toward, long, thick=.046):
        """A forearm, which way it goes in the world and how far."""
        self.fore = (unit(self.axes @ np.asarray(toward, float)) * long, thick)
        return self

    def palm(self, p, arm=True):
        """The hand without its fingers and thumb."""
        k = self.thick
        palm = None
        for (at, _, ra, _), side in zip(FINGERS, (.55, .25, -.15, -.5)):
            one = bone(p, (at[0] * .62 + side * .006, .016, 0), at, .0165 * k, ra * 1.10 * k)
            palm = one if palm is None else melt(palm, one, .016)
        palm = melt(palm, bone(p, (-.018, .018, -.008), (-.029, .064, -.005), .0165 * k, .0125 * k), .014)   # the heel of the hand
        flat = p * np.array((1, 1, 1 / FLAT))
        palm = melt(palm, bone(flat, (0, -.022, 0), (0, .016, 0), WRIST * k, WRIST * .96 * k), .020)
        if self.fore and arm:
            end, thick = self.fore
            palm = melt(palm, bone(p, end * .06, end, WRIST * .93 * k, thick), .024)
        return palm

    def far(self, p, arm=True):
        """How far points, in the hand's own space, are from its skin."""
        k, palm = self.thick, self.palm(p, arm)
        r0, r1 = THUMB[2] * k, THUMB[3] * k
        a, b, c, d = self.thumbs
        base = bone(p, a, b, r0 * 1.12, r0 * .93)
        whole = melt(palm, base, .020)
        rest = melt(bone(p, b, c, r0 * .90, r1 * 1.06), bone(p, c, d, r1 * 1.07, r1 * .90), .004)
        thumb = melt(base, rest, .004)
        all_ = melt(whole, rest, .0025)

        parts = []
        for (_, _, ra, rb), (a, b, c, d) in zip(FINGERS, self.fingers):
            ra, rb = ra * k, rb * k
            near = bone(p, a, b, ra, ra * .94)
            tip = melt(bone(p, b, c, ra * .97, rb * 1.06), bone(p, c, d, rb * 1.07, rb * .92), .004)
            parts.append((near, tip))
        # Each finger grows out of the palm, but only creases where it touches the next one or is closed against the palm.
        for near, _ in parts:
            one = melt(palm, near, .011)
            all_ = melt(all_, one, .0022)
        for _, tip in parts:
            all_ = melt(all_, tip, .0022)
        return all_

    def fist(self, p):
        """How far points in the world are from the outer two bones of each finger, for a thumb to lie on."""
        p = self.into(p)
        return np.min([np.minimum(bone(p, b, c, ra, ra), bone(p, c, d, ra, rb)) for (_, _, ra, rb), (a, b, c, d) in zip(FINGERS, self.fingers)], axis=0) - (self.thick - 1) * .013

    def points(self):
        out = [q for f in self.fingers for q in f] + list(self.thumbs) + [np.array((0, -.022, 0))]
        return np.array(out + ([self.fore[0]] if self.fore else []))

    def mesh(self, name="Hand", mat="Skin", fine=.0026, keep=5200):
        """One smooth object. keep is about how many triangles it may have."""
        verts, quads = skin(self.far, self.points().min(0) - .05, self.points().max(0) + .05, fine)
        bm = bmesh.new()
        made = [bm.verts.new(v) for v in self.out(verts)]
        for q in quads:
            bm.faces.new([made[i] for i in q])
        obj = finish(bm, name, mat)
        many = len(quads) * 2
        if many > keep:
            thin = obj.modifiers.new("Thin", "DECIMATE")
            thin.ratio = keep / many
            thin.use_collapse_triangulate = True
        return obj


def skin(far, low, high, fine):
    """Covers a shape in squares, one corner in each little cube its skin goes through, then pulls every corner right on to it."""
    n = np.ceil((high - low) / fine).astype(int) + 1
    axes = [low[i] + np.arange(n[i]) * fine for i in range(3)]
    d = np.empty(n)
    grid = np.stack(np.meshgrid(axes[1], axes[2], indexing="ij"), -1)
    for i, x in enumerate(axes[0]):
        d[i] = far(np.concatenate((np.full(grid.shape[:2] + (1,), x), grid), -1))
    inside = d < 0
    cells = np.zeros(n - 1, int)
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                cells += inside[dx:n[0] - 1 + dx, dy:n[1] - 1 + dy, dz:n[2] - 1 + dz]
    edge = (cells > 0) & (cells < 8)
    number = np.full(edge.shape, -1)
    number[edge] = np.arange(edge.sum())
    verts = low + (np.argwhere(edge) + .5) * fine
    quads = []
    for axis in range(3):
        a = [slice(None)] * 3
        b = [slice(None)] * 3
        a[axis], b[axis] = slice(0, -1), slice(1, None)
        for i, j, k in np.argwhere(inside[tuple(a)] != inside[tuple(b)]):
            at, (u, v) = np.array((i, j, k)), [x for x in range(3) if x != axis]
            ring = []
            for du, dv in ((-1, -1), (0, -1), (0, 0), (-1, 0)):
                c = at.copy()
                c[u] += du
                c[v] += dv
                ring.append(number[tuple(c)])
            quads.append(ring)
    e = fine * .2
    for _ in range(6):
        here = far(verts)
        slope = np.stack([far(verts + s) - far(verts - s) for s in np.eye(3) * e], -1) / (2 * e)
        size = np.maximum((slope ** 2).sum(-1, keepdims=True), .2)
        verts = verts - np.clip(here[:, None] * slope / size, -fine * .5, fine * .5)
    return verts, quads
