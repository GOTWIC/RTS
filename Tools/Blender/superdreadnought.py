"""Super dreadnought: a ship built round one spinal gun.  The barrel with its coils and guide rails is half of the length; behind the
yoke lie recoil cylinders, the breech, banks of capacitors under armour shells, a tall bridge and two engine nacelles."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from capitalkit import *
import parts as P

NAME = "Ship_SuperDreadnought"; LEN = 42.9; TEX = 4096; HEAT = (-.95, -1.95); SOOT = (-13.5, -18.5); AO_DIST = 1.4; FINE = .24; WEAR = .7
RULES = dict(lod0=(60000, 130000), lod3=1520, overlap=1.0, team=(.08, .24))
DENSITY = {"engine": 1.3, "coil": 1.15}
GZ = 1.22; GS = 1.18; GY = 2.98                                                     # height of the gun axis
HULL = hull_of(((3.4, 1.35, -.60, 1.9, -.95, -1.5, 1.2, -2.2), (.5, 2.3, -.40, 3.0, -.80, -1.7, 1.8, -2.6), (-9.0, 2.6, -.32, 3.3, -.80, -1.8, 2.1, -2.9), (-14.5, 2.5, -.22, 3.1, -.70, -1.7, 2.0, -2.7), (-16.4, 2.2, -.42, 2.7, -.90, -1.6, 1.7, -2.4)))
KEEL = hull_of(((15.8, .30, -1.02, .52, -1.18, -1.42, .30, -1.62), (13.0, .62, -.98, .98, -1.22, -1.75, .62, -2.10), (8.0, .90, -.92, 1.35, -1.20, -1.95, .92, -2.40), (3.2, 1.15, -.82, 1.75, -1.12, -2.05, 1.15, -2.60)))


def ringed(k, prof, n, mats, lv=0, closed=False): 
    with k.at(Rx(-90)): k.lathe(prof, n, mats, lv, closed)


def coil(k):
    """Three units of barrel along +Y with a coil, a cooling ring, four rails and a walkway on both sides (whole)."""
    L = 3.0
    ringed(k, [(.76, 0), (.76, L)], (64, 20), "paint2")
    if k.hi:                                               # clad tube
        for y0, y1 in ((.04, .30), (1.32, 1.96), (2.62, 2.96)):
            for i in range(12):
                with k.at(Ry(30 * i + 15), T(0, 0, .755), T(0, (y0 + y1) / 2, 0)): k.box(.36, y1 - y0 - .03, .035, .010, mat="paint" if (i * 7 + int(y0 * 10)) % 4 else "paint2", lv=1)
    # main coil: two cheeks and copper windings between them
    ringed(k, [(.76, .36), (1.30, .36), (1.38, .44), (1.38, .60), (1.24, .62), (1.24, 1.06), (1.38, 1.08), (1.38, 1.24), (1.30, 1.32), (.76, 1.32)], (88, 36), ["paint2", "steel", "paint2", "dark", "copper", "dark", "paint2", "steel", "paint2"])
    if k.hi:
        for i in range(9): ringed(k, [(1.235, .645 + i * .046), (1.272, .650 + i * .046), (1.272, .680 + i * .046), (1.235, .685 + i * .046)], 88, "copper", 1, True)
    for i in range(12):                                     # clamps, every third one coloured
        with k.at(Ry(30 * i + 15), T(0, .84, 1.22)):
            k.box(.26, .84, .22, .03, .0, mat="team" if i % 3 == 1 else "paint", side="paint2")
            with k.at(T(0, 0, .22)): (P.vent(k, .15, .40, .022, lv=1) if i % 3 != 1 else P.hatch(k, .17, .3, .018, "team"))
            for y in (-.34, .34):
                with k.at(T(0, y, .215)): P.bolts(k, [(-.08, 0), (.08, 0)], .016, .014)
    # cooling ring with a glowing gap
    ringed(k, [(.76, 2.02), (1.12, 2.02), (1.16, 2.06), (1.16, 2.18), (1.02, 2.20), (1.02, 2.34), (1.16, 2.36), (1.16, 2.50), (1.12, 2.54), (.76, 2.54)], (80, 32), ["paint2", "steel", "paint", "dark", "arc", "dark", "paint", "steel", "paint2"])
    if k.hi:
        for i in range(24):
            with k.at(Ry(15 * i), T(0, 2.27, 1.02)): k.box(.05, .16, .13, .008, mat="steel", lv=1)
    # rails
    for a in (45, 135, 225, 315):
        with k.at(Ry(a), T(0, L / 2, 1.44)):
            k.box(.36, L, .10, .02, mat="dark"); k.box(.26, L, .30, .03, mat="paint2")
            for y0, y1, m in ((-1.46, -.62, "paint"), (-.58, .22, "paint"), (.26, 1.46, "team")): 
                with k.at(T(0, (y0 + y1) / 2, .28)): k.box(.22, y1 - y0, .055, .014, mat=m, side="paint2")
            for y in (-1.05, .85):
                with k.at(T(0, y, .335)): (P.hatch(k, .15, .24, .018, "paint" if y < 0 else "team"))
            for y in (-1.32, -.86, .60, 1.20):
                with k.at(T(0, y, .30)): k.box(.34, .10, .05, .010, mat="steel", lv=1)
        for y in (.15, 1.68, 2.8):
            with k.at(Ry(a), T(0, y, .74)): k.box(.16, .14, .74, .02, mat="paint2")
    # cables and pipes between the rails
    for a, r, m in ((-12, .055, "copper"), (0, .040, "dark"), (11, .030, "red")):
        with k.at(Ry(a)): k.pipe([(0, 0, 1.03), (0, .22, 1.03), (0, .34, 1.50), (0, 1.34, 1.50), (0, 1.48, 1.10), (0, 1.90, 1.10), (0, 2.02, 1.24), (0, 2.54, 1.24), (0, 2.66, 1.03), (0, L, 1.03)], r, (12, 5), m, lv=0 if a == -12 else 1, collars=True)
    # walkway on both sides
    for s in (-1, 1):
        with k.at(T(s * 1.76, L / 2, -.12)):
            k.box(.42, L, .05, .01, mat="paint2")
            with k.at(T(0, 0, .05)): P.grille(k, .38, L - .02, .012, .032, "steel")
            for z, lv in ((.19, 0), (.12, 1)): k.pipe([(s * .20, -L / 2, z), (s * .20, L / 2, z)], .010, (6, 3), "steel", lv=lv)
            for i in range(12):
                with k.at(T(s * .20, -L / 2 + (i + .5) * L / 12, .03)): k.cyl(.009, .17, (6, 3), "steel", lv=1)
            for y in (-1.3, .8):
                with k.at(T(s * .20, y, .19)): P.lamp(k, .018, "amber")
        for y in (.15, 1.68): k.hull([(s * x, y + d, z) for d in (-.04, .04) for x, z in ((.74, -.62), (.74, -.2), (1.94, -.2), (1.94, -.10))], "paint2")


def muzzle(k):
    """Front of the gun, y from 0 to 4.9 (whole)."""
    ringed(k, [(.76, -.02), (.80, .30), (1.42, .42), (1.50, .52), (1.50, 1.55), (1.42, 1.65), (1.20, 1.72), (1.20, 2.06), (1.46, 2.14), (1.56, 2.24), (1.62, 3.40), (1.54, 3.55), (1.30, 3.60), (.86, 3.60), (.78, 3.40), (.62, 2.6), (.52, 1.5), (.52, .8), (.02, .8)],
           (112, 48), ["paint2", "paint2", "steel", "paint2", "steel", "paint2", "dark", "dark", "steel", "paint2", "steel", "steel", "nozzle", "nozzle", "nozzle", "nozzle", "arc", "arc"])
    for i in range(10):                                     # armour of the two drums
        with k.at(Ry(36 * i + 18)):
            for y0, y1, r0, r1, m in ((.60, 1.48, 1.49, 1.49, "paint" if i % 2 else "paint2"), (2.32, 3.34, 1.555, 1.61, "team" if i % 2 else "paint")):
                w = 2 * math.pi * r0 / 10 * .90
                k.hull([(x * w / 2 * q, y, r + d - (1 - math.cos(math.radians(16))) * r * abs(x)) for y, r in ((y0, r0), (y1, r1)) for x in (-1, 0, 1) for d, q in ((-.02, 1), (.05, 1), (.085, .93))], m)
                if k.hi:
                    with k.at(T(0, (y0 + y1) / 2, (r0 + r1) / 2 + .087), Rx(-3 if y0 > 2 else 0)): (P.vent(k, .44, .5, .03, lv=1) if m == "paint2" else P.hatch(k, .3, .34, .022, m) if m == "team" else P.vent(k, .16, .6, .024, lv=1))
        with k.at(Ry(36 * i), T(0, 1.89, 1.19)): k.box(.20, .30, .22, .03, mat="steel" if i % 2 else "paint2")
    if k.hi:
        for i in range(30):
            with k.at(Ry(12 * i), T(0, 1.89, 1.19)): k.box(.05, .33, .07, .006, mat="arc" if i % 3 == 0 else "dark", lv=1)
        for y in (1.0, 1.35, 1.75, 2.2, 2.7, 3.1):
            r = .52 + (.26 * max(0, y - 1.5) / 1.9)
            ringed(k, [(r, y), (r - .05, y + .02), (r - .05, y + .08), (r, y + .10)], 72, "arc" if y in (1.35, 2.2, 3.1) else "steel", 1, True)
        for i in range(20):
            with k.at(Ry(18 * i), T(0, 3.60, 1.08), Rx(-90)): k.cyl(.035, .03, 8, "dark", c=.008, lv=1)
    # four prongs that carry the rails past the mouth
    for a in (45, 135, 225, 315):
        with k.at(Ry(a)):
            sec = lambda y, z0, z1, w: [(-w, y, z0), (w, y, z0), (w, y, z1 - w * .5), (w * .5, y, z1), (-w * .5, y, z1), (-w, y, z1 - w * .5)]
            k.loft([sec(-.02, 1.44, 1.80, .18), sec(1.2, 1.48, 1.92, .22), sec(3.4, 1.60, 2.10, .24), sec(4.3, 1.55, 1.98, .18), sec(4.95, 1.52, 1.68, .07)], "paint2")
            k.hull([(x * w, y, z) for y, z, w in ((.4, 1.90, .11), (3.2, 2.12, .13)) for x in (-1, 1)] + [(x * w, y, z) for y, z, w in ((.4, 1.80, .15), (3.2, 2.02, .17)) for x in (-1, 1)], "team")
            k.hull([(x * w, y, z) for y, z, w in ((3.5, 2.12, .13), (4.75, 1.80, .05), (3.5, 2.02, .17), (4.75, 1.70, .07)) for x in (-1, 1)], "steel" if k.hi else "paint2")
            with k.at(T(0, 1.8, 2.02), Rx(4)): P.hatch(k, .16, .30, .018, "team")
            with k.at(T(0, 4.0, 1.54), Rx(180)): k.box(.12, .9, .03, .006, mat="arc", lv=1)
            with k.at(T(0, 4.93, 1.6), Rx(-90)): P.lamp(k, .03, "red")
            strut(k, (.0, .5, .9), (0, 1.0, 1.5), .06, lv=1)


def keel(k):
    """Beam under the barrel (right half)."""
    KEEL.half(k); y0, y1 = 15.7, 3.3
    for seg, t in ((0, .3), (1, .22), (2, .3), (3, .5), (4, .9)): plating(k, KEEL, seg, y0, y1, t, ("paint2", "paint2", "dark") if seg != 1 else ("paint2", "paint"))
    for a, b, m in ((15.3, 12.6, "team"), (12.3, 9.4, "paint"), (9.1, 6.4, "paint"), (6.1, 3.6, "team")):
        belt(k, KEEL, 2, .04, .96, a, b, .14, m, 0, tile=.35, parts=((.5, .3, lambda q: winrow(q, 1.1, 2)), (.5, .75, lambda q: P.hatch(q, .3, .28, .022))) if a < 14 else ())
        belt(k, KEEL, 1, .10, .95, a - .1, b + .1, .08, "paint" if m == "team" else "paint2", 0, tile=.25, bolts=False)
        belt(k, KEEL, 3, .06, .94, a, b, .12, "paint2" if m == "team" else "paint", 0, tile=.8, bolts=False)
    for y in (12.45, 9.25, 6.25):
        with k.at(on(KEEL, 2, .5, y)): P.greebles(k, .24, .5, .12, .02, lo_min=.02)
    # saddles that carry the gun
    for y in (GY + 1.97 * GS - .2, GY + 4.97 * GS - .2, GY + 7.97 * GS - .2, GY + 10.97 * GS - .2):
        w = KEEL.prof(y)[1][0]
        k.hull([(x, y + d, z) for d, x, z in ((-.34, 0, -1.05), (.34, 0, -1.05), (-.34, w + .1, -1.05), (.34, w + .1, -1.05), (-.22, 1.50, GZ - 1.30), (.22, 1.50, GZ - 1.30), (-.22, 0, GZ - 1.0), (.22, 0, GZ - 1.0), (-.22, 1.64, GZ - 1.16), (.22, 1.64, GZ - 1.16))], "paint2")
        k.hull([(x, y + d, z) for d in (-.15, .15) for x, z in ((w + .02, -1.0), (w + .2, -1.0), (1.56, GZ - 1.33), (1.72, GZ - 1.30))], "yellow")
        with k.at(T(.42, y + .36, -.55), Rx(-90)): P.lamp(k, .03, "light")
    for y in (6.4, 9.4, 12.4):
        with k.at(T(.0, y, KEEL.prof(y)[1][1])): P.greebles(k, 1.0, 1.9, .14, .05, lo_min=.05)
    k.hull([(x, y, z) for x, y, z in ((0, 15.6, -1.0), (.36, 15.6, -1.04), (.56, 15.6, -1.2), (.56, 15.6, -1.4), (.32, 15.6, -1.64), (0, 15.6, -1.64), (0, 16.6, -1.16), (.18, 16.6, -1.2), (.18, 16.6, -1.38), (0, 16.6, -1.42))], "steel" if k.hi else "paint2")


def yoke(k):
    """Armoured collar in which the gun slides, y 0.9 to 3.4 (whole, axis at the origin)."""
    A = lambda y, q, d=0: [(x * q, y, z * q + d) for x, z in ((-1.55, -2.35), (1.55, -2.35), (2.75, -1.35), (2.75, .95), (1.65, 2.05), (-1.65, 2.05), (-2.75, .95), (-2.75, -1.35))]
    k.loft([A(3.45, .80), A(3.0, .96), A(1.3, 1.0), A(.85, .94)], "dark" if k.hi else "paint2")
    facets(k, A(3.0, .96), A(1.3, 1.0), .12, .05, 1.45, "paint", 0, c=.03, detail=lambda q, w, h, i: plate_detail(q, w, h, i) if h < 1.6 else None)
    facets(k, A(3.45, .80), A(3.0, .96), .06, .03, 1.2, "team", 0, c=.02)
    k.plate([(-1.35, 1.45), (1.35, 1.45), (1.35, 2.85), (-1.35, 2.85)], 2.02, 2.24, .04, mat="team", side="paint2")
    with k.at(T(0, 2.15, 2.24)):
        P.vent(k, .7, 1.0, .05)
        for s in (-1, 1):
            with k.at(T(s * .85, .3, 0)): P.round_hatch(k, .22)
            with k.at(T(s * .85, -.35, 0)): P.hatch(k, .4, .34, .03, "team")
    with k.at(T(0, 0, 0)):
        ringed(k, [(1.95, 3.40), (1.95, 3.62), (1.86, 3.70), (1.66, 3.70), (1.60, 3.55)], (88, 26), ["paint2", "steel", "steel", "dark", "dark"])
        for i in range(16):
            with k.at(Ry(22.5 * i), T(0, 3.66, 1.80), Rx(-90)): k.cyl(.06, .08, (12, 6), "steel", c=.015, lv=1)
        ringed(k, [(1.85, .92), (1.85, .70), (1.70, .62), (1.45, .62)], (80, 24), ["paint2", "steel", "dark"])
    for s in (-1, 1):
        with k.at(frame((s * 2.885, 2.15, .55), (0, s, 0), (s, 0, 0))): winrow(k, 1.1, 2)
        for z in (.95, -1.1):
            with k.at(T(s * 2.3, 3.2, z), Rx(-90)): P.lamp(k, .045, "light")


def tube(k):
    """Sliding part of the barrel between yoke and breech, y 0.9 to -3.4 (whole, axis at the origin)."""
    ringed(k, [(.98, -3.5), (.98, .95)], (72, 24), "steel" if k.hi else "paint2")
    for y in (-3.1, -2.2, -1.3, -.4, .5): ringed(k, [(.98, y - .10), (1.12, y - .07), (1.12, y + .07), (.98, y + .10)], (64, 20), "paint2")
    if k.hi:
        for i in range(36): ringed(k, [(.98, -3.3 + i * .115), (1.005, -3.29 + i * .115), (1.005, -3.26 + i * .115), (.98, -3.25 + i * .115)], 72, "dark", 1, True)
    for a in (-38, 38):
        with k.at(Ry(a)): k.pipe([(0, .9, 1.22), (0, -3.4, 1.22)], .08, (16, 6), "copper", collars=True)
    with k.at(T(0, -1.3, 1.10)): k.box(.36, 4.2, .12, .02, mat="paint"); [None]
    for i in range(7):
        with k.at(T(0, .4 - i * .56, 1.22)): (P.hatch(k, .24, .3, .018) if i % 2 else P.vent(k, .22, .34, .024))


def breech(k):
    """Breech block with its locking rings and the loader behind it, y -3.3 to -9.6 (whole, axis at the origin)."""
    ringed(k, [(1.0, -9.1), (1.75, -9.1), (1.85, -8.95), (1.85, -8.2), (1.62, -8.1), (1.62, -7.7), (2.02, -7.6), (2.10, -7.48), (2.10, -5.3), (2.0, -5.15), (1.72, -5.05), (1.72, -4.6), (1.98, -4.5), (2.06, -4.4), (2.06, -3.55), (1.96, -3.42), (1.0, -3.42)], (120, 48),
           ["paint2", "steel", "paint2", "dark", "dark", "paint2", "steel", "paint2", "steel", "paint2", "dark", "dark", "paint2", "steel", "paint2", "steel"])
    for i in range(14):
        a = 360 / 14
        with k.at(Ry(a * i)):
            for y0, y1, r, m in ((-7.36, -6.44, 2.09, "team" if i % 7 in (0, 1, 6) else "paint"), (-6.36, -5.42, 2.09, "paint" if i % 3 else "paint2"), (-4.36, -3.6, 2.05, "paint" if i % 2 else "paint2"), (-8.9, -8.26, 1.84, "paint2" if i % 2 else "paint")):
                w = 2 * math.pi * r / 14 * .92
                k.hull([(x * w / 2 * q, y, r + d - (1 - math.cos(math.radians(11.8))) * r * abs(x)) for y in (y0, y1) for x in (-1, 0, 1) for d, q in ((-.03, 1), (.055, 1), (.09, .94))], m)
                if k.hi and (i % 14 in (0, 1, 2, 3, 4, 10, 11, 12, 13)):
                    with k.at(T(0, (y0 + y1) / 2, r + .092)): (P.hatch(k, .34, .34, .024, m) if (i + int(y0 * 2)) % 3 == 0 else P.vent(k, .5, .36, .035, lv=1) if (i + int(y0 * 2)) % 3 == 1 else P.round_hatch(k, .17))
            for y in (-7.9, -4.82):                       # locking lugs
                with k.at(T(0, y, 1.60)): k.box(.32, .34, .30, .04, mat="steel" if i % 2 else "yellow", side="paint2")
    if k.hi:
        for y in (-7.9, -4.82):
            ringed(k, [(1.63, y - .06), (1.66, y - .05), (1.66, y + .05), (1.63, y + .06)], 96, "arc", 1, True)
    # loader: block with three energy cells
    z0 = -1.35
    k.plate(sym([(1.0, -9.0), (1.5, -9.0), (1.65, -9.3), (1.65, -10.5), (1.3, -10.8)]), z0, 1.05, .06, .05, mat="paint2")
    facets(k, ring3(sym([(1.5, -9.02), (1.65, -9.3), (1.65, -10.5), (1.3, -10.8)]), z0 + .2), ring3(sym([(1.5, -9.02), (1.65, -9.3), (1.65, -10.5), (1.3, -10.8)]), .95), .06, .03, 1.0, "paint", .2, want=lambda n, m: n.y < .9, detail=plate_detail)
    for x in (-.98, 0, .98):
        with k.at(T(x, -9.85, 1.0)):
            k.lathe([(.44, 0), (.44, .12), (.37, .18), (.37, .52), (.42, .58), (.42, .72), (.34, .80), (.12, .80), (.10, .92)], (40, 14), ["paint2", "steel", "dark", "arc", "dark", "paint", "paint2", "steel"])
            if k.hi:
                for i in range(12):
                    with k.at(Rz(30 * i), T(.37, 0, .20)): k.box(.05, .05, .32, .006, mat="steel", lv=1)


def body(k):
    """Main hull behind the yoke (right half)."""
    HULL.half(k); y0, y1 = 3.3, -16.3
    plating(k, HULL, 0, y0, y1, .45, ("paint2", "paint2", "dark")); plating(k, HULL, 1, y0, y1, .3, ("paint2", "dark")); plating(k, HULL, 2, y0, y1, .35, ("paint2", "paint2", "paint"))
    plating(k, HULL, 3, y0, y1, .9); plating(k, HULL, 4, y0, y1, 1.4)
    for a, b, m in ((3.2, .9, "paint"), (.6, -3.0, "paint2"), (-3.3, -6.6, "paint2"), (-6.9, -9.8, "paint2"), (-10.1, -12.9, "team"), (-13.2, -16.1, "paint")):
        belt(k, HULL, 2, .05, .92, a, b, .14, m, 0, tile=.5, parts=((.5, .5, lambda q: winrow(q, 1.6, 2)),)); belt(k, HULL, 3, .06, .94, a, b, .12, "paint" if m != "paint" else "paint2", 0, tile=1.0, bolts=False)
        belt(k, HULL, 4, 0, .88, a, b, .12, "paint2", 0, tile=1.4, bolts=False)
        if b < -9.8: belt(k, HULL, 1, .06, .92, a, b, .12, m, 0, tile=.35, parts=((.5, .5, lambda q: P.hatch(q, .3, .28, .022)),))
    # recoil trench under the sliding tube
    for y, l in ((-.2, 1.9), (-2.3, 2.1), (-6.4, 5.4)):
        with k.at(T(1.35, y, HULL.prof(y)[1][1])): P.greebles(k, 2.1, l, .30, .07, lo_min=.05)
    k.plate([(0, -3.4), (.5, -3.4), (.5, .9), (0, .9)], -.42, -.20, .03, mat="paint", side="paint2")
    for y in (-3.9, -5.6, -7.3):                             # cradle of the breech
        k.hull([(x, y + d, z) for d in (-.28, .28) for x, z in ((0, -.5), (2.35, -.5), (2.35, .1), (1.75, .35), (0, -.8))], "paint2")
        with k.at(T(2.05, y, .22), Ry(-23)): k.box(.5, .4, .08, .02, mat="yellow", side="paint2")
    # stern face
    k.plate([(0, -16.7), (2.45, -16.7), (2.55, -16.3), (0, -16.3)], -2.2, -.55, .05, .08, mat="paint2")
    with k.at(T(.6, -16.7, -.62), Rx(90)): P.greebles(k, 1.2, .3, .12, .03, lo_min=.02)


def piston(k):
    """Recoil cylinder, from y = 0 back to y = -4.4."""
    strut(k, (0, .1, 0), (0, -4.5, 0), .25, "yellow", "steel", .52)
    for y in (-.5, -1.3, -2.1):
        with k.at(T(0, y, 0), Rx(90)): k.cyl(.285, .12, (28, 10), "paint2", c=.03)
    k.pipe([(.30, -.3, 0), (.33, -.6, 0), (.33, -2.0, 0), (.27, -2.3, 0)], .035, (10, 4), "copper", collars=True)


def bank(k):
    """Bank of eight capacitors on a deck, 3.2 long, right side; x from 0 to 2.75."""
    L = 3.2
    k.plate([(0, -L / 2), (2.75, -L / 2), (2.75, L / 2), (0, L / 2)], -.62, -.02, .03, .08, mat="paint2"); deck(k, [(.05, -L / 2 + .04), (2.7, -L / 2 + .04), (2.7, L / 2 - .04), (.05, L / 2 - .04)], -.02, .35, "paint2", "paint", .25, detail=.3)
    for i in range(3):
        for j in range(2):
            with k.at(T(.95 + j * 1.05, (i - 1) * 1.02, 0)):
                k.lathe([(.47, 0), (.47, .10), (.41, .15), (.41, .30), (.44, .33), (.44, .42), (.41, .45), (.41, .62), (.44, .65), (.44, .74), (.40, .80), (.30, .86), (.14, .88), (.12, .98), (.05, 1.0)], (48, 20),
                        ["paint2", "steel", "paint2", "paint", "steel", "arc", "steel", "paint", "steel", "arc", "paint2", "team" if (i + j) % 2 else "paint", "steel", "copper", "copper"])
                if k.hi:
                    for q in range(12):
                        with k.at(Rz(30 * q), T(.405, 0, .16)): k.box(.035, .05, .60, .005, mat="steel" if q % 3 else "copper", lv=1)
                    P.bolt_ring(k, .445, 12, .014, z=.10)
                    with k.at(T(.22, 0, .845), Ry(9)): P.hatch(k, .10, .12, .012)
    # collector bars over the caps, down to the inner edge
    for i in range(3):
        y = (i - 1) * 1.02
        k.pipe([(2.0, y, .98), (2.0, y, 1.08), (.95, y, 1.08), (.40, y, 1.08), (.22, y, .60), (.22, y, .05)], .055, (12, 6), "copper", collars=True)
        with k.at(T(.22, y, 0)): k.box(.30, .34, .22, .03, mat="yellow", side="paint2")
        k.pipe([(1.48, y + .50, .06), (1.48, y - .50, .06)], .05, (10, 5), "dark", lv=1)
    k.pipe([(.22, -L / 2, .32), (.22, L / 2, .32)], .09, (16, 7), "copper", collars=True)
    for y in (-L / 2 + .02, L / 2 - .02):
        with k.at(T(.22, y, 0)): k.box(.26, .16, .46, .03, mat="steel", side="paint2")


def shell_(k):
    """Outer armour of one bank, 3.2 long, canted plate on stilts."""
    L = 3.2; y0, y1 = -L / 2 + .06, L / 2 - .06
    pr = [(2.70, -.95), (3.02, -1.10), (3.42, -.35), (3.36, .55), (3.05, 1.02), (2.95, .98), (3.20, .48), (3.24, -.30), (2.92, -.92)]
    k.loft([[(x, y, z) for x, z in pr] for y in (y0, y1)], "paint2")
    slabs(k, [(3.42, y0, -.33), (3.42, y1, -.33)], [(3.36, y0, .54), (3.36, y1, .54)], 2, .10, .06, ("paint",), detail=lambda q, i: (winrow(q, 1.0, 2) if i == 0 else P.vent(q, .7, .34, .04, lv=1)))
    slabs(k, [(3.37, y0, .57), (3.37, y1, .57)], [(3.07, y0, 1.01), (3.07, y1, 1.01)], 2, .08, .06, ("team",))
    slabs(k, [(3.03, y0, -1.08), (3.03, y1, -1.08)], [(3.42, y0, -.38), (3.42, y1, -.38)], 2, .08, .06, ("paint2",))
    for y in (-1.1, 0, 1.1): k.hull([(x, y + d, z) for d in (-.07, .07) for x, z in ((2.5, -.55), (2.5, -.1), (3.24, -.3), (3.22, .42), (3.16, .5), (3.0, -.8))], "paint2")
    with k.at(T(3.04, 1.3, 1.02)): P.lamp(k, .026)


def shoulder(k):
    """Wedge that covers the front of the banks (right side)."""
    q = [(2.45, 3.0), (3.3, 2.75), (5.85, .55), (6.05, -.10), (2.45, -.10)]
    A, B, C = ring3(q, -.95), ring3(inset(ccw(q), .0), .42), ring3(inset(ccw(q), .30), .92)
    k.loft([ring3(inset(ccw(q), .25), -1.25), A, B, C], "dark" if k.hi else "paint2"); out = lambda n, m: n.y > .05
    facets(k, A, B, .12, .05, 1.5, "paint", 0, want=out, c=.03, detail=lambda q, w, h, i: winrow(q, w * .7, 2) if w > 1 else None); facets(k, B, C, .09, .04, 1.5, "team", 0, want=out, c=.025)
    t = inset(ccw(q), .34); k.plate(t, .90, 1.0, .03, mat="paint", side="paint2")
    if k.hi:
        for w in tile_poly(inset(t, .05), .4, random.Random(2)): k.plate(inset(ccw(w), .009), .95, 1.0 + k.tint.uniform(.008, .024), .007, mat=k.tint.choice(("paint", "paint", "paint", "paint2")), lv=1)
    with k.at(T(3.1, 1.85, 1.01)): P.round_hatch(k, .2)
    k.pipe([(2.6, .2, .8), (2.6, .2, 1.12), (4.9, .2, 1.12), (5.1, .2, .95)], .05, (12, 5), "copper", collars=True)


def tower(k):
    """Bridge and machinery deck behind the breech (whole)."""
    b0 = sym([(1.5, -10.9), (2.15, -11.3), (2.2, -14.9), (1.6, -15.6)]); tier(k, b0, -.35, 1.15, .45, "paint", "paint2", True, .7, dets=None, rows=1)
    b1 = sym([(1.05, -11.3), (1.55, -11.7), (1.6, -14.0), (1.15, -14.5)]); tier(k, b1, 1.15, 2.35, .35, "paint", "paint2", True, .7)
    for s in (-1, 1):
        for z in (.10, .55):
            with k.at(frame((s * 2.225, -13.1, z), (0, 1, 0), (s, 0, 0))): winrow(k, 2.9, 2)
    zt = bridge(k, sym([(.72, -11.55), (1.15, -11.95), (1.2, -13.0), (.85, -13.4)]), 2.35, 1.75)
    for s in (-1, 1):
        w = [(1.0, -12.0), (2.35, -12.15), (2.5, -12.3), (2.5, -12.75), (2.35, -12.9), (1.0, -13.0)]; w = [(s * x, y) for x, y in w]
        k.plate(w, 3.05, 3.2, .03, .03, mat="paint2"); k.plate(inset(ccw(w), .05), 3.19, 3.25, .012, mat="paint")
        k.hull([(s * x, y, z) for x, y, z in ((1.1, -12.2, 2.5), (1.1, -12.8, 2.5), (1.1, -12.1, 3.06), (1.1, -12.9, 3.06), (2.2, -12.4, 3.06), (2.2, -12.7, 3.06))], "paint2")
        with k.at(T(s * 2.1, -12.52, 3.24)): director(k, .18)
        railing(k, [(s * 1.1, -12.02, 3.24), (s * 2.35, -12.17, 3.24), (s * 2.48, -12.32, 3.24), (s * 2.48, -12.74, 3.24), (s * 2.35, -12.88, 3.24), (s * 1.1, -12.98, 3.24)], .14, lv=0)
        with k.at(T(s * .75, -12.0, zt)): P.dome(k, .13)
        with k.at(T(s * .8, -13.05, zt)): P.mast(k, .6, .013, 2)
        with k.at(T(s * 1.86, -11.75, 1.18)): P.dish(k, .28)
        with k.at(T(s * 1.86, -14.4, 1.18)): stack(k, .24, .6)
        with k.at(T(s * 1.88, -13.2, 1.18)): P.tank(k, .12, 1.2, "paint")
        with k.at(T(s * .95, -14.0, 2.38)): stack(k, .26, .62)
        with k.at(T(s * 1.35, -12.1, 2.38)): P.dome(k, .13)
        k.pipe([(s * 2.35, -10.85, -.5), (s * 2.35, -10.85, .0), (s * 2.35, -15.6, .0), (s * 2.35, -15.6, -.6)], .07, (14, 6), "copper", collars=True)
    with k.at(T(0, -12.15, zt)): director(k, .28)
    with k.at(T(0, -12.95, zt)): bigmast(k, 2.0)
    with k.at(T(0, -13.95, 2.38)): P.greebles(k, 1.2, .7, .2, .03, lo_min=.02)
    with k.at(T(0, -15.0, 1.15)): P.greebles(k, 1.8, .8, .2, .05, lo_min=.03)


oct_ = lambda s, y: [(s * x, y, s * z) for x, z in ((-1.0, -.45), (-.5, -1.0), (.5, -1.0), (1.0, -.45), (1.0, .45), (.5, 1.0), (-.5, 1.0), (-1.0, .45))]
NX, NZ, NR = 5.15, -.35, 1.62
NAC = Hull([(y, [(-.5 * s, s), (.5 * s, s), (s, .45 * s), (s, -.45 * s), (.5 * s, -s)]) for y, s in ((.6, .95), (-.3, 1.42), (-1.6, NR), (-6.4, NR), (-7.4, 1.50))])


def nacelle(k):
    """Engine nacelle (right side), axis at the origin, front at y = 1.2, engine plane at y = -7.4; pylon on the inside."""
    k.loft([oct_(.5, 1.25), oct_(.95, .6), oct_(1.42, -.3), oct_(NR, -1.6), oct_(NR, -6.4), oct_(1.50, -7.4)], "dark" if k.hi else "paint2")
    for f in (1, -1):
        with k.at(Sc(f, 1, 1)):
            for seg, m in ((1, ("paint2", "paint2", "paint")), (2, ("paint2", "dark")), (3, ("paint2", "dark"))): plating(k, NAC, seg, .55, -7.35, .3, m)
    plating(k, NAC, 0, .55, -7.35, .3, ("paint2", "paint2", "paint"))
    for a, b, m in ((.35, -1.25, "team"), (-1.55, -3.75, "paint"), (-4.05, -5.45, "team"), (-5.75, -7.2, "paint")):
        belt(k, NAC, 0, .04, .96, a, b, .16, m, 0, tile=.35, parts=((.5, .3, lambda q: P.hatch(q, .4, .36, .03, m)), (.5, .74, lambda q: P.vent(q, .5, .7, .05))))
        for f in (1, -1):
            with k.at(Sc(f, 1, 1)): belt(k, NAC, 1, .05, .95, a - .05, b + .05, .13, "paint" if m == "team" else "paint2", 0, tile=.35, parts=((.5, .5, lambda q: P.vent(q, .6, .3, .035, lv=1)),) if m == "paint" else ())
        belt(k, NAC, 2, .06, .94, a, b, .13, "paint", 0, tile=.4, parts=((.4, .5, lambda q: winrow(q, .9, 2)),)); belt(k, NAC, 3, .06, .94, a, b, .10, "paint2", 0, tile=.7, bolts=False)
    for y in (-1.40, -3.9, -5.6):
        for f in (1, -1):
            with k.at(Sc(f, 1, 1), on(NAC, 1, .5, y)): P.greebles(k, .24, .8, .13, .02, lo_min=.02)
        with k.at(on(NAC, 0, .5, y)): P.greebles(k, .24, 1.4, .13, .03, lo_min=.02)
    # intake
    with k.at(T(0, 1.22, 0), Rx(-90)):
        k.lathe([(.55, -.25), (.62, .16), (.56, .24), (.47, .20), (.44, -.05)], (64, 22), ["paint2", "steel", "steel", "black", "black"]); k.cyl(.45, .01, (40, 14), "black")
        k.lathe([(.14, 0), (.13, .10), (.04, .26)], (28, 9), "paint2")
        for a in range(0, 360, 18):
            with k.at(Rz(a), T(.29, 0, .03), Rx(28)): k.box(.31, .08, .014, .003, mat="steel", lv=1)
    # pylon to the hull
    p = [(-2.6, -.9), (-1.3, -.9), (-1.3, -6.0), (-2.6, -6.4)]; k.plate(p, -.42, .30, .05, .08, mat="paint2"); deck(k, inset(ccw(p), .06), .30, .35, "paint", "paint2", .2, detail=.5)
    for y, r, m in ((-1.6, .10, "copper"), (-1.9, .07, "dark"), (-2.12, .05, "red"), (-4.9, .10, "copper"), (-5.2, .07, "dark")): k.pipe([(-2.7, y, .40), (-1.75, y, .42), (-1.35, y, .75), (-1.0, y, 1.35)], r, (14, 6), m, lv=0 if r > .06 else 1, collars=True)


def fins(k):
    """Radiator between hull and nacelle at the stern, right side."""
    for x0, x1, z in ((2.55, 3.6, -.55),):
        k.plate([(x0, -13.9), (x1, -13.9), (x1, -16.6), (x0, -16.2)], z - .12, z, .03, .03, mat="dark")
        if k.hi:
            for i in range(24):
                x = x0 + .04 + i * (x1 - x0 - .08) / 24; k.plate([(x, -16.15), (x + .014, -16.15), (x + .014, -13.95), (x, -13.95)], z - .02, z + .12, .002, mat="steel" if i % 6 else "copper", lv=1)
        else: k.plate([(x0 + .04, -16.15), (x1 - .04, -16.4), (x1 - .04, -13.95), (x0 + .04, -13.95)], z - .02, z + .11, 0, mat="dark")
        for y in (-13.95, -15.1, -16.3):
            with k.at(T((x0 + x1) / 2, y, z - .05)): k.box(x1 - x0, .12, .22, .02, mat="paint2")


def number(k):
    k.plate(rrect(1.55, .70, .08), -.03, .035, .012, mat="team", side="paint2")
    if k.hi:
        with k.at(T(0, 0, .036)): P.text(k, "SD-01", .38, "white")


def pd(k): P.turret_light(k, 1.05)
def sec(k): turret_long(k, "team")
def eng(k): engine(k)


HALF = ("coil", "muzzle", "yoke", "tube", "breech", "tower")
PARTS = dict(coil=coil, muzzle=muzzle, keel=keel, yoke=yoke, tube=tube, breech=breech, body=body, piston=piston, bank=bank, shell=shell_, shoulder=shoulder, tower=tower, nacelle=nacelle, fins=fins, pd=pd, engine=eng, number=number)
G = T(0, 0, GZ); BX = 2.75
LAYOUT = ([q for i in (1, 0, 2, 3) for q in both("coil", G, T(0, GY + 3.0 * GS * i, 0), Sc(GS))] + both("muzzle", G, T(0, GY + 12.0 * GS, 0), Sc(GS)) + both("keel") + both("yoke", G, T(0, 2.15, 0), Sc(1.13), T(0, -2.15, 0)) + both("tube", G) + both("breech", G) + both("body")
          + [q for z in (-1.05, 1.05) for q in both("piston", T(1.62, .85, GZ + z))] + [q for i in (1, 0, 2) for q in both("bank", T(BX, -1.72 - 3.22 * i, .02)) + both("shell", T(BX, -1.72 - 3.22 * i, .02))]
          + both("shoulder") + both("tower") + both("nacelle", T(NX, -9.95, NZ)) + both("fins")
          + both("engine", T(NX, -17.35, NZ), Sc(1.30)) + both("engine", T(1.10, -16.70, -1.42), Sc(.78))
          + [q for p in ((5.05, .42, 1.02), (1.38, -15.12, 1.17), (3.25, -10.9, .02)) for q in both("pd", T(*p))] + [("number", T(s * 3.72, .82, 1.03)) for s in (1, -1)])
EMPTIES = {"Muzzle_0": (0, GY + 17.0 * GS, GZ), "Engine_0": (-NX, -19.85, NZ), "Engine_1": (NX, -19.85, NZ), "Engine_2": (-1.10, -18.2, -1.42), "Engine_3": (1.10, -18.2, -1.42)}
