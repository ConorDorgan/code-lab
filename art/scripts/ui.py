"""Draws the shapes and icons the menus and HUD are made of. Mostly white, so the game can colour them.

Run with plain Python (needs Pillow): python art/scripts/ui.py. It writes straight into unity/Assets/UI.
"""
import math
import os

from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "unity", "Assets", "UI")
BIG = 4  # drawn this much bigger, then shrunk, for smooth edges
INK, YELLOW = (23, 26, 51), (255, 209, 31)


class Sheet:
    """A mask drawn in units of a 0 to 100 square."""

    def __init__(self, size):
        self.size = size
        self.k = size * BIG / 100
        self.mask = Image.new("L", (size * BIG,) * 2, 0)
        self.draw = ImageDraw.Draw(self.mask)

    def at(self, points):
        return [(x * self.k, y * self.k) for x, y in points]

    def box(self, x0, y0, x1, y1, r=0, on=True):
        self.draw.rounded_rectangle([x0 * self.k, y0 * self.k, x1 * self.k, y1 * self.k], r * self.k, fill=255 if on else 0)

    def disc(self, x, y, r, on=True):
        self.draw.ellipse([(x - r) * self.k, (y - r) * self.k, (x + r) * self.k, (y + r) * self.k], fill=255 if on else 0)

    def shape(self, *points, on=True, round_by=3):
        """A filled shape with rounded corners."""
        fill, p = 255 if on else 0, self.at(points)
        self.draw.polygon(p, fill=fill)
        if round_by:
            self.draw.line(p + p[:2], fill=fill, width=int(round_by * 2 * self.k), joint="curve")
            for x, y in points:
                self.disc(x, y, round_by, on)

    def line(self, *points, wide=10, on=True):
        self.draw.line(self.at(points), fill=255 if on else 0, width=int(wide * self.k), joint="curve")
        for x, y in points:
            self.disc(x, y, wide / 2, on)

    def arc(self, x, y, r, start, end, wide=10):
        steps = 40
        self.line(*[(x + r * math.cos(math.radians(start + (end - start) * i / steps)), y + r * math.sin(math.radians(start + (end - start) * i / steps))) for i in range(steps + 1)], wide=wide)

    def white(self):
        small = self.mask.resize((self.size,) * 2, Image.LANCZOS)
        made = Image.new("RGBA", small.size, (255, 255, 255, 0))
        made.putalpha(small)
        return made


def star(s, x, y, r, inner=.48, points=5, turn=-90, **how):
    s.shape(*[(x + r * (1 if i % 2 == 0 else inner) * math.cos(math.radians(turn + i * 180 / points)),
               y + r * (1 if i % 2 == 0 else inner) * math.sin(math.radians(turn + i * 180 / points))) for i in range(points * 2)], **how)


# ---------- Icons ----------

def play(s): s.shape((30, 20), (80, 50), (30, 80), round_by=7)


def shirt(s):
    s.shape((34, 14), (8, 32), (20, 54), (30, 48), (30, 86), (70, 86), (70, 48), (80, 54), (92, 32), (66, 14), round_by=4)
    s.disc(50, 11, 13, False)


def friends(s):
    s.disc(66, 32, 14)
    s.shape((46, 80), (50, 60), (66, 54), (84, 60), (90, 80), round_by=5)
    s.disc(36, 36, 23, False)
    s.shape((4, 88), (12, 60), (36, 54), (60, 60), (66, 88), round_by=8, on=False)
    s.disc(36, 36, 17)
    s.shape((12, 84), (18, 66), (36, 60), (54, 66), (60, 84), round_by=5)


def gear(s):
    for i in range(8):
        a = math.radians(i * 45)
        x, y, w = math.cos(a), math.sin(a), 8.5
        s.shape((50 + x * 20 - y * w, 50 + y * 20 + x * w), (50 + x * 39 - y * w * .8, 50 + y * 39 + x * w * .8),
                (50 + x * 39 + y * w * .8, 50 + y * 39 - x * w * .8), (50 + x * 20 + y * w, 50 + y * 20 - x * w), round_by=2)
    s.disc(50, 50, 30)
    s.disc(50, 50, 12, False)


def leave(s):
    s.box(14, 12, 58, 88, 8)
    s.box(26, 24, 58, 76, 3, False)
    s.box(50, 36, 70, 64, 0, False)
    s.line((42, 50), (74, 50), wide=12)
    s.shape((68, 32), (88, 50), (68, 68), round_by=4)


def back(s):
    s.line((82, 50), (34, 50), wide=16)
    s.shape((42, 22), (14, 50), (42, 78), round_by=5)


def forward(s):
    s.line((18, 50), (66, 50), wide=16)
    s.shape((58, 22), (86, 50), (58, 78), round_by=5)


def heart(s):
    s.disc(32, 38, 20)
    s.disc(68, 38, 20)
    s.shape((17, 49), (83, 49), (50, 82), round_by=5)
    s.box(32, 32, 68, 52)


def clock(s):
    s.disc(50, 54, 36)
    s.disc(50, 54, 25, False)
    s.box(42, 6, 58, 18, 3)
    s.line((50, 54), (50, 38), wide=8)
    s.line((50, 54), (61, 60), wide=8)


def flag(s):
    s.line((22, 12), (22, 90), wide=9)
    s.shape((30, 16), (84, 16), (72, 36), (84, 56), (30, 56), round_by=3)


def dice(s):
    s.box(14, 14, 86, 86, 16)
    for x, y in ((33, 33), (67, 33), (50, 50), (33, 67), (67, 67)):
        s.disc(x, y, 8, False)


def plus(s):
    s.line((50, 20), (50, 80), wide=18)
    s.line((20, 50), (80, 50), wide=18)


def cross(s):
    s.line((26, 26), (74, 74), wide=18)
    s.line((74, 26), (26, 74), wide=18)


def tick(s): s.line((20, 52), (42, 74), (80, 28), wide=17)
def star_icon(s): star(s, 50, 53, 40, round_by=4)


def crown(s):
    s.shape((14, 34), (32, 52), (50, 20), (68, 52), (86, 34), (78, 72), (22, 72), round_by=4)
    s.box(20, 78, 80, 88, 4)


def copy(s):
    s.box(32, 10, 86, 68, 9)
    s.box(6, 26, 74, 96, 12, False)
    s.box(14, 34, 66, 90, 9)


def lock(s):
    s.arc(50, 40, 20, 180, 360, 11)
    s.line((30, 40), (30, 52), wide=11)
    s.line((70, 40), (70, 52), wide=11)
    s.box(18, 46, 82, 88, 10)
    s.disc(50, 63, 7, False)
    s.box(46.5, 63, 53.5, 77, 3, False)


def sound(s):
    s.shape((12, 40), (28, 40), (48, 22), (48, 78), (28, 60), (12, 60), round_by=4)
    s.arc(50, 50, 17, -48, 48, 8)
    s.arc(50, 50, 33, -48, 48, 8)


def mic(s):
    s.box(36, 8, 64, 58, 14)
    s.arc(50, 44, 27, 0, 180, 8)
    s.box(46, 70, 54, 86)
    s.box(32, 84, 68, 92, 4)


def shake(s):
    s.box(30, 22, 70, 78, 9)
    s.box(39, 32, 61, 60, 3, False)
    for side in (-1, 1):
        s.line((50 + side * 30, 34), (50 + side * 36, 44), (50 + side * 30, 54), (50 + side * 36, 64), wide=7)


def flash(s): s.shape((58, 8), (20, 56), (46, 56), (38, 92), (80, 40), (54, 40), round_by=3)


def screen(s):
    s.box(8, 16, 92, 72, 9)
    s.box(18, 26, 82, 62, 3, False)
    s.box(42, 72, 58, 84)
    s.box(28, 82, 72, 90, 4)


def pointer(s): s.shape((26, 12), (26, 76), (42, 62), (54, 86), (64, 81), (53, 57), (74, 55), round_by=3)


def gun(s):
    s.box(12, 26, 90, 50, 5)
    s.shape((22, 46), (44, 46), (37, 82), (17, 82), round_by=4)
    s.arc(50, 53, 12, -20, 170, wide=6)
    s.box(76, 18, 84, 30, 2)


def bullet(s):
    s.box(32, 46, 68, 78, 3)
    s.disc(50, 40, 18)
    s.shape((35, 38), (50, 12), (65, 38), round_by=3)
    s.box(27, 82, 73, 92, 4)
    s.box(20, 48, 80, 53, 0, on=False)


def scope(s):
    s.arc(50, 50, 30, 0, 360, wide=9)
    for a, b in (((50, 8), (50, 34)), ((50, 66), (50, 92)), ((8, 50), (34, 50)), ((66, 50), (92, 50))):
        s.line(a, b, wide=9)
    s.disc(50, 50, 6)


def warning(s):
    s.shape((50, 16), (88, 80), (12, 80), round_by=7)
    s.box(44, 34, 56, 60, 5, False)
    s.disc(50, 71, 6.5, False)


def signal(s):
    for i in range(4):
        s.box(12 + i * 20, 68 - i * 17, 27 + i * 20, 86, 4)


def box_icon(s):
    s.box(12, 14, 88, 86, 12)
    s.arc(50, 41, 13, 180, 400, 10)
    s.line((50, 58), (50, 61), wide=10, on=False)
    question = Sheet(s.size)
    question.arc(50, 40, 13, 175, 395, 10)
    question.line((57, 51), (50, 57), (50, 62), wide=10)
    question.disc(50, 76, 6)
    s.box(12, 14, 88, 86, 12)
    s.mask.paste(0, (0, 0), question.mask)


def sliders(s):
    for y, x in ((26, 66), (50, 34), (74, 58)):
        s.line((14, y), (86, y), wide=8)
        s.disc(x, y, 15, False)
        s.disc(x, y, 11)


def shade(s):
    s.disc(50, 50, 40)
    s.disc(50, 50, 30, False)
    s.shape(*[(50 + 30 * math.sin(math.radians(a)), 50 - 30 * math.cos(math.radians(a))) for a in range(0, 181, 10)], round_by=1)


def corner(s):
    s.line((50, 48), (50, 12), wide=9)
    s.line((50, 48), (16, 72), wide=9)
    s.line((50, 48), (84, 72), wide=9)
    for x, y, r in ((36, 40, 5), (64, 40, 5), (50, 68, 5), (26, 48, 3), (74, 48, 3), (50, 86, 3)):
        s.disc(x, y, r)


def grip(s):
    for x in (36, 64):
        for y in (24, 50, 76):
            s.disc(x, y, 8)


def mouse(s, left=False, right=False):
    s.box(20, 6, 80, 94, 30)
    s.box(27, 13, 73, 87, 23, False)
    s.box(46.5, 10, 53.5, 46, 0)
    s.box(24, 42, 76, 49, 0)
    for on, x0, x1 in ((left, 30, 46), (right, 54, 70)):
        if on:
            s.box(x0, 16, x1, 42, 0)
            corner = Sheet(s.size)
            corner.box(27, 13, 73, 87, 23)
            corner.box(20, 6, 80, 94, 30)
    edge = Sheet(s.size)
    edge.box(20, 6, 80, 94, 30)
    s.mask = Image.composite(s.mask, Image.new("L", s.mask.size, 0), edge.mask)
    s.draw = ImageDraw.Draw(s.mask)


def pad(s):
    s.shape((26, 34), (74, 34), (88, 72), (76, 78), (62, 62), (38, 62), (24, 78), (12, 72), round_by=7)
    s.box(30, 38, 36, 56, 1, False)
    s.box(24, 44, 42, 50, 1, False)
    s.disc(66, 42, 4.5, False)
    s.disc(72, 51, 4.5, False)


ICONS = {"play": play, "friends": friends, "shirt": shirt, "gear": gear, "leave": leave, "back": back, "forward": forward, "heart": heart, "clock": clock, "flag": flag,
         "dice": dice, "plus": plus, "cross": cross, "tick": tick, "star": star_icon, "crown": crown, "copy": copy, "lock": lock, "sound": sound, "mic": mic,
         "shake": shake, "flash": flash, "screen": screen, "pointer": pointer, "gun": gun, "bullet": bullet, "scope": scope, "warning": warning, "signal": signal, "box": box_icon, "sliders": sliders,
         "shade": shade, "corner": corner, "grip": grip, "pad": pad, "mouse_left": lambda s: mouse(s, left=True), "mouse_right": lambda s: mouse(s, right=True)}


# ---------- Shapes ----------

def slab(size=128, r=36):
    s = Sheet(size)
    s.box(0, 0, 100, 100, r * 100 / size)
    return s.white()


def ring(size=128, r=44, wide=14):
    """The frame round whatever is selected."""
    s = Sheet(size)
    u = 100 / size
    s.box(0, 0, 100, 100, r * u)
    s.box(wide * u, wide * u, 100 - wide * u, 100 - wide * u, (r - wide) * u, False)
    return s.white()


def disc():
    s = Sheet(128)
    s.disc(50, 50, 49)
    return s.white()


def bolt():
    """A screw head in greys, to be coloured."""
    made = Image.new("RGBA", (64 * BIG,) * 2, (0, 0, 0, 0))
    d = ImageDraw.Draw(made)
    n = 64 * BIG
    d.ellipse([0, 0, n - 1, n - 1], fill=(70, 70, 80, 255))
    d.ellipse([n * .07, n * .04, n * .93, n * .88], fill=(255, 255, 255, 255))
    d.ellipse([n * .13, n * .12, n * .87, n * .86], fill=(205, 205, 212, 255))
    d.line([n * .30, n * .66, n * .70, n * .32], fill=(70, 70, 80, 255), width=int(n * .13))
    return made.resize((64, 64), Image.LANCZOS)


def tape(size=128):
    """Hazard stripes that repeat both ways."""
    n = size * BIG
    made = Image.new("RGBA", (n, n), YELLOW + (255,))
    d = ImageDraw.Draw(made)
    for x in (-n, 0, n):
        d.polygon([(x, n), (x + n / 2, n), (x + n * 1.5, 0), (x + n, 0)], fill=INK + (255,))
    return made.resize((size, size), Image.LANCZOS)


def weave(size=64):
    """A faint diagonal grip pattern for big dark areas, like the tread on a steel plate."""
    s = Sheet(size)
    for x, y, way in ((25, 25, 1), (75, 75, 1), (75, 25, -1), (25, 75, -1)):
        s.line((x - 11, y + 11 * way), (x + 11, y - 11 * way), wide=7)
    return s.white()


def rays(size=1024, count=16):
    s = Sheet(size)
    for i in range(count):
        a, w = i * 2 * math.pi / count, math.pi / count / 2
        s.draw.polygon(s.at([(50, 50), (50 + 80 * math.cos(a - w), 50 + 80 * math.sin(a - w)), (50 + 80 * math.cos(a + w), 50 + 80 * math.sin(a + w))]), fill=255)
    made = s.white()
    fade = Image.new("L", (size, size))
    fade.putdata([int(255 * max(0, min(1, 1.9 * (1 - math.hypot(x - size / 2, y - size / 2) / (size / 2))))) for y in range(size) for x in range(size)])
    made.putalpha(Image.composite(made.getchannel("A"), Image.new("L", made.size, 0), fade))
    return made


def fade(size=256):
    """Solid at the left, gone at the right."""
    made = Image.new("RGBA", (size, 8))
    made.putdata([(255, 255, 255, int(255 * (1 - (x / (size - 1)) ** 1.0) ** 1.6)) for _ in range(8) for x in range(size)])
    return made


def soft(size=256):
    """A blurred blob, for shadows and glows."""
    made = Image.new("L", (size, size), 0)
    ImageDraw.Draw(made).ellipse([size * .2, size * .2, size * .8, size * .8], fill=255)
    made = made.filter(ImageFilter.GaussianBlur(size * .09))
    out = Image.new("RGBA", made.size, (255, 255, 255, 0))
    out.putalpha(made)
    return out


SHAPES = {"Slab": slab, "Ring": ring, "Disc": disc, "Bolt": bolt, "Tape": tape, "Weave": weave, "Rays": rays, "Fade": fade, "Soft": soft}

if __name__ == "__main__":
    os.makedirs(os.path.join(OUT, "Icons"), exist_ok=True)
    for name, make in SHAPES.items():
        make().save(os.path.join(OUT, name + ".png"))
    for name, make in ICONS.items():
        s = Sheet(128)
        make(s)
        s.white().save(os.path.join(OUT, "Icons", name + ".png"))
    print(len(SHAPES), "shapes and", len(ICONS), "icons in", OUT)
