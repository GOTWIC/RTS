"""Heavy carrier: a long armoured arrow.  Lance-like bow, hull that cranks out to broad shoulders and closes on a massive engine block;
sloped armour in two rows over a dark machinery trench that runs from the bow to the engines, a ridge along the back that rises into a
command tower set far aft.  Four halls are cut into the sloping flanks, open to the side and to the sky, lit, with sliding armour
doors, a crane and a heavy fighter each; swept blades at the stern; no guns."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from capitalkit import *
import parts as P, heavyfighter

NAME = "Ship_CarrierHeavy"; LEN = 41.2; TEX = 4096; HEAT = (-.95, -1.95); SOOT = (-13.0, -17.5); AO_DIST = 1.2; FINE = .24; WEAR = .3; TEAMW = 4.0; PALEW = 4.0; ROUND3 = 24; CAGE = .12
RULES = dict(lod0=(60000, 130000), lod3=1520, overlap=1.0, team=(.07, .24))
HALF = ("spine", "tower", "stern", "prow"); LIT = ("hall", "fighter"); LITK = .62; LITW = (.45, .3); LITS = 700
R = lambda x0, x1, y0, y1: [(x0, y1), (x1, y1), (x1, y0), (x0, y0)]
FZ, HW, BACK, BROW = -1.15, 3.1, -6.2, -4.45                 # hall: floor height, half width, back wall and roof edge measured inwards from the chine
SL = ((0.0, -.60), (-3.70, 2.25), (-6.10, 3.30))             # section of the sloping flank, x measured inwards from the chine
TH = math.degrees(math.atan(.125)); C = lambda y: 9.0 - .125 * (y - 1.1)
HALLS = [T(C(1.1), 1.1, 0) @ Rz(TH), T(C(-6.35), -6.35, 0) @ Rz(TH)]


def prof(y, c, d, zt, b, bz, z1, z2, l, lz, kx, kz): return (y, [(0, zt), (d, zt), (b, bz), (c, z1), (c, z2), (l, lz), (kx, kz), (0, kz)])


def fine(st, step=1.2):
    """Extra stations between those of a hull: same shape, but plates that lie on its twisted sides follow them."""
    out = [st[0]]
    for (ya, a), (yb, b) in zip(st[:-1], st[1:]):
        n = max(1, round((ya - yb) / step)); out += [(ya + (yb - ya) * i / n, [tuple(p + (q - p) * i / n for p, q in zip(u, v)) for u, v in zip(a, b)]) for i in range(1, n + 1)]
    return out


J0, J1 = 4.55, -9.95
BOW = Hull(fine([prof(20.3, .48, .17, .44, .30, .26, .0, -.30, .36, -.55, .12, -.80), prof(15.0, 2.45, .95, 1.62, 1.62, 1.04, -.08, -.66, 1.85, -1.5, .8, -2.4), prof(9.7, 4.25, 1.70, 2.60, 2.85, 1.72, -.32, -1.12, 3.15, -2.3, 1.4, -3.5),
            prof(5.7, 7.80, 2.25, 3.12, 4.45, 2.12, -.55, -1.50, 5.70, -2.8, 2.2, -4.0), prof(J0, C(J0), C(J0) - 6.1, 3.30, C(J0) - 3.7, 2.25, -.60, -1.65, C(J0) - 2.3, -2.9, 2.4, -4.1)]))
AFT = Hull(fine([prof(J1, C(J1), C(J1) - 6.1, 3.30, C(J1) - 3.7, 2.25, -.60, -1.65, C(J1) - 2.3, -2.9, 3.4, -4.1), prof(-13.4, 9.55, 4.45, 3.15, 6.65, 2.10, -.60, -1.6, 7.4, -2.7, 3.4, -3.9), prof(-16.9, 7.75, 4.35, 2.45, 6.05, 1.55, -.55, -1.4, 6.2, -2.3, 3.1, -3.3)]))
MID = Hull([(y, [(0, 3.30), (C(y) - 6.3, 3.30), (C(y) - 6.42, FZ - .3), (C(y) - .1, FZ - .3), (C(y), -1.65), (C(y) - 2.3, -2.9), (2.4 + (J0 - y) * .069, -4.1), (0, -4.1)]) for y in (J0 + .3, J1 - .3)])


# ================================================================== hull
def rows(k, H, spans, trench_=True, deck_=True, low=True):
    """Armour rows on a stretch of hull: spans = [(y0, y1, colour above, colour below, skew)]."""
    for a, b, m, n, sk in spans:
        L = a - b; w1, w2 = H.width(1, (a + b) / 2), H.width(2, (a + b) / 2)
        up = [(.50, .30, lambda q: P.vent(q, min(.9, L * .3), min(.42, w1 * .3), .05)), (.5, .72, lambda q: P.hatch(q, .42, min(.42, w1 * .3), .032, m))] if w1 > .9 and L > 2 else []
        dn = [(.62, .5, lambda q: winrow(q, L * .5, 2)), (.28, .28, lambda q: P.vent(q, .8, .4, .045, lv=1)), (.28, .74, lambda q: P.hatch(q, .46, .42, .032))] if w2 > 1.3 and L > 2 else []
        belt(k, H, 1, .07, .84, a, b, .20, m, sk, tile=.45, parts=up); belt(k, H, 2, .10, .95, a, b, .26, n, sk, tile=.5, parts=dn)


def bow(k):
    """Lance of the bow (right half)."""
    BOW.half(k); y0, y1 = 20.1, J0
    for seg, t, m in ((0, .4, ("paint2", "paint2", "paint")), (1, .3, ("paint2", "dark")), (2, .35, ("paint2", "dark")), (3, .3, ("paint2", "paint2", "dark")), (4, .6, ("paint2", "paint2", "paint")), (5, .9, ("paint2",)), (6, 1.6, ("paint2",))): plating(k, BOW, seg, y0, y1, t, m)
    rows(k, BOW, ((19.5, 17.5, "paint", "paint", .5), (17.2, 14.5, "paint", "paint", .5), (14.2, 11.6, "team", "paint", .5), (11.3, 8.5, "paint", "paint", .5)))
    # the shoulder: big swept plates over the crank
    for a, b, m, n in ((8.1, 6.45, "paint", "paint"), (6.2, 5.05, "paint", "team")):
        belt(k, BOW, 1, .07, .84, a, b, .20, m, .4, tile=.45); belt(k, BOW, 2, .08, .48, a, b, .26, n, .4, tile=.4); belt(k, BOW, 2, .52, .95, a, b, .30, n, .4, tile=.4)
    trench(k, BOW, 1, .87, .99, 18.0, 5.0, .15, .05, 1.6, .05, 2); trench(k, BOW, 2, .01, .085, 18.0, 5.2, .12, .05, 1.8, .05, 1)
    for a, b in ((18.6, 15.4), (15.1, 11.6), (11.3, 7.9), (7.6, 5.0)):
        with k.at(on(BOW, 3, .5, (a + b) / 2, .02)): winrow(k, (a - b) * .7, 2 if a < 16 else 1)
        belt(k, BOW, 4, .08, .94, a, b, .16, "paint" if a != 15.1 else "paint2", .3, tile=.7, bolts=False); belt(k, BOW, 5, .06, .90, a, b, .12, "paint2", 0, tile=1.4, bolts=False)
    for y in (17.35, 14.35, 11.45, 8.3, 6.3):
        with k.at(on(BOW, 2, .55, y - .28)): P.greebles(k, .22, BOW.width(2, y) * .7, .16, .03, lo_min=.03)
        with k.at(on(BOW, 0, .90, y, .03)): P.lamp(k, .03, "light")
    # deck beside the ridge
    for a, b in ((13.6, 11.2), (10.6, 8.2), (7.6, 5.2)):
        with k.at(on(BOW, 0, .76, (a + b) / 2, .03)): P.greebles(k, a - b, BOW.prof((a + b) / 2)[1][0] * .36, .20, .05, lo_min=.04)


def prow(k):
    """Tip: upper and lower jaw round a sensor (whole)."""
    J = lambda y, w, a, b, c: [(-w, y, a), (w, y, a), (w * 1.02, y, (a + b) / 2), (w * .55, y, b), (-w * .55, y, b), (-w * 1.02, y, (a + b) / 2)]
    k.loft([J(18.6, 1.12, .10, .86, 0), J(20.2, .56, .08, .52, 0), J(20.95, .20, .06, .22, 0)], "paint2"); k.loft([J(18.6, 1.05, -.42, -1.05, 0), J(20.0, .54, -.36, -.78, 0), J(20.75, .18, -.30, -.46, 0)], "paint2")
    for s in (-1, 1):
        k.hull([(s * x, y, z) for x, y, z in ((.05, 18.9, .84), (.55, 18.9, .80), (.05, 20.5, .46), (.22, 20.45, .42), (.05, 18.95, .93), (.50, 18.95, .88), (.05, 20.45, .53), (.19, 20.4, .49))], "team")
        k.hull([(s * x, y, z) for x, y, z in ((1.02, 18.8, .16), (1.02, 18.8, .52), (.38, 20.4, .12), (.38, 20.4, .28), (1.14, 18.85, .18), (1.14, 18.85, .48), (.46, 20.4, .14), (.46, 20.4, .26))], "paint")
        with k.at(T(s * .30, 20.15, -.02), Rx(-90)): k.cyl(.07, .34, (16, 7), "steel", c=.01)
        with k.at(T(s * .16, 20.75, .02), Rx(-90)): P.lamp(k, .035, "red" if s < 0 else "light")
    k.pipe([(0, 19.2, -.16), (0, 20.7, -.16)], .10, (18, 7), "dark"); k.pipe([(0, 20.6, -.16), (0, 21.0, -.16)], .035, (10, 5), "steel")
    if k.hi:
        for i in range(7): k.pipe([(-.32, 19.5 + i * .16, -.16), (.32, 19.5 + i * .16, -.16)], .025, (8, 4), "copper" if i % 2 else "steel", lv=1)


def mid(k):
    """Deck and lower hull along the halls (right half)."""
    MID.half(k); y0, y1 = J0, J1
    plating(k, MID, 0, y0, y1, .5, ("paint2", "paint2", "paint")); plating(k, MID, 4, y0, y1, .3, ("paint2", "dark")); plating(k, MID, 5, y0, y1, .9, ("paint2",)); plating(k, MID, 6, y0, y1, 1.6, ("paint2",))
    n = 4
    for i in range(n):
        a, b = y0 - .1 - (y0 - y1) * i / n, y0 + .12 - (y0 - y1) * (i + 1) / n
        belt(k, MID, 4, .10, .92, a, b, .18, ("paint", "paint2")[i % 2], .3, tile=.7, parts=((.5, .5, lambda q: winrow(q, 2.0, 3)),), bolts=False); belt(k, MID, 5, .06, .92, a, b, .12, "paint2", 0, tile=1.4, bolts=False)
    for i in range(6):
        y = 3.4 - i * 2.35
        with k.at(on(MID, 0, .80, y, .02)): P.greebles(k, 1.9, MID.prof(y)[1][0] * .30, .26, .055, lo_min=.045) if i % 2 == 0 else (P.vent(k, 1.5, .62, .09))
    k.pipe([(C(4.2) - 6.55, 4.2, 3.46), (C(-9.6) - 6.55, -9.6, 3.46)], .07, (14, 6), "copper", collars=True)


def aft(k):
    """Hull beside the tower and the engines (right half)."""
    AFT.half(k); y0, y1 = J1, -16.8
    for seg, t, m in ((0, .45, ("paint2", "paint2", "paint")), (1, .3, ("paint2", "dark")), (2, .35, ("paint2", "dark")), (3, .3, ("paint2", "dark")), (4, .6, ("paint2", "paint")), (5, 1.0, ("paint2",)), (6, 1.6, ("paint2",))): plating(k, AFT, seg, y0, y1, t, m)
    rows(k, AFT, ((J1 - .15, -12.1, "paint", "paint", .3), (-12.4, -14.4, "paint", "paint", .3), (-14.7, -16.7, "team", "paint", .3)))
    trench(k, AFT, 1, .87, .99, J1, y1, .15, .05, 1.8, .05, 2); trench(k, AFT, 2, .01, .085, J1, y1, .12, .05, 1.8, .05, 1)
    for a, b in ((J1 - .1, -13.2), (-13.5, -16.7)):
        belt(k, AFT, 4, .08, .94, a, b, .16, "paint2", .3, tile=.7, bolts=False); belt(k, AFT, 5, .06, .90, a, b, .12, "paint2", 0, tile=1.4, bolts=False)
        with k.at(on(AFT, 3, .5, (a + b) / 2, .02)): winrow(k, 2.0, 2)


# ================================================================== hall
def hall(k):
    """Hall in the right flank: x = 0 at the chine, floor at z = FZ, middle at y = 0."""
    F, B = FZ, BACK; L0 = HW + .62
    slope = lambda x: SL[0][1] + (SL[1][1] - SL[0][1]) * (x - SL[0][0]) / (SL[1][0] - SL[0][0]) if x > SL[1][0] else SL[1][1] + (SL[2][1] - SL[1][1]) * (x - SL[1][0]) / (SL[2][0] - SL[1][0])
    k.plate(ccw([(B - .1, -L0), (.02, -L0), (.42, -HW + .3), (.42, HW - .3), (.02, L0), (B - .1, L0)]), F - .5, F, 0, .12, mat="paint2")
    deck(k, R(B, -2.9, HW, -HW), F, .6, "paint2", "paint", .2, detail=.2, th=(.010, .020)); deck(k, ccw([(-2.88, -HW), (-.06, -HW), (.08, -HW + .3), (.08, HW - .3), (-.06, HW), (-2.88, HW)]), F, .65, "deck", "paint2", .10, detail=0, th=(.010, .020))
    # lip: blocks with lamps
    for i in range(6):
        a, b = -HW + .32 + i * (2 * HW - .64) / 6 + .02, -HW + .32 + (i + 1) * (2 * HW - .64) / 6 - .02
        k.plate(R(.10, .42, a, b), F - .30, F + .10, .03, mat="team" if i in (0, 5) else "paint", side="paint2")
        with k.at(T(.26, (a + b) / 2, F + .098)): k.box(.09, .20, .03, .008, mat="dark", lv=1); k.box(.05, .13, .04, .006, mat="amber" if i % 2 else "light", lv=1)
    if k.hi:
        with k.at(T(0, 0, F + .026)):
            for s in (-1, 1):
                with k.at(T(-2.9, s * 2.72, 0)): P.stripe(k, 5.4, .055, "yellow")
                with k.at(T(-1.4, s * 1.95, 0)): P.stripe(k, 2.2, .035, "white")
                for i in range(3):
                    with k.at(T(-.9 + i * .28, s * 2.35, 0), Rz(-s * 42)): P.stripe(k, .05, .30, "yellow")
            for i in range(7):
                with k.at(T(B + .6 + i * .82, 0, 0)): P.stripe(k, .42, .05, "white")
            with k.at(T(-2.89, 0, 0), Rz(90)): P.hazard(k, 2 * HW - .3, .14)
    for s in (-1, 1):
        for i in range(8):
            with k.at(T(B + .5 + i * .72, s * 2.86, F + .02)): k.box(.10, .05, .022, .004, mat="arc", lv=1)
        for x in (-4.9, -1.9):
            with k.at(T(x, s * 2.30, F + .02)): P.hatch(k, .34, .30, .02)
    # cradle
    for x in (-4.3, -1.7):
        k.plate(R(x - .20, x + .20, .60, -.60), F, F + .14, .03, mat="yellow", side="yellow"); k.plate(R(x - .13, x + .13, .26, -.26), F + .12, F + .42, .03, mat="paint2")
        for s in (-1, 1): strut(k, (x, s * .5, F + .1), (x, s * 1.17, F + .46), .045)
    k.plate(R(-4.8, -1.2, .11, -.11), F, F + .08, .02, mat="paint2")
    # piers with the flank's armour on top, door leaves in their inner faces
    for s in (-1, 1):
        y0, y1 = s * HW, s * L0
        k.loft([[(x, y, z) for x, z in ((.0, F - .2), (.0, SL[0][1]), SL[1], SL[2], (B - .3, SL[2][1]), (B - .3, F - .2))] for y in (y0, y1)], "paint2")
        a, b = (y0, y1) if s > 0 else (y1, y0)
        for (xa, za), (xb, zb), m, n in ((SL[0], SL[1], "team", 1), (SL[1], SL[2], "paint", 1)): slabs(k, [(xa, a + .03, za), (xa, b - .02, za)], [(xb, a + .03, zb), (xb, b - .02, zb)], n, .24, .0, (m,), tile=.4)
        d = Vector((SL[1][0] - SL[0][0], 0, SL[1][1] - SL[0][1])).normalized(); nr = Vector((-d.z, 0, d.x)) * -1; LS = math.hypot(SL[1][0], SL[1][1] - SL[0][1])
        for j in range(2):                                   # leaves, one under the other
            o = -.10 - .20 * j; yy = sorted((s * (HW + .1), s * (HW - .19 * (j + 1)))); p = lambda t, e: Vector((SL[0][0], 0, SL[0][1])) + d * t + nr * (o + e)
            k.hull([(q.x, y, q.z) for q in (p(.10, 0), p(LS + .5, 0), p(.10, -.13), p(LS + .5, -.13)) for y in yy], "paint" if j == 0 else "paint2")
            if k.hi:
                with k.at(frame(p(LS * .53, .006) + Vector((0, s * (HW - .19 * (j + 1) + .085), 0)), d, nr)): P.hazard(k, LS * .9, .12)
        with k.at(frame((B / 2, y0, F), (s, 0, 0), (0, -s, 0))):    # inner face: u along the wall, v up
            X = lambda x: s * (x - B / 2)
            for x in (-5.9, -4.6, -3.3, -2.0, -.8):
                h = slope(x) - F - .42
                with k.at(T(X(x), h / 2, 0)): k.box(.13, h, .12, .02, mat="paint2")
            for x, v, w, h, f in ((-5.25, .72, .95, .95, 0), (-3.95, .72, .95, .95, 1), (-2.65, .62, .9, .8, 2), (-1.4, .42, .8, .5, 1), (-5.25, 1.86, .95, .62, 1), (-3.95, 1.80, .95, .55, 2)):
                with k.at(T(X(x), v, 0)):
                    k.box(w, h, .045, .012, mat="paint" if f != 1 else "paint2", lv=1)
                    with k.at(T(0, 0, .045)): (P.hatch(k, .5, h * .75, .03) if f == 0 else P.vent(k, w * .7, h * .6, .03, lv=1) if f == 1 else P.hatch(k, .34, .34, .026, "yellow"))
            for x, w in ((-5.25, 1.0), (-3.95, 1.0), (-2.65, .95)):
                with k.at(T(X(x), 1.36 if x < -3 else 1.22, 0)): k.box(w, .17, .05, .01, mat="dark", lv=1); k.box(w - .1, .10, .07, .006, mat="warm", lv=1)
            for i in range(6):
                with k.at(T(X(-5.4 + i * .92), .13, 0)): k.box(.66, .09, .05, .01, mat="dark", lv=1); k.box(.58, .045, .065, .005, mat="warm", lv=1)
            k.pipe([(X(-6.1), 1.62, .14), (X(-3.2), 1.62, .14), (X(-2.7), 1.2, .14), (X(-2.7), .05, .14)], .045, (12, 5), "copper", collars=True); k.pipe([(X(-6.1), 1.52, .13), (X(-3.3), 1.52, .13)], .028, (10, 4), "red", lv=1, collars=True)
    # back wall
    k.plate(R(B - .1, B, HW, -HW), F - .02, SL[2][1] - .3, 0, 0, mat="paint2")
    with k.at(frame((B, 0, F), (0, 1, 0), (1, 0, 0))):
        k.plate([(-1.35, .02), (1.35, .02), (1.35, 1.85), (1.05, 2.15), (-1.05, 2.15), (-1.35, 1.85)], -.01, .10, .03, mat="yellow", side="paint2")
        for i in range(5):
            with k.at(T(0, .23 + i * .39, .09)): k.box(2.3 if i < 4 else 1.9, .34, .05, .012, mat="paint" if i % 2 else "paint2")
        for s in (-1, 1):
            with k.at(T(s * 2.22, 2.55, 0)): k.box(1.4, .16, .05, .01, mat="dark", lv=1); k.box(1.3, .09, .07, .006, mat="warm", lv=1)
            with k.at(T(s * 2.22, 1.85, 0)): k.box(1.4, .74, .06, .015, mat="paint")
            with k.at(T(s * 2.22, 1.86, .06)): winrow(k, 1.2, 5, .9)
            with k.at(T(s * 1.95, .68, 0)): P.hatch(k, .56, 1.0, .03)
            with k.at(T(s * 2.70, .66, 0)): P.vent(k, .56, .9, .035, lv=1)
        with k.at(T(0, 2.45, 0)): k.box(2.2, .13, .06, .01, mat="warm", lv=1)
    # roof over the inner third
    zb = slope(BROW); k.loft([[(x, y, z) for x, z in ((B - .3, SL[2][1]), SL[2], (BROW, zb), (BROW, zb - .42), (B - .3, SL[2][1] - .62))] for y in (-HW, HW)], "paint2")
    slabs(k, [(BROW + .02, -HW, zb), (BROW + .02, HW, zb)], [(*SL[2][:1], -HW, SL[2][1]), (SL[2][0], HW, SL[2][1])], 3, .24, .07, ("paint", "team", "paint"), detail=lambda q, i: P.vent(q, 1.0, .7, .06) if i != 1 else P.hatch(q, .7, .6, .04, "team"))
    if k.hi:
        with k.at(frame((BROW + .004, 0, zb - .15), (0, 1, 0), (1, 0, 0))): P.hazard(k, 2 * HW - .3, .20)
        with k.at(frame((BROW, 0, zb - .33), (0, 1, 0), (1, 0, 0))): k.box(5.6, .07, .05, .006, mat="warm", lv=1)
        for y in (-2.0, 0, 2.0):
            with k.at(T(-5.3, y, SL[2][1] - .72), Rx(180)): k.box(.10, 1.6, .04, .006, mat="warm", lv=1)
    # crane under the roof edge
    zc = zb - .62; k.plate(R(BROW + .06, BROW + .30, HW - .05, -HW + .05), zc, zc + .24, .03, mat="yellow", side="yellow")
    for s in (-1, 1): k.box(.01, .01, .01, lv=1); k.hull([(x, s * y, z) for x in (BROW - .05, BROW + .36) for y in (HW + .02, HW - .22) for z in (zc - .05, zc + .32)], "paint2")
    with k.at(T(BROW + .18, 1.55, zc - .02)):
        k.box(.50, .62, .34, .04, mat="paint2")
        with k.at(T(0, 0, .34)): P.vent(k, .32, .42, .03)
        for x in (-.12, .12): k.pipe([(x, 0, .02), (x * .5, 0, -.62)], .010, (6, 3), "dark", lv=1)
        with k.at(T(0, 0, -.78)): k.box(.20, .26, .18, .03, mat="yellow")


def fighter(k): heavyfighter.mini(k)


# ================================================================== back
SP = hull_of(((15.6, .10, 1.62, .34, 1.46, 1.30, .3, 1.2), (12.0, .38, 2.62, .86, 2.30, 2.0, .8, 1.6), (6.0, .66, 3.92, 1.32, 3.42, 2.9, 1.2, 2.4), (-1.0, .92, 4.30, 1.72, 3.72, 3.2, 1.6, 2.8), (-5.4, 1.05, 4.40, 1.95, 3.80, 3.2, 1.8, 2.8)))


def spine(k):
    """Ridge along the back from the bow to the tower (whole)."""
    k.loft([[(x, y, z) for x, z in SP.prof(y)] + [(-x, y, z) for x, z in SP.prof(y)[::-1] if x > 0] for y, _ in SP.st], "dark" if k.hi else "paint2")

    def side(sd):
        sp = ((15.2, 12.7, "team"), (12.4, 9.6, "paint"), (8.9, 6.1, "paint"), (5.8, 3.0, "team"), (2.3, -.5, "paint"), (-.8, -3.6, "paint"))
        plating(k, SP, 0, 15.4, -5.3, .3, ("paint2", "paint2", "dark")); plating(k, SP, 1, 15.4, -5.3, .3, ("paint2", "dark")); plating(k, SP, 2, 15.4, -5.3, .3, ("paint2", "dark"))
        for a, b, m in sp:
            belt(k, SP, 1, .06, .94, a, b, .13, m, .25, tile=.35, parts=((.5, .30, lambda q: P.vent(q, .5, .26, .035)), (.5, .70, lambda q: P.hatch(q, .34, .26, .026, m))) if a < 12 else ())
            belt(k, SP, 0, .30, .95, a - .1, b + .05, .08, "paint" if m == "team" else "paint2", 0, tile=.3, bolts=False)
            if a < 12:
                with k.at(on(SP, 2, .45, (a + b) / 2, .02)): winrow(k, 1.9, 2)
        for y in (9.25, 2.65):
            with k.at(on(SP, 1, .5, y)): P.greebles(k, .46, SP.width(1, y) * .9, .16, .03, lo_min=.03)
    k.both(side)
    for y, f in ((11.0, 0), (9.2, 1), (7.4, 0), (4.4, 0), (2.6, 1), (.9, 0), (-1.9, 0)):
        with k.at(T(0, y, SP.prof(y)[0][1])):
            if f: P.dome(k, .24) if y < 5 else P.radar_bar(k, .7)
            else: P.greebles(k, SP.prof(y)[1][0] * .55, 1.9, .14, .035, lo_min=.03)
    with k.at(T(0, 13.4, 2.32), Rx(-15)): P.dish(k, .20)
    for s in (-1, 1):
        k.pipe([(s * 1.55, 8.6, 2.92), (s * 1.82, 3.0, 3.38), (s * 2.15, -4.2, 3.44)], .085, (16, 6), "copper", collars=True); k.pipe([(s * 1.72, 8.4, 2.90), (s * 1.99, 3.0, 3.37), (s * 2.33, -4.2, 3.43)], .05, (12, 5), "dark", lv=1, collars=True)


def arrow(w, y0, y1, n=.34, f=1.9, r=.86): return sym([(w * n, y0), (w, y0 - f), (w * 1.02, y1 + .9), (w * r, y1)])


def tower(k):
    """Command tower, set far aft: storeys with pointed fronts, each leaning back (whole)."""
    tier(k, arrow(3.7, -3.7, -13.2, .30, 2.6), 3.05, 4.35, .5, "paint", "paint2", True, .6, dets=None, top=.16)
    tier(k, arrow(2.85, -4.9, -11.6, .32, 2.1), 4.35, 5.55, .4, "paint", "paint2", True, .7, dets=None, top=.16)
    tier(k, arrow(2.05, -5.9, -10.2, .34, 1.6), 5.55, 6.55, .35, "paint", "paint2", True, .7, top=.12)
    for s in (-1, 1):
        # windows lie on the leaning walls: above the cheeks, and on the raked fronts
        for x, y, z, nx, ny, nz, L, m in ((2.84, -8.85, 5.10, 1, 0, .133, 3.1, 2), (2.81, -8.85, 5.32, 1, 0, .133, 2.4, 1), (2.405, -5.0, 3.62, .708, .706, .123, 2.6, 2), (2.385, -5.02, 3.86, .708, .706, .123, 2.0, 1), (1.88, -5.955, 4.92, .735, .678, .133, 2.0, 2), (2.08, -8.65, 6.02, 1, 0, .12, 1.9, 2)):
            nn = Vector((s * nx, ny, nz))
            with k.at(frame((s * x, y, z), Vector((0, 0, 1)).cross(nn), nn)): winrow(k, L, m)
        # armoured cheeks that hug the lower storeys
        Q = [(s * x, y, z) for x, y, z in ((3.72, -6.6, 3.1), (4.10, -7.3, 3.1), (4.10, -10.6, 3.1), (3.75, -11.4, 3.1), (3.30, -7.2, 4.9), (3.45, -7.7, 4.95), (3.45, -10.4, 4.95), (3.30, -10.9, 4.9))]; k.hull(Q, "paint2")
        A, B_ = [(s * 4.13, -7.45, 3.3), (s * 4.13, -10.5, 3.3)], [(s * 3.52, -7.75, 4.85), (s * 3.52, -10.35, 4.85)]
        if s > 0: A, B_ = A[::-1], B_[::-1]
        slabs(k, A, B_, 2, .12, .07, ("team" if s else "", "paint"), detail=lambda q, i: P.vent(q, .8, .7, .06))
        with k.at(T(s * 2.95, -12.2, 4.38)): stack(k, .36, .85)
        with k.at(T(s * 2.0, -12.45, 4.38)): stack(k, .36, .85)
        with k.at(T(s * 2.35, -10.7, 5.58)): stack(k, .24, .6)
        with k.at(T(s * 3.22, -6.3, 4.38)): P.dome(k, .24)
        with k.at(T(s * 2.45, -6.9, 5.58)): P.dome(k, .18)
        with k.at(T(s * 2.45, -8.8, 5.58)): P.tank(k, .13, 1.2, "paint")
        # bridge wings
        w = ccw([(s * x, y) for x, y in ((1.2, -6.95), (2.85, -7.75), (3.05, -8.0), (3.05, -8.45), (2.8, -8.65), (1.2, -8.75))])
        k.plate(w, 7.15, 7.32, .04, .04, mat="paint2"); k.plate(inset(w, .06), 7.30, 7.37, .015, mat="team")
        k.hull([(s * x, y, z) for x, y, z in ((1.3, -7.2, 6.4), (1.3, -8.6, 6.4), (1.3, -7.0, 7.16), (1.3, -8.7, 7.16), (2.7, -7.9, 7.16), (2.7, -8.5, 7.16))], "paint2")
        with k.at(T(s * 2.72, -8.2, 7.36)): director(k, .19)
    zt = bridge(k, arrow(1.50, -6.45, -9.3, .42, 1.0, .8), 6.55, 1.55, rows=2, win=.068)
    with k.at(T(0, -7.7, zt)): director(k, .32)
    with k.at(T(0, -8.7, zt)): bigmast(k, 2.3)
    for s in (-1, 1):
        with k.at(T(s * .85, -8.6, zt)): P.mast(k, .95, .016, 2)
        with k.at(T(s * .72, -7.35, zt)): P.dome(k, .13)
    # flat array behind the bridge
    k.hull([(s * x, y, z) for s in (-1, 1) for x, y, z in ((.85, -9.3, 6.5), (.85, -10.1, 6.5), (.70, -9.3, 7.75), (.70, -9.55, 7.75))], "paint2")
    with k.at(frame((0, -9.86, 7.16), (-1, 0, 0), (0, -1.25, .5))):
        k.plate(rrect(1.36, 1.10, .10), -.04, .06, .02, mat="team", side="paint2"); k.plate(rrect(1.20, .94, .08), .04, .075, .01, mat="dark")
        if k.hi:
            for i in range(11):
                for j in range(8):
                    with k.at(T((i - 5) * .104, (j - 3.5) * .11, .073)): k.box(.08, .085, .012, .004, mat="steel" if (i * 3 + j) % 7 else "copper", lv=1)
    with k.at(T(0, -10.8, 5.57)): P.greebles(k, 2.6, 1.0, .24, .05, lo_min=.035)
    with k.at(T(0, -12.3, 4.37)): P.greebles(k, 2.6, 1.1, .28, .05, lo_min=.035)


# ================================================================== stern
ENG = ((2.10, -.55, 1.62), (5.55, -.45, 1.34)); YE = -17.15


def stern(k):
    """Engine block with its covers (whole)."""
    A = [(-6.6, -2.4), (-3.2, -3.35), (3.2, -3.35), (6.6, -2.4), (7.55, -1.3), (7.55, -.5), (5.9, 1.5), (4.2, 2.35), (-4.2, 2.35), (-5.9, 1.5), (-7.55, -.5), (-7.55, -1.3)]
    k.loft([[(x * q, y, (z + .4) * q - .4) for x, z in A] for y, q in ((-16.6, 1.0), (-16.95, .985), (-17.25, .93))], "dark" if k.hi else "paint2")
    with k.at(T(0, -17.25, -.5), Rx(90)): P.greebles(k, 11.4, 3.8, .14, .09, lo_min=.30)

    def side(sd):
        # deck covers over the drives, stepped towards the stern
        for x0, x1, m in ((.45, 2.35, "paint"), (2.62, 4.30, "team")):
            p = lambda d, y0, y1: ccw([(x0 + d, y0), (x1 - d, y0), (x1 - d, y1), (x0 + d, y1)]); z = 2.75
            A_, B_ = [(x, y, 3.05 if y > -15 else 2.45) for x, y in p(0, -13.35, -16.75)], [(x, y, 3.82 if y > -15 else 3.02) for x, y in p(.24, -13.9, -16.5)]
            k.loft([A_, B_], "dark" if k.hi else "paint2"); facets(k, A_, B_, .07, .04, 1.2, "paint", .12)
            sl = (0, .80 / 2.6, 0, -13.9); q = p(.28, -13.95, -16.45); k.plate(q, 3.78, 3.92, .03, mat=m, side="paint2", slope=sl)
            if k.hi:
                for w in tile_poly(inset(q, .05), .34, random.Random(int(x0 * 9))): k.plate(inset(ccw(w), .008), 3.86, 3.92 + k.tint.uniform(.006, .022), .006, mat=m if k.tint.random() < .88 else "paint2", slope=sl, lv=1)
            for y, f in ((-14.5, 0), (-15.35, 1), (-16.05, 0)):
                with k.at(T((x0 + x1) / 2, y, 3.93 + .80 / 2.6 * (y + 13.9)), Rx(17)): P.vent(k, .95, .5, .06) if f == 0 else P.round_hatch(k, .24)
        k.pipe([(2.48, -13.3, 3.2), (2.48, -13.6, 3.75), (2.48, -16.4, 2.95), (2.48, -16.8, 2.5), (2.48, -17.2, 1.7)], .09, (14, 6), "copper", collars=True)
        # collars that carry the engines
        for x, z, s in ENG:
            with k.at(T(x, -17.0, z), Rx(90)):
                k.lathe([(1.36 * s, -.1), (1.40 * s, .10), (1.34 * s, .30), (1.18 * s, .34)], (56, 24), ["paint2", "steel", "paint2"])
                for a in range(0, 360, 30):
                    with k.at(Rz(a + 15), T(1.37 * s, 0, .02)): k.box(.10, .46 * s, .24, .03, mat="paint" if a % 90 else "team")
        for x, z, r in ((3.95, 1.05, .36), (3.95, -2.2, .36), (.0, 1.75, .36)):
            if x or sd > 0:
                with k.at(T(x, -17.2, z), Sc(r)):
                    if k.hi: engine(k, 14)
                    else:
                        with k.at(Rx(90)): k.lathe([(1.22, -.1), (1.27, .16), (1.17, .62), (1.02, .84), (1.06, 1.30), (1.02, 1.90), (.93, 1.90), (.80, 1.10), (.56, .52)], (20, 20), ["paint2", "paint2", "dark", "nozzle", "nozzle", "nozzle", "nozzle", "glow"])
    k.both(side)
    with k.at(T(0, -14.9, 3.05), Rx(9)): P.greebles(k, .8, 3.0, .24, .05, lo_min=.035)


def blade(k):
    """Swept blade at the stern, right side: thick armoured root, thin trailing tip."""
    P0 = [(8.3, -9.9), (10.55, -14.6), (10.85, -17.4), (10.72, -19.6), (9.9, -17.9), (7.4, -15.9)]
    ring = lambda d, z: [(x, y, z) for x, y in inset(ccw(P0), d)]
    Z = (-1.46, -1.18, -1.00, -.56); k.loft([ring(.34, Z[0]), ring(0, Z[1]), ring(0, Z[2]), ring(.40, Z[3])], "paint2")
    if k.hi:                                                 # armoured edge: plates over both slopes, lamps between them
        O, I1, I2 = ccw(P0), inset(ccw(P0), .40), inset(ccw(P0), .34); n = len(O)
        for i in range(n):
            j = (i + 1) % n; a, b = Vector(O[i]), Vector(O[j]); L = (b - a).length
            if L < 1.2: continue
            m = max(1, round(L / .85)); slabs(k, [(*a, Z[2]), (*b, Z[2])], [(*I1[i], Z[3]), (*I1[j], Z[3])], m, .035, .035, ("paint", "paint2", "paint"), tile=.4); slabs(k, [(*I2[i], Z[0]), (*I2[j], Z[0])], [(*a, Z[1]), (*b, Z[1])], m, .035, .035, ("paint2", "paint"), tile=.4)
    q = inset(ccw(P0), .46)
    for i, t in enumerate(sorted((t for p in cut_poly(q, (7, -13.2), (11.2, -14.4)) for t in cut_poly(p, (7, -15.3), (11.2, -17.2))), key=lambda t: -centre(t)[1])):
        m = ("paint", "team", "paint")[i % 3]; k.plate(inset(ccw(t), .03), -.56, -.38, .04, mat=m, side="paint2")
        if k.hi:
            for w in tile_poly(inset(ccw(t), .09), .34, random.Random(i + 2)): k.plate(inset(ccw(w), .008), -.42, -.38 + k.tint.uniform(.006, .022), .006, mat=m if k.tint.random() < .88 else "paint2", lv=1)
    with k.at(T(9.2, -13.0, -.37), Rz(24)): P.vent(k, .5, 1.0, .06)
    with k.at(T(9.5, -15.6, -.37), Rz(12)): P.hatch(k, .5, .6, .035, "team")
    with k.at(T(10.72, -19.45, -1.05), Rx(90)): P.lamp(k, .05, "red")
    with k.at(T(10.86, -17.0, -1.1), Ry(90)): P.lamp(k, .04, "light")


def fin(k):
    """Raked radiator fin on the shoulder of the engine block, right side; base at the origin, up = Z."""
    pr = [(1.6, 0), (-.4, 1.75), (-1.9, 1.95), (-2.15, 1.75), (-1.7, 0)]
    k.loft([[(x, y, z) for y, z in inset(ccw(pr), d)] for x, d in ((-.16, .08), (-.11, 0), (.11, 0), (.16, .08))], "paint2")
    p2 = [(.55, .85), (-.35, 1.62), (-1.80, 1.80), (-1.70, .85)]; k.loft([[(x, y, z) for y, z in inset(ccw(p2), d)] for x, d in ((-.21, .03), (-.18, 0), (.18, 0), (.21, .03))], "team")
    for s in (-1, 1):
        if k.hi:
            for i in range(20):
                y = 1.05 - i * .125; k.hull([(s * x, y + d, z) for x in (.15, .23) for d in (-.02, .02) for z in (.12, min(.74, .12 + (1.45 - y) * .9))], "copper" if i % 5 == 0 else "steel", lv=1)
        else: k.hull([(s * x, y, z) for x in (.1, .21) for y, z in ((1.05, .12), (-1.4, .12), (.65, .74), (-1.4, .74))], "dark", lv=-1)
    with k.at(T(0, -2.13, 1.7), Rx(90)): P.lamp(k, .035, "red")


def keel(k):
    """Blade under the hull (right half)."""
    K = hull_of(((13.5, .10, -2.6, .18, -2.7, -3.0, .06, -3.2), (6.0, .42, -3.9, .62, -4.0, -4.9, .22, -5.3), (-6.0, .55, -4.0, .80, -4.1, -5.1, .30, -5.5), (-11.0, .40, -4.0, .55, -4.1, -4.5, .2, -4.7)))
    K.half(k); plating(k, K, 2, 13.3, -10.9, .8, ("paint2", "paint"))


def number(k):
    k.plate(rrect(1.7, .66, .08), -.03, .035, .012, mat="team", side="paint2")
    if k.hi:
        with k.at(T(0, 0, .036)): P.text(k, "CH-9", .40, "white")


def eng(k): engine(k)


PARTS = dict(bow=bow, prow=prow, mid=mid, aft=aft, hall=hall, fighter=fighter, spine=spine, tower=tower, stern=stern, blade=blade, fin=fin, keel=keel, engine=eng, number=number)
_F = T(-2.98, 0, FZ + .74) @ Rz(-90) @ Sc(.90)
LAYOUT = ([q for h in HALLS for q in both("hall", h)] + both("bow") + both("prow") + both("mid") + both("aft") + both("spine") + both("tower") + both("stern") + both("blade") + both("fin", T(5.25, -14.6, 2.35), Ry(20)) + both("keel")
          + [q for h in HALLS for q in both("fighter", h, _F)] + [q for x, z, s in ENG for q in both("engine", T(x, YE, z), Sc(s))])
EMPTIES = {}
for _i, (_s, _h) in enumerate((s, h) for h in HALLS for s in (-1, 1)): _p = _h @ Vector((1.0, 0, FZ + .8)); EMPTIES["Bay_%d" % _i] = (_s * _p.x, _p.y, _p.z)
for _i, (_x, _z, _r) in enumerate((s * x, z, r) for x, z, r in ENG[::-1] for s in (-1, 1)): EMPTIES["Engine_%d" % _i] = (_x, YE - 1.9 * _r, _z)
