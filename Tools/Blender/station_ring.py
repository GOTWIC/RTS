"""The ring deck round a station: walkway segments, six spokes, turret pads, five building lots, the ship build pad at 330 degrees and an
outrigger with a free lot at 0 degrees.  Every kind of module is modelled and baked once and placed several times.  Built by structkit_a.py.
Local axes of a module: +Y points away from the station.  Compass angles are clockwise from +Y, as in the game."""
from structkit_a import *

NAME = "Station_Ring"; AO_DIST = 1.2; TEX = 4096; SOLES = False; BOTTOM = .22
BUDGET = {1: (64000, 17000, 4300, 1200)}
RR = 18.4                                                 # 46 game units
TOP = -.08; ZB = -1.08                                    # deck top and bottom, 1 unit = 2.5 game units
ZF = TOP - .038                                           # top of the frame below the plates
TH = (.018, .028, .038)


def ang(r, a): return (r * math.sin(math.radians(a)), r * math.cos(math.radians(a)))          # compass angle
def circle(r, n, ph=.5): return [ang(r, -360 * (i + ph) / n) for i in range(n)]
def at(k, r, a, z): return k.at(T(*ang(r, a), z), Rz(-a))                                      # local +Y outwards


def arc(k, r0, r1, a0, a1, z=TOP + .003, mat="white", lv=1):
    """Painted stripe along a circle."""
    if not k.hi: return
    n = max(1, int(abs(a1 - a0) / 4)); q = [ang(r1, a0 + (a1 - a0) * i / n) for i in range(n + 1)] + [ang(r0, a1 - (a1 - a0) * i / n) for i in range(n + 1)]
    for i in range(n):
        p = [q[i], q[i + 1], q[-i - 2], q[-i - 1]]; p = ccw(p); k.raw([(x, y, z) for x, y in p], [[0, 1, 2, 3]], mat, lv, rnd=.5)


def dashed(k, r, w, n, share=.6, a0=0, a1=360, mat="yellow", z=TOP + .003):
    d = (a1 - a0) / n
    for i in range(n): arc(k, r - w / 2, r + w / 2, a0 + d * i, a0 + d * (i + share), z, mat)


def line(k, x0, y0, x1, y1, w, mat="white", z=TOP + .003):
    d = Vector((x1 - x0, y1 - y0, 0)); m = ((x0 + x1) / 2, (y0 + y1) / 2)
    with k.at(T(*m, z), Rz(math.degrees(math.atan2(d.y, d.x)))): P.stripe(k, d.length, w, mat)


def platform(k, r, n, keel=.55, core=.10):
    """Round machinery sandwich with a ribbed keel."""
    p = circle(r, n); h = ZF - ZB
    slab(k, p, ZB, ZF, core=core, win=False, rimw=lambda q, m: True)
    for i in range(n):                                     # windows and vents in the groove
        a = 360 * i / n; q = r * math.cos(math.pi / n); w = 2 * r * math.sin(math.pi / n)
        with at(k, q - core + .035, a, ZB + h * .53):
            with k.at(Rz(180), Rx(90)):
                if i % 3 == 1: P.windows(k, max(3, int(w * .6 / .075)), .046, .044, .028, .8)
        with at(k, r * .995, a + 180 / n, ZB + .10): k.box(.13, .12, h - .16, .02, mat="paint2")
    k.loft([[(x, y, z) for x, y in circle(q, n)] for q, z in ((r * keel, ZB - .34), (r * .86, ZB + .03))], "dark")


def lamps(k, r, n, ph=0.0, skip=lambda a: False, size=.034):
    for i in range(n):
        a = 360 * (i + ph) / n
        if skip(a): continue
        with at(k, r, a, ZF + .01): k.box(.13, .11, .055, .012, mat="paint2", lv=1)
        with at(k, r, a, ZF + .055): P.lamp(k, size)


def sector(r0, r1, a0, a1, n=2):
    return [ang(r1, a0 + (a1 - a0) * i / n) for i in range(n + 1)] + [ang(r0, a1 - (a1 - a0) * i / n) for i in range(n + 1)]


def field(k, r0, r1, n, target, mat, ph=.5, alt=.22, sub=1, detail=.8):
    """Ring of plates between two radii, split in n sectors; mat(i) names the material."""
    for i in range(n):
        a = 360 * (i + ph - .5) / n; d = 180 / n
        q = [ang(r1, a - d), ang(r1, a + d), ang(r0, a + d), ang(r0, a - d)]
        m = mat(i); deck(k, inset(ccw(q), .02), ZF, target, m, "paint2" if m != "paint2" else "paint", 0 if m == "team" else alt, angle=-a, th=TH, detail=detail)


def stub(k, r, a, mats=("copper", "steel", "red"), l=.30):
    """Capped supply connections that come out of the deck."""
    with at(k, r, a, ZF):
        k.box(.12 * len(mats) + .10, .30, .055, .012, mat="paint2")
        for i, m in enumerate(mats):
            x = (i - (len(mats) - 1) / 2) * .12
            k.pipe([(x, .10, .03), (x, .10, .072), (x, -l, .072)], .024, (12, 5), m, lv=0 if i % 2 == 0 else 1)
            with k.at(T(x, -l + .01, .072), Rx(90)): k.cyl(.034, .045, (14, 6), "yellow", c=.006, lv=0 if i % 2 == 0 else 1)


def trench(k, r, w, n=48):
    """Round cable trench with pipes in it."""
    k.lathe([(r + w / 2, ZF - .005), (r + w / 2, ZF + .004), (r - w / 2, ZF + .004), (r - w / 2, ZF - .005)], (96, n), "black", 1, closed=True)
    for i, m in enumerate(("copper", "dark", "steel")):
        torus(k, r + (i - 1) * w * .29, w * .11, ZF + .012, (96, n), (8, 3), m, 1)
    for i in range(24):
        with at(k, r, 15 * i, ZF): k.box(.05, w * 1.05, .036, .006, mat="paint2", lv=1)


def rails(k, r0, r1, angles, w=.13):
    """Bearers on which a building stands: they reach up to height 0."""
    for a in angles:
        with at(k, (r0 + r1) / 2, a, ZF):
            k.box(w, r1 - r0, -ZF - .004, .014, mat="paint2"); k.box(w * .5, r1 - r0 - .04, -ZF + .000, .004, mat="steel", lv=1)
            for i in range(max(2, int((r1 - r0) / .3))):
                y = -(r1 - r0) / 2 + .1 + (r1 - r0 - .2) * i / max(1, int((r1 - r0) / .3) - 1)
                for s in (-1, 1):
                    with k.at(T(s * w * .72, y, 0)): k.box(.06, .07, .05, .008, mat="dark", lv=1); k.cyl(.016, .066, 6, "steel", lv=1)


# ------------------------------------------------------------------ pads
def pad(k):
    """Building lot: level 1 fills its middle, level 5 nearly all of it."""
    R = 3.68; n = 16
    platform(k, R, n)
    field(k, 3.12, R - .04, n, .30, lambda i: "team" if i % 4 in (0, 1) else "paint", ph=1.0)
    trench(k, 3.02, .17)
    field(k, 2.10, 2.92, n, .30, lambda i: "paint2" if i % 2 else "paint", ph=1.0, alt=.3)
    field(k, .74, 2.06, 8, .34, lambda i: "paint2", ph=1.0, alt=.25)
    k.plate(circle(.70, 16), ZF - .01, TOP - .012, .012, mat="paint2"); 
    with k.at(T(0, 0, TOP - .012)):
        P.round_hatch(k, .46)
    rails(k, .95, 1.78, (0, 90, 180, 270)); rails(k, 1.15, 3.0, (45, 135, 225, 315))
    # markings: outline of the first and of the largest building, axes, number
    dashed(k, 1.98, .045, 24, .62, z=TOP + .003); dashed(k, 3.46, .055, 48, .55, mat="yellow"); arc(k, 2.86, 2.89, 0, 360, mat="white")
    for a in (0, 90, 180, 270): line(k, *ang(2.10, a), *ang(2.80, a), .035, "white")
    for a in range(0, 360, 90):
        for d in (-9, 9): line(k, *ang(2.36, a + d), *ang(2.62, a + d), .06, "yellow")
    for a in (22.5, 202.5):
        with at(k, 2.46, a, TOP - .03):
            k.plate(rrect(.56, .28, .04), 0, .042, .008, mat="paint2")
            with k.at(T(0, 0, .042)): P.text(k, "LOT", .22, "white")
    # hatches, stubs, tie-down rings
    for a in (67.5, 157.5, 247.5, 337.5):
        with at(k, 2.50, a, TOP - .012): P.hatch(k, .46, .38, .026, "paint", lv=1); 
        with at(k, 2.50, a, TOP + .015): P.hazard(k, .40, .05)
    for a in (20, 110, 200, 290): stub(k, 2.66, a)
    for i in range(16):
        a = 22.5 * i + 11.25
        with at(k, 1.62, a, TOP - .01): k.lathe([(.055, 0), (.055, .012), (.034, .012), (.034, 0)], 20, "steel", 1, closed=True)
    # rim: lamps, two rail sections, supply boxes, light masts
    lamps(k, R - .10, 16, .5)
    for a in (55, 125, 235, 305):
        with at(k, R - .06, a, ZF):
            k.box(.62, .15, .20, .02, mat="paint2"); k.box(.54, .11, .225, .012, mat="team" if a in (55, 235) else "paint", side="paint2", lv=1)
            with k.at(T(0, .076, .10), Rx(-90)): P.vent(k, .4, .1, .014, lv=1)
    for a in (75, 105, 255, 285):
        p = [Vector((*ang(R - .05, a - 7 + 3.5 * j), TOP)) for j in range(5)]; railing(k, p, .20, .010, .3)


def turret_pad(k):
    R = 1.84; n = 12
    platform(k, R, n, .5, .08)
    field(k, 1.36, R - .04, n, .16, lambda i: "team" if i % 3 == 0 else "paint", ph=1.0, detail=.5)
    k.lathe([(1.34, ZF - .01), (1.34, TOP + .02), (1.24, TOP + .035), (1.18, TOP + .02), (1.18, ZF - .01)], (96, 24), ["paint2", "paint2", "steel", "dark"], closed=True)
    for i in range(24):
        with at(k, 1.26, 15 * i, TOP + .022): k.box(.05, .08, .018, .004, mat="yellow" if i % 2 else "dark", lv=1)
    k.plate(circle(1.17, 12), ZF - .01, ZF + .003, 0, mat="dark")
    field(k, .40, 1.14, 6, .14, lambda i: "paint2", ph=1.0, detail=.5); 
    k.plate(circle(.38, 12), ZF, TOP - .016, .006, mat="paint2")
    with k.at(T(0, 0, TOP - .016)): P.round_hatch(k, .34)
    dashed(k, 1.60, .05, 24, .5)
    lamps(k, R - .09, 6, .5)
    for a in (90, 270):
        with at(k, R - .12, a, ZF): k.box(.46, .22, .20, .02, mat="paint2"); k.box(.40, .16, .225, .01, mat="paint", lv=1)
        with at(k, R - .12, a, ZF + .225): P.vent(k, .3, .10, .015, lv=1)


# ------------------------------------------------------------------ ring segments and spokes
HALF = 6.75                                               # degrees from the middle of a segment to its ends


def segment(kind):
    def fn(k):
        r0, r1 = RR - .80, RR + .80; L = lambda r, a: (r * math.sin(math.radians(a)), r * math.cos(math.radians(a)) - RR)
        for h in (-1, 1):
            a0, a1 = sorted((0, h * HALF)); g = .10
            p = ccw([L(r0, a0), L(r1, a0), L(r1, a1), L(r0, a1)]); am = (a0 + a1) / 2; rad = Vector((*ang(1, am), 0))
            slab(k, p, ZB + .10, ZF, core=.10, win=False, rimw=lambda q, m: abs(q.dot(rad)) > .8)
            lane = lambda s0, s1: ccw([L(s0, a0 + g), L(s1, a0 + g), L(s1, a1 - g), L(s0, a1 - g)])
            deck(k, lane(r0 + .05, RR - .34), ZF, .16, "paint2", "paint", .25, angle=-am, th=TH, detail=.5)
            deck(k, lane(RR - .30, RR + .30), ZF, .26, "paint", "paint2", .2, angle=-am, th=TH, detail=.6)
            deck(k, lane(RR + .34, r1 - .05), ZF, .16, "team" if (h > 0) == (kind == "A") else "paint2", "paint", 0 if (h > 0) == (kind == "A") else .25, angle=-am, th=TH, detail=.5)
            for s, r in ((1, r1), (-1, r0)):               # windows of the quarters below the walkway
                with k.at(T(*L(r - s * .062, am), ZB + .57), Rz(-am + (180 if s > 0 else 0)), Rx(90)): P.windows(k, 14, .046, .046, .030, .75)
            for s in (-1, 1): 
                q = [Vector((*L(RR + s * .32, a0 + (a1 - a0) * j / 2), TOP + .002)) for j in range(3)]
                for u, v in zip(q[:-1], q[1:]): line(k, u.x, u.y, v.x, v.y, .025, "white" if s < 0 else "yellow")
        for a in (-HALF + .12, 0, HALF - .12):              # joint frames
            with k.at(T(*L(RR, a), 0), Rz(-a)):
                k.loft([[(s * .07, y, z) for y, z in ((-.88, ZB + .16), (-.76, ZB + .04), (.76, ZB + .04), (.88, ZB + .16), (.88, TOP - .02), (.78, TOP + .055), (-.78, TOP + .055), (-.88, TOP - .02))] for s in (1, -1)], "paint2")
                for y in (-.82, .82):
                    with k.at(T(0, y, TOP + .03)): P.lamp(k, .028)
        # outer hand rail, inner pipes
        railing(k, [Vector((*L(r1 - .05, a), TOP)) for a in (-HALF + .4, -HALF / 2, 0, HALF / 2, HALF - .4)], .22, .011, .30)
        for j, (m, r) in enumerate((("copper", .035), ("steel", .050), ("paint2", .040))):
            k.pipe([Vector((*L(r0 + .10 + j * .115, a), TOP + .055)) for a in (-HALF, -HALF / 2, 0, HALF / 2, HALF)], r, (12, 5), m, lv=0 if j < 2 else 1, bend=.02)
        for i in range(9):
            a = -HALF + .7 + (2 * HALF - 1.4) * i / 8
            with k.at(T(*L(r0 + .21, a), TOP), Rz(-a)): k.box(.05, .38, .03, .006, mat="dark", lv=1)
        if kind == "B":                                    # service hut and tanks on the walkway
            with k.at(T(*L(RR + .48, -3.2), TOP - .02), Rz(3.2)): cabinet(k, .80, .42, .34, "paint")
            with k.at(T(*L(RR + .48, 3.0), TOP - .02), Rz(-3.0)):
                for i in range(3):
                    with k.at(T((i - 1) * .26, .0, 0)): k.lathe([(.10, 0), (.115, .04), (.115, .30), (.07, .38), (.03, .40)], (28, 9), ["dark", "team" if i == 1 else "paint", "paint2", "steel"]); band(k, .113, .15, .03, .012, "steel", (28, 9))
                k.pipe([(-.26, 0, .39), (-.26, 0, .44), (.26, 0, .44), (.26, 0, .39)], .016, (8, 4), "copper")
        else:
            for a in (-3.6, 3.6):                          # light masts
                with k.at(T(*L(RR + .60, a), TOP - .02), Rz(-a)):
                    k.box(.13, .13, .08, .015, mat="paint2"); k.pipe([(0, 0, .05), (0, 0, .62), (0, -.20, .70)], .020, (10, 4), "paint2")
                    with k.at(T(0, -.20, .685), Rx(180)): k.box(.13, .10, .03, .006, mat="paint2"); k.box(.10, .07, .036, .002, mat="light", lv=1)
    return fn


def spoke(k):
    """Truss from the turret pad to the station; origin at the outer end, runs along -Y."""
    L = RR - 1.70 - 8.0; w, h = .58, .66; zt = ZF - .02; zb = zt - h
    for s in (-1, 1):
        beam(k, (s * w, .1, zt - .07), (s * w, -L, zt - .07), .13, .15); beam(k, (s * w * .72, .1, zb), (s * w * .72, -L, zb), .11, .13)
    n = 8; d = L / n
    for i in range(n + 1):
        y = -d * i
        beam(k, (-w, y, zt - .07), (w, y, zt - .07), .07, .09, lv=0 if i % 2 == 0 else 1); beam(k, (-w * .72, y, zb), (w * .72, y, zb), .06, .07, lv=1)
        for s in (-1, 1):
            k.pipe([(s * w, y, zt - .1), (s * w * .72, y, zb)], .032, (10, 4), "paint2", lv=1)
            if i < n:
                a, b = ((s * w, y, zt - .1), (s * w * .72, y - d, zb)) if i % 2 else ((s * w * .72, y, zb), (s * w, y - d, zt - .1)); k.pipe([a, b], .036, (12, 5), "paint2")
            with k.at(T(s * (w + .055), y, zt - .16)): k.box(.03, .20, .19, .006, mat="dark", lv=1); 
            with k.at(T(s * (w + .072), y, zt - .07), Ry(90 * s)): P.bolts(k, [(u, v) for u in (-.05, .05) for v in (-.06, .06)], .014, .012)
    for i in range(4):                                     # walkway in four plates, coloured edge blocks
        y0, y1 = -d * 2 * i - .06, -d * 2 * (i + 1) + .06
        k.plate([(-.34, y1), (.34, y1), (.34, y0), (-.34, y0)], zt - .05, zt + .0, .01, mat="dark")
        deck(k, [(-.33, y1), (.33, y1), (.33, y0), (-.33, y0)], zt, .30, "paint" if i % 2 else "paint2", "paint2", .2, th=TH, detail=.7)
        for s in (-1, 1):
            with k.at(T(s * w, (y0 + y1) / 2, zt + .005)): k.box(.15, .62, .05, .012, mat="team", side="paint2")
            line(k, s * .30, y0 - .02, s * .30, y1 + .02, .022, "yellow", zt + .042)
    for s in (-1, 1):                                      # supply pipes with expansion bends
        for x, r, m in ((.80, .085, "paint"), (.98, .055, "copper")):
            z = zt - .16; k.pipe([(s * x, .3, z), (s * x, -L * .40, z), (s * x, -L * .40, z + .20), (s * x, -L * .50, z + .20), (s * x, -L * .50, z), (s * x, -L, z)], r, (18, 7), m, collars=True)
        for i in range(5):
            y = -L * (i + .5) / 5
            with k.at(T(s * .84, y, zt - .28)): k.box(.44, .08, .05, .01, mat="paint2", lv=0 if i % 2 == 0 else 1); 
            for x, r in ((.80, .085), (.98, .055)):
                with k.at(T(s * x, y + .03, zt - .16), Rx(90)): k.lathe([(r, 0), (r + .022, .0), (r + .022, .06), (r, .06)], (24, 8), "steel", 1, closed=True)
        railing(k, [(s * .44, -.05, zt), (s * .44, -L * .5, zt), (s * .44, -L, zt)], .20, .010, .34)
        for i in range(4):
            with k.at(T(s * .44, -L * (i + .5) / 4, zt + .02)): P.lamp(k, .026)
    # junction box half way, collar at the station end
    with k.at(T(0, -L * .45, zb - .10)): k.box(.72, .80, .46, .04, .04, mat="paint2"); 
    with k.at(T(0, -L + .14, zb - .12)): k.box(1.66, .28, h + .26, .05, .04, mat="paint2"); 
    with k.at(T(0, -L + .14, zt + .14)): k.box(1.40, .22, .035, .01, mat="team", side="paint2"); 


# ------------------------------------------------------------------ ship build pad
def arm(k, L1, L2, target):
    """Welding robot: base at the origin, tip exactly at target (local; the arm works in the plane through its axis)."""
    t = Vector(target); yaw = math.degrees(math.atan2(-t.x, t.y)); rad = t.xy.length
    k.plate(rrect(.52, .52, .10), 0, .10, .02, mat="paint2")
    k.lathe([(.22, .09), (.22, .22), (.19, .26), (.19, .30)], (48, 16), ["paint2", "paint2", "steel", "dark"]); P.bolt_ring(k, .205, 16, .012, z=.235)
    with k.at(Rz(yaw)):                                    # now +Y looks at the target
        for s in (-1, 1): k.hull([(s * x, y, z) for x in (.09, .17) for y, z in ((-.15, .29), (.15, .29), (.09, .62), (-.09, .62))], "yellow")
        with k.at(T(0, -.17, .29)): k.box(.18, .12, .22, .02, mat="paint2")
        A = Vector((0, 0, .54)); W = Vector((0, rad - .13, t.z + .30)); d = W - A; D_ = d.length      # wrist above the tip
        assert D_ < L1 + L2, D_
        g = math.acos((L1 * L1 + D_ * D_ - L2 * L2) / (2 * L1 * D_)); e = math.atan2(d.z, d.y) + g; B_ = A + Vector((0, math.cos(e) * L1, math.sin(e) * L1))

        def joint(p, r, w, cap="dark"):
            with k.at(T(*p), Ry(90), T(0, 0, -w / 2)): k.lathe([(r * .8, 0), (r, .02), (r, w - .02), (r * .8, w)], (36, 12), [cap, "paint2", cap]); 
            for s in (-1, 1):
                with k.at(T(*p), Ry(90 * s), T(0, 0, w / 2)): P.bolt_ring(k, r * .6, 8, .010, z=0); k.cyl(r * .3, .02, 16, "steel", lv=1)
        joint(A, .12, .38); joint(B_, .10, .30); joint(W, .065, .18)
        for a, b, w0, w1, m in ((A, B_, .13, .095, "yellow"), (B_, W, .10, .06, "yellow")):
            u = (b - a).normalized(); n = Vector((1, 0, 0)).cross(u); L = (b - a).length
            sec = lambda p, w: [p + Vector((s, 0, 0)) * w * .72 + n * q for s, q in ((-1, -w * .7), (-.6, -w), (.6, -w), (1, -w * .7), (1, w * .7), (.6, w), (-.6, w), (-1, w * .7))]
            k.loft([sec(a + u * .06, w0 * .8), sec(a + u * L * .2, w0), sec(a + u * L * .85, w1), sec(b - u * .03, w1 * .8)], m)
            with k.at(frame(a + u * L * .5 + n * (w0 + w1) * .5, (1, 0, 0), n)): k.box(.09, L * .46, .02, .006, mat="dark", lv=1); 
            for s in (-1, 1):
                with k.at(frame(a + u * L * .42 + Vector((s * (w0 + w1) * .365, 0, 0)), u, (s, 0, 0))): k.plate(rrect(L * .42, w1 * .9, .02), -.01, .014, .005, mat="team" if m == "yellow" and a is A else "paint2", side="paint2", lv=1)
        strut(k, A + Vector((0, -.14, -.12)), A + (B_ - A) * .55 + Vector((0, -.12, 0)), .030)
        k.pipe([A + Vector((.10, -.14, -.1)), A + Vector((.11, -.18, .25)), B_ + Vector((.12, -.10, .10)), B_ + (W - B_) * .5 + Vector((.08, 0, .16)), W + Vector((.05, 0, .08))], .018, (10, 4), "dark", bend=.12)
        k.pipe([B_ + Vector((-.10, -.05, .11)), B_ + (W - B_) * .5 + Vector((-.06, 0, .13)), W + Vector((-.05, 0, .06))], .012, (8, 3), "copper", bend=.10, lv=1)
        tip = Vector((0, rad, t.z)); u = (tip - W).normalized()
        with k.at(frame(W, (1, 0, 0), u)):
            L = (tip - W).length; k.lathe([(.045, .03), (.055, .07), (.055, .13), (.030, .17), (.026, L * .80), (.012, L * .92), (.010, L)], (24, 8), ["dark", "paint2", "steel", "steel", "copper", "glow"])
            with k.at(T(.055, 0, .06)): k.box(.05, .06, .10, .008, mat="dark", lv=1)


ARMS = ((112, 3.08, (1.52, .15, 1.52)), (248, 3.08, (-1.52, .15, 1.52)), (180, 3.02, (.0, -2.06, 1.48)))       # compass angle, radius of the base, tip


def build_pad(k):
    """Open yard where ships are put together; the bow points outwards (+Y)."""
    R = 3.80; n = 16; F = 2.62
    platform(k, R, n)
    # deck: coloured rim, trench, working field with a grating pit in the middle
    field(k, 3.02, R - .04, n, .30, lambda i: "team" if i in (15, 0, 1, 4, 12) else "paint", ph=1.0)
    trench(k, 2.93, .15)
    field(k, 1.62, 2.84, n, .30, lambda i: "paint2" if i % 2 else "paint", ph=1.0, alt=.25)
    k.lathe([(1.60, ZF - .02), (1.60, TOP + .004), (1.50, TOP + .004), (1.47, TOP - .03), (1.47, ZF - .02)], (96, 32), ["paint2", "yellow", "steel", "dark"], closed=True)
    for i in range(36):
        if i % 2: arc(k, 1.505, 1.595, 10 * i, 10 * i + 10, TOP + .006, "black")
    k.lathe([(1.48, ZF - .03), (1.48, ZF - .008)], (96, 32), "black", 1)
    with k.at(T(0, 0, ZF - .03)): k.cyl(1.49, .045, (0, 32), "dark", lv=-1)
    if k.hi:                                               # grating with light coming up through it
        for i in range(43):
            y = -1.45 + 2.9 * i / 42; w = math.sqrt(max(0, 1.47 ** 2 - y * y))
            with k.at(T(0, y, ZF - .005)): k.box(2 * w, .018, .028, .003, mat="steel", lv=1)
        for i in range(-4, 5):
            x = i * .32; w = math.sqrt(max(0, 1.47 ** 2 - x * x))
            with k.at(T(x, 0, ZF - .006)): k.box(.035, 2 * w, .036, .004, mat="paint2", lv=1)
        for a in (45, 135, 225, 315):
            with at(k, .95, a, ZF - .010): k.box(.42, .42, .022, .006, mat="dark", lv=1); k.box(.34, .34, .026, .003, mat="glow", lv=1)
            with at(k, .95, a, ZF + .010):
                for i in range(7):
                    with k.at(T(0, -.18 + .06 * i, 0)): k.box(.40, .014, .016, .002, mat="steel", lv=1)
    # markings
    dashed(k, 2.62, .055, 36, .6); arc(k, 1.72, 1.755, 0, 360, mat="white"); arc(k, 2.44, 2.47, -150, 150, mat="white")
    for s in (-1, 1):
        line(k, s * .62, 1.70, s * .62, 3.60, .05, "yellow"); line(k, s * .62, -1.70, s * .62, -2.50, .05, "yellow")
        for y in (1.84, 2.14, 2.44):                       # chevrons towards the exit
            if k.hi: k.raw([(x, q, TOP + .004) for x, q in ccw([(0, y + .24), (s * .34, y), (s * .34, y + .11), (0, y + .35)])], [[0, 1, 2, 3]], "white", 1, rnd=.5)
        for i in range(7):                                 # lit guide strips
            with k.at(T(s * .82, 1.84 + i * .28, TOP - .01)): k.box(.085, .20, .022, .006, mat="paint2"); k.box(.050, .16, .028, .004, mat="glow", lv=1)
        with k.at(T(s * 2.08, .62, TOP - .03), Rz(-90 * s)):
            k.plate(rrect(1.16, .32, .05), 0, .042, .008, mat="paint2")
            with k.at(T(0, 0, .042)): P.text(k, "YARD 01", .24, "white")
        for i in range(6): line(k, s * (1.80 + .13 * i), -.42, s * (1.90 + .13 * i), -.22, .05, "yellow" )
    # hold-down clamps round the working field
    for a in (38, 68, 142, 218, 292, 322):
        with at(k, 2.90, a, ZF):
            k.box(.36, .34, .10, .02, mat="paint2"); 
            for s in (-1, 1): k.hull([(s * x, y, z) for x in (.06, .12) for y, z in ((.12, .08), (-.10, .08), (.10, .30), (-.02, .34), (-.26, .26), (-.26, .18))], "yellow")
            with k.at(T(0, -.20, .22), Ry(90), T(0, 0, -.14)): k.cyl(.035, .28, (16, 6), "steel")
            strut(k, (0, .13, .10), (0, -.12, .24), .030, lv=1)
    # hangar wall: ribs that lean inwards, wall plates between them, gallery inside; low at the sides, high at the back
    ribs = [180 + 22.5 * i for i in range(-4, 5)]; hz = lambda a: 3.12 - 1.35 * (abs(a - 180) / 90) ** 1.6; wz = lambda a: hz(a) * .66
    for a in ribs:
        H = hz(a)
        with at(k, 0, a, 0):
            sec = [((3.44, 3.76), ZF - .05), ((3.44, 3.74), H * .45), ((3.36, 3.60), H * .72), ((3.14, 3.34), H * .93), ((2.98, 3.12), H)]
            k.loft([[(-.055, y[0], z), (.055, y[0], z), (.055, y[1], z), (-.055, y[1], z)] for y, z in sec], "paint2")
            k.loft([[(-.075, y[1] - .03, z), (.075, y[1] - .03, z), (.075, y[1] + .035, z), (-.075, y[1] + .035, z)] for y, z in sec[1:4]], "team")
            for z in (.35, H * .45):
                for s in (-1, 1):
                    with k.at(T(s * .056, 3.59, z), Ry(90 * s)): P.bolts(k, [(u, v) for u in (-.06, .06) for v in (-.08, .08)], .013, .010)
            with k.at(T(0, 3.03, H - .02), Rx(35)):         # floodlight on the tip of the rib
                k.box(.24, .10, .15, .02, mat="paint2"); 
                with k.at(T(0, -.051, .075), Rx(90)): k.box(.19, .10, .012, .003, mat="light")
            with k.at(T(0, 3.60, .12)): k.box(.24, .30, .16, .03, mat="dark")
    for a, b in zip(ribs[:-1], ribs[1:]):
        m = (a + b) / 2; Hm = min(wz(a), wz(b)); q = 3.60 * math.cos(math.radians(11.25)); w = 2 * 3.60 * math.sin(math.radians(11.25)) - .12
        with at(k, q, m, ZF):
            k.plate([(-w / 2, -.06), (w / 2, -.06), (w / 2, .06), (-w / 2, .06)], 0, Hm + .04, .02, mat="paint2")
            with k.at(T(0, 0, Hm + .04)): k.box(w + .04, .18, .06, .015, mat="paint2"); 
            i = ribs.index(a); rows = 2 if Hm > 1.3 else 1; hh = (Hm - .16) / rows
            for side in (1, -1):
                for j in range(rows):
                    with k.at(T(0, side * .060, .12 + hh * (j + .5)), Rz(180 if side > 0 else 0), Rx(90)):
                        team = (i + j) % 3 == 0; two = tsplit(w * .94, hh * .92, .32, k.rng, 2.0)
                        for x0, y0, x1, y1 in two:
                            u, v = x1 - x0 - .025, y1 - y0 - .025
                            with k.at(T((x0 + x1) / 2 - w * .47, (y0 + y1) / 2 - hh * .46, 0)):
                                k.plate(rrect(u, v, .03), -.01, .026, .008, mat="team" if team else ("paint" if k.rng.random() < .75 else "paint2"), side="paint2", lv=1)
                                r = k.rng.random()
                                with k.at(T(0, 0, .026)):
                                    if r < .30: P.vent(k, u * .5, v * .4, .022, lv=1)
                                    elif r < .60 and u > .25 and v > .25: P.hatch(k, .20, .22, .02, "team" if team else "paint")
                                    elif u > .35: P.windows(k, int(u * .8 / .075), .046, .042, .028, .85)
            # open lattice above the wall
            za, zb = hz(a) * .86, hz(b) * .86
            k.pipe([(-w / 2 - .05, -.20, za - ZF), (w / 2 + .05, -.20, zb - ZF)], .035, (12, 5), "paint2"); k.pipe([(-w / 2, -.02, Hm + .08), (w / 2, -.19, zb - ZF)], .020, (10, 4), "steel", lv=0); k.pipe([(w / 2, -.02, Hm + .08), (-w / 2, -.19, za - ZF)], .020, (10, 4), "steel", lv=0)
            with k.at(T(0, -.26, (za + zb) / 2 - ZF - .06)): k.box(w * .7, .05, .05, .01, mat="paint2", lv=0); 
            with k.at(T(0, -.26, (za + zb) / 2 - ZF - .072)): k.box(w * .66, .035, .012, .002, mat="light", lv=1)
        if abs(m - 180) < 60:                              # gallery with rail on the inside
            z = .98; k.plate(ccw([ang(3.24, a), ang(3.24, b), ang(3.48, b), ang(3.48, a)]), z - .05, z, .008, mat="paint2"); k.plate(ccw([ang(3.26, a + .4), ang(3.26, b - .4), ang(3.46, b - .4), ang(3.46, a + .4)]), z, z + .012, .003, mat="steel", lv=1)
            railing(k, [(*ang(3.25, a), z), (*ang(3.25, b), z)], .20, .011, .3); beam(k, (*ang(3.30, m), z - .06), (*ang(3.48, m), .62), .035, .04, lv=1)
    # shelves with hull plates, gas bottles, control cabin on the wall
    for a, s in ((157.5, 1), (202.5, -1)):
        with at(k, 3.26, a, ZF):
            k.box(.80, .30, .06, .012, mat="dark")
            for i in range(5):
                with k.at(T(-.28 + .14 * i, 0, .06), Rx(6)): k.box(.030, .26, .42 - .03 * i, .006, mat=("paint", "team", "ingot", "paint", "ingot")[i])
    for a in (131, 229):
        with at(k, 3.24, a, ZF):
            for i in range(4):
                with k.at(T((i - 1.5) * .15, 0, .02)): k.lathe([(.06, 0), (.06, .30), (.03, .37), (.022, .42)], (20, 8), "red" if i % 2 else "copper", lv=0); 
            k.box(.66, .20, .05, .01, mat="paint2"); k.pipe([(-.30, -.10, .22), (.30, -.10, .22)], .012, (8, 3), "yellow", lv=1)
    with at(k, 3.62, 191.25, ZF + wz(202.5) + .06):
        k.box(.96, .52, .10, .03, mat="paint2"); 
        with k.at(T(0, -.02, .09)): tower(k, rrect(.80, .44, .08), 0, .34, .92, .07, .04, "paint", "team", .06)
        with k.at(T(.20, 0, .43)): P.dish(k, .14)
        with k.at(T(-.22, .05, .43)): P.mast(k, .5, .014, 2)
    for a, r, tip in ARMS:
        with at(k, r, a, ZF):
            b = Vector((*ang(r, a), ZF)); arm(k, 1.22, 1.16, Rz(a).to_3x3() @ (Vector(tip) - b))
    # light towers and approach lights at the open side
    for s in (-1, 1):
        a = s * 62
        with at(k, 3.52, a, ZF):
            k.box(.34, .34, .16, .03, mat="paint2"); truss(k, (0, 0, .12), (0, 0, 1.62), .15, .016, n=8, mat="paint2", core=None)
            with k.at(T(0, -.06, 1.60), Rx(38)):
                k.box(.52, .10, .30, .02, mat="paint2"); 
                for x in (-.13, .13):
                    for z in (.08, .20):
                        with k.at(T(x, -.052, z), Rx(90)): k.cyl(.052, .014, (20, 8), "light", c=.004, lv=0)
            k.pipe([(0, .05, 1.60), (0, .05, 1.98)], .014, (8, 4), "steel")
            with k.at(T(0, .05, 1.97)): P.lamp(k, .03, "red")
        for i in range(5):
            with at(k, 3.70, s * (8 + 9 * i), ZF): k.box(.24, .13, .09, .02, mat="paint2"); k.box(.18, .07, .105, .006, mat="glow", lv=1)
        k.hull([(s * x, y, z) for x, y, z in ((.62, 3.60, ZF - .02), (1.16, 3.60, ZF - .02), (.72, 4.12, ZF - .05), (1.06, 4.12, ZF - .05), (.62, 3.60, ZF - .34), (1.16, 3.60, ZF - .34), (.72, 4.12, ZF - .20), (1.06, 4.12, ZF - .20))], "paint2")
        with k.at(T(s * .89, 3.88, ZF - .036), Rx(-3.3)): k.box(.10, .40, .02, .004, mat="glow"); k.box(.26, .46, .012, .004, mat="yellow", lv=1)
        with k.at(T(s * .89, 4.08, ZF - .05)): P.lamp(k, .045, "red" if s < 0 else "light")
        with at(k, 3.42, s * 78, ZF): cabinet(k, .44, .40, .46, "team")


# ------------------------------------------------------------------ free lot on the outrigger
def outrigger(k):
    """Round pad for a later building, its truss and two braces back to the ring; origin at the middle of the pad."""
    R = 2.72; n = 16; back = 24.0 - RR                     # distance to the centre line of the ring
    platform(k, R, n)
    field(k, 2.28, R - .04, n, .22, lambda i: "team" if i % 4 == 2 else "paint", ph=1.0)
    trench(k, 2.20, .13)
    field(k, 1.24, 2.12, 8, .30, lambda i: "paint2" if i % 2 else "paint", ph=1.0, alt=.3)
    # empty foundation: bolt circle, sealed shaft
    k.lathe([(1.22, ZF - .01), (1.22, TOP + .02), (1.12, TOP + .03), (.94, TOP + .03), (.92, TOP - .01), (.92, ZF - .01)], (96, 28), ["paint2", "paint2", "steel", "paint2", "dark"], closed=True)
    P.bolt_ring(k, 1.05, 24, .024, z=TOP + .03)
    k.plate(circle(.91, 16), ZF - .01, ZF + .003, 0, mat="paint2"); field(k, .40, .88, 6, .16, lambda i: "paint", ph=1.0, detail=.4)
    k.plate(circle(.39, 12), ZF, TOP - .016, .006, mat="paint2")
    with k.at(T(0, 0, TOP - .016)): P.round_hatch(k, .36)
    for i in range(36):
        if i % 2: arc(k, .945, 1.0, 10 * i, 10 * i + 10, TOP + .033, "yellow")
    dashed(k, 1.72, .05, 24, .6); arc(k, 2.05, 2.08, 0, 360, mat="white")
    for a in (0, 90, 180, 270): line(k, *ang(1.30, a), *ang(2.02, a), .035, "white")
    for a in (45, 225):
        with at(k, 1.90, a, TOP - .03):
            k.plate(rrect(.62, .26, .04), 0, .042, .008, mat="paint2")
            with k.at(T(0, 0, .042)): P.text(k, "FREE", .20, "white")
    for a in (22, 112, 202, 292): stub(k, 1.86, a, ("copper", "red", "steel"), .22)
    for a in (67.5, 157.5, 247.5, 337.5):
        with at(k, 1.66, a, TOP - .012): P.hatch(k, .42, .34, .026, "paint", lv=1)
    for a in (150, 210):                                   # coils of cable that wait for the mast
        with at(k, 1.96, a, ZF + .02):
            for j in range(3): torus(k, .15 - .012 * j, .026, .03 + .045 * j, (36, 12), (10, 4), "copper" if j == 1 else "dark", 0 if j != 1 else 1)
    lamps(k, R - .10, 12, .5)
    for a in (60, 120, 240, 300): railing(k, [Vector((*ang(R - .05, a - 14 + 7 * j), TOP)) for j in range(5)], .20, .010, .3)
    for a in (90, 270):
        with at(k, R - .10, a, ZF): k.box(.60, .22, .24, .02, mat="paint2"); k.box(.52, .16, .262, .012, mat="team", side="paint2", lv=1)


def boom(k):
    """Truss that carries the outrigger, under and past the turret, with two braces; same origin as the outrigger."""
    R = 2.72; back = 24.0 - RR
    y0, y1 = -back + .5, -R + .25; w = .52; zt = ZF - .03; zb = zt - .72
    for s in (-1, 1):
        beam(k, (s * w, y0, zt - .07), (s * w, y1, zt - .07), .15, .17); beam(k, (s * w * .8, y0, zb), (s * w * .8, y1, zb), .13, .15)
        m = 3
        for i in range(m):
            a, b = y0 + (y1 - y0) * i / m, y0 + (y1 - y0) * (i + 1) / m; k.pipe([(s * w, a, zt - .1), (s * w * .8, b, zb)] if i % 2 else [(s * w * .8, a, zb), (s * w, b, zt - .1)], .042, (12, 5), "paint2")
        k.pipe([(s * .72, y0, zt - .18), (s * .72, y1 + .1, zt - .18)], .065, (16, 6), "copper" if s > 0 else "paint", collars=True)
        p, q = Vector((s * 3.30, -5.14, zt - .22)), Vector((s * 1.62, -1.95, zt - .22))              # brace from the walkway of the ring
        beam(k, p, q, .26, .30); d = (q - p)
        for t in (.12, .5, .88):
            with k.at(frame(p + d * t, d.cross(Vector((0, 0, 1))), d), T(0, 0, -.09)): k.box(.34, .38, .20, .02, mat="paint2")
        with k.at(frame(p + d * .32 + Vector((0, 0, .131)), d, (0, 0, 1))): k.box(.62, .16, .022, .006, mat="team", side="paint2")
        with k.at(frame(p + d * .68 + Vector((0, 0, .131)), d, (0, 0, 1))): P.hazard(k, .5, .12)
        k.pipe([p + Vector((0, 0, .17)), q + Vector((0, 0, .17))], .022, (10, 4), "copper", lv=1, collars=True)
    k.plate([(-.36, y0), (.36, y0), (.36, y1), (-.36, y1)], zt - .05, zt, .01, mat="dark"); deck(k, [(-.35, y0), (.35, y0), (.35, y1), (-.35, y1)], zt, .22, "paint", "paint2", .2, th=TH, detail=.6)
    for s in (-1, 1): railing(k, [(s * .48, -3.62, zt), (s * .48, -2.70, zt)], .20, .010, .3)


MODULES = {"pad": pad, "turret": turret_pad, "segA": segment("A"), "segB": segment("B"), "spoke": spoke, "build": build_pad, "outrigger": outrigger, "boom": boom}
POINTS = {"build": {"Weld": [t for _, _, t in ARMS]}}


# ------------------------------------------------------------------ simple shapes for the distance
def disc(R, n):
    return lambda k: k.loft([[(x, y, z) for x, y in circle(R, n)] for z in (ZB + .04, TOP - .012)], "paint")


def seg_far(k):
    k.loft([[(r * math.sin(math.radians(a)), r * math.cos(math.radians(a)) - RR, z) for r, z in ((RR - .80, ZB + .12), (RR + .80, ZB + .12), (RR + .80, TOP - .012), (RR - .80, TOP - .012))] for a in (-HALF, 0, HALF)], "paint")


def block(x0, x1, y0, y1, z0, z1): return lambda k: k.plate([(x0, y0), (x1, y0), (x1, y1), (x0, y1)], z0, z1, 0)


def wall_far(k):
    """Hangar wall and the three arms."""
    hz = lambda a: (3.12 - 1.35 * (abs(a - 180) / 90) ** 1.6) * .66 + .05
    k.loft([[(*ang(3.48, a), ZF), (*ang(3.64, a), ZF), (*ang(3.64, a), hz(a)), (*ang(3.48, a), hz(a))] for a in (90, 112.5, 135, 157.5, 180, 202.5, 225, 247.5, 270)], "paint")
    for a, r, tip in ARMS:
        b = Vector((*ang(r, a), ZF)); m = b + Vector((0, 0, 1.75)) + (Vector(tip) - b) * .25; t = Vector(tip) + Vector((0, 0, .28)); u = Vector((*ang(1, a + 90), 0)) * .10
        for p, q in ((b, m), (m, t)): k.hull([c + u * s + d for c in (p, q) for s in (-1, 1) for d in (Vector((0, 0, -.09)), Vector((0, 0, .09)))], "yellow")


def boom_far(k):
    block(-.60, .60, RR - 24.0 + .5, -2.47, ZF - .80, ZF - .01)(k)
    for s in (-1, 1): k.hull([(s * (x + d), y, ZF - .37 + z) for x, y in ((3.30, -5.14), (1.62, -1.95)) for d in (-.13, .13) for z in (0, .30)], "paint2")


FLAT = TOP + .045
FAR = {"pad": disc(3.68, 16), "turret": disc(1.84, 12), "segA": seg_far, "segB": seg_far, "spoke": block(-.92, .92, -(RR - 9.70), .1, ZF - .75, ZF + .015), "build": disc(3.80, 16), "outrigger": disc(2.72, 16), "boom": boom_far}
FAR3 = {"build": wall_far}
EARLY = ("pad", "turret", "segA", "segB", "build", "outrigger")


def place(m, r, a): return (m, *ang(r, a), 0, -a)


LEVELS = {1: [place("turret", RR, a) for a in range(0, 360, 60)] + [place("pad", RR, a) for a in (30, 90, 150, 210, 270)] + [place("build", RR, 330), place("outrigger", 24.0, 0), place("boom", 24.0, 0)] +
             [place("spoke", RR - 1.70, a) for a in range(0, 360, 60)] +
             [place("segA" if (i + (s > 0)) % 2 else "segB", RR, 60 * i + s * 12.1) for i in range(6) for s in (-1, 1)]}
