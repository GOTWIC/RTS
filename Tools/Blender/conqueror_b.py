"""Conqueror, second design: stag beetle.  Two long one-piece mandibles, an armoured boarding ramp between them, round drop pods in
cradles along a narrow hull, two big engine nacelles on pylons."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from hs import *
import parts as P
from asm import *

NAME = "Ship_Conqueror_B"; LEN = 10.0; HEAT = (-4.15, -5.0); SOOT = (-2.6, -4.4)
HULL = Shell([(y, [(0, z), (d, z), (s, sz), (s, lz), (b, kz), (0, kz)]) for y, d, z, s, sz, lz, b, kz in (
    (2.20, .74, .36, 1.12, .06, -.22, .74, -.46),
    (1.40, .92, .52, 1.42, .14, -.32, .98, -.66),
    (-.20, .88, .60, 1.38, .16, -.36, .98, -.74),
    (-2.40, .84, .60, 1.34, .16, -.36, .94, -.74),
    (-3.50, .76, .50, 1.16, .10, -.28, .80, -.60))])
# mandible: centre line x, y; half width; half height
MAN = [(1.30, 1.72, .46, .40), (1.92, 2.12, .47, .40), (2.42, 2.72, .45, .38), (2.62, 3.44, .41, .34), (2.46, 4.12, .36, .30), (2.04, 4.68, .30, .25), (1.52, 5.06, .22, .19), (1.10, 5.26, .11, .11)]


def curve(n=3):
    """Smooth stations along the mandible with outward normals."""
    pts = []
    for i in range(len(MAN) - 1):
        p = [Vector(MAN[max(0, min(len(MAN) - 1, i + d))]) for d in (-1, 0, 1, 2)]
        for j in range(n):
            t = j / n; pts.append(.5 * (2 * p[1] + (p[2] - p[0]) * t + (2 * p[0] - 5 * p[1] + 4 * p[2] - p[3]) * t * t + (3 * p[1] - p[0] - 3 * p[2] + p[3]) * t ** 3))
    pts.append(Vector(MAN[-1])); out = []
    for i, p in enumerate(pts):
        d = pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]; n_ = Vector((d.y, -d.x)).normalized()
        out.append((Vector((p.x, p.y)), n_, p.z, p.w))
    return out


def mandible(k):
    st = curve(); at = lambda s, u, z: (s[0].x + s[1].x * s[2] * u, s[0].y + s[1].y * s[2] * u, z)
    sec = lambda s, g=0: [at(s, 1 + g, -s[3] * .45), at(s, 1 + g, s[3] * .45), at(s, .50, s[3]), at(s, -.55, s[3] * .92), at(s, -1, s[3] * .40), at(s, -1, -s[3] * .40), at(s, -.55, -s[3] * .92), at(s, .50, -s[3])]
    k.loft([sec(s) for s in st[::1 if k.hi else 2]] + ([] if k.hi or len(st) % 2 else [sec(st[-1])]), "paint2")
    # armour: outer flank and top, in overlapping segments
    n = len(st)
    for i, j in ((1, 4), (4, 7), (7, 10), (10, 13), (13, 16), (16, 19)):
        a, b = st[i], st[j]; g = .10
        A = (a[0] + (b[0] - a[0]) * .03, a[1], a[2], a[3]); B = (b[0] - (b[0] - a[0]) * .05, b[1], b[2], b[3]); M = st[(i + j) // 2]
        seq = (A, M, B); lift = .055
        top = [[at(s, .97, s[3] * .52), at(s, .52, s[3] * 1.0), at(s, -.48, s[3] * .93), at(s, -.48, s[3] * .93 + lift), at(s, .54, s[3] + lift), at(s, 1.04, s[3] * .54 + lift * .4)] for s in seq]
        k.loft(top, "team" if (i // 3) % 2 == 0 else "paint")
        k.loft([[at(s, .98, -s[3] * .40), at(s, .98, s[3] * .40), at(s, 1.0 + .07 / s[2], s[3] * .36), at(s, 1.0 + .07 / s[2], -s[3] * .36)] for s in seq], "paint" if (i // 3) % 2 == 0 else "paint2")
        c = M; t = math.degrees(math.atan2(c[1].y, c[1].x))
        if i < 15:
            with k.at(T(*at(c, .02, c[3] * .97 + lift)), Rz(t)):
                if (i // 3) % 2 == 0: P.hatch(k, c[2] * .5, c[2] * .5, .022, "team")
                else: P.vent(k, c[2] * .55, .24, .03, lv=1)
        with k.at(frame(at(c, 1.0 + .072 / c[2], 0), (-c[1].y, c[1].x, 0), (c[1].x, c[1].y, 0))):
            if i in (4, 10): P.windows(k, 5)
            elif i < 15: P.vent(k, .28, c[3] * .5, .025, lv=1)
    # teeth: hardened wedges on the inner edge
    for i in range(8, n - 2, 2):
        s = st[i]; q = .15 + .02 * (n - i) / 4; d = Vector((-s[1].y, s[1].x))
        base = [(*(Vector(at(s, -.92, 0)[:2]) + d * a), c) for a in (-.13, .13) for c in (-s[3] * .42, s[3] * .42)]
        tip = [(*(Vector(at(s, -1.0, 0)[:2]) - s[1] * q + d * .05), c) for c in (-.03, .03)]
        k.hull(base + tip, "steel")
    # hardened tip
    a, b = st[-4], st[-1]
    k.loft([[(x + 0, y, z * 1.12) for x, y, z in sec(s, .10)] for s in (st[-3], st[-2], st[-1])] + [[(.88 + dx, 5.30 + dy, z) for dx, dy, z in ((.02, .015, -.015), (.02, .015, .015), (.01, .01, .03), (-.01, -.01, .03), (-.02, -.015, .015), (-.02, -.015, -.015), (-.01, -.01, -.03), (.01, .01, -.03))]], "steel")
    # cables on top along the inner edge
    for u, r, m in ((-.74, .028, "copper"), (-.90, .020, "red")):
        k.pipe([(*at(s, u, 0)[:2], s[3] * (.86 if u > -.8 else .62)) for s in st[1:17:3]], r, (10, 5), m, collars=True)
    # pivot drum
    with k.at(T(1.30, 1.72, 0)):
        k.lathe([(.50, -.54), (.56, -.50), (.56, .50), (.50, .56), (.36, .56), (.33, .62), (.12, .62), (.10, .67)], (64, 28), ["paint2", "paint2", "steel", "paint2", "dark", "steel", "steel", "dark"])
        P.bolt_ring(k, .43, 16, .022, z=.56)
        for i in range(12):
            with k.at(Rz(i * 30), T(.56, 0, 0), Ry(90)): k.box(.5, .20, .022, .006, mat="paint" if i % 2 else "dark", lv=1)
    # closing cylinders, one above the other
    strut(k, (.62, 2.26, .30), (1.80, 2.86, .16), .095, "yellow", split=.5)
    strut(k, (.66, 2.26, -.26), (1.80, 2.86, -.14), .095, "paint2", split=.5)
    k.hull([(x, y, z) for z in (-.34, .32) for x, y in ((1.72, 2.72), (1.94, 2.60), (2.06, 2.92), (1.84, 3.02))], "paint2")
    s = st[12]
    with k.at(T(*at(s, .5, s[3] + .058))): P.lamp(k, .032)
    with k.at(T(*at(st[17], .2, st[17][3] + .058))): P.lamp(k, .028)
    with k.at(frame(at(st[10], -.97, 0), (0, 0, 1), tuple(-st[10][1]) + (0,))): k.box(.10, .24, .03, .008, mat="paint2", lv=1); k.box(.055, .19, .036, .003, mat="light", lv=1)


def pod(k, i):
    """Drop pod standing in its cradle, nose down; axis z, origin at deck height."""
    r = .43
    k.lathe([(r * 1.02, -.02), (r * 1.18, -.02), (r * 1.18, .10), (r * 1.06, .13)], (48, 22), "paint2")
    for a in range(0, 360, 60):
        with k.at(Rz(a + 30), T(r * 1.12, 0, .06)): k.box(.13, .13, .20, .02, mat="steel" if a % 120 else "yellow")
    k.lathe([(r * .60, -.62), (r * .92, -.42), (r, -.20), (r, .20), (r * .93, .33), (r * .66, .47), (r * .40, .50)], (56, 24), ["dark", "dark", "paint", "paint", "paint2", "paint2"])
    # petals of the shell
    for j in range(6):
        with k.at(Rz(j * 60)):
            m = "team" if j % 2 == i % 2 else "paint"
            c = [(math.cos(math.radians(a)), math.sin(math.radians(a))) for a in (-25, 0, 25)]
            k.hull([(x * q, y * q, z) for q, z in ((r * .97, .315), (r * .70, .445), (r * 1.0, .345), (r * .73, .485)) for x, y in c], m)
    with k.at(T(0, 0, .50)):
        P.round_hatch(k, .15)
        for a in range(0, 360, 90):
            with k.at(Rz(a + 45), T(.225, 0, 0)): P.lamp(k, .014)
    for a in range(0, 360, 45):
        with k.at(Rz(a), T(r, 0, .16), Ry(90)): k.box(.07, .11, .018, .004, mat="window" if a % 90 else "black", lv=1)


def nacelle(k):
    """Engine nacelle, axis along y, centred on the origin; the engine plane is at y = -1.05."""
    oct_ = lambda s, y, zs=1.0: [(s * x, y, s * z * zs) for x, z in ((-.62, -.26), (-.34, -.60), (.34, -.60), (.62, -.26), (.62, .26), (.34, .60), (-.34, .60), (-.62, .26))]
    k.loft([oct_(.52, 1.42, .8), oct_(.86, 1.16, .92), oct_(1, .70), oct_(1, -.92), oct_(.94, -1.05)], "paint2")
    # intake in front
    with k.at(T(0, 1.38, 0), Rx(-90)):
        k.lathe([(.36, -.05), (.36, .10), (.31, .14), (.27, .10), (.27, -.02)], (40, 20), ["paint2", "steel", "steel", "black", "black"])
        k.cyl(.27, .02, (32, 14), "black", c=0)
        for a in range(0, 360, 30):
            with k.at(Rz(a), T(.15, 0, .03), Rx(28)): k.box(.22, .06, .012, .003, mat="steel", lv=1)
        k.lathe([(.075, 0), (.075, .05), (.02, .12)], (20, 8), "paint2")
    ring = lambda y, q, d: [(x * q + nx * d, y, z * q + nz * d) for (x, z), (nx, nz) in zip(((-.60, .0), (-.60, .25), (-.33, .585), (.33, .585), (.60, .25), (.60, .0)), ((-1, 0), (-.9, .4), (-.4, .9), (.4, .9), (.9, .4), (1, 0)))]
    q0, q1 = ring(.72, 1.0, 0), ring(1.10, .885, 0); r0, r1 = ring(.74, 1.0, .05), ring(1.08, .885, .05)
    for i in range(5):                                                        # nose armour
        e = lambda a, b, t: tuple(p + (q - p) * t for p, q in zip(a, b))
        k.hull([e(u[i], u[i + 1], t) for u in (q0, q1, r0, r1) for t in (.04, .96)], "paint" if i in (1, 3) else "paint2" if i == 2 else "team")
    for y0, y1, m in ((.62, .06, "team"), (-.02, -.44, "paint"), (-.52, -.92, "team")):
        a, b = max(y0, y1), min(y0, y1)
        k.plate([(-.31, b), (.31, b), (.31, a), (-.31, a)], .59, .655, .015, mat=m, side="paint2")
        for s in (-1, 1):
            k.hull([(s * x, y, z) for y in (a, b) for x, z in ((.355, .595), (.61, .285), (.395, .635), (.655, .31))], "paint" if m == "team" else "paint2")
            with k.at(frame((s * .62, (a + b) / 2, 0), (0, 1, 0), (s, 0, 0))):
                k.plate(rrect(a - b, .46, .04), -.02, .04, .012, mat="paint2" if m == "team" else "paint", side="paint2")
                with k.at(T(0, 0, .04)): P.vent(k, (a - b) * .6, .24, .028, lv=1)
    with k.at(T(0, .34, .655)): P.hatch(k, .30, .26, .024, "team")
    with k.at(T(0, -.23, .655)): P.vent(k, .40, .26, .035, lv=1)
    with k.at(T(0, -.72, .655)): P.text(k, "54", .24, "white")
    for x, m in ((-.10, "copper"), (.0, "dark"), (.10, "copper")): k.pipe([(x, 1.18, .46), (x, 1.06, .62), (x, .66, .69), (x, .02, .69), (x, -.05, .60)], .024, (10, 5), m, lv=1)
    with k.at(T(0, -1.0, 0)): P.thruster(k, .60, 1.05, 18)
    with k.at(T(.655, .34, .20)): P.lamp(k, .026)


def build(k):
    k.group("hull")
    HULL.body(k)
    y0, y1 = 2.16, -3.48

    def half(sd):
        HULL.strip(k, 0, y0, y1, .34, ["paint2"] * 4 + ["paint"], h=(.012, .028), skip=0)
        HULL.strip(k, 1, y0, y1, .46, ["paint"] * 5 + ["paint2"], h=(.018, .045), skip=0, skew=.22)
        HULL.strip(k, 2, y0, y1, .20, ["paint"] * 2 + ["paint2"] * 2, h=(.012, .03), skip=.10, lv=1)
        HULL.strip(k, 3, y0, y1, .36, ["paint2"] * 3 + ["paint"], h=(.012, .03), lv=1)
        HULL.strip(k, 4, y0, y1, .7, ["paint2"] * 3 + ["dark"], h=(.012, .03), lv=1)
        HULL.armour(k, 1, .08, .90, 1.02, .42, .08, "team", .22)
        HULL.armour(k, 1, .06, .60, .26, -.56, .08, "paint", .22, part=lambda q: P.vent(q, .40, .16, .03, lv=1))
        HULL.armour(k, 1, .06, .60, -.72, -1.50, .08, "team", .22)
        HULL.armour(k, 1, .08, .90, -2.86, -3.36, .08, "paint", .22, part=lambda q: P.hatch(q, .26, .22, .022))
        with k.at(HULL.on(2, .45, -3.1, .022)): P.windows(k, 7)
        for x, r, m in ((.60, .028, "copper"), (.68, .020, "dark"), (.735, .014, "red")):
            k.pipe([(x, 1.30, .56), (x, -.15, .64), (x, -1.95, .64)], r, (10, 5), m, collars=True)
    k.both(half)

    # ------------------------------------------------------------------ dorsal spine: assault deck with hatches, turrets
    k.group("spine")
    sp = sym([(0, 1.36), (.34, 1.30), (.46, 1.05), (.46, -1.78), (0, -1.78)])
    k.plate(sp, .52, .80, .04, .05, mat="paint2")
    for i, (a, b) in enumerate(((1.24, .62), (.55, -.10), (-.17, -.82), (-.89, -1.70))):
        w = .40 if i else .33
        k.plate([(-w, b), (w, b), (w, a), (-w, a)], .79, .845, .014, mat=("team", "paint", "paint", "paint")[i], side="paint2")
        with k.at(T(0, (a + b) / 2, .845)):
            if i == 0: P.text(k, "54", .34, "white")
            elif i == 3:
                P.fan(k, .24)
            else:
                k.box(.52, .44, .035, .010, mat="paint2"); k.box(.018, .40, .045, .003, mat="black", lv=1)
                for sx in (-1, 1):
                    with k.at(T(sx * .13, 0, .035)): k.box(.18, .36, .016, .005, mat="yellow" if i == 1 else "paint", lv=1)
                    with k.at(T(sx * .33, .16, 0)): P.lamp(k, .016)
    for sx, nm in ((1, "pdR"), (-1, "pdL")):
        k.group(nm)
        with k.at(T(sx * .98, .02, .42)): k.cyl(.27, .18, (36, 14), "paint2", c=.03)
        with k.at(T(sx * .98, .02, .58), Rz(-sx * 8)): P.turret_light(k, .98)

    # ------------------------------------------------------------------ boarding ramp between the mandibles
    k.group("ramp")
    box = lambda w, y, zt, zb, c=.10: [(-w, y, zb + c), (-w + c, y, zb), (w - c, y, zb), (w, y, zb + c), (w, y, zt - c), (w - c, y, zt), (-w + c, y, zt), (-w, y, zt - c)]
    k.loft([box(.80, 2.10, .40, -.46), box(.80, 2.44, .36, -.42), box(.70, 2.52, .30, -.36)], "paint2")
    for i in range(5):                                                       # bellows
        y = 2.50 + i * .10; k.loft([box(.58, y, .22, -.28), box(.66, y + .035, .28, -.34), box(.66, y + .06, .28, -.34), box(.58, y + .095, .22, -.28)], "dark")
    k.loft([box(.62, 2.98, .28, -.34), box(.72, 3.04, .34, -.40), box(.72, 3.40, .34, -.40), box(.64, 3.48, .28, -.34)], "paint2")
    k.plate([(-.56, 3.07), (.56, 3.07), (.56, 3.37), (-.56, 3.37)], .33, .39, .014, mat="team", side="paint2")
    with k.at(T(0, 3.22, .39)): P.vent(k, .50, .15, .025, lv=1)
    with k.at(T(0, 3.475, -.03), Rx(-90)):                                    # door with lit frame; local y points down
        k.plate(rrect(1.10, .50, .08), -.01, .03, .010, mat="light")
        k.plate(rrect(1.00, .42, .06), .0, .045, .010, mat="black")
        for sx in (-1, 1): k.plate([(x * sx, y) for x, y in ((.012, -.19), (.46, -.19), (.46, .19), (.012, .19))], .02, .075, .012, mat="paint"); 
        for sx in (-1, 1):
            with k.at(T(sx * .24, 0, .075)): P.hazard(k, .32, .05)
    for i in range(6):                                                       # breaching teeth round the frame
        x = -.55 + i * .22
        for z, s in ((.30, 1), (-.36, -1)):
            k.hull([(x + a, 3.44, z + s * b) for a in (-.07, .07) for b in (-.05, .04)] + [(x + a, 3.74, z - s * .02) for a in (-.02, .02)], "steel")
    for sx in (-1, 1):
        strut(k, (sx * .74, 2.42, -.03), (sx * .69, 3.12, -.03), .055, "yellow")
        with k.at(T(sx * .66, 3.22, .36)): P.lamp(k, .024)
        with k.at(T(sx * .50, 2.45, .345)): k.box(.24, .12, .10, .015, mat="paint2"); k.box(.20, .135, .06, .004, mat="light", lv=1)
    k.plate(sym([(0, 1.56), (.60, 1.56), (.68, 1.70), (.62, 2.30), (0, 2.30)]), .36, .56, .04, .05, mat="paint2")
    k.plate(sym([(0, 1.64), (.50, 1.64), (.56, 1.74), (.52, 2.22), (0, 2.22)]), .555, .61, .014, mat="paint", side="paint2")
    with k.at(T(0, 1.94, .61)): P.greebles(k, .80, .40, .10, .016, lo_min=.004)

    for sx, nm in ((1, "manR"), (-1, "manL")):
        k.group(nm)
        with k.at(Sc(sx, 1, 1)): mandible(k)

    # ------------------------------------------------------------------ pod decks
    for sx, nm in ((1, "podsR"), (-1, "podsL")):
        k.group(nm)
        with k.at(Sc(sx, 1, 1)):
            q = [(1.26, 1.02), (2.10, .86), (2.42, .52), (2.42, -1.70), (2.20, -1.94), (1.26, -1.94)]
            slab(k, q, -.26, .14, rimw=lambda n, m: n.x > -.5)
            deck(k, inset(ccw(q), .055), .14, .30, "paint2", "paint", .3, detail=.6)
            for i in range(3):
                with k.at(T(1.84, .36 - i * .94, .17)): pod(k, i)
            for i in range(1, 4):
                y = .83 - i * .94
                k.hull([(2.36, y - .07, .10), (2.36, y + .07, .10), (2.50, y - .05, .06), (2.50, y + .05, .06), (2.36, y - .07, .42), (2.36, y + .07, .42), (2.44, y - .05, .40), (2.44, y + .05, .40)], "team")
                with k.at(T(2.40, y, .42)): P.lamp(k, .022)
            k.pipe([(1.36, .75, .22), (1.36, -1.8, .22)], .035, (12, 5), "steel", collars=True)

    # ------------------------------------------------------------------ pylons and nacelles
    for sx, nm in ((1, "nacR"), (-1, "nacL")):
        k.group(nm)
        with k.at(Sc(sx, 1, 1)):
            sl = (.0, 0, 0, 0)
            q = [(1.0, -2.02), (2.10, -2.24), (2.10, -3.36), (1.0, -3.44)]
            slab(k, q, -.20, .20, win=False)
            for t in cut_poly(inset(ccw(q), .05), (-9, -2.80), (9, -2.80)):
                deck(k, t, .20, .30, "team" if centre(t)[1] > -2.8 else "paint", "paint2", 0, detail=.8)
            for y in (-2.36, -3.28): k.pipe([(1.0, y, .30), (1.70, y, .33), (2.02, y, .44)], .040, (12, 5), "copper", collars=True)
            strut(k, (1.20, -2.7, -.30), (2.12, -2.9, -.30), .06)
            with k.at(T(2.66, -3.02, .02)): nacelle(k)

    # ------------------------------------------------------------------ castle, stern
    k.group("castle")
    q = sym([(0, -1.84), (.66, -1.84), (.90, -2.10), (.90, -3.10), (.68, -3.38), (0, -3.38)])
    slab(k, q, .54, .94)
    deck(k, inset(ccw(q), .055), .94, .28, "paint", "paint2", .3, detail=.8)
    zt = tower(k, sym([(0, -1.98), (.36, -2.0), (.56, -2.24), (.56, -2.66), (.42, -2.86), (0, -2.86)]), .95, .56, roof=.10, win=.048)
    k.plate(sym([(0, -2.12), (.17, -2.12), (.17, -2.74), (0, -2.74)]), zt - .01, zt + .03, .01, mat="team")
    with k.at(T(0, -2.56, zt + .03)): P.radar_bar(k, .48)
    with k.at(T(.38, -2.32, zt)): P.dome(k, .080)
    with k.at(T(-.38, -2.52, zt)): P.mast(k, .52, .013, 2)
    with k.at(T(-.36, -2.24, zt)): P.hatch(k, .16, .16)
    with k.at(T(0, -3.08, .97)): P.greebles(k, 1.2, .32, .14, .020, lo_min=.004)
    for sx in (-1, 1):
        with k.at(T(sx * .74, -2.55, .975)): P.tank(k, .080, .60, "paint")
    k.group("stern")
    k.plate(sym([(0, -3.42), (1.10, -3.42), (1.02, -3.74), (0, -3.80)]), -.52, .46, .06, .06, mat="paint2")
    with k.at(T(0, -3.60, .46)): P.greebles(k, 1.5, .24, .11, .018, lo_min=.004)
    for i, x in enumerate((-.52, .52)):
        k.group("engS%d" % i)
        with k.at(T(x, -3.70, -.03)): P.thruster(k, .40, .74, 14)
    k.group("belly")
    k.plate(sym([(0, 1.5), (.5, 1.3), (.68, .8), (.68, -2.6), (.5, -3.1), (0, -3.2)]), -.94, -.66, .07, .10, mat="paint2")
    for y in (.8, -.5, -1.9):
        with k.at(T(0, y, -.93), Rx(180)): P.cuboid(k, .8, .9, .08, 1, mat="paint")
    k.group("hull")

    def deco(sd):
        with k.at(HULL.on(1, .34, -1.11 - .09, .083, (0, -1, 0))): P.text(k, "C-54", .15, "white")
    k.both(deco)


EMPTIES = {"Engine_0": (-2.66, -5.10, .02), "Engine_1": (2.66, -5.10, .02), "Engine_2": (-.52, -4.47, -.03), "Engine_3": (.52, -4.47, -.03),
           "Muzzle_0": (-.98, .60, .74), "Muzzle_1": (.98, .60, .74), "BoardPoint": (0, 3.62, -.03),
           "Grip_0": (-.88, 5.30, 0), "Grip_1": (.88, 5.30, 0)}                 # tips of the mandibles, start of the capture beams
