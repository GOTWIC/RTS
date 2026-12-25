"""Library of detailed parts shared by ships, turrets and stations.
Every part is built on the local plane z = 0, +Z away from the hull, +Y towards the bow."""
import math
from mathutils import Vector, Matrix
from hs import *


def bolts(k, pts, r=.008, h=.006, mat="steel"):
    for x, y in pts:
        with k.at(T(x, y, 0)):
            k.cyl(r, h, 6, mat, c=h * .3, lv=1)


def bolt_ring(k, r, n, br=.009, mat="steel", z=0):
    with k.at(T(0, 0, z)):
        bolts(k, [(r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n)) for i in range(n)], br, br * .8, mat)


def vent(k, w, l, h=.035, n=None, mat="paint2", tilt=38, lv=0):
    """Framed recess with angled louvres across Y."""
    t = min(.022, w * .16)
    if not k.hi:
        k.box(w, l, h, .008, mat=mat, lv=lv); return
    if lv == 1 or lv == 0:
        k.box(w - t, l - t, h * .25, 0, mat="black", lv=1)
        for sx in (-1, 1):
            with k.at(T(sx * (w - t) / 2, 0, 0)): k.box(t, l, h, t * .25, mat=mat, lv=1)
            with k.at(T(0, sx * (l - t) / 2, 0)): k.box(w - 2 * t, t, h, t * .25, mat=mat, lv=1)
        n = n or max(3, int((l - 2 * t) / .028))
        p = (l - 2 * t) / n
        for i in range(n):
            with k.at(T(0, -l / 2 + t + p * (i + .5), h * .5), Rx(tilt)):
                k.box(w - 2 * t, p * 1.15, .005, .001, mat="steel" if i % 5 == 2 else "dark", lv=1)


def grille(k, w, l, h=.02, pitch=.022, mat="dark"):
    if not k.hi:
        k.box(w, l, h, .005); return
    k.box(w, l, h * .3, 0, mat="black", lv=1)
    n = max(2, int(w / pitch))
    for i in range(n + 1):
        with k.at(T(-w / 2 + w * i / n, 0, 0)): k.box(pitch * .34, l, h, .002, mat=mat, lv=1)
    for s in (-1, 0, 1):
        with k.at(T(0, s * l * .46, 0)): k.box(w, pitch * .5, h * 1.15, .002, mat=mat, lv=1)


def hatch(k, w, l, h=.018, mat="paint", hinges=True, lv=1):
    c = min(w, l) * .16
    k.plate(rrect(w, l, c), 0, h * .55, h * .3, mat="dark", lv=lv)
    k.plate(rrect(w * .84, l * .84, c * .9), h * .3, h, h * .35, mat=mat, lv=lv)
    k.plate(rrect(w * .46, l * .5, c * .5), h * .6, h * 1.35, h * .3, mat=mat, lv=1)
    if hinges:
        for s in (-1, 1):
            with k.at(T(-w * .5, s * l * .25, h * .4), Rx(90), T(0, 0, -l * .07)): k.cyl(.011, l * .14, 10, "steel", lv=1)
    with k.at(T(w * .33, 0, h)): k.box(.012, l * .2, .012, .003, mat="steel", lv=1)
    bolts(k, [(sx * w * .38, sy * l * .38) for sx in (-1, 1) for sy in (-1, 1)], .007, h * 1.15)


def round_hatch(k, r, mat="paint2"):
    k.lathe([(r, 0), (r, .012), (r * .93, .018), (r * .84, .018), (r * .8, .008), (r * .74, .008), (r * .7, .024), (r * .3, .028), (r * .26, .02)],
            (32, 10), [mat, mat, mat, "dark", "dark", "dark", mat, mat, "dark"], lv=1)
    bolt_ring(k, r * .88, 10, .007, z=.018)
    for a in (0, 90):
        with k.at(Rz(a), T(0, 0, .026)): k.box(r * 1.0, .016, .012, .003, mat="steel", lv=1)


def fan(k, r, h=.05, lv=0):
    if not k.hi:
        k.cyl(r, h, (0, 12), c=.01, lv=lv); return
    k.lathe([(r, 0), (r, h - .008), (r - .008, h), (r * .84, h), (r * .8, h * .5), (r * .8, .004)], (40, 12),
            ["paint2", "paint2", "steel", "dark", "black", "black"], lv=1)
    for i in range(9):
        with k.at(Rz(i * 40), T(r * .42, 0, h * .45), Rx(32)): k.box(r * .74, r * .26, .005, .001, mat="steel", lv=1)
    k.cyl(r * .2, h * .8, (16, 8), "dark", c=.008, lv=1)
    for a in (0, 90):
        with k.at(Rz(a + 20), T(0, 0, h * .86)): k.box(r * 1.7, .010, .008, .002, mat="paint2", lv=1)


def tank(k, r, l, mat="paint2", straps=2, lv=0):
    """Pressure vessel lying along Y with cradle and straps."""
    with k.at(T(0, -l / 2, r * 1.08), Rx(-90)):
        if k.hi:
            k.lathe([(r * .25, 0), (r * .7, r * .12), (r * .94, r * .38), (r, r * .7), (r, l - r * .7), (r * .94, l - r * .38), (r * .7, l - r * .12), (r * .25, l)],
                    (28, 8), mat, lv=lv)
        else:
            k.lathe([(r * .55, 0), (r, r * .5), (r, l - r * .5), (r * .55, l)], (0, 8), mat, lv=lv)
        for i in range(straps):
            with k.at(T(0, 0, l * (i + 1) / (straps + 1) - .012)): k.cyl(r * 1.06, .024, 28, "steel", c=.004, lv=1)
        with k.at(T(0, 0, l)): k.cyl(r * .2, r * .3, 12, "copper", c=.004, lv=1)
    for i in range(straps):
        with k.at(T(0, -l / 2 + l * (i + 1) / (straps + 1), 0)): k.box(r * 1.7, .035, r * .8, .006, mat="dark", lv=1)


def bundle(k, pts, r, n=3, gap=1.35, mat="dark", axis=(0, 0, 1), lv=1, mats=("dark", "steel", "copper", "dark", "red")):
    """Parallel pipes along the same path."""
    P = [Vector(p) for p in pts]
    ax = Vector(axis)
    for i in range(n):
        off = (i - (n - 1) / 2) * 2 * r * gap
        q = []
        for j, p in enumerate(P):
            a = (P[j] - P[j - 1]).normalized() if j else (P[1] - P[0]).normalized()
            b = (P[j + 1] - P[j]).normalized() if j < len(P) - 1 else a
            sa, sb = ax.cross(a), ax.cross(b)
            s = sa + sb
            s = s.normalized() / max(.5, math.sqrt(max(.01, (1 + sa.dot(sb)) / 2))) if s.length > .01 else sb
            q.append(p + s * off)
        k.pipe(q, r * k.rng.choice((1, 1, .8)), (10, 4), mats[i % len(mats)], lv=lv)


def cuboid(k, w, l, h, rule=None, lv=0, mat=None):
    """Machinery block with one of the substitution rules from Kinnear & Kaplan."""
    rng = k.rng
    rule = rng.randrange(6) if rule is None else rule
    mat = mat or rng.choice(("paint2", "paint2", "dark", "steel", "paint"))
    if not k.hi:
        k.box(w, l, h, min(.012, h * .3), mat=mat, lv=lv); return
    c = min(.008, h * .3)
    if rule == 0:                                   # row of slimmer blocks
        n = rng.choice((3, 4, 5)); k.box(w, l, h * .45, c, mat=mat, lv=1)
        ax = w > l; L = max(w, l)
        for i in range(n):
            o = -L / 2 + L * (i + .5) / n
            with k.at(T(o, 0, 0) if ax else T(0, o, 0)): k.box(L / n * .7 if ax else w * .86, l * .86 if ax else L / n * .7, h, c, mat=mat, lv=1)
    elif rule == 1:                                 # enclosure with raised lid and side ribs
        k.box(w, l, h * .8, c, mat=mat, lv=1)
        k.plate(rrect(w * .74, l * .74, min(w, l) * .12), h * .7, h, c, mat="paint2", lv=1)
        for s in (-1, 1):
            for i in range(3):
                with k.at(T(s * w * .5, (i - 1) * l * .28, 0)): k.box(.012, l * .1, h * .7, .003, mat="steel", lv=1)
    elif rule == 2:                                 # bolted cover
        k.box(w, l, h * .86, c, mat=mat, lv=1)
        k.box(w * .9, l * .9, h * .95, c, mat=mat, lv=1)
        with k.at(T(0, 0, h * .95)): bolts(k, [(sx * w * .38, sy * l * .38) for sx in (-1, 1) for sy in (-1, 0, 1)], .008, .008)
    elif rule == 3:                                 # grid of cylinders
        k.box(w, l, h * .55, c, mat=mat, lv=1)
        r = min(w, l) * .5 / max(1, round(min(w, l) / .07)) * .8
        nx, ny = max(1, int(w / (r * 2.5))), max(1, int(l / (r * 2.5)))
        for i in range(nx):
            for j in range(ny):
                with k.at(T(-w / 2 + w * (i + .5) / nx, -l / 2 + l * (j + .5) / ny, h * .5)): k.cyl(r, h * .5, 14, "steel", c=r * .3, lv=1)
    elif rule == 4:                                 # split with trench and a pipe in it
        a = w > l; L, W = (l, w) if a else (w, l)
        for s in (-1, 1):
            with k.at(T(0, s * L * .29, 0) if a else T(s * L * .29, 0, 0)): k.box(w if a else L * .42, L * .42 if a else l, h, c, mat=mat, lv=1)
        k.box(w * .96, l * .96, h * .4, 0, mat="dark", lv=1)
        k.pipe([(-w / 2, 0, h * .55), (w / 2, 0, h * .55)] if a else [(0, -l / 2, h * .55), (0, l / 2, h * .55)], min(.02, L * .07), (10, 4), "copper", lv=1)
    else:                                           # stepped with vent
        k.box(w, l, h * .6, c, mat=mat, lv=1)
        with k.at(T(0, l * .12, h * .55)): k.box(w * .7, l * .6, h * .45, c, mat="dark", lv=1)
        for i in range(4):
            with k.at(T(0, l * .12 + (i - 1.5) * l * .13, h)): k.box(w * .56, l * .05, .008, .002, mat="steel", lv=1)


def greebles(k, w, l, h=.10, target=.03, mats=None, pipes=True, lo_min=.05, mask=None):
    """Machinery bay on the rect [-w/2, w/2] x [-l/2, l/2].  Only bigger blocks reach the low-poly."""
    rng = k.rng
    cells = [(a - w / 2, b - l / 2, c - w / 2, d - l / 2) for a, b, c, d in tsplit(w, l, target, rng)]
    tall = []
    for x0, y0, x1, y1 in cells:
        cw, cl = x1 - x0 - .014, y1 - y0 - .014
        cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
        if mask and not mask(cx, cy):
            continue
        roll, hh = rng.random(), h * rng.uniform(.35, 1.0)
        lv = 0 if cw * cl > lo_min and hh > h * .22 else 1
        with k.at(T(cx, cy, 0)):
            if cw < .03 or cl < .03:
                k.box(max(cw, .01), max(cl, .01), hh * .4, .003, mat="dark", lv=1)
            elif roll < .42:
                cuboid(k, cw, cl, hh, lv=lv); tall.append((cx, cy, hh))
            elif roll < .56:
                vent(k, cw, cl, h * .3, lv=1)
            elif roll < .66 and min(cw, cl) > .07:
                fan(k, min(cw, cl) * .46, h * .35, lv=lv)
            elif roll < .78 and max(cw, cl) > 1.6 * min(cw, cl):
                if cl > cw: tank(k, cw * .36, cl * .92, lv=lv)
                else:
                    with k.at(Rz(90)): tank(k, cl * .36, cw * .92, lv=lv)
            elif roll < .88:
                hatch(k, cw * .94, cl * .94, .02, "paint2")
            else:
                grille(k, cw * .94, cl * .94, h * .2) if k.hi else None
    if pipes:
        for _ in range(max(2, int(w * l / .12))):
            if len(tall) < 2: break
            a, b = rng.sample(tall, 2)
            z = h * rng.uniform(.25, .6)
            r = rng.choice((.008, .011, .014))
            path = [(a[0], a[1], z), (a[0], b[1], z), (b[0], b[1], z)]
            if abs(a[0] - b[0]) < .05 or abs(a[1] - b[1]) < .05: path = [path[0], path[2]]
            if (Vector(path[0]) - Vector(path[-1])).length > .08:
                k.pipe(path, r, (10, 4), rng.choice(("copper", "steel", "dark", "red")), lv=1, collars=True)


def windows(k, n, w=.030, h=.016, gap=.024, lit=.7, frame_mat="dark"):
    """Row of small windows along local X, on the plane z = 0."""
    L = n * (w + gap)
    k.box(L + .02, h * 2.1, .006, .002, mat=frame_mat, lv=1)
    for i in range(n):
        with k.at(T(-L / 2 + (w + gap) * (i + .5), 0, .003)):
            k.box(w, h, .005, .001, mat="window" if k.rng.random() < lit else "black", lv=1, rnd=k.rng.random())


def lamp(k, r=.018, mat="light"):
    k.cyl(r * 1.5, r * .8, 14, "dark", c=r * .2, lv=1)
    k.lathe([(r, r * .5), (r, r * .9), (r * .6, r * 1.4)], 14, mat, lv=1)


def dome(k, r, mat="paint", lv=0):
    k.cyl(r * 1.12, r * .3, (32, 10), "dark", c=r * .06, lv=lv)
    st = 8 if k.hi else 3
    k.lathe([(r * math.cos(a), r * .25 + r * math.sin(a)) for a in [math.pi / 2 * i / st * .96 for i in range(st + 1)]], (32, 10), mat, lv=lv)
    k.lathe([(r * 1.012, r * .27), (r * 1.012, r * .36), (r * .96, r * .4)], 32, "dark", lv=1)


def mast(k, h, r=.018, arms=2, lv=0):
    k.cyl(r * 2.2, r * 2.5, (12, 6), "dark", c=r * .6, lv=lv)
    k.cyl(r, h * .6, (10, 5), "steel", r2=r * .7, lv=lv)
    k.cyl(r * .5, h, (8, 4), "steel", r2=r * .2, lv=lv)
    for i in range(arms):
        z = h * (.42 + .2 * i); w = h * (.30 - .08 * i)
        with k.at(T(0, 0, z)):
            k.box(w, r * 1.1, r * .9, .003, mat="steel", lv=lv, c_lo=False)
            for s in (-1, 1):
                with k.at(T(s * w * .46, 0, 0)): k.cyl(r * .45, h * .16, 8, "dark", lv=1)
    with k.at(T(0, 0, h)): k.cyl(r * .8, r * 1.4, 10, "red", c=r * .3, lv=1)


def dish(k, r, lv=0):
    k.cyl(r * .22, r * .5, (14, 6), "dark", c=.005, lv=lv)
    with k.at(T(0, 0, r * .45), Rx(28)):
        prof = [(r * .15, 0), (r * .6, r * .12), (r, r * .34), (r * .985, r * .37), (r * .56, r * .16), (r * .08, r * .07)]
        k.lathe(prof if k.hi else [prof[0], prof[2], prof[5]], (36, 12), "paint", lv=lv)
        for a in (0, 120, 240):
            with k.at(Rz(a)): k.pipe([(r * .7, 0, r * .2), (0, 0, r * .62)], r * .02, (6, 3), "steel", lv=1)
        with k.at(T(0, 0, r * .55)): k.cyl(r * .08, r * .14, 12, "dark", c=.003, lv=1)


def radar_bar(k, w, lv=0):
    """Rotating slab radar."""
    k.cyl(w * .09, w * .22, (16, 6), "dark", c=.006, lv=lv)
    with k.at(T(0, 0, w * .2), Rx(-14)):
        k.box(w, w * .10, w * .24, .012, .01, mat="paint", lv=lv)
        with k.at(T(0, w * .05, w * .02), Rx(-90)):
            for i in range(9):
                with k.at(T((i - 4) * w * .1, -w * .10, 0)): k.box(w * .07, w * .17, .008, .002, mat="dark", lv=1)


# ---------------------------------------------------------------- thruster
def thruster(k, r, l, petals=16):
    """Main engine: axis along -Y, mounting plane at y = 0, nozzle lip at y = -l."""
    with k.at(Rx(90)):
        # casing, throat and nozzle; interior really is hollow
        k.lathe([(r * 1.10, -.04), (r * 1.12, l * .10), (r * 1.12, l * .34), (r * 1.02, l * .42), (r * .94, l * .46), (r * .98, l * .55), (r * 1.0, l * .92), (r * .97, l),
                 (r * .90, l), (r * .86, l * .9), (r * .74, l * .55), (r * .52, l * .30), (r * .50, l * .26), (r * .12, l * .26)], (64, 32),
                ["paint2", "paint2", "paint2", "dark", "dark", "nozzle", "nozzle", "nozzle", "nozzle", "nozzle", "glow", "glow", "glow", "glow"])
        # centre spike
        k.lathe([(r * .24, l * .22), (r * .22, l * .42), (r * .05, l * .74)], (32, 12), ["nozzle", "nozzle", "nozzle"])
        # injector rings and vanes
        for rr, z in ((.60, .40), (.80, .68)):
            k.lathe([(r * rr, l * z), (r * (rr + .035), l * z), (r * (rr + .035), l * (z + .03)), (r * rr, l * (z + .03))], 48, "steel", lv=1, closed=True)
        for i in range(8):
            with k.at(Rz(i * 45), T(r * .37, 0, l * .30)): k.box(r * .28, .012, l * .12, .003, mat="dark", lv=1)
        # petals
        for i in range(petals):
            a = 360 / petals
            with k.at(Rz(i * a), T(r * .985, 0, l * .54), Ry(1.5)):
                k.box(.028, 2 * math.pi * r / petals * .80, l * .43, .006, mat="nozzle", lv=0)
                with k.at(T(.014, 0, l * .02)): k.box(.022, 2 * math.pi * r / petals * .22, l * .22, .004, mat="dark", lv=1)
        # casing plates, clamps, bolts
        for i in range(10):
            with k.at(Rz(i * 36 + 18), T(r * 1.105, 0, l * .06)):
                k.box(.045, 2 * math.pi * r / 10 * .84, l * .25, .010, mat="paint" if i % 3 else "team", lv=0)
        for z in (.355, .02):
            with k.at(T(0, 0, l * z)): k.lathe([(r * 1.15, 0), (r * 1.15, .022), (r * 1.10, .028), (r * 1.10, 0)], 48, "steel", lv=1, closed=True)
        for i in range(24):
            with k.at(Rz(i * 15), T(r * 1.15, 0, l * .355 + .011), Ry(90)): k.cyl(.007, .007, 6, "dark", lv=1)
        # fuel lines over the casing
        for a in (35, 60, 120, 150, 250, 290):
            with k.at(Rz(a)):
                k.pipe([(r * 1.0, 0, -.03), (r * 1.20, 0, l * .02), (r * 1.20, 0, l * .30), (r * 1.02, 0, l * .44)], .013, (10, 4), "copper" if a % 20 else "dark", lv=1, collars=False)


# ---------------------------------------------------------------- turrets
def ball_mount(k, r, h, teeth=36):
    k.lathe([(r * 1.16, 0), (r * 1.16, h * .3), (r * 1.08, h * .42), (r * 1.0, h * .42), (r * 1.0, h)], (48, 24), ["paint2", "paint2", "paint2", "dark", "dark"])
    for i in range(teeth):
        with k.at(Rz(i * 360 / teeth), T(r * 1.0, 0, h * .45)): k.box(.018, .022, h * .35, .003, mat="steel", lv=1)
    bolt_ring(k, r * 1.12, 20, .009, z=h * .36)


def gun(k, r, l, brake=True, mat="steel"):
    """Barrel along +Y from y = 0."""
    with k.at(Rx(-90)):
        k.lathe([(r * 1.75, 0), (r * 1.75, l * .16), (r * 1.35, l * .19), (r * 1.35, l * .42), (r, l * .45), (r * .92, l * (.86 if brake else 1.0))], (24, 16),
                ["paint2", "paint2", "dark", "dark", mat, mat])
        if brake:
            k.lathe([(r * .9, l * .84), (r * 1.4, l * .855), (r * 1.4, l * .985), (r * 1.25, l), (r * .62, l), (r * .60, l * .93)], (24, 12),
                    ["dark", "dark", "dark", "steel", "black", "black"])
            for i in range(3):
                with k.at(T(0, 0, l * (.875 + .035 * i))):
                    for a in (0, 90): 
                        with k.at(Rz(a)): k.box(r * 3.0, r * .8, l * .016, .002, mat="black", lv=1)
        for z in (.20, .30, .40):
            with k.at(T(0, 0, l * z)): k.lathe([(r * 1.5, 0), (r * 1.5, l * .02), (r * 1.3, l * .025), (r * 1.3, 0)], 24, "steel", lv=1, closed=True)


def turret_heavy(k, s, team="paint", elev=3):
    """Twin-gun armoured turret, about 1.1 s wide, barrels along +Y."""
    with k.at(Sc(s)):
        ball_mount(k, .42, .13)
        with k.at(T(0, 0, .12)):
            # gun house: faceted armour
            b = [(-.40, -.50), (.40, -.50), (.50, -.30), (.50, .12), (.36, .36), (-.36, .36), (-.50, .12), (-.50, -.30)]
            k.plate(b, 0, .10, .02, .03, mat="dark")
            t = [(-.33, -.44), (.33, -.44), (.42, -.27), (.42, .02), (.27, .20), (-.27, .20), (-.42, .02), (-.42, -.27)]
            k.loft([[(x, y, .08) for x, y in ccw(b)], [(x * .985, y * .985, .16) for x, y in ccw(b)], [(x, y, .37) for x, y in ccw(t)]], "paint2")
            # applique plates
            k.plate(inset(t, .035), .35, .405, .014, mat=team)
            for sx in (-1, 1):
                k.hull([(sx * .505, -.26, .13), (sx * .505, .08, .13), (sx * .44, -.24, .34), (sx * .44, .0, .34),
                        (sx * .555, -.24, .13), (sx * .555, .06, .13), (sx * .475, -.22, .34), (sx * .475, -.02, .34)], "paint")
                k.hull([(sx * .50, .14, .13), (sx * .37, .36, .13), (sx * .42, .06, .34), (sx * .29, .22, .34),
                        (sx * .535, .165, .13), (sx * .395, .40, .13), (sx * .45, .085, .34), (sx * .315, .255, .34)], "paint", lv=1)
                # range finder ears
                with k.at(T(sx * .47, -.33, .24)):
                    k.box(.13, .17, .12, .018, .018, mat="paint")
                    with k.at(T(0, .085, .06), Rx(-90)): k.cyl(.036, .02, (20, 6), "dark", lv=1); k.cyl(.027, .026, 20, "black", lv=1)
            # roof details
            with k.at(T(-.17, -.16, .40)): round_hatch(k, .10); k.cyl(.10, .026, (0, 12), c=.012, lv=-1)
            with k.at(T(.17, -.17, .40)): vent(k, .18, .22, .04)
            with k.at(T(.17, .06, .40)): hatch(k, .16, .12)
            with k.at(T(-.17, .06, .40)): dome(k, .045, "black", lv=1)
            with k.at(T(0, -.27, .405)): k.box(.10, .2, .05, .012, mat="paint2")
            for y in (-.45,):
                with k.at(T(0, y, .16), Rx(72)): vent(k, .5, .16, .03, lv=1)
            for x in (-.30, .30):
                with k.at(T(x, -.36, .40)): mast(k, .28, .007, 0, lv=1)
            for i in range(5):                       # handrail and steps
                with k.at(T(-.515, -.2 + i * .06, .25)): k.box(.03, .008, .008, 0, mat="steel", lv=1)
            # mantlet and guns
            with k.at(T(0, .20, .20), Rx(elev)):
                k.hull([(sx * .26, y, z) for sx in (-1, 1) for y, z in ((-.05, -.13), (.12, -.10), (.17, .0), (.12, .10), (-.05, .14))], "dark")
                for sx in (-1, 1):
                    with k.at(T(sx * .135, .12, 0)): gun(k, .040, .86)
                    with k.at(T(sx * .135, .08, .085), Rx(-90)): k.cyl(.018, .22, (12, 4), "steel", c=.004, lv=1)
                    k.pipe([(sx * .22, 0, .1), (sx * .24, .1, .1), (sx * .20, .22, .02)], .010, (8, 3), "red", lv=1)


def turret_light(k, s, mat="paint"):
    """Small twin point-defence mount."""
    with k.at(Sc(s)):
        ball_mount(k, .22, .10, 24)
        with k.at(T(0, 0, .09)):
            k.loft([[(x, y, 0) for x, y in rrect(.42, .50, .08)], [(x, y - .01, .10) for x, y in rrect(.44, .52, .09)], [(x, y - .05, .24) for x, y in rrect(.28, .30, .06)]], mat)
            with k.at(T(0, -.05, .235)): hatch(k, .16, .18)
            for sx in (-1, 1):
                with k.at(T(sx * .26, -.04, .02)): k.box(.11, .30, .17, .02, mat="paint2")
                with k.at(T(sx * .26, -.06, .19)): vent(k, .08, .2, .015, lv=1)
                with k.at(T(sx * .10, .18, .12), Rx(5)): gun(k, .024, .55)
            with k.at(T(0, .24, .10), Rx(-90)): k.cyl(.035, .03, 18, "black", c=.006, lv=1)


# ---------------------------------------------------------------- decals (paint-thin floaters, high-poly only)
def text(k, s, size, mat="white", at=(0, 0)):
    """Stencil text centred at `at`, reading along local +X; never mirrored."""
    k.rng.random()
    if not k.hi: return
    import bpy
    c = bpy.data.curves.new("txt", "FONT"); c.body = s; c.size = size; c.align_x = "CENTER"; c.align_y = "CENTER"
    c.resolution_u = 2; c.space_character = 1.08
    o = bpy.data.objects.new("txt", c)
    me = o.to_mesh()
    flip = -1 if k.stack[-1].determinant() < 0 else 1
    v = [(q.co.x * flip + at[0], q.co.y + at[1], .0016) for q in me.vertices]
    f = []
    for q in me.polygons:
        q = list(q.vertices)
        s = sum(v[q[i - 1]][0] * v[q[i]][1] - v[q[i]][0] * v[q[i - 1]][1] for i in range(len(q)))
        f.append(q if s > 0 else q[::-1])
    if f: k.raw(v, f, mat, 1)
    o.to_mesh_clear(); bpy.data.objects.remove(o); bpy.data.curves.remove(c)


def hazard(k, w, l, n=None):
    """Yellow / black diagonal stripes on a w x l strip."""
    if not k.hi: return
    k.raw([(-w / 2, -l / 2, .0012), (w / 2, -l / 2, .0012), (w / 2, l / 2, .0012), (-w / 2, l / 2, .0012)], [[0, 1, 2, 3]], "yellow", 1)
    n = n or max(2, int(w / (l * 1.3)))
    p = w / n
    for i in range(n):
        x = -w / 2 + p * i
        q = [(x, -l / 2), (x + p * .5, -l / 2), (min(w / 2, x + p * .5 + l * .6), l / 2), (min(w / 2, x + l * .6), l / 2)]
        k.raw([(a, b, .002) for a, b in q], [[0, 1, 2, 3]], "black", 1)


def stripe(k, w, l, mat="white"):
    k.raw([(-w / 2, -l / 2, .0012), (w / 2, -l / 2, .0012), (w / 2, l / 2, .0012), (-w / 2, l / 2, .0012)], [[0, 1, 2, 3]], mat, 1)
