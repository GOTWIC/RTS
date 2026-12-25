"""Conqueror: broad boarding carrier.  Two jointed grapple arms hold the target, a telescopic docking ram goes in between,
eight troop modules ride on the deck."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from hs import *
import parts as P
from asm import *

NAME = "Ship_Conqueror"; LEN = 9.8; HEAT = (-4.05, -4.85); SOOT = (-2.6, -4.3)
HULL = Shell([(y, [(0, z), (d, z), (s, sz), (s, lz), (b, kz), (0, kz)]) for y, d, z, s, sz, lz, b, kz in (
    (1.35, 1.05, .40, 1.62, .10, -.22, 1.10, -.50),
    (.55, 1.38, .54, 2.20, .16, -.32, 1.50, -.68),
    (-1.0, 1.45, .58, 2.42, .18, -.36, 1.70, -.76),
    (-2.8, 1.45, .58, 2.42, .18, -.36, 1.70, -.76),
    (-3.80, 1.25, .48, 2.05, .10, -.26, 1.40, -.56))])


def module(k, i, w=1.06, l=.62, h=.42):
    """Troop module, long side across the ship: armoured capsule on rails with door, windows, retro nozzles."""
    c = .11
    s = lambda x, d: [(x, -l / 2 + c + d, d), (x, l / 2 - c - d, d), (x, l / 2 - d, c + d), (x, l / 2 - d, h * .62), (x, l / 2 - c * 1.25, h - d), (x, -l / 2 + c * 1.25, h - d), (x, -l / 2 + d, h * .62), (x, -l / 2 + d, c + d)]
    k.loft([s(-w / 2, .05), s(-w / 2 + .06, 0), s(w / 2 - .06, 0), s(w / 2, .05)], "paint2")
    # roof armour in two plates, the outer one in team colour on every second module
    m = "team" if i % 2 == 0 else "paint"
    for x0, x1, mat in ((-w / 2 + .07, .06, "paint"), (.09, w / 2 - .07, m)):
        k.plate([(x0, -l / 2 + .15), (x1, -l / 2 + .15), (x1, l / 2 - .15), (x0, l / 2 - .15)], h - .01, h + .045, .014, mat=mat, side="paint2")
        with k.at(T((x0 + x1) / 2, 0, h + .045)):
            P.bolts(k, [(sx * ((x1 - x0) / 2 - .04), sy * (l / 2 - .19)) for sx in (-1, 1) for sy in (-1, 1)], .012, .009)
    with k.at(T(-.21, 0, h + .044)): P.hatch(k, .26, .22, .022)
    for s_ in (-1, 1):                                    # sloped flanks: number plate and vents
        a = frame((.0, s_ * (l / 2 - .07), h * .81), (1, 0, 0), (0, s_ * h * .38, .14 * 1.0 - .0))
        with k.at(a):
            with k.at(T(.26, 0, .0)): P.vent(k, .28, .10, .02, lv=1)
            with k.at(T(-.24, 0, .004)): P.windows(k, 5, .032, .02, .024, .8)
        for x in (-.36, .36):                             # clamps on the rails
            with k.at(T(x, s_ * (l / 2 - .01), 0)): k.box(.10, .07, h * .44, .014, mat="steel", lv=0); k.box(.14, .10, h * .16, .010, mat="dark", lv=1)
    with k.at(T(w / 2 - .01, 0, h * .42), Ry(90)):        # door towards the shoulder
        k.plate(rrect(h * .60, l * .62, .05), 0, .035, .012, mat="paint", side="paint2")
        k.box(h * .38, .018, .042, .003, mat="black", lv=1)
        for y in (-.13, .13):
            with k.at(T(0, y, .035)): k.box(h * .36, .10, .012, .004, mat="paint2", lv=1)
        with k.at(T(-h * .36, 0, .03)): P.lamp(k, .016)


def build(k):
    # ------------------------------------------------------------------ hull
    k.group("hull")
    HULL.body(k)
    y0, y1 = 1.32, -3.78

    def half(sd):
        HULL.strip(k, 0, y0, y1, .42, ["paint2"] * 4 + ["paint"], h=(.012, .028), skip=0, lv=0)
        HULL.strip(k, 1, y0, y1, .50, ["paint"] * 5 + ["paint2"], h=(.018, .045), skip=0, skew=.22)
        HULL.strip(k, 2, y0, y1, .20, ["paint"] * 2 + ["paint2"] * 2, h=(.012, .03), skip=.10, lv=1)
        HULL.strip(k, 3, y0, y1, .40, ["paint2"] * 3 + ["paint"], h=(.012, .03), lv=1)
        HULL.strip(k, 4, y0, y1, .8, ["paint2"] * 3 + ["dark"], h=(.012, .03), lv=1)
        HULL.armour(k, 1, .10, .92, 1.22, .62, .08, "team", .22)
        HULL.armour(k, 1, .08, .90, .46, -.52, .09, "paint", .22, part=lambda q: P.vent(q, .36, .20, .03, lv=1))
        HULL.armour(k, 1, .08, .62, -.66, -1.66, .08, "paint2", .22, part=lambda q: [_h(q, (i - 1) * .27) for i in range(3)])
        HULL.armour(k, 1, .08, .90, -1.80, -2.62, .09, "paint", .22)
        HULL.armour(k, 1, .10, .92, -2.76, -3.50, .08, "team", .22)
        for y, n in ((.85, 6), (-3.45, 6)):
            with k.at(HULL.on(2, .45, y, .022)): P.windows(k, n)
        # module rails and conduits down the deck
        for x in (.28, 1.30):
            k.pipe([(x, 1.10, .50), (x, .5, .60), (x, -2.30, .635)], .030, (10, 5), "steel")
        for x, r, m in ((.115, .022, "copper"), (.175, .018, "dark")):
            k.pipe([(x, 1.15, .47), (x, .52, .585), (x, -.3, .605), (x, -2.35, .62)], r, (10, 5), m, collars=True)

    def _h(q, x):
        with q.at(T(x, 0, 0)): P.hatch(q, .20, .26, .025, "paint2", lv=0)
    k.both(half)
    with k.at(T(0, .92, .47), Rx(9)): P.greebles(k, 1.5, .46, .12, .030, lo_min=.004)

    # ------------------------------------------------------------------ troop modules
    k.group("modules")
    for sx in (-1, 1):
        for i in range(4):
            with k.at(T(sx * .80, .28 - i * .70, .63), Sc(sx, 1, 1)):
                module(k, i)
                with k.at(T(.29, 0, .4665), Rz(0)): P.text(k, "%d" % (i * 2 + (2 if sx > 0 else 1)), .26, "white")

    # ------------------------------------------------------------------ side armour skirts
    k.group("skirts")

    def skirt(sd):
        sl = (-.09, 0, 2.5, 0); z0, z1 = -.32, .10
        q = [(2.28, -.05), (2.62, -.12), (3.08, -.78), (3.08, -2.80), (2.70, -3.46), (2.28, -3.46)]
        slab(k, q, z0, z1, sl, rimw=lambda n, m: n.x > -.5)
        inner = inset(ccw(q), .055)
        for t in cut_poly(inner, (2.70, 9), (2.70, -9)):
            out = centre(t)[0] > 2.70
            for u in (cut_poly(t, (-9, -1.80), (9, -1.80)) if out else [t]):
                deck(k, u, z1, .40, "team" if out and centre(u)[1] > -1.8 else "paint", "paint2", 0 if out else .3, slope=sl, detail=.9)
        for y in (-.62, -3.10):
            with k.at(T(3.0 if y > -1 else 2.86, y, .13 - .09 * .45)): P.lamp(k, .024)
        for y in (-1.10, -2.45):
            with k.at(T(2.40, y, .12)): P.cuboid(k, .22, .46, .12, 1, mat="paint2")
    k.both(skirt)

    # ------------------------------------------------------------------ grapple arms
    for sx, nm in ((1, "armR"), (-1, "armL")):
        k.group(nm)
        with k.at(Sc(sx, 1, 1)): arm(k)

    # ------------------------------------------------------------------ docking ram
    k.group("ram")
    with k.at(T(0, 1.20, -.04), Rx(-90)):
        k.lathe([(1.04, -.30), (1.04, .10), (.98, .18), (.98, .42), (.86, .48)], (72, 32), ["paint2", "paint2", "paint", "paint2", "dark"])
        for i in range(12):
            with k.at(Rz(i * 30 + 15), T(1.02, 0, -.08), Ry(90)): k.box(.30, .34, .05, .014, mat="team" if i in (2, 3) else "paint" if i % 2 else "paint2", side="paint2")
        for i in range(9):                                                 # bellows
            with k.at(T(0, 0, .46 + i * .085)): k.lathe([(.74, 0), (.82, .030), (.82, .050), (.74, .080)], (64, 28), "dark", lv=0 if i % 2 == 0 else 1)
        k.cyl(.75, 1.30, (64, 28), "dark")
        for i in range(6):                                                 # guide cylinders
            with k.at(Rz(i * 60)): strut(k, (.90, 0, .30), (.90, 0, 1.34), .055, "paint2")
        # head: ring with cutting teeth, soft seal, lit air lock
        k.lathe([(.80, 1.18), (.99, 1.24), (.99, 1.52), (.92, 1.60), (.80, 1.62), (.80, 1.72), (.70, 1.76), (.62, 1.76), (.58, 1.50), (.10, 1.46)], (72, 36),
                ["dark", "paint", "paint2", "steel", "dark", "steel", "steel", "dark", "black", "black"])
        k.lathe([(.575, 1.50), (.565, 1.535), (.535, 1.535), (.525, 1.48)], 64, "light", lv=1, closed=True)
        for i in range(8):                                                 # iris door
            with k.at(Rz(i * 45), T(.27, .05, 1.465), Rz(24)): k.box(.44, .20, .03, .006, mat="paint2" if i % 2 else "steel", lv=1)
        for i in range(12):
            with k.at(Rz(i * 30)):
                k.hull([(x, sy * y, z) for sy in (-1, 1) for x, y, z in ((.86, .10, 1.56), (.98, .11, 1.50), (.84, .045, 1.88), (.90, .045, 1.88))], "steel")
                with k.at(T(.985, 0, 1.38), Ry(90)): k.box(.20, .26, .03, .010, mat="team" if i % 3 == 0 else "paint2", side="paint2", lv=0 if i % 3 == 0 else 1)
        for a in (45, 135, 225, 315):
            with k.at(Rz(a), T(.78, 0, 1.70), Rx(0)): P.lamp(k, .030)
    k.hull([(sx * x, y, z) for sx in (-1, 1) for x, y, z in ((1.0, 1.0, .30), (.80, 1.0, .62), (.62, 1.62, .90), (.78, 1.62, .62), (.62, 1.25, .92), (.70, .92, .60))], "paint2")
    k.plate(sym([(0, 1.08), (.54, 1.10), (.54, 1.56), (0, 1.56)]), .89, .95, .016, mat="team", side="paint2")
    with k.at(T(0, 1.33, .95)): P.vent(k, .42, .22, .03, lv=1)

    # ------------------------------------------------------------------ stern castle
    k.group("castle")
    q = sym([(0, -2.52), (1.02, -2.52), (1.34, -2.84), (1.34, -3.52), (1.05, -3.86), (0, -3.86)])
    slab(k, q, .52, .98, rimw=lambda n, m: True)
    deck(k, inset(ccw(q), .06), .98, .34, "paint", "paint2", .3, detail=1.0)
    zt = tower(k, sym([(0, -2.70), (.44, -2.72), (.64, -2.98), (.64, -3.32), (.50, -3.50), (0, -3.50)]), 1.0, .50, roof=.10, win=.048)
    k.plate(sym([(0, -2.84), (.18, -2.84), (.18, -3.40), (0, -3.40)]), zt - .01, zt + .03, .01, mat="team")
    with k.at(T(0, -3.22, zt + .03)): P.radar_bar(k, .52)
    with k.at(T(.42, -3.04, zt)): P.dome(k, .085)
    with k.at(T(-.42, -3.22, zt)): P.mast(k, .52, .013, 2)
    with k.at(T(-.40, -2.94, zt)): P.hatch(k, .17, .17)
    with k.at(T(0, -3.68, 1.02)): P.greebles(k, 1.5, .26, .14, .020, lo_min=.004)
    for sx in (-1, 1):
        with k.at(T(sx * 1.00, -3.10, 1.02)): P.tank(k, .085, .56, "paint")
        with k.at(T(sx * .80, -2.62, 1.02)): P.cuboid(k, .30, .13, .12, 1, mat="paint2")
    for sx, nm in ((1, "pdR"), (-1, "pdL")):
        k.group(nm)
        with k.at(HULL.on(1, .42, -2.32, .08, (0, 1, 0)), Rz(-90)): k.cyl(.33, .14, (40, 16), "paint2", c=.03)
        p = HULL.on(1, .42, -2.32, .08).translation
        with k.at(T(sx * p.x, p.y, p.z + .10), Rz(-sx * 10)): P.turret_light(k, 1.05)

    # ------------------------------------------------------------------ engines
    k.group("stern")
    k.plate(sym([(0, -3.70), (2.02, -3.70), (1.90, -4.04), (0, -4.10)]), -.50, .44, .06, .06, mat="paint2")
    with k.at(T(0, -3.95, .44)): P.greebles(k, 2.4, .20, .10, .018, lo_min=.004)
    for sx in (-1, 1):
        k.hull([(sx * x, y, z) for x, y, z in ((1.10, -3.72, .44), (2.02, -3.72, .40), (1.10, -4.24, .46), (1.92, -4.22, .40), (1.14, -3.74, .54), (1.96, -3.74, .50), (1.14, -4.20, .53), (1.86, -4.18, .47))], "paint")
        with k.at(frame((sx * 1.98, -3.87, -.05), (0, 1, 0), (sx, -.35, 0))): P.vent(k, .24, .46, .03)
    for i, (x, r) in enumerate(((-1.50, .44), (1.50, .44), (-.52, .46), (.52, .46))):
        k.group("eng%d" % i)
        with k.at(T(x, -4.02, -.02)): P.thruster(k, r, .86)

    # ------------------------------------------------------------------ belly and lettering
    k.group("belly")
    k.plate(sym([(0, .8), (.8, .6), (1.1, -.2), (1.1, -2.8), (.8, -3.4), (0, -3.5)]), -.96, -.68, .08, .10, mat="paint2")
    for y in (.0, -1.3, -2.6):
        with k.at(T(0, y, -.95), Rx(180)): P.cuboid(k, 1.2, .9, .08, 1, mat="paint")
    k.group("hull")

    def deco(sd):
        with k.at(HULL.on(1, .55, -3.13 - .12, .083, (0, -1, 0))): P.text(k, "C-31", .20, "white")
        with k.at(HULL.on(1, .52, .92 - .11, .083, (0, -1, 0))): P.text(k, "GRIP", .11, "white")
        with k.at(HULL.on(1, .78, -.03 - .15, .093, (0, 1, 0))): P.hazard(k, .7, .06)
    k.both(deco)


def arm(k):
    z0, z1 = -.34, .30
    up = [(1.62, .42), (2.55, .10), (3.28, 1.25), (3.30, 1.90), (2.55, 1.98)]
    lo = [(2.52, 2.00), (3.38, 1.92), (3.44, 2.70), (3.10, 3.45), (2.52, 3.60), (2.36, 2.85)]
    slab(k, up, z0, z1, rimw=lambda n, m: True, win=False)
    deck(k, inset(ccw(up), .06), z1, .42, "paint", "paint2", .2, angle=32, detail=.9)
    slab(k, lo, z0 + .04, z1 + .02, rimw=lambda n, m: True, win=False)
    for t in cut_poly(inset(ccw(lo), .06), (2.90, -9), (2.90, 9)):
        deck(k, t, z1 + .02, .40, "team" if centre(t)[0] > 2.9 else "paint", "paint2", 0, angle=-8, detail=.9)
    # joints: big bolted drums
    for x, y, r in ((2.18, .52, .44), (2.93, 1.96, .50), (2.74, 3.52, .38)):
        with k.at(T(x, y, 0)):
            k.lathe([(r * .92, -.46), (r, -.42), (r, .42), (r * .90, .48), (r * .62, .48), (r * .58, .53), (r * .20, .53), (r * .18, .57)], (64, 24),
                    ["paint2", "paint2", "steel", "paint2", "dark", "steel", "steel", "dark"])
            P.bolt_ring(k, r * .76, 14, .020, z=.48)
            for i in range(10):
                with k.at(Rz(i * 36), T(r, 0, 0), Ry(90)): k.box(.34, r * .30, .02, .006, mat="dark" if i % 2 else "paint", lv=1)
    # hydraulics on top and at the inner side
    strut(k, (2.44, .72, .48), (2.86, 1.64, .50), .085, "paint")
    strut(k, (1.66, 1.20, .02), (2.46, 2.50, .02), .115, "paint2")
    strut(k, (3.02, 2.24, .50), (2.84, 3.26, .48), .075, "paint")
    P.bundle(k, [(1.95, .85, .36), (2.35, 1.35, .40), (2.52, 1.90, .44), (2.60, 2.55, .40), (2.62, 3.1, .38)], .026, 3, lv=0)
    # claw: hardened hook with teeth, armour on its back
    hook = [(2.98, 3.52), (2.96, 3.98), (2.42, 4.52), (1.46, 4.92), (1.18, 4.84), (1.10, 4.66)]
    inn = [(2.46, 3.44), (2.30, 3.82), (1.98, 4.08), (1.50, 4.36), (1.22, 4.52), (1.10, 4.60)]
    zz = (.24, .27, .25, .19, .12, .05)
    k.loft([[(a[0], a[1], -z * .7), (a[0], a[1], z * .7), (a[0] * .7 + b[0] * .3, a[1] * .7 + b[1] * .3, z), (b[0], b[1], z * .55), (b[0], b[1], -z * .55), (a[0] * .7 + b[0] * .3, a[1] * .7 + b[1] * .3, -z)] for a, b, z in zip(hook, inn, zz)], "paint2")
    for i in range(1, 4):                                    # back plates
        a, b = Vector((*hook[i], 0)), Vector((*hook[i + 1], 0)) if i < 3 else Vector((1.24, 4.90, 0)); z, zb = zz[i], zz[i + 1]
        n = Vector(((b - a).y, -(b - a).x, 0)).normalized(); n = -n if n.y < 0 else n
        a2, b2 = a + (b - a) * .06, b - (b - a) * .06; c = Vector((*inn[i], 0)) - a; d = Vector((*inn[i + 1], 0)) - b
        k.hull([(*(p + v * f)[:2], zq) for p, v, zz_ in ((a2, c, z), (b2, d, zb)) for f, zq in ((-.03, zz_ * .72), (.52, zz_ * .92), (-.02, zz_ * .72 + .055), (.50, zz_ * .92 + .055))], "team" if i < 3 else "paint")
    for i in range(5):                                       # teeth on the inside
        t = i / 4; p = Vector((2.16, 3.95, 0)).lerp(Vector((1.30, 4.46, 0)), t); s = .16 - .05 * t
        n = Vector((-.52, -.86, 0)); u = Vector((.86, -.52, 0))
        k.hull([tuple(p + u * a + n * b + Vector((0, 0, c))) for a, b, c in ((-s * .6, -.05, -.10), (s * .6, -.05, -.10), (-s * .6, -.05, .10), (s * .6, -.05, .10), (.0, s * 1.25, -.03), (.0, s * 1.25, .03))], "steel")
    with k.at(T(2.60, 4.06, .29)): P.lamp(k, .032)
    with k.at(T(3.18, 2.72, .39)): P.lamp(k, .024)


EMPTIES = {"Engine_0": (-1.50, -4.92, -.02), "Engine_1": (1.50, -4.92, -.02), "Engine_2": (-.52, -4.92, -.02), "Engine_3": (.52, -4.92, -.02),
           "Muzzle_0": (-1.98, -1.5, .78), "Muzzle_1": (1.98, -1.5, .78), "BoardPoint": (0, 3.1, -.04),
           "Grip_0": (-1.12, 4.65, 0), "Grip_1": (1.12, 4.65, 0)}                 # tips of the claws, start of the capture beams
