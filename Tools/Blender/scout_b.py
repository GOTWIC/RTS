"""Scout, second design: listening post with wings.  Four phased-array panels on hinged arms, a long directional antenna on a
lattice mast at the bow, optics turrets under the chin, two engines."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from hs import *
import parts as P
from asm import *

NAME = "Ship_Scout_B"; LEN = 5.0; FINE = 0.03; HEAT = (-1.85, -2.35); SOOT = (-1.0, -2.0); AO_DIST = .7
HULL = Shell([(y, [(0, z), (d, z), (s, sz), (s, lz), (b, kz), (0, kz)]) for y, d, z, s, sz, lz, b, kz in (
    (1.55, .09, .09, .16, .02, -.07, .09, -.13),
    (1.10, .15, .20, .29, .05, -.11, .17, -.22),
    (.35, .21, .28, .42, .08, -.14, .26, -.29),
    (-.70, .22, .29, .44, .08, -.15, .27, -.30),
    (-1.45, .19, .24, .37, .05, -.12, .22, -.24))])


def panel(k, w, l, num=None):
    """Phased array, face up, centred on the origin: frame, emitter tiles, ribs and coolant lines behind."""
    k.plate([(-w / 2, -l / 2), (w / 2, -l / 2), (w / 2, l / 2), (-w / 2, l / 2)], -.030, .012, .010, .010, mat="dark")
    b = .050
    for q, m in (([(-w / 2 - .01, l / 2 - b), (w / 2 + .01, l / 2 - b), (w / 2 + .01, l / 2 + .02), (-w / 2 - .01, l / 2 + .02)], "team"),
                 ([(-w / 2 - .01, -l / 2 - .02), (w / 2 + .01, -l / 2 - .02), (w / 2 + .01, -l / 2 + b), (-w / 2 - .01, -l / 2 + b)], "team"),
                 ([(-w / 2 - .02, -l / 2 + b), (-w / 2 + .035, -l / 2 + b), (-w / 2 + .035, l / 2 - b), (-w / 2 - .02, l / 2 - b)], "paint2"),
                 ([(w / 2 - .035, -l / 2 + b), (w / 2 + .02, -l / 2 + b), (w / 2 + .02, l / 2 - b), (w / 2 - .035, l / 2 - b)], "paint2")):
        k.plate(q, -.045, .034, .010, .010, mat=m)
    # tiles in groups of 2 x 2 with a rib between the groups
    nx, ny = 2, max(3, round((l - .1) / .24)); cw, cl = (w - .09) / nx, (l - .12) / ny
    for i in range(nx):
        for j in range(ny):
            x, y = -w / 2 + .045 + cw * (i + .5), -l / 2 + .06 + cl * (j + .5)
            with k.at(T(x, y, .012)):
                k.box(cw - .018, cl - .018, .012, .004, mat="copper" if (i + j) % 2 else "steel", side="dark", lv=1)
                for a in range(4):
                    for c in range(4):
                        with k.at(T((a - 1.5) * (cw - .03) / 4, (c - 1.5) * (cl - .03) / 4, .012)): k.box((cw - .03) / 4 - .010, (cl - .03) / 4 - .010, .008, .002, mat="black", lv=1)
    for j in range(1, ny):
        with k.at(T(0, -l / 2 + .06 + cl * j, .012)): k.box(w - .07, .010, .020, .002, mat="paint2", lv=1)
    with k.at(T(0, 0, .012)): k.box(.012, l - .10, .020, .002, mat="paint2", lv=1)
    # back
    for y in (-l * .28, 0, l * .28):
        with k.at(T(0, y, -.030), Rx(180)): k.box(w * .86, .05, .035, .008, mat="paint2")
    with k.at(T(0, 0, -.030), Rx(180)): k.box(.10, l * .86, .055, .012, mat="paint", side="paint2")
    for s in (-1, 1): k.pipe([(s * w * .25, -l * .42, -.045), (s * w * .25, l * .42, -.045)], .010, (8, 4), "copper", lv=1)


def hinge(k, l):
    """Hinge line along y, centred on the origin."""
    with k.at(T(0, -l / 2, 0), Rx(-90)):
        k.cyl(.032, l, (18, 8), "steel", c=.006)
        for i in range(4):
            with k.at(T(0, 0, l * (.10 + .235 * i))): k.lathe([(.034, 0), (.050, .006), (.050, .05), (.034, .056)], (20, 8), "paint2", lv=1)


def build(k):
    k.group("hull")
    HULL.body(k)

    def half(sd):
        HULL.strip(k, 0, 1.50, -1.43, .12, ["paint2"] * 3 + ["paint"], h=(.010, .02), skip=0)
        HULL.strip(k, 1, 1.50, -1.43, .18, ["paint"] * 5 + ["paint2"], h=(.012, .026), skip=0, skew=.25)
        HULL.strip(k, 2, 1.48, -1.43, .08, ["paint"] * 2 + ["paint2"], h=(.010, .02), skip=.08, lv=1)
        HULL.strip(k, 3, 1.48, -1.43, .14, ["paint2"] * 3 + ["paint"], h=(.010, .02), lv=1)
        HULL.strip(k, 4, 1.48, -1.43, .25, ["paint2"] * 3 + ["dark"], h=(.010, .02), lv=1)
        HULL.armour(k, 1, .10, .92, 1.36, .84, .045, "team", .25, bolts=False)
        HULL.armour(k, 1, .08, .92, .74, .36, .05, "paint", .25, part=lambda q: P.vent(q, .18, .09, .020, lv=1))
        HULL.armour(k, 1, .10, .92, -.78, -1.32, .05, "team", .25)
        for y in (1.2, -.62):
            with k.at(HULL.on(2, .5, y, .014)): P.lamp(k, .014)
        with k.at(HULL.on(2, .45, .55, .016)): P.windows(k, 3, .032, .018, .024, 1.0)
        # chin optics: two ball turrets of different size
        r = .115 if sd is None or sd > 0 else .085
        with k.at(T(.20, 1.16, -.22)):
            k.lathe([(r * 1.15, .10), (r * 1.15, -.01), (r * 1.0, -.03)], (32, 14), "paint2")
            with k.at(T(0, 0, -.045), Rx(-62)):
                k.lathe([(r * .55, -r * .84), (r * .87, -r * .5), (r, 0), (r * .87, r * .5), (r * .62, r * .79), (r * .60, r * .92), (r * .48, r * .92), (r * .44, r * .70), (.0001, r * .76)], (40, 16),
                        ["paint2", "paint2", "paint2", "paint2", "steel", "steel", "black", "glass"])
    k.both(half)

    k.group("cockpit")
    canopy(k, [(1.02, .06, .19, .23), (.80, .12, .22, .33), (.48, .15, .26, .42), (.10, .145, .28, .43), (-.10, .12, .28, .40)], bars=(.74, .38, .02))
    # spine: electronics fairing with dorsal blade
    k.group("spine")
    k.loft([[(-w, y, .26), (w, y, .26), (w * .75, y, z), (-w * .75, y, z)] for y, w, z in ((-.10, .15, .38), (-.35, .19, .46), (-1.05, .18, .44), (-1.36, .12, .32))], "paint2")
    k.plate(sym([(0, -.34), (.12, -.38), (.115, -1.02), (0, -1.06)]), .44, .485, .010, mat="team", side="paint2")
    with k.at(T(0, -.80, .485)): P.vent(k, .13, .26, .02, lv=1)
    with k.at(T(0, -.47, .485)): P.hatch(k, .12, .12, .014, "team")
    with k.at(T(.0, -1.17, .42), Rx(12)): P.dish(k, .125)
    for sx in (-1, 1):
        with k.at(frame((sx * .172, -.70, .37), (0, 1, 0), (sx, 0, .25))): P.vent(k, .34, .08, .02, lv=1)
        with k.at(T(sx * .10, -.28, .44)): P.mast(k, .26 if sx > 0 else .18, .007, 1)

    # antenna mast
    k.group("mast")
    with k.at(T(0, 1.50, -.02), Rx(-90)):
        k.lathe([(.17, -.12), (.17, .03), (.145, .06), (.105, .08), (.105, .15), (.08, .17)], (40, 16), ["paint2", "paint2", "steel", "dark", "paint2", "paint2"])
        P.bolt_ring(k, .155, 12, .008, z=.045)
    truss(k, (0, 1.64, -.02), (0, 2.62, -.02), .10, .011)
    for i, (y, w) in enumerate(((1.80, .56), (1.98, .50), (2.16, .44), (2.34, .39), (2.52, .34))):
        for ax in ((1, 0, 0), (0, 0, 1)):
            s = w * (1 if ax[0] else .52)
            with k.at(frame((0, y, -.02), (0, 1, 0), ax), T(0, 0, -s / 2)):
                k.cyl(.010, s, (10, 5), "steel", c=.002)
                for z in (0, s): 
                    with k.at(T(0, 0, z - .02)): k.cyl(.018, .04, (12, 6), "red" if i == 0 else "copper", c=.005)
        with k.at(T(0, y, -.02)): k.box(.075, .045, .15, .010, mat="paint2", lv=0) if i % 2 == 0 else k.box(.06, .035, .12, .008, mat="dark", lv=1)
    with k.at(T(0, 2.60, -.02), Rx(-90)):
        k.lathe([(.055, 0), (.075, .02), (.075, .10), (.05, .15), (.022, .17), (.014, .19), (.010, .42), (.003, .45)], (24, 10), ["paint2", "team", "team", "paint2", "dark", "steel", "steel"])
    with k.at(T(0, 2.66, .058)): P.lamp(k, .012)

    # array wings: arm, inner panel, hinge, outer panel swept back a little
    for sx, n in ((1, "wingR"), (-1, "wingL")):
        k.group(n)
        with k.at(Sc(sx, 1, 1), T(.42, -.12, .0), Rz(-7), Ry(-7)):
            # root fairing and arm
            k.loft([[(x, y, z) for y, z in ((-.30 * s, -.05), (.24 * s, -.05), (.30 * s, .0), (.24 * s, .05), (-.30 * s, .05), (-.36 * s, 0))] for x, s in ((-.08, 1.2), (.10, 1.0), (.26, .72))], "paint2")
            k.plate([(-.02, -.22), (.22, -.17), (.22, .13), (-.02, .20)], .045, .082, .010, mat="team", side="paint2")
            with k.at(T(.10, -.02, .082)): P.vent(k, .10, .18, .016, lv=1)
            k.loft([[(x, y, z) for y, z in ((-w, -.075), (w, -.075), (w, -.035), (-w, -.035))] for x, w in ((.20, .13), (.60, .10), (.90, .07))], "paint")
            for y in (-.24, .20): strut(k, (.18, y * .6, -.03), (.58, y * 1.7, -.055), .018)
            with k.at(T(.28, -.03, 0)): hinge(k, 1.02)
            with k.at(T(.60, -.03, 0)): panel(k, .56, 1.42)
            with k.at(T(.925, -.03, 0)): hinge(k, 1.10)
            with k.at(T(.93, -.03, 0), Ry(-9), T(.335, -.04, 0)):
                panel(k, .56, 1.22)
                # tip rail with whip antennas
                k.loft([[(.31 + a * s, y, b * s) for a, b in ((-.03, -.045), (.03, -.045), (.05, 0), (.03, .045), (-.03, .045))] for y, s in ((.86, .3), (.70, 1), (-.64, 1), (-.78, .5))], "paint2")
                k.plate([(.285, -.30), (.335, -.30), (.335, .30), (.285, .30)], .035, .062, .006, mat="team")
                with k.at(T(.31, .84, 0), Rx(-90)): k.cyl(.008, .42, (10, 5), "steel", r2=.003); k.cyl(.013, .12, (12, 6), "dark", r2=.008)
                with k.at(T(.355, .45, 0), Ry(90)): P.lamp(k, .016)
            k.pipe([(-.02, -.31, .03), (.24, -.40, .03), (.30, -.62, -.02), (.60, -.79, -.02), (.90, -.70, -.02)], .014, (10, 5), "copper", collars=True)

    # stern: engine block, two engines, twin fins
    k.group("stern")
    k.plate(sym([(0, -1.38), (.52, -1.38), (.62, -1.50), (.62, -1.66), (.50, -1.74), (0, -1.74)]), -.21, .20, .035, .035, mat="paint2")
    deck(k, sym([(0, -1.44), (.49, -1.44), (.57, -1.52), (.57, -1.64), (.47, -1.70), (0, -1.70)]), .20, .16, "paint", "paint2", .3, detail=.4, th=(.014, .024))
    with k.at(T(0, -1.40, .235)): P.greebles(k, .40, .10, .06, .010, lo_min=.004)
    for sx in (-1, 1):
        k.group("fin" + ("R" if sx > 0 else "L"))
        with k.at(Sc(sx, 1, 1), T(.52, -1.40, .16), Ry(24)):                    # solid coloured blade between two dark skins
            k.hull([(x, y, z) for x in (-.045, .045) for y, z in ((.16, 0), (-.40, 0), (-.30, .10), (.08, .10))], "paint2")
            k.hull([(x * t, y, z) for x in (-.032, .032) for y, z, t in ((.12, .02, 1), (-.38, .02, 1), (-.50, .46, .7), (-.24, .46, .7))], "team")
            k.hull([(x, y, z) for x in (-.034, .034) for y, z in ((-.52, .44), (-.20, .44), (-.24, .49), (-.52, .49))], "paint2")
            with k.at(T(0, -.53, .465), Rx(90)): P.lamp(k, .013)
    for i, x in enumerate((-.33, .33)):
        k.group("eng%d" % i)
        with k.at(T(x, -1.70, -.01)): P.thruster(k, .265, .60, 12)
    k.group("belly")
    k.plate(sym([(0, .7), (.14, .62), (.2, .3), (.2, -.9), (.13, -1.2), (0, -1.22)]), -.36, -.27, .03, .03, mat="paint2")
    with k.at(T(0, .15, -.355), Rx(180)): P.dome(k, .13, "black")
    with k.at(T(0, -.55, -.355), Rx(180)): P.cuboid(k, .28, .48, .06, 1, mat="paint")
    k.group("hull")

    def deco(sd):
        with k.at(HULL.on(1, .52, -1.05 - .11, .0535, (0, -1, 0))): P.text(k, "R-4", .13, "white")
    k.both(deco)


EMPTIES = {"Engine_0": (-.33, -2.32, -.01), "Engine_1": (.33, -2.32, -.01), "Muzzle_0": (0, 3.06, -.02)}
