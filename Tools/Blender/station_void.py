"""Station_Void: petals of curved shell round a caged core, floating links, winding decks.  Built by structkit_a.py; shapes in voidkit.py."""
from voidkit import *

NAME = "Station_Void"; AO_DIST = 1.2; TEX = 4096; SOLES = False; BOTTOM = .30; CELL_ = 18.0
BUDGET = {1: (80000, 28000, 8500, 2500)}
CAGE = .085
SPEC = {"team": ((.260, .255, .270), .35, .26, .0, .35)}
tau = 2 * math.pi


def disc_lo(k, R_, z=TOP - .004):
    """The deck of the game mesh; the winding plates are baked onto it."""
    k.plate(circle(R_, 32), z - .10, z - (.03 if k.hi else 0), 0, mat="vdark")


def pad(k):
    R_ = 3.68
    disc_lo(k, R_ - .02); bowl(k, R_, TOP - .10, -2.1)
    petals(k, .62, 2.05, 9, 46, lambda i, j: "vshell2" if (i + j) % 3 else "vshell", split=(.45, 1.0))
    petals(k, 2.16, 3.26, 15, -34, lambda i, j: ("team" if i % 5 == 0 else "vshell") if j else ("vpurp" if i % 5 == 2 else "vshell2" if i % 2 else "vshell"), split=(.52, 1.0))
    petals(k, 3.36, R_ - .02, 30, 8, lambda i, j: "vtitan" if i % 5 == 0 else "team" if i % 10 == 2 else "vshell2" if i % 2 else "vshell", fine=False)
    for r in (2.105, 3.31): circ_line(k, r, w=.022)
    circ_line(k, .58, w=.03, mat="vviolet")
    if k.hi:
        k.lathe([(.54, TOP - .05), (.54, TOP + .0), (.46, TOP + .012), (.40, TOP - .01)], 64, "vtitan", 1); k.lathe([(.38, TOP - .05), (.36, TOP - .005), (.001, TOP + .004)], 48, "vdark", 1); cellfield(k, 0, 0, .33, TOP)
    for i in range(10):
        with at(k, 3.31, 36 * i + 12, TOP - .01): node(k, .040)
    for a in (0, 120, 240): crescent(k, R_ + .20, a + 14, a + 106, TOP + .02, .25, .11, .16)


def turret(k):
    R_ = 1.84
    disc_lo(k, R_ - .02); bowl(k, R_, TOP - .08, -1.45, rows=3, n=10)
    petals(k, .40, 1.14, 7, 52, lambda i, j: "vshell2" if i % 2 else "vshell"); petals(k, 1.22, 1.80, 14, -20, lambda i, j: "team" if i % 7 == 0 else "vshell" if i % 2 else "vshell2")
    circ_line(k, 1.18, w=.018); circ_line(k, .37, w=.02, mat="vviolet")
    if k.hi: k.lathe([(.34, TOP - .05), (.33, TOP + .0), (.001, TOP + .006)], 48, "vdark", 1); cellfield(k, 0, 0, .28, TOP + .002)
    for i in range(6):
        with at(k, 1.70, 60 * i + 30, TOP - .01): node(k, .034)
    for a in (45, 225): crescent(k, R_ + .15, a - 38, a + 38, TOP, .18, .08, .10, rows=3, cols=2)


H_ = 6.7


def link(k):
    """Piece of the ring: three floating shells beside a bundle of light, bent round the station; origin on the ring line."""
    def lane(dr, z, w, h, segs, rows, m):
        P = lambda t: Vector((*ang(RR + dr, lerp(-H_, H_, t)), z)) - Vector((0, RR, 0))
        shell(k, Sweep(P, lambda t: Vector((*ang(.35 * (1 if dr > 0 else -1), lerp(-H_, H_, t)), 1.0)), w, h), segs, rows, 4, m, sr=.035)
    q = lambda n, g=.02: [(i / n + g, (i + 1) / n - g) for i in range(n)]
    w = lambda c: (lambda t: c * (.55 + .45 * math.sin(math.pi * t) ** .5 if 0 < t < 1 else .55))
    lane(.62, -.34, w(.46), w(.20), q(3), 5, lambda s, i, j: "team" if s == 1 and i in (1, 2) else "vpurp" if s == 0 and i == 2 else "vshell2" if (i + j) % 4 == 0 else "vshell")
    lane(-.62, -.34, w(.46), w(.20), q(3), 5, lambda s, i, j: "team" if s != 1 and i == 3 else "vpurp" if s == 1 and i == 2 else "vshell2" if (i + j) % 4 == 0 else "vshell")
    lane(0, -.86, w(.40), lambda t: .16, q(2, .03), 3, lambda s, i, j: "vshell2")
    for z, r, m in ((-.30, .050, "vcyan"), (-.44, .030, "vtitan"), (-.54, .030, "vviolet")):
        k.pipe([Vector((*ang(RR, lerp(-H_ - .4, H_ + .4, i / 8)), z)) - Vector((0, RR, 0)) for i in range(9)], r, (12, 5), m, bend=.01, lv=0 if r > .04 else 1)
    for i in range(7):                                     # hoops hold the light
        a = lerp(-H_ * .86, H_ * .86, i / 6)
        with k.at(T(*(Vector((*ang(RR, a), -.40)) - Vector((0, RR, 0)))), Rz(-a), Ry(90)): torus(k, .20, .022, 0, (40, 10), (8, 3), "vtitan" if i % 3 else "vshell", 0 if i % 2 == 0 else 1)


def tendon(k):
    """Spoke: two arched blades and a line of light from the hub (inner end at y = -10.9) to the turret pad (y = 0 is the ring line minus 1.7)."""
    L = 10.9
    for s in (-1, 1):
        P = curve([(s * .60, -L, -.55), (s * .78, -L * .80, .05), (s * .82, -L * .52, .10), (s * .55, -L * .25, -.22), (s * .42, .05, -.42)])
        shell(k, Sweep(P, lambda t, s=s: Vector((s * .75, 0, 1)), prof(.26, .44, .46, .34, .20), prof(.14, .22, .20, .15, .10)), [(0, .235), (.262, .485), (.512, .735), (.762, 1)], 5, 5,
              lambda q, i, j: "team" if i in (1, 2) and q in (0, 2) else "vpurp" if i in (1, 2) and q == 1 and j % 2 else "vshell2" if (i * 2 + j) % 5 == 0 else "vshell", sr=.04)
    k.pipe([(0, -L, -.62), (0, -L * .5, -.30), (0, 0, -.42)], .055, (14, 5), "vcyan", bend=1.5)
    for i in range(9):
        y = -L * (.06 + .11 * i); z = -.42 + .14 * math.sin(math.pi * (i + .5) / 9)
        with k.at(T(0, y, z), Rx(90)): k.lathe([(.10, -.05), (.15, -.03), (.15, .03), (.10, .05), (.075, 0)], (32, 8), "vtitan" if i % 3 else "vshell", 0 if i % 2 == 0 else 1, closed=True)


def petal(k):
    """Great shell of the core at +Y, from under the hub deck to a point above the core."""
    P = curve([(0, 3.9, -2.1), (0, 5.9, -.7), (0, 6.75, 1.5), (0, 6.15, 4.0), (0, 4.45, 6.2), (0, 2.35, 7.6)])
    N = lambda t: Vector((0, math.cos(-1.15 + 2.2 * t), math.sin(-1.15 + 2.2 * t)))
    w = Sweep(P, N, prof(.75, 1.75, 2.25, 1.80, .95, .07), prof(.22, .40, .48, .38, .22, .04), .35)
    shell(k, w, [(0, .185), (.20, .405), (.42, .625), (.64, .815), (.83, 1)], 9, 5, lambda s, i, j: "team" if i == 4 and s in (1, 3) else "vpurp" if i in (2, 6) and s == 2 else "vshell2" if (i * 3 + j) % 7 == 0 else "vshell", sr=.07, seams=(-1.27, 1.27, .285, -.285), mesh=(18, 7), circ=(44, 16))
    for s in (-1, 1):                                      # fins of light beside the root
        with k.at(T(s * 1.45, 5.25, TOP), Rz(-s * 14), Rx(14 * 1)): shard(k, 1.35, .13)


def leaf(k):
    """Inner, lower shell between two great ones."""
    P = curve([(0, 4.6, -.1), (0, 4.95, .9), (0, 4.55, 2.2), (0, 3.55, 3.3)])
    shell(k, Sweep(P, lambda t: Vector((0, math.cos(-.5 + 1.6 * t), math.sin(-.5 + 1.6 * t))), prof(.70, .95, .66, .05), prof(.16, .22, .17, .03), .35), [(0, .33), (.36, .67), (.70, 1)], 5, 4,
          lambda s, i, j: "team" if i == 2 and s else "vshell2" if (i + j) % 3 == 0 else "vshell", sr=.04, circ=(32, 8))


def hub(k):
    """Deck, under side and spire of the core."""
    R_ = 5.75
    disc_lo(k, R_); petals(k, 2.5, 4.05, 18, 38, lambda i, j: "vshell2" if (i + j) % 3 == 0 else "vshell", split=(.5, 1.0)); petals(k, 4.17, R_ - .04, 24, -30, lambda i, j: ("team" if i % 4 == 0 else "vshell") if j else ("vpurp" if i % 6 == 3 else "vshell2" if i % 2 else "vshell"), split=(.55, 1.0))
    circ_line(k, 4.11, w=.03); circ_line(k, 2.44, w=.035, mat="vviolet"); circ_line(k, R_ - .02, w=.02)
    k.lathe([(R_, TOP - .08), (R_ + .10, TOP - .22), (R_ - .15, TOP - .50), (R_ - .5, TOP - .60)], (128, 36), ["vtitan", "vshell", "vviolet"])
    # well under the core
    k.lathe([(2.40, TOP - .05), (2.38, TOP + .10), (2.22, TOP + .16), (2.05, TOP + .10), (1.95, TOP - .3)], (96, 28), ["vtitan", "vshell", "vtitan", "vviolet"]); k.lathe([(1.96, TOP - .30), (1.0, TOP - .14), (.001, TOP - .06)], (64, 18), "vcore")
    for i in range(12):
        with at(k, 2.22, 30 * i, TOP + .14): k.hull([(x, y, z) for x in (-.05, .05) for y, z in ((-.12, 0), (.16, 0), (-.20, .42), (-.12, .50), (.02, .10))], "vtitan" if i % 3 else "team")
    with k.at(T(0, 0, 0)): bowl(k, R_ - .35, TOP - .55, -3.4, rows=4, n=20, tip=.3)
    for z0, z1, r0, r1 in ((-3.5, -4.35, .95, .62), (-4.45, -5.2, .58, .30), (-5.3, -6.3, .27, .03)):      # spire of loose pieces
        k.lathe([(r1, z1), (lerp(r0, r1, .4) * 1.12, lerp(z0, z1, .4)), (r0, z0), (r0 * .6, z0 + .04)], (48, 12), ["vshell", "vshell", "vviolet"])
        for i in range(6 if k.hi else 0):
            a = 60 * i; k.pipe([(*ang(r1 + .01, a), z1), (*ang(lerp(r0, r1, .4) * 1.12 + .01, a), lerp(z0, z1, .4)), (*ang(r0 + .01, a), z0)], .014, (6, 3), "vtitan" if i % 2 else "vcyan", lv=1)
    k.pipe([(0, 0, -3.2), (0, 0, -5.6)], .16, (16, 6), "vviolet")
    for i in range(12):
        with at(k, 5.35, 30 * i, TOP - .01): node(k, .055)


def core(k):
    """Core of void energy: a bright ball in a cage of loose plates, two bands turning round it; origin at its middle."""
    r = 1.74; k.lathe([(max(.001, r * math.cos(a)), r * math.sin(a)) for a in [-math.pi / 2 + math.pi * i / (28 if k.hi else 10) for i in range((28 if k.hi else 10) + 1)]], (72, 20), "vcore")
    q = 2.02; S = lambda u, v: (Vector((q * math.cos(v) * math.cos(u), q * math.cos(v) * math.sin(u), q * math.sin(v))), Vector((math.cos(v) * math.cos(u), math.cos(v) * math.sin(u), math.sin(v))))
    for j, (v0, v1, m) in enumerate(((-1.22, -.78, 6), (-.68, -.24, 9), (-.14, .30, 10), (.40, .82, 8), (.92, 1.30, 5))):
        for i in range(m):
            u0 = tau * (i + .5 * (j % 2)) / m; g = .085 / math.cos((v0 + v1) / 2); k.skin(S, u0 + g, u0 + tau / m - g, v0, v1, .10, base=-.02, c=.03, nu=5 if k.hi else 2, nv=5 if k.hi else 2, mat="vpurp" if (i + j) % 4 == 0 else "vshell2" if (i + j) % 4 == 2 else "vshell", side="vtitan", lv=0, skew=.12)
            if k.hi:                                       # second, smaller plate and a line of light round it
                f = .30 * tau / m; um = u0 + tau / m / 2; vm = (v0 + v1) / 2; vh = (v1 - v0) * .28; kk = .12
                S2 = lambda u, v: (S(u, v)[0] * 1.05, S(u, v)[1]); k.skin(S2, um - f * .8, um + f * .8, vm - vh, vm + vh, .022, base=-.02, c=.012, nu=4, nv=4, mat="vtitan" if (i + j) % 3 == 0 else "vshell", lv=1, skew=.12)
                q_ = [(um - f, vm - vh * 1.35), (um + f, vm - vh * 1.35), (um + f, vm + vh * 1.35), (um - f, vm + vh * 1.35), (um - f, vm - vh * 1.35)]; k.pipe([S2(u, v - .12 * u)[0] for u, v in q_], .010, (5, 3), "vcyan", lv=1, bend=.03)
    for tilt, R_, a in ((24, 2.72, 20), (-52, 3.02, 75)):
        with k.at(Rz(a), Rx(tilt)):
            for i in range(3):
                P = lambda t, i=i: Vector((*ang(R_, 120 * i + 104 * t), 0)); shell(k, Sweep(P, lambda t, P=P: P(t), lambda t: .20 * (.35 + .65 * math.sin(math.pi * min(max(t, .01), .99)) ** .5), lambda t: .075, .8), [(0, .49), (.51, 1)], 3, 5, lambda s, i, j: "vtitan" if i == 1 and j % 2 else "vshell", sr=.02, mesh=(14, 5), circ=(24, 6), inner=False)


def halo(k):
    """Broken ring that floats round the petals, tilted; origin at the station."""
    with k.at(T(0, 0, 2.9), Rz(25), Rx(11)):
        for i, (a0, a1) in enumerate(((0, 88), (100, 205), (222, 345))):
            P = lambda t, a0=a0, a1=a1: Vector((*ang(8.05, lerp(a0, a1, t)), 0)); n = 4; f = lambda t: math.sin(math.pi * min(max(t, .012), .988)) ** .55
            shell(k, Sweep(P, lambda t, P=P: P(t) * .7 + Vector((0, 0, 4)), lambda t, f=f: .42 * f(t) + .03, lambda t, f=f: .13 * f(t) + .02, .7), [(j / n + .008, (j + 1) / n - .008) for j in range(n)], 4, 7, lambda s, i, j: "team" if i == 1 and s % 2 else "vshell2" if (i + j) % 4 == 0 else "vshell", sr=.035, mesh=(16, 5), circ=(28, 6))


TIPS = ((1.62, .15, 1.52), (-1.62, .15, 1.52), (0, -2.06, 1.48))


def build_pad(k):
    """Ship build pad, open towards +Y: seven ribs lean over it instead of a hangar, hovering needles do the welding."""
    R_ = 3.80
    disc_lo(k, R_ - .02); bowl(k, R_, TOP - .10, -2.2)
    petals(k, 1.0, 2.55, 12, 30, lambda i, j: "vshell2" if (i + j) % 2 else "vshell", split=(.5, 1.0)); petals(k, 2.68, 3.40, 18, -22, lambda i, j: "team" if i % 3 == 0 else "vpurp" if i % 6 == 1 else "vshell"); petals(k, 3.48, R_ - .02, 36, 5, lambda i, j: "vtitan" if i % 6 == 0 else "vshell2", fine=False)
    for r in (2.615, 3.44): circ_line(k, r, w=.026)
    circ_line(k, .95, w=.03, mat="vviolet"); 
    if k.hi:
        k.lathe([(.90, TOP - .05), (.88, TOP), (.001, TOP + .004)], 64, "vdark", 1); cellfield(k, 0, 0, .82, TOP, .05)
        for s in (-1, 1):                                  # light lines of the way out
            for i in range(7):
                with k.at(T(s * .62, 1.15 + i * .36, TOP - .004)): k.hull([(x, y, z) for z in (0, .016) for x, y in ((-.03, -.10), (.03, -.10), (0, .16))], "vcyan", lv=1)
        for i in range(3): k.plate(ccw([(0, 3.05 + i * .16 - .55), (.30, 2.83 + i * .16 - .55), (.30, 2.89 + i * .16 - .55), (0, 3.11 + i * .16 - .55), (-.30, 2.89 + i * .16 - .55), (-.30, 2.83 + i * .16 - .55)]), TOP, TOP + .012, .003, mat="vcyan", lv=1)
    for i, a in enumerate((96, 124, 152, 180, 208, 236, 264)):
        c = 1 - abs(a - 180) / 84; h = 2.0 + 1.25 * c ** .7
        P = curve([(0, 3.45, -.75), (0, 3.92, .35), (0, 3.80, h * .55), (0, 3.15, h * .90), (0, 2.42 + .2 * (1 - c), h)])
        with k.at(Rz(-a)): shell(k, Sweep(P, lambda t: Vector((0, math.cos(-.4 + 1.9 * t), math.sin(-.4 + 1.9 * t))), prof(.50, .72, .60, .34, .03), prof(.15, .20, .17, .11, .02), .35), [(0, .30), (.325, .62), (.645, 1)], 5, 4,
                                 lambda s, r, j, i=i: "team" if r == 2 and (s == 1 or i % 2 == 0) else "vshell2" if (r + j) % 4 == 0 else "vshell", sr=.045, circ=(30, 8), mesh=(14, 4))
    for t in TIPS:                                         # needles, points exactly at the welding points
        t = Vector(t); d = Vector((t.x * 1.0, t.y * .8 if abs(t.x) < .5 else .0, .85)).normalized(); L = 1.15
        with k.at(frame(t + d * L, d.orthogonal(), -d)): shard(k, L, .13)
        with k.at(frame(t + d * L * .72, d.orthogonal(), d)): torus(k, .24, .018, 0, (40, 12), (8, 3), "vtitan"); torus(k, .30, .010, .05, (40, 12), (6, 3), "vcyan", 1)
    for s in (-1, 1): crescent(k, R_ + .16, s * 50 - 24, s * 50 + 24, TOP, .22, .10, .12)
    for i in range(12):
        with at(k, 3.44, 30 * i, TOP - .01): node(k, .042)


def outpad(k):
    """Free place for the radar and the two blades that carry it; origin at its middle, the station is towards -Y."""
    R_ = 2.72
    disc_lo(k, R_ - .02); bowl(k, R_, TOP - .10, -1.8)
    petals(k, .55, 1.62, 9, 44, lambda i, j: "vshell2" if (i + j) % 3 == 0 else "vshell", split=(.5, 1.0)); petals(k, 1.74, R_ - .03, 16, -26, lambda i, j: ("team" if i % 4 == 0 else "vshell") if j else "vpurp" if i % 4 == 2 else "vshell2", split=(.45, 1.0))
    circ_line(k, 1.68, w=.024); circ_line(k, .5, w=.026, mat="vviolet")
    if k.hi: k.lathe([(.46, TOP - .05), (.45, TOP), (.001, TOP + .004)], 56, "vdark", 1); cellfield(k, 0, 0, .40, TOP)
    for i in range(8):
        with at(k, 2.58, 45 * i + 20, TOP - .01): node(k, .036)
    for a in (55, 305): crescent(k, R_ + .16, a - 34, a + 34, TOP, .20, .09, .12)
    for s in (-1, 1):
        P = curve([(s * 1.62, -5.55, -.60), (s * 1.95, -4.5, -.40), (s * 1.75, -3.2, -.42), (s * 1.25, -2.0, -.55)])
        shell(k, Sweep(P, lambda t, s=s: Vector((s * .8, 0, 1)), prof(.14, .34, .32, .14), prof(.07, .14, .13, .07)), [(0, .32), (.35, .65), (.68, 1)], 4, 4, lambda q, i, j: "team" if q == 1 and i == 1 else "vshell2" if (i + j) % 4 == 0 else "vshell", sr=.03, circ=(28, 6))
    k.pipe([(0, -3.9, -.45), (0, -2.5, -.45)], .05, (12, 5), "vcyan")


def quick(fn):
    def f(k): k.simple = True; fn(k); k.simple = False
    return f


def far_blade(*bl):
    """Blades with four sides; bl: (points, normal function, half widths, thicknesses, turn)."""
    def f(k):
        k.simple = True
        for p, N, w, h, *z in bl:
            with k.at(Rz(z[0] if z else 0)): body(k, Sweep(curve(p), N, prof(*w), prof(*h), .6), 0, 1, (3, 3))
        k.simple = False
    return f


fan = lambda a, b: (lambda t: Vector((0, math.cos(a + b * t), math.sin(a + b * t))))
dome_ = lambda R_, zb: far_shape(("p", [(.05 * R_, zb), (R_ * .8, lerp(TOP - .1, zb, .45)), (R_, TOP - .012)], 16))
MODULES = {"pad": pad, "turret": turret, "link": link, "tendon": tendon, "petal": petal, "leaf": leaf, "hub": hub, "core": core, "halo": halo, "build": build_pad, "outpad": outpad}
def core_light(k):
    with k.at(T(0, 0, 3.15)): k.lathe([(1.65 * math.cos(a) + .001, 1.65 * math.sin(a)) for a in (-1.57, -1.2, -.8, -.4, 0, .4, .8, 1.2, 1.57)], 24, "vcore", 1)


LIT = tuple(MODULES); LITK = .55; LITX = {"petal": core_light, "leaf": core_light, "hub": core_light}
POINTS = {"build": {"Weld": list(TIPS)}}
FAR = {}
FAR3 = {"pad": dome_(3.68, -2.1), "turret": dome_(1.84, -1.45),
        "link": far_blade(([(*(Vector(ang(RR, a)) - Vector((0, RR))), -.42) for a in (-H_, -H_ / 3, H_ / 3, H_)], lambda t: Vector((0, 0, 1)), (.75, 1.0, 1.0, .75), (.22, .26, .26, .22))),
        "tendon": far_blade(*[([(s * .60, -10.9, -.55), (s * .80, -7, .05), (s * .65, -3.5, -.1), (s * .42, .05, -.42)], lambda t: Vector((0, 0, 1)), (.32, .52, .38, .2), (.14, .2, .16, .1)) for s in (-1, 1)]),
        "petal": far_blade(([(0, 3.9, -2.1), (0, 5.9, -.7), (0, 6.75, 1.5), (0, 6.15, 4.0), (0, 4.45, 6.2), (0, 2.35, 7.6)], fan(-1.15, 2.2), (.75, 1.75, 2.25, 1.8, .95, .07), (.22, .40, .48, .38, .22, .04))),
        "leaf": far_blade(([(0, 4.6, -.1), (0, 4.95, .9), (0, 4.55, 2.2), (0, 3.55, 3.3)], fan(-.5, 1.6), (.7, .95, .66, .05), (.16, .22, .17, .03))),
        "hub": far_shape(("p", [(.03, -6.3), (.95, -3.5), (4.6, -1.9), (5.8, TOP - .2), (5.7, TOP - .012)], 12)), "core": far_shape(("p", [(.8, -2.0), (2.0, -.8), (2.1, .6), (.8, 2.05), (.001, 2.1)], 8)),
        "build": lambda k: (dome_(3.80, -2.2)(k), far_blade(*[([(0, 3.45, -.6), (0, 3.95, .5), (0, 3.6, 1.7 + c), (0, 2.5, 2.1 + c)], fan(-.4, 1.9), (.5, .72, .5, .04), (.15, .2, .14, .02), -a) for a, c in ((110, .3), (145, .8), (180, 1.1), (215, .8), (250, .3))])(k)),
        "outpad": dome_(2.72, -1.8)}
FAR2 = ("pad", "turret", "outpad")
LEVELS = {1: [place("turret", RR, a) for a in range(0, 360, 60)] + [place("pad", RR, a) for a in (30, 90, 150, 210, 270)] + [place("build", RR, 330), place("outpad", 24.0, 0)] +
             [place("tendon", RR - 1.70, a) for a in range(0, 360, 60)] + [place("link", RR, 60 * i + s * 12.1) for i in range(6) for s in (-1, 1)] +
             [("petal", 0, 0, 0, -(30 + 60 * i)) for i in range(6)] + [("leaf", 0, 0, 0, -60 * i) for i in range(6)] + [("hub", 0, 0, 0, 0), ("core", 0, 0, 3.15, 0), ("halo", 0, 0, 0, 0)]}
