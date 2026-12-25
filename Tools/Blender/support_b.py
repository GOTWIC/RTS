"""Support, second design: a floating workshop.  Open bay with spare parts under a travelling gantry crane, workshop containers and
round propellant tanks along the sides, telescopic boom with a grab at the bow, bridge tower off to starboard."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from hs import *
import parts as P
from asm import *
from support import drone, spool, girder

NAME = "Ship_Support_B"; LEN = 7.2; FINE = 0.06; HEAT = (-2.85, -3.40); SOOT = (-1.7, -3.0)
HULL = Shell([(y, [(0, z), (d, z), (s, sz), (s, lz), (b, kz), (0, kz)]) for y, d, z, s, sz, lz, b, kz in (
    (2.45, .52, .06, .66, -.04, -.20, .44, -.34),
    (1.90, .80, .10, .98, .00, -.28, .66, -.50),
    (-1.60, .80, .10, 1.00, .00, -.30, .70, -.54),
    (-2.35, .74, .10, .94, .00, -.28, .62, -.50),
    (-2.65, .66, .08, .84, -.02, -.24, .54, -.44))])


def container(k, i, w=.56, l=.76, h=.50):
    """Workshop container, door and windows towards +X, corrugated flanks."""
    c = .05
    k.plate([(-w / 2, -l / 2), (w / 2, -l / 2), (w / 2, l / 2), (-w / 2, l / 2)], 0, h, .035, .035, mat="paint2")
    m = ("team", "paint", "yellow")[i % 3]
    k.plate([(-w / 2 + c, -l / 2 + c), (w / 2 - c, -l / 2 + c), (w / 2 - c, l / 2 - c), (-w / 2 + c, l / 2 - c)], h - .01, h + .035, .012, mat=m, side="paint2")
    with k.at(T(0, 0, h + .035)):
        if i % 3 == 0:
            with k.at(T(0, .15, 0)): P.hatch(k, .22, .20, .02, m)
            with k.at(T(0, -.18, 0)): P.vent(k, .26, .16, .025, lv=1)
        elif i % 3 == 1:
            for y in (-.18, .18):
                with k.at(T(0, y, 0)): P.fan(k, .12)
        else:
            for y in (-.24, -.08, .08, .24): 
                with k.at(T(0, y, 0)): k.box(w * .7, .07, .022, .008, mat=m, lv=1)
    with k.at(T(w / 2, 0, h * .5), Ry(90)):                    # local x down, y along the ship
        k.plate(rrect(h * .74, l * .84, .03), -.01, .022, .008, mat="paint" if m != "paint" else "paint2", side="paint2")
        with k.at(T(-.06, .16, .022)): k.box(.15, .24, .012, .004, mat="black", lv=1); k.box(.12, .09, .016, .002, mat="window", lv=1)
        with k.at(T(.0, -.15, .022)): k.box(h * .60, .22, .020, .006, mat="paint2", lv=1); k.box(.05, .16, .026, .003, mat="yellow", lv=1)
        with k.at(T(-h * .40, -.15, .02)): k.box(.03, .16, .03, .004, mat="light", lv=1)
    for s in (-1, 1):
        for j in range(5):
            with k.at(T(-w * .36 + j * w * .18, s * l / 2, h * .5), Rx(-90 * s)): k.box(.045, h * .76, .016, .006, mat="paint", lv=1)
    for sx in (-1, 1):
        for sy in (-1, 1):
            for z in (0, h - .05):
                with k.at(T(sx * (w / 2 - .02), sy * (l / 2 - .02), z)): k.box(.065, .065, .055, .008, mat="steel", lv=1)


def ball(k, r, mat):
    """Propellant sphere in a cradle ring, resting at z = 0."""
    with k.at(T(0, 0, r * .98)):
        n = 9; prof = [(max(.0001, r * math.cos(math.radians(a))), r * math.sin(math.radians(a))) for a in [-90 + 180 * i / n for i in range(n + 1)]]
        k.lathe(prof, (56, 20), mat)
        k.lathe([(r * .985, -.045), (r * 1.06, -.04), (r * 1.06, .04), (r * .985, .045)], (56, 20), "paint2")
        for a in (0, 90):
            with k.at(Rz(a), Rx(90)): k.lathe([(r * .99, -.016), (r * 1.025, -.012), (r * 1.025, .012), (r * .99, .016)], 56, "steel", lv=1)
        with k.at(T(0, 0, r * .97)):
            k.cyl(.10, .05, (24, 10), "paint2", c=.012); k.cyl(.055, .085, (18, 8), "red", c=.01); P.bolt_ring(k, .08, 8, .008, z=.05)
        for a in range(0, 360, 60):
            with k.at(Rz(a + 30), T(r * 1.05, 0, 0), Ry(90)): k.box(.06, .10, .025, .006, mat="steel", lv=1)
    k.lathe([(r * .62, -.02), (r * .80, -.02), (r * .88, r * .42), (r * .80, r * .42)], (40, 16), "dark")


def boom(k):
    """Telescopic crane on a turntable at the origin, working forward; ends 1.72 ahead."""
    k.lathe([(.40, 0), (.40, .07), (.34, .10), (.32, .10), (.32, .19), (.27, .24)], (56, 24), ["paint2", "paint2", "steel", "dark", "paint2", "paint2"])
    P.bolt_ring(k, .37, 20, .013, z=.08)
    for i in range(24):
        with k.at(Rz(i * 15), T(.33, 0, .11)): k.box(.03, .04, .065, .004, mat="steel", lv=1)
    for s in (-1, 1): k.hull([(s * x, y, z) for x in (.13, .20) for y, z in ((-.26, .20), (.18, .20), (-.24, .60), (-.02, .60), (.14, .36))], "team")
    k.hull([(sx * .17, y, z) for sx in (-1, 1) for y, z in ((-.44, .24), (-.20, .22), (-.42, .50), (-.20, .52))], "yellow")     # counterweight
    with k.at(T(0, -.44, .37), Rx(90)): P.hazard(k, .28, .06)
    # cab on the left
    with k.at(T(-.335, .05, .22)):
        k.hull([(x, y, z) for x in (-.11, .11) for y, z in ((-.20, .0), (.16, .0), (.20, .12), (.10, .30), (-.20, .30))], "paint2")
        k.hull([(x, y, z) for x in (-.085, .085) for y, z in ((.10, .05), (.175, .05), (.207, .125), (.118, .278), (.05, .27))], "glass")
        k.hull([(x, y, z) for x in (-.117, -.09) for y, z in ((-.10, .12), (.12, .12), (.06, .26), (-.10, .26))], "glass")
        with k.at(T(0, -.03, .30)): P.hatch(k, .14, .16, .016, "team")
        with k.at(T(.0, .13, .285), Rx(-60)): k.box(.14, .035, .03, .006, mat="light", lv=1)
    a = Vector((0, -.10, .46)); d = Vector((0, 1, .065)).normalized()
    with k.at(T(*a), Ry(90), T(0, 0, -.225)): k.lathe([(.09, 0), (.10, .02), (.10, .43), (.09, .45)], (32, 14), "steel")
    # boom sections, each one smaller, with wear pads and stiffeners
    with k.at(frame(a, (1, 0, 0), d)):                                      # z along the boom, y points down
        for z0, z1, w, m in ((-.10, .78, .115, "yellow"), (.70, 1.22, .092, "paint"), (1.14, 1.56, .070, "steel")):
            k.loft([[(-w, -w * 1.15, z), (w, -w * 1.15, z), (w, w * 1.15, z), (-w, w * 1.15, z)] for z in (z0, z1)], m)
            k.loft([[(-w - .018, -w * 1.15 - .018, z), (w + .018, -w * 1.15 - .018, z), (w + .018, w * 1.15 + .018, z), (-w - .018, w * 1.15 + .018, z)] for z in (z1 - .09, z1)], "paint2")
            for j in range(4):
                z = z0 + (z1 - z0) * (.18 + .19 * j)
                for s in (-1, 1):
                    with k.at(T(s * w, 0, z), Ry(90 * s)): k.box(.03, w * 1.9, .014, .004, mat="paint2", lv=1)
                with k.at(T(0, -w * 1.15, z), Rx(90)): k.box(w * 1.5, .06, .012, .004, mat="dark", lv=1)
        k.pipe([(.03, -.15, .05), (.03, -.16, .70), (.03, -.13, 1.15), (.03, -.10, 1.60)], .012, (10, 4), "red", collars=True)
        k.pipe([(-.03, -.15, .05), (-.03, -.16, .70), (-.03, -.13, 1.15), (-.03, -.10, 1.60)], .012, (10, 4), "copper")
    strut(k, (0, .16, .24), (0, .60, .40), .052, "paint2")
    # wrist and three-finger grab
    e = a + d * 1.56
    with k.at(T(*e), Ry(90), T(0, 0, -.12)): k.lathe([(.085, 0), (.095, .02), (.095, .22), (.085, .24)], (28, 12), ["paint2", "steel", "paint2", "paint2"])
    with k.at(frame(e, (1, 0, 0), (0, 1, -.35))):
        k.lathe([(.06, .04), (.13, .10), (.13, .17), (.10, .20)], (32, 14), ["dark", "team", "team", "paint2"])
        for i in range(3):
            with k.at(Rz(i * 120 + 90)):
                k.hull([(x, y, z) for y in (-.032, .032) for x, z in ((.07, .16), (.12, .14), (.215, .30), (.165, .32))], "steel")
                k.hull([(x, y * t, z) for y in (-.032, .032) for x, z, t in ((.165, .28, 1), (.22, .28, 1), (.15, .48, .6), (.115, .46, .6))], "steel")
                strut(k, (.115, 0, .11), (.205, 0, .25), .014, lv=1)
        with k.at(T(0, 0, .20)): P.lamp(k, .035)
    for s in (-1, 1):
        with k.at(T(s * .13, e.y - .16, e.z + .02), Rx(-90)): k.box(.075, .085, .05, .01, mat="paint2", lv=0); k.box(.055, .06, .056, .004, mat="light", lv=1)


def gantry(k):
    """Portal crane across the bay, origin at rail height."""
    for sx in (-1, 1):
        k.plate([(sx * .72 - .075, -.40), (sx * .72 + .075, -.40), (sx * .72 + .075, .40), (sx * .72 - .075, .40)], .03, .14, .02, .02, mat="paint2")
        for y in (-.32, -.16, .16, .32):
            with k.at(T(sx * .72 - .05, y, .045), Ry(90)): k.cyl(.052, .10, (20, 8), "steel", c=.01)
        for y in (-1, 1):
            k.loft([[(sx * .72 - .05, y * a - .045, z), (sx * .72 + .05, y * a - .045, z), (sx * .72 + .05, y * a + .045, z), (sx * .72 - .05, y * a + .045, z)] for a, z in ((.30, .12), (.17, .86))], "yellow")
        with k.at(T(sx * .72, 0, .42)): k.box(.075, .42, .07, .012, mat="paint2")
        with k.at(T(sx * .775, 0, .455), Ry(90 * sx)): P.lamp(k, .02)
        k.pipe([(sx * .79, .22, .14), (sx * .79, .19, .55), (sx * .79, .12, .86)], .014, (8, 4), "red", lv=0)
    for y in (-.17, .17):                                                         # double beam
        k.plate([(-1.12, y - .06), (1.12, y - .06), (1.12, y + .06), (-1.12, y + .06)], .84, 1.02, .015, .015, mat="team", side="team")
        for j in range(11):
            with k.at(T(-1.0 + j * .2, y, 1.02)): k.box(.03, .10, .012, .003, mat="paint2", lv=1)
            for s in (-1, 1):
                with k.at(T(-.9 + j * .18, y + s * .06, .93), Rx(-90 * s)): k.cyl(.040, .008, 20, "black", lv=1)
    for sx in (-1, 1):
        k.plate([(sx * 1.12 - .05, -.26), (sx * 1.12 + .05, -.26), (sx * 1.12 + .05, .26), (sx * 1.12 - .05, .26)], .82, 1.05, .02, .02, mat="paint2")
        with k.at(T(sx * 1.17, 0, .93), Ry(90 * sx)): k.box(.10, .34, .03, .006, mat="paint2", lv=1); k.box(.06, .28, .036, .003, mat="light", lv=1)
    # trolley with winch, hook block and the plate it is carrying
    with k.at(T(-.16, 0, 1.02)):
        k.box(.40, .46, .06, .015, mat="paint2")
        with k.at(T(-.09, 0, .15), Rx(90), T(0, 0, -.14)):
            k.lathe([(.09, 0), (.09, .02), (.065, .025), (.065, .255), (.09, .26), (.09, .28)], (32, 14), ["paint2", "paint2", "copper", "paint2", "paint2"])
        with k.at(T(.10, 0, .06)): P.cuboid(k, .14, .34, .13, 1, mat="paint")
        for x in (-.10, .10):
            for y in (-.05, .05): k.pipe([(x, y, 0), (x * .5, y, -.48)], .008, (8, 4), "steel")
        with k.at(T(0, 0, -.58)): k.box(.17, .15, .11, .02, .02, mat="yellow"); P.hazard(k, .10, .04)
        for x in (-.2, .2): k.pipe([(0, 0, -.56), (x, 0, -.70)], .010, (8, 4), "steel")


def build(k):
    k.group("hull")
    HULL.body(k)
    y0, y1 = 2.42, -2.62

    def half(sd):
        HULL.strip(k, 1, y0, y1, .26, ["paint"] * 4 + ["paint2"], h=(.014, .03), skip=0)
        HULL.strip(k, 2, y0, y1, .16, ["paint"] * 3 + ["paint2"] * 2, h=(.012, .03), skip=.06, lv=1)
        HULL.strip(k, 3, y0, y1, .28, ["paint2"] * 3 + ["paint"], h=(.012, .03), lv=1)
        HULL.strip(k, 4, y0, y1, .5, ["paint2"] * 3 + ["dark"], h=(.012, .03), lv=1)
        for y, n in ((1.05, 6), (-.3, 6)):
            with k.at(HULL.on(2, .45, y, .024)): P.windows(k, n, .036, .02, .026)
        for y in (1.8, -.75, -2.4):
            with k.at(HULL.on(2, .5, y, .026)): P.lamp(k, .022)
    k.both(half)

    # ------------------------------------------------------------------ bay: lit floor, walls with rails
    k.group("bay")
    k.plate([(-.62, -1.12), (.62, -1.12), (.62, 1.50), (-.62, 1.50)], .08, .13, .01, mat="dark")
    with k.at(T(0, .19, .125)): P.grille(k, 1.18, 2.52, .025, .045)

    def wall(sd):
        k.plate([(.62, -1.20), (.82, -1.20), (.82, 1.58), (.62, 1.58)], .05, .42, .02, .02, mat="paint2")
        k.plate([(.695, -1.16), (.745, -1.16), (.745, 1.54), (.695, 1.54)], .41, .455, .008, mat="steel")
        for i in range(8):
            y = -.98 + i * .335
            with k.at(T(.62, y, .27), Ry(-90)): k.box(.22, .24, .02, .006, mat="paint" if i % 2 else "paint2", lv=1)
            with k.at(T(.62, y + .167, .33), Ry(-90)): k.box(.05, .055, .03, .004, mat="light", lv=1)
        for y in (-1.12, 1.50):
            with k.at(T(.72, y, .42)): k.box(.14, .07, .13, .015, mat="red")
    k.both(wall)
    k.plate(sym([(0, 1.50), (.82, 1.50), (.82, 1.62), (0, 1.62)]), .05, .34, .02, .02, mat="paint2")

    # ------------------------------------------------------------------ spare parts in the bay
    k.group("cargo")
    with k.at(T(-.05, -.72, .16), Rz(90)): spool(k, .24, .44, "copper")
    with k.at(T(.40, -.74, .15), Rz(4)): drone(k)
    with k.at(T(-.42, -.74, .15), Rz(-3)): drone(k)
    for i in range(4):                                                      # stack of armour plates
        with k.at(T(-.16 + i * .012, .42 + (i % 2) * .02, .15 + i * .050), Rz((-2, 1.5, -1, 2)[i])): k.box(.66, .52, .036, .010, mat=("paint", "steel", "paint2", "paint")[i])
    with k.at(T(.42, .26, .15)):                                            # bundle of pipes
        for i, (x, z) in enumerate(((-.075, .05), (.0, .05), (.075, .05), (-.037, .115), (.037, .115))):
            with k.at(T(x, -.50, z), Rx(-90)): k.lathe([(.022, 0), (.036, 0), (.036, 1.0), (.022, 1.0), (.022, .9)], (18, 8), ["black", "copper" if i % 2 else "steel", "black", "black"])
        for y in (-.36, .36):
            with k.at(T(0, y, 0)): k.box(.25, .04, .17, .01, mat="paint2")
    with k.at(T(-.26, 1.14, .15), Rz(180)): P.turret_light(k, .95)            # spare turret on a pallet
    with k.at(T(-.26, 1.14, .13)): k.box(.52, .60, .035, .008, mat="yellow")
    for x, y, h, m in ((.28, 1.28, .20, "paint"), (.48, 1.24, .15, "red"), (.28, 1.02, .14, "yellow"), (.48, .98, .22, "paint2")):
        with k.at(T(x, y, .15)): P.cuboid(k, .17, .20, h, 1, mat=m)
    k.group("gantry")
    with k.at(T(0, .42, .44)): gantry(k)

    # ------------------------------------------------------------------ containers and tanks outside
    for sx, n in ((1, "sideR"), (-1, "sideL")):
        k.group(n)
        with k.at(Sc(sx, 1, 1)):
            k.plate([(.80, 1.66), (1.46, 1.56), (1.56, 1.42), (1.56, -2.02), (1.40, -2.24), (.80, -2.30)], -.14, -.02, .03, .03, mat="paint2")
            for y in (1.30, .30, -.62, -1.9): k.hull([(x, y + d, z) for d in (-.05, .05) for x, z in ((.92, -.12), (1.50, -.12), (.92, -.36), (1.05, -.30))], "steel")
            for i, y in enumerate((1.14, .33, -.48)):
                with k.at(T(1.20, y, .0)): container(k, i + (0 if sx > 0 else 1))
            for i, y in enumerate((-1.28, -1.94)):
                with k.at(T(1.22, y, .0)): ball(k, .315, "paint" if i else "team")
            k.pipe([(1.22, -1.28, .66), (1.22, -1.44, .74), (1.22, -1.78, .74), (1.22, -1.94, .66)], .026, (12, 5), "copper", collars=True)
            k.pipe([(1.16, -1.94, .66), (.98, -2.0, .68), (.90, -2.14, .30), (.86, -2.3, .12)], .026, (12, 5), "copper", collars=True)
            for y in (-1.61, .74, -.07):
                with k.at(T(1.54, y, .0)): P.lamp(k, .022)

    # ------------------------------------------------------------------ bow: boom, fenders
    k.group("bow")
    k.plate(sym([(0, 1.60), (.76, 1.60), (.74, 1.98), (.50, 2.44), (0, 2.44)]), .06, .16, .025, .03, mat="paint2")
    deck(k, sym([(0, 1.64), (.72, 1.64), (.70, 1.95), (.47, 2.40), (0, 2.40)]), .16, .24, "paint", "paint2", .25, detail=.6, th=(.018, .028))

    def fender(sd):
        k.hull([(x, y, z) for x, y in ((.58, 1.95), (.86, 1.95), (.72, 2.92), (.60, 2.92)) for z in (-.16, .05)], "paint2")
        k.hull([(x, y, z) for x, y in ((.63, 2.04), (.84, 2.04), (.74, 2.80), (.63, 2.80)) for z in (.04, .10)], "team")
        k.plate([(.55, 2.88), (.76, 2.88), (.76, 3.0), (.55, 3.0)], -.20, .10, .025, .025, mat="black")
        with k.at(T(.585, 2.45, -.05), Ry(-90)): k.box(.08, .40, .03, .006, mat="paint2", lv=1); k.box(.045, .34, .036, .003, mat="light", lv=1)
        with k.at(T(.69, 2.70, .10)): P.lamp(k, .024)
    k.both(fender)
    with k.at(T(0, 2.43, -.115), Rx(-90)):                                    # bow plate: air lock with lamps (local y points down)
        k.plate(rrect(1.0, .34, .05), -.02, .035, .012, mat="paint", side="paint2")
        k.plate(rrect(.34, .27, .04), .03, .06, .010, mat="paint2")
        k.box(.24, .012, .066, .002, mat="black", lv=1)
        for sx in (-1, 1):
            with k.at(T(sx * .34, 0, .035)): P.vent(k, .20, .16, .022, lv=1)
            with k.at(T(sx * .205, -.10, .035)): P.lamp(k, .018)
    with k.at(T(0, 2.445, .11), Rx(-90)): P.hazard(k, .9, .05)
    k.group("boom")
    with k.at(T(0, 1.96, .17)): boom(k)

    # ------------------------------------------------------------------ bridge to starboard, machinery to port
    k.group("bridge")
    q = [(-.80, -1.30), (.80, -1.30), (.86, -1.46), (.86, -2.34), (.66, -2.56), (-.66, -2.56), (-.86, -2.34), (-.86, -1.46)]
    slab(k, q, .06, .46, win=True)
    deck(k, inset(ccw(q), .05), .46, .22, "paint", "paint2", .3, detail=.6, th=(.018, .028))
    b = [(.10, -1.42), (.56, -1.42), (.76, -1.62), (.76, -2.08), (.58, -2.26), (.10, -2.26), (.0, -2.12), (.0, -1.56)]
    zt = tower(k, b, .47, .64, roof=.10, win=.046)
    k.plate([(.24, -1.54), (.50, -1.54), (.50, -2.14), (.24, -2.14)], zt - .01, zt + .028, .01, mat="team")
    with k.at(T(.37, -1.98, zt + .02)): P.radar_bar(k, .36)
    with k.at(T(.14, -1.70, zt)): P.dome(k, .065)
    with k.at(T(.62, -1.98, zt)): P.mast(k, .48, .012, 2)
    with k.at(T(.37, -1.40, zt - .06), Rx(-70)): k.box(.30, .05, .05, .01, mat="paint2"); k.box(.26, .032, .056, .003, mat="light", lv=1)
    with k.at(T(-.40, -1.62, .485)): P.fan(k, .20)
    with k.at(T(-.40, -2.10, .485)): k.cyl(.12, .16, (24, 10), "paint2", c=.02)
    with k.at(T(-.40, -2.10, .62), Rx(18)): P.dish(k, .27)
    with k.at(T(-.72, -1.86, .485)): P.tank(k, .06, .5, "red")
    with k.at(T(0, -2.42, .485)): P.greebles(k, 1.2, .16, .10, .014, lo_min=.004)

    # ------------------------------------------------------------------ stern, four engines
    k.group("stern")
    k.plate(sym([(0, -2.56), (1.12, -2.56), (1.20, -2.66), (1.14, -2.84), (0, -2.88)]), -.36, .26, .045, .045, mat="paint2")
    k.both(lambda s: k.hull([(.56, -2.58, .26), (1.14, -2.58, .24), (.58, -2.98, .27), (1.08, -2.96, .24), (.60, -2.60, .335), (1.08, -2.60, .315), (.62, -2.95, .325), (1.03, -2.93, .30)], "team"))
    with k.at(T(0, -2.72, .26)): P.greebles(k, 1.0, .20, .10, .014, lo_min=.004)
    for i, x in enumerate((-.87, -.29, .29, .87)):
        k.group("eng%d" % i)
        with k.at(T(x, -2.80, -.05)): P.thruster(k, .25, .60, 12)
    k.group("belly")
    k.plate(sym([(0, 1.7), (.36, 1.5), (.5, 1.0), (.5, -1.9), (.34, -2.3), (0, -2.35)]), -.68, -.48, .06, .08, mat="paint2")
    for y in (.9, -.2, -1.3):
        with k.at(T(0, y, -.67), Rx(180)): P.cuboid(k, .56, .8, .07, 1, mat="paint")
    k.group("bow")
    for sx in (-1, 1):
        with k.at(T(sx * .56, 1.80, .192), Rz(0)): P.text(k, "S-14", .13, "white")


EMPTIES = {"Engine_%d" % i: (x, -3.42, -.05) for i, x in enumerate((-.87, -.29, .29, .87))}
EMPTIES.update({"Muzzle_0": (-.65, 3.02, .0), "Muzzle_1": (.65, 3.02, .0)})
