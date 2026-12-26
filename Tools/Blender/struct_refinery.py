"""Metal refinery, levels 1-5.  The site grows lot by lot round an octagonal core; small arc furnaces come first, then blast furnaces
with skip hoists, stoves, casting bed, cranes and ever taller stacks.  Built by structkit_a.py (see there)."""
from structkit_a import *

NAME = "Struct_Refinery"; AO_DIST = .9; TEX = 4096; ROUND = 1.45
AP = 1.80; TN = math.tan(math.radians(22.5))              # the core octagon
BUDGET = {1: (12000, 4000, 1000, 250), 2: (18000, 5800, 1450, 330), 3: (26000, 7800, 1950, 430), 4: (33000, 9400, 2400, 520), 5: (40000, 11000, 2800, 600)}


# ------------------------------------------------------------------ ground
def core(k):
    c = [pt(AP / math.cos(math.radians(22.5)), 22.5 + 45 * i) for i in range(8)]
    in_ = [pt(1.02, 22.5 + 45 * i) for i in range(8)]
    tiles = [([in_[i - 1], c[i - 1], c[i], in_[i]], "team" if i in (2, 6) else "paint", 45 * i + 90) for i in range(8)] + [(in_, "paint2", 0)]
    base_plate(k, c, tiles)
    for i in range(8):                                     # ring of service channels between the inner and the outer deck
        with k.at(Rz(45 * i), T(1.72, 0, D)): k.box(.05, 1.2, .012, .003, mat="dark", lv=1)
        with k.at(Rz(45 * i + 22.5), T(1.80, 0, D)): P.lamp(k, .026)


def lot(ap, team):
    def fn(k):
        y0, y1 = AP + .02, ap; w0, w1 = AP * TN - .015, ap * TN - .03
        poly = [(-w0, y0), (w0, y0), (w1, y1), (-w1, y1)]
        m = (y0 + y1) / 2 + .1; wm = (w0 + w1) / 2 + .03
        base_plate(k, poly, [([(-w0, y0), (w0, y0), (wm, m), (-wm, m)], "paint", 0), ([(-wm, m), (wm, m), (w1, y1), (-w1, y1)], "team" if team else "paint", 0)],
                   [((w1, y1), (-w1, y1))], rim_ok=lambda n, mid: n.y > -.5)
        for s in (-1, 1): k.pipe([(s * (w0 + .02), y0 + .05, .10), (s * (w1 - .02), y1 - .08, .10)], .028, (10, 5), "copper", collars=True, lv=1)
    return fn


# ------------------------------------------------------------------ stacks
def steps(k, r, z0, z1, a=200):
    """Caged ladder on a stack."""
    x, y = pt(r + .035, a); d = pt(1, a); ladder(k, (x, y, z0), (x, y, z1), .07, (*d, 0))


def stack_seg(k, r, h, n, mats, team=None):
    k.lathe([(r, 0), (r, h)], (40, 12), "scorch")
    wrap(k, r, r, .035, h - .035, n, mats, .016, .010, nu=3, lv=1)
    band(k, r, -.02, .045, .035, "paint2", (40, 12), lv=0)
    P.bolt_ring(k, r + .026, 14, .009, z=.024)
    steps(k, r + .01, 0, h)
    for a in (75, 95): x, y = pt(r + .03, a); k.pipe([(x, y, 0), (x, y, h)], .012, (8, 3), "copper" if a == 75 else "dark", lv=1)


def stack_tip(k, r, h, team="team"):
    k.lathe([(r, 0), (r, h * .72), (r * 1.20, h * .90), (r * 1.20, h), (r * .92, h), (r * .86, h * .80), (r * .80, h * .15)], (40, 14), ["team", "scorch", "scorch", "steel", "scorch", "black", "ember"])
    wrap(k, r, r, .03, h * .34, 6, "paint", .014, .008, nu=3, lv=1)
    wrap(k, r, r, h * .37, h * .70, 6, team, .018, .006, nu=3, lv=0)
    band(k, r, -.02, .045, .035, "paint2", (40, 12), lv=0)
    ring_rail_z = h * .35
    band(k, r, ring_rail_z, .025, .03, "steel")
    for a in (20, 140, 260):
        with k.at(onc(r * 1.20, a, h * .95)): P.lamp(k, .020, "light")
        x, y = pt(r * 1.12, a + 40); k.pipe([(x, y, h - .02), (x, y, h + .10)], .006, (6, 3), "steel", lv=1)


def seg_s(k): stack_seg(k, .165, .60, 5, ("paint", "paint2"))
def tip_s(k): stack_tip(k, .165, .42)
def seg_l(k): stack_seg(k, .27, .80, 6, ("paint", "paint", "paint2"))
def tip_l(k): stack_tip(k, .27, .62)


def stk_l(k):
    """Foot of a big stack: buttresses, inlet, gallery."""
    k.plate(rrect(.92, .92, .20), 0, .10, .02, mat="paint2")
    k.lathe([(.38, .08), (.36, .30), (.27, .52), (.27, 1.0)], (48, 14), ["paint2", "paint2", "scorch"])
    wrap(k, .375, .36, .11, .30, 8, ("paint", "paint2"), .02, .02, nu=2, lv=1)
    wrap(k, .27, .27, .56, .96, 6, ("paint", "paint2", "paint"), .016, .012, nu=3, lv=1)
    for i in range(4):
        with k.at(Rz(90 * i + 45)):
            k.hull([(x, s * .035, z) for s in (-1, 1) for x, z in ((.30, .09), (.50, .09), (.50, .15), (.27, .62), (.24, .62))], "paint2")
            k.hull([(x, s * .015, z) for s in (-1, 1) for x, z in ((.50, .12), (.53, .15), (.30, .66), (.27, .62))], "team", lv=1)
            with k.at(T(.47, 0, .10)): P.bolts(k, [(0, .07), (0, -.07)], .013, .016)
    with k.at(onc(.34, 180, .30)): k.box(.30, .30, .10, .02, mat="dark"); P.vent(k, .24, .20, .12, lv=1)
    gallery(k, .27, .44, .86, brackets=8); steps(k, .29, .1, .86, 245)


# ------------------------------------------------------------------ small arc furnace with its own stack; mouth towards +Y
def furnace(k):
    cy = .26
    k.plate(rrect(1.14, 1.62, .16), 0, .09, .02, mat="paint2")
    for s in (-1, 1):                                      # cradle
        k.hull([(s * x, cy + y, z) for y in (-.14, .14) for x, z in ((.30, .08), (.54, .08), (.54, .20), (.50, .46), (.42, .46))], "paint2")
        with k.at(T(s * .545, cy, .28), Ry(90 * s)): k.lathe([(.12, -.05), (.12, .03), (.09, .05), (.04, .055)], (32, 10), ["paint2", "steel", "dark"]); P.bolt_ring(k, .10, 8, .010, z=.035)
        strut(k, (s * .40, cy + .34, .10), (s * .34, cy + .22, .44), .035, lv=1)
    with k.at(T(0, cy, 0)):
        k.lathe([(.20, .10), (.36, .16), (.43, .28), (.44, .66), (.40, .72), (.37, .72)], (56, 18), ["dark", "scorch", "scorch", "scorch", "hot", "hot"])
        wrap(k, .435, .44, .30, .62, 10, ("paint", "team", "paint", "paint2", "team"), .035, .022, nu=3, phase=108, skip=(9,), lv=0)
        for z in (.27, .635): band(k, .435, z, .035, .045, "steel", (56, 16))
        k.lathe([(.43, .745), (.43, .80), (.34, .86), (.22, .90), (.22, .84), (.205, .80)], (56, 16), ["paint2", "paint2", "scorch", "steel", "dark", "hot"])    # lid, floating on the glow
        for i in range(8):
            with k.at(Rz(45 * i + 12), T(.33, 0, .80), Ry(20)): k.box(.17, .05, .06, .010, mat="paint2", lv=1)
        for i in range(12):
            with k.at(Rz(30 * i), T(.405, 0, .72)): k.box(.03, .035, .04, .004, mat="steel", lv=1)
        for i in range(3):                                 # electrodes
            x, y = pt(.105, 120 * i + 90)
            with k.at(T(x, y, .76)): k.cyl(.040, .46, (20, 7), "scorch", c=.006); k.cyl(.047, .10, 20, "copper", lv=1)
            with k.at(T(x, y, 1.12)): k.cyl(.058, .055, (20, 8), "copper", c=.008)
    k.hull([(s * .17, y, z) for s in (-1, 1) for y, z in ((cy - .14, 1.17), (cy + .16, 1.17), (cy + .16, 1.22), (cy - .40, 1.27), (cy - .40, 1.17))], "paint2")            # electrode arm
    with k.at(T(0, cy - .10, 1.235), Rx(-5)): P.vent(k, .16, .20, .025, lv=1)
    for s in (-1, 1): k.pipe([(s * .06, cy + .08, 1.22), (s * .06, cy - .2, 1.31), (s * .10, cy - .62, 1.20), (s * .12, cy - .70, .60)], .018, (10, 4), "copper", lv=1)
    # mouth with spout
    with k.at(T(0, cy + .42, .10)):
        k.hull([(s * x, y, z) for s in (-1, 1) for x, y, z in ((.19, -.06, .08), (.19, .10, .08), (.19, -.06, .40), (.15, .10, .36), (.12, .10, .40), (.12, -.06, .46))], "paint2")
        with k.at(T(0, .102, .22), Rx(-90)): k.box(.22, .20, .006, 0, mat="hot", lv=0)
        for s in (-1, 1): k.hull([(s * x, y, z) for x in (.055, .10) for y, z in ((.08, .06), (.36, -.0), (.08, .17), (.36, .11))], "scorch")
        k.hull([(x, y, z) for x in (-.06, .06) for y, z in ((.08, .04), (.36, -.02), (.08, .12), (.36, .06))], "hot")
        for s in (-1, 1): k.pipe([(s * .20, .04, .05), (s * .20, .04, .42)], .016, (8, 4), "copper", lv=1)
    # stack behind the vessel
    with k.at(T(0, -.54, 0)):
        k.box(.50, .46, .42, .03, .02, mat="paint2", corner=.06)
        for s in (-1, 1):
            with k.at(T(s * .25, 0, .24), Ry(90 * s), Rz(90)): P.vent(k, .32, .22, .025, lv=1)
        k.lathe([(.22, .40), (.165, .56), (.165, 1.0)], (40, 12), "scorch")
        wrap(k, .165, .165, .60, .97, 5, ("paint", "paint2"), .016, .010, nu=3, lv=1); band(k, .165, .56, .04, .03, "paint2", (40, 12))
        steps(k, .175, .42, 1.0, 250)
    duct(k, [(0, cy - .30, .82), (0, cy - .44, .90), (0, -.44, .74)], .095, "scorch", hoops=.12)
    k.box(.20, .20, .02, 0, mat="dark", lv=1)
    # side aggregates
    for s, w in ((-1, .22), (1, .22)):
        with k.at(T(s * .43, -.42, .09)): P.greebles(k, w, .56, .24, .020, lo_min=.012, pipes=False)
        k.pipe([(s * .43, -.12, .16), (s * .43, .0, .20), (s * .36, .06, .36)], .022, (10, 5), "copper", collars=True)
        with k.at(T(s * .50, .72, .09)): P.lamp(k, .026)


# ------------------------------------------------------------------ ore and transport
def hopper(k):
    k.plate(rrect(1.04, 1.04, .05), 0, .07, .015, mat="paint2")
    for a in range(4):
        with k.at(Rz(90 * a)):
            beam(k, (.445, .445, .06), (.445, .445, .75), .07, .07); beam(k, (-.445, .445, .12), (.445, .445, .66), .035, .045, lv=1)
            with k.at(T(.445, .445, .07)): k.box(.12, .12, .025, .006, mat="steel", lv=1)
            k.plate([(-.50, .42), (.50, .42), (.46, .50), (-.46, .50)], .74, .82, .012, mat="yellow" if a % 2 else "paint2", side="paint2")
            k.hull([(-.47, .45, .80), (.47, .45, .80), (-.20, .16, .30), (.20, .16, .30), (-.47, .41, .80), (.47, .41, .80), (-.18, .13, .30), (.18, .13, .30)], "team" if a in (0, 2) else "paint")
            for x in (-.24, 0, .24): k.hull([(x + q, y, z) for q in (-.014, .014) for y, z in ((.47, .76), (.20, .32), (.44, .76), (.17, .32))], "paint2", lv=1)
    with k.at(T(0, 0, .16)): cabinet(k, .42, .42, .18)
    heap(k, .86, .86, .20, .70, big=8, small=60, size=.10, seed=3)
    for x in (-.15, .15): beam(k, (x, -.45, .79), (x, .45, .79), .03, .05, "steel")
    with k.at(T(-.38, -.38, .07)): P.lamp(k, .026)


def hopper_l(k):
    """Ore station: two bins, toothed crusher between them; outwards is +Y."""
    k.plate(rrect(1.84, .98, .05), 0, .09, .02, mat="paint2")
    for s in (-1, 1):
        with k.at(T(s * .52, .06, 0)):
            for a in range(4):
                with k.at(Rz(90 * a)):
                    beam(k, (.345, .345, .08), (.345, .345, .85), .06, .06)
                    with k.at(T(.345, .345, .09)): k.box(.10, .10, .025, .006, mat="steel", lv=1)
                    k.hull([(-.35, .35, .86), (.35, .35, .86), (-.16, .14, .40), (.16, .14, .40), (-.35, .31, .86), (.35, .31, .86), (-.14, .11, .40), (.14, .11, .40)], ("team", "paint", "team", "paint2")[a])
                    for x in (-.18, .0, .18): k.hull([(x + q, y, z) for q in (-.012, .012) for y, z in ((.37, .82), (.17, .42), (.33, .82), (.15, .42))], "paint2", lv=1)
                    k.plate([(-.38, .32), (.38, .32), (.35, .38), (-.35, .38)], .84, .91, .010, mat="yellow" if a == 0 else "paint2", side="paint2")
            heap(k, .66, .66, .20, .80, big=6, small=40, size=.09, seed=5 + s)
            with k.at(T(0, 0, .09)): cabinet(k, .34, .34, .26, face=True)
    with k.at(T(0, -.08, .09)):                            # crusher
        k.box(.26, .70, .42, .02, mat="paint2")
        with k.at(T(0, 0, .42)): k.box(.22, .60, .03, 0, mat="black", lv=1)
        for s in (-1, 1):
            with k.at(T(s * .055, -.30, .43), Rx(-90)):
                k.cyl(.05, .60, (20, 8), "steel")
                for i in range(9):
                    for a in range(6):
                        with k.at(Rz(60 * a + 20 * i), T(.05, 0, .04 + i * .065)): k.box(.03, .025, .025, .004, mat="steel", lv=1)
        with k.at(T(0, .36, .20), Rx(-90)): k.lathe([(.15, 0), (.15, .07), (.11, .08), (.05, .08)], (32, 12), ["yellow", "steel", "dark"])
    for s in (-1, 1):
        with k.at(T(s * .84, -.42, .09)): P.lamp(k, .03)


def conveyor(k, pts, w=.20, legs=()):
    """Belt with ore on a lattice girder; pts in the YZ plane."""
    q = [Vector((0, y, z)) for y, z in pts]
    for a, b in zip(q[:-1], q[1:]):
        d = (b - a); L = d.length
        with k.at(frame(a, (1, 0, 0), Vector((1, 0, 0)).cross(d))):                              # X across, Y along, Z up
            with k.at(T(0, L / 2, -.035)): k.box(w * .86, L, .035, 0, mat="dark")
            for s in (-1, 1):
                with k.at(T(s * w / 2, L / 2, -.10)): k.box(.022, L + .02, .12, .005, mat="yellow" if s > 0 else "paint2", side="paint2")
                k.pipe([(s * w * .42, 0, -.17), (s * w * .42, L, -.17)], .011, (8, 4), "steel", lv=0)
                n = max(2, int(L / .16))
                for i in range(n):
                    y0, y1 = L * i / n, L * (i + .5) / n; k.pipe([(s * w * .45, y0, -.17), (s * w * .47, y1, -.07), (s * w * .45, L * (i + 1) / n, -.17)], .007, (6, 3), "steel", lv=1, bend=0.001)
            for i in range(int(L / .10)):
                with k.at(T(-w * .44, (i + .5) * .10, -.02), Ry(90)): k.cyl(.013, w * .88, 8, "steel", lv=1)
            rnd = random.Random(int(L * 100))
            y = .06
            while y < L - .05:                             # lumps on the belt
                r = rnd.uniform(.022, .046)
                with k.at(T(rnd.uniform(-.05, .05), y, r * .5)): rock(k, r, int(y * 1000), rnd.choice(("rock", "rock", "ore")), 0 if r > .040 else 1)
                y += r * rnd.uniform(1.1, 2.0)
    for y, z in legs:
        for s in (-1, 1): beam(k, (s * w * .8, y - .05, 0), (s * w * .46, y, z - .12), .032, .04)
        beam(k, (-w * .62, y - .02, z * .5), (w * .62, y - .02, z * .5), .025, .03, lv=1)
        k.plate([(-w, y - .12), (w, y - .12), (w, y + .02), (-w, y + .02)], 0, .025, .005, mat="dark")


def conv_a(k): conveyor(k, [(0, .34), (1.02, 1.32), (1.16, 1.34)], legs=((.62, .94),))
def conv_b(k): conveyor(k, [(0, .34), (1.05, 1.36), (2.62, 1.38)], legs=((.60, .92), (1.62, 1.38)))


def skip(L, H, legs):
    """Inclined skip hoist: lattice bridge with rails, a loaded car, winding wheels; from the origin up along +Y."""
    def fn(k):
        a, b = Vector((0, 0, .30)), Vector((0, L, H)); d = (b - a).normalized(); up = Vector((1, 0, 0)).cross(d); W = .15
        for s in (-1, 1):
            for o, m in ((0, "team"), (-.16, "paint2")): beam(k, a + Vector((s * W, 0, 0)) + up * o, b + Vector((s * W, 0, 0)) + up * o, .035, .045, m, up=up)
        n = int((b - a).length / .22)
        for i in range(n + 1):
            p, q = a + d * (b - a).length * i / n, a + d * (b - a).length * min(n, i + 1) / n
            for s in (-1, 1):
                k.pipe([p + Vector((s * W, 0, 0)), p + Vector((s * W, 0, 0)) - up * .16], .010, (8, 3), "steel", lv=1)
                if i < n: k.pipe([p + Vector((s * W, 0, 0)) - up * (.16 if i % 2 else 0), q + Vector((s * W, 0, 0)) - up * (0 if i % 2 else .16)], .011, (8, 3), "steel", lv=0)
            k.pipe([p + Vector((-W, 0, 0)), p + Vector((W, 0, 0))], .010, (8, 3), "dark", lv=0 if i % 2 else 1)
        for s in (-1, 1): k.pipe([a + Vector((s * .08, 0, 0)) + up * .035, b + Vector((s * .08, 0, 0)) + up * .035], .009, (6, 3), "steel", lv=1)
        c = a + d * (b - a).length * .46
        with k.at(frame(c + up * .05, (1, 0, 0), up)):
            k.loft([[(x, y, 0) for x, y in rrect(.20, .26, .02)], [(x, y, .15) for x, y in rrect(.24, .34, .02)]], "yellow"); heap(k, .20, .30, .05, .15, 2, 14, .05, 9)
            for x in (-.1, .1):
                for y in (-.09, .09):
                    with k.at(T(x, y, 0), Ry(90), T(0, 0, -.015)): k.cyl(.03, .03, 14, "steel", lv=1)
        k.pipe([c + up * .12, b + up * .10], .006, (6, 3), "steel", lv=1)
        for y in legs:
            z = .30 + (H - .30) * y / L
            for s in (-1, 1): beam(k, (s * .22, y, 0), (s * W, y, z - .12), .04, .05)
            for i in range(int(z / .45)): k.pipe([(-.20, y, .2 + i * .45), (.17, y, .55 + i * .45)], .010, (6, 3), "steel", lv=1)
        with k.at(T(0, .02, 0)): cabinet(k, .46, .34, .26, "team")
        with k.at(T(0, L, H)):
            k.plate([(-.24, -.10), (.24, -.10), (.24, .16), (-.24, .16)], -.05, .0, .01, mat="paint2"); railing(k, [(-.23, -.08, 0), (-.23, .15, 0)]); railing(k, [(.23, -.08, 0), (.23, .15, 0)])
            for s in (-1, 1):
                with k.at(T(s * .06, .03, .11), Ry(90), T(0, 0, -.02)): k.lathe([(.09, 0), (.075, .012), (.075, .028), (.09, .04)], (28, 10), ["yellow", "steel", "yellow"])
                beam(k, (s * .10, .03, 0), (s * .10, .03, .13), .03, .03, lv=1)
    return fn


# ------------------------------------------------------------------ blast furnace
def blast(R, H, big):
    def fn(k):
        Z = lambda t: .10 + (H - .10) * t
        k.plate([pt(R * 1.42, 22.5 + 45 * i) for i in range(8)], 0, .10, .025, mat="paint2")
        for i in range(8):
            with k.at(Rz(45 * i), T(R * 1.20, 0, .10)): P.greebles(k, R * .16, R * .5, .10, .012, lo_min=.05, pipes=False)
        zb = Z(.20); zs = Z(.30); zt = Z(.76); zc = Z(.86)
        k.lathe([(R * .98, .09), (R * .96, zb), (R * 1.08, zs), (R * .64, zt), (R * .60, zc), (R * .42, Z(.93)), (R * .42, Z(.95)), (R * .33, Z(.95)), (R * .28, Z(.93))], (64, 20),
                ["scorch", "scorch", "scorch", "scorch", "paint2", "steel", "steel", "hot", "hot"])
        wrap(k, R * .98, R * .965, .16, zb - .07, 12, ("paint2", "paint2", "dark"), .03, .025, nu=2, phase=15, lv=1)
        # glowing tuyere belt under the bustle pipe
        k.lathe([(R * .975, zb - .045), (R * .99, zb - .04), (R * .985, zb + .0), (R * .965, zb + .005)], (64, 20), "hot", closed=True)
        torus(k, R * 1.24, R * .105, zb + .11, (64, 20), (14, 6), "paint2"); 
        for i in range(12):
            a = 30 * i + 15; c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
            k.pipe([(R * 1.24 * c, R * 1.24 * s, zb + .05), (R * 1.18 * c, R * 1.18 * s, zb - .05), (R * .96 * c, R * .96 * s, zb - .05)], R * .038, (12, 4), "copper", lv=0 if i % 2 == 0 else 1)
            with k.at(Rz(30 * i), T(R * 1.24, 0, zb + .11), Rx(90)): k.lathe([(R * .11, -.014), (R * .135, -.014), (R * .135, .014), (R * .11, .014)], 24, "steel", 1, closed=True)
        # cooling staves in tiers
        n = 3 if big else 2
        for j in range(n):
            t0, t1 = j / n, (j + 1) / n; rr = lambda t: R * (1.08 + (.64 - 1.08) * t); zz = lambda t: zs + (zt - zs) * t
            wrap(k, rr(t0), rr(t1), zz(t0) + .03, zz(t1) - .035, 10, (("paint", "team"), ("paint", "paint2", "paint"), ("team", "paint"))[(j if big else 2 * j) % 3], .034, .020, nu=2, phase=18 * j, lv=0)
            band(k, rr(t1), zz(t1) - .03, .05, .05, "steel", (64, 20))
            for i in range(10):
                a = 36 * i + 18 * j + 18
                with k.at(onc(rr((t0 + t1) / 2) + .040, a, (zz(t0) + zz(t1)) / 2, (1.08 - .64) * R / (zt - zs))): 
                    if i % 3 == 0: P.hatch(k, .12, .15, .02, "paint")
                    else: P.vent(k, .10, .16, .02, lv=1)
        for i in range(6):                                 # coolant risers
            a = 60 * i + 8; k.pipe([(*pt(R * 1.10 + .03, a), zs - .02), (*pt(R * .66 + .04, a), zt - .05)], .015, (8, 4), "copper", lv=1)
        # tap holes
        for i, a in enumerate((90, 210, 330)):
            with k.at(Rz(a - 90), T(0, R * .98, 0)):
                k.hull([(s * x, y, z) for s in (-1, 1) for x, y, z in ((.15, -.10, .10), (.15, .10, .10), (.15, -.10, zb * .55 + .12), (.12, .10, zb * .55 + .06))], "paint2")
                with k.at(T(0, .102, .10 + zb * .24), Rx(-90)): k.box(.16, .13, .008, 0, mat="hot")
                k.hull([(x, y, z) for x in (-.045, .045) for y, z in ((.09, .07), (R * .46, .03), (.09, .15), (R * .46, .115))], "hot")
                for s in (-1, 1): k.hull([(s * x, y, z) for x in (.045, .09) for y, z in ((.09, .06), (R * .46, .03), (.09, .19), (R * .46, .15))], "scorch")
        # galleries and columns
        G = [(zs + (zt - zs) * .36, R * .95, R * 1.30), (zt + .02, R * .64, R * 1.08)] if big else [(zs + (zt - zs) * .52, R * .86, R * 1.22)]
        G.append((zc, R * .58, R * .92))
        for z, r0, r1 in G: gallery(k, r0, r1, z, brackets=8)
        for i in range(4):
            a = 90 * i + 45; p, q = pt(R * 1.30, a), pt(G[0][2] - .05, a); beam(k, (*p, .09), (*q, G[0][0] - .03), .06, .07)
            p2 = pt(G[-1][2] - .06, a); beam(k, (*q, G[0][0]), (*p2, zc - .03), .045, .055)
            q2 = pt(G[0][2] - .05, a + 90); k.pipe([(*p, .2), (*q2, G[0][0] - .06)], .011, (8, 3), "steel", lv=1)
        ladder(k, (*pt(R * 1.32, 285), .1), (*pt(G[0][2] + .01, 285), G[0][0] + .1), .07, (*pt(1, 285), 0)); ladder(k, (*pt(G[0][2] - .1, 300), G[0][0]), (*pt(G[-1][2], 300), zc + .1), .07, (*pt(1, 300), 0))
        # gas uptakes, crossover, downcomer into the dust catcher
        u = R * .17; top = H + (.34 if big else .22)
        for a in (0, 180) if not big else (0, 90, 180, 270):
            p, q = pt(R * .50, a + 45), pt(R * .34, a + 45); duct(k, [(*p, Z(.84)), (*p, H * .985), (*pt(R * .10, a + 45), top)], u * .80, "paint2", hoops=.13, n=(20, 7))
        with k.at(T(0, 0, top - u)): k.lathe([(u * 1.1, 0), (u * 1.5, .05), (u * 1.5, .17), (u * 1.0, .24)], (32, 12), ["paint2", "team", "paint2"])
        x, y = pt(R * 1.18, 225)
        duct(k, [(0, 0, top), (x * .75, y * .75, top - .02), (x, y, top - .30), (x, y, .95 if big else .80)], u * .9, "paint", hoops=.24)
        with k.at(T(x, y, 0)):
            k.lathe([(R * .10, .16), (R * .27, .40), (R * .27, .78 if big else .66), (u * .95, .98 if big else .82)], (36, 12), ["paint2", "team", "paint2"])
            for z in (.40, .60): band(k, R * .27, z, .03, .02)
            for i in range(3): p = pt(R * .24, 120 * i + 45); k.pipe([(*p, 0), (*p, .45)], .016, (8, 4), "steel")
        # hoist frame with the red light
        for s in (-1, 1): beam(k, (s * R * .55, -.02, zc), (s * R * .10, 0, top + .10), .035, .045, "yellow")
        with k.at(T(0, 0, top + .08)): k.box(R * .34, .10, .07, .012, mat="yellow"); P.mast(k, .30, .014, 1, lv=1)
        for i in range(4): 
            with k.at(onc(G[-1][2], 90 * i, zc - .018)): P.lamp(k, .024)
    return fn


# ------------------------------------------------------------------ hot stoves, casting bed, cranes and the rest
def stoves(k):
    k.plate(rrect(1.86, .62, .10), 0, .08, .015, mat="paint2")
    for i in range(3):
        with k.at(T((i - 1) * .60, 0, .07)):
            r = .235; h = 1.12 + .0 * i
            dome = [(r * 1.08 * math.cos(t), h + .02 + r * 1.0 * math.sin(t)) for t in [math.pi / 2 * j / (7 if k.hi else 3) * .97 for j in range(8 if k.hi else 4)]]
            k.lathe([(r * 1.10, 0), (r * 1.10, .06), (r, .08), (r, h)] + dome, (48, 14), ["paint2", "paint2", "scorch", "paint2"] + ["paint"] * (len(dome) - 1))
            wrap(k, r, r, .12, h * .50, 6, ("paint", "paint", "paint2"), .018, .012, nu=3, lv=1, phase=30 * i); wrap(k, r, r, h * .52, h * .74, 6, "team", .022, .010, nu=3, lv=1); wrap(k, r, r, h * .76, h - .02, 6, ("paint", "paint2"), .018, .012, nu=3, lv=1, phase=30)
            for z in (h * .50, h * .745, h - .01): band(k, r, z, .025, .032, "steel", (48, 14), lv=1)
            with k.at(T(0, 0, h + r + .0)): k.cyl(.05, .07, (18, 8), "steel", c=.01); k.cyl(.075, .02, 18, "dark", lv=1)
            with k.at(onc(r + .01, 90, .24)): P.round_hatch(k, .085)
            with k.at(onc(r + .015, 270, .28)): k.cyl(.08, .10, (20, 8), "copper", c=.01); P.bolt_ring(k, .066, 8, .008, z=.10)
            steps(k, r + .02, .05, h, 60)
    duct(k, [(-.92, .30, .92), (.92, .30, .92)], .060, "copper", hoops=.15)                          # hot blast main
    for i in range(3): duct(k, [((i - 1) * .60, .30, .92), ((i - 1) * .60, .16, .92)], .045, "copper", hoops=.2, lv=1)
    k.pipe([(.92, .30, .92), (.92, .30, .06)], .055, (16, 6), "copper", collars=True); k.pipe([(-.92, .30, .92), (-.92, .30, .06)], .055, (16, 6), "copper", collars=True)
    k.plate([(-.86, -.10), (.86, -.10), (.86, .10), (-.86, .10)], 1.24, 1.26, .004, mat="dark", lv=1)
    with k.at(T(0, -.30, .08)): 
        for i in range(4):
            with k.at(T((i - 1.5) * .40, 0, 0)): P.cuboid(k, .22, .10, .16, i, lv=1)


def moulds(nx, ny, w, l, seed):
    """Casting bed: a runner of liquid metal along Y feeds rows of moulds; the older ones already glow dull."""
    def fn(k):
        k.plate(rrect(w, l, .05), 0, .07, .012, mat="dark")
        for s in (-1, 1):
            with k.at(T(s * (w / 2 - .03), 0, .06)): k.box(.05, l * .96, .09, .012, mat="paint2")
        with k.at(T(0, 0, .06)): k.box(.13, l * .98, .085, .010, mat="scorch")
        with k.at(T(0, 0, .13)): k.box(.075, l * .97, .022, 0, mat="hot")
        pw, pl = (w / 2 - .14) / nx, l * .94 / ny; rnd = random.Random(seed)
        for s in (-1, 1):
            for j in range(ny):
                y = -l * .47 + pl * (j + .5)
                for i in range(nx):
                    x = s * (.085 + pw * (i + .5)); q = rnd.random(); m = "hot" if q < .50 else "ember" if q < .85 else "ingot"
                    with k.at(T(x, y, .06)):
                        k.box(pw * .90, pl * .84, .065, .008, mat="scorch", lv=1)
                        with k.at(T(0, 0, .03)): k.box(pw * .70, pl * .56, .050, .010, mat=m, lv=1)
                if not k.hi:
                    with k.at(T(s * (.085 + pw * nx / 2), y, .06)): k.box(pw * nx * .96, pl * .84, .072, .008, mat="hot", lv=-1)
    return fn


def gantry(k):
    """Travelling crane over the casting bed with a ladle of melt."""
    W = .82; H = 1.28
    for s in (-1, 1):
        with k.at(T(s * W, 0, 0)): k.box(.12, 1.30, .05, .01, mat="dark"); k.box(.03, 1.30, .075, .005, mat="steel", lv=1)
        for y in (-.24, .24):
            beam(k, (s * W, y, .10), (s * W, y * .45, H - .06), .07, .08, "yellow")
            with k.at(T(s * W, y, .05)): k.box(.13, .22, .10, .02, mat="paint2")
        k.pipe([(s * W, -.20, .42), (s * W, .20, .42)], .018, (10, 4), "yellow"); k.pipe([(s * W, -.20, .42), (s * W, .12, H - .1)], .012, (8, 3), "steel", lv=1)
        with k.at(T(s * (W - .01), .0, H - .30)): k.box(.10, .16, .16, .02, mat="paint2", lv=1)
    for y in (-.11, .11):
        with k.at(T(0, y, H - .07)): k.box(W * 2 + .16, .075, .15, .014, mat="yellow"); k.box(W * 2, .03, .165, .004, mat="steel", lv=1)
    for s in (-1, 1):
        with k.at(T(s * (W + .02), 0, H - .07)): k.box(.12, .34, .13, .02, mat="paint2")
        with k.at(T(s * W, .0, H + .06)): P.lamp(k, .03, "warm")
    with k.at(T(-.16, 0, H + .08)):                       # trolley
        k.box(.34, .34, .12, .02, mat="paint2"); k.plate(rrect(.26, .26, .04), .11, .16, .012, mat="team", side="paint2")
        with k.at(T(0, 0, -.02), Ry(90), T(0, 0, -.12)): k.cyl(.07, .24, (20, 8), "dark", lv=1)
        with k.at(T(0, 0, .16)): P.vent(k, .16, .16, .02, lv=1)
    for x in (-.06, .06): k.pipe([(-.16 + x, 0, H + .06), (-.16 + x, 0, .80)], .007, (6, 3), "steel")
    with k.at(T(-.16, 0, .38)):
        k.lathe([(.10, .0), (.16, .04), (.195, .36), (.215, .37), (.215, .41), (.175, .41), (.170, .35)], (40, 14), ["scorch", "scorch", "paint2", "paint2", "steel", "scorch", "hot"])
        band(k, .17, .16, .05, .03, "paint2", (40, 14)); k.box(.50, .04, .04, .01, mat="yellow", lv=1)
        for s in (-1, 1): k.pipe([(s * .215, 0, .20), (s * .215, 0, .44), (s * .06, 0, .48)], .014, (10, 4), "yellow", lv=0)


def silos(k):
    k.plate(rrect(1.40, .78, .12), 0, .08, .015, mat="paint2")
    for s in (-1, 1):
        with k.at(T(s * .35, 0, 0)):
            k.lathe([(.08, .16), (.28, .42), (.30, .44), (.30, 1.40), (.12, 1.56), (.10, 1.60)], (48, 14), ["scorch", "paint2", "paint2", "paint", "steel"])
            wrap(k, .30, .30, .46, .90, 7, ("paint", "paint", "paint2"), .018, .012, nu=3, lv=1); wrap(k, .30, .30, .92, 1.36, 7, ("team", "paint") if s > 0 else ("paint", "team"), .018, .012, nu=3, lv=1, phase=25)
            for z in (.44, .90, 1.36): band(k, .30, z, .03, .030, "steel", (48, 14), lv=1)
            for i in range(4): p = pt(.27, 90 * i + 45); beam(k, (*p, .07), (*p, .50), .05, .05)
            steps(k, .32, .1, 1.4, 270)
            with k.at(T(0, 0, 1.60)): k.cyl(.12, .05, (24, 10), "dark", c=.01)
            ring_rail(k, .27, 1.42, .10, posts=10)
        k.pipe([(s * .35, 0, .10), (s * .35, 0, .22)], .05, (14, 6), "steel")
    duct(k, [(-.35, 0, 1.68), (.35, 0, 1.68)], .055, "paint2", hoops=.12)
    k.plate([(-.40, -.07), (.40, -.07), (.40, .07), (-.40, .07)], 1.44, 1.46, .004, mat="dark", lv=1)
    k.pipe([(.35, .02, 1.70), (.62, .30, 1.60), (.62, .34, .05)], .035, (12, 5), "copper", collars=True)


def cabin(k):
    """Control tower of the works."""
    k.plate(rrect(.66, .62, .10), 0, .06, .012, mat="paint2")
    k.loft([[(x, y, .05) for x, y in rrect(.54, .50, .07)], [(x, y, .62) for x, y in rrect(.46, .42, .06)]], "paint")
    tower(k, rrect(.56, .52, .08), .60, .32, .94, .07, .035, "paint2", "team", .050)
    for a, l in ((0, .25), (90, .27), (180, .25), (270, .27)):
        with k.at(Rz(a), T(0, -l + .02, .32), Rx(86)):
            with k.at(T(0, .14, 0)): P.windows(k, 5, .046, .040, .026, .8)
            with k.at(T(0, .04, 0)): P.windows(k, 5, .046, .040, .026, .6)
            with k.at(T(.0, -.12, .0)): P.hatch(k, .16, .20, .02, "team") if a == 0 else P.vent(k, .24, .14, .02, lv=1)
    with k.at(T(0, 0, .92)):
        with k.at(T(-.12, .08, 0)): P.dish(k, .13)
        with k.at(T(.14, -.10, 0)): P.mast(k, .42, .012, 2)
        with k.at(T(-.10, -.12, 0)): P.vent(k, .16, .14, .03, lv=1)
    k.pipe([(.26, .20, .05), (.26, .20, .50), (.20, .16, .58)], .02, (10, 5), "copper", lv=1)


def filters(k):
    """Gas cleaning between the big stacks."""
    k.plate(rrect(.84, .74, .10), 0, .07, .015, mat="paint2")
    for x in (-.32, .32):
        for y in (-.27, .27): beam(k, (x, y, .06), (x, y, .46), .05, .05)
    for i in range(2):
        for j in range(2):
            x, y = (i - .5) * .36, (j - .5) * .32
            k.loft([[(x + u, y + v, .14) for u, v in rrect(.07, .07, .01)], [(x + u, y + v, .44) for u, v in rrect(.34, .30, .02)]], "scorch"); k.pipe([(x, y, .05), (x, y, .16)], .025, (12, 5), "copper")
    with k.at(T(0, 0, .43)): cabinet(k, .76, .66, .48, "team")
    for s in (-1, 1): duct(k, [(s * .34, 0, .74), (s * .50, 0, .74), (s * .62, -.02, .60)], .085, "paint2", hoops=.1)
    k.pipe([(-.20, .36, .05), (-.20, .36, .70), (-.20, .28, .74)], .03, (12, 5), "copper", collars=True)


def scrubber(k):
    """Venturi scrubber and pump skid."""
    k.plate(rrect(.74, .70, .10), 0, .07, .015, mat="paint2")
    with k.at(T(-.08, .06, .05)):
        k.lathe([(.22, 0), (.24, .06), (.24, .70), (.12, .92), (.12, 1.05), (.18, 1.18), (.18, 1.28), (.08, 1.34)], (44, 14), ["paint2", "scorch", "paint2", "scorch", "paint", "steel", "paint2"])
        wrap(k, .24, .24, .09, .66, 6, ("paint", "team", "paint2"), .020, .014, nu=3, lv=1)
        for z in (.07, .66, 1.02): band(k, .24 if z < .9 else .12, z, .03, .03, "steel", (44, 14), lv=1)
        steps(k, .25, 0, .7, 200)
    duct(k, [(-.08, .06, 1.32), (.10, -.02, 1.36), (.26, -.10, 1.16), (.26, -.10, .10)], .060, "copper", hoops=.2)
    for i in range(2):
        with k.at(T(.10 + i * .0, -.26 + i * .0, .07)) if i == 0 else k.at(T(-.24, -.26, .07)): P.cuboid(k, .22, .14, .16, 1 + 4 * i, mat="paint2"); 


def fins(k):
    """Slag cooler: tall fins over a bed that still glows."""
    k.plate(rrect(1.02, .60, .08), 0, .08, .015, mat="paint2")
    with k.at(T(0, 0, .075)): k.box(.86, .46, .03, 0, mat="hot")
    n = 8
    for i in range(n):
        with k.at(T(-.40 + .80 * i / (n - 1), 0, .12)):
            k.box(.030, .52, .44, .006, mat="scorch"); 
            for s in (-1, 1):
                with k.at(T(0, s * .235, 0)): k.box(.050, .05, .47, .008, mat="paint2", lv=1)
    for s in (-1, 1):
        k.pipe([(-.48, s * .17, .60), (.48, s * .17, .60)], .024, (12, 5), "copper", collars=True)
        with k.at(T(s * .47, 0, .07)): k.box(.06, .56, .50, .015, mat="team", side="paint2")


def coils(k):
    """Finished goods: coils of strip and bundles of bar."""
    k.plate(rrect(1.10, .62, .06), 0, .035, .008, mat="dark")
    for i in range(3):
        with k.at(T(-.36 + .26 * i, -.13, .165), Rx(90), T(0, 0, -.12)):
            k.lathe([(.13, 0), (.13, .24), (.055, .24), (.055, 0)], (40, 14), ["ingot", "ingot", "dark", "ingot"], closed=True)
            for z in (.05, .19): k.lathe([(.133, z), (.133, z + .015), (.12, z + .015), (.12, z)], 40, "dark", 1, closed=True)
            for j in range(5): k.lathe([(.07 + j * .012, -.002), (.074 + j * .012, -.002), (.074 + j * .012, .242), (.07 + j * .012, .242)], 36, "steel", 1, closed=True)
    with k.at(T(-.23, -.13, .39), Rx(90), T(0, 0, -.12)): k.lathe([(.13, 0), (.13, .24), (.055, .24), (.055, 0)], (40, 14), ["gold", "gold", "dark", "gold"], closed=True)
    for q in range(2):
        for i in range(4):
            for j in range(3 - q):
                with k.at(T(-.38 + .12 * i, .17, .035 + j * .072 )) if q == 0 else k.at(T(.20 + .10 * i, .17, .035 + j * .072)): k.box(.095, .24, .064, .010, mat="ingot" if q == 0 else "gold", lv=1)
    if not k.hi:
        with k.at(T(-.20, .17, .035)): k.box(.47, .24, .215, .006, mat="ingot", lv=-1)
        with k.at(T(.35, .17, .035)): k.box(.40, .24, .143, .006, mat="gold", lv=-1)
    with k.at(T(.42, -.13, .035)): P.cuboid(k, .16, .26, .16, 1, mat="yellow")


def tower_crane(k):
    H = 3.70; w = .20
    k.plate(rrect(.66, .66, .12), 0, .12, .02, mat="paint2"); k.box(.40, .40, .30, .03, mat="paint2", corner=.05)
    for a in range(4):
        with k.at(Rz(90 * a + 45)): strut(k, (.40, 0, .12), (.15, 0, .62), .035, lv=0)
    truss(k, (0, 0, .28), (0, 0, H), w, .017, n=15, mat="yellow", core=None)
    ladder(k, (0, .02, .3), (0, .02, H), .07, (0, 1, 0))
    with k.at(T(0, 0, H), Rz(0)):
        k.lathe([(.16, -.03), (.19, 0), (.19, .06), (.16, .08)], (36, 12), ["dark", "steel", "paint2"])
        k.box(.24, .34, .22, .02, mat="paint2")
        with k.at(T(.20, .10, .0)): tower(k, rrect(.18, .22, .03), 0, .26, .95, .05, .02, "paint", "team", .045)
        truss(k, (0, .12, .20), (0, 1.95, .20), .15, .012, n=11, mat="yellow", core=None); truss(k, (0, -.12, .20), (0, -.80, .20), .15, .012, n=4, mat="yellow", core=None)
        with k.at(T(0, -.70, .02)): k.box(.26, .26, .26, .02, mat="team", side="paint2"); P.hazard(k, .2, .05)
        for s in (-1, 1): beam(k, (s * .07, 0, .22), (0, .02, .72), .03, .035, "yellow")
        k.pipe([(0, .02, .72), (0, 1.30, .30)], .009, (6, 3), "steel"); k.pipe([(0, .02, .72), (0, -.72, .30)], .009, (6, 3), "steel"); k.pipe([(0, .02, .72), (0, .70, .29)], .007, (6, 3), "steel", lv=1)
        with k.at(T(0, .02, .72)): P.lamp(k, .03, "red")
        with k.at(T(0, 1.42, .08)): k.box(.16, .20, .06, .012, mat="paint2")
        for x in (-.03, .03): k.pipe([(x, 1.42, .08), (x, 1.42, -1.30)], .006, (6, 3), "steel")
        with k.at(T(0, 1.42, -1.42)): k.box(.10, .08, .12, .012, mat="yellow"); k.box(.34, .06, .03, .006, mat="dark"); 
        with k.at(T(0, 1.42, -1.60), Rx(90), T(0, 0, -.12)): k.lathe([(.13, 0), (.13, .24), (.055, .24), (.055, 0)], (40, 14), ["ingot", "ingot", "dark", "ingot"], closed=True)


def bridge(k):
    """Closed conveyor gallery between the two blast furnaces, along +Y."""
    L = 1.80
    k.loft([[(x, y, z) for x, z in ((-.13, 0), (.13, 0), (.15, .10), (.13, .24), (-.13, .24), (-.15, .10))] for y in (0, L)], "paint")
    n = 7
    for i in range(n + 1):
        with k.at(T(0, L * i / n, 0)): k.loft([[(x * 1.10, q, z) for x, z in ((-.14, -.02), (.14, -.02), (.16, .10), (.14, .262), (-.14, .262), (-.16, .10))] for q in (-.022, .022)], "team" if i % 3 == 0 else "paint2", lv=0 if i % 2 == 0 or i == n else 1)
    for s in (-1, 1):
        for i in range(n):
            with k.at(frame((s * .142, L * (i + .5) / n, .17), (0, s, 0), (s, 0, .14))): P.windows(k, 3, .045, .036, .022, .8)
        k.pipe([(s * .09, .02, -.06), (s * .09, L - .02, -.06)], .016, (10, 4), "steel")
        for i in range(n * 2): k.pipe([(s * .09, L * i / n / 2, -.06 * (i % 2)), (s * .09, L * (i + 1) / n / 2, -.06 * ((i + 1) % 2))], .008, (6, 3), "steel", lv=1)
    with k.at(T(0, L * .5, .245)): P.vent(k, .14, .4, .03, lv=1)


def pipes(k):
    """Pipe rack along Y."""
    L = 1.5
    for i in range(3):
        y = -L / 2 + .06 + (L - .12) * i / 2
        for s in (-1, 1): beam(k, (s * .20, y, 0), (s * .20, y, .52), .05, .05, up=(1, 0, 0))
        for z in (.26, .48): beam(k, (-.23, y, z), (.23, y, z), .045, .05)
    for z, ms in ((.31, ("copper", "steel", "paint2", "copper")), (.55, ("paint", "copper", "steel", "team"))):
        for j, m in enumerate(ms):
            r = (.034, .026, .042, .026)[j]; x = -.14 + j * .095
            k.pipe([(x, -L / 2, z - .012 + r), (x, L / 2, z - .012 + r)], r, (14, 5), m, collars=True)


MODULES = {"core": core, "lotA": lot(2.40, True), "lotB": lot(2.70, False), "lotC": lot(2.95, True), "lotD": lot(3.15, False),
           "furnace": furnace, "segS": seg_s, "tipS": tip_s, "stkL": stk_l, "segL": seg_l, "tipL": tip_l, "hopper": hopper, "hopperL": hopper_l, "convA": conv_a, "convB": conv_b,
           "skipM": skip(1.42, 2.42, (.55, 1.05)), "skipL": skip(1.42, 3.72, (.45, .95)), "blastM": blast(.60, 2.20, False), "blastL": blast(.70, 3.45, True),
           "stoves": stoves, "cast": moulds(3, 7, 1.40, 1.18, 4), "castS": moulds(3, 3, .96, .50, 8), "gantry": gantry, "silos": silos, "cabin": cabin, "filters": filters, "scrubber": scrubber,
           "fins": fins, "coils": coils, "towerCrane": tower_crane, "bridge": bridge, "pipes": pipes}
def lot_far(ap):
    y0, y1 = AP + .02, ap; w0, w1 = AP * TN - .015, ap * TN - .03
    return lambda k: k.plate([(-w0, y0), (w0, y0), (w1, y1), (-w1, y1)], 0, D - .002, 0)


FAR = {"core": lambda k: k.plate([pt(AP / math.cos(math.radians(22.5)), 22.5 + 45 * i) for i in range(8)], 0, D - .002, 0), "lotA": lot_far(2.40), "lotB": lot_far(2.70), "lotC": lot_far(2.95), "lotD": lot_far(3.15)}
S_ = far_shape
_stk = lambda R, H: S_(("p", [(R * 1.20, 0), (R * 1.12, .10 + (H - .10) * .30), (R * .72, .10 + (H - .10) * .76), (R * .36, .10 + (H - .10) * .95), (.001, .10 + (H - .10) * .95)], 6),
                       ("t", [(-R * .84, -R * .84, .2), (-R * .84, -R * .84, H), (0, 0, H + .1)], R * .17))
FAR3 = {"segS": S_(("p", [(.18, 0), (.18, .60)], 5)), "tipS": S_(("p", [(.18, 0), (.20, .42), (.001, .40)], 5)), "segL": S_(("p", [(.29, 0), (.29, .80)], 6)), "tipL": S_(("p", [(.29, 0), (.33, .62), (.001, .58)], 6)),
        "stkL": S_(("p", [(.46, 0), (.29, .55), (.29, 1.0)], 6)), "blastM": _stk(.60, 2.20), "blastL": _stk(.70, 3.45),
        "furnace": S_(("p", [(.46, 0), (.45, .78), (.001, .92)], 6, 0, .26), ("b", -.26, .26, -.80, -.28, 0, .98)), "stoves": S_(*[("p", [(.26, 0), (.26, 1.17), (.001, 1.42)], 5, x, 0) for x in (-.6, 0, .6)]),
        "silos": S_(*[("p", [(.31, 0), (.31, 1.40), (.001, 1.60)], 5, x, 0) for x in (-.35, .35)]), "hopper": S_(("b", -.50, .50, -.50, .50, 0, .84)), "hopperL": S_(*[("b", x - .38, x + .38, -.32, .44, 0, .95) for x in (-.52, .52)]),
        "cabin": S_(("b", -.28, .28, -.26, .26, 0, .93)), "cast": S_(("b", -.70, .70, -.59, .59, 0, .12)), "castS": S_(("b", -.48, .48, -.25, .25, 0, .12)),
        "towerCrane": S_(("b", -.10, .10, -.10, .10, .1, 3.75), ("b", -.075, .075, -.55, 1.95, 3.84, 3.97), ("b", -.14, .14, -.84, -.56, 3.70, 4.0), ("b", .02, .30, -.03, .22, 3.62, 3.98))}
FAR2 = ("towerCrane",)
POINTS = {"tipS": {"Smoke": [(0, 0, .44)]}, "tipL": {"Smoke": [(0, 0, .64)]}}
G = D - .035                                              # things stand on the frame, the plates of the deck close up round them


def unit(x, y, turn, segs):
    """Small furnace with a stack of so many segments."""
    q = T(x, y, G) @ Rz(turn) @ T(0, -.54, 1.0); p = q.translation
    return [("furnace", x, y, G, turn)] + [("segS", p.x, p.y, p.z + .60 * i, turn) for i in range(segs)] + [("tipS", p.x, p.y, p.z + .60 * segs, turn)]


def stack(x, y, turn, segs): return [("stkL", x, y, G, turn)] + [("segL", x, y, G + 1.0 + .80 * i, turn) for i in range(segs)] + [("tipL", x, y, G + 1.0 + .80 * segs, turn)]


def lots(ap, *dirs): return [("lot" + ap, 0, 0, 0, a - 90) for a in dirs]
def out(m, r, a, turn=-90, z=G): return (m, *pt(r, a), z, a + turn)


LEVELS = {
    1: [("core", 0, 0, 0, 0)] + unit(-.55, -.22, 0, 0) + [("castS", -.55, .84, G, 0), ("hopper", 1.02, .04, G, 0), ("convA", .62, .04, G, 90), ("cabin", .72, -1.12, G, 0), ("coils", .72, 1.12, G, 0, .8)],
    2: [("core", 0, 0, 0, 0)] + lots("A", 0, 180) + unit(-1.24, -.22, 0, 1) + unit(.04, -.22, 0, 1) + [("castS", -1.20, .84, G, 0), ("castS", .04, .84, G, 0), ("hopper", 1.76, .04, G, 0), ("convB", 1.36, .04, G, 90),
        ("cabin", 1.00, -1.12, G, 0), ("fins", -.60, -1.40, G, 0), ("coils", .10, 1.44, G, 0, .9), ("scrubber", 1.12, .98, G, 90, .8)],
    3: [("core", 0, 0, 0, 0)] + lots("A", 0, 180) + lots("B", 90, 45) + [("blastM", 0, 0, G, 0)] + unit(1.62, -.10, -90, 2) + unit(-1.62, -.10, 90, 2) + stack(1.02, -1.10, 180, 1) +
       [("cast", 0, 1.92, G, 0), out("hopperL", 2.12, 45), out("skipM", 1.66, 45, 90), ("stoves", -.18, -1.36, G, 0, .92), ("cabin", -1.16, 1.02, G, 45)],
    4: [("core", 0, 0, 0, 0)] + lots("A", 0, 180) + lots("B", 90, 45) + lots("C", 270, 135) + [("blastM", 0, 0, G, 0)] + unit(1.62, -.10, -90, 2) + unit(-1.62, -.10, 90, 2) + stack(.78, -2.38, 180, 2) + stack(-.78, -2.38, 0, 2) +
       [("cast", 0, 1.92, G, 0), ("gantry", 0, 1.86, G, 0), out("hopperL", 2.12, 45), out("skipM", 1.66, 45, 90), ("stoves", 0, -1.36, G, 0), out("silos", 2.42, 135), ("cabin", -1.12, 1.08, G, 45), ("filters", 0, -2.38, G, 0), ("scrubber", 1.26, -1.06, G, 90, .9)],
    5: [("core", 0, 0, 0, 0)] + lots("A", 0, 180) + lots("B", 90, 45) + lots("C", 270, 135) + lots("D", 225, 315) + [("blastL", 0, 0, G, 0), out("blastM", 2.36, 315, -90)] + unit(1.62, -.06, -90, 3) + unit(-1.62, -.06, 90, 3) + stack(.62, -2.44, 180, 4) +
       stack(-.78, -2.38, 0, 4) + [("cast", 0, 1.92, G, 0), ("gantry", 0, 1.86, G, 0), out("hopperL", 2.12, 45), out("skipL", 1.66, 45, 90), ("stoves", -.10, -1.36, G, 0, .92), out("silos", 2.42, 135), ("cabin", -1.12, 1.08, G, 45), ("filters", -.08, -2.38, G, 0, .8),
        out("towerCrane", 2.42, 225, -164) + (.88,), out("coils", 2.86, 225, -90), out("bridge", .56, 315, -90, G + 2.02)],
}
