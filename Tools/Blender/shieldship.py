"""Shield ship: a cutter built round its projector.  In the open well amidships a glowing core stands on coils, four curved emitter arms close over
it; bridge ahead, capacitor banks and radiators behind, three engines."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from hs import *
import parts as P
from asm import *

NAME = "Ship_ShieldShip"; LEN = 8.5; FINE = .100; HEAT = (-3.70, -4.35); SOOT = (-2.6, -4.0); AO_DIST = 1.0; TEX = 2048
RULES = dict(lod0=(16000, 35000))
HULL = Shell([(y, [(0, z), (d, z), (s, sz), (s, lz), (b, kz), (0, kz)]) for y, d, z, s, sz, lz, b, kz in (
    (4.05, .20, .10, .34, .00, -.12, .20, -.20),
    (3.20, .36, .24, .62, .06, -.20, .38, -.36),
    (1.75, .56, .36, .98, .10, -.28, .62, -.52),
    (.0, .66, .40, 1.14, .12, -.32, .74, -.60),
    (-1.90, .66, .40, 1.14, .12, -.32, .74, -.60),
    (-3.05, .58, .36, 1.00, .08, -.26, .64, -.50),
    (-3.45, .50, .30, .86, .04, -.22, .56, -.42))])
CY, CZ = -.10, 1.22                                              # core


def oct_(r, c=0.0, n=8, a0=22.5): return [(r * math.cos(math.radians(a0 + 360 / n * i)), c + r * math.sin(math.radians(a0 + 360 / n * i))) for i in range(n)]


def beam(k, pts, secs, mat="paint", lv=0):
    """Box girder in the plane y = 0 along (x, z) points; secs: (depth, width) per point; chamfered section."""
    out = []
    for i, ((x, z), (d, w)) in enumerate(zip(pts, secs)):
        a, b = pts[max(0, i - 1)], pts[min(len(pts) - 1, i + 1)]; t = Vector((b[0] - a[0], b[1] - a[1])).normalized(); n = Vector((t.y, -t.x)); c = min(d, w) * .22
        out.append([(x + n.x * u, v, z + n.y * u) for u, v in ((-d / 2, -w / 2 + c), (-d / 2 + c, -w / 2), (d / 2 - c, -w / 2), (d / 2, -w / 2 + c), (d / 2, w / 2 - c), (d / 2 - c, w / 2), (-d / 2 + c, w / 2), (-d / 2, w / 2 - c))])
    k.loft(out, mat, lv=lv)


def curve2(p, n):
    """Catmull-Rom through 2D points."""
    q = [Vector(x) for x in p]; q = [q[0] * 2 - q[1]] + q + [q[-1] * 2 - q[-2]]; r = []
    for i in range(n + 1):
        s = min(i / n, .99999) * (len(q) - 3); j = int(s); s -= j; a, b, c, d = q[j:j + 4]
        r.append(tuple((b * 2 + (c - a) * s + (a * 2 - b * 5 + c * 4 - d) * s * s + (b * 3 - a - c * 3 + d) * s ** 3) * .5))
    return r


ARM = [(1.18, .30), (1.52, .78), (1.62, 1.36), (1.38, 1.94), (.92, 2.28), (.50, 2.36)]


def arm(k):
    """Emitter arm along +X; stands on its own deck and leans over the core."""
    n = 18 if k.hi else 7; c = curve2(ARM, n); w = lambda t: .40 - .22 * t; d = lambda t: .34 - .18 * t
    beam(k, c, [(d(i / n) * .8, w(i / n) * .8) for i in range(n + 1)], "dark")
    N = 6
    for i in range(N):                                           # armour segments with gaps
        a, b = i / N + .008, (i + 1) / N - .012; m = max(2, 5 if k.hi else 2); s = [a + (b - a) * j / m for j in range(m + 1)]; g = curve2(ARM, 120)
        at = lambda t: g[min(120, int(round(t * 120)))]
        beam(k, [at(t) for t in s], [(d(t) * 1.04, w(t) * 1.04) for t in s], "team" if i in (1, 4) else "paint" if i % 2 == 0 else "paint2")
        t = (a + b) / 2; p, q = at(t - .02), at(t + .02); tx, tz = q[0] - p[0], q[1] - p[1]; L = math.hypot(tx, tz); nx, nz = tz / L, -tx / L
        with k.at(frame((at(t)[0] + nx * d(t) * .52, 0, at(t)[1] + nz * d(t) * .52), (0, 1, 0), (nx, 0, nz))):     # outer face
            if i in (0, 2, 3): P.vent(k, w(t) * .55, .20, .022, lv=1)
            else: P.hatch(k, w(t) * .5, .16, .014, "team" if i == 1 or i == 4 else "paint")
            P.bolts(k, [(x * w(t) * .40, y * .15) for x in (-1, 1) for y in (-1, 1)], .011, .012)
        with k.at(frame((at(t)[0] - nx * d(t) * .52, 0, at(t)[1] - nz * d(t) * .52), (0, 1, 0), (-nx, 0, -nz))):   # inner face: emitter strips
            k.box(w(t) * .50, .24, .030, .006, mat="dark", lv=0); k.box(w(t) * .24, .20, .040, .004, mat="glow", lv=0)
            for j in range(5):
                with k.at(T(0, -.09 + .045 * j, .03)): k.box(w(t) * .52, .012, .022, .003, mat="steel", lv=1)
        for s_ in (-1, 1):
            with k.at(T(at(t)[0], s_ * w(t) * .52, at(t)[1]), Rx(-90 * s_)): k.lathe([(.055, 0), (.055, .014), (.035, .02), (.032, .006), (.0001, .006)], 20, ["steel", "steel", "dark", "dark", "dark"], lv=1)
    for y in (-.13, .13): k.pipe([(x + .02, y * (1 - .45 * i / 9), z) for i, (x, z) in enumerate(curve2([(x + .19 - .03 * j, z + .02 * j) for j, (x, z) in enumerate(ARM[:5])], 9))], .020, (10, 4), "copper", bend=0, collars=k.hi)
    # emitter head
    e, f = Vector((ARM[-1][0], 0, ARM[-1][1])), Vector((0, 0, CZ + .10)); dr = (f - e).normalized()
    with k.at(frame(e + Vector((.03, 0, .0)), (0, 1, 0), dr)):
        k.lathe([(.10, -.14), (.17, -.09), (.17, .06), (.13, .10), (.13, .18), (.085, .24), (.060, .24), (.055, .14), (.0001, .14)], (36, 14), ["paint2", "team", "team", "steel", "dark", "steel", "dark", "glow", "glow"])
        for i in range(3): k.lathe([(.13, .105 + .024 * i), (.150, .112 + .024 * i), (.13, .119 + .024 * i)], 36, "copper", lv=1)
        k.lathe([(.030, .14), (.022, .34), (.002, .44)], (14, 6), "steel")
    # foot
    with k.at(T(1.20, 0, .30)):
        k.plate(rrect(.66, .62, .12), -.02, .10, .03, .03, mat="paint2"); P.bolts(k, [(x, y) for x in (-.27, .27) for y in (-.23, 0, .23)], .016, .115)
        for s in (-1, 1): k.hull([(x, s * y, z) for y in (.19, .25) for x, z in ((-.24, .08), (.26, .08), (.30, .40), (.16, .40))], "paint2")
    for s in (-1, 1): strut(k, (.86, s * .20, .42), (1.40, s * .13, 1.02), .040)


def build(k):
    k.group("hull"); HULL.body(k); y0, y1 = 4.0, -3.42

    def half(sd):
        HULL.strip(k, 0, y0, y1, .22, ["paint2"] * 3 + ["paint"], h=(.012, .028), skip=0)
        HULL.strip(k, 1, y0, y1, .36, ["paint"] * 5 + ["paint2"], h=(.018, .04), skip=0, skew=.25)
        HULL.strip(k, 2, y0, y1, .15, ["paint"] * 3 + ["paint2"] * 2, h=(.012, .03), skip=.10, lv=1)
        HULL.strip(k, 3, y0, y1, .28, ["paint2"] * 3 + ["paint"], h=(.012, .03), lv=1)
        HULL.strip(k, 4, y0, y1, .5, ["paint2"] * 3 + ["dark"], h=(.012, .03), lv=1)
        HULL.armour(k, 1, .08, .92, 3.62, 2.92, .07, "team", .25)
        HULL.armour(k, 1, .08, .92, 2.80, 2.06, .08, "paint", .25, part=lambda q: P.vent(q, .26, .16, .03, lv=1))
        HULL.armour(k, 1, .08, .92, -1.62, -2.24, .08, "paint", .25, part=lambda q: P.hatch(q, .20, .22, .018, "paint"))
        HULL.armour(k, 1, .08, .92, -2.36, -3.00, .07, "team", .25)
        HULL.armour(k, 3, .10, .90, 1.2, -.9, .07, "paint2", 0)
        for y, n in ((2.55, 7), (1.55, 7), (-1.55, 6), (-2.6, 6)):
            with k.at(HULL.on(2, .5, y, .022)): P.windows(k, n, .036, .02, .026)
        for y in (3.4, 2.05, -2.05, -3.2):
            with k.at(HULL.on(2, .5, y, .024)): P.lamp(k, .022)
    k.both(half)

    # ------------------------------------------------ bow: sensor chin, docking collar
    k.group("bow")
    k.plate(sym([(0, 4.22), (.20, 4.16), (.36, 3.98), (.36, 3.86), (0, 3.86)]), -.17, .08, .03, .03, mat="paint2")
    with k.at(T(0, 4.20, -.04), Rx(-90)):
        k.lathe([(.13, 0), (.13, .05), (.105, .075), (.085, .075), (.08, .03), (.0001, .03)], (32, 12), ["steel", "paint2", "dark", "dark", "black", "black"]); P.bolt_ring(k, .118, 12, .007, z=.06)
    k.plate(sym([(0, 3.80), (.20, 3.72), (.32, 3.1), (.32, 2.95), (0, 2.95)]), .20, .33, .03, .03, mat="paint2", slope=None)
    deck(k, sym([(0, 3.74), (.17, 3.67), (.28, 3.09), (.28, 2.99), (0, 2.99)]), .33, .2, "paint", "paint2", .3, detail=.5, th=(.016, .026))
    with k.at(T(0, 3.2, .35)): P.dome(k, .10, "paint")
    for sx in (-1, 1):
        with k.at(T(sx * .22, 3.56, .33)): P.mast(k, .34, .010, 2)

    # ------------------------------------------------ bridge
    k.group("bridge")
    q = sym([(0, 2.86), (.40, 2.78), (.62, 2.44), (.62, 1.58), (.44, 1.32), (0, 1.32)])
    slab(k, q, .30, .56, rimw=lambda n, m: True); deck(k, inset(ccw(q), .04), .56, .20, "paint", "paint2", .3, detail=.5, th=(.018, .028))
    zt = tower(k, sym([(0, 2.62), (.26, 2.58), (.42, 2.30), (.42, 1.86), (.32, 1.68), (0, 1.68)]), .57, .40, roof=.085, win=.044)
    k.plate(sym([(0, 2.44), (.15, 2.42), (.22, 2.22), (.22, 1.84), (0, 1.84)]), zt - .01, zt + .028, .01, mat="team")
    with k.at(T(0, 2.02, zt + .02)): P.dish(k, .17)
    with k.at(T(.29, 1.92, zt)): P.mast(k, .42, .011, 2)
    with k.at(T(-.29, 1.94, zt)): P.dome(k, .055)
    with k.at(T(0, 1.46, .585)): P.greebles(k, .62, .16, .10, .014, lo_min=.004)
    for sx in (-1, 1):
        with k.at(T(sx * .53, 2.06, .585)): P.tank(k, .06, .42, "paint")

    # ------------------------------------------------ projector: deck, coils, core
    k.group("well")
    o = [(1.78 * math.cos(math.radians(a)), CY + 1.62 * math.sin(math.radians(a))) for a in (18, 48, 72, 108, 132, 162, 198, 228, 252, 288, 312, 342)]
    slab(k, o, .04, .32, core=.06, rimw=lambda n, m: True)
    for i in range(8):                                           # deck in sectors, coloured at the sides
        a0, a1 = 45 * i + 1.0, 45 * i + 44.0; ri = 1.00
        q = [(ri * math.cos(math.radians(a)), CY + ri * math.sin(math.radians(a))) for a in (a0, (a0 + a1) / 2, a1)]; ro = [(1.70 * math.cos(math.radians(a)), CY + 1.54 * math.sin(math.radians(a))) for a in (a1, (a0 + a1) / 2, a0)]
        deck(k, q + ro, .32, .26 if i not in (0, 3, 4, 7) else .9, "team" if i in (0, 3, 4, 7) else "paint", "paint2", 0 if i in (0, 3, 4, 7) else .3, 45 * i + 22, detail=.6, th=(.018, .028))
    with k.at(T(0, CY, 0)):
        k.lathe([(1.02, .28), (1.02, .42), (.95, .47), (.88, .47), (.86, .40), (.80, .20), (.0001, .20)], (96, 28), ["paint2", "paint2", "steel", "dark", "dark", "dark", "dark"])
        for i in range(36):
            with k.at(Rz(10 * i + 5), T(.985, 0, .455)): k.box(.05, .055, .024, .005, mat="light" if i % 6 == 0 else "dark", lv=1)
        for i in range(24):
            with k.at(Rz(15 * i), T(.70, 0, .20)): k.box(.20, .05, .05, .008, mat="paint2" if i % 2 else "steel", lv=1)
        for i, (r, z) in enumerate(((.66, .24), (.60, .46), (.52, .66))):          # coil stack
            k.lathe([(r * .55, z), (r * 1.06, z), (r * 1.10, z + .025), (r * 1.10, z + .045), (r * .97, z + .055), (r * .97, z + .145), (r * 1.10, z + .155), (r * 1.10, z + .175), (r * .55, z + .19)], (72, 22),
                    ["paint2", "team" if i == 1 else "paint", "team" if i == 1 else "paint", "dark", "copper", "dark", "paint2", "paint2", "paint2"])
            if k.hi:
                for j in range(5): k.lathe([(r * .97, z + .062 + .018 * j), (r * .995, z + .069 + .018 * j), (r * .97, z + .076 + .018 * j)], 72, "copper", lv=1)
            for j in range(8):
                with k.at(Rz(45 * j + 22 * i), T(r * 1.03, 0, z + .10)): k.box(.10, .06, .17, .012, mat="paint2", lv=0 if j % 2 == 0 else 1)
        k.lathe([(.34, .84), (.34, .90), (.26, .95), (.20, .95)], (48, 16), ["steel", "paint2", "dark", "dark"])
    k.group("core")
    with k.at(T(0, CY, CZ)):
        n = 18 if k.hi else 8; r = .30; k.lathe([(max(.002, r * math.sin(math.pi * i / n)), -r * math.cos(math.pi * i / n)) for i in range(n + 1)], (56, 16), "glow")
        for i in range(4):
            with k.at(Rz(45 * i), Rx(90)): k.lathe([(r * 1.00, -.016), (r * 1.09, -.012), (r * 1.09, .012), (r * 1.00, .016)], (64, 16), "paint2", closed=True)
        for i in range(8):
            with k.at(Rz(45 * i), T(r * 1.09, 0, 0), Ry(90)): k.lathe([(.040, -.01), (.040, .018), (.022, .03)], (16, 6), ["steel", "steel", "light"], lv=1)
        k.lathe([(r * 1.02, -.025), (r * 1.13, -.02), (r * 1.13, .02), (r * 1.02, .025)], (72, 18), "steel", closed=True)
    for i, a in enumerate((38, 142, 218, 322)):
        k.group("arm%d" % i)
        with k.at(T(0, CY, 0), Rz(a)): arm(k)

    # ------------------------------------------------ capacitor banks, radiators
    k.group("banks")
    k.plate(sym([(0, -1.60), (.62, -1.60), (.62, -2.92), (0, -2.92)]), .34, .44, .02, .02, mat="paint2")
    for i in range(3):
        for sx in (-1, 1):
            with k.at(T(sx * .36, -1.80 - .36 * i, .44)):
                k.plate(rrect(.42, .30, .05), 0, .07, .012, mat="paint2")
                for x in (-.10, .10):
                    with k.at(T(x, 0, .05)):
                        k.lathe([(.088, 0), (.088, .20), (.078, .225), (.055, .235), (.055, .27), (.0001, .275)], (32, 9), ["paint", "paint", "steel", "dark", "copper", "copper"]); k.lathe([(.089, .08), (.092, .085), (.092, .125), (.089, .13)], 32, "team" if i % 2 == 0 else "dark", closed=True, lv=1)
                k.pipe([(-.10, 0, .32), (.10, 0, .32)], .016, (10, 4), "copper", lv=1)
    k.pipe([(0, -1.55, .50), (0, -2.75, .50)], .05, (16, 6), "copper", collars=k.hi)
    k.plate(sym([(0, -2.62), (.50, -2.62), (.58, -2.76), (.58, -2.98), (.44, -3.12), (0, -3.12)]), .42, .56, .03, .02, mat="paint2")
    deck(k, sym([(0, -2.66), (.47, -2.66), (.54, -2.78), (.54, -2.96), (.42, -3.08), (0, -3.08)]), .56, .3, "team", "team", 0, detail=.8, th=(.018, .024))
    for sx, n in ((1, "radR"), (-1, "radL")):
        k.group(n)
        with k.at(Sc(sx, 1, 1)):
            k.hull([(x, y, z) for x, y, z in ((1.0, -1.78, -.08), (1.0, -3.0, -.08), (1.0, -1.78, .12), (1.0, -3.0, .12), (1.26, -1.92, -.03), (1.26, -2.86, -.03), (1.26, -1.92, .07), (1.26, -2.86, .07))], "paint2")
            with k.at(T(1.70, -2.42, .02), Ry(-12)): radiator(k, .92, 1.10, .05, fins=20)
            for y in (-2.05, -2.75): strut(k, (1.05, y, -.16), (1.52, y, -.03), .030)
            with k.at(T(1.24, -1.86, .075)): P.lamp(k, .02)
    # ------------------------------------------------ stern
    k.group("stern")
    k.plate(sym([(0, -3.34), (.92, -3.34), (.98, -3.44), (.98, -3.66), (.84, -3.76), (0, -3.76)]), -.42, .32, .05, .05, mat="paint2")
    deck(k, sym([(0, -3.38), (.86, -3.38), (.92, -3.46), (.92, -3.63), (.80, -3.72), (0, -3.72)]), .32, .22, "paint", "paint2", .3, detail=.5, th=(.018, .028))
    for sx in (-1, 1): k.hull([(sx * x, y, z) for x, y, z in ((.36, -3.40, .34), (.86, -3.40, .34), (.40, -4.02, .40), (.78, -4.00, .36), (.40, -3.42, .46), (.80, -3.42, .43), (.44, -3.98, .46), (.74, -3.96, .42))], "team")
    for i, x in enumerate((-.58, .58)):
        k.group("eng%d" % i)
        with k.at(T(x, -3.70, .0)): P.thruster(k, .36, .72)
    k.group("eng2")
    with k.at(T(0, -3.72, -.12)): P.thruster(k, .22, .50, 12)
    k.group("belly")
    k.plate(sym([(0, 1.7), (.36, 1.4), (.52, .8), (.52, -2.2), (.34, -2.8), (0, -2.85)]), -.74, -.54, .06, .08, mat="paint2")
    for y, w in ((.7, .6), (-.5, .8), (-1.7, .6)):
        with k.at(T(0, y, -.73), Rx(180)): P.cuboid(k, .60, w, .07, 1, mat="paint")
    k.group("hull")

    def deco(sd):
        with k.at(HULL.on(1, .52, 3.27 - .13, .073, (0, -1, 0))): P.text(k, "SH-2", .15, "white")
        with k.at(HULL.on(1, .52, -2.68 - .13, .073, (0, -1, 0))): P.text(k, "CANOPY", .10, "white")
    k.both(deco)


EMPTIES = {"Engine_0": (-.58, -4.46, .0), "Engine_1": (.58, -4.46, .0), "Engine_2": (0, -4.26, -.12), "Core": (0, CY, CZ)}
