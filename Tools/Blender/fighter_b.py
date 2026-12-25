"""Fighter, second design: broad delta with a notched stern, rotary cannons buried in the wing roots, three engines side by side."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from hs import *
import parts as P
from asm import *

NAME = "Ship_Fighter_B"; LEN = 6.0; FINE = .035; HEAT = (-2.35, -2.85); SOOT = (-1.2, -2.5); AO_DIST = .7
HULL = Shell([(y, [(0, z), (d, z), (s, sz), (s, lz), (b, kz), (0, kz)]) for y, d, z, s, sz, lz, b, kz in (
    (3.00, .06, .03, .12, -.01, -.05, .07, -.09),
    (2.30, .13, .15, .27, .03, -.09, .17, -.18),
    (1.30, .22, .28, .44, .08, -.14, .28, -.28),
    (.00, .30, .36, .56, .12, -.17, .36, -.34),
    (-1.40, .34, .36, .62, .12, -.17, .38, -.33),
    (-2.05, .32, .30, .58, .08, -.14, .34, -.27))])
SL = (-.075, 0, .45, 0)


def rotary(k, l, r=.13):
    """Six-barrel cannon along +Y."""
    with k.at(Rx(-90)):
        k.lathe([(r * 1.25, -.10), (r * 1.25, .12), (r * 1.1, .16), (r * .5, .17)], (32, 14), ["paint2", "steel", "dark"])
        for i in range(6):
            with k.at(Rz(60 * i), T(r * .62, 0, .1)):
                k.lathe([(r * .27, 0), (r * .27, l - .10), (r * .34, l - .09), (r * .34, l), (r * .17, l), (r * .15, l - .10)], (16, 6), ["steel", "dark", "dark", "dark", "black"])
        for z in (l * .42, l * .78):
            with k.at(T(0, 0, z)): k.lathe([(r * .3, -.025), (r * 1.02, -.025), (r * 1.06, 0), (r * 1.02, .025), (r * .3, .025)], (32, 12), ["dark", "steel", "steel", "dark"])


def build(k):
    k.group("hull")
    HULL.body(k)

    def half(sd):
        HULL.strip(k, 0, 2.9, -2.02, .16, ["paint2"] * 3 + ["paint"], h=(.010, .022), skip=0)
        HULL.strip(k, 1, 2.9, -2.02, .22, ["paint"] * 5 + ["paint2"], h=(.012, .028), skip=0, skew=.25)
        HULL.strip(k, 2, 2.8, -2.02, .09, ["paint"] * 2 + ["paint2"], h=(.010, .02), skip=.08, lv=1)
        HULL.strip(k, 3, 2.8, -2.02, .16, ["paint2"] * 3 + ["paint"], h=(.010, .02), lv=1)
        HULL.strip(k, 4, 2.8, -2.02, .3, ["paint2"] * 3 + ["dark"], h=(.010, .02), lv=1)
        HULL.armour(k, 1, .10, .92, 2.55, 1.95, .045, "team", .25, bolts=False)
        HULL.armour(k, 1, .08, .94, 1.80, 1.15, .05, "paint", .25, part=lambda q: P.vent(q, .22, .10, .02, lv=1))
        with k.at(HULL.on(2, .5, 2.2, .015)): P.lamp(k, .014)
        # intake and engine tunnel on the back
        k.loft([[(x, y, z) for x, z in ((.30, .20), (.34 + w, .14), (.36 + w, .14 + h * .55), (.30 + w * .75, .24 + h), (.30, .24 + h))] for y, w, h in
                ((.62, .36, .20), (.52, .42, .26), (-.40, .46, .30), (-1.60, .40, .20), (-2.02, .34, .12))], "paint2")
        k.loft([[(x, y, z) for x, z in ((.34, .22), (.66, .18), (.67, .30), (.58, .40), (.34, .40))] for y in (.635, .45)], "black", lv=1)
        k.hull([(.36, .44, .50), (.62, .44, .50), (.36, -.52, .53), (.68, -.52, .53), (.38, .40, .565), (.59, .40, .565), (.38, -.48, .595), (.65, -.48, .59)], "team")
        for i in range(3):
            with k.at(T(.51, .24 - i * .22, .565 + i * .006), Rx(2)): k.box(.15, .06, .02, .004, mat="dark", lv=1)
        with k.at(T(.54, -.86, .525), Rx(-4)): P.vent(k, .24, .34, .026, lv=1)
        with k.at(T(.50, -1.36, .475), Rx(-6)): P.hatch(k, .22, .26, .018)
    k.both(half)

    k.group("cockpit")
    canopy(k, [(2.10, .06, .15, .19), (1.80, .14, .19, .34), (1.36, .185, .25, .49), (.90, .185, .29, .54), (.56, .16, .31, .50)], bars=(1.74, 1.22, .76))
    k.loft([[(x * w, y, z) for x, z in ((-1, .28), (-1, h - .05), (-.55, h), (.55, h), (1, h - .05), (1, .28))] for y, w, h in ((.58, .175, .52), (.10, .20, .56), (-1.20, .20, .52), (-1.95, .14, .38))], "paint2")
    k.hull([(sx * x, y, z) for sx in (-1, 1) for x, y, z in ((.10, .46, .53), (.11, .10, .555), (.10, -.62, .535), (.08, .44, .575), (.09, .10, .60), (.08, -.58, .58))], "team")
    with k.at(T(0, -.02, .598)): P.vent(k, .11, .26, .024, lv=1)
    with k.at(T(0, -.90, .525), Rx(-2)): P.fan(k, .15, .05)
    with k.at(T(0, -1.38, .49), Rx(-9)): P.hatch(k, .20, .20, .018)
    with k.at(T(.09, -1.66, .43)): P.mast(k, .26, .009, 1)
    with k.at(T(0, 2.98, -.03), Rx(-90)): k.lathe([(.075, 0), (.06, .05), (.03, .09), (.016, .12), (.012, .40), (.004, .44)], (20, 8), ["dark", "dark", "steel", "steel", "steel"])

    for sx, n in ((1, "wingR"), (-1, "wingL")):
        k.group(n)
        with k.at(Sc(sx, 1, 1)):
            wing(k, [(.40, 1.42), (1.34, .16), (1.34, -1.86), (.90, -2.12), (.50, -2.12)], -.12, .11, SL, lambda c: False, target=.26)
            wing(k, [(1.40, .08), (2.62, -1.42), (2.62, -1.96), (1.40, -1.50)], -.10, .08, SL, lambda c: c[1] > -.30 - (c[0] - 1.35) * 1.23, ((1.35, -.30), (2.7, -1.96)), angle=-50, target=.24)
            # hinge fairing between inner and outer panel
            k.loft([[(1.37 + a * s, y, b * s - .05) for a, b in ((-.09, -.13), (.09, -.13), (.12, .02), (.06, .16), (-.06, .16), (-.12, .02))] for y, s in ((.34, .5), (.10, 1), (-1.62, 1), (-1.90, .6))], "paint2")
            with k.at(T(1.37, -.50, .11)): k.box(.13, .80, .035, .012, mat="team", side="paint2")
            for y in (-.02, -1.10, -1.42):
                with k.at(T(1.37, y, .11)): k.box(.15, .12, .04, .010, mat="dark", lv=0)
            # flaps
            with k.at(T(2.02, -1.76, -.055), Rz(-20), Ry(4)): k.box(.98, .15, .06, .014, .014, mat="paint2"); k.box(.86, .08, .068, .006, mat="paint", lv=1)
            with k.at(T(1.12, -2.02, -.04), Rz(30), Ry(4)): k.box(.44, .13, .07, .014, .014, mat="paint2"); k.box(.34, .07, .078, .006, mat="team", lv=1)
            # winglet: coloured blade standing up and down
            with k.at(T(2.64, 0, -.06), Ry(14)):
                for zz in (1, -1):
                    h = .52 if zz > 0 else .26
                    pr = [(-1.36, 0), (-1.72, zz * h), (-2.10, zz * h), (-2.06, 0)]
                    k.loft([[(x, y, z) for y, z in inset(ccw(pr), d)] for x, d in ((-.045, .02), (-.028, 0), (.028, 0), (.045, .02))], "team" if zz > 0 else "paint2")
                k.loft([[(a * s, y, b * s) for a, b in ((-.06, -.05), (.06, -.05), (.08, 0), (.06, .05), (-.06, .05), (-.08, 0))] for y, s in ((-1.02, .3), (-1.26, 1), (-2.10, 1), (-2.24, .5))], "paint2")
                with k.at(T(.075, -1.34, 0), Ry(90)): P.lamp(k, .022)
            # cannon in the wing root
            k.loft([[(.80 + x * w, y, .02 + z * h) for x, z in ((-1, -.6), (-.6, -1), (.6, -1), (1, -.6), (1, .55), (.6, 1), (-.6, 1), (-1, .55))] for y, w, h in
                    ((1.34, .13, .13), (1.20, .19, .18), (.50, .22, .22), (-.30, .18, .18))], "paint2")
            with k.at(T(.80, 1.34, .02)): rotary(k, 1.22)
            k.plate([(.70, .02), (.90, .02), (.90, .84), (.86, 1.08), (.74, 1.08), (.70, .84)], .20, .262, .012, mat="paint", side="paint2")
            with k.at(T(.80, .60, .262)): P.vent(k, .13, .26, .022, lv=1)
            with k.at(T(.80, .22, .262)): P.hatch(k, .13, .20, .016)
            k.pipe([(1.03, .96, .06), (1.05, .55, .10), (1.12, .10, .10), (1.12, -.40, .09)], .020, (12, 5), "copper", collars=True)
            k.pipe([(.98, 1.06, .10), (.99, .55, .16), (1.05, .10, .12), (1.05, -.40, .10)], .015, (10, 5), "dark", collars=True)
    k.group("tail")
    k.plate(sym([(0, -1.95), (.86, -1.95), (.80, -2.20), (0, -2.24)]), -.24, .27, .04, .04, mat="paint2")
    with k.at(T(0, -2.08, .27)): P.greebles(k, 1.30, .20, .06, .010, lo_min=.002)
    for i, (x, r) in enumerate(((-.58, .25), (.58, .25), (0, .30))):
        k.group("eng%d" % i)
        with k.at(T(x, -2.12, -.0)): P.thruster(k, r, .62, 14)
    k.group("hull")

    def deco(sd):
        with k.at(T(1.90, -.92, .0)): pass
    k.both(deco)
    for sx in (-1, 1):
        k.group("wingR" if sx > 0 else "wingL")
        with k.at(T(sx * 1.12, -1.10, .11 - .075 * .67 + .012), Ry(sx * 4.3)):
            k.plate(rrect(.34, .46, .06), -.03, .030, .012, mat="team", side="paint2")
            with k.at(T(0, 0, .030), Rz(180)): P.text(k, "47", .22, "white")


EMPTIES = {"Engine_0": (-.58, -2.76, 0), "Engine_1": (.58, -2.76, 0), "Engine_2": (0, -2.76, 0), "Muzzle_0": (-.80, 2.60, .02), "Muzzle_1": (.80, 2.60, .02)}
