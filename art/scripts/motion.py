"""How the runner moves. Everything on the ground is made from where the feet are: while a foot is down it goes back at exactly the speed the
clip is for, so it doesn't slide in the game. BodyMotion.cs blends these and adds what can't be drawn ahead of time: leaning, landing, turning.

The browser version keeps its own copy of the older clips, in editor/models/runner.glb.
"""
import math

from mathutils import Matrix

TAU = 2 * math.pi


def smooth(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


def wave(t, offset=0.0):
    return math.sin(TAU * (t + offset))


def spring(t, bounces=1.5, fade=4.0):
    """0 to 1, going past it a little and settling, like something with weight."""
    t = max(0.0, t)
    return 1 - math.exp(-fade * t) * math.cos(TAU * bounces * t)


def curve(keys, t):
    """A smooth curve through (time, values...), still at both ends."""
    if t <= keys[0][0]:
        return keys[0][1:]
    if t >= keys[-1][0]:
        return keys[-1][1:]
    i = max(k for k in range(len(keys)) if keys[k][0] <= t)
    (t1, *b), (t2, *c) = keys[i], keys[i + 1]
    h, u = t2 - t1, (t - t1) / (t2 - t1)
    out = []
    for j, (x, y) in enumerate(zip(b, c)):
        m1 = 0 if i == 0 else (y - keys[i - 1][j + 1]) / (t2 - keys[i - 1][0]) * h
        m2 = 0 if i + 2 >= len(keys) else (keys[i + 2][j + 1] - x) / (keys[i + 2][0] - t1) * h
        out.append((2 * u**3 - 3 * u**2 + 1) * x + (u**3 - 2 * u**2 + u) * m1 + (3 * u**2 - 2 * u**3) * y + (u**3 - u**2) * m2)
    return out


# ---------- Going along the ground ----------

class Gait:
    """speed in metres a second, time for both steps in seconds, down is the share of it each foot is on the ground.
    swing is where the ball of the foot goes in the air: (share of the swing, metres ahead, metres up, degrees the toes point down)."""

    def __init__(self, speed, time, down, hips, bounce, swing, lean=0, twist=6, roll=3, arms=30, elbow=60, elbow_swing=15, carry=0, land=-12, push=45, ahead=.02, wide=.105, walks=False, sway=0.0, out=12, chest=0, fist=.45, across=0):
        self.speed, self.time, self.down, self.hips, self.bounce, self.swing = speed, time, down, hips, bounce, swing
        self.lean, self.twist, self.roll, self.arms, self.elbow, self.elbow_swing, self.carry = lean, twist, roll, arms, elbow, elbow_swing, carry
        self.land, self.push, self.ahead, self.wide, self.walks, self.sway, self.out, self.chest = land, push, ahead, wide, walks, sway, out, chest
        self.fist, self.across = fist, across
        self.frames = round(time * 30)
        self.step = speed * self.frames / 30 * down   # how far a foot goes back while it's down

    def foot(self, u):
        """Where the ball of a foot is, u of the way through its stride: metres ahead, metres up, and degrees its toes point down."""
        u %= 1
        front, back = self.ahead + self.step / 2, self.ahead - self.step / 2
        if u < self.down:
            s = u / self.down
            heel = self.land * (1 - smooth(s / .3)) if self.land < 0 else 0
            return front - self.step * s, 0.0, heel + self.push * smooth((s - .5) / .5) ** 1.3
        w = (u - self.down) / (1 - self.down)
        pace = -self.speed * self.frames / 30 * (1 - self.down)   # the ground's speed, in metres a swing
        keys = [(0, back, 0, self.push)] + list(self.swing) + [(1, front, 0, self.land)]
        i = min(max(k for k in range(len(keys)) if keys[k][0] <= w), len(keys) - 2)
        (t1, *a), (t2, *b) = keys[i], keys[i + 1]
        h, v = t2 - t1, (w - t1) / (t2 - t1)
        out = []
        for j in range(3):
            m1 = (keys[i + 1][j + 1] - keys[i - 1][j + 1]) / (keys[i + 1][0] - keys[i - 1][0]) if i > 0 else (pace * .55 if j == 0 else (1.6 * self.swing[0][2] / self.swing[0][0] if j == 1 else 60))
            m2 = (keys[i + 2][j + 1] - keys[i][j + 1]) / (keys[i + 2][0] - keys[i][0]) if i + 2 < len(keys) else (pace * .35 if j == 0 else (-.8 * self.swing[-1][2] / (1 - self.swing[-1][0]) if j == 1 else 0))
            out.append((2 * v**3 - 3 * v**2 + 1) * a[j] + (v**3 - 2 * v**2 + v) * m1 * h + (3 * v**2 - 2 * v**3) * b[j] + (v**3 - v**2) * m2 * h)
        return out[0], max(0.0, out[1]), out[2]

    def pose(self, p, t, arms=True):
        mid = self.down / 2                                   # when the left foot is under the body
        weight = math.cos(2 * TAU * (t - mid))                # 1 as each foot takes the weight, -1 between steps
        late = math.cos(2 * TAU * (t - mid - .07))            # what hangs off the hips follows
        later = math.cos(2 * TAU * (t - mid - .13))
        lead = math.cos(TAU * (t - .02))                      # 1 with the left leg ahead
        lead_late = math.cos(TAU * (t - .07))
        side = math.cos(TAU * (t - mid))                      # 1 with the weight on the left leg
        up = weight if self.walks else -weight
        p.move(x=self.sway * side, z=self.hips - .50 + self.bounce * up)
        p.body("Hips", self.lean * .55 + 2.5 * weight, -self.twist * lead, -self.roll * side)
        p.body("Spine", self.lean * .3 - 1.5 * late, self.twist * .9 * lead_late, self.roll * .9 * side)
        p.body("Chest", self.lean * .15 + self.chest + 3 * late, self.twist * 1.1 * lead_late, self.roll * .4 * math.cos(TAU * (t - mid - .06)))
        p.body("Head", -self.lean * .85 - self.chest - 3.5 * later, -self.twist * 1.0 * lead_late, -self.roll * .5 * math.cos(TAU * (t - mid - .12)))
        for s, o in (("L", 0), ("R", .5)):
            ahead, high, point = self.foot(t + o)
            p.foot(s, self.wide, ahead, high, point, out=4)
            if not arms:
                continue
            back = math.cos(TAU * (t + o - .05))              # each arm goes against its own leg
            loose = math.cos(TAU * (t + o - .13))             # and the forearm follows the upper arm
            front = max(0, -loose)
            p.arm(s, self.carry - self.arms * back, self.out + 3 * late + 5 * max(0, back), self.elbow - self.elbow_swing * loose, 6 - 12 * loose, self.across * (.35 + .65 * front))
            p.fingers(s, self.fist - .08 * loose)
            p.shoulder(s, lift=2 + 3 * late, ahead=-7 * back * self.arms / 50)


WALK = Gait(1.6, .50, .56, .483, .012, ((.30, -.13, .075, 48), (.65, .10, .070, 6)), lean=3, twist=7, roll=4, arms=26, elbow=30, elbow_swing=12, sway=.016, walks=True, out=14, land=-16, ahead=.04)
# Running is bounding along: long in the air, a knee driven up in front and a heel kicked up behind, and loose fists that go from the hip to the chest.
JOG = Gait(4.0, .567, .225, .468, .036, ((.24, -.27, .150, 66), (.52, .05, .215, 32), (.80, .29, .095, -6)), lean=11, twist=9, roll=4, arms=36, elbow=72, elbow_swing=16, carry=-6, sway=.012, push=54, wide=.085, fist=.60, across=14)
RUN = Gait(8.0, .600, .117, .458, .058, ((.15, -.40, .150, 80), (.34, -.27, .300, 86), (.56, .13, .345, 34), (.80, .41, .190, -6)), lean=21, twist=15, roll=6, arms=46, elbow=80, elbow_swing=20, carry=-8, push=62, land=-6, ahead=.0, wide=.070, fist=.78, across=20, out=14)
SPRINT = Gait(12.5, .500, .092, .448, .052, ((.15, -.45, .175, 84), (.34, -.30, .350, 94), (.56, .18, .390, 32), (.80, .46, .215, -6)), lean=31, twist=17, roll=5, arms=58, elbow=86, elbow_swing=24, carry=-4, push=66, land=0, ahead=-.02, wide=.060, out=13, fist=.85, across=18)
WALK_BACK = Gait(-1.6, .50, .56, .478, .010, ((.35, .13, .060, 14), (.70, -.10, .060, 30)), lean=-1, twist=-5, roll=3, arms=-18, elbow=34, elbow_swing=-8, sway=.014, walks=True, land=20, ahead=.10, push=-6, out=16)
RUN_BACK = Gait(-7.5, .40, .155, .455, .030, ((.20, .33, .090, -6), (.45, .17, .185, 20), (.75, -.26, .130, 46)), lean=7, twist=-8, roll=4, arms=-34, elbow=80, elbow_swing=-14, land=34, push=-10, ahead=.09, out=24, chest=-4)
CREEP = Gait(3.6, .433, .30, .345, .014, ((.30, -.20, .110, 58), (.65, .14, .100, 12)), lean=38, twist=9, roll=5, arms=26, elbow=88, elbow_swing=14, carry=22, push=46, land=-4, wide=.130, out=20, chest=-4)


def idle(p, t):
    """Breathing, with the weight going slowly from one foot to the other."""
    b, sway = wave(t * 2), wave(t)
    b2 = wave(t * 2, -.08)
    p.move(x=.014 * sway, z=-.018 + .006 * b)
    p.body("Hips", 0, 2 * wave(t, .1), -1.8 * sway); p.body("Spine", 2.5 + 1.4 * b, 0, 1.6 * sway); p.body("Chest", 2.2 * b2, -1.5 * wave(t, .05), 1.2 * wave(t, -.05))
    p.body("Head", -3 - 2.4 * wave(t * 2, -.16), 3.5 * wave(t, -.12), -2.2 * wave(t, -.1))
    for s, m in (("L", 1), ("R", -1)):
        p.foot(s, .122, .035 if m > 0 else .012, 0, 0, out=8)
        p.arm(s, 5 + 3 * b2 + 2 * m * sway, 17 + 2.4 * b2, 27 + 3 * wave(t * 2, -.14), 9 + 3 * wave(t * 2, -.2))
        p.shoulder(s, lift=2.4 * b2)
        p.fingers(s, .30 + .03 * b2)


def look_about(p, t):
    """Now and then while standing: a look to one side, then the other."""
    idle(p, t)
    turn = curve(((0, 0), (.16, 34), (.38, 38), (.56, -34), (.80, -38), (1, 0)), t)[0]
    early = curve(((0, 0), (.13, 34), (.38, 38), (.53, -34), (.80, -38), (1, 0)), t)[0]   # the head goes before the body
    on = smooth(t / .12) * (1 - smooth((t - .85) / .15))
    p.body("Hips", 0, turn * .10); p.body("Spine", 3, turn * .16); p.body("Chest", 0, turn * .2, turn * .06); p.body("Head", -4 * on - 3, early * .9, -turn * .10)
    p.move(x=turn * .0008, z=-.018)
    for s, m in (("L", 1), ("R", -1)):
        p.foot(s, .122, .035 if m > 0 else .012, 0, 0, out=8)
        p.arm(s, 5 - m * turn * .22, 17 + abs(turn) * .08, 27 + 10 * on, 9)


def stretch(p, t):
    """The other thing they do while standing: a big stretch up on their toes, and a shake of the arms."""
    down = curve(((0, 0), (.14, 1), (.30, 0), (1, 0)), t)[0]
    up = curve(((0, 0), (.14, 0), (.34, 1), (.54, 1), (.70, 0), (1, 0)), t)[0]
    shake = smooth((t - .68) / .06) * (1 - smooth((t - .88) / .12))
    p.move(z=-.018 - .06 * down + .045 * up)
    p.body("Hips", 4 * down - 4 * up); p.body("Spine", 3 + 10 * down - 9 * up); p.body("Chest", 6 * down - 10 * up); p.body("Head", -3 - 8 * down - 12 * up, 10 * up * wave(t * 2) + 9 * shake * wave(t * 9))
    for s, m in (("L", 1), ("R", -1)):
        p.foot(s, .122, .02, 0, 24 * up, out=8)
        p.arm(s, 5 + 14 * down - 6 * up + 16 * shake * wave(t * 9, 0 if m > 0 else .5), 17 + 142 * up + 14 * shake, 27 + 26 * down - 10 * up + 22 * shake * abs(wave(t * 9)), 9 - 20 * up)
        p.shoulder(s, lift=14 * up - 4 * down)


# ---------- In the air ----------

def jump(p, t, m=1):
    """From the push off the ground (0) to the top (1). The game plays it by how fast they're rising. m is 1 to lead with the left leg."""
    near, far = ("L", "R") if m > 0 else ("R", "L")
    stretch_, tuck, open_ = 1 - smooth(t / .45), math.sin(math.pi * min(1, max(0, t / .9))) ** 1.2, smooth((t - .45) / .55)
    p.move(z=.02 * stretch_)
    p.body("Hips", 12 * stretch_ + 8 * tuck - 2 * open_, m * -8 * stretch_); p.body("Spine", -6 * stretch_ + 12 * tuck + 2 * open_, m * 8 * stretch_); p.body("Chest", -10 * stretch_ + 6 * tuck, m * 6 * stretch_)
    p.body("Head", -4 * stretch_ - 16 * tuck + 4 * open_)
    p.leg(near, 78 * stretch_ + 74 * tuck * (1 - stretch_) + 34 * open_, 92 * stretch_ + 88 * tuck * (1 - stretch_) + 46 * open_, 12, 4)
    p.leg(far, -38 * stretch_ + 40 * tuck * (1 - stretch_) - 16 * open_, 10 * stretch_ + 82 * tuck * (1 - stretch_) + 34 * open_, 40 * stretch_ + 20, 5)
    p.toes(far, -20 * stretch_)
    p.arm(near, -40 * stretch_ + 12 * open_, 22 + 66 * smooth(t / .8), 58 - 18 * open_, 0)
    p.arm(far, 128 * stretch_ + 34 * tuck + 8 * open_, 24 + 62 * smooth(t / .8), 40 + 14 * tuck, -8)
    for s in "LR":
        p.shoulder(s, lift=10 * stretch_ + 6 * open_)
        p.fingers(s, .7 - .5 * open_)


def jump_right(p, t):
    jump(p, t, -1)


def fall(p, t):
    """Arms out to the sides for balance, feet treading and feeling for the ground."""
    f = wave(t)
    p.body("Hips", 4, 0, 3 * wave(t, .1)); p.body("Spine", 5 + 3 * f, 0, -3 * wave(t, .05)); p.body("Chest", 3 + 2 * wave(t, -.1)); p.body("Head", 9 + 2 * f, 4 * wave(t, -.15), -3 * f)
    for s, o in (("L", 0), ("R", .5)):
        w, w2 = wave(t, o), wave(t, o - .12)
        p.leg(s, 24 + 20 * w, 46 - 18 * w2, 4 + 14 * w2, 7)
        p.arm(s, 16 * wave(t, o + .25), 112 + 18 * w, 26 + 14 * w2, -10 + 16 * wave(t, o - .2))
        p.shoulder(s, lift=9 + 4 * w)
        p.fingers(s, .10 + .06 * w2)


def land(p, t):
    """The knees take it, then they spring up a little past standing and settle."""
    idle(p, 0)
    low = curve(((0, .55), (.14, 1), (.46, -.16), (.72, .05), (1, 0)), t)[0]
    late = curve(((0, .1), (.24, 1), (.56, -.22), (.80, .06), (1, 0)), t)[0]
    p.move(z=-.018 - .165 * max(low, 0) + .06 * min(low, 0) * -1)
    p.body("Hips", 16 * low); p.body("Spine", 2.5 + 15 * low); p.body("Chest", 8 * late); p.body("Head", -3 - 34 * low + 18 * late)
    for s, m in (("L", 1), ("R", -1)):
        p.foot(s, .122 + .03 * max(0, low), .035 if m > 0 else .012, 0, 0, out=8 + 16 * max(0, low))
        p.arm(s, 5 - 34 * late, 17 + 62 * (1 - smooth(t / .5)) + 10 * late, 27 + 20 * late, 9)
        p.shoulder(s, lift=-7 * late)


def skid(p, t):
    """Heels dug in to stop, leaning back with the arms thrown forward."""
    shake = wave(t * 2)
    p.move(y=.06, z=-.125 + .006 * shake)
    p.body("Hips", -20, 10, 2 * shake); p.body("Spine", -4 + 1.5 * shake, -4); p.body("Chest", 6, -6); p.body("Head", 12 - 2 * shake, 2)
    p.foot("L", .135, .235, .0, -20, out=10); p.foot("R", .125, .015, .0, 6, out=14)
    p.arm("L", 46 + 8 * shake, 46, 38, -16); p.arm("R", 24 - 8 * shake, 66, 34, -16)
    for s in "LR":
        p.shoulder(s, lift=6, ahead=8)
        p.fingers(s, .08)


# ---------- Low down ----------

def slide(p, t):
    """Feet first: leaning back on one hand, one leg out in front, the other bent, one arm up for balance."""
    j, k = wave(t), wave(t, .2)
    p.move(y=.10, z=-.335 + .008 * j)
    p.body("Hips", -26 + j, 14); p.body("Spine", -10 + 1.5 * k, 4); p.body("Chest", 2 + 1.5 * k, 6, -4); p.body("Head", 26 - 2 * k, -14)
    p.foot("L", .105, .345, .050 + .010 * j, -58, out=6, turn=6)
    p.foot("R", .150, .100, .0, 2, out=30)
    p.arm("L", 44 + 5 * k, 92 + 5 * j, 34, -12); p.arm("R", -58 + 2 * j, 30, 14, -34)
    p.shoulder("L", lift=8); p.shoulder("R", lift=10, ahead=-8)
    p.fingers("L", .25); p.fingers("R", 0)


def crouch(p, t):
    b, b2 = wave(t), wave(t, -.1)
    p.move(x=.006 * b, z=-.175 + .007 * b)
    p.body("Hips", 20, -8); p.body("Spine", 14 + 2 * b, 4); p.body("Chest", 4 + 2 * b2, 4); p.body("Head", -34 - 3 * b2, 2)
    p.foot("L", .135, .125, 0, 0, out=16); p.foot("R", .135, -.120, 0, 40, out=16)
    p.arm("L", 34 + 2 * b, 26, 66 + 3 * b2, 4); p.arm("R", 16 + 2 * b, 26, 74 + 3 * b2, 4)


# ---------- Everything else ----------

def stumble(p, t):
    """Knocked back: the head whips, the arms wheel, and quick little steps catch it."""
    k = curve(((0, 0), (.10, 1), (.55, .75), (1, 0)), t)[0]
    whip = curve(((0, 0), (.07, -1), (.24, .9), (.45, -.25), (1, 0)), t)[0]
    f = wave(t * 3)
    p.body("Hips", -20 * k, 9 * f * k, 4 * f * k); p.move(y=.05 * k, z=-.05 * k - .02)
    p.body("Spine", -10 * k, 6 * f * k); p.body("Chest", -8 * k - 6 * whip); p.body("Head", 14 * k + 24 * whip, -8 * f * k)
    for s, o in (("L", 0), ("R", .5)):
        w, high = wave(t * 3, o), max(0, wave(t * 3, o + .25))
        p.foot(s, .125 + .03 * k, .03 - .13 * k * w, .09 * k * high, 10 * k * high, out=10)
        turn = TAU * (t * 2.2 + o)
        p.arm(s, (20 + 60 * math.sin(turn)) * k + 5 * (1 - k), 17 + (78 + 34 * math.cos(turn)) * k, 28 - 8 * k, 8)
        p.shoulder(s, lift=10 * k)
        p.fingers(s, .30 - .25 * k)


def victory(p, t):
    """Two hops with a fist pumped in each: down, up, hang, and the arms arrive late."""
    u = (t * 2) % 1
    m = 1 if t < .5 else -1
    high = max(0, math.sin(math.pi * min(1, max(0, (u - .26) / .56)))) ** .85
    low = curve(((0, .62), (.16, 1), (.30, 0), (.80, 0), (.90, .55), (1, .62)), u)[0]
    pump = curve(((0, .1), (.18, -.15), (.42, 1), (.70, .9), (1, .1)), u)[0]
    p.move(z=.19 * high - .13 * low - .012)
    p.body("Hips", 10 * low - 5 * high, m * 10 * high); p.body("Spine", 9 * low - 7 * high, 0, m * 5 * pump); p.body("Chest", 6 * low - 6 * pump, m * -8 * high); p.body("Head", -14 * low - 8 * high, m * 6 * high, m * 7 * pump)
    for s in "LR":
        lead = (s == "L") == (m > 0)
        if high > .02:
            p.leg(s, 10 * (1 - high) + (52 if lead else -14) * high, 14 + (78 if lead else 46) * high, 24 * high, 6)
            if high < .3:   # still by the ground: from standing on it to hanging
                k = smooth((high - .02) / .28)
                p.foot(s, .125, .02 + ((.10 if lead else -.10) * k), .19 * high + .06 * k, 40 * k, out=10)
        else:
            p.foot(s, .125 + .02 * low, .02, 0, 0, out=10 + 12 * low)
        p.arm(s, 6 - 22 * low + (14 if lead else 6) * pump, 24 + (146 if lead else 112) * max(0, pump) - 6 * low, 40 + 40 * low - (20 if lead else -14) * pump, 6)
        p.shoulder(s, lift=(14 if lead else 7) * pump)
        p.fingers(s, 1 if lead else .8)


def wall_run(p, t, side):
    """side is where the wall is: 1 for the runner's left, -1 for the right. The feet run up the wall and the body hangs out from it."""
    p.ground = Matrix.Translation((0, 0, .48)) @ Matrix.Rotation(math.radians(-24 * side), 4, "Y") @ Matrix.Translation((0, 0, -.48))
    RUN.pose(p, t)
    beat = math.cos(2 * TAU * (t - RUN.down / 2))
    p.body("Hips", 12 + 2 * beat, 8 * wave(t, .25), -24 * side); p.body("Head", -17 - 3 * beat, 5 * side, 15 * side)
    for s, o in (("L", 0), ("R", .5)):
        ahead, high, point = RUN.foot(t + o)
        p.foot(s, RUN.wide, ahead, high, point, out=4)
    near, away = ("L", "R") if side > 0 else ("R", "L")
    p.arm(near, 14 + 14 * wave(t, .05), 84 + 5 * beat, 20 + 6 * wave(t), -24)
    p.arm(away, 24 * wave(t, .05), 64 + 7 * beat, 44 + 8 * wave(t, -.1), 8)
    p.fingers(near, .05); p.fingers(away, .35)
    p.ground = None


def ledge_hang(p, t):
    """Swinging a little from the hands, legs behind the beat."""
    f, f2, f3 = wave(t), wave(t, -.09), wave(t, -.18)
    p.move(x=.010 * f, z=.006 * wave(t * 2))
    p.body("Hips", 2 + 2 * f2, 0, 4 * f); p.body("Spine", 0, 0, -1.5 * f); p.body("Head", -14 + 3 * wave(t, .1), 4 * f, -2.5 * f)
    for s, o in (("L", 1), ("R", -1)):
        p.leg(s, 8 + 9 * f2 * o + 3 * f, 20 - 9 * f3 * o, 24 + 6 * f3 * o, 3 + 3 * f2 * o)
        p.arm(s, 152, 12, 8, -40)
        p.shoulder(s, lift=16)
        p.fingers(s, .62, .2)


def ledge_climb(p, t):
    """A heave, a knee over the edge, and up on to it."""
    up, over = smooth(t / .55), smooth((t - .50) / .50)
    heave = math.sin(math.pi * min(1, t / .5))
    tuck = up * (1 - over)
    p.body("Hips", 34 * tuck + 6 * heave, 8 * tuck); p.body("Spine", 18 * tuck); p.body("Chest", 6 * tuck - 8 * heave, -6 * tuck); p.body("Head", -14 * (1 - over) - 24 * tuck + 8 * heave)
    p.move(z=-.11 * tuck - .018 * over)
    p.leg("L", 8 + 92 * tuck, 18 + 88 * tuck, 24 * (1 - up) - 6 * over, 6 + 10 * tuck)
    p.leg("R", 8 + 16 * tuck - 18 * heave, 18 + 44 * tuck + 20 * heave, 24 * (1 - up) + 16 * heave - 6 * over, 5)
    for s in "LR":
        p.arm(s, 152 * (1 - up) + 24 * tuck + 5 * over, 14 + 14 * tuck, 8 + 20 * over + 14 * tuck, -40 * (1 - over) - 25 * tuck)
        p.shoulder(s, lift=16 * (1 - up) + 10 * tuck)
        p.fingers(s, .62 * (1 - up) + .30 * over + .05 * tuck, .2)


def bow(p, draw, loose=0.0):
    """Side on like an archer, with the bow out to the right of their head, where the camera behind them can see it. draw is how far back the string is,
    and loose is the hand flicking away from it. All 0 to 1."""
    p.body("Spine", 3, -24 - 4 * draw); p.body("Chest", -2, -30 - 8 * draw + 5 * loose); p.body("Head", -2, 50 + 12 * draw - 4 * loose, 5 * draw)
    for s in "LR":
        p.leg(s, 7, 13, -6, 3)
    p.fingers("L", 1); p.fingers("R", .9 - .8 * loose)
    p.reach("L", (-.30, -.54, 1.04), (.7, -.1, -.7))
    p.reach("R", (-.33 - .05 * draw - .16 * loose, -.27 + .36 * draw + .12 * loose, 1.05 + .02 * draw + .05 * loose), (-.8, .5, .25))


def bow_draw(p, t):
    """The string from all the way forwards to all the way back. The game picks the moment to show from how far it's drawn."""
    bow(p, t)


def bow_shoot(p, t):
    """The string has just been let go. The hand flicks back past the ear, and the bow stays up to see where the arrow went."""
    bow(p, 1 - .35 * smooth((t - .45) / .55), smooth(t / .16) * (1 - smooth((t - .4) / .5)))


def spear_draw(p, t):
    """From runner.py's spear, held level over the shoulder, to all the way back: leaning away, with the other arm out at whoever it's for."""
    p.move(z=-.012 - .02 * t)
    p.body("Spine", 2 - 12 * t, -8 - 16 * t); p.body("Chest", -2 - 10 * t, -10 - 26 * t); p.body("Head", 16 * t, 16 + 40 * t)
    for s in "LR":
        p.leg(s, 7, 13, -6, 3)
    p.fingers("L", .15); p.fingers("R", 1)
    p.arm("L", 30 + 62 * t, 30 + 8 * t, 44 - 38 * t)
    p.reach("R", (-.43 - .02 * t, .08 + .34 * t, 1.18 + .03 * t), (-.9, .5, -.6), ((0, .15, 1), (1, 0, 0)))


# name: (function, frames at 30 a second)
MOVES = {
    "Idle": (idle, 90), "LookAbout": (look_about, 84), "Stretch": (stretch, 78),
    "Walk": (WALK.pose, WALK.frames), "Jog": (JOG.pose, JOG.frames), "Run": (RUN.pose, RUN.frames), "Sprint": (SPRINT.pose, SPRINT.frames),
    "WalkBack": (WALK_BACK.pose, WALK_BACK.frames), "RunBack": (RUN_BACK.pose, RUN_BACK.frames), "CrouchWalk": (CREEP.pose, CREEP.frames),
    "Jump": (jump, 14), "JumpRight": (jump_right, 14), "Fall": (fall, 22), "Land": (land, 13), "Skid": (skid, 12),
    "Slide": (slide, 11), "Crouch": (crouch, 72), "Stumble": (stumble, 24), "Victory": (victory, 42),
    "WallRunLeft": (lambda p, t: wall_run(p, t, 1), RUN.frames), "WallRunRight": (lambda p, t: wall_run(p, t, -1), RUN.frames),
    "LedgeHang": (ledge_hang, 54), "LedgeClimb": (ledge_climb, 14),
    "BowDraw": (bow_draw, 16), "BowShoot": (bow_shoot, 15), "SpearDraw": (spear_draw, 16)}
LOOPS = ("Idle", "Walk", "Jog", "Run", "Sprint", "WalkBack", "RunBack", "CrouchWalk", "Fall", "Skid", "Slide", "Crouch", "Victory", "WallRunLeft", "WallRunRight", "LedgeHang")
