"""Void destroyer: a spear with a row of open cores along its back; two great mantles sweep back from its shoulders, two mandibles flank the bow.
Two heavy lances between hull and talons, four projector turrets, three claw drives."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from voidship import *

NAME = "Ship_VoidDestroyer"; LEN = 17.0; FINE = .075; AO_DIST = 1.4; TEX = 4096; BAKE = 4096
SEG[0] = .42
RULES = dict(team=(.03, .08), lod0=(20000, 45000))

HULL = Body([(0, 8.45, -.16, .03, .03), (0, 7.3, -.10, .26, .20), (0, 5.0, .0, .62, .44), (0, 1.8, .09, 1.06, .74), (0, -1.6, .12, 1.22, .86), (0, -4.4, .08, .98, .74), (0, -6.15, .0, .70, .62)], e=.94, flat=.82)
UP = Body([(1.95, 5.10, .0, .02, .02), (2.42, 3.6, .04, .30, .11, 8), (3.12, 1.6, .12, .66, .20, 12), (3.72, -1.0, .24, .98, .27, 15), (3.96, -3.6, .36, .94, .26, 17), (3.72, -6.0, .44, .58, .19, 16), (3.05, -8.35, .40, .03, .03, 10)])
LO = Body([(.90, 7.7, -.72, .02, .02), (1.36, 6.0, -.80, .22, .10, -8), (1.92, 3.4, -.88, .44, .16, -14), (2.14, .2, -.90, .52, .18, -18), (1.92, -3.0, -.78, .38, .14, -14), (1.45, -5.6, -.58, .03, .03, -8)])
CREST = Body([(0, -1.40, .95, .04, .04), (0, -1.9, 1.04, .17, .16), (0, -2.9, 1.12, .25, .24), (0, -4.3, .98, .20, .22), (0, -5.6, .74, .09, .12), (0, -6.3, .62, .02, .02)])
BRIDGE = Body([(0, -1.75, 1.34, .03, .03), (0, -2.15, 1.42, .30, .11), (0, -2.75, 1.48, .44, .15), (0, -3.35, 1.46, .34, .12), (0, -3.95, 1.40, .03, .03)])
FIN = Body([(3.75, -2.6, .55, .03, .03), (4.12, -3.9, .86, .52, .060, 56), (4.62, -5.7, 1.50, .62, .060, 52), (5.02, -8.1, 2.30, .03, .02, 50)])
ARMS = [Body([(.80, 2.1, .14, .32, .16), (1.45, 1.75, .06, .21, .09), (2.05, 1.65, .06, .20, .085), (2.75, 1.8, .10, .30, .10)]),
        Body([(1.0, -.6, .16, .38, .19), (1.65, -.95, .15, .26, .10), (2.25, -1.1, .16, .25, .10), (3.05, -1.1, .22, .38, .12)]),
        Body([(.85, -3.3, .12, .38, .19), (1.50, -3.75, .16, .26, .10), (2.25, -4.0, .24, .25, .10), (3.25, -4.1, .34, .38, .12)])]
POD = Body([(1.42, -3.3, -.22, .03, .03), (1.50, -4.0, -.22, .30, .26), (1.56, -5.0, -.20, .40, .37), (1.58, -5.75, -.20, .37, .36)], e=.95)
ORBS = (1.42, .60, -.22)


def hull(k):
    k.group("hull")
    tube(k, HULL, seam(3, 38, cross=(.735,)), n=(160, 18), m=(120, 16))
    r = [(.012, .16)] + rows(.17, .955, 9, .15)
    side = [(-10, 34)]; roof = [(42, 86)]
    for m in (0, 1):
        f = (lambda q: [(180 - b, 180 - a) for a, b in q]) if m else (lambda q: q)
        plating(k, HULL, r, f(side), team={(8, 0)}, h=.060, lift=.045, seed=5, nose=0)
        plating(k, HULL, r, f(roof), team={(1, 0), (8, 0), (9, 0)}, skip={(4, 0), (5, 0)}, h=.062, lift=.050, seed=6, nose=0)
        for a, b in r[4:6]: shell(k, HULL, a, b - .003, *((180 - 58, 180 - 42) if m else (42, 58)), .070, "paint", lift=.03, trace=1)          # sills of the core bay
        plating(k, HULL, r, [(188, 226), (229, 267)] if m else [(273, 311), (314, 352)], ("paint2", "paint2", "paint"), h=.045, lift=.035, seed=7, nose=0, gills=.12)
        windows(k, HULL, .52, .66, 180 - 16 if m else 16, 22, .112, seed=3 + m); windows(k, HULL, .70, .84, 180 - 24 if m else 24, 16, .112, seed=8 + m)
    ribs(k, HULL, .17, .95, 54, 0, 360, .012, .012, "paint2", alt="nozzle")
    for a in (38, 142): vein(k, HULL, [(.165, a), (.95, a)], .018, "glow", .024)
    for a in (-13, 193): vein(k, HULL, [(.10, a), (.95, a)], .020, "steel", .030)
    band(k, HULL, .205, .26, -8, 188, h=.110, n=14); band(k, HULL, .845, .26, -8, 188, h=.122, second=0, n=14)
    # core bay: ribbed floor, cables between the cores
    ribs(k, HULL, .43, .64, 28, 58, 122, .020, .020, "nozzle", alt="paint2")
    for i in range(7): vein(k, HULL, [(.43, 64 + 8.7 * i), (.64, 64 + 8.7 * i)], .014, ("copper", "paint2", "dark")[i % 3], .045, lv=1)
    k.group("orbs")
    for y in ORBS:
        with k.at(T(0, y, .80)): orb(k, .27, 6)
    k.group("crest")
    tube(k, CREST, seam(8, 40), n=(80, 10), m=(60, 10))
    for a0, a1 in ((44, 136), (-20, 36), (144, 200)): plating(k, CREST, [(.03, .20)] + rows(.21, .97, 5), [(a0, a1)], team={(2, 0)} if a0 == 44 else (), h=.030, lift=.022, seed=a0 + 40, nose=0, tail=5)
    k.group("bridge")
    tube(k, BRIDGE, "paint2", n=(50, 10), m=(60, 14))
    for a0, a1 in ((22, 88), (92, 158)): shell(k, BRIDGE, .06, .55, a0, a1, .024, "paint", "nose", trace=3); shell(k, BRIDGE, .57, .95, a0, a1, .024, "paint2", "tail", trace=2)
    for a in (4, 176): windows(k, BRIDGE, .14, .66, a, 17, .022, .034, .046, .1, seed=int(a))
    for a0, a1 in ((196, 268), (272, 344)): shell(k, BRIDGE, .08, .93, a0, a1, .020, "paint2", "leaf")
    for x in (-.10, .10): k.pipe([(x, -3.05, 1.60), (x * 1.5, -3.35, 1.82), (x * 1.6, -3.9, 2.14)], .014, (8, 4), "steel", bend=.1)
    # belly keel
    k.group("belly")
    K = Body([(0, 4.0, -.40, .03, .03), (0, 2.8, -.58, .26, .12), (0, -.6, -.72, .40, .17), (0, -3.6, -.62, .30, .14), (0, -5.4, -.46, .03, .03)])
    tube(k, K, lambda t, a: "glow" if 262 < a < 278 and .12 < t < .88 else "dark", n=(90, 12), m=(72, 12))
    for a0, a1 in ((186, 258), (282, 354)): plating(k, K, rows(.05, .95, 8), [(a0, a1)], ("paint2",), h=.030, lift=.02, seed=9)
    ribs(k, K, .10, .90, 40, 250, 290, .012, .008, "steel")


def talon(k, B, n, r, up, dn, team, cr, h, tips=(.045, .955)):
    k.group(n)
    tube(k, B, seam(3.4, 90, cross=cr), n=(200, 22), m=(90, 12)); cap(k, B, 0, tips[0] + .006, .045, n=(20, 5)); cap(k, B, tips[1] - .004, 1, .040, n=(20, 5))
    for j, (a0, a1) in enumerate(up): plating(k, B, r, [(a0, a1)], team={(i, 0) for i, q in team if q == j}, h=h, lift=h * .7, seed=11 + j + len(r), nose=0, tail=len(r) - 1)
    plating(k, B, r, dn, ("paint2", "paint2", "paint"), h=h * .8, lift=h * .5, seed=15, nose=0, tail=len(r) - 1, gills=.10)
    ribs(k, B, .06, .94, 90, 82, 98, .012, .012, "nozzle", alt="dark")
    vein(k, B, [(.03, 0), (.955, 0)], .024, "steel", .018, n=60); vein(k, B, [(.05, 180), (.955, 180)], .020, "copper", .018, n=60)


def side(k, n):
    k.group("arm" + n)
    for i, A in enumerate(ARMS): arm(k, A, n=12)
    for y, z in ((1.7, -.40), (-2.2, -.40)):                                                        # struts to the lower pair
        A = Body([(.80, y, z, .20, .12), (1.25, y - .1, z - .22, .13, .08), (1.72, y - .12, z - .46, .18, .09)]); arm(k, A, (.35, .72), 8, ((.02, .30),))
    talon(k, UP, "up" + n, [(.043, .115)] + rows(.12, .86, 8, .1) + [(.862, .955)], [(5, 86), (94, 176)], [(187, 268), (272, 353)], {(1, 0), (2, 0), (8, 0)}, (.120, .397, .674), .042)
    windows(k, UP, .36, .60, 172, 26, .062, seed=21)
    band(k, UP, .172, .34, h=.070); band(k, UP, .80, .24, h=.068, second=0)
    for t in (.26, .52, .71):
        with k.at(UP.on(t, 40, .055)): iris(k, .10)
    talon(k, LO, "lo" + n, [(.043, .15)] + rows(.155, .86, 5) + [(.862, .955)], [(5, 86), (94, 176)], [(190, 350)], {(1, 0)}, (.42,), .034)
    band(k, LO, .20, .20, h=.056, second=0)
    k.group("fin" + n)
    tube(k, FIN, "paint2", n=(70, 10), m=(40, 8))
    for a0, a1 in ((8, 172), (188, 352)):
        shell(k, FIN, .16, .44, a0, a1, .020, "paint", "nose", n=(3, 4), trace=4); shell(k, FIN, .45, .69, a0, a1, .020, "paint2" if a0 < 90 else "paint", "rect", n=(3, 2), trace=3); tip(k, FIN, .70, .95, a0, a1, .020)
    vein(k, FIN, [(.03, 0), (.97, 0)], .018, "steel", .010)
    k.group("lance" + n)
    with k.at(T(1.55, 3.55, -.22)): lance(k, 4.2, .24, 4)
    G = Body([(1.55, 3.6, -.22, .06, .06), (1.58, 2.9, -.18, .18, .15), (1.52, 1.9, -.08, .21, .16), (1.30, .7, .0, .10, .10)]); tube(k, G, seam(10, 40), n=(40, 8), m=(40, 9))
    for a0, a1 in ((44, 136), (-30, 36), (144, 210), (214, 326)): plating(k, G, rows(.10, .92, 3), [(a0, a1)], h=.026, lift=.02, seed=a0 + 60)
    ribs(k, G, .06, .94, 22, 0, 360, .010, .010, "nozzle")
    k.group("pod" + n)
    tube(k, POD, seam(5, 45), n=(50, 10), m=(60, 12))
    for a0, a1 in ((49, 131), (-30, 41), (139, 210), (214, 268), (272, 326)): plating(k, POD, [(.03, .30)] + rows(.31, .97, 3), [(a0, a1)], team={(2, 0)} if a0 == 49 else (), h=.034, lift=.028, seed=a0 + 90, nose=0)
    P_ = Body([(.80, -4.5, -.05, .40, .14), (1.22, -4.6, -.12, .34, .12)]); tube(k, P_, "paint2", n=(6, 2), m=(24, 8)); ribs(k, P_, .1, .9, 5, 0, 360, .012, .01, "nozzle")
    with k.at(T(1.58, -5.72, -.20)): void_engine(k, .41, 1.10, 6, team=())
    for i, (t, a) in enumerate(((.37, 50), (.80, 48))):
        k.group("gun%s%d" % (n, i)); C = HULL.p(t, a, .03)
        with k.at(T(*C), Ry(24)): projector(k, .20, .95)


def build(k):
    hull(k)
    for s, n in ((1, "R"), (-1, "L")):
        with k.at(Sc(s, 1, 1)): side(k, n)
    k.group("engine")
    with k.at(T(0, -6.08, .0)): void_engine(k, .80, 1.75, 8, team=())


def _g(t, a): p = HULL.p(t, a, .03); return p.x, p.y + 1.05, p.z + .18


EMPTIES = {"Engine_0": (0, -8.0, 0), "Engine_1": (-1.58, -6.95, -.2), "Engine_2": (1.58, -6.95, -.2), "Muzzle_0": (-1.55, 7.8, -.22), "Muzzle_1": (1.55, 7.8, -.22)}
for _i, (_t, _a) in enumerate(((.37, 130), (.37, 50), (.80, 132), (.80, 48))): EMPTIES["Muzzle_%d" % (_i + 2)] = _g(_t, _a)
