"""Fighter: two long guns ahead of broad swept wings (tuning fork outline), twin engines, canted fins."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from hs import *
import parts as P
from asm import *

NAME = "Ship_Fighter"; LEN = 6.0; FINE = 0.035; HEAT = (-2.25, -2.75); SOOT = (-1.2, -2.4); AO_DIST = .7
HULL = Shell([(y, [(0, z), (d, z), (s, sz), (s, lz), (b, kz), (0, kz)]) for y, d, z, s, sz, lz, b, kz in (
    (2.30, .05, .05, .11, .00, -.04, .06, -.09),
    (1.65, .13, .18, .28, .03, -.09, .17, -.19),
    (.80, .23, .31, .50, .08, -.14, .30, -.29),
    (-.40, .30, .37, .66, .11, -.17, .38, -.34),
    (-1.50, .30, .35, .66, .10, -.16, .38, -.32),
    (-1.98, .26, .29, .56, .06, -.13, .32, -.25))])


def build(k):
    k.group("hull")
    HULL.body(k)

    def half(sd):
        HULL.strip(k, 0, 2.2, -1.95, .16, ["paint2"] * 3 + ["paint"], h=(.010, .022), skip=0)
        HULL.strip(k, 1, 2.2, -1.95, .22, ["paint"] * 5 + ["paint2"], h=(.012, .030), skip=0, skew=.25)
        HULL.strip(k, 2, 2.1, -1.95, .09, ["paint"] * 2 + ["paint2"], h=(.010, .02), skip=.08, lv=1)
        HULL.strip(k, 3, 2.1, -1.95, .16, ["paint2"] * 3 + ["paint"], h=(.010, .02), lv=1)
        HULL.strip(k, 4, 2.1, -1.95, .3, ["paint2"] * 3 + ["dark"], h=(.010, .02), lv=1)
        HULL.armour(k, 1, .12, .90, 1.95, 1.32, .05, "team", .25, bolts=False)
        HULL.armour(k, 1, .10, .92, -.62, -1.26, .07, "paint", .25, part=lambda q: P.vent(q, .26, .12, .024, lv=1))
        HULL.armour(k, 1, .10, .92, -1.34, -1.84, .06, "team", .25)
        # intake beside the cockpit
        k.loft([[(x, y, z) for x, z in ((.36, zl), (.36 + w, zl), (.38 + w, zm), (.34 + w * .8, zh), (.36, zh))] for y, w, zl, zm, zh in
                ((.98, .27, -.02, .14, .27), (.90, .30, -.05, .15, .31), (.10, .32, -.02, .20, .37), (-.62, .20, .04, .20, .36))], "paint2")
        k.loft([[(x, y, z) for x, z in ((.395, .02), (.60, .02), (.61, .13), (.56, .235), (.395, .235))] for y in (.99, .80)], "black", lv=1)
        k.hull([(x, y, z) for x, y, z in ((.40, .82, .30), (.60, .82, .29), (.40, .04, .365), (.61, .04, .355), (.42, .78, .345), (.58, .78, .335), (.42, .08, .41), (.59, .08, .40))], "team")
        for i in range(3):
            with k.at(T(.51, .60 - i * .17, .385 + i * .012), Rx(4)): k.box(.12, .045, .016, .003, mat="dark", lv=1)
        # canard
        with k.at(T(0, 0, .02)): wing(k, [(.20, 1.62), (.74, 1.22), (.78, 1.02), (.70, .96), (.24, 1.12)], -.03, .025, (.05, 0, .2, 0), lambda c: True, target=.3)
        with k.at(HULL.on(2, .5, 1.25, .015)): P.lamp(k, .014)
    k.both(half)

    # cockpit and spine
    k.group("cockpit")
    canopy(k, [(1.52, .06, .17, .215), (1.25, .145, .20, .36), (.86, .185, .27, .50), (.42, .18, .31, .545), (.10, .15, .33, .50)], bars=(1.20, .74, .30))
    k.loft([[(x * w, y, z) for x, z in ((-1, .30), (-1, h - .05), (-.55, h), (.55, h), (1, h - .05), (1, .30))] for y, w, h in ((.12, .165, .52), (-.30, .175, .53), (-1.30, .15, .47), (-1.86, .11, .38))], "paint2")
    k.hull([(sx * x, y, z) for sx in (-1, 1) for x, y, z in ((.085, .02, .51), (.095, -.30, .52), (.075, -1.26, .462), (.065, .0, .555), (.075, -.30, .562), (.055, -1.22, .50))], "team")
    with k.at(T(0, -.48, .555), Rx(-3)): P.vent(k, .10, .22, .024, lv=1)
    with k.at(T(0, -1.44, .45), Rx(-8)): P.hatch(k, .15, .16, .016)
    with k.at(T(0, -1.05, .485)): P.mast(k, .26, .009, 1)
    with k.at(T(0, 2.28, -.02), Rx(-90)):
        k.lathe([(.075, 0), (.06, .05), (.03, .09), (.018, .12), (.014, .46), (.004, .50)], (20, 8), ["dark", "dark", "steel", "steel", "steel"])
    # wings
    for sx, n in ((1, "wingR"), (-1, "wingL")):
        k.group(n)
        with k.at(Sc(sx, 1, 1)):
            sl = (-.055, 0, .55, 0)
            wing(k, [(.52, .62), (1.12, .36), (1.12, -1.24), (.52, -1.34)], -.09, .055, sl, lambda c: False, target=.22)
            wing(k, [(1.52, .20), (2.42, -.72), (2.64, -1.32), (2.64, -1.88), (1.52, -1.30)], -.085, .045, sl, lambda c: c[1] < -.70, ((1.5, -.32), (2.7, -1.30)), angle=-42, target=.25)
            # elevator gaps and flap hinges
            for x, y in ((.82, -1.30), (2.0, -1.55)):
                with k.at(T(x, y, -.02), Rz(-20 if x > 1.5 else 8), Ry(3)): k.box(.44, .13, .05, .012, .012, mat="paint2"); k.box(.36, .07, .058, .006, mat="team" if x < 1 else "paint", lv=1)
            # tip rail with light
            k.loft([[(2.64 + a, y, b - .06) for a, b in ((-.05 * s, -.05 * s), (.05 * s, -.05 * s), (.06 * s, .0), (.05 * s, .05 * s), (-.05 * s, .05 * s))] for y, s in ((-.92, .4), (-1.12, 1), (-1.92, 1), (-2.10, .5))], "paint2")
            with k.at(T(2.69, -1.20, -.05), Ry(90)): P.lamp(k, .022)
            # gun pod
            k.loft([[(1.32 + x * w, y, .015 + z * h) for x, z in ((-1, -.6), (-.6, -1), (.6, -1), (1, -.6), (1, .55), (.6, 1), (-.6, 1), (-1, .55))] for y, w, h in
                    ((1.18, .11, .11), (1.02, .17, .16), (.40, .20, .20), (-1.10, .20, .19), (-1.52, .12, .12))], "paint2")
            k.plate([(1.22, -.92), (1.42, -.92), (1.42, .30), (1.36, .86), (1.28, .86), (1.22, .30)], .195, .24, .012, mat="team", side="paint2")
            with k.at(T(1.32, .02, .24)): P.vent(k, .12, .34, .022, lv=1)
            with k.at(T(1.32, -.62, .24)): P.hatch(k, .13, .18, .016, "team")
            for s in (-1, 1):
                with k.at(frame((1.32 + s * .195, .15, .02), (0, 1, 0), (s, 0, 0))): P.vent(k, .5, .10, .016, lv=1)
            with k.at(T(1.32, 1.10, .03)): P.gun(k, .058, 1.92)
            k.pipe([(1.32, .98, -.07), (1.32, 1.22, -.075), (1.32, 1.72, -.05)], .022, (12, 6), "steel")
            k.pipe([(1.21, .60, .15), (1.24, 1.06, .12), (1.29, 1.34, .08)], .013, (10, 4), "copper", collars=True)
            with k.at(T(1.32, -1.52, .015), Rx(90)): k.lathe([(.09, -.02), (.105, .06), (.09, .06), (.06, -.01)], (28, 12), ["dark", "steel", "black", "black"])
            # missiles under the wing
            for x, y in ((1.80, -.42), (2.12, -.72)):
                with k.at(T(x, y, -.21), Rx(-90)):
                    k.lathe([(.040, -.42), (.050, -.40), (.050, .34), (.036, .44), (.008, .53)], (20, 8), ["dark", "white", "white", "red"])
                    for a in (45, 135, 225, 315):
                        with k.at(Rz(a), T(.06, 0, -.40)): k.box(.075, .008, .14, .002, mat="paint2", lv=0, c_lo=False)
                with k.at(T(x, y, -.165)): k.box(.03, .26, .07, .006, mat="dark")
    # fins and engines
    k.group("tail")

    def fin(sd):
        with k.at(T(.60, 0, .12), Ry(24)):
            prof = [(-1.02, 0), (-1.62, .56), (-2.02, .60), (-2.10, .52), (-1.98, 0)]
            k.loft([[(x, y, z) for y, z in inset(ccw(prof), d)] for x, d in ((-.032, .012), (-.02, 0), (.02, 0), (.032, .012))], "paint2")
            p2 = [(-1.24, .12), (-1.66, .51), (-1.98, .54), (-1.94, .12)]          # one coloured panel through the fin, seen on both faces
            k.loft([[(x, y, z) for y, z in inset(ccw(p2), d)] for x, d in ((-.052, .012), (-.040, 0), (.040, 0), (.052, .012))], "team")
            with k.at(T(0, -2.03, .60)): P.lamp(k, .014)
        k.plate([(.46, -.98), (.72, -1.04), (.72, -2.04), (.50, -2.04)], .02, .17, .02, mat="paint2")
    k.both(fin)
    k.plate(sym([(0, -1.90), (.62, -1.90), (.56, -2.14), (0, -2.18)]), -.26, .26, .04, .04, mat="paint2")
    with k.at(T(0, -2.03, .26)): P.greebles(k, .30, .20, .06, .008, lo_min=.002)
    for i, x in enumerate((-.34, .34)):
        k.group("eng%d" % i)
        with k.at(T(x, -2.06, -.01)): P.thruster(k, .285, .66, 14)
    k.group("hull")

    def deco(sd):
        with k.at(HULL.on(1, .52, -1.59 - .13, .0635, (0, -1, 0))): P.text(k, "31", .19, "white")
    k.both(deco)


EMPTIES = {"Engine_0": (-.34, -2.76, -.01), "Engine_1": (.34, -2.76, -.01), "Muzzle_0": (-1.32, 3.06, .03), "Muzzle_1": (1.32, 3.06, .03)}
