"""Support: repair ship.  Open working dock at the front between two folding cranes, cable spools and a drone rack in the middle,
flood lights everywhere.  Small ship: fewer, bigger shapes."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from hs import *
import parts as P
from asm import *

NAME = "Ship_Support"; LEN = 7.4; FINE = 0.06; HEAT = (-3.15, -3.80); SOOT = (-1.9, -3.4)
HULL = Shell([(y, [(0, z), (d, z), (s, sz), (s, lz), (b, kz), (0, kz)]) for y, d, z, s, sz, lz, b, kz in (
    (1.25, .52, .30, .86, .06, -.20, .52, -.40),
    (.55, .66, .40, 1.12, .10, -.26, .70, -.52),
    (-1.6, .70, .42, 1.20, .12, -.28, .76, -.56),
    (-2.6, .62, .38, 1.06, .08, -.24, .66, -.48),
    (-2.95, .54, .32, .92, .04, -.20, .56, -.40))])


def spool(k, r, w, wire="copper"):
    """Cable drum, axis across the ship, resting on z = 0."""
    with k.at(T(-w / 2, 0, r * 1.08), Ry(90)):
        k.lathe([(r * .30, -.05), (r, -.02), (r, .05), (r * .80, .06), (r * .80, w - .06), (r, w - .05), (r, w + .02), (r * .30, w + .05)], (64, 24),
                ["steel", "team", "paint2", wire, "paint2", "team", "steel"])
        if k.hi:
            n = int((w - .12) / .034)
            for i in range(n):
                with k.at(T(0, 0, .06 + (w - .12) * (i + .5) / n)): k.lathe([(r * .79, -.017), (r * .825, 0), (r * .79, .017)], 56, wire, lv=1)
        for z, s in ((-.02, -1), (w + .02, 1)):
            for a in range(0, 360, 60):
                with k.at(Rz(a), T(r * .64, 0, z)): k.box(r * .42, r * .16, .03, .006, mat="paint2", lv=1) if s > 0 else None
                with k.at(Rz(a + 30), T(r * .64, 0, z + (.004 if s > 0 else -.008))): k.cyl(r * .13, .012, 20, "black", lv=1)
    for s in (-1, 1):
        k.hull([(s * (w / 2 + x), y, z) for x in (.045, .115) for y, z in ((-r * .7, 0), (r * .7, 0), (-.08, r * 1.22), (.08, r * 1.22))], "paint2")


def drone(k):
    """Repair drone, 0.42 long, parked nose forward."""
    k.loft([[(x, y, z) for x, z in ((-.07 * s, .02), (.07 * s, .02), (.11 * s, .08), (.07 * s, .15 * t), (-.07 * s, .15 * t), (-.11 * s, .08))] for y, s, t in ((-.20, .8, .85), (-.12, 1.0, 1.0), (.08, 1.0, 1.0), (.19, .55, .75))], "yellow")
    k.box(.10, .14, .165, .01, mat="paint2", lv=0)
    for s in (-1, 1):
        k.pipe([(s * .09, .02, .08), (s * .15, .12, .09), (s * .10, .24, .07)], .014, (10, 4), "steel")
        with k.at(T(s * .13, -.12, .08), Rx(90)): k.lathe([(.032, -.05), (.036, .05), (.028, .06), (.012, .02)], (18, 8), ["dark", "dark", "steel", "glow"])
    with k.at(T(0, .185, .09), Rx(-90)): k.cyl(.030, .02, (18, 8), "black", c=.004)
    with k.at(T(0, -.02, .165)): P.lamp(k, .014)


def crane(k):
    """Three-segment arm on a slewing ring at the origin; stretches forward (+Y) and works inwards (-X)."""
    k.lathe([(.36, 0), (.36, .10), (.31, .14), (.29, .14), (.29, .26), (.24, .32)], (56, 24), ["paint2", "paint2", "steel", "dark", "paint2", "paint2"])
    for i in range(24):
        with k.at(Rz(i * 15), T(.30, 0, .15)): k.box(.03, .04, .08, .004, mat="steel", lv=1)
    P.bolt_ring(k, .335, 18, .013, z=.115)
    k.hull([(x, y, z) for x in (-.17, .17) for y, z in ((-.26, .26), (.14, .26), (-.24, .56), (.02, .60), (.14, .40))], "team")
    with k.at(T(0, -.27, .38), Rx(90)): P.vent(k, .22, .18, .03, lv=1)
    # boom: tapered box girder with holes, raised a little
    a, b = Vector((0, -.02, .50)), Vector((.16, 1.62, .62))
    girder(k, a, b, .21, .15, "paint")
    c = Vector((-.30, 2.72, .36))
    for p, r in ((a, .17), (b, .15), (c, .11)):
        with k.at(T(*p), Ry(90), T(0, 0, -.17)):
            k.lathe([(r * .9, 0), (r, .03), (r, .31), (r * .9, .34)], (40, 16), ["paint2", "steel", "paint2", "paint2"])
            for z in (-.002, .342):
                with k.at(T(0, 0, z)): k.cyl(r * .45, .02, 24, "steel", lv=1)
    girder(k, b, c, .16, .11, "yellow")
    strut(k, (.0, .22, .34), (.08, .98, .50), .055, "paint2")
    strut(k, (.10, .92, .74), (.14, 1.82, .72), .045, "paint2")
    P.bundle(k, [(-.12, .0, .62), (.0, .8, .70), (.05, 1.50, .74), (-.02, 1.9, .66), (-.22, 2.55, .47)], .017, 3, lv=0)
    # tool head: rotating wrist, two jaws, welding torch and lamps
    d = Vector((-.62, -.12 + .52 - .4 + .45, -.22)).normalized()
    with k.at(frame(c + d * .06, (0, 0, 1), d)):
        k.lathe([(.075, 0), (.10, .03), (.10, .12), (.075, .16), (.075, .22)], (32, 14), ["dark", "paint2", "steel", "dark", "dark"])
        with k.at(T(0, 0, .20)):
            k.box(.15, .24, .09, .018, .018, mat="paint2")
            for s in (-1, 1):
                k.hull([(x, s * y, z) for x in (-.035, .035) for y, z in ((.07, .08), (.13, .08), (.16, .20), (.11, .20))], "steel")
                k.hull([(x * (1 if z < .3 else .6), s * y, z) for x in (-.035, .035) for y, z in ((.11, .19), (.16, .19), (.10, .36), (.035, .38))], "steel")
            k.cyl(.028, .24, (18, 8), "copper", c=.01)
            with k.at(T(0, 0, .24)): k.lathe([(.020, 0), (.016, .03), (.004, .05)], (16, 6), "glow")
            for s in (-1, 1):
                with k.at(T(s * .095, 0, .05)): P.lamp(k, .022)


def girder(k, a, b, w0, w1, mat):
    """Tapered box beam with lightening holes and web plates."""
    a, b = Vector(a), Vector(b); L = (b - a).length
    with k.at(frame(a, (1, 0, 0), b - a)):                                   # local z along the beam, y up/down
        k.loft([[(-w0 / 2, -w0 * .62, 0), (w0 / 2, -w0 * .62, 0), (w0 / 2, w0 * .62, 0), (-w0 / 2, w0 * .62, 0)], [(-w1 / 2, -w1 * .62, L), (w1 / 2, -w1 * .62, L), (w1 / 2, w1 * .62, L), (-w1 / 2, w1 * .62, L)]], mat)
        n = max(3, int(L / .24))
        for i in range(n):
            t = (i + .5) / n; w = w0 + (w1 - w0) * t; z = L * t
            for s in (-1, 1):
                with k.at(T(s * w / 2, 0, z), Ry(90 * s)):
                    k.lathe([(w * .36, -.004), (w * .36, .014), (w * .28, .014), (w * .28, .004)], 28, "paint2", lv=1); k.cyl(w * .28, .008, 24, "black", lv=1)
                with k.at(T(0, s * w * .62, z), Rx(-90 * s)):
                    if i % 2: k.box(w * .7, L / n * .6, .016, .004, mat="paint2", lv=1)
                    else: P.bolts(k, [(sx * w * .34, sy * .05) for sx in (-1, 1) for sy in (-1, 1)], .010, .010)


def build(k):
    k.group("hull")
    HULL.body(k)
    y0, y1 = 1.22, -2.92

    def half(sd):
        HULL.strip(k, 0, y0, y1, .20, ["paint2"] * 4 + ["paint"], h=(.012, .028), skip=0)
        HULL.strip(k, 1, y0, y1, .34, ["paint"] * 5 + ["paint2"], h=(.018, .04), skip=0, skew=.25)
        HULL.strip(k, 2, y0, y1, .14, ["paint"] * 3 + ["paint2"] * 2, h=(.012, .03), skip=.10, lv=1)
        HULL.strip(k, 3, y0, y1, .28, ["paint2"] * 3 + ["paint"], h=(.012, .03), lv=1)
        HULL.strip(k, 4, y0, y1, .5, ["paint2"] * 3 + ["dark"], h=(.012, .03), lv=1)
        HULL.armour(k, 1, .10, .92, -.62, -1.30, .08, "team", .25)
        HULL.armour(k, 1, .08, .90, -1.42, -2.12, .09, "paint", .25, part=lambda q: P.vent(q, .30, .16, .03, lv=1))
        HULL.armour(k, 1, .10, .90, -2.22, -2.80, .07, "team", .25)
        for y, n in ((-.1, 6), (-2.3, 6)):
            with k.at(HULL.on(2, .5, y, .022)): P.windows(k, n, .036, .02, .026)
        for y in (.9, -1.2, -2.7):
            with k.at(HULL.on(2, .5, y, .024)): P.lamp(k, .022)
    k.both(half)

    # ------------------------------------------------------------------ dock: two forks with a lit work deck in between
    k.group("dock")

    def fork(sd):
        q = [(.44, 1.05), (.98, .95), (1.10, 1.30), (1.02, 2.40), (.84, 2.78), (.60, 2.78), (.44, 2.45)]
        slab(k, q, -.20, .14, rimw=lambda n, m: True, win=False)
        for t in cut_poly(inset(ccw(q), .05), (-9, 2.10), (9, 2.10)):
            f = centre(t)[1] > 2.1
            deck(k, t, .14, .26, "team" if f else "paint", "paint2", 0 if f else .25, detail=1.0)
        for i in range(5):                                      # flood lights along the inner edge
            with k.at(T(.43, 1.28 + i * .28, .0), Ry(-90)):
                k.box(.10, .13, .03, .008, mat="paint2", lv=1); k.box(.055, .085, .036, .003, mat="light", lv=1)
        with k.at(T(.72, 2.77, -.03), Rx(-90)): k.box(.26, .18, .05, .012, mat="paint2"); k.box(.18, .09, .056, .004, mat="light", lv=1)
        with k.at(T(.96, 2.42, .19)): P.lamp(k, .026)
    k.both(fork)
    k.plate(sym([(0, 1.18), (.46, 1.18), (.46, 1.95), (.34, 2.06), (0, 2.06)]), -.22, -.10, .02, .03, mat="paint2")
    with k.at(T(0, 1.60, -.10)):
        P.grille(k, .80, .76, .025, .034)
    with k.at(T(0, 2.03, -.095)): P.hazard(k, .66, .06)
    for sx in (-1, 1):
        k.pipe([(sx * .26, 1.22, .02), (sx * .26, 1.50, -.02), (sx * .40, 1.62, -.03)], .03, (12, 6), "copper" if sx > 0 else "red")

    # ------------------------------------------------------------------ cranes
    for sx, nm in ((1, "craneR"), (-1, "craneL")):
        k.group(nm)
        with k.at(Sc(sx, 1, 1)):
            k.plate([(1.0, .52), (1.62, .42), (1.74, .20), (1.74, -.30), (1.56, -.52), (1.0, -.60)], -.18, .16, .03, .05, mat="paint2")
            deck(k, [(1.04, .47), (1.58, .38), (1.68, .19), (1.68, -.28), (1.53, -.47), (1.04, -.55)], .15, .30, "paint", "paint2", .3, detail=.4, th=(.02, .03))
            with k.at(T(1.725, -.05, .0), Ry(90)): P.vent(k, .20, .34, .03, lv=1)
            with k.at(T(1.36, .02, .17), Rz(-3)): crane(k)

    # ------------------------------------------------------------------ spools and drone rack
    k.group("cargo")
    with k.at(T(0, .90, .345), Rx(6)): P.greebles(k, .86, .42, .12, .020, lo_min=.004)
    for y, r, w, m in ((.36, .27, .74, "copper"), (-.26, .24, .74, "dark")):
        with k.at(T(0, y, .43)): spool(k, r, w, m)
    k.plate(sym([(0, -.58), (.60, -.58), (.60, -1.62), (0, -1.62)]), .40, .47, .02, mat="paint2")
    for x in (-.60, 0, .60):
        k.hull([(x + s * .035, y, z) for s in (-1, 1) for y, z in ((-.60, .44), (-1.60, .44), (-.72, .78), (-1.54, .84))], "paint2")
    k.plate(sym([(0, -1.14), (.66, -1.14), (.66, -1.60), (0, -1.60)]), .82, .89, .016, mat="team", side="paint2")
    with k.at(T(0, -1.37, .89)): P.vent(k, .5, .20, .03, lv=1)
    for x in (-.30, .30):
        for y, z in ((-.82, .47),):
            with k.at(T(x, y, z), Sc(1.12)): drone(k)
        with k.at(T(x, -1.34, .47), Sc(1.12)): drone(k)
        with k.at(T(x, -.62, .475)): P.lamp(k, .018)

    # ------------------------------------------------------------------ bridge, tanks, stern
    k.group("bridge")
    q = sym([(0, -1.68), (.58, -1.68), (.74, -1.90), (.74, -2.60), (.56, -2.80), (0, -2.80)])
    k.plate(q, .32, .60, .04, .03, mat="paint2")
    deck(k, inset(ccw(q), .05), .595, .20, "paint", "paint2", .3, detail=.5, th=(.018, .028))
    zt = tower(k, sym([(0, -1.76), (.32, -1.78), (.46, -1.98), (.46, -2.30), (.36, -2.44), (0, -2.44)]), .60, .46, roof=.09, win=.046)
    k.plate(sym([(0, -1.86), (.15, -1.86), (.15, -2.36), (0, -2.36)]), zt - .01, zt + .028, .01, mat="team")
    with k.at(T(0, -2.20, zt + .02)): P.dish(k, .20)
    with k.at(T(.32, -2.06, zt)): P.dome(k, .06)
    with k.at(T(-.32, -2.10, zt)): P.mast(k, .46, .012, 2)
    for sx in (-1, 1):
        with k.at(T(sx * .60, -2.22, .62)): P.tank(k, .09, .60, "yellow" if sx > 0 else "paint")
        with k.at(T(sx * .30, -1.72, zt - .02), Rx(-70)): k.box(.14, .05, .05, .01, mat="paint2"); k.box(.10, .032, .056, .003, mat="light", lv=1)
    with k.at(T(0, -2.64, .62)): P.greebles(k, 1.0, .22, .11, .014, lo_min=.004)
    k.group("stern")
    k.plate(sym([(0, -2.86), (1.0, -2.86), (.92, -3.12), (0, -3.16)]), -.38, .32, .05, .05, mat="paint2")
    k.both(lambda s: k.hull([(x, y, z) for x, y, z in ((.34, -2.88, .32), (.98, -2.88, .28), (.36, -3.30, .33), (.90, -3.28, .28), (.38, -2.90, .40), (.92, -2.90, .36), (.40, -3.26, .39), (.86, -3.24, .34))], "team"))
    for i, x in enumerate((-.52, .52)):
        k.group("eng%d" % i)
        with k.at(T(x, -3.06, -.04)): P.thruster(k, .38, .74)
    k.group("belly")
    k.plate(sym([(0, .9), (.36, .7), (.5, .1), (.5, -2.0), (.34, -2.5), (0, -2.55)]), -.68, -.48, .06, .08, mat="paint2")
    for y in (.0, -1.2):
        with k.at(T(0, y, -.67), Rx(180)): P.cuboid(k, .56, .8, .07, 1, mat="paint")
    k.group("hull")

    def deco(sd):
        with k.at(HULL.on(1, .52, -.96 - .13, .083, (0, -1, 0))): P.text(k, "S-05", .16, "white")
        with k.at(HULL.on(1, .52, -2.50 - .13, .073, (0, -1, 0))): P.text(k, "REPAIR", .10, "white")
    k.both(deco)


EMPTIES = {"Engine_0": (-.52, -3.84, -.04), "Engine_1": (.52, -3.84, -.04), "Muzzle_0": (-.62, 3.0, .20), "Muzzle_1": (.62, 3.0, .20)}
