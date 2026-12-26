"""Interceptor: small fighter of the light carrier.  Seen from above an X: two blades swept forward and up, two swept back and down,
with folding joints at the roots; one oversized engine, two cannons beside the nose."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from capitalkit import *
import parts as P

NAME = "Ship_Interceptor"; LEN = 4.5; TEX = 2048; LOD3 = 590; WEAR = .4; CAGE = .04; FINE = .032; HEAT = (-.32, -.72); SOOT = (-.9, -1.9); AO_DIST = .6
RULES = dict(lod0=(8000, 25000), lod3=620, overlap=1.0, team=(.08, .28))
HULL = Shell([(y, [(0, z), (d, z), (s, sz), (s, lz), (b, kz), (0, kz)]) for y, d, z, s, sz, lz, b, kz in (
    (2.10, .05, .02, .09, -.02, -.05, .05, -.08),
    (1.50, .13, .13, .24, .02, -.09, .15, -.18),
    (.70, .20, .24, .36, .07, -.13, .24, -.27),
    (-.20, .26, .30, .45, .10, -.16, .30, -.32),
    (-1.10, .28, .29, .47, .10, -.16, .32, -.31),
    (-1.55, .26, .25, .42, .08, -.13, .28, -.27))])


def blade(k, q, th, team, clean=False):
    """Swept blade on the plane z = 0 with a hardened leading edge: q = root front, root back, tip back, tip front."""
    rf, rb, tb, tf = (Vector(p) for p in q)
    k.plate([rf, rb, tb, tf], -th, th, min(.022, th * .6), min(.022, th * .6), mat="paint2")
    at = lambda u, v: tuple(rf.lerp(tf, u).lerp(rb.lerp(tb, u), v))
    for u0, u1, v0, v1, m in ((.05, .30, .20, .60, "paint"), (.05, .30, .63, .95, "paint2"), (.33, .62, .20, .95, team), (.65, .80, .20, .95, "paint"), (.83, .97, .10, .95, team)):
        p = [at(u0, v0), at(u0, v1), at(u1, v1), at(u1, v0)]
        k.plate(p, th - .01, th + .022, .007, mat=m, side="paint2"); k.plate(p, -th - .018, -th + .01, 0, .006, mat="paint2", lv=1)
        c = centre(p)
        if u1 - u0 > .2 and m != "paint2":
            if m == team and u0 < .5 and clean: continue
            with k.at(T(c[0], c[1], th + .021), Rz(math.degrees(math.atan2((tf - rf).y, (tf - rf).x)))): (P.hatch(k, .16, .13, .013, m) if m == team else P.vent(k, .17, .12, .018, lv=1))
    e = [at(-.0, -.03), at(1, -.05), at(1, .12), at(0, .13)]
    k.plate(e, -th * .8, th + .012, .012, .012, mat="steel" if k.hi else "paint2")
    a, b = Vector(at(.05, .165)), Vector(at(.95, .165)); k.pipe([(*a, th + .012), (*b, th + .012)], .008, (8, 3), "copper", lv=1)


def cannon(k, l, r=.045):
    with k.at(Rx(-90)):
        k.lathe([(r * 1.5, -.05), (r * 1.6, .02), (r * 1.6, l * .28), (r * 1.2, l * .33), (r * 1.2, l * .50), (r * .72, l * .54), (r * .70, l * .86), (r * 1.05, l * .87), (r * 1.05, l * .98), (r * .9, l), (r * .5, l), (r * .48, l * .9)], (24, 10),
                ["paint2", "paint2", "paint2", "dark", "dark", "steel", "steel", "dark", "dark", "dark", "black"])
        for i in range(8):
            with k.at(T(0, 0, l * (.35 + .018 * i))): k.lathe([(r * 1.35, 0), (r * 1.35, l * .008), (r * 1.1, l * .008), (r * 1.1, 0)], 20, "steel", lv=1, closed=True)


def body(k):
    """Hull, cockpit and tail (whole; the game mesh keeps the right half)."""
    HULL.body(k)

    def half(sd):
        HULL.strip(k, 0, 2.02, -1.52, .11, ["paint2"] * 3 + ["paint"], h=(.008, .018), skip=0)
        HULL.strip(k, 1, 2.02, -1.52, .15, ["paint"] * 5 + ["paint2"], h=(.010, .022), skip=0, skew=.2)
        HULL.strip(k, 2, 2.0, -1.52, .07, ["paint", "paint2", "paint2"], h=(.008, .016), skip=.05, lv=1)
        HULL.strip(k, 3, 2.0, -1.52, .12, ["paint2"] * 3 + ["paint"], h=(.008, .016), lv=1)
        HULL.strip(k, 4, 2.0, -1.52, .2, ["paint2"] * 3 + ["dark"], h=(.008, .016), lv=1)
        HULL.armour(k, 1, .08, .94, 1.86, 1.40, .034, "team", .2, bolts=False)
        HULL.armour(k, 1, .06, .94, 1.30, .86, .036, "paint", .2, bolts=False, part=lambda q: P.vent(q, .17, .07, .014, lv=1))
        with k.at(HULL.on(2, .5, 1.66, .014)): P.lamp(k, .011)
        # shoulder intake that grows into the engine tunnel
        k.loft([[(x, y, z) for x, z in ((.18, .16), (.24 + w, .10), (.27 + w, .10 + h * .55), (.22 + w * .8, .20 + h), (.16, .20 + h))] for y, w, h in
                ((.36, .20, .12), (.26, .25, .17), (-.50, .29, .22), (-1.25, .27, .19), (-1.58, .20, .12))], "paint")
        k.loft([[(x, y, z) for x, z in ((.26, .17), (.43, .13), (.45, .20), (.39, .29), (.25, .29))] for y in (.372, .24)], "black", lv=1)
        k.hull([(.20, .16, .36), (.44, .16, .345), (.20, -.52, .41), (.50, -.52, .385), (.215, .13, .41), (.42, .13, .395), (.215, -.49, .455), (.475, -.49, .43)], "team")
        for i in range(3):
            with k.at(T(.335, .02 - i * .13, .407 + i * .009), Rx(4), Ry(5)): k.box(.13, .045, .016, .004, mat="dark", lv=1)
        with k.at(T(.34, -.80, .405), Rx(-3), Ry(4)): P.vent(k, .20, .30, .024, lv=1)
        with k.at(T(.32, -1.19, .375), Rx(-7), Ry(4)): P.hatch(k, .19, .20, .015)
        # cannon beside the nose with its fairing
        k.loft([[(.47 + x * w, y, -.07 + z * h) for x, z in ((-1, -.6), (-.6, -1), (.6, -1), (1, -.6), (1, .55), (.6, 1), (-.6, 1), (-1, .55))] for y, w, h in ((1.02, .075, .075), (.90, .11, .11), (.30, .14, .13), (-.35, .10, .10))], "paint2")
        k.plate([(.40, .30), (.54, .30), (.54, .74), (.51, .86), (.43, .86), (.40, .74)], .03, .082, .010, mat="team", side="paint2")
        with k.at(T(.47, .55, .082)): P.vent(k, .09, .20, .016, lv=1)
        with k.at(T(.47, .98, -.07)): cannon(k, .92)
        k.pipe([(.60, .72, -.08), (.62, .45, -.02), (.60, .05, .02), (.48, -.25, .06)], .015, (10, 4), "copper", collars=True)
    k.both(half)

    canopy(k, [(1.42, .05, .11, .15), (1.20, .105, .14, .26), (.84, .145, .19, .38), (.50, .145, .23, .42), (.24, .12, .25, .38)], bars=(1.14, .74, .42))
    k.loft([[(x * w, y, z) for x, z in ((-1, .22), (-1, h - .04), (-.55, h), (.55, h), (1, h - .04), (1, .22))] for y, w, h in ((.26, .135, .40), (-.10, .155, .44), (-1.0, .15, .41), (-1.55, .11, .30))], "paint2")
    k.hull([(sx * x, y, z) for sx in (-1, 1) for x, y, z in ((.075, .12, .415), (.085, -.12, .435), (.08, -.50, .425), (.06, .10, .45), (.07, -.12, .472), (.065, -.47, .46))], "team")
    with k.at(T(0, -.70, .418), Rx(-2)): P.fan(k, .115, .035)
    with k.at(T(0, -1.05, .40), Rx(-10)): P.hatch(k, .17, .20, .015)
    with k.at(T(0, -1.34, .355)): P.mast(k, .20, .007, 1)
    with k.at(T(0, 2.09, -.03), Rx(-90)): k.lathe([(.055, 0), (.045, .04), (.024, .07), (.012, .10), (.009, .26), (.003, .29)], (18, 8), ["dark", "dark", "steel", "steel", "steel"])
    with k.at(T(0, 1.05, -.24), Rx(180)): P.dome(k, .085, "glass")
    k.hull([(sx * x, y, z) for sx in (-1, 1) for x, y, z in ((.10, .85, -.27), (.16, .3, -.30), (.16, -.9, -.32), (.08, .75, -.35), (.12, .3, -.40), (.12, -.8, -.40))], "paint2")
    k.plate(sym([(0, -1.48), (.52, -1.48), (.46, -1.68), (0, -1.70)]), -.22, .22, .03, .03, mat="paint2")
    with k.at(T(0, -1.58, .22)): P.greebles(k, .80, .15, .05, .007, lo_min=.002)


def wing(k, up):
    """Folding blade on the right with its joint and tip pod, on the plane of the blade."""
    if up: blade(k, ((.10, -.02), (.10, -.78), (1.22, .98), (1.22, 1.46)), .040, "team", True)
    else: blade(k, ((.10, -.50), (.10, -1.32), (1.16, -2.02), (1.16, -1.50)), .040, "team")
    # folding joint
    ya, yb = (.06, -.86) if up else (-.42, -1.40)
    k.loft([[(.06 + a * s, y, b * s) for a, b in ((-.11, -.08), (.09, -.08), (.12, 0), (.07, .095), (-.09, .095), (-.13, 0))] for y, s in ((ya + .10, .5), (ya - .04, 1), (yb + .04, 1), (yb - .10, .5))], "paint2")
    for t in (.14, .5, .86):
        with k.at(T(.06, ya + (yb - ya) * t, 0), Rx(90), T(0, 0, -.05)): k.cyl(.105, .10, (20, 8), "steel" if t != .5 else "dark", c=.012)
    with k.at(T(.03, (ya + yb) / 2, .094)): k.box(.10, .26, .02, .006, mat="yellow" if up else "paint", side="paint2", lv=1)
    strut(k, (-.02, ya - .30, .10), (.42, (ya - .16 if up else ya - .52), .062), .026)
    # tip: pod with a light, on the upper blades a sensor spike
    tx, ty = 1.24, (1.26 if up else -1.80); L = .34 if up else .36
    k.loft([[(tx + a * s, y, b * s) for a, b in ((-.05, -.045), (.05, -.045), (.07, 0), (.05, .055), (-.05, .055), (-.07, 0))] for y, s in ((ty + L + .10, .25), (ty + L * .6, 1), (ty - L, 1), (ty - L - .10, .5))], "paint2")
    k.plate([(tx - .035, ty - L * .8), (tx + .035, ty - L * .8), (tx + .035, ty + L * .5), (tx - .035, ty + L * .5)], .045, .075, .008, mat="team" if up else "paint", side="paint2")
    with k.at(T(tx + .062, ty - .05, 0), Ry(90)): P.lamp(k, .016)
    if up: k.pipe([(tx, ty + L, 0), (tx, ty + L + .42, 0)], .009, (8, 4), "steel")
    else:
        with k.at(T(tx, ty - L - .09, 0), Rx(90)): k.cyl(.03, .03, (14, 6), "light", lv=1)


def upper(k): wing(k, 1)
def lower(k): wing(k, 0)
def mainengine(k): P.thruster(k, .34, .72, 14)
def sideengine(k): P.thruster(k, .125, .40, 10)
def number(k):
    k.plate(rrect(.21, .15, .02), -.02, .004, .002, mat="team")
    if k.hi:
        with k.at(T(0, 0, .005)): P.text(k, "12", .12, "white")


HALF = ("body",)
PARTS = dict(body=body, upper=upper, lower=lower, mainengine=mainengine, sideengine=sideengine, number=number)
UP, LOW = T(.50, 0, .10) @ Ry(-20), T(.50, 0, -.10) @ Ry(16)
LAYOUT = (both("body") + both("upper", UP) + both("lower", LOW) + one("mainengine", T(0, -1.60, 0)) + both("sideengine", T(.50, -1.58, .02))
          + [("number", UP @ T(.62, .33, .064) @ Rz(57)), ("number", T(-.50, 0, .10) @ Ry(20) @ T(-.62, .33, .064) @ Rz(-57))])


def mini(k):
    """The same ship as part of a bigger model (parked on a deck): full detail to bake from, a few hundred triangles in the game."""
    if k.hi:
        for name, m in LAYOUT:
            with k.at(m): PARTS[name](k)
    else:
        oct_ = lambda r, z0, z1, h, y: [(r * math.cos(math.radians(a)), y, h + r * math.sin(math.radians(a))) for a in range(18, 378, 36)]
        k.loft([HULL.section(y, .02) for y in (2.10, 1.50, .70, -1.10, -1.55)], "paint")
        k.loft([[(x * w, y, z) for x, z in ((-1, .2), (-.55, h), (.55, h), (1, .2))] for y, w, h in ((1.42, .05, .15), (1.0, .125, .33), (.50, .145, .42), (.10, .155, .45), (-1.0, .15, .43), (-1.55, .11, .31))], "glass")

        def half(sd):
            k.loft([[(x, y, z) for x, z in ((.18, .10), (.27 + w, .10), (.24 + w * .8, .21 + h), (.16, .21 + h))] for y, w, h in ((.36, .20, .12), (.20, .26, .20), (-.50, .29, .24), (-1.25, .27, .20), (-1.58, .20, .12))], "paint2")
            k.loft([[(.47 + x * w, y, -.07 + z * h) for x, z in ((-1, -1), (1, -1), (1, .7), (.5, 1.2), (-.5, 1.2), (-1, .7))] for y, w, h in ((1.0, .075, .075), (.86, .115, .11), (.30, .14, .13), (-.35, .10, .10))], "paint2")
            k.pipe([(.47, .95, -.07), (.47, 1.90, -.07)], .055, (6, 5), "steel")
            for up, tx, ty, L, q in ((1, 1.24, 1.26, .34, ((.0, -.02), (.0, -.78), (1.22, .98), (1.22, 1.46))), (0, 1.24, -1.80, .36, ((.0, -.42), (.0, -1.36), (1.16, -2.02), (1.16, -1.50)))):
                with k.at(T(.50, 0, .10 if up else -.10), Ry(-20 if up else 16)):
                    k.plate(q, -.045, .058, 0, mat="team"); k.loft([[(tx + a * s, y, b * s) for a, b in ((-.06, -.05), (.06, -.05), (.06, .06), (-.06, .06))] for y, s in ((ty + L + .10, .25), (ty + L * .6, 1), (ty - L, 1))], "paint2")
            with k.at(T(.50, -1.55, .02), Rx(90)): k.cyl(.135, .42, (8, 7), "nozzle")
        k.both(half)
        with k.at(T(0, -1.60, 0), Rx(90)): k.lathe([(.38, 0), (.38, .24), (.34, .30), (.345, .72), (.30, .72), (.18, .25)], (16, 14), ["paint", "dark", "nozzle", "nozzle", "nozzle", "glow"])


EMPTIES = {"Engine_0": (0, -2.32, 0), "Engine_1": (-.50, -1.98, .02), "Engine_2": (.50, -1.98, .02), "Muzzle_0": (-.47, 1.92, -.07), "Muzzle_1": (.47, 1.92, -.07)}
