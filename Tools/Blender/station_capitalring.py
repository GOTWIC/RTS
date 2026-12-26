"""Station_CapitalRing: ring, building lots, turret pads and spokes of the capital base, 92 game units in radius, open at 330 degrees."""
from basekit import *

NAME = "Station_CapitalRing"; AO_DIST = 1.2; TEX = 4096; SOLES = False; BOTTOM = .20; CELL_ = 12.0
SPEC = {"paint": ((.180, .190, .200), 0.0, .42, 1.0, .50), "paint2": ((.050, .054, .061), 0.0, .46, .6, .50), "team": ((.240, .240, .240), 0.0, .40, 1.0, .50), "yellow": ((.560, .330, .030), 0.0, .52, .0, .75)}
BUDGET = {1: (100000, 24000, 6500, 2000)}
RC = 36.8; HC = 3.63; SP = 4.40                           # radius, half a segment in degrees, length of a piece of a spoke


def on_ring(fn):
    """Runs a part of station_ring.py with the radius of this ring."""
    def f(k):
        keep = R.RR, R.HALF; R.RR, R.HALF = RC, HC
        try: fn(k)
        finally: R.RR, R.HALF = keep
    return f


def segment(kind):
    base = R.segment("A"); L = lambda r, a: (r * math.sin(math.radians(a)), r * math.cos(math.radians(a)) - RC)

    def fn(k):
        base(k)
        if kind == "B":
            with k.at(T(*L(RC + .46, -1.75), TOP - .02), Rz(1.7)): cabinet(k, .95, .46, .36, "team")
            with k.at(T(*L(RC + .46, 1.6), TOP - .02), Rz(-1.6)): [tank_(k, (i - 1) * .30, i) for i in range(3)]
        if kind == "C":                                    # freight and a small crane
            for i, (a, m) in enumerate(((-2.6, "team"), (-1.7, "yellow"), (-.8, "paint"))):
                with k.at(T(*L(RC + .42, a), TOP + .02), Rz(-a)): box_(k, m)
            with k.at(T(*L(RC + .42, -2.1), TOP + .40), Rz(2)): box_(k, "paint")
            with k.at(T(*L(RC + .40, 1.5), TOP)):
                k.lathe([(.20, 0), (.20, .08), (.11, .12), (.10, 1.0), (.15, 1.04), (.15, 1.12)], (28, 10), ["paint2", "steel", "yellow", "steel", "paint2"])
                with k.at(T(0, 0, 1.08), Rz(70)): k.hull([(x, y, z) for x in (-.06, .06) for y, z in ((-.4, .02), (-.4, .18), (1.5, .06), (1.5, .14))], "yellow"); k.pipe([(0, 1.4, .06), (0, 1.4, -.45)], .010, (6, 3), "steel"); k.pipe([(0, 0, .05), (0, 0, .42), (0, 1.3, .14)], .012, (8, 3), "steel", bend=.02); 
                with k.at(T(0, 0, 1.08), Rz(70), T(0, -.42, 0)): k.box(.26, .24, .20, .02, mat="team", side="paint2")
    return on_ring(fn)


def tank_(k, x, i):
    with k.at(T(x, 0, 0)): k.lathe([(.11, 0), (.13, .04), (.13, .34), (.08, .42), (.03, .44)], (28, 9), ["dark", "team" if i == 1 else "paint", "paint2", "steel"]); band(k, .128, .17, .03, .012, "steel", (28, 9))


def box_(k, m):
    k.box(.50, .62, .36, .018, mat=m, side="paint2")
    for i in range(8):
        for x in (-1, 1):
            with k.at(T(x * .25, -.27 + i * .077, .05)): k.box(.018, .03, .26, .003, mat=m, lv=1)
    with k.at(T(0, 0, .36)): P.hatch(k, .26, .2, .012, m)


def tip(k):
    """End of the ring beside the way out: half a segment with a signal tower.  +Y away from the station, symmetric."""
    p = [(-1.15, -1.0), (1.15, -1.0), (1.45, -.6), (1.45, .6), (1.15, 1.0), (-1.15, 1.0), (-1.45, .6), (-1.45, -.6)]
    slab(k, ccw(p), ZB - .25, ZF, core=.09, win=False, rimw=lambda n, m: True); deck(k, inset(ccw(p), .06), ZF, .28, "team", "paint2", 0, th=TH, detail=.6)
    k.plate(rrect(1.0, 1.0, .2), ZF, 1.2, .04, mat="paint2")
    for n in ((0, 1), (0, -1), (1, 0), (-1, 0)):
        with k.at(wallf(n[0] * .5, n[1] * .5, .62, n)): k.plate(rrect(.72, .9, .06), -.02, .05, .015, mat="paint", side="paint2"); [win_(k, v) for v in (-.22, 0, .22)]
        with k.at(wallf(n[0] * .36, n[1] * .36, 1.95, n)):
            k.plate(rrect(.56, 1.15, .06), -.02, .06, .015, mat="paint2")
            for j in range(4):
                with k.at(T(0, (j - 1.5) * .26, .06)): k.lathe([(.11, 0), (.11, .05), (.09, .05), (.085, .012), (.001, .02)], (24, 8), ["paint2", "steel", "dark", "glow" if j % 2 else "warm"])
    k.plate(rrect(.74, .74, .12), 1.18, 2.62, .03, mat="paint2"); k.plate(rrect(1.0, 1.0, .18), 2.58, 2.74, .04, .03, mat="team", side="paint2")
    with k.at(T(0, 0, 2.74)): P.mast(k, 1.1, .024, 3)
    for a in range(4):
        with k.at(Rz(90 * a), T(.95, .62, ZF)): k.box(.16, .16, .16, .015, mat="paint2")
        with k.at(Rz(90 * a), T(.95, .62, ZF + .16)): P.lamp(k, .045)
    ring_rail(k, .46, 2.74, .16, (28, 10), .009, 10)


def win_(k, v):
    with k.at(T(0, v, .05)): P.windows(k, 8, .05, .05, .02, .85)


def girder(k):
    """Piece of a spoke: heavy box truss with a tram tube, a walkway and supply pipes; runs from y = 0 along -Y."""
    L = SP; w, h = .92, 1.02; zt = ZF - .02; zb = zt - h
    for s in (-1, 1):
        beam(k, (s * w, 0, zt - .09), (s * w, -L, zt - .09), .19, .21); beam(k, (s * w * .74, 0, zb), (s * w * .74, -L, zb), .16, .18)
    n = 4; d = L / n
    for i in range(n):
        y = -d * (i + .5)
        beam(k, (-w, y, zt - .09), (w, y, zt - .09), .10, .13); beam(k, (-w * .74, y, zb), (w * .74, y, zb), .09, .10, lv=0 if i % 2 else 1)
        for s in (-1, 1):
            [k.pipe([(s * w, y, zt - .12), (s * w * .74, y + q * d / 2, zb)], .050, (12, 4), "paint2") for q in (-1, 1)]
            with k.at(T(s * (w + .10), y, zt - .09), Ry(90 * s)): k.box(.24, .34, .03, .008, mat="dark", lv=1); P.bolts(k, [(u, v) for u in (-.07, .07) for v in (-.11, 0, .11)], .018, .040)
            with k.at(T(s * w, y + d / 2 - .02, zt + .012)): k.box(.20, .62, .05, .012, mat="team" if i % 2 else "paint2", side="paint2")
    # tram tube in the middle, walkways beside it
    k.pipe([(0, 0, zt - .30), (0, -L, zt - .30)], .36 if k.hi else .376, (40, 14), "paint2")
    for i in range(6):
        y = -L * (i + .5) / 6
        with k.at(T(0, y, zt - .30), Rx(90)): k.lathe([(.36, -.30), (.385, -.29), (.385, .29), (.36, .30)], (40, 10), "paint" if i % 3 else "team", 1, closed=True)
        with k.at(T(0, y + L / 12, zt - .30), Rx(90)): k.lathe([(.36, -.03), (.42, -.02), (.42, .02), (.36, .03)], (40, 10), "steel", 1, closed=True)
        for s in (-1, 1):
            with k.at(T(s * .335, y, zt - .12), Ry(62 * s), Rz(90)): P.windows(k, 6, .062, .055, .020, .85)
    for s in (-1, 1):
        k.plate([(s * .42, -L), (s * .80, -L), (s * .80, 0), (s * .42, 0)][::s], zt - .05, zt, .008, mat="dark"); deck(k, [(s * .43, -L + .03), (s * .79, -L + .03), (s * .79, -.03), (s * .43, -.03)][::s], zt, .20, "paint", "paint2", .35, th=TH, detail=.4)
        railing(k, [(s * .98, -.05, zt), (s * .98, -L + .05, zt)], .22, .011, .36)
        for x, r, m in ((1.14, .10, "paint"), (1.36, .065, "copper"), (1.52, .045, "steel")): k.pipe([(s * x, 0, zt - .24), (s * x, -L, zt - .24)], r, (18, 6), m, collars=True)
        for i in range(3):
            with k.at(T(s * 1.24, -L * (i + .5) / 3, zt - .40)): k.box(.62, .10, .06, .012, mat="paint2")
        for y in (-L * .25, -L * .75):
            with k.at(T(s * .98, y, zt + .02)): P.lamp(k, .032)


def collar(k):
    """Head of a spoke on the hull and on the turret pads."""
    zt = ZF - .02; k.plate([(-1.75, -.42), (1.75, -.42), (1.75, .30), (-1.75, .30)], zt - 1.30, zt + .10, .06, .06, mat="paint2")
    with k.at(T(0, -.06, zt + .10)): k.box(3.1, .50, .05, .014, mat="team", side="paint2")
    with k.at(wallf(0, .30, zt - .6, (0, 1))):
        for s in (-1, 1):
            with k.at(T(s * 1.2, .0, 0)): k.box(.7, .8, .04, .01, mat="paint", lv=1); P.hatch(k, .4, .5, .05, "paint")
    for s in (-1, 1):
        with k.at(T(s * 1.5, -.06, zt + .15)): P.lamp(k, .045)
        with k.at(T(s * .85, -.06, zt + .15)): P.hazard(k, .9, .14)


MODULES = {"pad": R.pad, "turret": R.turret_pad, "segA": segment("A"), "segB": segment("B"), "segC": segment("C"), "tip": tip, "girder": girder, "collar": collar, "outrigger": R.outrigger, "boom": R.boom}
LIT = ("tip",); LITK = .5
FLAT = R.FLAT
seg_far = on_ring(R.seg_far)
FAR = {**{n: R.FAR[n] for n in ("pad", "turret", "outrigger", "boom")}, "segA": seg_far, "segB": seg_far, "segC": seg_far, "girder": R.block(-1.05, 1.05, -SP, 0, ZF - 1.1, ZF + .015)}
FAR3 = {"tip": far_shape(("b", -1.4, 1.4, -.95, .95, ZB - .2, TOP), ("b", -.5, .5, -.5, .5, TOP, 1.2), ("b", -.42, .42, -.42, .42, 1.2, 2.74)), "collar": R.block(-1.75, 1.75, -.42, .30, ZF - 1.3, ZF + .1)}
EARLY = ("pad", "turret", "segA", "segB", "segC", "outrigger")
ST = 35.0                                                 # outer ends of the spokes
_seg = [(30 * i + 2.86 + HC * (2 * j + 1) + .02 * j, 30 * i, j) if i % 2 == 0 else (30 * i + 5.75 + HC * (2 * j + 1) - .02, 30 * i, j) for i in range(10) for j in range(3)]
LEVELS = {1: [place("turret", RC, a) for a in range(0, 360, 60)] + [place("pad", RC, a) for a in (30, 90, 150, 210, 270)] + [place("outrigger", RC + 5.6, 0), place("boom", RC + 5.6, 0)] +
             [place(("segA", "segC", "segB")[(j + i) % 3], RC, a) for i, (a, _, j) in enumerate(_seg)] + [place("segA", RC, a) for a in (300 + 2.86 + HC, 360 - 2.86 - HC)] + [place("tip", RC, a) for a in (300 + 2.86 + 2 * HC + 2.1, 360 - 2.86 - 2 * HC - 2.1)] +
             [place("girder", ST - SP * i, a) for a in range(0, 360, 60) for i in range(5 if a in (60, 240) else 4)] + [place("collar", ST - SP * (5 if a in (60, 240) else 4), a) for a in range(0, 360, 60)] + [place("collar", ST - .05, a) for a in range(0, 360, 60)]}
