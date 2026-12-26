"""Station_Support, the service base: standard ring in white and orange around a new hub with three open repair bays, three antenna sectors,
a big dish on the tower, radomes, lattice masts and three communication booms outside the ring.  Built by structkit_a.py."""
from basekit import *

NAME = "Station_Support"; AO_DIST = 1.2; TEX = 4096; SOLES = False; BOTTOM = .16; CELL_ = 14.0
BUDGET = {1: (105000, 34000, 9500, 2500)}
SPEC = {"paint": ((.450, .445, .425), 0.0, .44, .9, .50), "paint2": ((.074, .077, .083), 0.0, .46, .6, .6), "yellow": ((.640, .165, .018), 0.0, .48, .0, 1.1), "white": ((.560, .555, .540), 0.0, .42, .15, .30)}
RH = 8.32                                                 # corner radius of the hub deck: the spokes of the ring end at 8.0
Z1 = 1.42; Z2 = 1.36                                      # height of the two storeys


def hub_poly(r0=2.2, r1=RH): return [ang(r1 * C15, -30), ang(r1, -15), ang(r1, 15), ang(r1 * C15, 30), ang(r0, 30), ang(r0, -30)]


def hub_deck(k, ratio):
    slab(k, ccw(hub_poly()), ZB - .10, ZF, core=.06, rimw=lambda n, m: n.y > .3)
    for a0, a1, m in ((-30, -15, "paint"), (15, 30, "paint")):
        s = -1 if a0 < 0 else 1
        deck(k, inset(ccw([ang(5.0, a0), ang(6.6, a0), ang(6.6, a1), ang(5.0, a1)]), .03), ZF, .22, "paint2", "paint", .3, angle=-a0, th=TH, detail=.7)
        deck(k, inset(ccw([ang(6.65, a0), ang(RH * (C15 if s < 0 else 1), a0), ang(RH * (C15 if s > 0 else 1), a1), ang(6.65, a1)]), .03), ZF, .24, m, "paint2", .15, angle=-a0, th=TH, detail=.7)
    for s in (-1, 1):
        for r in (6.0, 7.6):
            with at(k, r, s * 27.5, ZF + .03): P.lamp(k, .034)
        railing(k, [(*ang(RH * .985 * (C15 if q else 1), s * (15 + 15 * q)), TOP) for q in (0, .8)], .18, .010, .3)
        k.pipe([(*ang(5.2, s * 24), ZF + .07), (*ang(7.9, s * 26), ZF + .07), (*ang(8.15, s * 26), ZF - .3)], .05, (14, 6), "copper" if s > 0 else "steel", collars=True)
        with at(k, 7.95, s * 22, ZF - .5): P.lamp(k, .04)


def upper(k, kinds, r1=5.3, r2=3.75):
    storey(k, [ang(r1, a) for a in (-30, 0, 30)], [ang(2.0, a) for a in (-30, 30)], TOP - .03, Z1, .97, 3, kinds[0])
    storey(k, [ang(r2, a) for a in (-30, 0, 30)], [ang(1.6, a) for a in (-30, 30)], TOP + Z1 - .06, Z2, .95, 3, kinds[1], roof_team=kinds[1][0] == "t")


def sec_bay(k):
    """60 degree sector with an open repair hangar."""
    hub_deck(k, 0)
    w = 1.50; y0, y1 = 4.35, 7.15; h = 1.62
    for s in (-1, 1): storey(k, [ang(5.3, s * 30), ang(5.3, s * 16.8)][::s], [ang(2.0, s * 30), ang(2.0, s * 16.8)][::s], TOP - .03, Z1, .97, 3, "w", target=.24)
    k.plate(ccw([ang(4.6, -17), ang(4.6, 17), ang(2.0, 17), ang(2.0, -17)]), TOP - .03, TOP + Z1, .03, mat="paint2"); deck(k, inset(ccw([ang(4.5, -17), ang(4.5, 17), ang(3.4, 17), ang(3.4, -17)]), .04), TOP + Z1 - .004, .2, "paint2", "paint", .2, th=(.022, .034, .046))
    bay(k, w, y0, y1, h)
    storey(k, [ang(3.75, a) for a in (-30, 0, 30)], [ang(1.6, a) for a in (-30, 30)], TOP + Z1 - .06, Z2, .95, 3, "wp")
    # floor and apron with guide lights
    q = [(-1.48, y0 + .05), (1.48, y0 + .05), (1.48, 8.0), (-1.48, 8.0)]; deck(k, q, ZF, .30, "paint2", "paint", .12, th=TH, detail=.4)
    k.plate([(-1.75, 7.9), (1.75, 7.9), (1.75, 9.6), (1.15, 10.25), (-1.15, 10.25), (-1.75, 9.6)], ZF - .42, ZF, .05, .10, mat="paint2")
    deck(k, inset([(-1.75, 8.02), (1.75, 8.02), (1.75, 9.6), (1.15, 10.25), (-1.15, 10.25), (-1.75, 9.6)], .06), ZF, .26, "paint", "paint2", .3, th=TH, detail=.6)
    for s in (-1, 1):
        beam(k, (s * 1.3, 7.7, ZB + .1), (s * 1.3, 9.9, ZF - .42), .12, .14)
        for i in range(6):
            with k.at(T(s * 1.40, 7.35 + i * .46, ZF + .03)): k.box(.075, .22, .022, .006, mat="paint2"); k.box(.045, .18, .028, .004, mat="glow", lv=1)
        line(k, s * .9, 7.3, s * .9, 9.9, .05, "yellow"); 
        for i in range(3):
            if k.hi: k.raw([(x, y, TOP + .004) for x, y in ccw([(0, 8.35 + i * .5), (s * .42, 8.05 + i * .5), (s * .42, 8.19 + i * .5), (0, 8.49 + i * .5)])], [[0, 1, 2, 3]], "white", 1, rnd=.5)
    with k.at(wallf(0, 10.25, ZF - .2, (0, 1))): P.hazard(k, 2.0, .16)
    for s in (-1, 1):
        with k.at(T(s * 1.55, 9.45, ZF)): k.box(.16, .16, .34, .02, mat="yellow"); 
        with k.at(T(s * 1.55, 9.45, ZF + .34)): P.lamp(k, .045)
    # jib crane beside the mouth and spare parts
    with k.at(T(2.05, 6.45, ZF)):
        k.lathe([(.19, 0), (.19, .08), (.10, .12), (.09, 1.95), (.12, 1.98), (.12, 2.06)], (28, 10), ["paint2", "steel", "yellow", "steel", "paint2"])
        with k.at(T(0, 0, 2.0), Rz(-22)):
            k.hull([(x, y, z) for x in (-.05, .05) for y, z in ((-.35, .02), (-.35, .16), (1.9, .06), (1.9, .14))], "yellow"); k.pipe([(0, 0, .05), (0, 0, .42), (0, 1.5, .13)], .012, (8, 3), "steel"); k.box(.2, .2, .2, .02, mat="paint2")
            with k.at(T(0, -.42, .0)): k.box(.24, .26, .20, .02, mat="team", side="paint2")
            for x in (-.02, .02): k.pipe([(x, 1.6, .06), (x, 1.6, -.95)], .006, (5, 3), "steel")
            with k.at(T(0, 1.6, -1.15)): k.box(.30, .42, .20, .03, mat="paint", side="paint2"); k.box(.32, .06, .22, .008, mat="yellow", lv=1)
    for i, (x, y, m) in enumerate(((-2.0, 5.75, "team"), (-2.0, 6.15, "paint"), (-2.35, 6.75, "paint2"), (-1.98, 6.78, "yellow"))):
        with k.at(T(x, y, ZF), Rz(8 * i - 10)): k.box(.34, .30, .24 + .05 * (i % 2), .02, mat=m, side="paint2"); P.hatch(k, .2, .16, .25 + .05 * (i % 2), m)


def sec_mast(k):
    """60 degree sector with phased arrays, tanks and the foot of the lattice mast."""
    hub_deck(k, 0); upper(k, ("pw", "tp"))
    deck(k, inset(ccw([ang(5.2, -15), ang(RH, -15), ang(RH, 15), ang(5.2, 15)]), .03), ZF, .26, "team", "paint2", 0, th=TH, detail=.6)
    for s in (-1, 1):
        with k.at(T(s * 1.18, 6.65, ZF), Rz(-s * 14)): phased(k, 1.55, 1.35)
        with k.at(T(s * 2.95, 5.75, ZF), Rz(s * 62)): P.tank(k, .27, 1.05, "paint", 3)
        k.pipe([(s * 2.5, 6.2, ZF + .3), (s * 1.9, 6.0, ZF + .3), (s * 1.9, 5.1, ZF + .3)], .035, (12, 5), "copper", collars=True)
    with k.at(T(0, 7.65, ZF)): cabinet(k, .74, .46, .32, "team")
    for s in (-1, 1):
        with k.at(T(s * 1.35, 7.82, ZF)): k.box(.16, .16, .20, .015, mat="paint2"); P.mast(k, 1.0, .020, 2)
    z = TOP + Z1 + .02
    for s in (-1, 1):
        with k.at(T(s * 1.45, 4.12, z), Rz(s * 20)): P.dish(k, .40)
    with k.at(T(0, 4.35, z)): cabinet(k, .8, .42, .22)
    with k.at(T(0, 2.85, TOP + Z1 + Z2 - .05)): cabinet(k, .60, .60, .30, "paint")


def keel(k):
    """Under side of the hub."""
    k.lathe([(1.0, -3.3), (1.7, -3.1), (2.4, -2.3), (4.4, -1.55), (6.3, ZB - .02), (6.3, ZB + .1)], (12, 12), ["dark", "paint2", "paint2", "paint", "paint2", "paint2"], phase=.5)
    with k.at(T(0, 0, -3.3), Rx(180)): k.lathe([(.86, 0), (.80, .10), (.55, .12), (.3, .05)], (48, 14), ["steel", "dark", "glow", "glow"])
    for i in range(12):
        with k.at(Rz(30 * i)): k.hull([(x, s * y, z) for s in (-1, 1) for x, y, z in ((1.7, .10, -3.1), (4.5, .14, -1.75), (6.5, .14, ZB - .2), (6.5, .14, ZB), (2.3, .1, -2.2))], "dark")


def tower_top(k):
    """Middle of the hub: octagonal tower with the bridge; origin on the second storey."""
    n = 8; c = [ang(2.0, 45 * i + 22.5) for i in range(n + 1)]; h = 1.15
    k.plate([ang(2.35, -(45 * i + 22.5)) for i in range(n)], -.12, .04, .04, mat="paint2")
    for i in range(n): storey(k, c[i:i + 2], [ang(.35, 45 * i + 22.5), ang(.35, 45 * i + 67.5)], .0, h, .94, 3, "w" if i % 2 else ("t" if i % 4 == 0 else "p"), target=.2, over=.04)
    b = 1.66; z = h
    k.lathe([(1.45, z - .03), (1.45, z + .20)], (48, 16), "dark")
    for i in range(16):
        with k.at(Rz(22.5 * i), T(1.45, 0, z + .10), Ry(90), Rz(90)): P.cuboid(k, .26, .16, .05, i % 6, lv=1)
    p = lambda r: [ang(r, -(45 * i + 22.5)) for i in range(n)]
    k.loft([[(x, y, z + q) for x, y in p(b * w)] for w, q in ((.86, .10), (1.05, .28), (1.05, .36), (1.0, .40))], "paint"); k.plate(p(b), z + .38, z + .66, 0, mat="black")
    for i in range(n):
        a = 45 * i; q = b * math.cos(math.pi / n)
        with k.at(wallf(*ang(q - .002, a), z + .52, ang(1, a))):
            for v in (-.06, .06):
                with k.at(T(0, v, 0)): P.windows(k, 16, .056, .070, .014, .92, "black")
    k.plate(p(b * 1.07), z + .65, z + .82, .05, .03, mat="team", side="paint2")
    for i in range(n): deck(k, inset(ccw([ang(b * 1.0, 45 * i - 22.5), ang(b * 1.0, 45 * i + 22.5), ang(.9, 45 * i + 22.5), ang(.9, 45 * i - 22.5)]), .03), z + .816, .14, "team" if i % 2 else "paint", "paint2", .1, angle=-45 * i, th=(.022, .032, .044), detail=.5)
    for a in (30, 150, 270):
        with at(k, b * .93, a, z + .84): P.mast(k, .55, .014, 1); 
        with at(k, b * .93, a + 60, z + .84): P.lamp(k, .04)


def dish_mod(k): big_dish(k, 2.45, tilt=40)
def radome_mod(k): radome(k, .98, .55)
def mast_mod(k): lattice(k, 3.4, .30)


def comm(k):
    """Boom outside a turret pad with a communication dish; origin at the middle of the turret pad."""
    y0, y1 = 1.55, 3.55
    for s in (-1, 1):
        beam(k, (s * .34, y0, ZF - .22), (s * .30, y1 + .3, ZF - .22), .13, .16); beam(k, (s * .28, y0, ZB + .15), (s * .30, y1, ZF - .42), .11, .13)
        for i in range(3):
            y = y0 + (y1 - y0) * i / 3; k.pipe([(s * .33, y, ZF - .24), (s * .29, y + .65, ZB + .15 + .5 * (i + 1) / 3)], .035, (10, 4), "paint2")
        railing(k, [(s * .36, 1.9, ZF - .12), (s * .34, 2.75, ZF - .12)], .20, .010, .28)
        k.pipe([(s * .46, y0, ZF - .24), (s * .44, y1, ZF - .24)], .045, (14, 5), "copper" if s > 0 else "steel", collars=True)
    k.plate([(-.36, y0 + .25), (.36, y0 + .25), (.33, y1), (-.33, y1)], ZF - .16, ZF - .12, .01, mat="dark"); deck(k, [(-.33, y0 + .28), (.33, y0 + .28), (.31, 2.8), (-.31, 2.8)], ZF - .12, .14, "paint", "paint2", .3, th=TH, detail=.4)
    with k.at(T(0, 3.62, 0)):
        k.plate(circle(.95, 12), ZF - .40, ZF, .05, .12, mat="paint2")
        for i in range(12): deck(k, inset(ccw([ang(.92, 30 * i - 15), ang(.92, 30 * i + 15), ang(.55, 30 * i + 15), ang(.55, 30 * i - 15)]), .02), ZF, .12, "team" if i % 3 == 0 else "paint", "paint2", .1, angle=-30 * i, th=TH, detail=.4)
        with k.at(T(0, 0, ZF)): big_dish(k, .98, tilt=52, rim="team")
        for a in (60, 180, 300):
            with at(k, .84, a, ZF): P.lamp(k, .034, "red" if a == 180 else "light")


MODULES = {"pad": R.pad, "turret": R.turret_pad, "segA": R.segment("A"), "segB": R.segment("B"), "spoke": R.spoke, "build": R.build_pad, "outrigger": R.outrigger, "boom": R.boom,
           "secBay": sec_bay, "secMast": sec_mast, "keel": keel, "tower": tower_top, "dish": dish_mod, "radome": radome_mod, "mast": mast_mod, "comm": comm}
POINTS = R.POINTS
LIT = ("secBay", "secMast", "tower", "build", "keel"); LITK = .85
FLAT = R.FLAT
hub_far = lambda k: k.plate(ccw(hub_poly()), ZB - .10, TOP - .012, 0, mat="paint")
FAR = {**R.FAR, "secBay": hub_far, "secMast": hub_far}
EARLY = R.EARLY + ("spoke",)
ZT = TOP + Z1 + Z2 - .06                                  # roof of the second storey


def _sec(k):
    for r, r0, z0, z1 in ((5.25, 3.6, TOP, TOP + Z1), (3.65, 1.7, TOP + Z1, ZT)): k.plate(ccw([ang(r, a) for a in (-30, 0, 30)] + [ang(r0, 30), ang(r0, -30)]), z0, z1, 0)


def _bay(k): _sec(k); k.plate([(-1.74, 4.3), (1.74, 4.3), (1.74, 7.1), (-1.74, 7.1)], TOP, TOP + 1.74, 0); k.plate([(-1.75, 7.9), (1.75, 7.9), (1.2, 10.2), (-1.2, 10.2)], ZF - .4, TOP - .01, 0)


def _dish(r, tilt, z=0, y=0):
    def fn(k):
        with k.at(T(0, y, z)):
            k.lathe([(r * .36, 0), (r * .2, r * .74)], (40, 5), "paint")
            with k.at(T(0, 0, r * .74), Rx(-tilt), T(0, 0, r * .1)): k.lathe([(.001, -.09), (r * .6, .10 * r), (r, r * .40), (r * .6, .16 * r), (.001, .02)], (40, 9), "paint")
    return fn


FAR3 = {"build": R.wall_far, "secBay": _bay, "secMast": _sec, "tower": far_shape(("p", [(2.0, 0), (1.85, 1.15), (1.75, 1.95), (.001, 1.98)], 8)), "dish": _dish(2.45, 40), "comm": lambda k: (_dish(.98, 52, ZF, 3.62)(k), k.plate([(-.4, 1.6), (.4, 1.6), (.9, 3.6), (-.9, 3.6)], ZF - .4, ZF, 0)),
        "radome": far_shape(("p", [(.80, 0), (.80, .75), (.98, 1.16), (.68, 1.86), (.001, 2.14)], 7)), "mast": far_shape(("b", -.15, .15, -.15, .15, 0, 3.4), ("b", -.42, .42, .12, .36, 1.6, 2.3)), "keel": far_shape(("p", [(1.2, -3.3), (2.4, -2.3), (6.3, ZB)], 6))}
FAR2 = ("mast",)
LEVELS = {1: R.LEVELS[1] + [("secBay" if i % 2 == 0 else "secMast", 0, 0, 0, -(30 + 60 * i)) for i in range(6)] + [("keel", 0, 0, 0, 0), ("tower", 0, 0, ZT, 0), ("dish", 0, 0, ZT + 1.98, 200)] +
             [("radome", *ang(3.05, a), ZT, -a) for a in (30, 150, 270)] + [("mast", *ang(4.45, a), TOP + Z1 - .03, -a) for a in (62, 182, 302)] + [("comm", *ang(RR, a), 0, -a) for a in (120, 180, 240)]}
