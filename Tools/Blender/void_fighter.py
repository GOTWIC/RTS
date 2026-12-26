"""Void fighter: a teardrop hull held between two great talons that reach forward past the nose; the talons float on glowing arms.
One claw drive at the stern, two projectors under the talons."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from voidship import *

NAME = "Ship_VoidFighter"; LEN = 6.0; FINE = .05; AO_DIST = .7; BOTTOM = .45
FINER[0] = 1.6
RULES = dict(team=(.03, .08))                                # narrow accents instead of painted plates, as in the whole void fleet

HULL = Body([(0, 2.42, -.05, .02, .02), (0, 2.05, -.02, .13, .09), (0, 1.35, .02, .29, .20), (0, .35, .05, .42, .29), (0, -.75, .05, .40, .29), (0, -1.55, .03, .30, .24), (0, -2.02, .0, .24, .22)], e=.95, flat=.80)
TALON = Body([(.86, 3.02, -.12, .015, .015), (1.17, 2.30, -.09, .115, .055, 8), (1.56, 1.25, -.02, .27, .095, 10), (1.76, .10, .03, .40, .125, 12), (1.62, -1.05, .05, .42, .125, 14), (1.20, -2.05, .05, .27, .085, 12), (.80, -2.86, .02, .02, .02, 8)], e=1.0)
ARM_F = Body([(.30, .42, .06, .20, .10), (.72, .22, .05, .13, .055), (1.12, .20, .04, .12, .050), (1.50, .30, .03, .17, .06)], up=(0, 0, 1))
ARM_R = Body([(.26, -.85, .06, .26, .11), (.68, -1.05, .06, .16, .060), (1.05, -1.18, .06, .15, .055), (1.42, -1.20, .05, .20, .06)], up=(0, 0, 1))
FIN = Body([(1.50, -.45, .10, .02, .02), (1.70, -.95, .26, .16, .030, 62), (1.95, -1.60, .58, .20, .030, 58), (2.12, -2.25, .92, .02, .012, 55)])


def hull(k):
    k.group("hull")
    tube(k, HULL, seam(2.7, 41, cross=(.424, .764)), n=(120, 120), m=(90, 14))
    # nose: closed cap of four shells, then overlapping rings of plates like the back of an insect
    for a0, a1, m in ((6, 88, "paint"), (92, 174, "paint"), (186, 268, "paint2"), (272, 354, "paint2")): shell(k, HULL, .02, .235, a0, a1, .030, m, "nose", lift=.020, n=(3, 4), trace=3 if a0 < 180 else 0)
    ts = [.245, .43, .60, .77, .945]
    for i, (a, b) in enumerate(zip(ts[:-1], ts[1:])):
        for s in (0, 1):
            f = lambda x: x if not s else 180 - x
            if i: shell(k, HULL, a, b - .012, f(44), f(84), .052, "paint2" if i == 1 else VIOLET if i == 3 else "paint", "rect", lift=.030, n=(2, 2), slits=3 if i in (1, 3) else 0, trace=0 if i in (1, 3) else 4)
            shell(k, HULL, a, b - .012, f(-8), f(38), .046, "paint" if i % 2 else "paint2", "rect", lift=.034, n=(2, 2), trace=(0, 3, 2, 3)[i])
        for s in (0, 1): shell(k, HULL, a, b - .012, 186 if s else 274, 266 if s else 354, .035, "paint2", "rect", lift=.030, n=(2, 2), inlay="paint2" if i % 2 else None)
    ribs(k, HULL, .26, .93, 26, 0, 360, .009, .010, "paint2", alt="nozzle")
    for a in (41, 139): vein(k, HULL, [(.24, a), (.94, a)], .012, "glow", .020)
    band(k, HULL, .625, .10, -6, 186, h=.090, n=14)
    # dorsal keel: slim crest with lenses
    C = Body([(0, .10, .33, .02, .02), (0, -.30, .39, .055, .06), (0, -1.00, .385, .060, .07), (0, -1.65, .30, .035, .05), (0, -1.95, .26, .01, .01)])
    tube(k, C, "paint2", n=(30, 8), m=(24, 8)); shell(k, C, .16, .80, 30, 150, .018, "paint", "leaf", n=(2, 4))
    for t in (.26, .40, .54, .68):
        with k.at(C.on(t, 90, .018)): k.lathe([(.026, -.01), (.026, .008), (.017, .012), (.015, .002)], (18, 6), ["steel", "steel", "light", "light"], lv=1)
    k.group("cockpit"); cockpit(k, 1.62, .18, .235, .20, .20)
    # sill plates that hold the canopy
    for s in (0, 1):
        f = lambda x: x if not s else 180 - x
        shell(k, HULL, .255, .43, f(46), f(68), .060, "paint", "leaf", n=(2, 3), lift=.01)
    # belly: long keel with a glowing slot
    k.group("belly")
    K = Body([(0, 1.05, -.17, .02, .02), (0, .55, -.23, .12, .05), (0, -.45, -.24, .15, .06), (0, -1.35, -.19, .10, .05), (0, -1.75, -.16, .02, .02)])
    tube(k, K, lambda t, a: "glow" if 255 < a < 285 and .2 < t < .8 else "paint2", n=(30, 8), m=(36, 10)); ribs(k, K, .22, .78, 14, 200, 340, .008, .006, "steel")


def side(k, n):
    # arms first: they grow out of the hull and only nearly touch the talon
    k.group("arm" + n)
    for A, cnt in ((ARM_F, 7), (ARM_R, 9)):
        tube(k, A, lambda t, a: "glow" if .57 < t < .79 and a % 60 > 25 else "dark", n=(48, 8), m=(48, 10))
        for t0, t1 in ((.02, .30), (.32, .54)):
            for a0, a1 in ((10, 170), (190, 350)): shell(k, A, t0, t1, a0, a1, .024, "paint" if a0 < 90 else "paint2", "rect", lift=.012, n=(3, 1))
        for a0, a1 in ((10, 170), (190, 350)): shell(k, A, .82, .98, a0, a1, .024, "paint2", "rect", n=(3, 1))
        ribs(k, A, .56, .81, 9, 0, 360, .010, .012, "nozzle", lv=1)
        for a in (0, 180): vein(k, A, [(.05, a), (.95, a)], .010, "copper", .028, lv=0)
    k.group("talon" + n)
    tube(k, TALON, seam(3.2, cross=(.309, .609)), n=(120, 108), m=(72, 12)); cap(k, TALON, 0, .05, .030); cap(k, TALON, .955, 1, .028)
    ts = [.045, .17, .315, .465, .615, .765, .965]
    for i, (a, b) in enumerate(zip(ts[:-1], ts[1:])):
        o = "nose" if i == 0 else "tail" if i == 5 else "rect"; b -= .008
        shell(k, TALON, a, b, 4, 85, .032, ("paint", "paint", "paint2", VIOLET, "paint", "paint2")[i], o, lift=.016, n=(3, 3), inlay=None, slits=3 if i in (1, 4) else 0, trace=(0, 0, 3, 4, 0, 2)[i])
        shell(k, TALON, a, b, 95, 176, .030, ("paint2", "paint", "paint", "paint2", "paint", "paint2")[i], o, lift=.018, n=(3, 3), inlay=(None, "paint2", None, "paint2", None, None)[i], trace=(2, 0, 3, 0, 4, 2)[i])
        shell(k, TALON, a, b, 187, 353, .024, "paint2", o, lift=.012, n=(4, 2), inlay="paint2" if i in (2, 3) else None)
    band(k, TALON, .205, .115, h=.050); band(k, TALON, .795, .080, h=.053, second=0)
    ribs(k, TALON, .10, .90, 60, 80, 100, .008, .010, "nozzle", alt="dark")
    # leading edge: bright metal blade line
    vein(k, TALON, [(.03, 0), (.95, 0)], .016, "steel", .012, n=50); vein(k, TALON, [(.05, 180), (.95, 180)], .013, "copper", .012, n=50)
    k.group("fin" + n)
    tube(k, FIN, "paint2", n=(30, 7), m=(28, 8))
    for a0, a1 in ((8, 172), (188, 352)): shell(k, FIN, .18, .60, a0, a1, .012, "paint", "nose", n=(3, 3), trace=3); tip(k, FIN, .61, .94, a0, a1, .012)
    vein(k, FIN, [(.05, 0), (.96, 0)], .009, "steel", .006)
    k.group("lance" + n)
    with k.at(T(.80, .92, -.10)):
        lance(k, 1.72, .112)
    if not k.hi: FARS[:] = [f for f in FARS if not (f[0] == "body" and abs(f[1].translation.y - .92) < 1e-6)]      # far LOD: lance and holder are one piece
    G = Body([(.80, .95, -.10, .03, .03), (.92, .55, -.07, .06, .05), (1.02, .25, -.01, .04, .04)]); tube(k, G, "paint2", n=(12, 4), m=(16, 6), far=False); note(k, "body", Body([(.80, 2.62, -.10, .015, .015), (.80, 1.70, -.10, .06, .06), (.80, 1.05, -.10, .095, .095), (.90, .60, -.07, .08, .07), (1.04, .18, .0, .07, .06)]), 0, 1, None); ribs(k, G, .2, .8, 6, 0, 360, .010, .008, "nozzle")
    for d in (-.04, .04): k.pipe([(.80 + d, .75, -.02), (.70 + d, .45, .03), (.58 + d, .30, .06)], .014, (10, 4), "copper", bend=.08)


def build(k):
    hull(k)
    for s, n in ((1, "R"), (-1, "L")):
        with k.at(Sc(s, 1, 1)): side(k, n)
    k.group("engine")
    with k.at(T(0, -1.98, .0)): void_engine(k, .36, .86, 6, team=())
    for i, s in enumerate((1, -1)):                              # small trim drives in the talons
        k.group("trim%d" % i)
        with k.at(T(s * 1.02, -2.16, -.05), Rz(s * 20)): void_engine(k, .115, .44, 5, team=(), ring_=False)


EMPTIES = {"Engine_0": (0, -2.92, 0), "Engine_1": (-1.18, -2.60, -.05), "Engine_2": (1.18, -2.60, -.05), "Muzzle_0": (-.80, 2.66, -.10), "Muzzle_1": (.80, 2.66, -.10)}
