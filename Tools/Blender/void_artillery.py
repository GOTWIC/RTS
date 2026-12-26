"""Void artillery: one siege weapon with a ship around its breech.  Three long rails hold a filament of void energy, five floating rings focus it;
the open core sits where the rails meet, two crescent wings sweep back from it."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from voidship import *

NAME = "Ship_VoidArtillery"; LEN = 12.0; FINE = .06; AO_DIST = 1.1; TEX = 4096; BAKE = 4096

RULES = dict(team=(.03, .08), lod0=(20000, 45000))

AX = .16                                                        # height of the weapon axis
HULL = Body([(0, .55, .0, .05, .05), (0, .05, .02, .62, .36), (0, -.9, .06, .98, .52), (0, -2.2, .10, .92, .56), (0, -3.6, .08, .68, .48), (0, -4.65, .04, .50, .44)], e=.93, flat=.85)
RAIL = Body([(.30, 6.42, AX, .02, .02), (.38, 5.5, AX, .10, .10), (.52, 3.6, AX, .17, .16), (.66, 1.5, AX, .24, .22), (.70, .0, AX - .02, .30, .27), (.62, -1.0, AX - .06, .22, .20)])
KEEL = Body([(0, 6.10, AX - .30, .02, .02), (0, 5.2, AX - .38, .10, .09), (0, 3.3, AX - .52, .17, .14), (0, 1.4, AX - .66, .26, .20), (0, -.6, AX - .72, .36, .24), (0, -2.8, -.42, .30, .20), (0, -4.3, -.30, .04, .04)])
WING = Body([(.62, .10, .02, .10, .08), (1.35, -.25, .03, .48, .17, 4), (2.45, -1.25, .06, .74, .20, 8), (3.28, -2.75, .12, .72, .19, 12), (3.48, -4.25, .16, .46, .14, 12), (3.12, -5.62, .14, .02, .02, 8)])
INNER = Body([(1.05, -1.55, .10, .10, .06), (1.72, -2.15, .16, .28, .10, 6), (2.12, -3.05, .22, .32, .10, 10), (2.10, -4.00, .24, .20, .08, 10), (1.86, -4.75, .22, .02, .02, 8)])
HORN = Body([(1.30, 2.75, -.16, .015, .015), (1.52, 1.95, -.13, .13, .06, 6), (1.62, .95, -.06, .22, .09, 9), (1.44, .0, .0, .20, .10, 8), (1.1, -.6, .02, .08, .06, 4)])
BRIDGE = Body([(0, -1.75, .66, .03, .03), (0, -2.10, .74, .24, .11), (0, -2.65, .79, .33, .15), (0, -3.25, .75, .24, .12), (0, -3.85, .62, .03, .04)])
FIN = Body([(3.05, -2.3, .24, .02, .02), (3.35, -3.1, .48, .30, .042, 62), (3.62, -4.3, .92, .34, .042, 58), (3.78, -5.55, 1.34, .02, .015, 56)])
CORE_Y = -.55


def weapon(k):
    k.group("weapon"); note(k, "body", Body([(0, 5.6, AX, .03, .03), (0, 2.6, AX, .11, .11), (0, .1, AX, .13, .13)]), 0, 1, None)
    with k.at(T(0, .05, AX), Rx(-90)):
        k.lathe([(.075, 0), (.085, .3), (.060, 2.2), (.042, 4.6), (.002, 5.85)], (20, 7), "glow")
        for i in range(14):                                                    # standing wave along the filament
            z = .45 + .36 * i; r = .105 - .0035 * i
            k.lathe([(r * .5, z - .05), (r, z), (r * .5, z + .05)], (20, 6), "light" if i % 3 == 0 else "glow", lv=0 if i % 3 == 0 else 1)
    for y, r, s, tm in ((.95, 1.16, 6, ()), (2.05, 1.02, 5, ()), (3.10, .88, 5, ()), (4.10, .74, 4, ()), (5.00, .60, 4, range(4))):
        with k.at(T(0, y, AX - .06), Rx(90)):
            ring(k, r, .13, .24, ("paint", "paint2"), (120, 30), gap=9, seg=s, team=tm)
            with k.at(T(0, 0, -.0)): k.lathe([(r * .915, -.028), (r * .925, 0), (r * .915, .028), (r * .90, 0)], (80, 24), "glow", closed=True)
            k.lathe([(r * 1.062, -.02), (r * 1.075, -.02), (r * 1.075, .02), (r * 1.062, .02)], 90, "copper", closed=True, lv=1)
            for i in range(s):
                with k.at(Rz(360 / s * i), T(r, 0, 0)): k.lathe([(.03, -.15), (.055, -.05), (.055, .05), (.03, .15)], (16, 6), ["steel", "light", "steel"])
                with k.at(Rz(360 / s * (i + .5)), T(r * 1.075, 0, 0), Ry(90)): iris(k, .075) if k.hi else None
            for i in range(s * 8):
                with k.at(Rz(360 / s / 8 * i + 3), T(r * 1.068, 0, .075)): k.box(.018, .045, .030, .004, mat="nozzle", lv=1)


def rail(k, B, n, up, seed, team=()):
    k.group(n)
    tube(k, B, seam(6, 90 if n != "keel" else 270, both_=False), n=(170, 20), m=(56, 10)); cap(k, B, 0, .05, .028)
    r = [(.045, .12)] + rows(.125, .97, 9, .2)
    for j, (a0, a1) in enumerate(up): plating(k, B, r, [(a0, a1)], ("paint", "paint2"), team={(i, 0) for i, q in team if q == j}, h=.030, lift=.024, seed=seed + j, nose=0, gills=.08, split=.0)
    ribs(k, B, .05, .96, 80, 0, 360, .008, .008, "nozzle", alt="dark")
    for i in range(6):                                                         # emitters that look at the filament
        t = .10 + .13 * i; C, T_, S_, U, w, h = B.at(t); d = (Vector((0, C.y, AX)) - C).normalized()
        with k.at(frame(C + d * (w * .92), (0, 1, 0), d)): k.lathe([(.055, -.05), (.055, .035), (.036, .055), (.030, .02), (.0001, .02)], (18, 7), ["steel", "nozzle", "dark", "light", "light"])


def hull(k):
    k.group("hull")
    tube(k, HULL, seam(3, 34, cross=(.50, .78)), n=(120, 14), m=(120, 16))
    r = [(.06, .235)] + rows(.245, .965, 6, .1)
    for m in (0, 1):
        f = (lambda q: [(180 - b, 180 - a) for a, b in q]) if m else (lambda q: q)
        plating(k, HULL, r, f([(-12, 30)]), team={(4, 0)}, h=.052, lift=.036, seed=25, nose=0)
        plating(k, HULL, r, f([(38, 86)]), team={(2, 0)}, skip={(0, 0), (1, 0)}, h=.052, lift=.040, seed=26)
        plating(k, HULL, r, [(188, 226), (229, 267)] if m else [(273, 311), (314, 352)], ("paint2", "paint2", "paint"), h=.040, lift=.03, seed=27, nose=0)
        windows(k, HULL, .50, .76, 180 - 15 if m else 15, 16, .094, seed=5 + m)
    ribs(k, HULL, .10, .96, 44, 0, 360, .011, .011, "paint2", alt="nozzle")
    for a in (34, 146): vein(k, HULL, [(.24, a), (.955, a)], .015, "glow", .020)
    band(k, HULL, .60, .20, -8, 188, h=.099, n=14)
    k.group("stern")                                                           # third drive in the middle, in a ribbed collar
    with k.at(T(0, -4.62, .04)):
        with k.at(Rx(90)):
            k.lathe([(.50, -.06), (.52, .02), (.50, .10), (.44, .14), (.38, .14), (.36, .05), (.0001, .05)], (72, 20), ["paint2", "paint", "paint", "steel", "dark", "dark", "dark"])
            k.lathe([(.395, .13), (.42, .152), (.445, .13)], 72, "glow", lv=1)
            for i in range(30):
                with k.at(Rz(12 * i), T(.515, 0, .05)): k.box(.024, .045, .085, .006, mat="nozzle" if i % 3 else "paint2", lv=1)
        with k.at(T(0, -.05, 0)): void_engine(k, .30, .74, 6, team=())
    k.group("core")
    with k.at(T(0, CORE_Y, .46)): orb(k, .46, 8)
    for s in (1, -1):                                                          # feed lines from the core to the rails
        for d in (0, .09, .18): k.pipe([(s * (.42 + d), CORE_Y + .30, .52), (s * (.55 + d * .8), CORE_Y + .85, .50), (s * (.60 + d * .5), CORE_Y + 1.4, .40)], .024, (10, 4), "copper" if d != .09 else "glow", bend=.2)
    k.group("bridge")
    tube(k, BRIDGE, "paint2", n=(50, 10), m=(56, 14))
    for a0, a1 in ((24, 88), (92, 156)): shell(k, BRIDGE, .06, .52, a0, a1, .020, "paint", "nose", trace=3); shell(k, BRIDGE, .54, .95, a0, a1, .020, "paint2", "tail", trace=2)
    for a in (6, 174): windows(k, BRIDGE, .12, .66, a, 15, .018, .030, .042, .1, seed=int(a))
    for x in (-.07, .07): k.pipe([(x, -3.0, .86), (x * 1.5, -3.3, 1.04), (x * 1.8, -3.75, 1.26)], .010, (8, 4), "steel", bend=.08)


def side(k, n):
    k.group("wing" + n)
    tube(k, WING, seam(3.2, 90, cross=(.36, .64)), n=(170, 20), m=(90, 12)); cap(k, WING, .955, 1, .036, n=(20, 5))
    r = rows(.05, .855, 8, .05) + [(.86, .957)]
    plating(k, WING, r, [(5, 86)], team={(6, 0)}, h=.036, lift=.026, seed=31, tail=8, gills=.35)
    plating(k, WING, r, [(94, 176)], h=.036, lift=.026, seed=33, tail=8, gills=.30)
    plating(k, WING, r, [(187, 268), (272, 353)], ("paint2", "paint2", "paint"), h=.030, lift=.02, seed=35, tail=8, gills=.10)
    band(k, WING, .30, .20, h=.069); band(k, WING, .775, .15, h=.069, second=0)
    ribs(k, WING, .05, .94, 74, 82, 98, .010, .010, "nozzle", alt="dark")
    vein(k, WING, [(.03, 180), (.955, 180)], .018, "copper", .016, n=60); vein(k, WING, [(.05, 0), (.955, 0)], .020, "steel", .016, n=60)
    k.group("inner" + n)
    tube(k, INNER, seam(5, 90), n=(90, 12), m=(60, 10)); cap(k, INNER, .94, 1, .026)
    for a0, a1 in ((6, 84), (96, 174)): plating(k, INNER, rows(.06, .80, 4) + [(.81, .943)], [(a0, a1)], ("paint",), h=.026, lift=.018, seed=a1, tail=4, gills=.5)
    shell(k, INNER, .05, .93, 190, 350, .02, "paint2", "leaf", trace=3)
    for t in (.30, .55):                                                       # links between the two crescents
        a, b = INNER.p(t, 180 if INNER.at(t)[2].x > 0 else 0), WING.p(t * .8 + .12, 0 if WING.at(.5)[2].x < 0 else 180); c = INNER.p(t, 0 if INNER.at(t)[2].x > 0 else 180); q = a if a.x > c.x else c
        w0, w1 = WING.p(t * .8 + .12, 0), WING.p(t * .8 + .12, 180); w = w0 if w0.x < w1.x else w1
        for d in (-.07, .0, .07): k.pipe([(q.x - .06, q.y + d, q.z), (w.x + .06, w.y + d, w.z)], .020 if d else .030, (10, 4), "nozzle" if d else "glow", bend=0)
    k.group("horn" + n)
    tube(k, HORN, seam(5, 90), n=(90, 12), m=(60, 10)); cap(k, HORN, 0, .05, .028)
    for a0, a1 in ((6, 84), (96, 174)): plating(k, HORN, [(.045, .20)] + rows(.21, .96, 4), [(a0, a1)], team={(2, 0)} if a0 == 6 else (), h=.026, lift=.018, seed=a1 + 5, nose=0)
    for a, b in rows(.10, .95, 4): shell(k, HORN, a, b - .01, 190, 350, .02, "paint2", trace=2)
    k.group("fin" + n)
    tube(k, FIN, "paint2", n=(50, 8), m=(32, 8))
    for a0, a1 in ((8, 172), (188, 352)): shell(k, FIN, .15, .50, a0, a1, .016, "paint", "nose", n=(3, 3), trace=4); shell(k, FIN, .51, .67, a0, a1, .016, "paint2", "rect", n=(3, 2), trace=3); tip(k, FIN, .68, .95, a0, a1, .016)
    vein(k, FIN, [(.03, 0), (.97, 0)], .014, "steel", .008)
    k.group("cells" + n)                                                       # charge cells along the hull
    for i in range(3):
        with k.at(T(1.02 - .10 * i, -1.62 - .74 * i, -.16), Rx(90), Rz(20)):
            k.lathe([(.002, -.30), (.11, -.25), (.15, -.18), (.15, -.12), (.115, -.10), (.115, .10), (.15, .12), (.15, .18), (.11, .25), (.002, .30)], (36, 10), ["paint2", "paint2", "steel", "dark", "glow", "dark", "steel", "paint2", "paint2"])
            for j in range(8):
                with k.at(Rz(45 * j), T(.128, 0, 0)): k.box(.020, .026, .24, .004, mat="nozzle", lv=1)
    k.group("engine" + n)
    P_ = Body([(.50, -2.9, -.02, .03, .03), (.72, -3.6, .0, .28, .22), (.86, -4.35, .02, .36, .34), (.88, -4.8, .02, .33, .33)]); tube(k, P_, seam(5, 48), n=(40, 8), m=(60, 12))
    for a0, a1 in ((52, 128), (-30, 44), (136, 210), (214, 326)): plating(k, P_, rows(.12, .97, 3), [(a0, a1)], team={(1, 0)} if a0 == 52 else (), h=.030, lift=.024, seed=a0 + 70)
    with k.at(T(.88, -4.76, .02), Rz(-0)): void_engine(k, .38, .92, 6, team=())


def build(k):
    weapon(k); hull(k)
    for s, n in ((1, "R"), (-1, "L")):
        with k.at(Sc(s, 1, 1)):
            rail(k, RAIL, "rail" + n, [(100, 172), (8, 80), (190, 350)], 41, team={(3, 1), (7, 1), (5, 0)}); side(k, n)
    rail(k, KEEL, "keel", [(8, 172), (184, 262), (278, 356)], 51)


EMPTIES = {"Engine_0": (-.88, -5.75, .02), "Engine_1": (.88, -5.75, .02), "Engine_2": (0, -5.45, .04), "Muzzle_0": (0, 6.45, AX)}
