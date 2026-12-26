"""Wormhole ship: a great flat ring of floating segments round an open aperture.  In its middle hangs the core, held only by energy, with a tilted
gyro ring round it.  Slim bow and drive section are grown on the ring."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from voidship import *

NAME = "Ship_Wormhole"; LEN = 13.0; FINE = .06; AO_DIST = 1.2; TEX = 2048; BAKE = 4096
SEG[0] = .38
RULES = dict(team=(.03, .08), lod0=(16000, 35000))

R0 = 3.30; CZ = .15                                             # ring radius and height of the core


class RingBody(Body):
    """Part of a ring in the plane z = 0 from compass angle b0 to b1 (0 = bow, clockwise); half width and height along it."""
    def __init__(s, r, b0, b1, prof, z=0.0, e=1.0, flat=1.0, tw=0.0):
        n = len(prof); st = []
        for i in range(n * 3 - 2):
            t = i / (n * 3 - 3); q = t * (n - 1); j = min(int(q), n - 2); f = q - j; f = f * f * (3 - 2 * f); b = math.radians(b0 + (b1 - b0) * t); w, h = (prof[j][c] + (prof[j + 1][c] - prof[j][c]) * f for c in (0, 1))
            st.append((r * math.sin(b), r * math.cos(b), z, w, h, tw))
        super().__init__(st, e, flat=flat)


MAIN = RingBody(R0, 14, 166, [(.30, .22), (.52, .30), (.66, .34), (.72, .36), (.66, .34), (.56, .32), (.40, .26)])
BOW = Body([(0, 6.45, -.06, .03, .03), (0, 5.7, -.03, .24, .15), (0, 4.6, .03, .52, .30), (0, 3.6, .06, .72, .38), (0, 2.75, .04, .46, .26), (0, 2.25, .02, .06, .06)], e=.95, flat=.85)
PROW = Body([(.46, 6.05, -.20, .02, .02), (.82, 5.1, -.16, .16, .08, 8), (1.18, 4.1, -.08, .24, .11, 10), (1.50, 3.25, .0, .22, .11, 8), (1.75, 2.75, .02, .06, .06, 4)])
STERN = Body([(0, -2.25, .05, .06, .06), (0, -2.8, .08, .56, .34), (0, -3.7, .10, .86, .50), (0, -4.6, .08, .74, .50), (0, -5.25, .04, .56, .48)], e=.94, flat=.86)
CROWN = Body([(3.75, 1.7, .22, .02, .02), (4.02, .6, .34, .26, .07, 38), (4.12, -.8, .48, .36, .08, 40), (3.86, -2.3, .60, .28, .07, 40), (3.30, -3.75, .66, .02, .02, 38)])
BRIDGE = Body([(0, 4.75, .30, .03, .03), (0, 4.45, .40, .22, .11), (0, 3.95, .47, .32, .15), (0, 3.40, .46, .24, .12), (0, 2.85, .34, .03, .04)])


def main(k, n):
    k.group("ring" + n); B = MAIN
    out = 0 if B.at(.5)[2].x > 0 else 180                         # surface angle that looks outwards
    f = (lambda a: a) if out == 0 else (lambda a: 180 - a)
    P2 = lambda a, b: tuple(sorted((f(a), f(b))))
    tube(k, B, seam(3.2, 90, cross=(.25, .50, .75)), n=(220, 22), m=(96, 14))
    r = rows(.012, .988, 12)
    plating(k, B, r, [P2(-6, 40)], ("paint", "paint", "paint2"), team={(4, 0)}, h=.052, lift=.034, seed=61)
    plating(k, B, r, [P2(43, 86)], ("paint", "paint", "paint2"), team={(4, 0), (8, 0)}, h=.056, lift=.036, seed=62, gills=.10)
    plating(k, B, r, [P2(94, 140)], ("paint", "paint2"), h=.056, lift=.030, seed=63, skip={(2, 0), (5, 0), (6, 0), (9, 0)})
    plating(k, B, r, [P2(143, 172)], ("paint2",), h=.040, lift=.02, seed=64, traces=.7, gills=0)
    plating(k, B, r, [P2(190, 264)], ("paint2", "paint2", "paint"), h=.040, lift=.026, seed=65); plating(k, B, r, [P2(268, 350)], ("paint2", "paint"), h=.040, lift=.026, seed=66)
    ribs(k, B, .02, .98, 110, f(80), f(100), .011, .012, "nozzle", alt="dark")
    windows(k, B, .10, .23, f(-9), 16, .074, seed=4); windows(k, B, .52, .72, f(-9), 26, .074, seed=5)
    vein(k, B, [(.01, f(182)), (.99, f(182))], .040, "glow", .012, n=60); vein(k, B, [(.01, f(176)), (.99, f(176))], .020, "copper", .020, n=60, lv=1)
    vein(k, B, [(.02, f(-10)), (.98, f(-10))], .020, "steel", .030, n=60)
    for t, w_, s_ in ((.300, .26, .36), (.845, .20, 0)): band(k, B, t, w_, *P2(-4, 170), h=.098, second=s_, n=14)
    # open bays: windings over glowing cells
    for i in (2, 5, 6, 9):
        a, b = r[i]; ribs(k, B, a + .006, b - .008, 9, f(96), f(138), .026, .026, "copper", alt="nozzle"); vein(k, B, [(a, f(117)), (b, f(117))], .030, "glow", .02, lv=0)
    # emitters: claws that point at the core
    for i, t in enumerate((.07, .29, .50, .71, .93)):
        C, T_, S_, U, w, h = B.at(t); d = (Vector((0, 0, CZ)) - C).normalized(); p = C + d * w * .90
        with k.at(frame(p, T_, d)):
            k.lathe([(.26, -.10), (.26, .10), (.20, .20), (.15, .20), (.13, .06), (.0001, .06)], (36, 12), ["paint2", "paint", "steel", "dark", "glow", "glow"])
            for j in range(3):
                with k.at(Rz(120 * j + 90)): claw(k, .19, .05, .82 if i % 2 == 0 else .58, .085, .028, "paint", tip=.2, bulge=.45)
            k.lathe([(.035, .06), (.03, .34), (.002, .60)], (14, 5), "light")
            for j in range(12):
                with k.at(Rz(30 * j), T(.262, 0, .02)): k.box(.020, .05, .10, .004, mat="nozzle" if j % 2 else "steel", lv=1)
    k.group("crown" + n)
    tube(k, CROWN, "paint2", n=(80, 11), m=(44, 8))
    for a0, a1 in ((8, 172), (188, 352)):
        for i, (a, b) in enumerate(((.10, .36), (.37, .63), (.64, .80))): shell(k, CROWN, a, b - .008, a0, a1, .020, "paint2" if i == 1 else "paint", ("nose", "rect", "rect")[i], n=(3, 2), trace=4 if i != 1 else 0, slits=3 if i == 1 else 0, lift=.01)
    for a0, a1 in ((8, 172), (188, 352)): tip(k, CROWN, .81, .955, a0, a1, .020)
    vein(k, CROWN, [(.03, 0), (.97, 0)], .016, "steel", .008); vein(k, CROWN, [(.03, 180), (.97, 180)], .012, "copper", .008)
    for t in (.26, .50, .74):                                    # it floats: short energy struts to the ring
        p = CROWN.at(t)[0]; b = math.atan2(p.x, p.y); q = Vector((math.sin(b) * (R0 + .52), math.cos(b) * (R0 + .52), .12))
        k.pipe([tuple(p), tuple(q)], .045, (12, 5), "glow", bend=0, collars=False)
    k.group("prow" + n)
    tube(k, PROW, seam(5, 90), n=(80, 10), m=(56, 10)); cap(k, PROW, 0, .05, .026)
    for a0, a1 in ((6, 84), (96, 174)): plating(k, PROW, [(.045, .22)] + rows(.23, .96, 4), [(a0, a1)], team={(1, 0)} if a0 == 6 else (), h=.028, lift=.02, seed=a1 + 9, nose=0)
    for a, b in rows(.08, .95, 4): shell(k, PROW, a, b - .01, 190, 350, .02, "paint2", trace=2)
    k.pipe([(.62, 4.05, .02), (.95, 3.95, -.04), (1.12, 3.95, -.06)], .060, (12, 5), "nozzle", bend=.1); k.pipe([(.52, 4.95, -.02), (.80, 4.85, -.12)], .045, (12, 5), "glow", bend=0)
    k.group("engine" + n)
    Q = Body([(.98, -2.95, .02, .04, .04), (1.18, -3.6, .04, .28, .24), (1.30, -4.4, .05, .37, .34), (1.32, -4.95, .05, .34, .33)]); tube(k, Q, seam(5, 46), n=(40, 8), m=(60, 12))
    for a0, a1 in ((50, 130), (-30, 42), (138, 210), (214, 326)): plating(k, Q, rows(.10, .97, 3), [(a0, a1)], team={(1, 0)} if a0 == 50 else (), h=.030, lift=.024, seed=a0 + 71)
    with k.at(T(1.32, -4.92, .05)): void_engine(k, .38, .95, 6, team=())


def centre(k):
    k.group("core")
    with k.at(T(0, 0, CZ)):
        core(k, .78, 4)
        for i in range(8):                                       # shards of the inner shell, drifting round the core
            with k.at(Rz(45 * i + 10), T(0, 0, 0)): claw(k, .98, .30, .95, .20, .030, "paint" if i % 2 else "paint2", tip=.12, bulge=.12)
        with k.at(Rx(180)):
            for i in range(8):
                with k.at(Rz(45 * i + 32)): claw(k, .98, .30, .95, .20, .030, "paint2", tip=.12, bulge=.12)
        with k.at(Rx(24), Ry(14)):
            ring(k, 1.72, .20, .13, ("paint", "paint2"), (130, 30), gap=10, seg=6, team=())
            k.lathe([(1.605, -.03), (1.615, 0), (1.605, .03), (1.59, 0)], (110, 30), "glow", closed=True); k.lathe([(1.83, -.02), (1.845, -.02), (1.845, .02), (1.83, .02)], 110, "copper", closed=True, lv=1)
            for i in range(6):
                with k.at(Rz(60 * i), T(1.72, 0, 0)): k.lathe([(.03, -.12), (.07, -.04), (.07, .04), (.03, .12)], (18, 6), ["steel", "light", "steel"])
            for i in range(60):
                with k.at(Rz(6 * i + 1), T(1.72, 0, .066)): k.box(.10, .045, .022, .004, mat="nozzle" if i % 2 else "paint2", lv=1)


def ends(k):
    k.group("bow")
    tube(k, BOW, seam(3.5, 36, cross=(.42,)), n=(90, 12), m=(110, 16)); r = [(.02, .24)] + rows(.25, .96, 5)
    for m in (0, 1):
        f = (lambda q: [(180 - b, 180 - a) for a, b in q]) if m else (lambda q: q)
        plating(k, BOW, r, f([(-10, 32)]), team={(3, 0)}, h=.044, lift=.03, seed=71, nose=0); plating(k, BOW, r, f([(40, 86)]), team={(1, 0)}, h=.046, lift=.03, seed=72, nose=0)
        plating(k, BOW, r, [(188, 266)] if m else [(274, 352)], ("paint2",), h=.036, lift=.024, seed=73, nose=0); windows(k, BOW, .40, .66, 180 - 14 if m else 14, 14, .080, seed=6 + m)
    band(k, BOW, .30, .18, -8, 188, h=.082, second=0, n=14)
    ribs(k, BOW, .24, .95, 26, 0, 360, .010, .010, "paint2", alt="nozzle")
    k.group("bridge"); tube(k, BRIDGE, "paint2", n=(44, 9), m=(56, 14))
    for a0, a1 in ((24, 88), (92, 156)): shell(k, BRIDGE, .06, .50, a0, a1, .020, "paint", "nose", trace=3); shell(k, BRIDGE, .52, .95, a0, a1, .020, "paint2", "tail", trace=2)
    for a in (6, 174): windows(k, BRIDGE, .12, .62, a, 15, .018, .030, .042, .1, seed=int(a))
    k.group("stern")
    tube(k, STERN, seam(3.5, 36, cross=(.50,)), n=(90, 12), m=(110, 16)); r = rows(.05, .965, 5)
    for m in (0, 1):
        f = (lambda q: [(180 - b, 180 - a) for a, b in q]) if m else (lambda q: q)
        plating(k, STERN, r, f([(-10, 32)]), team={(3, 0)}, h=.044, lift=.03, seed=81); plating(k, STERN, r, f([(40, 86)]), team={(2, 0), (4, 0)}, h=.046, lift=.03, seed=82, gills=.4)
        plating(k, STERN, r, [(188, 266)] if m else [(274, 352)], ("paint2",), h=.036, lift=.024, seed=83); windows(k, STERN, .34, .60, 180 - 14 if m else 14, 12, .080, seed=8 + m)
    band(k, STERN, .66, .20, -8, 188, h=.083, n=14)
    ribs(k, STERN, .06, .95, 30, 0, 360, .010, .010, "paint2", alt="nozzle")
    C = Body([(0, -2.75, .50, .02, .02), (0, -3.2, .60, .08, .09), (0, -4.0, .64, .09, .11), (0, -4.9, .56, .05, .07), (0, -5.2, .50, .01, .01)]); tube(k, C, "paint2", n=(30, 8), m=(24, 8)); shell(k, C, .12, .88, 30, 150, .018, "paint", "leaf", n=(2, 4), trace=2)
    k.group("engine")
    with k.at(T(0, -5.18, .04)): void_engine(k, .56, 1.30, 8, team=())


def build(k):
    centre(k); ends(k)
    for s, n in ((1, "R"), (-1, "L")):
        with k.at(Sc(s, 1, 1)): main(k, n)


EMPTIES = {"Engine_0": (0, -6.55, .04), "Engine_1": (-1.32, -5.95, .05), "Engine_2": (1.32, -5.95, .05), "Core": (0, 0, CZ)}
