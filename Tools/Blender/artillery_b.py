"""Artillery, second design: a crossbow.  Two long open rails with a glowing channel, forward-swept arms that carry the capacitor
banks, heavy feeder cables from the tips back to the breech, compact hull behind."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from hs import *
import parts as P
from asm import *

NAME = "Ship_Artillery_B"; LEN = 10.6; HEAT = (-4.70, -5.35); SOOT = (-2.8, -4.9)
GZ = .74                                                # middle of the rails
HULL = Shell([(y, [(0, z), (d, z), (s, sz), (s, lz), (b, kz), (0, kz)]) for y, d, z, s, sz, lz, b, kz in (
    (1.95, .34, .26, .52, .06, -.12, .30, -.26),
    (1.10, .48, .36, .78, .10, -.20, .46, -.44),
    (-.40, .58, .42, 1.04, .12, -.28, .62, -.58),
    (-2.60, .62, .44, 1.14, .12, -.30, .70, -.62),
    (-3.80, .58, .40, 1.04, .10, -.26, .62, -.54),
    (-4.30, .48, .32, .86, .05, -.20, .50, -.42))])


def railx(y): return .335 if y < 3.6 else .335 + (y - 3.6) * .035          # the rails open a little at the muzzle


def rail(k):
    """Right rail: conductor inside, armoured spine outside."""
    sec = lambda y, w, h, dz=0: [(railx(y) - .10, y, GZ - h * .80 + dz), (railx(y) + w * .55, y, GZ - h + dz), (railx(y) + w, y, GZ - h * .45 + dz),
                                 (railx(y) + w, y, GZ + h * .45 + dz), (railx(y) + w * .55, y, GZ + h + dz), (railx(y) - .10, y, GZ + h * .80 + dz)]
    k.loft([sec(-1.55, .24, .30), sec(.6, .24, .30), sec(2.6, .21, .26), sec(4.25, .19, .23)], "paint2")
    # copper conductor bars on the inner face
    for dz in (-.13, .0, .13):
        k.loft([[(railx(y) - .10 - a, y, GZ + dz + b) for a, b in ((-.01, -.045), (.032, -.035), (.032, .035), (-.01, .045))] for y in (-1.5, 1.5, 4.9)], "copper" if dz else "steel")
    # armour on top and at the side, in segments between the yokes
    ys = [-.92, -.10, .72, 1.52, 2.30, 3.06, 3.80]
    for i, (a, b) in enumerate(zip(ys[:-1], ys[1:])):
        y0, y1 = a + .13, b - .13; f = 1 - max(0, (a - .6)) * .06; h = .30 * f; w = .24 * f; m = "team" if i in (1, 3, 5) else "paint"
        k.hull([(railx(y) + x, y, GZ + z) for y in (y0, y1) for x, z in ((-.07, h * .84), (w * .5, h * 1.0), (-.055, h * .84 + .05), (w * .48, h + .045))], m)
        k.hull([(railx(y) + x, y, GZ + z) for y in (y0, y1) for x, z in ((w * .62, h * .97), (w * 1.02, h * .46), (w * .66, h * .97 + .045), (w * 1.02 + .05, h * .50))], "paint" if m == "team" else "paint2")
        with k.at(frame((railx((y0 + y1) / 2) + w + .002, (y0 + y1) / 2, GZ), (0, 1, 0), (1, 0, 0))):
            k.plate(rrect(y1 - y0, h * .78, .04), -.02, .035, .012, mat="paint", side="paint2")
            with k.at(T(0, 0, .035)):
                if i % 3 == 0: P.vent(k, .24, .12, .025, lv=1)
                elif i % 3 == 1: P.hatch(k, .22, .15, .02)
                else: P.windows(k, 5, lit=.6)
                P.bolts(k, [(sx * ((y1 - y0) / 2 - .05), sy * h * .28) for sx in (-1, 1) for sy in (-1, 1)], .013, .010)
        with k.at(T(railx(y0) + w * .18, (y0 + y1) / 2, GZ + h * .93 + .045)):
            if i % 2: P.hatch(k, .12, .22, .018, m)
            else: P.vent(k, .11, .24, .02, lv=1)
    # muzzle prong: hardened claw with electrodes
    x = railx(4.25)
    k.loft([[(x + u, y, GZ + v) for u, v in q] for y, q in (
        (3.93, ((-.10, -.24), (.16, -.31), (.29, -.12), (.29, .12), (.16, .31), (-.10, .24))),
        (4.45, ((-.10, -.26), (.22, -.33), (.37, -.13), (.37, .13), (.22, .33), (-.10, .26))),
        (4.95, ((-.08, -.20), (.18, -.25), (.30, -.10), (.30, .10), (.18, .25), (-.08, .20))),
        (5.30, ((-.05, -.10), (.05, -.12), (.11, -.05), (.11, .05), (.05, .12), (-.05, .10))))], "paint2")
    k.hull([(x + u, y, GZ + v) for y, u, v in ((4.02, -.06, .26), (4.02, .15, .32), (4.45, -.06, .275), (4.45, .20, .335), (4.90, -.05, .22), (4.90, .16, .26),
                                               (4.05, -.045, .31), (4.05, .14, .37), (4.45, -.045, .325), (4.45, .19, .385), (4.86, -.04, .265), (4.86, .15, .305))], "team")
    k.hull([(x + u, y, GZ + v) for y, u, v in ((4.02, .30, -.12), (4.02, .30, .12), (4.45, .37, -.13), (4.45, .37, .13), (4.90, .31, -.09), (4.90, .31, .09),
                                               (4.06, .36, -.10), (4.06, .36, .10), (4.45, .43, -.11), (4.45, .43, .11), (4.86, .37, -.07), (4.86, .37, .07))], "paint")
    for i in range(4):                                  # heat bands on the electrode
        y = 4.98 + i * .075; s = 1 - i * .16
        k.hull([(x + u * s, yy, GZ + v * s) for yy in (y, y + .035) for u, v in ((-.09, -.20), (.18, -.25), (.30, -.10), (.30, .10), (.18, .25), (-.09, .20))], "steel" if i % 2 else "nozzle", lv=1)
    with k.at(T(x + .36, 4.45, GZ + .20)): P.lamp(k, .028)
    k.pipe([(x + .20, 3.55, GZ - .16), (x + .30, 3.80, GZ - .17), (x + .24, 4.10, GZ - .17)], .026, (12, 5), "copper", collars=True)


def yoke(k, y, s, big=False):
    """Clamp round both rails: posts, lower beam, narrow bridge above so that the channel stays visible."""
    x = railx(y) + .24 * s + .06; h = .30 * s + .07; d = .11 if big else .075
    for sx in (-1, 1):
        k.hull([(sx * (x + a), y + b, GZ + c) for b in (-d, d) for a, c in ((-.03, -h), (.06, -h + .08), (.06, h - .10), (-.03, h), (-.10, h), (-.10, -h))], "paint2")
        with k.at(frame((sx * (x + .06), y, GZ), (0, 1, 0), (sx, 0, 0))):
            k.box(d * 1.5, .22, .035, .01, mat="yellow" if big else "paint", side="paint2")
            for v in (-.07, .07):
                with k.at(T(0, v, .035)): k.cyl(.022, .018, 6, "steel", c=.004, lv=1)
    k.plate([(-x, y - d), (x, y - d), (x, y + d), (-x, y + d)], GZ - h - .06, GZ - h + .05, .02, mat="paint2")
    k.plate([(-x + .02, y - d * .62), (x - .02, y - d * .62), (x - .02, y + d * .62), (-x + .02, y + d * .62)], GZ + h - .03, GZ + h + .045, .018, mat="paint2")
    with k.at(T(0, y, GZ + h + .045)): k.box(.20, d * 1.0, .025, .006, mat="dark", lv=1)


def capacitor(k, r, h):
    k.lathe([(r * 1.12, 0), (r * 1.12, h * .10), (r, h * .13), (r, h * .74), (r * .90, h * .80), (r * .62, h * .84), (r * .62, h * .95), (r * .22, h * .97), (r * .22, h * 1.10)], (40, 16),
            ["dark", "paint2", "paint", "paint", "steel", "copper", "copper", "steel"])
    k.lathe([(r * 1.00, h * .30), (r * 1.045, h * .32), (r * 1.045, h * .40), (r * 1.0, h * .42)], (40, 16), "glow")
    for z in (.18, .55, .66):
        with k.at(T(0, 0, h * z)): k.lathe([(r, 0), (r * 1.06, .008), (r * 1.06, .028), (r, .036)], 40, "steel", lv=1)
    P.bolt_ring(k, r * .78, 8, .010, z=h * .82)


def limb(k):
    """Right arm of the bow, swept forward."""
    q = [(.92, -.28), (1.30, -.02), (2.36, 1.12), (2.62, 1.12), (2.62, .66), (1.72, -.62), (.92, -1.30)]
    z0, z1 = -.16, .20
    slab(k, [(.90, -.30), (1.34, .02), (2.40, 1.10), (2.66, .74), (1.72, -.66), (.90, -1.32)], z0, z1)
    up = [(1.0, -.42), (1.30, -.06), (2.36, 1.02), (2.58, .72), (1.68, -.60), (1.0, -1.16)]
    for t in cut_poly(ccw(up), (1.04, -.62), (2.50, .93)):                       # leading half in armour, rear half carries the bank
        lead = centre(t)[1] - centre(t)[0] * 1.06 > -1.75
        deck(k, t, z1, .34, "team" if lead else "paint2", "paint2", 0, angle=46, detail=.7 if lead else .2)
    d = Vector((1.46, 1.55, 0)).normalized(); n = Vector((d.y, -d.x, 0))
    for i in range(5):
        p = Vector((1.36, -.55, 0)) + d * (i * .345)
        with k.at(T(p.x, p.y, z1 + .02)): capacitor(k, .145, .40)
        if i < 4:
            a = p; b = p + d * .345
            k.pipe([(a.x, a.y, z1 + .45), (a.x + d.x * .17, a.y + d.y * .17, z1 + .50), (b.x, b.y, z1 + .45)], .022, (12, 5), "copper")
    # tip: gimballed pod with thrusters, armour cap
    with k.at(T(2.62, 1.02, .04), Rz(-6)):
        k.loft([[(x, y, z) for x, z in ((-.17 * s, -.13 * s), (-.08 * s, -.21 * s), (.08 * s, -.21 * s), (.17 * s, -.13 * s), (.17 * s, .13 * s), (.08 * s, .21 * s), (-.08 * s, .21 * s), (-.17 * s, .13 * s))] for y, s in ((.74, .35), (.52, .95), (-.44, 1.1), (-.62, .75))], "paint2")
        k.hull([(sx * x, y, z) for sx in (-1, 1) for x, y, z in ((.10, .48, .19), (.12, -.36, .225), (.06, .60, .13), (.085, .46, .245), (.10, -.33, .275), (.05, .57, .19))], "team")
        with k.at(T(0, .06, .262)): P.vent(k, .13, .30, .022, lv=1)
        for s in (-1, 1):
            with k.at(frame((s * .185, .05, 0), (0, 1, 0), (s, 0, 0))): k.plate(rrect(.62, .20, .04), -.02, .03, .01, mat="paint", side="paint2"); P.vent(k, .22, .10, .045, lv=1)
        with k.at(T(0, -.60, 0), Rx(90)): k.lathe([(.10, -.02), (.085, .04), (.13, .20), (.115, .20), (.06, .06)], (32, 12), ["dark", "nozzle", "nozzle", "nozzle", "glow"])
        with k.at(T(0, .74, 0), Rx(-90)): P.lamp(k, .032)
    # bow string: thick feeders from the tip to the breech, with insulators
    for j, (r, m, dz, dx) in enumerate(((.050, "dark", .0, 0), (.034, "copper", .06, .10), (.026, "red", -.02, .17))):
        k.pipe([(2.56 - dx, .40 + dx * .4, .16 + dz), (2.30 - dx, -.32, .24 + dz), (1.44 - dx, -1.34, .44 + dz), (.76, -1.86 + dx * .8, .62 + dz)], r, (14, 6), m, bend=.35, collars=j < 2)
    for t in (.25, .55, .85):
        a, b = Vector((2.30, -.32, .24)), Vector((1.44, -1.34, .44)); p = a.lerp(b, t)
        with k.at(frame(p, (0, 0, 1), b - a), T(0, 0, -.06)): k.lathe([(.052, -.01), (.10, .01), (.10, .035), (.065, .05), (.10, .065), (.10, .09), (.052, .11)], (28, 10), "white")
    strut(k, (1.02, .10, -.02), (1.86, .50, .02), .055)
    with k.at(T(1.18, -1.02, .24)): P.cuboid(k, .26, .30, .16, 1, mat="paint2")


def build(k):
    k.group("hull")
    HULL.body(k)
    y0, y1 = 1.92, -4.28

    def half(sd):
        HULL.strip(k, 0, y0, y1, .24, ["paint2"] * 4 + ["dark"], h=(.012, .028), skip=0)
        HULL.strip(k, 1, y0, y1, .36, ["paint"] * 5 + ["paint2"], h=(.016, .04), skip=0, skew=.25)
        HULL.strip(k, 2, y0, y1, .16, ["paint"] * 3 + ["paint2"] * 2, h=(.012, .03), skip=.10, lv=1)
        HULL.strip(k, 3, y0, y1, .30, ["paint2"] * 3 + ["paint"], h=(.012, .03), lv=1)
        HULL.strip(k, 4, y0, y1, .5, ["paint2"] * 3 + ["dark"], h=(.012, .03), lv=1)
        HULL.armour(k, 1, .08, .94, 1.74, .98, .07, "paint", .25)
        HULL.armour(k, 1, .08, .92, .84, .10, .08, "team", .25)
        HULL.armour(k, 1, .06, .92, -1.52, -2.40, .09, "paint", .25, part=lambda q: P.vent(q, .36, .18, .03, lv=1))
        HULL.armour(k, 1, .08, .92, -2.54, -3.26, .08, "team", .25)
        HULL.armour(k, 1, .08, .92, -3.40, -4.06, .08, "paint", .25, part=lambda q: P.hatch(q, .24, .20, .02))
        for y, n in ((.6, 8), (-1.8, 9), (-3.3, 8)):
            with k.at(HULL.on(2, .42, y, .022)): P.windows(k, n)
        for y in (1.6, -.1, -3.95):
            with k.at(HULL.on(2, .5, y, .026)): P.lamp(k, .020)
        # deck conduits beside the rails
        for x, r, m in ((.50, .024, "copper"), (.555, .016, "dark")):
            k.pipe([(x * .8, 1.7, .33), (x * .92, .9, .41), (x, -.3, .455), (x, -1.5, .465)], r, (10, 5), m, collars=True)
    k.both(half)
    for y in (1.35, .35, -.55):
        with k.at(T(0, y, HULL.prof(y)[0][1])): P.greebles(k, .54, .66, .12, .024, lo_min=.004)

    k.group("rails"); k.both(lambda s: rail(k))
    # channel floor: segmented drive coils with a glowing gap
    k.group("channel")
    k.loft([[(-.20, y, z), (.20, y, z), (.20, y, z + .05), (-.20, y, z + .05)] for y, z in ((-1.5, GZ - .27), (2.6, GZ - .22), (4.2, GZ - .19))], "dark")
    for i in range(26):
        y = -1.36 + i * .215; z = GZ - .215 + max(0, y) * .014
        with k.at(T(0, y, z)):
            k.box(.36, .13, .055, .012, mat="copper" if i % 3 else "steel", lv=0)
            if i < 25:
                with k.at(T(0, .1075, -.005)): k.box(.34, .060, .035, .005, mat="glow", lv=0)
    k.group("yokes")
    for y, s, b in ((-.92, 1.0, True), (-.10, 1.0, False), (.72, .99, False), (1.52, .95, True), (2.30, .90, False), (3.06, .86, False), (3.80, .82, True)): yoke(k, y, s, b)
    # keel girder that carries the free part of the rails
    k.loft([[(-w, y, zt), (w, y, zt), (w * .6, y, zb), (-w * .6, y, zb)] for y, w, zt, zb in ((1.4, .26, GZ - .36, .02), (2.6, .20, GZ - .32, .20), (3.9, .14, GZ - .28, .34))], "paint2")
    for y in (1.95, 2.70, 3.42):
        for sx in (-1, 1):
            with k.at(frame((sx * (.26 - (y - 1.4) * .042), y, GZ - .42), (0, 1, 0), (sx, 0, -.4))): P.vent(k, .36, .10, .025, lv=1)

    for sx, n in ((1, "limbR"), (-1, "limbL")):
        k.group(n)
        with k.at(Sc(sx, 1, 1)): limb(k)

    # breech house with the loader: slugs in open racks at both sides
    k.group("breech")
    b = sym([(0, -1.36), (.56, -1.36), (.78, -1.62), (.78, -2.42), (.60, -2.72), (0, -2.72)])
    t = sym([(0, -1.50), (.48, -1.50), (.62, -1.70), (.62, -2.36), (.48, -2.58), (0, -2.58)])
    k.loft([[(x, y, .40) for x, y in ccw(b)], [(x, y, .74) for x, y in ccw(b)], [(x, y, 1.20) for x, y in ccw(t)]], "paint2")
    deck(k, inset(ccw(t), .02), 1.195, .20, "paint", "paint2", .15, detail=.6, th=(.03, .045))
    k.plate(sym([(0, -1.56), (.20, -1.56), (.20, -2.50), (0, -2.50)]), 1.20, 1.265, .014, mat="team", side="paint2")
    with k.at(T(0, -1.84, 1.265)): P.text(k, "27", .27, "white")
    with k.at(T(0, -2.26, 1.265)): P.vent(k, .24, .24, .03, lv=1)
    k.hull([(sx * x, y, z) for sx in (-1, 1) for x, y, z in ((.50, -1.38, .50), (.50, -1.12, .52), (.44, -1.12, 1.02), (.46, -1.52, 1.16), (.44, -1.40, 1.18))], "paint")
    for sx in (-1, 1):
        with k.at(frame((sx * .74, -2.02, .97), (0, 1, 0), (sx, 0, .36))): k.plate(rrect(.60, .30, .05), -.03, .045, .014, mat="paint", side="paint2"); P.vent(k, .34, .16, .065, lv=1)
        with k.at(T(sx * .44, -2.44, 1.22)): P.mast(k, .40 if sx > 0 else .26, .011, 2)
        with k.at(T(sx * .44, -1.72, 1.23)): P.dome(k, .065, "black")
        k.group("rack" + ("R" if sx > 0 else "L"))
        with k.at(Sc(sx, 1, 1), T(1.06, -1.98, .30), Ry(22)):
            k.plate([(-.26, -.58), (.30, -.58), (.30, .58), (-.26, .58)], -.02, .05, .015, mat="dark")
            for i in range(4):
                with k.at(T(-.19 + i * .145, -.50, .125), Rx(-90)):
                    k.lathe([(.050, 0), (.062, .02), (.062, .62), (.050, .70), (.030, .86), (.006, .96)], (24, 10), ["copper", "steel", "steel", "paint2", "paint2", "red"])
                    with k.at(T(0, 0, .60)): k.lathe([(.060, 0), (.066, .01), (.066, .05), (.060, .06)], 24, "yellow", lv=1)
            for y in (-.42, .02, .34): 
                with k.at(T(.025, y, .165)): k.box(.62, .06, .045, .01, mat="paint2")
            k.plate([(.31, -.60), (.40, -.56), (.40, .56), (.31, .60)], -.06, .24, .02, mat="team", side="paint2")
        k.group("breech")

    # bridge, stern
    k.group("bridge")
    q = sym([(0, -2.74), (.52, -2.74), (.72, -2.96), (.72, -3.82), (.54, -4.06), (0, -4.06)])
    slab(k, q, .40, .70)
    deck(k, inset(ccw(q), .05), .70, .18, "paint", "paint2", .3, detail=.5, th=(.02, .03))
    zt = tower(k, sym([(0, -2.86), (.30, -2.88), (.46, -3.08), (.46, -3.44), (.34, -3.60), (0, -3.60)]), .70, .62, win=.044)
    k.plate(sym([(0, -2.98), (.14, -2.98), (.14, -3.50), (0, -3.50)]), zt - .01, zt + .028, .01, mat="team")
    with k.at(T(0, -3.32, zt + .02)): P.radar_bar(k, .40)
    with k.at(T(.32, -3.14, zt)): P.dome(k, .065)
    with k.at(T(-.32, -3.36, zt)): P.mast(k, .44, .012, 2)
    with k.at(T(0, -3.84, .72)): P.greebles(k, .96, .26, .13, .016, lo_min=.004)
    for sx in (-1, 1):
        with k.at(T(sx * .60, -3.30, .73)): P.tank(k, .070, .50, "paint")
    # one long radiator each side, drooping, swept back
    k.group("rads")

    def rad(sd):
        with k.at(T(1.06, -3.20, .0), Rz(-14), Ry(12), T(.56, 0, 0)): radiator(k, 1.02, 1.08, .055, fins=20)
        for y in (-2.92, -3.36): k.pipe([(.98, y, .10), (1.12, y - .02, .12), (1.24, y - .06, .06)], .032, (12, 5), "copper")
        strut(k, (1.0, -3.0, -.22), (1.62, -3.24, -.14), .040)
    k.both(rad)
    k.group("stern")
    k.plate(sym([(0, -4.20), (1.04, -4.20), (.96, -4.50), (0, -4.56)]), -.40, .34, .05, .05, mat="paint2")
    with k.at(T(0, -4.38, .34)): P.greebles(k, 1.5, .24, .11, .016, lo_min=.004)
    k.both(lambda s: k.hull([(.56, -4.22, .34), (1.04, -4.22, .30), (.58, -4.66, .35), (.96, -4.64, .30), (.60, -4.24, .42), (.99, -4.24, .38), (.62, -4.62, .41), (.92, -4.60, .36)], "team"))
    for i, (x, r) in enumerate(((-.70, .33), (.70, .33), (0, .38))):
        k.group("eng%d" % i)
        with k.at(T(x, -4.46, -.03)): P.thruster(k, r, .78, 14)
    k.group("belly")
    k.plate(sym([(0, 1.2), (.26, 1.0), (.42, .0), (.44, -3.2), (.30, -3.8), (0, -3.9)]), -.80, -.52, .06, .08, mat="paint2")
    for y in (.2, -1.2, -2.7):
        with k.at(T(0, y, -.79), Rx(180)): P.cuboid(k, .48, .8, .07, 1, mat="paint")
    k.group("hull")

    def deco(sd):
        with k.at(HULL.on(1, .50, -2.90 - .125, .083, (0, -1, 0))): P.text(k, "A-27", .17, "white")
        with k.at(HULL.on(1, .50, .47 - .125, .083, (0, -1, 0))): P.text(k, "27", .22, "white")
        with k.at(HULL.on(1, .50, 1.30 - .125, .073, (1, 0, 0))): P.hazard(k, .30, .05)
    k.both(deco)


EMPTIES = {"Engine_0": (-.70, -5.27, -.03), "Engine_1": (.70, -5.27, -.03), "Engine_2": (0, -5.27, -.03), "Muzzle_0": (0, 5.35, GZ)}
