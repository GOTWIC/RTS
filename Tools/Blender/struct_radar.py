"""Radar, levels 1-5, on its own round pad.  Parts named spin* turn round the vertical axis (empty 'Spin' in the file).
L1 one dish on a tripod.  L2 a bigger dish on a lattice tower, operator cabin.  L3 a wide parabolic antenna on an armoured mast, first radome.
L4 a phased array with a dish behind it, two radomes, relay dishes.  L5 a great array with three dishes, five radomes, fixed panels on the rim.
Everything fixed stays below the sweep of the turning part."""
import math
from structkit_b import *

NAME = "Struct_Radar"; AO_DIST = .8; FINE = .24; TRIS = {1: (1700, 560, 200), 2: (2400, 780, 310), 3: (3200, 1000, 420), 4: (5500, 1600, 560), 5: (8000, 2400, 780)}
RADII = {1: 1.45, 2: 1.75, 3: 2.0, 4: 2.3, 5: 2.65}; LIMIT = (6.55, 14.2)
Z0 = .28


def mul(ms):
    r = Matrix()
    for m in ms: r = r @ m
    return r


# ---------------------------------------------------------------- pad
def pad(k):
    slab(k, ngon(1.22, 16), 0, Z0, core=.05, win=True)
    for i in range(16):
        a = 22.5 * i
        tl(k, facet(.92, 1.19, a, 11.2), Z0, .10, "team" if i % 4 in (0, 1) else "paint", .2, a + 90, .5, .012)
    for i in range(8): tl(k, facet(.40, .92, 45 * i + 11.25, 22.4), Z0, .11, "paint2", .3, 45 * i + 101, .6, .014)
    lamps(k, [(*pt(1.14, 45 * i + 11.25), Z0 + .015) for i in range(8)], .018)


def ring(r0, r1, team):
    """Eighth of a deck ring (direction 0), two facets."""
    def f(k):
        g = .4
        q = [pt(r0, -22.5 + g), pt(r1, -22.5 + g), pt(r1, 0), pt(r1, 22.5 - g), pt(r0, 22.5 - g), pt(r0, 0)]
        slab(k, q, 0, Z0 - .03, core=.05, rimw=lambda n, m: n.x > .8 and m.length > (r0 + r1) / 2)
        for a, t in ((-11.25, team), (11.25, False)):
            rm = r1 - (r1 - r0) * .48
            tl(k, facet(r0 + .01, rm, a, 11.1), Z0 - .03, .10, "paint2", .3, a + 90, .7, .012)
            tl(k, facet(rm, r1 - .01, a, 11.1), Z0 - .03, .10, "team" if t else "paint", .2, a + 90, .6, .012)
        lamps(k, [(*pt(r1 - .07, 0), Z0 - .01)], .018)
    return f


# ---------------------------------------------------------------- masts
def bearing(k, r=.20, h=.14):
    """Fixed half of the turning joint, top at local z = 0."""
    k.lathe([(r * 1.15, -h), (r * 1.25, -h * .75), (r * 1.25, -h * .35), (r, -h * .2), (r, 0)], (48, 18), ["paint2", "paint2", "steel", "dark"]); P.bolt_ring(k, r * 1.13, 14, .009, z=-h * .32)


def tripod(k):
    """Mast of level 1; bearing at BEAR[1]."""
    zt = BEAR[1]
    for i in range(3):
        with k.at(Rz(120 * i + 90)):
            strut(k, (.66, 0, Z0 + .08), (.13, 0, zt - .16), .042, rod="paint", split=.5)
            with k.at(T(.68, 0, Z0)): k.plate(rrect(.26, .24, .05), 0, .07, .015, mat="team", side="paint2"); P.bolts(k, [(x, y) for x in (-.09, .09) for y in (-.08, .08)], .011, .08)
            k.pipe([(.40, 0, Z0 + .40), (.12, 0, Z0 + .30)], .020, (10, 5), "steel")
    k.lathe([(.17, Z0), (.17, Z0 + .08), (.09, Z0 + .12), (.075, zt - .20), (.15, zt - .13)], (32, 12), ["paint2", "steel", "paint", "paint2", "paint2"])
    with k.at(T(0, 0, zt)): bearing(k, .15, .13)
    k.pipe([(.10, -.03, zt - .16), (.13, -.03, zt - .4), (.13, -.03, Z0 + .10), (.36, -.06, Z0 + .03)], .018, (10, 5), "copper", collars=True)


def lattice(k):
    """Lattice tower of level 2."""
    zt = BEAR[2]; n = 4; b0, b1 = .40, .17; z0, z1 = Z0 + .04, zt - .16
    c = lambda i, t: Vector((*pt((b0 + (b1 - b0) * t) * 1.414, 45 + 90 * i), z0 + (z1 - z0) * t))
    for i in range(4):
        k.pipe([c(i, 0), c(i, 1)], .034, (14, 6), "paint")
        with k.at(T(c(i, 0).x, c(i, 0).y, Z0)): k.plate(rrect(.20, .20, .04), 0, .07, .015, mat="team", side="paint2")
        for j in range(n):
            t0, t1 = j / n, (j + 1) / n
            k.pipe([c(i, t0), c(i + 1, t1)] if j % 2 else [c(i + 1, t0), c(i, t1)], .015, (8, 4), "steel")
            if j: k.pipe([c(i, t0), c(i + 1, t0)], .017, (8, 4), "paint2")
    k.plate(ngon(.36, 8), z1 - .02, z1 + .05, .015, .015, mat="paint2")
    rail_line(k, [(*pt(.34, 45 * i + 22.5), z1 + .05) for i in range(9)], .11, .006, .3)
    with k.at(T(0, 0, zt)): bearing(k, .19, .14)
    k.pipe([(0, 0, Z0), (0, 0, z1)], .055, (16, 7), "copper", collars=True)                          # waveguide
    k.pipe([(.09, .03, Z0), (.07, .03, z1)], .018, (10, 4), "dark")
    with k.at(T(0, 0, Z0)): P.cuboid(k, .30, .34, .20, 1, mat="paint2")


MR, MH = .27, .50


def mbase(k):
    """Flared foot of the armoured mast, .55 high."""
    k.loft([[(x, y, z) for x, y in ngon(r, 8)] for r, z in ((.62, 0), (.62, .10), (.40, .36), (.34, .55))], "paint2"); k.plate(ngon(.37, 8), .49, .55, .015, .015, mat="paint2")
    for i in range(8):
        with k.at(Rz(45 * i)):
            if i % 2 == 0:
                k.hull([(x, s * y, z) for s in (-1, 1) for x, y, z in ((.40, .075, 0), (.86, .075, 0), (.86, .065, .07), (.44, .05, .42), (.32, .05, .46))], "paint")
                k.hull([(x, s * .035, z) for s in (-1, 1) for x, z in ((.52, .33), (.84, .09), (.86, .05), (.50, .30), (.46, .42))], "team")
            else:
                with k.at(frame((.475, 0, .23), (0, 1, 0), (.26, 0, .22))): louvre(k, .24, .18)


def mseg(k):
    """Mast section, .5 high."""
    c = MR * math.cos(math.pi / 8); w = 2 * MR * math.sin(math.pi / 8)
    k.loft([[(x, y, z) for x, y in ngon(MR, 8)] for z in (0, MH)], "paint2"); k.plate(ngon(MR + .028, 8), MH - .06, MH, .015, .015, mat="paint2")
    for i in range(8):
        with k.at(frame((*pt(c, 45 * i), MH * .44), (*pt(1, 45 * i + 90), 0), (*pt(1, 45 * i), 0))):
            if i % 4 == 0: k.plate(rrect(w * .9, MH * .74, .035), -.02, .032, .012, mat="team", side="paint2"); louvre(k, .09, .14, .045)
            elif i % 4 == 2: k.plate(rrect(w * .9, MH * .74, .035), -.02, .028, .012, mat="paint", side="paint2"); P.hatch(k, .10, .15, .042)
            elif i == 1:
                for v in (-.10, .02):
                    with k.at(T(0, v, 0)): P.windows(k, 2, .042, .040, .026, .8)
    with k.at(Rz(22.5)): k.pipe([(MR + .045, 0, 0), (MR + .045, 0, MH)], .034, (14, 6), "copper", collars=True)
    with k.at(Rz(157.5)):
        for y in (-.032, .032): k.pipe([(MR + .03, y, 0), (MR + .03, y, MH)], .008, (6, 4), "steel", lv=1)
        for i in range(8): k.pipe([(MR + .03, -.032, .03 + i * .06), (MR + .03, .032, .03 + i * .06)], .006, (6, 3), "steel", lv=1)


def mtop(k):
    """Service platform and bearing; bearing face at local z = .30."""
    k.loft([[(x, y, z) for x, y in ngon(r, 8)] for r, z in ((MR, 0), (.44, .08), (.44, .13), (.42, .14))], "paint2")
    for i in range(8): tl(k, facet(.24, .43, 45 * i, 22.4), .14, .2, "team" if i % 2 else "paint", 0, 45 * i + 90, 0, .008, (.016,))
    rail_line(k, [(*pt(.41, 45 * i + 22.5), .15) for i in range(9)], .11, .006, .3)
    with k.at(T(0, 0, .30)): bearing(k, .22, .16)
    lamps(k, [(*pt(.40, 90 * i + 45), .155) for i in range(4)], .020)


def stay(k):
    """Hydraulic stay from the pad to the mast, direction +X, for the high masts."""
    strut(k, (1.05, 0, Z0 + .08), (.30, 0, 1.75), .050, rod="paint", split=.5)
    with k.at(T(1.07, 0, Z0 - .02)): k.plate(rrect(.28, .26, .05), 0, .09, .018, mat="team", side="paint2")


# ---------------------------------------------------------------- turning parts; local z = 0 is the bearing face, the antenna looks to +Y
def reflector(k, r, rim="team", n=(64, 28)):
    """Parabolic dish round local +Z, vertex at z = 0, with ribs behind and a feed on four legs."""
    q = lambda u: .30 * r * u * u
    f = [.06, .35, .68, .98]
    k.lathe([(r * .10, -.05 * r), (r * .36, q(.36) - .05 * r), (r * .70, q(.70) - .045 * r), (r, q(1) - .035 * r), (r * 1.02, q(1)), (r, q(1) + .018 * r)] + [(r * u, q(u)) for u in reversed(f)], n,
            ["paint2", "paint2", "paint2", rim, rim, "paint", "paint", "paint", "paint", "dark"])
    for i in range(12):
        with k.at(Rz(30 * i)):
            for u0, u1, t0, t1 in ((.16, .36, .11, .10), (.36, .70, .10, .07), (.70, .98, .07, .025)):      # short pieces that follow the curve, never through the skin
                k.hull([(u * r, s * .011, q(u) - .040 * r - d) for s in (-1, 1) for u, t in ((u0, t0), (u1, t1)) for d in (0, t * r)], "paint2", lv=0 if i % 2 == 0 and r > .4 else 1)
    for u in (.40, .72): k.lathe([(r * u - .008, q(u) + .001), (r * u + .008, q(u) + .001), (r * u + .006, q(u) + .008), (r * u - .006, q(u) + .006)], (64, 12), "paint2", lv=1, closed=True)
    k.lathe([(r * .20, -.17 * r), (r * .20, -.05 * r)], (28, 10), "dark")
    h = .74 * r
    for i in range(4):
        with k.at(Rz(90 * i + 45)): k.pipe([(r * .80, 0, q(.80)), (r * .07, 0, h)], max(.009, r * .018), (8, 4), "steel")
    with k.at(T(0, 0, h - .05 * r)): k.lathe([(r * .06, -.10 * r), (r * .11, .0), (r * .11, .10 * r), (r * .05, .15 * r)], (24, 9), ["black", "paint2", team_or(rim), "dark"])
    k.pipe([(0, 0, q(0)), (0, 0, h - .13 * r)], r * .025, (10, 5), "copper")


def team_or(m): return m if m != "paint2" else "paint"


def yoke(k, w, zc, r=.20, arm=.10):
    """Turntable with two fork arms holding an axle at height zc, half distance w."""
    k.lathe([(r, .004), (r * 1.2, .02), (r * 1.2, .10), (r * 1.0, .14)], (48, 18), ["dark", "paint2", "steel", "paint2"]); P.bolt_ring(k, r * 1.08, 14, .009, z=.125)
    k.hull([(sx * x, sy * y, z) for sx in (-1, 1) for sy in (-1, 1) for x, y, z in ((r * .8, .10, .10), (w + .02, .09, .17), (w + .02, .09, .26), (r * .5, .09, .24))], "paint2")
    for s in (-1, 1):
        k.hull([(s * (w + d), y, z) for d, e in ((-.030, 1), (.035, .9)) for y, z in ((-.11 * e, .16), (.11 * e, .16), (.055 * e, zc + .07), (-.055 * e, zc + .07))], "paint")
        with k.at(T(s * (w - .04), 0, zc), Ry(90 * s)): k.lathe([(.075, 0), (.075, .10), (.055, .13), (.02, .135)], (28, 10), ["dark", "team", "steel", "dark"])
        k.pipe([(s * (w + .05), -.03, .20), (s * (w + .055), -.02, zc * .7), (s * (w + .04), -.02, zc - .05)], .012, (8, 4), "red", lv=1)


def spin1(k):
    zc = .46; yoke(k, .20, zc, .15)
    with k.at(T(0, .0, zc), Rx(-56)):
        with k.at(T(0, 0, .06)): reflector(k, .56)
        with k.at(T(0, 0, -.10)): k.box(.34, .16, .12, .02, .02, mat="paint2")
    k.hull([(sx * x, y, z) for sx in (-1, 1) for x, y, z in ((.07, -.10, .16), (.07, -.34, .20), (.07, -.10, .26), (.07, -.34, .30))], "paint2");
    with k.at(T(0, -.36, .13)): k.box(.24, .15, .24, .03, .03, mat="team", side="paint2")


def spin2(k):
    zc = .62; yoke(k, .30, zc, .19)
    with k.at(T(0, .0, zc), Rx(-58)):
        with k.at(T(0, 0, .09)): reflector(k, .84)
        with k.at(T(0, 0, -.15)): k.box(.54, .22, .18, .03, .03, mat="paint2")
        with k.at(T(0, .0, -.25)): k.box(.24, .30, .12, .02, .02, mat="paint")
    k.hull([(sx * .09, y, z) for sx in (-1, 1) for y, z in ((-.12, .14), (-.52, .22), (-.12, .28), (-.52, .32))], "paint2")
    with k.at(T(0, -.56, .13)): k.box(.40, .20, .30, .035, .035, mat="team", side="paint2");
    with k.at(T(0, -.665, .28), Rx(90)): louvre(k, .28, .16)
    with k.at(T(0, -.54, .43)): k.box(.30, .12, .03, .008, mat="paint"); lamps(k, [(.10, 0, .03)], .018)


def bar_dish(k, w, h):
    """Wide parabolic cylinder looking to +Y, centre at the origin; ribs and lattice behind, feed boom in front."""
    m = 8 if k.hi else 4; d = lambda v: .26 * h * (2 * v) ** 2                      # depth over the height -.5 .. .5
    pts = [(d(-.5 + i / m), h * (-.5 + i / m)) for i in range(m + 1)]
    def sec(x, e): return [(x, y * e[0] + e[1], z * e[0]) for y, z in pts] + [(x, y * e[0] - .05 + e[1], z * e[0]) for y, z in reversed(pts)]
    k.loft([sec(-w / 2, (.72, .10)), sec(-w * .36, (1, .02)), sec(0, (1, 0)), sec(w * .36, (1, .02)), sec(w / 2, (.72, .10))], "paint")
    for s in (-1, 1):                                                                  # coloured rims
        k.loft([[(x, d(.5) * e + o + a, s * (h / 2 * e + b)) for a, b in ((-.07, -.025), (.03, -.025), (.03, .025), (-.07, .025))] for x, e, o in ((-w / 2, .72, .10), (-w * .36, 1, .02), (w * .36, 1, .02), (w / 2, .72, .10))], "team")
        k.loft([[(s * (w / 2 + a), y * .72 + .10 + b, z * .74) for a, b in ((-.02, .02), (.025, .02), (.025, -.07), (-.02, -.07))] for y, z in pts[::2 if k.hi else 1]], "team")
    for i in range(7):
        x = -w * .42 + w * .84 * i / 6
        lv = 0 if i % 2 else 1; k.hull([(x + s * .011, y, z) for s in (-1, 1) for y, z in ((-.045, -h * .12), (-.19, -h * .10), (-.19, h * .10), (-.045, h * .12))], "paint2", lv=lv)
        for q in (-1, 1):                                                              # curved web in short pieces, always behind the skin
            for v0, v1 in ((.10, .24), (.24, .36), (.36, .47)):
                k.hull([(x + s * .011, y, q * h * v) for s in (-1, 1) for v, t in ((v0, 0), (v1, 0), (v0, 1), (v1, 1)) for y in (d(v) - .035 - t * (.16 - .24 * v),)], "paint2", lv=lv)
    for z in (-h * .10, h * .10): k.pipe([(-w * .42, -.19, z), (w * .42, -.19, z)], .018, (10, 5), "steel")
    for i in range(10):                                                                # fine slats of the reflector
        z = h * (-.45 + .1 * i)
        with k.at(T(0, d(z / h) + .004, z)): k.box(w * .72, .012, .010, .002, mat="paint2", lv=1)
    for x in (-w * .22, w * .22): k.pipe([(x, .0, -h * .46), (x * .8, .30 * h + .20, -h * .30), (x * .5, .44 * h + .22, 0)], .016, (10, 5), "steel")
    with k.at(T(0, .44 * h + .22, 0)): k.box(w * .46, .07, .09, .014, .014, mat="paint2");
    for i in range(6):
        with k.at(T(w * .46 * (i / 5 - .5) * .84, .44 * h + .185, .045), Rx(90)): k.box(.055, .06, .02, .004, mat="black", lv=1)


def spin3(k):
    zc = .74; yoke(k, .34, zc, .22)
    with k.at(T(0, .10, zc), Rx(20)): bar_dish(k, 2.05, .98)
    with k.at(T(0, -.04, zc)): k.box(.72, .20, .16, .03, .03, mat="paint2")
    k.hull([(sx * .11, y, z) for sx in (-1, 1) for y, z in ((-.10, .14), (-.44, .22), (-.10, .40), (-.44, .56))], "paint2")
    with k.at(T(0, -.46, .20)): k.box(.50, .20, .40, .035, .035, mat="team", side="paint2")
    with k.at(T(0, -.565, .40), Rx(90)): louvre(k, .36, .22)
    with k.at(T(0, .02, zc + .48)): k.cyl(.02, .20, (10, 5), "steel");
    with k.at(T(0, .02, zc + .66)): k.box(.90, .07, .10, .012, .012, mat="paint"); lamps(k, [(0, 0, .10)], .02)


def array(k, w, h):
    """Phased-array face looking to +Y, centre at the origin."""
    c = min(w, h) * .16; q = rrect(w, h, c)
    with k.at(Rx(-90)):                                                                # local: x across, y = -height, z = forward
        k.plate(q, -.09, .05, .025, .035, mat="paint2"); k.plate(inset(ccw(q), .055), .045, .062, .006, mat="dark")
        n, m = int((w - .16) / .098), int((h - .16) / .098)
        for i in range(n):
            for j in range(m):
                x, y = (i - (n - 1) / 2) * .098, (j - (m - 1) / 2) * .098
                if abs(x) / (w / 2) + abs(y) / (h / 2) > 1.72: continue
                with k.at(T(x, y, .060)): k.box(.080, .080, .016, .006, mat="paint" if (i // 4 + j // 4) % 2 else "paint2", lv=1); k.box(.026, .026, .022, .003, mat="copper", lv=1)
        for i in range(1, 3):                                                          # seams of the modules
            with k.at(T(-w / 2 + w * i / 3, 0, .055)): k.box(.022, h - .13, .034, .005, mat="paint2")
        with k.at(T(0, 0, .055)): k.box(w - .13, .022, .034, .005, mat="paint2")
        for s in (-1, 1):                                                              # coloured frame
            with k.at(T(0, s * (h / 2 + .005), -.05)): k.box(w - 2 * c, .075, .13, .018, .018, mat="team")
            with k.at(T(s * (w / 2 + .005), 0, -.05)): k.box(.075, h - 2 * c, .13, .018, .018, mat="team")
        for i in range(5):                                                             # ribs and coolers behind
            with k.at(T(-w * .40 + w * .20 * i, 0, -.17)): k.box(.040, h * .86, .09, .010, mat="paint2")
        for i in range(4):
            for s in (-1, 1):
                with k.at(T(-w * .30 + w * .20 * i, s * h * .22, -.088), Rx(180)): P.vent(k, w * .14, h * .30, .035, lv=1)
        for s in (-1, 1): k.pipe([(-w * .42, s * h * .36, -.18), (w * .42, s * h * .36, -.18)], .020, (10, 5), "copper", collars=True)


def iff(k, w):
    """Interrogator bar on the top."""
    with k.at(T(0, 0, 0)): k.cyl(.022, .16, (10, 5), "steel")
    with k.at(T(0, 0, .15)):
        k.box(w, .075, .10, .014, .014, mat="paint")
        for i in range(8):
            with k.at(T(-w * .44 + w * .88 * i / 7, .038, .05), Rx(-90)): k.box(w * .08, .07, .008, .002, mat="dark", lv=1)
        lamps(k, [(0, 0, .10)], .022)


def spin4(k):
    zc = .86; yoke(k, .42, zc, .24)
    with k.at(T(0, .20, zc), Rx(22)): array(k, 2.35, 1.20);
    k.hull([(sx * .32, y, z) for sx in (-1, 1) for y, z in ((.10, zc - .20), (.10, zc + .16), (-.18, zc - .14), (-.18, zc + .12))], "paint2")
    with k.at(T(0, -.18, zc + .02), Rx(62)): reflector(k, .56)
    k.hull([(sx * .12, y, z) for sx in (-1, 1) for y, z in ((-.10, .14), (-.34, .18), (-.10, .40), (-.34, .34))], "paint2")
    with k.at(T(0, .0, zc + .53)): iff(k, 1.05)


def spin5(k):
    zc = 1.08; yoke(k, .52, zc, .27)
    with k.at(T(0, .28, zc), Rx(22)): array(k, 3.05, 1.52)
    k.hull([(sx * .42, y, z) for sx in (-1, 1) for y, z in ((.16, zc - .28), (.16, zc + .22), (-.22, zc - .20), (-.22, zc + .16))], "paint2")
    k.hull([(sx * 1.16, y, z) for sx in (-1, 1) for y, z in ((-.12, zc - .07), (-.12, zc + .07), (.06, zc - .08), (.06, zc + .08))], "paint")      # cross beam
    with k.at(T(0, -.24, zc + .02), Rx(60)): reflector(k, .66)
    for s in (-1, 1):
        with k.at(T(s * 1.02, -.13, zc + .02), Rx(58)): reflector(k, .40, "paint2")
    k.hull([(sx * .14, y, z) for sx in (-1, 1) for y, z in ((-.10, .16), (-.40, .20), (-.10, .52), (-.40, .42))], "paint2")
    with k.at(T(0, -.42, .16)): k.box(.44, .16, .26, .03, .03, mat="team", side="paint2")
    with k.at(T(0, -.02, zc + .68)): iff(k, 1.40)
    for s in (-1, 1):
        with k.at(T(s * .85, .02, zc + .60)): P.mast(k, .36, .014, 1)


# ---------------------------------------------------------------- equipment on the pad
def cabin(k):
    """Operator cabin, 1.0 x .52, windows outwards (+X)."""
    p = [(-.24, -.48), (.12, -.48), (.26, -.32), (.26, .32), (.12, .48), (-.24, .48)]
    k.plate(inset(p, -.035), 0, .06, .012, mat="paint2"); z = tower(k, p, .05, .42, .92, .07, .03, roof_mat="paint", win=.042)
    with k.at(T(-.02, .22, z)): k.box(.30, .30, .035, .010, mat="team", side="paint2"); P.fan(k, .11, .075)
    with k.at(T(-.02, -.20, z)): P.cuboid(k, .26, .30, .09, 1, mat="paint2")
    with k.at(T(-.14, -.40, z)): P.mast(k, .42, .012, 2)
    with k.at(frame((.0, .463, .17), (-1, 0, 0), (0, 1, 0))): P.hatch(k, .16, .24, .03)
    lamps(k, [(.17, s * .30, z) for s in (-1, 1)], .018)


def power(k):
    """Generator and coolers."""
    k.box(.42, .70, .05, .01, mat="dark")
    with k.at(T(0, -.12, .04)): k.box(.34, .40, .22, .022, .02, mat="paint2");
    with k.at(T(0, -.12, .26)): P.fan(k, .15, .045)
    with k.at(T(0, .22, .04)): k.box(.34, .20, .28, .02, .015, mat="team", side="paint2"); louvre(k, .22, .12, .30)
    with k.at(frame((.172, -.12, .15), (0, 1, 0), (1, 0, 0))): louvre(k, .32, .13, .025)
    k.pipe([(-.17, -.20, .20), (-.25, -.20, .20), (-.30, -.20, .02)], .026, (12, 5), "copper", collars=True)


def radome(r):
    """Ball under weather skin on a drum."""
    def f(k):
        k.lathe([(r * .98, 0), (r * .98, .05), (r * .80, .08), (r * .76, .17), (r * .84, .20), (r * .84, .23)], (48, 18), ["paint2", "steel", "paint2", "paint2", "team", "dark"]); P.bolt_ring(k, r * .90, 18, .009, z=.065)
        n = 14 if k.hi else 7; a0 = -36
        with k.at(T(0, 0, .22 + r * math.sin(math.radians(-a0)))):
            ang = [math.radians(a0 + (89 - a0) * i / n) for i in range(n + 1)]
            k.lathe([(r * math.cos(a), r * math.sin(a)) for a in ang], (56, 20), "white")
            sp = lambda a, e: Vector((*pt(math.cos(math.radians(e)), a), math.sin(math.radians(e)))) * r * 1.001
            for i in range(12):                                                        # seams of the panels, brick pattern
                for e0, e1, o in ((-30, 8, 0), (8, 42, 15), (42, 70, 0)):
                    if e0 == 42 and i % 2: continue
                    k.pipe([sp(30 * i + o, e0 + (e1 - e0) * t / 4) for t in range(5)], r * .010, (5, 3), "paint", lv=1, bend=0)
            for e in (8, 42, 70):
                c, z = r * math.cos(math.radians(e)), r * math.sin(math.radians(e)); k.lathe([(c - .004, z - r * .012), (c + r * .012, z - r * .006), (c + r * .008, z + r * .012), (c - .008, z + r * .012)], (64, 12), "paint", lv=1, closed=True)
            with k.at(T(0, 0, r * .995)): lamps(k, [(0, 0, 0)], .022)
    return f


def relay(k):
    """Small fixed dish on a post, looks to +X and up."""
    k.plate(rrect(.26, .26, .05), 0, .06, .015, mat="paint2"); k.cyl(.045, .40, (18, 7), "paint", c=.005)
    with k.at(T(0, 0, .40)): k.box(.13, .15, .13, .02, .02, mat="team", side="paint2")
    with k.at(T(.08, 0, .48), Ry(52)): reflector(k, .27, "paint2", (48, 16))
    k.pipe([(-.05, .03, .40), (-.08, .03, .30), (-.07, .03, .05)], .012, (8, 4), "copper", lv=1)


def facet_panel(k):
    """Fixed array panel on the rim, looks to +X, leans back."""
    k.hull([(x, s * y, z) for s in (-1, 1) for x, y, z in ((-.20, .30, 0), (.12, .34, 0), (.12, .34, .06), (-.10, .26, .62), (-.20, .26, .60))], "paint2")
    with k.at(T(.045, 0, .33), Rz(-90), Rx(17)): array(k, .62, .56)
    with k.at(frame((-.205, 0, .30), (0, -1, 0), (-1, 0, 0))): louvre(k, .34, .30)


def whips(k):
    k.plate(rrect(.24, .50, .05), 0, .07, .015, mat="paint2")
    for y, h in ((-.16, 1.0), (0, .72), (.16, 1.25)):
        with k.at(T(0, y, .06)): P.mast(k, h, .015, 2)


def duct(k):
    """Waveguide from the cabin to the mast, along +X from x = .55 to 1.25, on supports."""
    for y in (-.06, .06): k.pipe([(.40, y, .06), (1.30, y, .06)], .030, (14, 6), "copper" if y > 0 else "steel", collars=True)
    for x in (.62, .98):
        with k.at(T(x, 0, -.01)): k.box(.06, .22, .11, .012, mat="paint2")


def tray(k): cable_tray(k, .56, 4, .032)
def tail(k): cable_drop(k, Z0, 4, .032)


BEAR = {1: 1.10, 2: 1.72, 3: 0, 4: 0, 5: 0}
MSEG = {3: (3, 1.0), 4: (4, 1.06), 5: (5, 1.12)}
for _l, (_n, _s) in MSEG.items(): BEAR[_l] = Z0 + (.55 + _n * MH + .30) * _s

PARTS = {"pad": pad, "ring_a": ring(1.235, 1.52, True), "ring_b": ring(1.53, 1.86, True), "ring_c": ring(1.87, 2.22, True), "ring_d": ring(2.23, 2.60, False),
         "tripod": tripod, "lattice": lattice, "mbase": mbase, "mseg": mseg, "mtop": mtop, "stay": stay,
         "spin1": spin1, "spin2": spin2, "spin3": spin3, "spin4": spin4, "spin5": spin5,
         "cabin": cabin, "power": power, "radome_s": radome(.27), "radome_l": radome(.42), "relay": relay, "facet_panel": facet_panel, "whips": whips, "duct": duct, "tray": tray, "tail": tail}


# ---------------------------------------------------------------- stand-ins for the last LOD
def far_ring(r0, r1, team):
    def f(k):
        z = Z0 + .01
        for a, m in ((-22.5, "team" if team else "paint2"), (0, "paint2")):
            q = [(*pt(r0, a), z), (*pt(r1, a), z), (*pt(r1, a + 22.5), z), (*pt(r0, a + 22.5), z), (*pt(r1, a), 0), (*pt(r1, a + 22.5), 0)]
            k.raw(q, [[0, 1, 2, 3]], m, 0, None); k.raw(q, [[1, 4, 5, 2]], "paint2", 0, None) if not team else None
    return f


def far_array(w, h, zc, y, dishes):
    """Antenna of levels 4 and 5: panel with coloured edges, yoke, dishes behind."""
    def f(k):
        bx = lambda x0, x1, y0, y1, z0, z1, m: k.hull([(a, b, c) for a in (x0, x1) for b in (y0, y1) for c in (z0, z1)], m)
        with k.at(T(0, y, zc), Rx(22)):
            bx(-w / 2, w / 2, -.12, .07, -h / 2, h / 2, "paint2")
            for s in (-1, 1): bx(-w * .44, w * .44, -.12, .10, s * h / 2 - .045, s * h / 2 + .045, "team")
            for s in (-1, 1): bx(s * w / 2 - .045, s * w / 2 + .045, -.12, .10, -h * .36, h * .36, "team")
        bx(-w * .17, w * .17, -.10, .10, .02, zc + .08, "paint2")
        for x, yy, r in dishes:
            with k.at(T(x, yy, zc + .02), Rx(60)): k.lathe([(r * .15, 0), (r, r * .30), (r * .1, r * .06)], (7, 7), ["paint2", "paint", "paint"])
        with k.at(T(0, -.02, zc + h * .47)): bx(-w * .22, w * .22, -.04, .04, .10, .22, "paint")
    return f


def far_tube(r0, z0, r1, z1, n, m):
    def f(k):
        c = lambda r, z: [(*pt(r, 360 * (i + .5) / n), z) for i in range(n)]; k.raw(c(r0, z0) + c(r1, z1), [[i, (i + 1) % n, n + (i + 1) % n, n + i] for i in range(n)], m, 0, None)
    return f


FAR = {"mbase": far_tube(.66, 0, .33, .55, 6, "paint2"), "mseg": far_tube(MR, 0, MR, MH, 5, "paint2"), "mtop": far_tube(MR, 0, .44, .14, 6, "paint2"), "ring_a": far_ring(1.235, 1.52, True), "ring_b": far_ring(1.53, 1.86, True), "ring_c": far_ring(1.87, 2.22, True), "ring_d": far_ring(2.23, 2.60, False),
       "spin4": far_array(2.35, 1.20, .86, .20, [(0, -.18, .56)]), "spin5": far_array(3.05, 1.52, 1.08, .28, [(0, -.24, .66), (-1.02, -.13, .40), (1.02, -.13, .40)])}
LS = .90                                                    # size of the finished structure against the part list below


def SPIN(L): return (0, 0, BEAR[L] * LS)


def layout(L):
    out = []; add = lambda p, *m: out.append((p, mul(m)))
    add("pad"); d = Z0 - .015
    for q in ("ring_a", "ring_b", "ring_c", "ring_d")[:L - 1]:
        for i in range(8): add(q, Rz(45 * i))
    if L == 1: add("tripod")
    elif L == 2: add("lattice")
    else:
        n, s = MSEG[L]; b = T(0, 0, Z0) @ Sc(s); add("mbase", b)
        for i in range(n): add("mseg", b, T(0, 0, .55 + MH * i), Rz(90 * (i % 2)))
        add("mtop", b, T(0, 0, .55 + MH * n))
        if L == 5:
            for a in (45, 135, 225, 315): add("stay", Rz(a), Sc(1.0))
    add("spin%d" % L, T(0, 0, BEAR[L]))
    if L == 1:
        add("power", Rz(20), T(.84, 0, Z0), Sc(.62))
    if L == 2:
        add("cabin", Rz(180), T(1.28, 0, d), Sc(.86)); add("power", Rz(0), T(1.24, 0, d), Sc(.85)); add("duct", Rz(180), T(-.18, 0, Z0), Sc(.95))
    if L == 3:
        add("cabin", Rz(180), T(1.48, 0, d)); add("duct", Rz(180), T(-.10, 0, Z0)); add("power", Rz(315), T(1.46, 0, d)); add("radome_s", Rz(45), T(1.46, 0, d), Sc(1.15)); add("relay", Rz(100), T(1.56, 0, d))
    if L == 4:
        add("cabin", Rz(180), T(1.62, 0, d), Sc(1.08)); add("duct", Rz(180), T(-.02, 0, Z0), Sc(1.05)); add("power", Rz(315), T(1.60, 0, d), Sc(1.05)); add("radome_l", Rz(42), T(1.62, 0, d)); add("radome_s", Rz(82), T(1.72, 0, d), Sc(1.1))
        for a in (112, 142): add("relay", Rz(a), T(1.80, 0, d), Sc(1.05))
        add("power", Rz(225), T(1.60, 0, d), Sc(1.05)); add("facet_panel", Rz(0), T(1.80, 0, d))
    if L == 5:
        add("cabin", Rz(180), T(1.90, 0, d), Sc(1.15)); add("duct", Rz(180), T(.05, 0, Z0), Sc(1.15)); add("power", Rz(315), T(1.66, 0, d), Sc(1.05)); add("power", Rz(225), T(1.66, 0, d), Sc(1.05))
        add("radome_l", Rz(40), T(1.90, 0, d), Sc(1.12)); add("radome_l", Rz(140), T(1.90, 0, d), Sc(1.0)); add("radome_s", Rz(72), T(2.10, 0, d), Sc(1.15)); add("radome_s", Rz(108), T(2.10, 0, d), Sc(1.15)); add("radome_s", Rz(90), T(1.52, 0, d), Sc(1.0))
        for a in (0, 90, 248, 292): add("facet_panel", Rz(a), T(2.26 if a != 90 else 2.30, 0, d), Sc(1.0))
        for a in (22, 158, 202, 338): add("relay", Rz(a), T(2.30, 0, d), Sc(1.05))
    if L >= 3: add("whips", Rz(248 if L < 5 else 270 + 45), T({3: 1.40, 4: 1.86, 5: 2.26}[L], 0, d), Sc({3: .8, 4: .95, 5: 1.0}[L]))
    e = {1: 1.197, 2: 1.49, 3: 1.825, 4: 2.18, 5: 2.55}[L]; off = {1: 0, 2: 0}.get(L, 0)
    for i in range({1: 1, 2: 1, 3: 1, 4: 2, 5: 3}[L]): add("tray", T(off, -e + .56 * (i + 1), Z0 - .01))
    add("tail", T(off, -e, 0))
    return [(p, Sc(LS) @ m) for p, m in out]


def empties(L): return {}
