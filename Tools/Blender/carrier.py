"""Light carrier: a trident.  Two long flight decks on outriggers reach far ahead of a narrow spine with the island; launch troughs
stand out from their edges like gills; lifts, tubes and hangars are open and lit; no guns."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from capitalkit import *
import parts as P, interceptor

NAME = "Ship_Carrier"; LEN = 42.7; TEX = 4096; HEAT = (-.95, -1.95); SOOT = (-14.5, -19.5); AO_DIST = 1.4; FINE = .24; WEAR = .6
RULES = dict(lod0=(60000, 130000), lod3=1520, overlap=1.0, team=(.08, .24))
HALF = ("bowbay", "spine", "island", "stern")
LIT = ("lift", "nose", "gill", "bowbay", "spine"); LITK = .42
XD, ZD, ML, W = 5.25, .95, 5.6, 1.95                       # deck axis, deck height, module length, half width
R = lambda x0, x1, y0, y1: [(x0, y1), (x1, y1), (x1, y0), (x0, y0)]


# ================================================================== flight deck modules: x across, y from 0 aft to -L, deck at z = 0
def lamps(k, xs, y0, y1, step=.56, mat="amber"):
    n = round((y0 - y1) / step)
    for x in xs:
        for i in range(n):
            with k.at(T(x, y0 - (i + .5) * (y0 - y1) / n, .016)): k.cyl(.034, .012, 12, "dark", lv=1); k.box(.030, .05, .020, .004, mat=mat, lv=1)


def lines(k, L, y0=0.0):
    """Lane markings."""
    if not k.hi: return
    n = round(L / .7)
    for i in range(n):
        with k.at(T(0, y0 - (i + .5) * L / n, .030)): P.stripe(k, .05, .36, "white")
    for s in (-1, 1):
        with k.at(T(s * 1.20, y0 - L / 2, .030)): P.stripe(k, .035, L, "white")
        with k.at(T(s * 1.27, y0 - L / 2, .030)): P.stripe(k, .02, L, "yellow")


def edge(k, L, y0=0.0, team=((0.02, .30), (.52, .78)), inner=True):
    """Coaming with coloured blocks, catwalk outside, brackets below."""
    for s in ((-1, 1) if inner else (1,)):
        for a, b in ((0, 1),):
            k.plate(R(*sorted((s * 1.74, s * W)), y0, y0 - L), -.30, .055, .02, .05, mat="paint2")
        for i in range(6):
            a, b = i / 6, (i + 1) / 6; m = "team" if any(p <= (a + b) / 2 <= q for p, q in team) else "paint"
            k.plate(R(*sorted((s * 1.765, s * (W - .015))), y0 - L * a - .012, y0 - L * b + .012), .04, .105, .016, mat=m, side="paint2", c_lo=False)
        lamps(k, (s * 1.62,), y0, y0 - L, .56, "light" if s < 0 else "amber")
    # catwalk
    k.box(.01, .01, .01, lv=1)
    k.plate(R(W, W + .30, y0 - .05, y0 - L + .05), -.36, -.31, .01, mat="dark")
    if k.hi:
        with k.at(T(W + .15, y0 - L / 2, -.31)): P.grille(k, .26, L - .14, .014, .03)
    k.pipe([(W + .29, y0 - .06, -.17), (W + .29, y0 - L + .06, -.17)], .010, (6, 3), "steel"); k.pipe([(W + .29, y0 - .06, -.24), (W + .29, y0 - L + .06, -.24)], .007, (6, 3), "steel", lv=1)
    for i in range(int(L / .28) + 1):
        with k.at(T(W + .29, y0 - .06 - i * (L - .12) / int(L / .28), -.33)): k.cyl(.009, .165, (6, 3), "steel", lv=1)
    for i in range(int(L / .93)):
        y = y0 - .46 - i * .93
        for s in ((-1, 1) if inner else (1,)): k.hull([(s * x, y + d, z) for d in (-.045, .045) for x, z in ((1.58, -1.0), (1.58, -.3), (1.90, -.3), (1.90, -.42))], "paint2")


def gallery(k, L, y0=0.0, win=True, z1=-.28):
    """Hangar storey below the deck: clad walls with cabins, doors and pipes."""
    sec = lambda y: [(-1.25, y, -1.95), (1.25, y, -1.95), (1.60, y, -1.55), (1.60, y, z1), (-1.60, y, z1), (-1.60, y, -1.55)]
    k.loft([sec(y0), sec(y0 - L)], "dark" if k.hi else "paint2")
    for s in (-1, 1):
        A, B = [(s * 1.60, y0 - .02, -1.52), (s * 1.60, y0 - L + .02, -1.52)], [(s * 1.60, y0 - .02, -.62), (s * 1.60, y0 - L + .02, -.62)]
        with k.at(frame((s * 1.60, y0 - L / 2, -1.07), (0, -s, 0), (s, 0, 0))):
            k.plate(rrect(L - .06, .92, .02), -.02, .06, .015, mat="paint") if not k.hi else None
            if k.hi:
                for a0, b0, a1, b1 in tsplit(L - .06, .92, .55, random.Random(int(L * 100) + s), 2.4):
                    q = [(a0 - L / 2 + .04, b0 - .45), (a1 - L / 2 + .02, b0 - .45), (a1 - L / 2 + .02, b1 - .47), (a0 - L / 2 + .04, b1 - .47)]
                    k.plate(q, -.02, .06 + k.tint.uniform(-.012, .012), .012, mat=k.tint.choice(("paint", "paint", "paint", "paint2")), lv=1)
            if win:
                for x in (-L * .27, L * .22):
                    with k.at(T(x, .16, .068)): winrow(k, L * .36, 2)
                with k.at(T(-.05, -.12, .06)): P.vent(k, .5, .34, .03, lv=1)
                with k.at(T(L * .40, -.12, .06)): P.hatch(k, .34, .4, .024)
                with k.at(T(-L * .40, -.14, .06)): airlock(k)
        for r, z, m in ((.045, -.40, "copper"), (.032, -.50, "dark"), (.026, -.575, "red")): k.pipe([(s * 1.66, y0, z), (s * 1.66, y0 - L, z)], r, (12, 4), m, lv=0 if m == "copper" else 1, collars=True)
        with k.at(frame((s * 1.43, y0 - L / 2, -1.75), (0, -s, 0), (s * .4, 0, -.35))): k.plate(rrect(L - .1, .40, .03), -.02, .04, .012, mat="paint2")
    k.plate(R(-1.1, 1.1, y0 - .1, y0 - L + .1), -2.06, -1.93, .02, .04, mat="paint2")


def surface(k, y0, y1, lane="deck", hole=None):
    """Tiled deck; hole = (x0, x1, y0, y1)."""
    zones = [(-1.72, -1.30, y0, y1, "paint"), (1.30, 1.72, y0, y1, "paint")]
    if hole: a, b, c, d = hole; zones += [(-1.29, 1.29, y0, c, lane), (-1.29, 1.29, d, y1, lane)] + ([(-1.29, a, c, d, "paint2"), (b, 1.29, c, d, "paint2")] if a > -1.25 else [])
    else: zones.append((-1.29, 1.29, y0, y1, lane))
    for a, b, c, d, m in zones:
        if c - d < .05: continue
        deck(k, R(a, b, c, d), 0, .40 if m == "paint" else .55, m, "paint2", .22, detail=.35 if m == "paint" else 0, th=(.010, .022))


def track(k, y0, y1):
    """Catapult: slot with rails and a lit guide."""
    if not k.hi: return
    for x in (-.52, .52):
        with k.at(T(x, (y0 + y1) / 2, .012)):
            k.box(.22, y0 - y1, .016, .004, mat="steel", lv=1); k.box(.12, y0 - y1 - .04, .019, 0, mat="black", lv=1); k.box(.028, y0 - y1 - .1, .024, .003, mat="arc", lv=1)
        n = int((y0 - y1) / .35)
        for i in range(n):
            with k.at(T(x, y0 - (i + .5) * (y0 - y1) / n, .014)): k.box(.30, .05, .018, .004, mat="paint2", lv=1)


def run(k):
    """Module with a catapult."""
    k.plate(R(-1.74, 1.74, 0, -ML), -.30, 0, .0, .04, mat="paint2")
    surface(k, 0, -ML); lines(k, ML); track(k, -.3, -ML + .3); edge(k, ML); gallery(k, ML)
    # blast deflector, raised
    for x in (-.52, .52):
        with k.at(T(x, -ML + .55, .02), Rx(38)):
            k.box(.86, .74, .05, .012, .0, mat="paint"); k.box(.74, .60, .062, .006, mat="yellow", lv=1); k.box(.62, .48, .066, .004, mat="paint2", lv=1)
        for s in (-1, 1): strut(k, (x + s * .30, -ML + .42, .02), (x + s * .30, -ML + .72, .24), .03)
    for s in (-1, 1):
        with k.at(T(s * 1.50, -1.4, .02)): P.hatch(k, .30, .42, .024)
        with k.at(T(s * 1.50, -3.6, .02)): P.vent(k, .28, .6, .03)


def lift(k):
    """Module with an open lift: lit hangar below."""
    h = (-1.16, 1.16, -1.0, -4.6); z = -1.10
    for p in (R(-1.74, 1.74, 0, h[2]), R(-1.74, 1.74, h[3], -ML), R(-1.74, h[0], h[2], h[3]), R(h[1], 1.74, h[2], h[3])): k.plate(p, -.30, 0, 0, 0, mat="paint2")
    surface(k, 0, -ML, hole=h); edge(k, ML, team=((.0, .16), (.84, 1.0)))
    for y0, y1 in ((0, h[2] + .02), (h[3] - .02, -ML)): 
        with k.at(Matrix()): lines(k, y0 - y1, y0)
    # shaft
    a, b, c, d = h
    for x, s in ((a, -1), (b, 1)): k.plate(R(*sorted((x, x + s * .30)), c + .2, d - .2), -1.30, -.02, 0, mat="paint")
    k.plate(R(a - .1, b + .1, c + .30, c), -1.30, -.02, 0, mat="paint"); k.plate(R(a - .1, b + .1, d, d - .30), -1.30, -.02, 0, mat="paint")
    k.plate(R(a - .1, b + .1, c + .1, d - .1), z - .16, z, 0, mat="paint2")
    deck(k, R(a + .05, b - .05, c - .05, d + .05), z, .5, "paint2", "paint", .3, detail=0, th=(.012, .020))
    for s, x in ((1, a), (-1, b)):                                              # ribs, lamps and ledges on the walls
        for i in range(6):
            y = c - .22 - i * (c - d - .44) / 5; k.plate(R(*sorted((x, x + s * .07)), y + .05, y - .05), z, -.04, .01, mat="paint2")
        for i in range(5):
            y = c - .22 - (i + .5) * (c - d - .44) / 5
            with k.at(frame((x + s * .004, y, -.34), (0, 1, 0), (s, 0, 0))): k.box(.44, .055, .025, .004, mat="warm", lv=1); k.box(.50, .10, .012, .003, mat="dark", lv=1)
            with k.at(frame((x + s * .004, y, -.72), (0, 1, 0), (s, 0, 0))): (P.vent(k, .36, .30, .02, lv=1) if i % 2 else P.hatch(k, .34, .36, .02))
    for y, s in ((c, -1), (d, 1)):
        with k.at(frame((0, y + s * .004, -.34), (1, 0, 0), (0, s, 0))): k.box(1.7, .055, .025, .004, mat="warm", lv=1); k.box(1.8, .10, .012, .003, mat="dark", lv=1)
        with k.at(frame((0, y + s * .004, -.74), (1, 0, 0), (0, s, 0))): k.box(1.3, .44, .02, .006, mat="dark", lv=1); [None for _ in ()]
    if k.hi:
        with k.at(T(0, (c + d) / 2, z + .022)):
            for s in (-1, 1):
                with k.at(T(s * .98, 0, 0)): P.stripe(k, .05, 3.3, "yellow")
            P.stripe(k, .04, 3.2, "white")
        for p, q in (((a - .10, 0, 0), (0, 0, 0)),): pass
        for y, s in ((c + .09, 1), (d - .09, -1)):
            with k.at(T(0, y, .026)): P.hazard(k, 2.5, .13)
        for x in (a - .075, b + .075):
            with k.at(T(x, (c + d) / 2, .026), Rz(90)): P.hazard(k, 3.6, .11)
    for x in (a, b):
        for y in (c, d):
            with k.at(T(x + (.08 if x < 0 else -.08), y + (-.08 if y == c else .08), z)): k.cyl(.05, -z + .12, (12, 6), "yellow", c=.01)
    # gallery beside the shaft
    for s in (-1, 1):
        k.plate(R(*sorted((s * 1.40, s * 1.60)), 0, -ML), -1.95, -.28, 0, .1, mat="paint2")
        with k.at(frame((s * 1.60, -ML / 2, -1.07), (0, -s, 0), (s, 0, 0))):
            k.plate(rrect(ML - .06, .92, .02), -.02, .05, .015, mat="paint", side="paint2")
            for x in (-1.7, 0, 1.7):
                k.plate([(q + x, r) for q, r in rrect(1.30, .62, .10)], .03, .09, .015, mat="paint2"); k.plate([(q + x, r) for q, r in rrect(1.16, .48, .06)], .06, .10, .008, mat="black", lv=1)
                if k.hi:
                    for j in range(7):
                        with k.at(T(x, -.20 + j * .066, .09)): k.box(1.10, .038, .016, .004, mat="paint2" if j % 3 else "warm", lv=1)
        k.pipe([(s * 1.66, 0, -.42), (s * 1.66, -ML, -.42)], .045, (12, 4), "copper", collars=True); k.pipe([(s * 1.66, 0, -.52), (s * 1.66, -ML, -.52)], .03, (12, 4), "red", lv=1, collars=True)
    k.plate(R(-1.60, 1.60, 0, -ML), -2.0, -1.26, 0, .25, mat="paint2")


def park(k):
    """Module with parking places, fuel posts and a crane."""
    k.plate(R(-1.74, 1.74, 0, -ML), -.30, 0, .0, .04, mat="paint2")
    surface(k, 0, -ML); edge(k, ML, team=((.0, .16), (.34, .50), (.84, 1.0))); gallery(k, ML)
    if k.hi:
        for y in (-1.5, -4.15):
            with k.at(T(-.1, y, .031), Rz(-28)):
                for s in (-1, 1):
                    with k.at(T(s * .55, 0, 0)): P.stripe(k, .045, 2.2, "yellow")
                P.stripe(k, .035, 2.4, "white")
                with k.at(T(0, 1.25, 0)): P.stripe(k, 1.15, .045, "yellow")
        for s in (-1, 1):
            with k.at(T(s * 1.27, -ML / 2, .030)): P.stripe(k, .03, ML, "white")
    for i, y in enumerate((-.25, -2.85, -5.3)):
        with k.at(T(1.50, y, .02)):
            k.box(.26, .32, .30, .03, mat="yellow", side="yellow"); k.box(.20, .33, .16, .004, mat="black", lv=1); k.box(.28, .34, .05, .01, mat="paint2", lv=1)
            with k.at(T(0, 0, .30)): P.vent(k, .18, .22, .025, lv=1)
            with k.at(T(-.13, 0, .18), Ry(-90)): P.hatch(k, .14, .18, .014, "yellow"); 
            with k.at(T(.0, -.165, .22), Rx(90)): P.lamp(k, .014, "amber")
            k.pipe([(-.10, .05, .20), (-.24, .05, .24), (-.34, .10, .03), (-.6, .3, .03)], .022, (8, 4), "red", collars=False)
    with k.at(T(1.52, -4.2, .02)):                                               # ordnance rack
        k.box(.30, .9, .06, .01, mat="paint2")
        for i in range(3):
            for j in range(2):
                with k.at(T(-.09 + i * .09, -.42 + j * .44, .10), Rx(-90)): k.lathe([(.035, 0), (.035, .30), (.02, .37), (.002, .40)], (12, 5), ["white", "white", "red"])
    # crane at the outer edge
    with k.at(T(1.55, -1.55, .02)):
        k.cyl(.17, .10, (24, 10), "paint2", c=.02); k.cyl(.11, .62, (20, 8), "yellow", c=.02); P.bolt_ring(k, .145, 10, .012, z=.10)
        for z in (.2, .4):
            with k.at(T(0, 0, z)): k.cyl(.122, .03, 20, "steel", c=.006, lv=1)
        k.pipe([(.12, .05, .08), (.14, .05, .3), (.14, .05, .58)], .014, (8, 3), "dark", lv=1)
        with k.at(T(0, 0, .60), Rz(62)): k.box(.24, .34, .20, .03, mat="yellow"); k.box(.26, .20, .12, .005, mat="black", lv=1); k.box(.20, .28, .22, .01, mat="paint2", lv=1); truss(k, (0, .1, .10), (0, 1.45, .36), .12, .012, 9, "steel", None); k.pipe([(0, 1.42, .30), (0, 1.42, -.05)], .008, (6, 3), "dark", lv=1)


def nose(k):
    """Front of a flight deck: the deck ends above an open launch tube whose floor runs on to the tip.  y from 0 aft to -4.2."""
    L = 4.2; e = -1.75
    top = [(-1.40, e), (1.40, e), (1.74, e - .9), (1.74, -L), (-1.74, -L), (-1.74, e - .9)]
    k.plate(top, -.30, 0, 0, .04, mat="paint2"); deck(k, inset(ccw(top), .04), 0, .5, "deck", "paint2", .25, detail=0, th=(.010, .022)); lines(k, L + e - .1, e - .1); track(k, e - .2, -L)
    k.plate([(-1.40, e + .02), (1.40, e + .02), (1.40, e - .30), (-1.40, e - .30)], -.34, .07, .03, .04, mat="team", side="team")
    if k.hi:
        with k.at(T(0, e - .42, .028)): P.hazard(k, 2.6, .12)
    # side walls that run forward as armoured prongs
    for s in (-1, 1):
        A = lambda y, x0, x1, z0, z1: [(s * x0, y, z0), (s * x1, y, z0 + .12), (s * x1, y, z1 - .14), (s * (x1 - .16), y, z1), (s * x0, y, z1)]
        k.loft([A(-L, 1.24, 1.95, -1.95, .06), A(-2.4, 1.24, 1.95, -1.95, .06), A(-1.2, 1.20, 1.78, -1.80, -.18), A(-.15, 1.12, 1.44, -1.62, -.62), A(.0, 1.12, 1.36, -1.52, -.74)], "paint2")
        k.hull([(s * x, y, z) for x, y, z in ((1.86, -2.5, .09), (1.86, -L + .03, .09), (1.34, -2.5, .09), (1.34, -L + .03, .09), (1.70, -1.25, -.12), (1.26, -1.25, -.12), (1.86, -2.5, .02), (1.34, -L + .03, .02), (1.26, -1.25, -.2), (1.70, -1.25, -.2), (1.86, -L + .03, .02))], "team")
        k.hull([(s * x, y, z) for x, y, z in ((1.68, -1.12, -.14), (1.36, -1.12, -.14), (1.38, -.20, -.55), (1.16, -.20, -.55), (1.68, -1.12, -.22), (1.36, -1.12, -.22), (1.38, -.20, -.63), (1.16, -.20, -.63))], "paint")
        for y0, y1, w0, w1, m in ((-4.15, -2.55, 1.95, 1.95, "paint"), (-2.42, -1.30, 1.95, 1.80, "team"), (-1.18, -.22, 1.77, 1.46, "paint")):
            zt = lambda y: -.20 if y < -2.4 else -.20 - .55 * (y + 2.4) / 2.3
            k.hull([(s * (w + o), y, z) for o in (-.02, .06) for y, w in ((y0, w0), (y1, w1)) for z in (-1.62 + .1 * (y > -2), zt(y))], m)
        with k.at(frame((s * 2.015, -3.35, -.9), (0, -s, 0), (s, 0, 0))): winrow(k, 1.3, 3)
        with k.at(frame((s * 1.24, -2.9, -1.0), (0, s, 0), (-s, 0, 0))):                       # inside of the tube
            for i in range(5):
                with k.at(T(-1.1 + i * .55, 0, 0)): k.box(.10, 1.2, .07, .012, mat="paint2"); 
            for i in range(4):
                with k.at(T(-.83 + i * .55, .25, 0)): k.box(.36, .06, .03, .004, mat="warm", lv=1)
                with k.at(T(-.83 + i * .55, -.12, 0)): P.vent(k, .34, .4, .02, lv=1)
        for y0, y1, x0, x1 in ((-2.32, -1.72, 1.24, 1.215), (-1.66, -1.02, 1.215, 1.19), (-.96, -.34, 1.18, 1.135)):          # plates on the inside of the prongs
            zt = lambda y: -.32 if y < -2 else -.32 - .46 * (y + 2.0) / 1.9
            k.hull([(s * (x - o), y, z) for o in (-.02, .035) for y, x in ((y0, x0), (y1, x1)) for z in (-1.52, zt(y))], "paint" if y0 > -2 else "paint2")
            with k.at(frame((s * (x0 - .035), (y0 + y1) / 2, -1.12), (0, s, 0), (-s, 0, 0))): (P.vent(k, .34, .30, .02, lv=1) if y0 < -1.7 or y0 > -1 else P.hatch(k, .30, .34, .02))
        with k.at(T(s * 1.24, .0, -1.1), Rx(-90)): k.box(.12, .5, .03, .006, mat="light", lv=1)
        lamps(k, (s * 1.62,), e - 1.0, -L, .5, "light" if s < 0 else "amber")
    # floor of the tube
    f = [(-1.24, -L), (1.24, -L), (1.20, -1.2), (1.10, -.12), (.80, .10), (-.80, .10), (-1.10, -.12), (-1.20, -1.2)]
    k.plate(f, -1.86, -1.60, .02, .12, mat="paint2"); deck(k, inset(ccw(f), .06), -1.60, .5, "paint2", "paint", .2, detail=0, th=(.012, .02))
    with k.at(T(0, 0, -1.60 + .01)): track(k, -.1, -L + .1)
    if k.hi:
        for i in range(5):
            for s in (-1, 1):
                with k.at(T(s * .13, -.35 - i * .34, -1.572), Rz(-s * 42)): P.stripe(k, .30, .055, "yellow")
    k.plate(R(-1.24, 1.24, -L + .35, -L), -1.6, -.3, 0, mat="paint2")
    with k.at(frame((0, -L + .355, -.95), (-1, 0, 0), (0, 1, 0))): k.box(2.1, 1.0, .04, .01, mat="paint"); k.box(1.9, .8, .05, .01, mat="dark", lv=1); k.box(1.6, .07, .07, .004, mat="warm", lv=1)
    k.plate([(-1.5, -L), (1.5, -L), (1.5, -1.6), (.9, -.6), (-.9, -.6), (-1.5, -1.6)], -2.06, -1.84, .02, .10, mat="paint2")


def tail(k):
    """Rear end of a flight deck: round-down with arrester wires, engine block below.  y from 0 aft to -6.2."""
    L = 6.2
    k.plate(R(-1.74, 1.74, 0, -L + .9), -.30, 0, 0, .04, mat="paint2"); surface(k, 0, -L + .9); edge(k, L - .9, team=((.16, .34), (.66, 1.0)))
    lines(k, L - .9)
    for i in range(4):
        y = -2.2 - i * .75; k.pipe([(-1.42, y, .05), (1.42, y, .05)], .014, (8, 3), "steel", lv=1)
        for s in (-1, 1):
            with k.at(T(s * 1.48, y, .02)): k.box(.20, .26, .10, .02, mat="yellow"); k.cyl(.06, .13, 14, "dark", c=.01, lv=1)
    # round-down
    q = [(0, 0), (-.35, -.05), (-.70, -.22), (-.92, -.50)]
    for (a, za), (b, zb), m in zip(q[:-1], q[1:], ("team", "white", "team")):
        ya, yb = -L + .9 + a, -L + .9 + b; k.loft([[(-1.95, ya, za - .24), (1.95, ya, za - .24), (1.95, ya, za + .02), (-1.95, ya, za + .02)], [(-1.95, yb, zb - .22), (1.95, yb, zb - .22), (1.95, yb, zb + .02), (-1.95, yb, zb + .02)]], m)
    for x in range(9):
        with k.at(T((x - 4) * .42, -L + .74, .022)): P.lamp(k, .03, "light" if x % 2 else "amber")
    gallery(k, 3.6)
    # engine block
    sec = lambda y, w, z0, z1: [(-w + .3, y, z0), (w - .3, y, z0), (w, y, z0 + .3), (w, y, z1), (-w, y, z1), (-w, y, z0 + .3)]
    A, B, C = sec(-3.6, 1.62, -2.0, -.28), sec(-4.1, 1.90, -2.25, -.30), sec(-L + .75, 1.84, -2.15, -.42)
    k.loft([A, B, C], "dark" if k.hi else "paint2")
    for s in (-1, 1):
        for y0, y1, m in ((-4.15, -4.75, "team"), (-4.82, -5.40, "paint")): 
            k.hull([(s * (1.88 + o), y, z) for o in (-.02, .09) for y in (y0, y1) for z in (-1.85 + o, -.55 - o)], m)
            with k.at(frame((s * 1.97, (y0 + y1) / 2, -1.2), (0, -s, 0), (s, 0, 0))): P.vent(k, .4, .7, .03, lv=1)
        # approach light arm
        with k.at(T(s * 2.05, -4.6, -.05)):
            k.box(.24, .5, .12, .02, mat="paint2")
            for i in range(4):
                with k.at(T(0, -.18 + i * .12, .12)): P.lamp(k, .026, ("red", "amber", "light", "light")[i])
    with k.at(T(0, -L + .74, -1.3), Rx(90)): P.greebles(k, 3.4, 1.5, .12, .05, lo_min=.04)


GA, GD = -28, 1.50                                          # angle of the troughs, distance of their centre from the deck edge
EDGE = lambda y, dx=0.0: (lambda p: (p.x, p.y))(Rz(-GA) @ Vector((-GD + dx, y, 0)))          # point of the deck edge in trough coordinates


def gill(k):
    """Open launch trough: muzzle at +Y, hood over the rear, floor at z = 0, 3.4 long, 1.8 wide; a wedge joins it to the deck."""
    r = -1.42
    fl = [(-.74, r), (.74, r), (.74, 1.7), (.5, 1.98), (-.5, 1.98), (-.74, 1.7)]
    k.plate(fl, -.22, 0, .02, .08, mat="paint2"); deck(k, inset(ccw(fl), .05), 0, .4, "deck", "paint", .12, detail=0, th=(.012, .020))
    with k.at(T(0, 0, .008)):
        if k.hi:
            for x in (-.20, .20):
                with k.at(T(x, .25, .0)): k.box(.14, 3.2, .022, .004, mat="steel", lv=1); k.box(.07, 3.1, .025, 0, mat="black", lv=1); k.box(.022, 3.0, .028, .003, mat="arc", lv=1)
            for i in range(4):
                for s in (-1, 1):
                    with k.at(T(s * .12, 1.68 - i * .30, .026), Rz(-s * 42)): P.stripe(k, .27, .05, "yellow")
    for s in (-1, 1):
        P1 = lambda y, h: [(s * .72, y, -.16), (s * .92, y, -.10), (s * .96, y, h * .5), (s * .88, y, h), (s * .72, y, h)]
        k.loft([P1(r, .92), P1(.1, .92), P1(.55, .50), P1(1.55, .40), P1(1.80, .14)], "paint2")
        k.hull([(s * x, y, z) for y, h in ((r + .05, .92), (.06, .92)) for x, z in ((.965, .12), (.965, h * .52), (.90, h - .04), (1.02, .14), (1.02, h * .52), (.955, h))], "paint")
        k.hull([(s * x, y, h + d) for d in (-.01, .05) for y, h in ((.62, .50), (1.50, .405)) for x in (.735, .87)], "team")
        k.hull([(s * (.955 + o), y, z) for o in (-.02, .06) for y, h in ((.16, .80), (.60, .40), (1.5, .31)) for z in (-.04, h)], "paint")
        k.hull([(s * (.72 - o), y, z) for o in (-.02, .03) for y, h in ((.66, .40), (1.5, .31)) for z in (.08, h)], "paint")
        for i in range(5):
            with k.at(T(s * .80, .72 + i * .19, .515 - i * .019)): k.box(.04, .07, .03, .004, mat="light" if i % 2 == 0 else "amber", lv=1)
        with k.at(frame((s * .72, -.6, .42), (0, s, 0), (-s, 0, 0))):
            for i in range(3):
                with k.at(T(-.45 + i * .50, .22, 0)): k.box(.34, .05, .03, .004, mat="warm", lv=1)
                with k.at(T(-.45 + i * .50, -.08, 0)): P.vent(k, .30, .3, .02, lv=1)
                with k.at(T(-.20 + i * .50, .05, 0)): k.box(.07, .74, .05, .01, mat="paint2")
        with k.at(frame((s * 1.02, .85, .14), (0, -s, 0), (s, 0, 0))): P.vent(k, .5, .20, .03, lv=1)
    H = lambda y, z: [(-.92, y, z - .12), (-.60, y, z + .10), (.60, y, z + .10), (.92, y, z - .12), (.60, y, z - .02), (-.60, y, z - .02)]
    k.loft([H(r - .02, .92), H(-.15, .92)], "paint2")
    k.plate([(-.56, r + .05), (.56, r + .05), (.56, -.62), (-.56, -.62)], 1.0, 1.075, .018, mat="team", side="paint2"); k.plate([(-.56, -.56), (.56, -.56), (.56, -.20), (-.56, -.20)], 1.0, 1.06, .018, mat="paint", side="paint2")
    with k.at(T(0, -1.0, 1.075)): P.vent(k, .6, .4, .035)
    with k.at(T(0, -.38, 1.06)): P.hatch(k, .34, .26, .022)
    for s in (-1, 1):
        for y in (-1.2, -.75, -.3):
            with k.at(T(s * .76, y, .925), Ry(s * 34)): k.box(.24, .10, .05, .012, mat="paint")
    for s in (-1, 1):
        with k.at(T(s * .80, r + .07, .70)): k.box(.24, .22, .26, .03, mat="paint2")
    if k.hi:
        with k.at(T(0, -.16, .97), Rx(-90)): P.hazard(k, 1.1, .08)
    k.plate(R(-.90, .90, r + .16, r - .04), -.1, .92, 0, mat="paint2")
    with k.at(frame((0, r + .165, .42), (-1, 0, 0), (0, 1, 0))): k.box(1.2, .7, .03, .01, mat="paint"); k.box(.9, .05, .05, .004, mat="warm", lv=1)
    # wedge between trough and deck
    w = ccw([(-.93, .55), (-.93, r), (.93, r), EDGE(-1.95, -.04), EDGE(1.25, -.04)]); k.plate(w, -.52, .50, .04, .10, mat="paint2")
    t = inset(w, .06); k.plate(t, .48, .56, .02, mat="paint", side="paint2")
    if k.hi:
        for q in tile_poly(inset(t, .03), .22, random.Random(9)): k.plate(inset(ccw(q), .008), .54, .56 + k.tint.uniform(.004, .02), .006, mat=k.tint.choice(("paint", "paint", "paint2")), lv=1)
    c = EDGE(-1.0, .32)
    with k.at(T(*c, .57), Rz(-GA)): P.vent(k, .26, .5, .04)
    c = EDGE(.2, .30)
    with k.at(T(*c, .57), Rz(-GA)): P.hatch(k, .30, .34, .024)
    k.hull([(x, y, z) for x, y in w for z in (-.3,)] + [(x * .5 + EDGE(-.3)[0] * .5, y * .5 + EDGE(-.3)[1] * .5, -1.3) for x, y in w], "paint2")
    k.hull([(s * x, y, z) for s in (-1, 1) for x, y, z in ((.5, -1.3, -.2), (.5, 1.0, -.2), (.3, -1.2, -.62), (.3, -.2, -.5))], "paint2")


# ================================================================== spine
HULL = hull_of(((11.0, 1.55, .62, 2.05, .05, -.85, 1.35, -1.45), (8.0, 1.62, .82, 2.20, .14, -1.05, 1.5, -1.85), (3.0, 1.70, .95, 2.35, .20, -1.25, 1.7, -2.25), (-8.0, 1.75, 1.0, 2.42, .20, -1.35, 1.75, -2.5),
                (-15.0, 1.75, 1.0, 2.45, .20, -1.35, 1.75, -2.5), (-18.4, 1.62, .78, 2.25, .10, -1.15, 1.55, -2.1)))


def hull(k):
    HULL.half(k); y0, y1 = 10.9, -18.3
    plating(k, HULL, 0, y0, y1, .45, ("paint2", "paint2", "paint")); plating(k, HULL, 1, y0, y1, .3, ("paint2", "dark")); plating(k, HULL, 2, y0, y1, .3, ("paint2", "dark"))
    plating(k, HULL, 3, y0, y1, .8, ("paint2", "paint2", "paint")); plating(k, HULL, 4, y0, y1, 1.4)
    for a, b, m in ((10.7, 7.4, "team"), (7.1, 3.2, "paint"), (2.9, -1.4, "paint"), (-1.7, -4.6, "team"), (-4.9, -9.4, "paint"), (-9.7, -13.6, "paint"), (-13.9, -17.9, "team")):
        belt(k, HULL, 1, .06, .92, a, b, .14, m, .12, tile=.4, parts=((.5, .22, lambda q: P.hatch(q, .34, .26, .026)), (.5, .6, lambda q: P.vent(q, .8, .22, .034, lv=1))))
        belt(k, HULL, 2, .03, .60, a - .2, b + .1, .16, "paint" if m == "team" else "paint2" if a == 2.9 else "paint", 0, tile=.6, parts=((.45, .5, lambda q: winrow(q, 2.2, 3)), (.5, .1, airlock)))
        with k.at(on(HULL, 2, .80, (a + b) / 2, .02)): winrow(k, (a - b) * .8, 2)
        belt(k, HULL, 3, .10, .90, a - .1, b, .12, "paint2" if m == "paint" else "paint", 0, tile=1.2, bolts=False); belt(k, HULL, 4, 0, .86, a, b, .12, "paint2", 0, tile=1.6, bolts=False)
    for y in (7.25, 3.05, -1.55, -4.75, -9.55, -13.75):
        with k.at(on(HULL, 1, .5, y)): P.greebles(k, .24, .8, .14, .02, lo_min=.02)
        with k.at(on(HULL, 0, .93, y, .02)): P.lamp(k, .022, "amber")


def bowbay(k):
    """Central launch bay between the prongs: lit hangar with an open apron.  Whole width, y 10.9 to 16.4."""
    fl = sym([(1.70, 10.7), (1.70, 14.9), (1.35, 16.0), (.9, 16.4)])
    k.plate(fl, -.95, -.62, .03, .12, mat="paint2"); deck(k, inset(ccw(fl), .06), -.62, .5, "paint2", "paint", .2, detail=0, th=(.012, .022))
    k.plate(sym([(1.3, 10.7), (1.3, 14.6), (.8, 15.8)]), -1.35, -.9, .05, .2, mat="paint2")
    with k.at(T(0, 0, -.612)): track(k, 16.1, 11.0)
    if k.hi:
        for i in range(6):
            for s in (-1, 1):
                with k.at(T(s * .13, 16.0 - i * .34, -.586), Rz(-s * 42)): P.stripe(k, .30, .055, "yellow")
        for s in (-1, 1):
            with k.at(T(s * 1.32, 13.4, -.588)): P.stripe(k, .045, 4.6, "white")
    for s in (-1, 1):
        w = lambda y, h, x: [(s * (x - .28), y, -.72), (s * (x + .08), y, -.72), (s * (x + .08), y, h - .18), (s * (x - .08), y, h), (s * (x - .28), y, h)]
        k.loft([w(10.8, .66, 1.92), w(13.0, .66, 1.86), w(13.7, .0, 1.80), w(14.9, -.18, 1.76), w(15.5, -.45, 1.55)], "paint2")
        k.hull([(s * x, y, z) for y in (10.95, 12.9) for x, z in ((1.99, -.55), (1.99, .44), (1.82, .64), (2.06, -.52), (2.06, .46), (1.86, .72), (1.62, .72), (1.62, .60))], "team")
        k.hull([(s * x, y, h + d) for d in (-.02, .05) for y, h in ((13.78, .0), (14.85, -.17)) for x in (1.52, 1.72)], "team"); k.hull([(s * (1.86 + o), y, z) for o in (-.03, .06) for y in (13.75, 14.85) for z in (-.62, -.22)], "paint")
        with k.at(frame((s * 1.60, 12.1, -.02), (0, s, 0), (-s, 0, 0))):
            for i in range(5):
                with k.at(T(-1.0 + i * .5, 0, 0)): k.box(.09, 1.1, .06, .012, mat="paint2")
                if i < 4:
                    with k.at(T(-.75 + i * .5, .28, 0)): k.box(.34, .06, .03, .004, mat="warm", lv=1)
                    with k.at(T(-.75 + i * .5, -.12, 0)): (P.hatch(k, .32, .5, .024) if i % 2 else P.vent(k, .32, .42, .024, lv=1))
        for i in range(8):
            with k.at(T(s * 1.40, 15.2 - i * .5, -.60)): P.lamp(k, .024, "light" if s < 0 else "amber")
        with k.at(T(s * 1.62, 14.3, -.10)): railing(k, [(0, -.5, 0), (0, .5, 0)], .12)
    roof = sym([(1.66, 10.7), (1.66, 12.2), (1.30, 12.9)])
    k.plate(roof, .58, .80, .03, .04, mat="paint2"); deck(k, inset(ccw(roof), .05), .80, .4, "paint", "paint2", .2, th=(.02, .032))
    if k.hi:
        with k.at(T(0, 12.905, .69), Rx(-90)): P.hazard(k, 2.4, .10)
    with k.at(T(0, 12.88, .58), Rx(180)): k.box(2.2, .06, .03, .004, mat="warm", lv=1)
    k.plate([(-1.62, 10.7), (1.62, 10.7), (1.62, 10.95), (-1.62, 10.95)], -.62, .6, 0, mat="paint2")
    with k.at(frame((0, 10.955, 0), (-1, 0, 0), (0, 1, 0))):
        for s in (-1, 1):
            with k.at(T(s * .74, -.04, 0)): k.box(1.36, 1.0, .05, .012, mat="paint"); k.box(1.1, .06, .07, .004, mat="warm", lv=1); k.box(.9, .3, .06, .01, mat="yellow", lv=1)
    with k.at(T(0, 11.6, .83)): P.radar_bar(k, .7)
    for s in (-1, 1):
        with k.at(T(s * 1.1, 11.2, .83)): P.dome(k, .16)


def skylight(k, w, l):
    """Glazed hangar roof, light coming up from below."""
    k.box(w, l, .12, .025, mat="paint2"); 
    if not k.hi: k.box(w - .16, l - .16, .15, 0, mat="black", lv=-1); return
    k.box(w - .16, l - .16, .125, 0, mat="black", lv=1); nx, ny = max(1, round(w / .25)), max(1, round(l / .19)); a, b = (w - .2) / nx, (l - .2) / ny
    for i in range(nx):
        for j in range(ny):
            with k.at(T(-w / 2 + .1 + a * (i + .5), -l / 2 + .1 + b * (j + .5), .12)): k.box(a - .05, b - .05, .012, .003, mat="pane" if k.tint.random() < .93 else "glass", lv=1)
    for i in range(nx + 1):
        with k.at(T(-w / 2 + .1 + a * i, 0, .12)): k.box(.03, l - .14, .035, .006, mat="paint2", lv=1)
    for j in range(ny + 1):
        with k.at(T(0, -l / 2 + .1 + b * j, .12)): k.box(w - .14, .024, .028, .005, mat="paint2", lv=1)


def spine(k):
    """Hangar roof on the spine, y 10.6 to -4.6 (whole width)."""
    b = sym([(1.05, 10.4), (1.32, 10.0), (1.36, -4.4), (1.05, -4.8)])
    k.loft([ring3(b, .60), ring3(inset(ccw(b), .10), 1.36)], "dark" if k.hi else "paint2"); facets(k, ring3(b, .60), ring3(inset(ccw(b), .10), 1.36), .05, .02, 1.3, "paint", .2, detail=plate_detail)
    q = inset(ccw(b), .08); k.plate(q, 1.34, 1.42, .02, mat="paint2")
    y = 9.9
    for i in range(3):
        for kind, l in (("sky", 2.2), ("door", 2.5)):
            c = y - l / 2
            if kind == "sky":
                with k.at(T(0, c, 1.42)): skylight(k, 1.75, l - .16)
                for s in (-1, 1):
                    with k.at(T(s * 1.04, c, 1.42)): P.vent(k, .20, l * .8, .06)
            else:
                m = "team" if i == 1 else "paint"
                for s in (-1, 1):
                    p = [(s * .02, c - l / 2 + .05), (s * 1.12, c - l / 2 + .05), (s * 1.12, c + l / 2 - .05), (s * .02, c + l / 2 - .05)]; k.plate(p, 1.40, 1.52, .03, mat=m, side="paint2")
                    if k.hi:
                        for t in tile_poly(inset(ccw(p), .05), .3, random.Random(i * 7 + s)): k.plate(inset(ccw(t), .008), 1.5, 1.52 + k.tint.uniform(.006, .02), .006, mat=m, lv=1)
                    for j in range(3):
                        with k.at(T(s * .98, c + (j - 1) * .7, 1.53)): k.box(.22, .30, .06, .012, mat="paint2")
                    with k.at(T(s * .5, c - .2, 1.535)): (P.hatch(k, .4, .5, .03, m) if i != 1 else P.round_hatch(k, .24))
                if k.hi:
                    with k.at(T(0, c, 1.545)): k.box(.10, l - .2, .012, .003, mat="black", lv=1)
                    with k.at(T(0, c, 1.55), Rz(90)): P.hazard(k, l - .3, .07)
            y -= l
    for s in (-1, 1):
        for x, r, m in ((1.50, .05, "copper"), (1.60, .034, "dark")): k.pipe([(s * x, 9.8, .84), (s * x, 3.0, 1.06), (s * x, -4.6, 1.08)], r, (12, 5), m, lv=0 if r > .04 else 1, collars=True)


def island(k):
    """Command island of the spine, y -4.8 to -17 (whole width)."""
    b0 = sym([(1.20, -4.9), (1.62, -5.5), (1.66, -12.2), (1.20, -12.8)]); tier(k, b0, .90, 2.15, .45, "paint", "paint2", True, .7, dets=None, rows=1)
    b1 = sym([(.90, -5.7), (1.28, -6.2), (1.30, -10.6), (.95, -11.1)]); tier(k, b1, 2.15, 3.15, .35, "paint", "paint2", True, .7)
    for z in (1.34, 1.72):
        for s in (-1, 1):
            for y in (-7.0, -10.4):
                with k.at(frame((s * 1.70, y, z), (0, 1, 0), (s, 0, 0))): winrow(k, 2.7, 2)
    zt = bridge(k, sym([(.62, -6.1), (1.0, -6.55), (1.04, -8.3), (.72, -8.7)]), 3.15, 1.45)
    # flight control: glazed cabins that look over both decks
    for s in (-1, 1):
        with k.at(T(s * 1.95, -7.2, 0), Rz(-90 * s)):
            k.hull([(x, y, z) for x in (-.55, .55) for y, z in ((-.95, 2.25), (.30, 2.50), (-.95, 3.0), (.42, 2.62))], "paint2")
            bridge(k, [(-.72, -.75), (.72, -.75), (.72, .30), (.42, .62), (-.42, .62), (-.72, .30)], 2.60, .92, True, .96, 2, .055)
        with k.at(T(s * 1.95, -7.0, 3.52)): P.mast(k, .6, .012, 2)
        with k.at(T(s * 1.05, -9.9, 3.18)): P.dish(k, .42)
        with k.at(T(s * .80, -8.45, zt)): P.mast(k, .7, .014, 2)
        with k.at(T(s * 1.45, -11.7, 2.18)): P.dome(k, .24)
        with k.at(T(s * 1.45, -5.95, 2.18)): k.box(.24, .5, .2, .03, mat="paint2")
        with k.at(T(s * .62, -12.0, 2.18)): stack(k, .30, .72)
        with k.at(T(s * 1.45, -9.2, 2.18)): P.tank(k, .10, 1.2, "paint")
    with k.at(T(0, -6.9, zt)): director(k, .26)
    with k.at(T(0, -7.9, zt)): bigmast(k, 2.1)
    # phased array: big slanted panel behind the bridge
    k.hull([(s * x, y, z) for s in (-1, 1) for x, y, z in ((.62, -8.9, 3.15), (.62, -10.3, 3.15), (.52, -9.1, 4.25), (.52, -9.5, 4.25))], "paint2")
    with k.at(frame((0, -9.96, 3.74), (1, 0, 0), (0, -1.1, -.0 + .8))):
        k.plate(rrect(1.10, 1.15, .10), -.02, .07, .02, mat="team", side="paint2"); k.plate(rrect(.96, 1.0, .08), .05, .085, .01, mat="dark")
        if k.hi:
            for i in range(9):
                for j in range(9):
                    with k.at(T((i - 4) * .10, (j - 4) * .105, .083)): k.box(.075, .08, .012, .004, mat="steel" if (i + j) % 7 else "copper", lv=1)
    with k.at(T(0, -10.75, 3.18)): P.greebles(k, 1.5, .5, .16, .03, lo_min=.02)
    # machinery deck behind the island
    with k.at(T(0, -14.4, .98)): P.greebles(k, 2.5, 2.4, .30, .07, lo_min=.04)
    for s in (-1, 1):
        with k.at(T(s * .55, -14.4, 1.05)): P.tank(k, .30, 2.3, "paint", 4)
        k.pipe([(s * 1.45, -12.7, 1.1), (s * 1.45, -13.2, 1.3), (s * 1.45, -16.0, 1.3), (s * 1.45, -17.4, .95)], .08, (16, 6), "copper", collars=True)
        with k.at(T(s * .9, -16.6, .93)): k.box(1.3, 1.1, .22, .04, mat="team", side="paint2")
        with k.at(T(s * .9, -16.6, 1.15)): P.vent(k, .9, .7, .05)
    k.plate(R(-1.7, 1.7, -17.3, -18.35), .4, .95, .05, mat="paint2")


def stern(k):
    """Engine face of the spine (whole width)."""
    A = [(-1.9, -18.2, -2.1), (1.9, -18.2, -2.1), (2.45, -18.2, -1.4), (2.45, -18.2, .35), (1.8, -18.2, .95), (-1.8, -18.2, .95), (-2.45, -18.2, .35), (-2.45, -18.2, -1.4)]
    B = [(x * .96, -18.9, z * .96) for x, _, z in A]; A2 = [(x, -17.6, z) for x, _, z in A]
    k.loft([A2, A, B], "dark" if k.hi else "paint2"); facets(k, A2, A, .08, .03, 1.2, "paint", .2, want=lambda n, m: abs(n.y) < .5)
    with k.at(T(0, -18.9, -.55), Rx(90)): P.greebles(k, 4.0, 2.4, .12, .06, lo_min=.05)


def tie(k):
    """Outrigger between spine and flight deck (right side), x 2.1 to 3.7."""
    pr = [(-.55, -1.05), (.55, -1.05), (.75, -.75), (.55, -.28), (-.55, -.28), (-.75, -.75)]
    k.loft([[(x, y, z) for y, z in pr] for x in (2.0, 3.75)], "dark" if k.hi else "paint2")
    k.plate([(2.45, -.46), (3.60, -.46), (3.60, .46), (2.45, .46)], -.30, -.20, .02, mat="paint", side="paint2")
    if k.hi:
        for t in tile_poly([(2.48, -.43), (3.57, -.43), (3.57, .43), (2.48, .43)], .2, random.Random(4)): k.plate(inset(ccw(t), .008), -.22, -.19 + k.tint.uniform(0, .014), .006, mat=k.tint.choice(("paint", "paint2")), lv=1)
    with k.at(T(3.0, 0, -.19)): P.hatch(k, .34, .3, .024)
    for s in (-1, 1):
        with k.at(frame((3.0, s * .66, -.5), (1, 0, 0), (0, s, .4))): winrow(k, .8, 1, .9)
        for d, r, m in ((.86, .06, "copper"), (1.02, .042, "dark"), (1.13, .03, "red")): k.pipe([(2.1, s * d, -.62), (2.7, s * d, -.52), (3.7, s * d, -.52)], r, (12, 5), m, lv=0 if d < 1 else 1, collars=True)
        strut(k, (2.3, s * .5, -1.35), (3.65, s * .8, -1.05), .07)


def number(k):
    k.rng.random()
    if k.hi: P.text(k, "CV-3", .62, "white")
    else: k.plate(rrect(1.9, .7, .02), -.02, .006, 0, mat="dark")


def fighter(k): interceptor.mini(k)
def eng(k): engine(k)


PARTS = dict(hull=hull, run=run, lift=lift, park=park, nose=nose, tail=tail, gill=gill, bowbay=bowbay, spine=spine, island=island, stern=stern, tie=tie, fighter=fighter, engine=eng)
Y0 = 21.3 - 4.2                                              # rear end of the nose
D = lambda y: (T(XD, y, ZD),)
GILLS = [(15.1, .30), (9.5, .30), (3.9, .30), (-1.7, .30), (-7.3, .30)]
GX = XD + W + GD
MINI = Sc(.68)
_G = lambda y: T(GX, y, ZD - .62) @ Rz(GA)
LAYOUT = (both("hull") + both("nose", *D(21.3)) + both("run", *D(Y0)) + both("lift", *D(Y0 - ML)) + both("park", *D(Y0 - 2 * ML)) + both("run", *D(Y0 - 3 * ML)) + both("lift", *D(Y0 - 4 * ML)) + both("tail", *D(Y0 - 5 * ML))
          + [q for y, _ in GILLS for q in both("gill", _G(y))] + both("bowbay") + both("spine") + both("island") + both("stern")
          + [q for y in (9.0, 3.0, -3.0, -9.0, -14.0) for q in both("tie", T(0, y, 0))]
          + [q for m in (T(XD, Y0 - ML - 2.75, ZD - .80), T(XD, Y0 - 4 * ML - 2.75, ZD - .80), T(XD - .1, Y0 - 2 * ML - 4.0, ZD + .30) @ Rz(-28), T(XD, Y0 - 3.4, ZD + .30)) for q in both("fighter", m, MINI)]
          + both("engine", T(1.12, -18.85, -.50), Sc(.92)) + both("engine", T(XD - .88, Y0 - 5 * ML - 5.4, ZD - 1.30), Sc(.62)) + both("engine", T(XD + .88, Y0 - 5 * ML - 5.4, ZD - 1.30), Sc(.62)))
EMPTIES = {"Bay_0": (-XD, 21.0, ZD - 1.2), "Bay_1": (XD, 21.0, ZD - 1.2), "Bay_2": tuple(Sc(-1, 1, 1) @ _G(3.9) @ Vector((0, 1.9, .4))), "Bay_3": tuple(_G(3.9) @ Vector((0, 1.9, .4))),
           "Engine_0": (-1.12, -20.6, -.5), "Engine_1": (1.12, -20.6, -.5)}
for _i, _x in enumerate((-XD - .88, -XD + .88, XD - .88, XD + .88)): EMPTIES["Engine_%d" % (2 + _i)] = (_x, Y0 - 5 * ML - 6.58, ZD - 1.30)
