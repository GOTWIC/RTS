"""Frigate, second design: long spine with a hammerhead bow and two engine nacelles on armoured pylons."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from hs import *
import parts as P
from asm import *

NAME = "Ship_Frigate_B"; LEN = 9.4; HEAT = (-3.72, -4.45); SOOT = (-1.8, -4.2)
HULL = Shell([(y, [(0, z), (d, z), (s, sz), (s, lz), (b, kz), (0, kz)]) for y, d, z, s, sz, lz, b, kz in (
    (4.30, .62, .10, .98, -.02, -.16, .60, -.26),
    (3.95, .78, .24, 1.24, .05, -.22, .80, -.40),
    (3.20, .80, .32, 1.26, .08, -.26, .82, -.46),
    (2.70, .56, .34, .88, .10, -.28, .62, -.48),
    (1.60, .56, .38, .92, .12, -.30, .64, -.52),
    (.20, .66, .44, 1.10, .14, -.32, .74, -.58),
    (-1.80, .70, .46, 1.18, .14, -.32, .78, -.60),
    (-3.10, .66, .42, 1.10, .12, -.30, .74, -.54),
    (-3.62, .56, .34, .92, .08, -.26, .64, -.46))])
NX = 2.42                                             # nacelle axis


def build(k):
    k.group("hull")
    HULL.body(k)

    def half(sd):
        HULL.strip(k, 0, 4.2, -3.6, .34, ["paint2"] * 4 + ["paint"], h=(.012, .03), skip=0)
        HULL.strip(k, 1, 4.2, -3.6, .46, ["paint"] * 6 + ["paint2"], h=(.018, .04), skip=0, skew=.25)
        HULL.strip(k, 2, 4.2, -3.6, .16, ["paint"] * 3 + ["paint2"] * 2, h=(.012, .03), skip=.10, lv=1)
        HULL.strip(k, 3, 4.2, -3.6, .30, ["paint2"] * 3 + ["paint"], h=(.012, .03), lv=1)
        HULL.strip(k, 4, 4.2, -3.6, .55, ["paint2"] * 3 + ["dark"], h=(.012, .03), lv=1)
        # second armour layer
        HULL.armour(k, 1, .08, .95, 3.88, 3.18, .08, "team", .10)
        HULL.armour(k, 1, .08, .92, 2.42, 1.42, .085, "paint", .25, part=lambda q: P.vent(q, .34, .16, .028, lv=1))
        HULL.armour(k, 1, .06, .94, 1.26, .58, .08, "team", .25)
        HULL.armour(k, 1, .06, .60, .40, -.70, .085, "paint", .25, part=lambda q: P.hatch(q, .34, .20, .022))
        HULL.armour(k, 1, .06, .60, -.86, -1.90, .085, "paint", .25, part=lambda q: P.vent(q, .40, .16, .028, lv=1))
        HULL.armour(k, 1, .08, .92, -2.60, -3.40, .085, "paint", .25)
        for y, n in ((3.6, 9), (2.0, 10), (.9, 8), (-2.9, 7)):
            with k.at(HULL.on(2, .40, y, .022)): P.windows(k, n)
        for y in (4.05, 2.75, -3.45):
            with k.at(HULL.on(2, .5, y, .026)): P.lamp(k, .018)
        # hammerhead: torpedo cheeks
        k.hull([(1.18, 3.90, .02), (1.18, 3.22, .05), (1.62, 3.74, -.02), (1.62, 3.20, .0), (1.18, 4.10, -.10), (1.60, 3.92, -.10), (1.18, 3.98, -.22), (1.60, 3.82, -.20), (1.18, 3.05, -.24), (1.62, 3.10, -.20), (1.18, 3.0, -.08), (1.66, 3.05, -.10)], "paint2")
        k.hull([(1.24, 3.80, .03), (1.56, 3.68, .0), (1.24, 3.28, .055), (1.56, 3.26, .02), (1.28, 3.76, .10), (1.53, 3.64, .07), (1.28, 3.32, .12), (1.53, 3.30, .09)], "team")
        for x, y in ((1.29, 4.04), (1.49, 3.96)):
            with k.at(T(x, y, -.11), Rx(-90)): k.lathe([(.078, -.12), (.078, .06), (.062, .065), (.056, -.05)], (28, 10), ["dark", "steel", "steel", "black"])
        with k.at(T(1.66, 3.40, -.10), Ry(90)): P.vent(k, .14, .40, .025, lv=1)
    k.both(half)

    # bow: sensor face
    k.group("bow")

    with k.at(T(0, 4.29, -.08), Rx(-90)):
        k.plate(rrect(1.16, .22, .05), -.04, .10, .02, mat="dark")
        for x in (-.42, -.14, .14, .42):
            with k.at(T(x, 0, .10)): k.lathe([(.085, -.02), (.085, .10), (.068, .11), (.060, .04)], (30, 12), ["paint2", "steel", "dark", "glass"])
    k.both(lambda s: k.hull([(.34, 4.24, .11), (.60, 4.24, .09), (.52, 4.66, .02), (.62, 4.58, .0), (.34, 4.24, -.20), (.62, 4.24, -.20), (.52, 4.62, -.12), (.62, 4.55, -.12)], "paint2"))
    with k.at(T(0, 3.55, .335), Rx(3)):                       # launch cells on the forecastle
        k.plate(rrect(.96, .84, .08), -.06, .07, .02, mat="paint2")
        for i in range(4):
            for j in range(3):
                with k.at(T((i - 1.5) * .22, (j - 1) * .25, .07)): P.hatch(k, .18, .21, .026, "team" if j == 2 else "paint", lv=0)
    with k.at(T(0, 4.08, .19), Rx(18)): P.greebles(k, .80, .24, .10, .018, lo_min=.004)

    for x in (-.78, .78):
        with k.at(T(x, 4.285, -.13), Rx(-90)): P.vent(k, .22, .14, .03, lv=1)
    # main battery
    for nm, y, z, team in (("gunA", 2.08, .40, "paint"), ("gunB", .52, .47, "team")):
        k.group(nm)
        with k.at(T(0, y, z)): P.turret_heavy(k, .98, team)
    k.group("spine")
    for y in (2.86, 1.30):
        with k.at(T(0, y, .36)): P.greebles(k, .90, .34, .12, .022, lo_min=.004)
    # deckhouse, bridge and stack
    b0 = sym([(0, -.34), (.40, -.34), (.66, -.66), (.70, -2.6), (.52, -3.1), (0, -3.14)])
    slab(k, b0, .42, .80, core=.05)
    deck(k, clip(inset(b0, .05), (0, 0), (0, -1)), .80, .16, "paint", "paint2", .3, th=(.02, .03), detail=.4)
    deck(k, clip(inset(b0, .05), (0, -1), (0, 0)), .80, .16, "paint", "paint2", .3, th=(.02, .03), detail=.4)
    br = sym([(0, -.62), (.32, -.64), (.54, -.90), (.54, -1.56), (0, -1.60)])
    zt = tower(k, br, .80, .50)
    k.plate(sym([(0, -.70), (.15, -.70), (.15, -1.50), (0, -1.50)]), zt - .01, zt + .025, .008, mat="team")
    with k.at(T(0, -1.30, zt + .02)): P.radar_bar(k, .44)
    for s in (-1, 1):
        with k.at(T(s * .36, -1.40, zt)): P.mast(k, .46 if s > 0 else .30, .012, 2)
        with k.at(T(s * .36, -.98, zt)): (P.dome(k, .075, "paint") if s > 0 else P.dish(k, .11))
        with k.at(T(s * .54, -2.05, .83)): P.tank(k, .075, .62, "paint2")
        k.pipe([(s * .62, -1.64, .86), (s * .40, -1.72, .88), (s * .40, -2.7, .88)], .018, (10, 4), "copper", lv=1, collars=True)

    for y in (-1.88, -2.18):
        with k.at(T(0, y, 1.02)): P.vent(k, .40, .22, .03)
    with k.at(T(0, -2.72, .82)): P.greebles(k, .84, .50, .14, .022, lo_min=.004)

    # pylons
    def pylons(sd):
        sl = (-.05, 0, 1.1, 0)
        for poly, z0, z1 in (([(.98, .62), (2.12, -.20), (2.12, -1.10), (.98, -.56)], -.14, .16), ([(1.00, -1.62), (2.12, -1.90), (2.12, -3.00), (1.00, -2.62)], -.14, .16)):
            slab(k, poly, z0, z1, slope=sl)
            for i, t in enumerate(cut_poly(inset(ccw(poly), .05), (1.62, 9), (1.62, -9))):
                deck(k, t, z1, .34, "team" if centre(t)[0] > 1.62 and poly[0][1] > 0 else "paint", "paint2", .1, angle=-34 if poly[0][1] > 0 else -14, slope=sl)
        # conduits and struts in the gap between the pylons
        for y, r, m in ((-1.12, .034, "dark"), (-1.22, .024, "copper"), (-1.31, .018, "red"), (-1.42, .034, "steel")):
            k.pipe([(1.02, y, .02), (1.40, y - .04, .05), (1.70, y - .10, .05), (2.10, y - .10, .0)], r, (12, 5), m, collars=True)
        strut(k, (1.0, -.60, -.05), (2.1, -1.80, -.05), .055)
    k.group("pylons"); k.both(pylons)

    # nacelles
    for sx, n in ((1, "nacR"), (-1, "nacL")):
        k.group(n)
        with k.at(Sc(sx, 1, 1), T(NX, 0, 0)):
            sec = lambda y, r, h: [(x * r, y, z * h) for x, z in ((-1, -.55), (-.55, -1), (.55, -1), (1, -.55), (1, .55), (.55, 1), (-.55, 1), (-1, .55))]
            k.loft([sec(1.02, .24, .20), sec(.80, .36, .31), sec(.10, .44, .40), sec(-2.70, .46, .42), sec(-3.30, .40, .36)], "dark" if k.hi else "paint2")
            N = Shell([(y, [(-r * .55, h), (r * .55, h), (r, h * .55), (r, -h * .55), (r * .55, -h)]) for y, r, h in ((.80, .36, .31), (.10, .44, .40), (-2.70, .46, .42), (-3.30, .40, .36))])
            for seg, m in ((0, ["paint2"] * 2 + ["paint"]), (1, ["paint"] * 4 + ["paint2"]), (2, ["paint"] * 2 + ["paint2"] * 2), (3, ["paint2"])):
                f = lambda s: N.strip(k, seg, .78, -3.28, .20, m, h=(.012, .030), skip=0, lv=0 if seg < 2 else 1)
                f(1) if seg == 0 else k.both(f)
            for y0, y1, m in ((.50, -.42, "team"), (-1.02, -1.92, "paint"), (-2.02, -2.86, "team")):
                N.armour(k, 0, .06, .94, y0, y1, .07, m, 0, part=(lambda q: P.vent(q, .40, .22, .03, lv=1)) if m == "paint" else None)
                N.armour(k, 1, .08, .92, y0 - .04, y1 + .04, .06, "paint" if m == "team" else "paint2", 0, bolts=False)
            N.armour(k, 2, .10, .90, -.10, -1.70, .06, "paint", 0)
            with k.at(Sc(-1, 1, 1)):                                   # inner side: radiator fins
                for y in (.30, -1.42):
                    with k.at(N.on(2, .5, y, .03)): P.vent(k, .50, .30, .035)
            with k.at(N.on(2, .5, -.70, .061)): P.windows(k, 12)
            with k.at(N.on(2, .5, -1.38, .061)): P.vent(k, .36, .20, .025, lv=1)
            for y in (.62, -3.12):
                with k.at(N.on(2, .5, y, .03)): P.lamp(k, .024)
            with k.at(N.on(0, .5, -2.44, .0715, (0, -1, 0) if sx > 0 else (0, 1, 0))):
                P.text(k, "F-21", .24, "white")
            with k.at(N.on(0, .5, .12, .069)): P.hatch(k, .26, .26, .022, "team")
            # intake spinner
            with k.at(T(0, 1.00, 0), Rx(-90)):
                k.lathe([(.21, -.06), (.23, .05), (.19, .07), (.165, -.04)], (40, 16), ["paint2", "steel", "steel", "black"])
                k.lathe([(.12, -.04), (.10, .06), (.05, .14), (.001, .16)], (28, 12), ["steel", "steel", "dark"])
                if k.hi:
                    for i in range(12):
                        with k.at(Rz(30 * i), T(.145, 0, -.02), Rx(30)): k.box(.07, .012, .05, .002, mat="steel", lv=1)
            with k.at(T(0, -.72, .43)): P.turret_light(k, .92)
        k.group("eng" + n[-1])
        with k.at(T(sx * NX, -3.30, 0)): P.thruster(k, .42, .84)
    k.group("stern")
    k.plate(sym([(0, -3.50), (.96, -3.50), (.86, -3.80), (0, -3.86)]), -.42, .34, .06, .06, mat="paint2")
    with k.at(T(0, -3.66, .34)): P.greebles(k, 1.10, .26, .12, .016, lo_min=.004)

    def fin(s):
        with k.at(T(.66, 0, .36), Ry(24)):
            pr = [(-2.72, 0), (-3.40, .60), (-3.84, .64), (-3.92, .54), (-3.78, 0)]
            k.loft([[(x, y, z) for y, z in inset(ccw(pr), d)] for x, d in ((-.045, .015), (-.030, 0), (.030, 0), (.045, .015))], "paint2")
            p2 = [(-2.98, .10), (-3.44, .54), (-3.78, .57), (-3.72, .10)]
            k.loft([[(x, y, z) for y, z in inset(ccw(p2), d)] for x, d in ((-.062, .012), (-.050, 0), (.050, 0), (.062, .012))], "team")
            with k.at(T(0, -3.82, .64)): P.lamp(k, .018)
    k.both(fin)
    k.group("engC")
    for i, x in enumerate((-.42, .42)):
        k.group("engC%d" % i)
        with k.at(T(x, -3.78, -.04)): P.thruster(k, .31, .66, 14)
    k.group("belly")
    k.plate(sym([(0, 2.4), (.36, 2.2), (.50, 1.0), (.52, -2.4), (.34, -3.0), (0, -3.1)]), -.82, -.52, .06, .08, mat="paint2")
    for y in (1.4, 0, -1.5):
        with k.at(T(0, y, -.81), Rx(180)): P.cuboid(k, .5, .7, .08, 1, mat="paint")
    k.group("hull")

    def deco(sd):
        with k.at(HULL.on(1, .50, .92 - .125, .0815, (0, -1, 0))): P.text(k, "21", .24, "white")
        with k.at(HULL.on(1, .50, -3.0 - .125, .0865, (0, -1, 0))): P.text(k, "THRUST", .10, "yellow")
        with k.at(HULL.on(1, .50, 1.66 - .125, .0865, (1, 0, 0))): P.hazard(k, .40, .05)
    k.both(deco)


EMPTIES = {"Engine_0": (-NX, -4.18, 0), "Engine_1": (NX, -4.18, 0), "Engine_2": (-.42, -4.48, -.04), "Engine_3": (.42, -4.48, -.04),
           "Muzzle_0": (0, 3.18, .74), "Muzzle_1": (0, 1.62, .81), "Muzzle_2": (-NX, -.02, .68), "Muzzle_3": (NX, -.02, .68)}
