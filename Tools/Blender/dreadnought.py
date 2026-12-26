"""Dreadnought: gun battleship.  Split armoured prow with two bow cannons in the slot, three triple turrets rising like stairs to the
citadel, casemate decks with secondary guns on both flanks, broad engine block with radiator fins."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from capitalkit import *
import parts as P

NAME = "Ship_Dreadnought"; LEN = 37.6; TEX = 4096; HEAT = (-.95, -1.95); SOOT = (-11.5, -16.5); AO_DIST = 1.4; FINE = .17; WEAR = .8
RULES = dict(lod0=(60000, 130000), lod3=1520, overlap=1.0, team=(.08, .24))
HULL = hull_of(((13.7, 1.45, .72, 2.30, .10, -.90, 1.30, -1.60), (11.5, 1.65, .86, 2.55, .14, -1.00, 1.45, -1.75), (8.0, 1.80, .98, 2.80, .18, -1.05, 1.60, -1.90),
                (4.0, 1.95, 1.06, 3.05, .20, -1.10, 1.80, -2.05), (-5.0, 2.00, 1.10, 3.15, .20, -1.10, 1.90, -2.10), (-9.0, 1.85, 1.04, 2.85, .16, -1.05, 1.75, -2.00),
                (-13.2, 1.75, .98, 2.65, .12, -1.00, 1.65, -1.90)))
PX = .44                                                  # half width of the slot in the prow
PROW = Hull([(y, [(PX, z), (d, z), (s, sz), (s, lz), (b, kz), (PX, kz)]) for y, d, z, s, sz, lz, b, kz in (
    (18.80, .62, -.02, .86, -.18, -.52, .62, -.70), (17.60, .92, .26, 1.42, -.06, -.66, .84, -1.02), (15.60, 1.28, .52, 2.02, .04, -.82, 1.08, -1.38), (13.40, 1.48, .72, 2.34, .10, -.92, 1.32, -1.64))])
STERN = hull_of(((-12.8, 1.9, 1.05, 2.9, .30, -1.10, 1.9, -2.05), (-13.8, 2.7, 1.30, 3.95, .42, -1.25, 2.7, -2.35), (-15.7, 2.7, 1.26, 3.95, .40, -1.25, 2.7, -2.35), (-16.6, 2.4, 1.02, 3.55, .24, -1.10, 2.4, -2.10)))
ZB, ZC, ZT = 1.86, 2.74, 3.62                              # decks of turret B, turret C, upper citadel


def hull(k):
    HULL.half(k)
    y0, y1 = 13.6, -12.9
    plating(k, HULL, 0, y0, y1, .5, ("paint2", "paint2", "paint2", "paint"), (.012, .034))
    plating(k, HULL, 3, y0, y1, .9, ("paint2", "paint2", "paint2", "dark"))
    plating(k, HULL, 4, y0, y1, 1.6, ("paint2", "paint2", "dark"))
    plating(k, HULL, 2, y0, y1, .35, ("paint2", "dark")); plating(k, HULL, 1, y0, y1, .3, ("paint2", "paint2", "dark"))
    hx = lambda q: P.hatch(q, .34, .26, .026); vt = lambda q: P.vent(q, .62, .24, .034, lv=1); ln = lambda q: [q.at(T(0, 0, 0)), P.lamp(q, .024)]
    # shoulder armour
    for a, b, m, sk in ((13.35, 11.15, "team", .30), (10.85, 8.15, "paint", .30), (7.85, 5.05, "paint", .30), (-7.55, -9.55, "team", -.25), (-9.85, -12.35, "paint", -.25)):
        belt(k, HULL, 1, .05, .93, a, b, .20, m, sk, parts=((.5, .30, hx), (.5, .72, vt), (.12, .06, ln), (.12, .94, ln)))
    for y in (11.0, 8.0, 4.9, -9.7): 
        with k.at(on(HULL, 1, .5, y - .13)): P.greebles(k, .22, 1.2, .16, .02, lo_min=.02)
    # side armour in two steps, cabins below
    for a, b, m in ((13.2, 10.2, "paint"), (9.9, 7.0, "team"), (6.7, 4.7, "paint"), (-7.3, -9.9, "paint"), (-10.2, -12.6, "paint")):
        belt(k, HULL, 2, .02, .60, a, b, .32, m, 0, tile=.8, parts=((.5, .5, lambda q: winrow(q, 1.5, 2)), (.5, .12, airlock) if m == "paint" else (.5, .14, hx)))
    for y in (11.7, 8.4, 5.6, -8.6, -11.4):
        with k.at(on(HULL, 2, .80, y, .02)): winrow(k, 2.5, 2)
    for y in (10.05, 6.85, -10.05):
        with k.at(on(HULL, 2, .32, y)): P.greebles(k, .26, .66, .26, .02, lo_min=.02)
    trench(k, HULL, 1, .03, .50, 4.8, -7.4, .20, .05, lo=.035)
    # deck edge: pipes and lockers beside the turrets
    for y, l in ((12.3, 1.2), (-7.4, .9)):
        with k.at(T(1.05, y, HULL.prof(y)[1][1])): P.greebles(k, .9, l, .16, .05)
    for y in (13.0, 10.0, 7.0, 4.0, -8.0, -11.0):
        with k.at(on(HULL, 0, .88, y, .02)): P.lamp(k, .02, "amber")
    # keel: bays, sensor blisters
    for y, m in ((9.0, "paint"), (4.6, "paint2"), (0, "paint"), (-4.6, "paint2"), (-9.2, "paint")):
        belt(k, HULL, 4, 0, .86, y + 2.0, y - 2.0, .16, m, 0, tile=1.6, bolts=False)
        belt(k, HULL, 3, .10, .88, y + 1.9, y - 1.9, .14, "paint2" if m == "paint" else "paint", .2, tile=1.4, bolts=False)


def prow(k):
    PROW.half(k)
    # inner wall of the slot
    for y, z in ((14.15, .02), (15.45, -.10), (16.75, -.22), (17.95, -.36)):
        with k.at(frame((PX, y, z), (0, -1, 0), (-1, 0, 0))): P.greebles(k, 1.2, .98 - (y - 14) * .09, .10, .035, lo_min=.05)
    plating(k, PROW, 1, 18.5, 13.45, .22, ("paint2", "dark")); plating(k, PROW, 2, 18.5, 13.45, .22, ("paint2", "dark")); plating(k, PROW, 0, 18.7, 13.45, .22, ("paint2", "paint2", "paint")); plating(k, PROW, 3, 18.7, 13.45, .5); plating(k, PROW, 4, 18.7, 13.45, .7)
    belt(k, PROW, 1, .04, .95, 18.45, 16.55, .16, "team", .2, tile=.4)
    belt(k, PROW, 1, .05, .93, 16.25, 13.85, .20, "paint", .3, parts=((.5, .35, lambda q: P.hatch(q, .34, .26, .026)), (.5, .72, lambda q: P.vent(q, .5, .22, .03, lv=1))))
    belt(k, PROW, 2, .02, .96, 18.55, 16.4, .22, "paint", 0, tile=.5)
    belt(k, PROW, 2, .02, .62, 16.1, 13.75, .30, "team", 0, tile=.6, parts=((.5, .5, lambda q: P.hatch(q, .3, .3, .02)),))
    with k.at(on(PROW, 2, .82, 14.9, .02)): winrow(k, 2.0, 2)
    belt(k, PROW, 3, .06, .94, 18.3, 15.6, .14, "paint2", 0, tile=.8); belt(k, PROW, 3, .06, .94, 15.3, 13.6, .14, "paint", 0, tile=.8)
    # hardened nose
    k.loft([[(PX - .06, 18.6, .10), (.74, 18.6, .10), (1.0, 18.6, -.12), (1.0, 18.6, -.58), (.74, 18.6, -.80), (PX - .06, 18.6, -.80)],
            [(PX - .04, 19.0, -.10), (.62, 19.0, -.10), (.78, 19.0, -.24), (.78, 19.0, -.48), (.62, 19.0, -.62), (PX - .04, 19.0, -.62)]], "steel" if k.hi else "paint2")
    with k.at(T(.62, 19.0, -.36), Rx(-90)): k.box(.10, .26, .03, .006, mat="light", lv=1)
    for y in (17.6, 16.4, 14.4):
        with k.at(on(PROW, 0, .5, y, .03)): (P.lamp(k, .024) if y != 16.4 else P.hatch(k, .3, .26, .024, "paint2"))
    with k.at(T(.98, 15.2, PROW.prof(15.2)[1][1] + .02), Rx(5)): P.vent(k, .30, .9, .04)
    k.pipe([(.56, 18.3, .16), (.56, 16.0, .54), (.56, 13.6, .76)], .035, (12, 5), "copper", collars=True)
    for y in (18.25, 13.7):
        with k.at(T(.58, y, PROW.prof(y)[1][1] - .02), Rx(8)): k.box(.20, .26, .12, .02, mat="paint")


def slot(k):
    """Bow cannons and the machinery between the two prongs."""
    k.box(.86, .1, .1, lv=1)
    k.plate([(-PX, 13.3), (PX, 13.3), (PX, 18.2), (-PX, 18.2)], -.92, -.70, .02, mat="paint2")
    with k.at(T(0, 16.0, -.70)): P.greebles(k, .80, 3.9, .16, .04)
    k.loft([[(x * w, y, z) for x, z in ((-1, -.55), (1, -.55), (1, .25), (.6, .50), (-.6, .50), (-1, .25))] for y, w in ((13.5, .44), (14.5, .44), (14.9, .36))], "paint2")
    with k.at(T(0, 14.0, .50)): P.vent(k, .44, .7, .035)
    for x in (-.21, .21):
        with k.at(T(x, 14.7, -.06)): biggun(k, .098, 3.7)
        for y in (15.7, 16.7):
            with k.at(T(x, y, -.70)): k.box(.16, .14, .52, .02, mat="paint2")
    k.plate([(-.52, 16.95), (.52, 16.95), (.52, 17.30), (-.52, 17.30)], .20, .34, .03, .03, mat="team", side="paint2")


def deck_b(k):
    """Raised decks of the second and third turret (whole width)."""
    b = sym([(.95, 8.75), (1.52, 8.10), (1.60, 4.6), (1.60, .6)])
    tier(k, b, .88, ZB, .5, "paint2", "paint", True, .5, side="paint", rows=1)
    c = sym([(.95, 4.85), (1.42, 4.25), (1.50, 1.0), (1.50, .3)])
    tier(k, c, ZB, ZC, .5, "paint2", "paint", True, .5, side="paint", rows=1)
    for s in (-1, 1):
        for y in (8.35, 5.2): 
            with k.at(T(s * 1.18, y - .3, ZB + .03)): k.box(.28, .5, .22, .03, mat="paint"); k.box(.20, .52, .10, .005, mat="black", lv=1)
        with k.at(T(s * 1.22, 4.35, ZC + .03)): P.vent(k, .3, .5, .06)
        for q, m, r in ((0, "copper", .034), (.09, "dark", .026), (.16, "red", .02)): k.pipe([(s * (1.70 + q), 7.7, .98), (s * (1.70 + q), 4.0, 1.12), (s * (1.70 + q), .4, 1.14)], r, (12, 5), m, lv=0 if q == 0 else 1, collars=True)


def citadel(k):
    b0 = sym([(1.50, .75), (1.98, .10), (2.02, -5.8), (1.50, -7.0)])
    tier(k, b0, .95, ZC, .45, "paint", "paint2", True, .8, rows=2, dets=None)
    b1 = sym([(1.05, .10), (1.52, -.45), (1.52, -4.9), (1.10, -5.6)])
    tier(k, b1, ZC, ZT, .35, "paint", "paint2", True, .8)
    # windows of the storeys
    for z in (1.40, 2.28):
        for s in (-1, 1):
            for y in (-1.3, -4.2):
                with k.at(frame((s * 2.065, y, z), (0, 1, 0), (s, 0, 0))): winrow(k, 2.2, 2)
    bz = bridge(k, sym([(.62, -.35), (1.06, -.78), (1.10, -2.35), (.74, -2.72)]), ZT, 1.62)
    # bridge wings
    for s in (-1, 1):
        with k.at(Sc(s, 1, 1)):
            w = [(.95, -1.05), (2.05, -1.18), (2.20, -1.34), (2.20, -1.86), (2.05, -2.0), (.95, -2.1)]
            k.plate(w, 4.28, 4.42, .03, .03, mat="paint2"); k.plate(inset(ccw(w), .04), 4.41, 4.47, .014, mat="paint")
            k.hull([(.98, -1.3, 3.75), (.98, -1.9, 3.75), (.98, -1.2, 4.3), (.98, -2.0, 4.3), (1.95, -1.4, 4.3), (1.95, -1.8, 4.3)], "paint2")
            railing(k, [(1.0, -1.07, 4.46), (2.05, -1.20, 4.46), (2.18, -1.36, 4.46), (2.18, -1.86, 4.46), (2.05, -1.98, 4.46), (1.0, -2.08, 4.46)], .14, lv=0)
            with k.at(T(1.86, -1.6, 4.47)): director(k, .17)
            with k.at(T(1.45, -1.35, 4.47)): k.box(.3, .2, .08, .015, mat="paint2")
            with k.at(T(2.21, -1.6, 4.36), Ry(90)): P.lamp(k, .024)
            for y in (-3.35, -4.35):
                with k.at(T(.62, y, ZT)): stack(k, .30, .85)
            with k.at(T(1.25, -3.1, ZT)): P.dome(k, .16)
            with k.at(T(1.24, -4.5, ZT)): k.box(.34, .7, .20, .03, mat="paint2"); 
            with k.at(T(1.24, -4.5, ZT + .2)): P.vent(k, .26, .6, .03)
            with k.at(T(1.0, -5.1, ZT)): P.mast(k, .8, .014, 2)
            with k.at(T(1.76, -.65, ZC)): P.dish(k, .2)
            with k.at(T(1.76, -2.2, ZC)): P.tank(k, .11, 1.1, "paint")
            with k.at(T(1.76, -3.9, ZC)): k.box(.30, .9, .24, .03, mat="paint", side="paint2")
            with k.at(T(1.76, -3.9, ZC + .24)): cells(k, 1, 3, .24, .26)
            # foremast yard, searchlights
            with k.at(T(.62, -.95, bz)): P.dome(k, .12)
            with k.at(T(.72, -2.1, bz)): P.mast(k, .55, .012, 2)
    k.plate(sym([(.30, -.25), (.42, -.40), (.42, -.75)]), ZT - .02, ZT + .28, .03, mat="paint2")
    with k.at(T(0, -1.05, bz)): director(k, .26)
    with k.at(T(0, -1.95, bz)): bigmast(k, 1.75)
    with k.at(T(0, -3.85, ZT)): k.box(.44, 1.7, .5, .04, mat="paint2")
    with k.at(T(0, -3.85, ZT + .5)): P.greebles(k, .40, 1.6, .14, .03, lo_min=.02)
    with k.at(T(0, -5.05, ZT)): director(k, .22)
    with k.at(T(0, -6.25, ZC)): P.greebles(k, 2.3, 1.0, .26, .05, lo_min=.03)
    k.plate(sym([(.95, -5.75), (1.05, -5.85), (1.05, -6.65), (.95, -6.75)]), ZC - .02, ZC + .05, .02, mat="paint2")
    for s in (-1, 1):
        with k.at(T(s * 1.55, -5.95, ZC)): stack(k, .22, .45)


SP = [(2.45, 4.55), (4.25, 3.35), (4.95, 2.35), (4.95, -4.75), (4.25, -6.05), (2.45, -7.25)]


def flank(k):
    """Casemate deck with secondary guns (right side)."""
    z0, z1 = -.62, .56; out = lambda n, m: n.x > .1
    k.plate(inset(SP, .10), z0 + .1, z1 - .03, .02, .03, mat="dark" if k.hi else "paint2")
    lo, mid_, hi_ = (ring3(inset(SP, d), z) for d, z in ((.42, z0 - .10), (0, z0 + .34), (.06, z1)))
    k.loft([lo, ring3(inset(SP, .03), z0 + .34)], "paint2")
    facets(k, lo, mid_, .06, .03, 1.6, "paint2", .3, want=out, detail=plate_detail)
    # upper armour with an open band of machinery and windows below it
    zb = .02
    facets(k, ring3(inset(SP, .05), zb), ring3(inset(SP, .05), z1), .16, .05, 1.9, "paint", .0, want=out, c=.03, detail=lambda q, w, h, i: winrow(q, w * .7) if q.rng.random() < .5 else (P.hatch(q, .3, .28, .02) if w > .6 else None))
    rim(k, inset(SP, .05), (z0 + .34 + zb) / 2, .27, .13, None, out, False)
    k.plate(SP, z1 - .02, z1 + .05, .025, mat="paint2")
    q = inset(ccw(SP), .06); q0, q1 = cut_poly(q, (3.42, 9), (3.42, -9)) if centre(cut_poly(q, (3.42, 9), (3.42, -9))[0])[0] > 3.4 else cut_poly(q, (3.42, -9), (3.42, 9))
    for part, zone in ((q0, "o"), (q1, "i")):
        for a, b in ((9, 3.05), (3.05, .55), (.55, -.35), (-.35, -2.65), (-2.65, -3.5), (-3.5, -5.9), (-5.9, -9)):
            t = clip(clip(part, (0, b), (9, b)), (9, a), (0, a))
            if len(t) < 3 or area(t) < .05: continue
            m = "team" if (a, b) in ((9, 3.05), (.55, -.35), (-2.65, -3.5), (-5.9, -9)) and zone == "o" else "paint" if zone == "o" else "paint2"
            deck(k, t, z1 + .05, .4, m, "paint2", 0 if m == "team" else .15, detail=.5, th=(.02, .032))
    railing(k, [(x, y, z1 + .08) for x, y in inset(ccw(SP), .05) if x > 2.6], .13)
    for y in (2.0, -1.5, -4.65):
        with k.at(T(3.95, y, z1 + .04)): k.lathe([(.76, 0), (.76, .06), (.66, .09)], (56, 18), ["paint2", "yellow" if k.hi else "paint2", "paint2"])
        with k.at(T(3.05, y - .1, z1 + .05)): k.box(.42, .8, .30, .04, mat="paint", side="paint2"); 
        with k.at(T(3.05, y - .1, z1 + .35)): P.vent(k, .30, .6, .035)
        for q, m in ((0, "copper"), (.07, "red"), (.13, "dark")): k.pipe([(3.25, y + .2 - q, z1 + .16), (3.5, y + .2 - q, z1 + .16)], .024, (10, 4), m, lv=1)
    # brackets below
    for y in (2.4, -.6, -3.6, -5.6):
        k.hull([(2.6, y - .12, -1.35), (2.6, y + .12, -1.35), (2.6, y - .12, -.6), (2.6, y + .12, -.6), (4.35, y - .10, -.64), (4.35, y + .10, -.64)], "paint2")
    for i in range(7):
        with k.at(T(4.86, 2.1 - i * 1.1, z1 + .07)): P.lamp(k, .02, "amber" if i % 3 else "light")
    with k.at(T(4.2, 2.95, z1 + .07), Rz(35)): P.hatch(k, .4, .3, .03)


def number(k):
    k.plate(rrect(1.05, .52, .06), 0, .03, .01, mat="team", side="paint2")
    with k.at(T(0, 0, .03)): P.text(k, "D-07", .34, "white")


def stern(k):
    STERN.half(k)
    y0, y1 = -12.85, -16.5
    plating(k, STERN, 0, y0, y1, .5, ("paint2", "paint2", "paint")); plating(k, STERN, 1, y0, y1, .35, ("paint2", "dark")); plating(k, STERN, 2, y0, y1, .35, ("paint2", "dark"))
    belt(k, STERN, 1, .06, .94, -12.95, -13.6, .14, "paint", 0, tile=.35); belt(k, STERN, 2, .04, .96, -12.95, -13.6, .14, "paint2", 0, tile=.5); plating(k, STERN, 3, y0, y1, .8); plating(k, STERN, 4, y0, y1, 1.2)
    belt(k, STERN, 1, .05, .95, -13.75, -15.75, .22, "team", 0, parts=((.5, .5, lambda q: P.vent(q, .9, .42, .05)), ))
    belt(k, STERN, 1, .05, .95, -15.95, -16.5, .16, "paint2", 0)
    belt(k, STERN, 2, .02, .98, -13.8, -14.5, .20, "paint", 0); 
    belt(k, STERN, 2, .02, .98, -15.75, -16.5, .20, "paint", 0)
    belt(k, STERN, 4, .02, .95, -13.8, -16.3, .14, "paint2", 0, tile=1.4); belt(k, STERN, 3, .08, .92, -13.9, -16.2, .14, "paint", 0, tile=1.2)
    # deck of the engine block: armoured edges, open machinery in the middle
    z = STERN.prof(-14.8)[1][1]
    for a, b in ((-13.75, -14.55), (-14.7, -15.75)):
        k.plate([(1.75, b), (2.62, b), (2.62, a), (1.75, a)], z - .05, z + .15, .04, mat="paint", side="paint2")
        with k.at(T(2.18, (a + b) / 2, z + .15)): P.hatch(k, .5, .46, .03)
    with k.at(T(.85, -14.85, z)): P.greebles(k, 1.62, 2.2, .24, .06, lo_min=.035)
    with k.at(T(.36, -14.9, z)): P.tank(k, .20, 2.0, "paint", 4)
    k.pipe([(1.62, -13.4, z), (1.62, -13.7, z + .2), (1.62, -15.8, z + .2), (1.62, -16.3, z - .05)], .07, (16, 6), "copper", collars=True)
    k.pipe([(1.44, -13.4, z), (1.44, -13.7, z + .16), (1.44, -15.8, z + .16), (1.44, -16.3, z - .05)], .05, (14, 6), "dark", collars=True)
    # engine face
    k.plate([(.0, -16.75), (3.3, -16.75), (3.3, -16.55), (.0, -16.55)], -1.75, .85, .03, mat="dark")
    with k.at(T(0, -16.75, -.4), Rx(90)):
        for x, y, w, l in ((.0, .55, .5, .8), (.0, -.75, .5, .9), (2.05, -.0, .22, .9)):
            with k.at(T(x + w * .3, y, 0)): P.greebles(k, w, l, .16, .03, lo_min=.02)


def fin(k):
    """Radiator fin (right side)."""
    sl = (-.12, 0, 3.6, 0); Z = lambda x: -.12 * (x - 3.6)
    p = [(3.5, -13.55), (5.95, -15.0), (5.95, -17.9), (5.3, -18.25), (3.5, -16.35)]
    k.plate(p, -.34, -.06, .05, .05, mat="paint2", slope=sl)
    front, back = (lambda x: -14.05 - (x - 3.85) * .55), (lambda x: -16.35 - (x - 3.85) * .98)
    for x0, x1 in ((3.85, 4.62), (4.74, 5.50)):                                  # two radiator panels
        q = [(x0, front(x0)), (x1, front(x1)), (x1, back(x1)), (x0, back(x0))]; k.plate(q, -.07, -.03, .01, mat="dark", slope=sl)
        if k.hi:
            n = 20
            for i in range(n):
                x = x0 + .03 + (x1 - x0 - .06) * (i + .3) / n; k.plate([(x, back(x) + .03), (x + .013, back(x) + .03), (x + .013, front(x) - .03), (x, front(x) - .03)], -.05, .06, .002, mat="steel" if i % 5 else "copper", slope=sl, lv=1)
        else: k.plate(inset(ccw(q), .03), -.05, .055, 0, mat="dark", slope=sl)
        for t in (.0, .5, 1.0):
            xm = (x0 + x1) / 2; y = front(xm) + (back(xm) - front(xm)) * t; k.hull([(x, y + d + (front(x) - front(xm) if t == 0 else back(x) - back(xm) if t == 1 else (front(x) + back(x) - front(xm) - back(xm)) / 2), Z(x) + z) for x in (x0 - .04, x1 + .04) for d in (-.05, .05) for z in (-.08, .10)], "paint2")
    for d, r, m in ((0, .045, "copper"), (.13, .03, "dark")): k.pipe([(3.4, -13.95 - d, .10), (3.80, front(3.80) + .26 - d, .08), (5.45, front(5.45) + .26 - d, Z(5.45) + .10)], r, (12, 5), m, lv=0 if d == 0 else 1, collars=True)
    k.plate([(5.58, -14.75), (6.05, -14.95), (6.05, -18.0), (5.58, -18.2)], -.42, .06, .06, .06, mat="team", side="team", slope=sl)
    for i in range(4):
        with k.at(T(5.82, -15.6 - i * .55, Z(5.82) + .06), Ry(6.8)): (P.hatch(k, .26, .30, .024, "team") if i % 2 else P.vent(k, .26, .34, .03))
    for z0, z1, s in ((-.25, .95, 1), (-.60, -1.35, -1)):                       # end plates
        pr = [(-15.3, z0), (-16.6, z1), (-18.45, z1), (-18.15, z0)]
        k.loft([[(5.98 + x, y, z) for y, z in inset(ccw(pr), d)] for x, d in ((-.07, .035), (-.035, 0), (.035, 0), (.07, .035))], "team" if s > 0 else "paint2")
        pr = [(-15.75, z0 + .14 * s), (-16.7, z1 - .12 * s), (-17.6, z1 - .12 * s), (-17.4, z0 + .14 * s)]
        k.loft([[(5.98 + x, y, z) for y, z in inset(ccw(pr), d)] for x, d in ((-.095, .02), (-.08, 0), (.08, 0), (.095, .02))], "paint")
    with k.at(T(5.98, -18.42, .80), Rx(90)): P.lamp(k, .035, "light")
    strut(k, (3.4, -14.6, -1.0), (5.1, -15.4, -.50), .10)
    strut(k, (3.4, -15.9, -1.0), (5.1, -16.6, -.50), .10)


def belly(k):
    k.plate(sym([(.55, 3.4), (.85, 2.6), (.95, -5.2), (.6, -6.6)]), -2.62, -2.2, .10, .12, mat="paint2")
    for y in (2.0, 0, -2.0, -4.4):
        with k.at(T(0, y, -2.61), Rx(180)): P.cuboid(k, 1.2, 1.5, .12, 1, mat="paint")


def pd(k): P.turret_light(k, 1.05)
def sec(k): turret_long(k, "team")
def main_a(k): turret_main(k, "team")
def eng(k): engine(k)
def cellblock(k): cells(k, 4, 2, every=3)


PARTS = dict(hull=hull, prow=prow, slot=slot, deck_b=deck_b, citadel=citadel, flank=flank, stern=stern, fin=fin, belly=belly, number=number, turret=main_a, sec=sec, pd=pd, engine=eng, cells=cellblock)
HALF = ("deck_b", "citadel", "belly", "slot")
TA, TB, TC, TX = (0, 10.45, .93), (0, 6.45, ZB + .05), (0, 2.55, ZC + .05), (0, -9.45, 1.06)
ENG = ((1.10, -.45, .86), (3.02, -.45, .80), (2.06, .66, .40), (2.06, -1.62, .40))
GUNS = [(3.95, y, .60) for y in (2.0, -1.5, -4.65)]
LAYOUT = (both("hull") + both("prow") + both("slot") + both("deck_b") + both("citadel") + both("flank") + both("stern") + both("fin") + both("belly")
          + [("turret", T(*p)) for p in (TA, TB, TC)] + [("turret", T(*TX) @ Rz(180))] + [q for g in GUNS for q in both("sec", T(*g), Rz(-6))]
          + [q for x, z, r in ENG for q in both("engine", T(x, -16.62, z), Sc(r))]
          + [q for p in ((3.05, 3.15, .62), (3.0, -6.0, .62), (2.2, -14.95 + .8, 1.42), (1.72, .05, ZC + .03)) for q in both("pd", T(*p))]
          + one("cells", T(0, 12.75, .80)) + [("number", T(s * 4.1, .1, .645)) for s in (1, -1)])
EMPTIES = {"Muzzle_0": (0, TA[1] + 4.2, TA[2] + .78), "Muzzle_1": (0, TB[1] + 4.2, TB[2] + .78), "Muzzle_2": (0, TC[1] + 4.2, TC[2] + .78), "Muzzle_3": (-.21, 18.45, -.06), "Muzzle_4": (.21, 18.45, -.06)}
for _i, (_x, _y, _z) in enumerate(GUNS): EMPTIES["Muzzle_%d" % (5 + 2 * _i)] = (-_x - .15, _y + 1.55, _z + .45); EMPTIES["Muzzle_%d" % (6 + 2 * _i)] = (_x + .15, _y + 1.55, _z + .45)
for _i, (_x, _z, _r) in enumerate(ENG): EMPTIES["Engine_%d" % (2 * _i)] = (-_x, -16.62 - 1.9 * _r, _z); EMPTIES["Engine_%d" % (2 * _i + 1)] = (_x, -16.62 - 1.9 * _r, _z)
