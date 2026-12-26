"""Shield generator, levels 1-5: a glowing core on a stack of coil rings, held between curved emitter pylons.
L1 one coil and three small horns.  L2 storey below, two coils, taller horns.  L3 six horns, capacitor banks.
L4 four coils, closed deck.  L5 a tower of six coils with a claw crown, six great horns and six secondary emitters."""
import math
from structkit_b import *

NAME = "Struct_Shield"; AO_DIST = .8; FINE = .22
GLOW = (.24, .58, 1.0)
Z0 = .30
SEG, HEADL = .42, .56                                       # arm pieces


def mul(ms):
    r = Matrix()
    for m in ms: r = r @ m
    return r


# ---------------------------------------------------------------- base
def pad(k):
    """Hexagon, corners at 0, 60 .. degrees; its middle carries the tower."""
    slab(k, ngon(1.46, 6, 0), 0, Z0, core=.06)
    for i in range(6):
        a = 60 * i + 30
        tl(k, facet(.70, 1.06, a, 29.5), Z0, .12, "paint2", .3, a + 90, .6, .018)
        tl(k, facet(1.06, 1.42, a, 29.6), Z0, .12, "team" if i % 2 else "paint", .2, a + 90, .8, .018)
        with k.at(Rz(60 * i)):
            k.hull([(x, s * y, z) for s in (-1, 1) for x, y, z in ((1.16, .11, Z0), (1.52, .15, Z0 - .10), (1.52, .13, Z0 + .03), (1.20, .10, Z0 + .10))], "paint2")
            lamps(k, [(1.36, 0, Z0 + .055)], .022)
    k.lathe([(.74, Z0 - .02), (.74, Z0 + .07), (.68, Z0 + .10), (.60, Z0 + .10)], (72, 24), ["paint2", "paint2", "steel", "dark"]); P.bolt_ring(k, .70, 30, .011, z=Z0 + .085)


def seg(k):
    """Arm between pad and pylon foot, along +X from x = 0."""
    slab(k, [(0, -.26), (SEG, -.26), (SEG, .26), (0, .26)], 0, .27, core=.05, rimw=lambda n, m: abs(n.y) > .8, win=False)
    tl(k, [(.01, -.24), (SEG - .01, -.24), (SEG - .01, -.09), (.01, -.09)], .27, .06, "paint", .2, detail=.5, gap=.010)
    tl(k, [(.01, .09), (SEG - .01, .09), (SEG - .01, .24), (.01, .24)], .27, .06, "paint", .2, detail=.5, gap=.010)
    for y, m in ((-.045, "copper"), (.0, "dark"), (.045, "copper")): k.pipe([(0, y, .295), (SEG, y, .295)], .020, (12, 5), m, collars=m == "copper")
    with k.at(T(SEG / 2, 0, .27)): k.box(.07, .20, .065, .012, mat="paint2")


def foot(k):
    """Head of an arm, carries a pylon at x = HEADL * .5."""
    p = [(0, -.26), (.10, -.36), (.38, -.36), (HEADL, -.18), (HEADL, .18), (.38, .36), (.10, .36), (0, .26)]
    slab(k, p, 0, .29, core=.05, rimw=lambda n, m: n.x < .5, win=False)
    tl(k, p, .29, .10, "team", detail=.6, gap=.022)
    with k.at(T(.28, 0, .30)): k.plate(rrect(.44, .40, .09), 0, .055, .015, mat="paint2"); P.bolts(k, [(x, y) for x in (-.17, .17) for y in (-.15, 0, .15)], .012, .065)
    for s in (-1, 1): k.pipe([(0, s * .08, .30), (.05, s * .16, .34), (.12, s * .17, .36)], .022, (12, 5), "copper"); lamps(k, [(.44, s * .22, .315)], .020)
    with k.at(T(HEADL + .003, 0, .15), Ry(90)): louvre(k, .12, .24, .02)


def apron(k):
    """Deck between two arms, middle direction 0 degrees; outer flat at x = 2.02."""
    q = facet(1.52, 2.34, 0, 30, .30)
    slab(k, q, 0, .25, core=.05, rimw=lambda n, m: n.x > .8)
    tl(k, facet(1.54, 1.92, 0, 30, .31), .25, .12, "paint2", .3, 90, .6, .018)
    tl(k, facet(1.94, 2.32, 0, 30, .31), .25, .12, "paint", .2, 90, .8, .018)
    lamps(k, [(1.94, s * .74, .29) for s in (-1, 1)], .020)
    k.pipe([(1.22, -.26, .36), (1.46, -.26, .36), (1.52, -.26, .31), (1.62, -.26, .31)], .026, (12, 5), "copper", collars=False)


def outer(k):
    """Outer deck of level 5 in front of an apron: x 2.05 to 2.62."""
    q = [(2.04, -.62), (2.40, -.62), (2.66, -.36), (2.66, .36), (2.40, .62), (2.04, .62)]
    slab(k, q, 0, .25, core=.05, rimw=lambda n, m: n.x > .3)
    tl(k, q, .25, .10, "team", detail=.6, gap=.03)
    lamps(k, [(2.52, s * .40, .28) for s in (-1, 1)], .020)


# ---------------------------------------------------------------- tower
def storey(r, h, rows, team, top=.95):
    def f(k):
        k.loft([[(x, y, z) for x, y in ngon(q, 12)] for q, z in ((r, 0), (r * top, h - .06))], "paint2"); k.plate(ngon(r * top + .05, 12), h - .09, h, .028, .02, mat="paint2")
        for i in range(12): tl(k, facet(.45, r * top + .02, 30 * i, 15), h, .10, "team" if i % 4 == 1 else "paint", .3, 30 * i + 90, .5, .012, (.016, .024))
        c = math.cos(math.pi / 12); w = 2 * r * math.sin(math.pi / 12) * .97
        for i in range(12):
            p0, p1 = Vector((*pt(r * c, 30 * i), 0)), Vector((*pt(r * top * c, 30 * i), h - .08)); t = Vector((*pt(1, 30 * i + 90), 0))
            with k.at(frame((p0 + p1) / 2, t, t.cross(p1 - p0))):
                H = (p1 - p0).length
                if i % 2 == 0:
                    k.plate(rrect(w * .82, H * .80, .05), -.02, .045, .014, mat="team" if i in team else "paint", side="paint2")
                    with k.at(T(0, 0, .045)): (louvre(k, w * .5, H * .42) if i % 4 else P.hatch(k, w * .42, H * .5))
                else:
                    k.box(w * .84, H * .78, .012, .004, mat="paint", lv=1)
                    for v in range(rows):
                        with k.at(T(0, H * ((v + .5) / rows - .5) * .66, .012)): P.windows(k, max(3, int(w * .74 / .068)), .042, .040, .026, .8)
            with k.at(Rz(30 * i + 15)):
                k.hull([(x, s * y, z) for s in (-1, 1) for x, y, z in ((r - .03, .045, 0), (r + .07, .045, 0), (r + .07, .035, .07), (r * top + .02, .03, h - .08), (r * top - .03, .03, h - .08))], "paint2")
    return f


def coil(k):
    """Coil ring of radius 1 with six clamps and spokes; a line of light on its upper side."""
    k.lathe([(.88, -.075), (.96, -.105), (1.04, -.085), (1.075, -.03), (1.075, .04), (1.03, .085), (.955, .10), (.88, .07)], (96, 36), ["paint2", "copper", "copper", "copper", "copper", "paint2", "paint2", "dark"], closed=True)
    for i in range(72):                                                                             # windings
        with k.at(Rz(5 * i), T(1.052, 0, -.012), Ry(90)): k.box(.13, .034, .030, .008, mat="copper", lv=1)
    k.lathe([(.908, .070), (.938, .086), (.930, .100), (.898, .082)], (96, 36), "glow", closed=True)
    for i in range(6):
        with k.at(Rz(60 * i)):
            k.hull([(x, s * y, z) for s in (-1, 1) for x, y, z in ((.84, .075, -.09), (.84, .075, .09), (.95, .085, .135), (1.09, .085, .10), (1.13, .080, .03), (1.13, .080, -.05), (1.07, .085, -.125), (.94, .085, -.14))], "team" if i % 2 else "paint")
            with k.at(T(1.02, 0, .121), Ry(17)): k.box(.10, .07, .014, .004, mat="dark", lv=1)
            k.hull([(x, s * y, z) for s in (-1, 1) for x, y, z in ((.16, .035, -.10), (.16, .035, .04), (.88, .028, -.035), (.88, .028, .035))], "paint2")
            k.pipe([(.20, .0, .062), (.60, .0, .062), (.86, .0, .062)], .016, (10, 4), "copper", lv=1)
        with k.at(Rz(60 * i + 30)): k.pipe([(.86, -.05, .0), (.70, -.03, .02), (.70, .03, .02), (.86, .05, .0)], .013, (8, 4), "steel", lv=1)


def spine(k):
    """Plasma column between the coils, .5 high."""
    k.lathe([(.115, 0), (.115, .5)], (32, 12), "glow")
    for z in (.0, .42): k.lathe([(.12, z), (.235, z + .005), (.235, z + .065), (.12, z + .08)], (48, 16), ["dark", "paint2", "steel"])
    for i in range(6):
        with k.at(Rz(60 * i + 30)): k.hull([(x, s * .022, z) for s in (-1, 1) for x, z in ((.165, .05), (.215, .05), (.165, .44), (.215, .44))], "paint2")
    with k.at(Rz(0)): k.pipe([(.225, 0, 0), (.225, 0, .5)], .016, (10, 4), "copper", collars=True)


def ball(k, r):
    n = 14 if k.hi else 7
    k.lathe([(max(.002, r * math.sin(math.pi * i / n)), -r * math.cos(math.pi * i / n)) for i in range(n + 1)], (40, 16), "glow")
    for q in (-38, 0, 38):                                      # field bands keep it from being a flat white disc
        c, z = r * 1.012 * math.cos(math.radians(q)), r * 1.012 * math.sin(math.radians(q))
        k.lathe([(c - .012, z - .008), (c + .004, z - .008), (c + .004, z + .008), (c - .012, z + .008)], 40, "dark", lv=1, closed=True)
    for i in range(6):
        with k.at(Rz(60 * i), Rx(90)): k.lathe([(r - .01, -.006), (r * 1.018, -.006), (r * 1.018, .006), (r - .01, .006)], 40, "dark", lv=1, closed=True)


BALL = .52                                                  # height of the core above the foot of the emitter


def core_s(k):
    """Small emitter: socket with one ball of plasma between three prongs."""
    k.lathe([(.46, 0), (.46, .06), (.38, .12), (.30, .14), (.25, .24), (.29, .27), (.29, .31), (.20, .31), (.15, .25)], (56, 20), ["paint2", "steel", "paint", "dark", "steel", "steel", "dark", "glow", "glow"])
    P.bolt_ring(k, .42, 16, .010, z=.09)
    with k.at(T(0, 0, BALL)):
        ball(k, .185)
        for a in (0, 90):                                                                          # field windings round the ball
            with k.at(Rz(a + 15), Rx(90)): k.lathe([(.222, -.010), (.240, -.012), (.240, .012), (.222, .010)], (56, 18), "copper", closed=True)
    for i in range(3):
        with k.at(Rz(120 * i + 30)):
            q = [(.26, .20), (.40, .24), (.44, .50), (.36, .74), (.22, .86), (.20, .82), (.31, .70), (.355, .50), (.32, .32)]
            wedge(k, [q[0], q[1], q[2], q[7], q[8]], .040, None, "paint2"); wedge(k, [q[2], q[3], q[6], q[7]], .036, None, "team"); wedge(k, [q[3], q[4], q[5], q[6]], .028, None, "steel")


def crown(k):
    """Great emitter: ball of plasma in a claw of six horns."""
    k.lathe([(.30, 0), (.42, .05), (.50, .16), (.50, .24), (.44, .29), (.34, .29), (.26, .20), (.18, .18)], (72, 24), ["paint2", "paint2", "steel", "paint2", "dark", "dark", "glow", "glow"])
    P.bolt_ring(k, .47, 24, .010, z=.27)
    with k.at(T(0, 0, BALL + .06)):
        ball(k, .255)
        for a in (0, 60, 120):
            with k.at(Rz(a + 30), Rx(90)): k.lathe([(.296, -.010), (.314, -.012), (.314, .012), (.296, .010)], (64, 20), "copper", closed=True)
    for i in range(6):
        with k.at(Rz(60 * i)):
            q = [(.42, .10), (.56, .16), (.66, .46), (.61, .80), (.42, 1.08), (.40, 1.03), (.53, .76), (.555, .46), (.47, .26)]
            wedge(k, [q[0], q[1], q[2], q[7], q[8]], .055, None, "paint2"); wedge(k, [q[2], q[3], q[6], q[7]], .050, None, "team" if i % 2 == 0 else "paint"); wedge(k, [q[3], q[4], q[5], q[6]], .036, None, "steel")
            with k.at(T(.60, 0, .30), Ry(72)): k.box(.13, .07, .02, .005, mat="glow", side="dark")
            k.pipe([(.50, .055, .20), (.585, .062, .46), (.55, .055, .74)], .012, (8, 4), "copper", lv=1)


# ---------------------------------------------------------------- pylons
def pylon(h, w, team="team", rings=2):
    """Curved horn: stands on the foot of an arm, bends outwards and then in over the core (local -X)."""
    def f(k):
        def P0(t): return Vector((.05 * h * math.sin(math.pi * min(1, t * 1.25)) - .40 * h * max(0, t - .35) ** 1.7 * 1.55, 0, h * (t - .10 * t ** 3)))

        def fr(t):
            d = (P0(min(1, t + .02)) - P0(max(0, t - .02))).normalized(); return P0(t), d, Vector((d.z, 0, -d.x))           # path, direction, outward normal

        def sec(t, a, b, c0, c1, hy):
            p, d, n = fr(t); ww = w * (1 - .58 * t)                                                 # outline in units of the local width
            x0, x1, y = a * ww, b * ww, hy * ww; c = min(c0, c1) * ww
            q = [(x0 + c, -y), (x1 - c, -y), (x1, -y + c), (x1, y - c), (x1 - c, y), (x0 + c, y), (x0, y - c), (x0, -y + c)]
            return [p + n * u + Vector((0, v, 0)) for u, v in q]
        m = 12 if k.hi else 5
        k.loft([sec(i / m, -.55, .50, .16, .16, .40) for i in range(m + 1)], "paint2")
        cuts = [.03, .27, .50, .72, .92]
        for j, (a, b) in enumerate(zip(cuts[:-1], cuts[1:])):                                        # armour on the back, light on the inside
            n = 4 if k.hi else 1
            k.loft([sec(a + .012 + (b - a - .024) * i / n, .44, .66, .10, .10, .46) for i in range(n + 1)], team if j % 2 == 0 else "paint")
            for s in (-1, 1):
                k.loft([[q + Vector((0, s * w * (1 - .58 * t) * .38, 0)) for q in sec(t, -.34, .34, .08, .08, .07)] for t in (a + .03, b - .03)], "paint" if j % 2 == 0 else "paint2", lv=0 if j < 2 else 1)
            if j:
                t0, t1 = a + .03, b - .03; k.loft([sec(t0 + (t1 - t0) * i / n, -.63, -.50, .04, .04, .13) for i in range(n + 1)], "glow")
        for i in range(rings):                                                                      # induction rings
            t = .27 + .23 * i; p, d, n = fr(t); r = w * (1 - .58 * t)
            with k.at(frame(p, (0, 1, 0), d)): k.lathe([(r * .74, -.035), (r * .90, -.030), (r * .90, .030), (r * .74, .035)], (40, 14), ["dark", "copper", "dark"]);
        p, d, n = fr(1.0)
        with k.at(frame(p, (0, 1, 0), d)):
            r = w * .36
            k.lathe([(r * 1.25, -.03), (r * 1.25, .03), (r * .8, .06), (r * .62, .06), (r * .55, .14), (r * .25, .24)], (28, 10), ["paint2", "steel", "dark", "glow", "glow", "glow"])
        with k.at(T(.02, 0, 0)): k.plate(rrect(w * 1.45, w * 1.15, w * .25), -.02, .07, .018, mat="paint2")
        for s in (-1, 1):
            k.pipe([P0(0) + Vector((-w * .55, s * w * .50, .03)), P0(.12) + Vector((-w * .30, s * w * .52, 0)), P0(.27) + Vector((0, s * w * .46, 0))], .018, (10, 5), "copper")
            strut(k, (-w * 1.05, s * w * .30, .0), P0(.22) + Vector((-w * .42, s * w * .22, 0)), .030, lv=0)
    return f


# ---------------------------------------------------------------- equipment
def caps(k):
    """Capacitor bank: six cells with busbars in a tray."""
    k.plate(rrect(.46, .82, .08), 0, .13, .025, .02, mat="paint2")
    for x in (-.11, .11):
        for y in (-.26, 0, .26):
            with k.at(T(x, y, .12)):
                k.lathe([(.090, 0), (.098, .015), (.098, .33), (.080, .37), (.034, .385)], (30, 12), ["dark", "team" if y == 0 else "paint", "steel", "dark", "copper"])
                for z in (.07, .17, .27):
                    with k.at(T(0, 0, z)): k.lathe([(.098, -.009), (.106, -.006), (.106, .006), (.098, .009)], 28, "dark", lv=1, closed=True)
        with k.at(T(x, 0, .505)): k.box(.040, .62, .028, .006, mat="copper")
    with k.at(T(0, .0, .50)): k.box(.25, .05, .05, .010, mat="dark")
    k.pipe([(0, 0, .53), (-.16, 0, .56), (-.30, 0, .40), (-.30, 0, .02)], .026, (12, 5), "copper", collars=True)
    with k.at(frame((.232, 0, .065), (0, 1, 0), (1, 0, 0))): louvre(k, .60, .08, .02)


def control(k):
    """Control room with windows all round."""
    p = [(-.17, -.32), (.12, -.32), (.24, -.16), (.24, .16), (.12, .32), (-.17, .32)]
    k.plate(inset(p, -.04), 0, .06, .012, mat="paint2"); z = tower(k, p, .05, .36, .88, .07, .03, roof_mat="team", win=.042)
    with k.at(T(-.04, .12, z)): P.dish(k, .10)
    with k.at(T(-.04, -.14, z)): P.mast(k, .46, .013, 2)
    with k.at(T(.10, 0, z)): P.hatch(k, .12, .16, .02, "team")


def machine(k):
    """Converter with fans beside the core."""
    k.box(.42, .74, .20, .025, .02, mat="paint2")
    for y in (-.19, .19):
        with k.at(T(0, y, .20)): P.fan(k, .15, .05)
    with k.at(T(-.13, 0, .20)): k.box(.10, .16, .12, .015, mat="paint")
    with k.at(frame((.212, 0, .10), (0, 1, 0), (1, 0, 0))): louvre(k, .56, .12, .025)


def tray(k): cable_tray(k, .56, 5, .036)
def tail(k): cable_drop(k, Z0, 5, .036)


PARTS = {"pad": pad, "seg": seg, "foot": foot, "apron": apron, "outer": outer, "st_a": storey(.86, .50, 3, (0, 4, 8)), "st_b": storey(1.20, .46, 3, (2, 6, 10)),
         "coil": coil, "spine": spine, "core_s": core_s, "crown": crown, "pylon_s": pylon(1.10, .22), "pylon_m": pylon(1.85, .27), "pylon_l": pylon(3.10, .36, rings=3),
         "caps": caps, "control": control, "machine": machine, "tray": tray, "tail": tail}

# ---------------------------------------------------------------- stand-ins for the last LOD
def far_flat(q, z, m, mat):
    """Top of a deck plate and the given sides of its rim."""
    def f(k):
        n = len(q); v = [(x, y, z) for x, y in q] + [(x, y, 0) for x, y in q]
        k.raw(v, [list(range(n))], mat, 0, None)
        if m: k.raw(v, [[i, n + i, n + (i + 1) % n, (i + 1) % n] for i in m], "paint2", 0, None)
    return f


def far_coil(k):
    n = 8; f = [[i, (i + 1) % n, n + (i + 1) % n, n + i] for i in range(n)]; c = lambda r, z: [(*pt(r, 360 * i / n), z) for i in range(n)]
    k.raw(c(1.11, -.10) + c(1.00, .10), f, "copper", 0, None); k.raw(c(1.00, .10) + c(.88, .06), f, "glow", 0, None)


def far_pylon(h, w):
    def f(k):
        P0 = lambda t: Vector((.05 * h * math.sin(math.pi * min(1, t * 1.25)) - .40 * h * max(0, t - .35) ** 1.7 * 1.55, 0, h * (t - .10 * t ** 3))); s = []
        for t in (0, .38, .72, 1):
            d = (P0(min(1, t + .02)) - P0(max(0, t - .02))).normalized(); n = Vector((d.z, 0, -d.x)); q = w * (1 - .58 * t); s.append([P0(t) - n * q * .6, P0(t) + n * q * .6 + Vector((0, q * .5, 0)), P0(t) + n * q * .6 - Vector((0, q * .5, 0))])
        k.loft(s[:3], "team"); k.loft(s[2:], "paint")
        k.hull(s[3] + [P0(1) + (P0(1) - P0(.98)).normalized() * w * .30], "glow")
    return f


def far_core(r, z, r0, h, n):
    def f(k):
        c = lambda r, z: [(*pt(r, 360 * i / n), z) for i in range(n)]; f4 = [[i, (i + 1) % n, n + (i + 1) % n, n + i] for i in range(n)]
        k.raw(c(r0, 0) + c(r0 * .8, h), f4 + [[n + i for i in range(n)]], "paint2", 0, None)
        k.raw(c(r, z) + [(0, 0, z + r), (0, 0, z - r)], [[i, (i + 1) % n, n] for i in range(n)] + [[(i + 1) % n, i, n + 1] for i in range(n)], "glow", 0, None)
    return f


FAR = {"coil": far_coil, "pylon_s": far_pylon(1.10, .22), "pylon_m": far_pylon(1.85, .27), "pylon_l": far_pylon(3.10, .36), "core_s": far_core(.22, BALL, .44, .24, 5), "crown": far_core(.30, BALL + .06, .50, .26, 7),
       "pad": (far_flat(ngon(1.46, 6, 0), Z0, range(6), "paint2"), 3), "seg": (far_flat([(0, -.26), (SEG, -.26), (SEG, .26), (0, .26)], .27, [], "paint2"), 3),
       "foot": (far_flat([(0, -.26), (.10, -.36), (.38, -.36), (HEADL, -.18), (HEADL, .18), (.38, .36), (.10, .36), (0, .26)], .29, [3], "team"), 3),
       "apron": (far_flat(facet(1.52, 2.34, 0, 30), .25, [1], "paint2"), 3), "outer": far_flat([(2.04, -.62), (2.40, -.62), (2.66, -.36), (2.66, .36), (2.40, .62), (2.04, .62)], .25, [1, 2, 3], "team")}
TRIS = dict(TRIS); TRIS[1] = TRIS[1][:2] + (330,); TRIS[2] = TRIS[2][:2] + (420,); TRIS[3] = TRIS[3][:2] + (560,); TRIS[4] = TRIS[4][:2] + (680,); TRIS[5] = TRIS[5][:2] + (840,)

#        base z, coils [(z, radius)], foot of the emitter, its scale, crown
STACK = {1: ([(.98 - .10, .56)], Z0 + .10, 1.10, False), 2: ([(.98, .78), (1.40, .64)], 1.52, 1.12, False), 3: ([(1.44, 1.02), (1.88, .86), (2.32, .70)], 2.38, .84, True),
         4: ([(1.46, 1.16), (1.90, 1.02), (2.34, .88), (2.78, .74)], 2.86, .98, True), 5: ([(1.50, 1.34), (1.96, 1.20), (2.42, 1.06), (2.88, .92), (3.34, .78)], 3.58, 1.28, True)}
ARMS = {1: (1.38, 0, 1.0), 2: (1.38, 1, 1.0), 3: (1.36, 2, 1.0), 4: (1.34, 3, 1.0), 5: (1.38, 3, 1.25)}


def layout(L):
    out = []; add = lambda p, *m: out.append((p, mul(m)))
    add("pad")
    x0, n, s = ARMS[L]; three = (60, 180, 300)
    for a in range(0, 360, 60):
        if L <= 2 and a not in three: continue
        for i in range(n): add("seg", Rz(a), T(x0 + i * SEG, 0, 0))
        x = x0 + n * SEG; add("foot", Rz(a), T(x, 0, 0), Sc(s))
        big = a in three; m = T(x + HEADL * .5 * s, 0, .345 * s)
        p, q = {1: ("pylon_s", 1.0), 2: ("pylon_m", .95), 3: ("pylon_m", 1.12) if big else ("pylon_s", 1.10), 4: ("pylon_l", .88) if big else ("pylon_m", 1.12), 5: ("pylon_l", 1.12)}[L]
        add(p, Rz(a), m, Sc(q))
    coils, zc, sc, cr = STACK[L]
    if L == 2: add("st_a", T(0, 0, Z0 + .04))
    if L >= 3: add("st_b", T(0, 0, Z0 + .04)); add("st_a", T(0, 0, Z0 + .50))
    for i, (z, r) in enumerate(coils): add("coil", T(0, 0, z), Rz(30 * (i % 2)), Sc(r))
    if L >= 2:
        z = Z0 + (.52 if L == 2 else .94)
        while z < zc: q = max(.55, min(1, (zc - z + .05) / .5)); add("spine", T(0, 0, z), Sc(1.0 if L < 4 else 1.15, None, None) if q == 1 else Sc(1, 1, q)); z += .5 * (1.15 if L >= 4 and q == 1 else 1)
    add("crown" if cr else "core_s", T(0, 0, zc), Sc(sc))
    fl = [30, 90, 150, 210, 270, 330]
    if L == 3: ap = [30, 150, 270]
    elif L >= 4: ap = fl
    else: ap = []
    for a in ap: add("apron", Rz(a))
    if L == 1: add("machine", Rz(90), T(1.0, 0, Z0 + .02), Sc(.72))
    if L == 2:
        for a in (30, 150): add("caps", Rz(a), T(1.06, 0, Z0 + .02), Sc(.70))
    if L == 3:
        for a in (30, 150): add("caps", Rz(a), T(1.76, 0, .28))
        add("control", Rz(270), T(1.66, .40, .28), Sc(.9));
    if L == 4:
        for a in (30, 150, 210, 330): add("caps", Rz(a), T(1.76, 0, .28))
        add("control", Rz(90), T(1.74, 0, .28)); add("machine", Rz(270), T(1.74, .42, .27), Sc(.62))
    if L == 5:
        for a in fl:
            if a != 270: add("outer", Rz(a))
        for a in (30, 150, 210, 330): add("caps", Rz(a), T(1.76, 0, .28), Sc(1.05)); add("core_s", Rz(a), T(2.34, 0, .27), Sc(.86))
        add("control", Rz(90), T(1.72, 0, .28), Sc(1.15)); add("core_s", Rz(90), T(2.36, 0, .27), Sc(.86)); add("machine", Rz(270), T(1.74, .42, .27), Sc(.62))
    # cables to the station
    e = 1.264 if L <= 2 else 2.03; off = 0 if L <= 2 else -.30
    for i in range(1 if L <= 2 else 2): add("tray", T(off, -e + .56 * (i + 1), Z0))
    add("tail", T(off, -e, 0))
    return out


def empties(L):
    _, z, s, cr = STACK[L]; return {"Core": (0, 0, z + s * (BALL + (.06 if cr else 0)))}
