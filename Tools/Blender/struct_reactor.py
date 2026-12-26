"""Fusion reactor, levels 1-5.
L1 one small vessel with two radiator fins.  L2 a tall vessel, four radiators, heat exchanger, transformer.
L3 the first ring (eight coils) round a glowing column, big radiators.  L4 twelve coils, six radiators, switchyard.
L5 sixteen coils with a field ring above, a high column with crown, eight tall radiators, transformer yard."""
import math
from structkit_b import *

NAME = "Struct_Reactor"; AO_DIST = .8; FINE = .22
GLOW = (.20, .78, 1.0)                                      # a little greener than the shield generator
Z0 = .30


def mul(ms):
    r = Matrix()
    for m in ms: r = r @ m
    return r


# ---------------------------------------------------------------- base
def pad(k):
    """Octagon with flats at 0, 45 .. degrees."""
    slab(k, ngon(1.72, 8), 0, Z0, core=.06)
    for i in range(8):
        a = 45 * i
        tl(k, facet(.72, 1.22, a, 22), Z0, .12, "paint2", .3, a + 90, .6, .018)
        tl(k, facet(1.22, 1.68, a, 22.1), Z0, .14, "team" if i % 2 else "paint", .2, a + 90, .8, .018)
        with k.at(Rz(a + 22.5)): lamps(k, [(1.60, 0, Z0 + .01)], .022)
    for a in (22.5, 112.5, 202.5, 292.5):
        with k.at(Rz(a), T(1.10, 0, Z0 + .01)): k.pipe([(-.40, 0, .06), (.30, 0, .06), (.38, 0, 0)], .030, (14, 6), "copper", collars=True)


def apron(k):
    """Deck piece in front of one flat of the pad (direction 0), outer flat at x = 2.40."""
    q = facet(1.77, 2.60, 0, 22.5, .015)
    slab(k, q, 0, Z0 - .03, core=.05, rimw=lambda n, m: n.x > .8)
    tl(k, facet(1.79, 2.18, 0, 22.5, .02), Z0 - .03, .12, "paint2", .3, 90, .7, .018)
    for s in (-1, 1):
        tl(k, [(2.03, s * .36), (2.38, s * .36), (2.38, s * .94), (2.03, s * .82)], Z0 - .03, .12, "team", 0, 90, .5, .018)
    tl(k, [(2.03, -.34), (2.38, -.34), (2.38, .34), (2.03, .34)], Z0 - .03, .12, "paint", .2, 90, .8, .018)
    for s in (-1, 1): k.pipe([(1.50, s * .13, Z0 + .05), (2.05, s * .13, Z0 + .05), (2.18, s * .13, Z0 - .02)], .036, (14, 6), "copper" if s > 0 else "steel", collars=True)
    lamps(k, [(2.33, s * .88, Z0) for s in (-1, 1)], .020)


def bay(k):
    """Outer foot of level 5 for the tall radiators, x 2.41 to 3.12."""
    q = [(2.41, -.72), (2.86, -.72), (3.12, -.46), (3.12, .46), (2.86, .72), (2.41, .72)]
    slab(k, q, 0, Z0 - .05, core=.05, rimw=lambda n, m: n.x > .3)
    tl(k, q, Z0 - .05, .12, "paint", .3, 90, .7, .03)
    for s in (-1, 1): k.pipe([(2.30, s * .13, Z0 + .03), (2.62, s * .13, Z0 + .03)], .036, (14, 6), "copper" if s > 0 else "steel", collars=True)
    lamps(k, [(2.98, s * .50, Z0 - .02) for s in (-1, 1)], .020)


# ---------------------------------------------------------------- radiators
def fin(h, w, tilt, panels=1):
    """Double-sided radiator standing at the origin, leaning outwards (+X); foot, struts, pipes."""
    def f(k):
        k.box(.26, w * .72, .12, .02, .02, mat="paint2")
        for s in (-1, 1):
            with k.at(T(-.02, s * w * .26, .11)): k.box(.16, .10, .12, .015, mat="dark")
            with k.at(T(-.02, s * w * .26, .19), Rx(90), T(0, 0, -.07)): k.cyl(.045, .14, (20, 8), "steel")
        t = math.radians(tilt); u = Vector((math.sin(t), 0, math.cos(t))); n = Vector((-math.cos(t), 0, math.sin(t)))
        hp = h / panels
        for i in range(panels):
            c = Vector((-.02, 0, .22)) + u * (hp * (i + .5) + .02 * i)
            for sd in (1, -1):
                with k.at(frame(c, u, n * sd), T(0, 0, .012)): radiator(k, hp - .03, w, .045, fins=max(9, int(w / .062)), edge="team" if i == panels - 1 else "paint2")
        for s in (-1, 1):                                                                             # side beams and struts behind
            a = Vector((-.02, s * (w / 2 + .018), .18)); b = a + u * (h + .05); q = n * .045
            k.hull([p + q * v + Vector((0, y, 0)) for p in (a, b) for v in (-1, 1) for y in (-.016, .016)], "paint")
            strut(k, (.13, s * w * .26, .08), Vector((-.02, s * w * .26, .22)) + u * h * .36 - n * .04, .030)
            k.pipe([(-.16, s * w * .16, -.02), (-.17, s * w * .16, .13), Vector((-.02, s * w * .16, .20)) + u * .10 + n * .07], .026, (12, 6), "copper" if s > 0 else "steel")
        lamps(k, [tuple(Vector((-.02, s * w * .40, .22)) + u * (h + .035)) for s in (-1, 1)], .020)
    return f


# ---------------------------------------------------------------- vessels of level 1 and 2
def vessel(r, h, staves, top_r):
    """Standing containment vessel: plasma behind vertical armour staves, coil bands, domed head with a light ring."""
    def f(k):
        k.lathe([(r * 1.42, 0), (r * 1.42, .08), (r * 1.30, .14), (r * 1.12, .16)], (72, 26), ["paint2", "paint2", "steel", "dark"]); P.bolt_ring(k, r * 1.36, 24, .011, z=.115)
        k.lathe([(r * .90, .14), (r * .90, h * .80)], (48, 20), "glow")
        for i in range(staves):
            with k.at(Rz(360 * i / staves)):
                w = math.pi * r / staves * .74
                k.hull([(x, s * y, z) for s in (-1, 1) for x, y, z in ((r * .86, w * .9, .14), (r * 1.20, w * .7, .14), (r * 1.20, w * .7, .30), (r * 1.06, w * .8, h * .42), (r * 1.06, w * .8, h * .62), (r * 1.10, w * .7, h * .78), (r * .86, w * .9, h * .80))], "paint")
                with k.at(T(r * 1.075, 0, h * .52), Ry(90)): k.box(h * .16, w * .9, .03, .008, mat="team" if i % 2 == 0 else "paint2", lv=0)
        for z in (.26, .70):
            with k.at(T(0, 0, h * z)):
                k.lathe([(r * 1.02, -.055), (r * 1.24, -.050), (r * 1.28, -.02), (r * 1.28, .02), (r * 1.24, .050), (r * 1.02, .055)], (72, 26), ["dark", "paint2", "copper", "paint2", "paint2", "dark"], closed=True)
                for i in range(8):
                    with k.at(Rz(45 * i + 22.5), T(r * 1.26, 0, 0)): k.box(.07, .13, .075, .012, mat="paint2")
        prof = [(r * 1.14, h * .78), (r * 1.14, h * .83), (r * 1.02, h * .87), (r * .92, h * .895), (r * .84, h * .90), (r * .78, h * .925), (r * .52, h * .965), (r * .40, h * .97)]
        k.lathe(prof, (72, 26), ["paint2", "steel", "paint", "glow", "paint", "paint", "dark", "dark"]); P.bolt_ring(k, r * 1.08, 28, .010, z=h * .85)
        for i in range(6):                                                                             # rod drives on the head
            with k.at(Rz(60 * i), T(r * .28, 0, h * .955)): k.cyl(r * .085, r * .34, (16, 7), "steel", c=.006); k.cyl(r * .05, r * .42, (12, 5), "copper", lv=1)
        with k.at(T(0, 0, h * .955)): k.cyl(r * .13, r * .46, (20, 8), "paint2", c=.01); lamps(k, [(0, 0, r * .46)], .024)
        for i in range(4):                                                                             # primary loops
            with k.at(Rz(90 * i + 45)): k.pipe([(r * 1.0, 0, h * .84), (r * 1.52, 0, h * .84), (r * 1.52, 0, .10)], r * .11, (18, 8), "copper" if i % 2 else "steel", collars=True)
    return f


def stack(k):
    """Upper stage of level 2: a second, narrower vessel with field rings."""
    k.lathe([(.34, 0), (.34, .06), (.26, .10)], (48, 18), ["paint2", "steel", "dark"]); k.lathe([(.20, .06), (.20, .58)], (36, 14), "glow")
    for z in (.17, .34, .51): k.lathe([(.19, z - .035), (.33, z - .03), (.33, z + .03), (.19, z + .035)], (56, 18), ["dark", "paint2" if z != .34 else "team", "dark", "dark"], closed=True)
    for i in range(4):
        with k.at(Rz(90 * i)): k.hull([(x, s * .030, z) for s in (-1, 1) for x, z in ((.27, .02), (.38, .02), (.27, .60), (.36, .60))], "paint")
    k.lathe([(.33, .57), (.33, .63), (.24, .68), (.17, .69), (.12, .74), (.04, .76)], (48, 18), ["paint2", "steel", "glow", "paint", "paint", "dark"])


# ---------------------------------------------------------------- the ring
r0 = .40                                                    # radius of the plasma tube
ZC = 1.02                                                   # height of its axis


def sector(R, N):
    """One coil with its piece of the ring (direction 0), 360 / N degrees."""
    def f(k):
        d = 180 / N; g = math.degrees(.075 / R); mm = lambda *a: arc_prof(*a, n=(8, 3), hi=k.hi)
        tube_arc(k, R, ZC, -d, d, [(r0 * .80 * math.cos(math.radians(a)), r0 * .80 * math.sin(math.radians(a))) for a in range(0, 360, 20 if k.hi else 45)], "glow", (6, 2))
        for a, b in ((-d, -g), (g, d)):                                                                # armour shells leave slits of light above
            q = .4
            tube_arc(k, R, ZC, a + q, b - q, mm(r0 * .84, r0 * .98, -100, 52), "paint", (4, 1))
            tube_arc(k, R, ZC, a + q, b - q, mm(r0 * .84, r0 * .98, 72, 108), "paint2", (4, 1))
            tube_arc(k, R, ZC, a + q, b - q, mm(r0 * .84, r0 * .98, 128, 258), "paint", (4, 1))
        for s in (-1, 1):                                                                              # joints of the vessel
            with k.at(Rz(s * (d - .01)), T(R, 0, ZC), Rx(90)): k.lathe([(r0 * .80, -.012), (r0 * 1.03, -.012), (r0 * 1.03, .012), (r0 * .80, .012)], (40, 14), "dark", closed=True, lv=1)
        with k.at(T(R, 0, ZC), Rx(90), Sc(1, 1.06, 1)):                                                # the coil
            k.lathe([(r0 * 1.0, -.062), (r0 * 1.24, -.062), (r0 * 1.30, -.045), (r0 * 1.30, .045), (r0 * 1.24, .062), (r0 * 1.0, .062)], (48, 18), ["dark", "paint2", "copper", "paint2", "paint2", "dark"], closed=True)
            for i in range(8):
                with k.at(Rz(45 * i + 22.5), T(r0 * 1.27, 0, 0)):
                    k.box(.075, .17, .001, 0, mat="dark", lv=1)
                    with k.at(T(0, 0, -.085)): k.box(.080, .16, .170, .014, .014, mat=("team" if i in (1, 2) else "paint2"), lv=0)
        # pier, plinth and services
        k.hull([(R + x, s * y, z) for s in (-1, 1) for x, y, z in ((-.30, .10, Z0), (.34, .12, Z0), (.26, .075, .62), (-.22, .065, .62))], "paint2")
        wa = lambda rr: rr * math.tan(math.radians(d)) - .012
        k.plate([(R - .40, -wa(R - .40)), (R + .46, -wa(R + .46)), (R + .46, wa(R + .46)), (R - .40, wa(R - .40))], Z0 - .02, Z0 + .13, .025, mat="paint2")
        with k.at(T(R + .37, 0, Z0 + .12)): P.cuboid(k, .14, wa(R + .37) * 1.5, .13, 1, mat="paint2")
        k.pipe([(R + .40, .10, Z0 + .22), (R + .50, .10, ZC - .30), (R + .545, .05, ZC)], .020, (10, 5), "copper"); k.pipe([(R - .30, -.06, Z0 + .10), (R - .44, -.05, ZC - .22), (R - .50, 0, ZC)], .016, (10, 4), "red", lv=1)
        with k.at(frame((R + .463, wa(R + .46) * .0, Z0 + .055), (0, 1, 0), (1, 0, 0))): louvre(k, wa(R + .4) * 1.5, .085, .016)
    return f


def column(k):
    """Central solenoid module, .5 high: light between thin winding packs."""
    k.lathe([(.185, 0), (.185, .5)], (40, 14), "glow")
    for z in (.03, .28): k.lathe([(.18, z), (.275, z + .01), (.29, z + .03), (.29, z + .09), (.275, z + .11), (.18, z + .12)], (56, 18), ["dark", "paint2", "copper", "paint2", "steel", "dark"])
    for i in range(6):
        with k.at(Rz(60 * i)): k.hull([(x, s * .026, z) for s in (-1, 1) for x, z in ((.25, 0), (.315, 0), (.25, .5), (.315, .5))], "paint")


def colfoot(k):
    k.lathe([(.52, Z0 - .02), (.52, Z0 + .10), (.44, Z0 + .16), (.36, Z0 + .18), (.33, Z0 + .28)], (64, 22), ["paint2", "steel", "paint2", "dark", "dark"]); P.bolt_ring(k, .48, 20, .011, z=Z0 + .13)
    for i in range(6):
        with k.at(Rz(60 * i)): k.hull([(x, s * .035, z) for s in (-1, 1) for x, z in ((.28, Z0 + .10), (.50, Z0 + .10), (.28, Z0 + .40), (.34, Z0 + .40))], "paint")


def crown(k):
    """Head of the column: light well between cooling blades."""
    k.lathe([(.32, 0), (.40, .05), (.40, .16), (.33, .20), (.27, .20), (.24, .12), (.05, .10)], (64, 22), ["paint2", "team", "steel", "dark", "dark", "glow", "glow"])
    P.bolt_ring(k, .37, 18, .010, z=.185)
    for i in range(6):
        with k.at(Rz(60 * i)):
            wedge(k, [(.34, .04), (.56, .10), (.62, .40), (.55, .62), (.50, .62), (.50, .40), (.38, .22)], .032, None, "team" if i % 2 == 0 else "paint")
            k.pipe([(.40, .05, .10), (.52, .05, .22), (.55, .04, .46)], .011, (8, 4), "copper", lv=1)
    with k.at(T(0, 0, .10)):
        k.cyl(.055, .40, (18, 8), "steel", r2=.035); P.mast(k, .84, .020, 2)


def spoke(R):
    """Field ring above the coils: an eighth of the ring and the beam that ties it to the column (direction 0)."""
    def f(k):
        pr = [(-.09, -.05), (.07, -.06), (.10, -.02), (.10, .03), (.05, .07), (-.06, .07), (-.10, .03)]
        tube_arc(k, R, 0, -22.3, 22.3, pr, "paint2", (8, 3)); tube_arc(k, R, 0, -20, -4, [(.095, -.02), (.125, -.02), (.125, .03), (.095, .03)], "copper", (5, 2)); tube_arc(k, R, 0, 4, 20, [(.095, -.02), (.125, -.02), (.125, .03), (.095, .03)], "copper", (5, 2))
        tube_arc(k, R, 0, -19, -5, [(-.045, .06), (.03, .06), (.03, .085), (-.045, .085)], "team", (5, 2)); tube_arc(k, R, 0, 5, 19, [(-.045, .06), (.03, .06), (.03, .085), (-.045, .085)], "team", (5, 2))
        with k.at(T(R, 0, 0)): k.plate(rrect(.30, .17, .04), -.085, .105, .02, .02, mat="paint"); lamps(k, [(.05, 0, .10)], .020)
        with k.at(T(0, 0, 0)): k.hull([(x, s * y, z) for s in (-1, 1) for x, y, z in ((.27, .05, -.07), (.27, .05, .05), (R - .08, .032, -.035), (R - .08, .032, .035))], "paint2")
        k.pipe([(.30, .0, .07), (R * .6, .0, .06), (R - .16, 0, .055)], .016, (10, 4), "copper", lv=1)
        with k.at(Rz(22.5)): strut(k, (R, 0, -.06), (R + .06, 0, -.40), .034)
    return f


# ---------------------------------------------------------------- electrical and cooling equipment
def transformer(k):
    """Power transformer: tank with cooling ribs, conservator, three bushings."""
    k.box(.66, .52, .06, .012, mat="dark")
    with k.at(T(0, 0, .05)):
        k.box(.50, .30, .34, .022, .02, mat="paint2");
        with k.at(T(0, 0, .335)): k.box(.54, .34, .03, .008, mat="paint")
        for s in (-1, 1):
            with k.at(T(0, s * .205, .03)):
                k.box(.44, .09, .27, .006, mat="dark")
                for i in range(9):
                    with k.at(T(-.20 + i * .05, s * .01, -.005)): k.box(.014, .115, .285, .003, mat="paint", lv=1)
            with k.at(frame((s * .252, 0, .17), (0, s, 0), (s, 0, 0))): k.plate(rrect(.22, .24, .03), 0, .02, .006, mat="team", side="paint2"); P.hatch(k, .10, .13, .03)
        for x in (-.16, 0, .16):
            with k.at(T(x, -.07, .36)): insulator(k, .042, .26)
        with k.at(T(0, .10, .37), Rz(90)): P.tank(k, .055, .42, "paint", 2)
        k.pipe([(-.22, .10, .42), (-.27, .10, .36), (-.27, .10, .10)], .014, (10, 4), "copper", lv=1)


def portal(k):
    """Switchyard gantry across X: two lattice posts, beam, hanging insulators, three busbars along Y."""
    for s in (-1, 1):
        with k.at(T(s * .74, 0, 0)): k.box(.20, .20, .06, .012, mat="paint2")
        truss(k, (s * .74, 0, .05), (s * .74, 0, .98), .10, .012, n=6, core=None)
    truss(k, (-.80, 0, 1.0), (.80, 0, 1.0), .10, .012, n=10, core=None)
    for x in (-.42, 0, .42):
        with k.at(T(x, 0, .95), Rx(180)): insulator(k, .034, .20, 4)
        k.pipe([(x, -.42, .74), (x, .42, .74)], .017, (12, 5), "copper")
    lamps(k, [(s * .74, 0, 1.05) for s in (-1, 1)], .022)


def exchanger(k):
    """Heat exchanger: two lying drums in a cradle, header pipes to the ring."""
    k.box(.52, .96, .06, .012, mat="dark")
    for x, z, m in ((-.125, .05, "paint"), (.125, .05, "paint"), (0, .285, "team")):
        with k.at(T(x, 0, z)): P.tank(k, .115, .84, m, 3)
    for y in (-.30, .30):
        k.hull([(s * x, y + q * .025, z) for s in (-1, 1) for q in (-1, 1) for x, z in ((.26, .04), (.26, .16), (.10, .34))], "paint2")
    k.pipe([(-.125, -.44, .18), (-.125, -.50, .18), (0, -.50, .40), (0, -.44, .41)], .030, (12, 6), "copper"); k.pipe([(.125, .44, .18), (.125, .50, .18), (0, .50, .40), (0, .44, .41)], .030, (12, 6), "steel")
    with k.at(T(.20, 0, .06)): P.cuboid(k, .10, .30, .12, 5, mat="paint2")


def pump(k):
    """Coolant pumps."""
    k.box(.46, .60, .06, .012, mat="paint2")
    for y in (-.15, .15):
        with k.at(T(0, y, .05)):
            k.lathe([(.12, 0), (.13, .03), (.13, .10), (.085, .13), (.085, .27), (.07, .30)], (32, 12), ["paint2", "team", "steel", "dark", "dark", "steel"]); P.bolt_ring(k, .11, 10, .008, z=.105)
            for i in range(10):
                with k.at(Rz(36 * i), T(.088, 0, .14)): k.box(.016, .012, .12, .003, mat="paint2", lv=1)
        k.pipe([(-.10, y, .12), (-.21, y, .12), (-.21, y, -.02)], .034, (14, 6), "copper" if y > 0 else "steel")


def control(k):
    p = [(-.16, -.32), (.10, -.32), (.22, -.18), (.22, .18), (.10, .32), (-.16, .32)]
    k.plate(inset(p, -.04), 0, .06, .012, mat="paint2"); z = tower(k, p, .05, .40, .88, .07, .03, roof_mat="team", win=.042)
    with k.at(T(-.04, .13, z)): P.dome(k, .07)
    with k.at(T(-.04, -.15, z)): P.mast(k, .50, .013, 2)
    with k.at(T(.08, 0, z)): P.hatch(k, .12, .16, .02, "team")


def yard(k):
    """Deck of the transformer yard behind the reactor (local direction -Y), y -2.41 to -3.20."""
    q = [(-1.0, -2.41), (-1.0, -2.95), (-.74, -3.20), (.74, -3.20), (1.0, -2.95), (1.0, -2.41)]
    slab(k, q, 0, Z0 - .05, core=.05, rimw=lambda n, m: n.y < -.3)
    tl(k, q, Z0 - .05, .14, "paint2", .35, 0, .6, .03)
    for s in (-1, 1):
        with k.at(T(s * .86, -2.68, Z0 - .045), Rz(90)): P.hazard(k, .46, .08)
    lamps(k, [(s * .82, -3.06, Z0 - .02) for s in (-1, 1)], .020)


def tray(k): cable_tray(k, .56, 5, .036)
def tail(k): cable_drop(k, Z0, 5, .036)
def tail_low(k): cable_drop(k, Z0 - .05, 7, .040)


PARTS = {"pad": pad, "apron": apron, "bay": bay, "yard": yard, "fin_s": fin(1.12, .70, 24), "fin_m": fin(1.75, .84, 24, 2), "fin_l": fin(2.75, .80, 15, 3),
         "vessel_1": vessel(.50, 1.24, 8, .4), "vessel_2": vessel(.62, 1.50, 10, .4), "stack": stack,
         "sec_3": sector(.98, 8), "sec_4": sector(1.26, 12), "sec_5": sector(1.56, 16), "column": column, "colfoot": colfoot, "crown": crown, "spoke_4": spoke(1.02), "spoke_5": spoke(1.24),
         "transformer": transformer, "portal": portal, "exchanger": exchanger, "pump": pump, "control": control, "tray": tray, "tail": tail, "tail_low": tail_low}


# ---------------------------------------------------------------- stand-ins for the last LOD
def far_sector(R, N):
    def f(k):
        d = math.radians(180 / N); q = [(math.cos(math.radians(a)) * r0 * 1.12, math.sin(math.radians(a)) * r0 * 1.12) for a in (-45, 52, 70, 135)]
        for (x0, z0), (x1, z1), m in zip(q[:-1], q[1:], ("paint", "glow", "paint2")):
            at = lambda x, z, a: ((R + x) * math.cos(a) / math.cos(d), (R + x) * math.sin(a) / math.cos(d), ZC + z)
            k.raw([at(x0, z0, -d), at(x0, z0, d), at(x1, z1, d), at(x1, z1, -d)], [[0, 1, 2, 3]], m, 0, None)
    return f


def far_column(k):
    c = lambda r, z: [(*pt(r, 90 * i), z) for i in range(4)]; f = [[i, (i + 1) % 4, 4 + (i + 1) % 4, 4 + i] for i in range(4)]
    k.raw(c(.31, 0) + c(.29, .24), f, "copper", 0, None); k.raw(c(.25, .24) + c(.25, .5), f, "glow", 0, None)


def far_deck(q, z, m, mats=("paint2",)):
    """Top of a deck plate and its outer rim (sides between the given corners)."""
    def f(k):
        n = len(q); v = [(x, y, z) for x, y in q] + [(x, y, 0) for x, y in q]
        k.raw(v, [list(range(n))], mats[0], 0, None); k.raw(v, [[i, n + i, n + (i + 1) % n, (i + 1) % n] for i in m], "paint2", 0, None)
    return f


def far_apron(k):
    far_deck(facet(1.77, 2.60, 0, 22.5), Z0 - .02, [1])(k)
    for s in (-1, 1): q = ccw([(2.03, s * .36), (2.38, s * .36), (2.38, s * .94), (2.03, s * .82)]); k.raw([(x, y, Z0) for x, y in q], [[0, 1, 2, 3]], "team", 0, None)


def far_crown(k):
    k.lathe([(.32, 0), (.42, .16), (.30, .20), (.02, .16)], (6, 6), ["team", "steel", "glow", "glow"])
    for i in range(3):
        with k.at(Rz(120 * i)): k.hull([(.36, -.03, .05), (.36, .03, .05), (.60, 0, .10), (.54, 0, .66)], "team")


def far_fin(h, w, tilt):
    def f(k):
        t = math.radians(tilt); u = Vector((math.sin(t), 0, math.cos(t))); n = Vector((-math.cos(t), 0, math.sin(t))) * .06; c = Vector((-.02, 0, .10)); y = Vector((0, w / 2 + .03, 0))
        for a, b, m in ((0, h * .90, "paint2"), (h * .90, h + .14, "team")):
            v = [c + u * z + n * i + y * j for z in (a, b) for i, j in ((-1, -1), (-1, 1), (1, 1), (1, -1))]            # n points inwards (-X)
            k.raw(v, [[i, (i + 1) % 4, 4 + (i + 1) % 4, 4 + i] for i in range(4)] + ([[4, 5, 6, 7]] if m == "team" else []), m, 0, None)
    return f


def far_spoke(R):
    def f(k):
        a = math.radians(22.5); P0 = lambda r, z, s: (r * math.cos(a), s * r * math.sin(a), z)
        k.raw([P0(R - .09, .07, -1), P0(R + .10, .05, -1), P0(R + .10, .05, 1), P0(R - .09, .07, 1), P0(R + .12, -.06, -1), P0(R + .12, -.06, 1)], [[0, 1, 2, 3], [1, 4, 5, 2]], "paint2", 0, None)
        k.raw([(.25, -.05, .05), (R * .92 - .06, -.05, .05), (R * .92 - .06, .05, .05), (.25, .05, .05)], [[0, 1, 2, 3]], "paint2", 0, None)
    return f


FAR = {"pad": (far_deck(ngon(1.72, 8), Z0, []), 4), "apron": (far_apron, 4), "bay": far_deck([(2.41, -.72), (2.86, -.72), (3.12, -.46), (3.12, .46), (2.86, .72), (2.41, .72)], Z0 - .04, [1, 2, 3], ("paint",)),
       "sec_3": far_sector(.98, 8), "sec_4": far_sector(1.26, 12), "sec_5": far_sector(1.56, 16), "column": far_column, "crown": far_crown,
       "fin_m": far_fin(1.75, .84, 24), "fin_l": far_fin(2.75, .80, 15), "spoke_4": far_spoke(1.02), "spoke_5": far_spoke(1.24)}
TRIS = dict(TRIS); TRIS[3] = TRIS[3][:2] + (420,); TRIS[4] = TRIS[4][:2] + (560,); TRIS[5] = TRIS[5][:2] + (740,)
LS = {2: .88, 4: .94, 5: .965}                                              # size of a whole level


def layout(L):
    out = []; add = lambda p, *m: out.append((p, mul(m)))
    add("pad"); D = Z0 + .005
    if L == 1:
        add("vessel_1", T(0, 0, Z0))
        for a in (0, 180): add("fin_s", Rz(a), T(1.36, 0, D))
        for a in (48, 132): add("pump", Rz(a), T(1.18, 0, D), Sc(.80))
        add("tray", T(0, -1.03, Z0)); add("tail", T(0, -1.588, 0))
    if L == 2:
        add("vessel_2", T(0, 0, Z0)); add("stack", T(0, 0, Z0 + 1.50 * .955), Sc(.92))
        for i in range(8): add("apron", Rz(45 * i))
        for a in (0, 180):
            for s in (-1, 1): add("fin_s", Rz(a), T(2.02, s * .44, D - .03), Rz(s * 9), Sc(1.12))
        add("exchanger", Rz(90), T(1.98, 0, D - .03)); add("transformer", T(.46, -1.96, D - .03), Rz(180)); add("control", Rz(225), T(1.22, 0, D), Sc(.86)); add("pump", Rz(45), T(1.28, 0, D), Sc(.86)); add("pump", Rz(135), T(1.28, 0, D), Sc(.86))
    if L >= 3:
        N, sec = {3: (8, "sec_3"), 4: (12, "sec_4"), 5: (16, "sec_5")}[L]
        for i in range(N): add(sec, Rz(360 * (i + .5) / N))
        for i in range(8): add("apron", Rz(45 * i))
        add("colfoot"); m = {3: 3, 4: 4, 5: 6}[L]; q = {3: 1.0, 4: 1.06, 5: 1.12}[L]
        for i in range(m): add("column", T(0, 0, Z0 + .22 + i * .5 * q), Sc(q), Rz(30 * (i % 2)))
        add("crown", T(0, 0, Z0 + .22 + m * .5 * q), Sc(q))
    if L == 3:
        for a in (0, 45, 135, 180): add("fin_m", Rz(a), T(1.96, 0, D - .03), Sc(.95))
        add("exchanger", Rz(90), T(1.98, 0, D - .03)); add("control", Rz(225), T(2.02, 0, D - .03)); add("pump", Rz(315), T(2.02, 0, D - .03)); add("transformer", T(.50, -2.04, D - .03), Rz(180))
    if L == 4:
        for i in range(8): add("spoke_4", T(0, 0, 1.92), Rz(45 * i))
        for a in (0, 180):
            for s in (-1, 1): add("fin_m", Rz(a + s * 11.5), T(2.02, 0, D - .03), Sc(1.05))
        for a in (45, 135): add("fin_m", Rz(a), T(2.02, 0, D - .03), Sc(1.05))
        add("yard", Sc(.95, .95, 1)); add("exchanger", Rz(90), T(2.10, 0, D - .03)); add("control", Rz(225), T(2.10, 0, D - .03)); add("exchanger", Rz(315), T(2.10, 0, D - .03), Sc(.9))
        for x in (-.52, .52): add("transformer", T(x, -2.62, Z0 - .02), Rz(180))
    if L == 5:
        for i in range(8): add("spoke_5", T(0, 0, 2.02), Rz(45 * i))
        for i in range(8): add("spoke_4", T(0, 0, 2.72), Rz(45 * i), Sc(.80))
        for a in (0, 45, 135, 180):
            add("bay", Rz(a))
            for s in (-1, 1): add("fin_l", Rz(a), T(2.52, s * .41, Z0 - .02), Rz(s * 5))
        add("bay", Rz(90)); add("exchanger", Rz(90), T(2.72, 0, Z0 - .02))
        add("yard"); add("control", Rz(225), T(2.26, 0, D - .03), Sc(1.05)); add("exchanger", Rz(315), T(2.27, 0, D - .03), Sc(.9))
        for x in (-.62, 0, .62): add("transformer", T(x, -2.84, Z0 - .02), Rz(180), Sc(.86))
        add("portal", T(0, -2.44, Z0 - .02), Sc(1.12))
    if L >= 4: add("tail_low", T(0, -3.04 if L == 4 else -3.20, 0))
    elif L > 1:
        e = 2.40; off = -.34
        add("tail", T(off, -e, 0)); add("tray", T(off, -e + .56, Z0))
        if L == 2: add("tray", T(off, -e + 1.12, Z0))
    q = LS.get(L, 1); return [(p, Sc(q) @ m) for p, m in out]


def empties(L):
    z = {1: Z0 + .80, 2: Z0 + .95, 3: ZC + .3, 4: ZC + .5, 5: ZC + .8}[L] * LS.get(L, 1)
    return {"Core": (0, 0, z)}
