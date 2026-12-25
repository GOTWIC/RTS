"""Scout: forward-swept recon dart with a big sensor disc on its back, one engine, long antenna booms."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from hs import *
import parts as P
from asm import *

NAME = "Ship_Scout"; LEN = 5.0; FINE = 0.03; HEAT = (-1.95, -2.45); SOOT = (-1.0, -2.1); AO_DIST = .7
HULL = Shell([(y, [(0, z), (d, z), (s, sz), (s, lz), (b, kz), (0, kz)]) for y, d, z, s, sz, lz, b, kz in (
    (2.20, .05, .04, .10, .00, -.04, .05, -.08),
    (1.40, .12, .17, .26, .04, -.08, .15, -.17),
    (.50, .19, .28, .40, .08, -.13, .24, -.26),
    (-.60, .23, .30, .48, .09, -.15, .28, -.29),
    (-1.40, .22, .28, .46, .07, -.14, .26, -.26),
    (-1.72, .19, .23, .40, .04, -.11, .22, -.20))])
DY, DZ, DR = -.52, .60, .66                        # sensor disc


def build(k):
    k.group("hull")
    HULL.body(k)

    def half(sd):
        HULL.strip(k, 0, 2.1, -1.70, .12, ["paint2"] * 3 + ["paint"], h=(.010, .02), skip=0)
        HULL.strip(k, 1, 2.1, -1.70, .17, ["paint"] * 5 + ["paint2"], h=(.012, .026), skip=0, skew=.25)
        HULL.strip(k, 2, 2.0, -1.70, .08, ["paint"] * 2 + ["paint2"], h=(.010, .02), skip=.08, lv=1)
        HULL.strip(k, 3, 2.0, -1.70, .14, ["paint2"] * 3 + ["paint"], h=(.010, .02), lv=1)
        HULL.strip(k, 4, 2.0, -1.70, .25, ["paint2"] * 3 + ["dark"], h=(.010, .02), lv=1)
        HULL.armour(k, 1, .10, .90, 1.70, 1.10, .045, "team", .25, bolts=False)
        HULL.armour(k, 1, .08, .92, .62, .06, .05, "paint", .25, part=lambda q: P.vent(q, .20, .09, .020, lv=1))
        HULL.armour(k, 1, .10, .92, -1.10, -1.56, .05, "team", .25)
        for y in (1.55, -.95):
            with k.at(HULL.on(2, .5, y, .014)): P.lamp(k, .014)
        # side pods: camera bay in front, booster at the back
        k.loft([[(.50 + x * w, y, .0 + z * h) for x, z in ((-1, -.6), (-.6, -1), (.6, -1), (1, -.6), (1, .6), (.6, 1), (-.6, 1), (-1, .6))] for y, w, h in
                ((.92, .06, .06), (.80, .11, .11), (.10, .15, .15), (-1.30, .14, .14), (-1.55, .10, .10))], "paint2")
        with k.at(T(.50, .90, .0), Rx(-90)): k.lathe([(.062, 0), (.066, .04), (.052, .05), (.048, .03)], (24, 10), ["steel", "steel", "dark", "glass"])
        k.plate([(.42, -.10), (.58, -.10), (.58, .50), (.54, .64), (.46, .64), (.42, .50)], .135, .172, .010, mat="team", side="paint2")
        with k.at(T(.50, .22, .172)): P.vent(k, .09, .24, .018, lv=1)
        with k.at(T(.50, -1.52, 0), Rx(90)): k.lathe([(.10, 0), (.085, .05), (.12, .22), (.105, .22), (.06, .08)], (32, 12), ["dark", "nozzle", "nozzle", "nozzle", "glow"])
    k.both(half)

    k.group("cockpit")
    canopy(k, [(1.36, .05, .165, .20), (1.08, .115, .19, .31), (.74, .14, .24, .41), (.38, .135, .28, .43), (.14, .11, .29, .39)], bars=(1.02, .60, .26))
    # sensor disc on a faired pylon
    k.group("disc")
    k.loft([[(sx * w, y, z) for sx, y in ((-1, y0), (1, y0), (1, y1), (-1, y1))] for z, w, y0, y1 in ((.27, .13, DY - .42, DY + .40), (.40, .08, DY - .30, DY + .26), (DZ - .05, .09, DY - .28, DY + .22))], "paint2")
    for sx in (-1, 1): k.pipe([(sx * .30, DY - .30, .22), (sx * .20, DY - .22, DZ - .04)], .022, (12, 6), "steel"); k.pipe([(sx * .30, DY + .30, .22), (sx * .20, DY + .22, DZ - .04)], .022, (12, 6), "steel")
    with k.at(T(0, DY, DZ)):
        k.lathe([(.22, -.075), (DR * .80, -.045), (DR, -.012), (DR, .022), (DR * .90, .055), (DR * .60, .080), (.20, .092), (.0001, .094)], (96, 40), ["dark", "paint2", "steel", "paint", "paint", "paint2", "paint"])
        k.lathe([(DR * .885, .0), (DR * .885, .062), (DR * .87, .070), (DR * .64, .090), (DR * .625, .084), (DR * .625, .0)], (96, 40), "team", closed=True)
        for i in range(24):                                              # segment joints and emitters
            with k.at(Rz(i * 15), T(DR, 0, .004), Ry(90)): k.box(.022, .085, .010, .002, mat="black" if i % 2 else "dark", lv=1)
            if i % 3 == 0:
                with k.at(Rz(i * 15 + 7.5), T(DR * .755, 0, .076), Ry(9.0)): k.box(DR * .27, .010, .010, .002, mat="dark", lv=1)
        for i in range(6):
            with k.at(Rz(i * 60), T(DR * .42, 0, .086), Ry(3)): k.box(.13, .10, .014, .004, mat="paint" if i % 2 else "dark", lv=1)
        with k.at(T(0, 0, .092)): P.dome(k, .075, "black")
        with k.at(T(0, -DR * .945, .045)): P.lamp(k, .016)
    # wings: swept forward, thin
    for sx, n in ((1, "wingR"), (-1, "wingL")):
        k.group(n)
        with k.at(Sc(sx, 1, 1)):
            sl = (-.05, 0, .6, 0)
            wing(k, [(.62, -.22), (1.98, .52), (2.02, .22), (1.94, .02), (.62, -1.20)], -.045, .030, sl, lambda c: c[0] > 1.28, ((1.28, 9), (1.28, -9)), angle=32, target=.22)
            k.loft([[(2.0 + a * s, y, -.075 + b * s) for a, b in ((-.045, -.045), (.045, -.045), (.055, 0), (.045, .045), (-.045, .045))] for y, s in ((.80, .3), (.62, 1), (-.10, 1), (-.32, .5))], "paint2")
            with k.at(T(2.0, .78, -.075), Rx(-90)): k.cyl(.010, .70, (10, 5), "steel", r2=.004); k.cyl(.016, .20, (12, 6), "dark", r2=.010)
            with k.at(T(2.05, .26, -.07), Ry(90)): P.lamp(k, .018)
            with k.at(T(1.0, -.86, -.03), Rz(41), Ry(3)): k.box(.70, .09, .045, .010, .010, mat="paint2"); k.box(.60, .05, .052, .005, mat="team", lv=1)
            k.pipe([(.66, -.36, .045), (1.2, -.06, .018), (1.9, .36, -.018)], .012, (10, 5), "copper", collars=True)
    # tail
    k.group("tail")
    k.plate(sym([(0, -1.62), (.44, -1.62), (.40, -1.82), (0, -1.86)]), -.22, .22, .035, .035, mat="paint2")
    k.both(lambda s: k.hull([(.20, -1.05, .22), (.24, -1.05, .22), (.20, -1.86, .20), (.24, -1.86, .20), (.40, -1.62, .56), (.43, -1.62, .55), (.41, -1.90, .57), (.44, -1.90, .56)], "team"))
    k.group("eng0")
    with k.at(T(0, -1.76, .0)): P.thruster(k, .33, .68, 14)
    with k.at(T(0, 2.18, -.02), Rx(-90)):
        k.lathe([(.07, 0), (.055, .06), (.026, .10), (.016, .13), (.012, .60), (.003, .64)], (20, 8), ["dark", "dark", "steel", "steel", "steel"])
    k.group("belly")
    with k.at(T(0, .30, -.25), Rx(180)): P.dome(k, .15, "black")
    k.group("hull")

    def deco(sd):
        with k.at(HULL.on(1, .52, -1.33 - .13, .0535, (0, -1, 0))): P.text(k, "9", .17, "white")
    k.both(deco)


EMPTIES = {"Engine_0": (0, -2.50, 0), "Engine_1": (-.50, -1.78, 0), "Engine_2": (.50, -1.78, 0), "Muzzle_0": (0, 2.8, -.02)}
