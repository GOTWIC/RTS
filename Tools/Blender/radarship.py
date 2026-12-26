"""Radar ship: early warning and reconnaissance.  No dish: a joined diamond wing carries flush phased arrays on all four panels, so that together they
look all round; two more arrays run along the flanks, one along the dorsal fairing that rises into the fin.  Slim, fast hull, two engines."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from hs import *
import parts as P
from asm import *
from sleek import *

NAME = "Ship_RadarShip"; LEN = 4.6; FINE = .036; HEAT = (-1.78, -2.2); SOOT = (-1.3, -1.9); AO_DIST = .6; WEAR = .12; LOD3 = 590; TEX = 2048
RULES = dict(lod0=(8000, 25000))
# expensive and well kept: hardly any chipped paint (only for this process)
import pbrmats
_make = pbrmats.make


def _clean_make(*a, **kw): kw["wear"] = WEAR; return _make(*a, **kw)


pbrmats.make = _clean_make
HULL = Body([(0, 2.20, -.03, .020, .016), (0, 1.80, -.015, .115, .075), (0, 1.25, .01, .205, .150), (0, .55, .03, .265, .195), (0, -.45, .035, .285, .205), (0, -1.25, .03, .250, .180), (0, -1.80, .03, .165, .135), (0, -2.02, .03, .11, .10)], e=1.12, flat=.80)
SPINE = Body([(0, .60, .185, .02, .015), (0, .25, .240, .080, .060), (0, -.45, .275, .092, .085), (0, -1.10, .335, .078, .130), (0, -1.70, .430, .056, .150), (0, -2.12, .505, .034, .080), (0, -2.42, .530, .010, .012)], e=.92)
FRONT = Foil([(.14, .98, .10, .005, .060), (.55, .64, -.08, .025, .058), (1.35, -.05, -.59, .078, .044), (2.02, -.69, -1.05, .128, .027)])
REAR = Foil([(.00, -1.60, -2.20, .520, .040), (.30, -1.52, -2.13, .478, .042), (1.20, -1.17, -1.69, .320, .034), (2.02, -.92, -1.28, .172, .023)])
POD = Body([(2.06, -.10, .14, .006, .006), (2.06, -.42, .142, .038, .034), (2.06, -.85, .148, .062, .056), (2.06, -1.25, .156, .056, .050), (2.06, -1.66, .162, .008, .008)])
NAC = Body([(.315, -.58, .015, .105, .085), (.335, -.80, .01, .142, .122), (.345, -1.20, .005, .152, .142), (.345, -1.62, .0, .148, .148)], e=.9)
SB = lambda B: (lambda u, w: (B.p(w, u), B.n(w, u)))            # u = angle, w = along the body


def hull(k):
    k.group("hull"); S = SB(HULL); L = HULL.len
    tube(k, HULL, "dark", off=0 if k.hi else .010, n=(140, 36), m=(96, 32))
    ts = [.055, .15, .245, .335, .43, .53, .63, .73, .83, .955]
    for m in (0, 1):
        f = (lambda a, b: (180 - b, 180 - a)) if m else (lambda a, b: (a, b))
        for i, (a, b) in enumerate(zip(ts[:-1], ts[1:])):
            w = math.radians(1) * HULL.at((a + b) / 2)[4]
            for j, (a0, a1) in enumerate(((26, 58), (58, 89))):                                     # upper side
                if j and .20 < (a + b) / 2 < .36: continue                                          # canopy
                panels(k, S, f(a0, a1), (a, b) if (i + j) % 3 else (a, a + (b - a) * .45, b), ["team"] if (i, j) in ((1, 0), (7, 0)) else ["paint2"] if (i, j) in ((3, 0), (6, 1), (8, 0), (8, 1)) else ["paint"], lu=w, lw=L)
            for a0, a1 in ((-60, -24), (-89, -60)): panels(k, S, f(a0, a1), (a, b), ["paint2", "paint2", "paint"], lu=w, lw=L)
        # flank: array between two chines, small fields in front and behind
        w = math.radians(1) * .27; array(k, S, *f(-19, 21), .385, .69, w, L, .050, 99, lit=False)
        panels(k, S, f(-22, 24), (.10, .20, .29, .378), ["paint", "paint2"], lu=w * .7, lw=L); panels(k, S, f(-22, 24), (.70, .80, .95), ["paint", "paint2"], lu=w, lw=L)
        for a in (25, -23) if k.hi else (): k.pipe([HULL.p(.07 + .87 * i / 60, 180 - a if m else a, .010) for i in range(61)], .0065, (8, 4), "steel", bend=0, lv=1)
        for t, a in ((.17, 42), (.475, 42), (.68, 74), (.78, 42)):
            with k.at(HULL.on(t, 180 - a if m else a, .012)): (k.lathe([(.034, 0), (.034, .003), (.030, .004), (.029, .0012), (.0001, .0012)], 28, ["steel", "steel", "dark", "paint", "paint"], lv=1) if t != .68 else P.vent(k, .085, .13, .008, lv=1))
        for t in (.13, .37, .90):
            with k.at(HULL.on(t, 180 - 1 if m else 1, .014)): P.lamp(k, .010)
        for t, a in ((.30, 41), (.58, 73), (.88, 58)):
            with k.at(HULL.on(t, 180 - a if m else a, .013)): P.bolts(k, [(x, y) for x in (-.05, .05) for y in (-.05, 0, .05)], .005, .004)
    k.group("cockpit")
    canopy(k, [(1.52, .035, .085, .105), (1.36, .082, .105, .185), (1.10, .108, .125, .262), (.84, .106, .140, .285), (.62, .070, .160, .262), (.50, .035, .175, .235)], bars=(1.30, 1.02, .76))
    k.group("tail")
    with k.at(T(0, -1.98, .03), Rx(90)):                           # tail warning receiver closes the hull
        k.lathe([(.118, -.04), (.122, .02), (.110, .035), (.104, .10), (.082, .17), (.076, .165), (.060, .20), (.0001, .225)], (40, 14), ["paint2", "steel", "paint", "paint", "steel", "black", "glass", "glass"]); P.bolt_ring(k, .113, 16, .004, z=.03)
    # nose: receivers round the tip, needle, sensor eye under the chin
    k.group("nose")
    with k.at(T(0, 2.19, -.03), Rx(-90)):
        k.lathe([(.034, -.10), (.034, .0), (.026, .02), (.012, .035), (.008, .14), (.0025, .24)], (20, 9), ["paint2", "steel", "team", "steel", "steel"])
    for i in range(8):
        with k.at(HULL.on(.075, 45 * i + 22, .008)): k.box(.018, .075, .010, .003, mat="copper" if i % 2 else "black", lv=1)
    with k.at(T(0, 1.42, -.115), Rx(180)):
        k.lathe([(.085, -.03), (.085, .015), (.072, .028), (.066, .028), (.062, .055), (.040, .082), (.0001, .092)], (36, 14), ["paint2", "paint2", "steel", "black", "glass", "glass"])
        P.bolt_ring(k, .078, 14, .004, z=.018)
    for s in (-1, 1): k.pipe([(s * .10, 1.86, -.03), (s * .15, 1.93, -.035), (s * .155, 2.12, -.035)], .0065, (8, 4), "steel", bend=.03, lv=0)


def spine(k):
    k.group("spine"); S = SB(SPINE); L = SPINE.len
    tube(k, SPINE, "paint2", off=0 if k.hi else .008, n=(100, 26), m=(56, 18))
    for m in (0, 1):
        f = (lambda a, b: (180 - b, 180 - a)) if m else (lambda a, b: (a, b))
        array(k, S, *f(6, 62), .17, .55, math.radians(1) * .10, L, .048, 8, lit=False)
        panels(k, S, f(-40, 4), (.10, .22, .34, .46, .58), ["paint", "paint2"], lu=.0016, lw=L); panels(k, S, f(-55, 30), (.58, .68, .79), ["paint", "team"], lu=.0022, lw=L); panels(k, S, f(31, 84), (.57, .70, .79), ["paint"], lu=.0018, lw=L)
    for i in range(14):                                          # ridge over the array: small receivers
        with k.at(SPINE.on(.19 + .025 * i, 90, .004)): k.box(.016, .050, .016, .003, mat="steel" if i % 2 else "paint2", lv=1)
    with k.at(SPINE.on(.36, 90, .0)):                             # round lens over the processor: where the pulse starts
        k.lathe([(.060, -.02), (.060, .018), (.050, .028), (.040, .028), (.038, .016), (.0001, .024)], (40, 14), ["paint2", "paint2", "steel", "dark", "light", "light"])
        P.bolt_ring(k, .054, 12, .0035, z=.022)
    for t, h in ((.10, .10), (.66, .12)):
        with k.at(SPINE.on(t, 90, .0)): k.hull([(x, y, z) for z, l, w in ((-.01, .045, .007), (h, .018, .002)) for x in (-w, w) for y in (-l - z * .5, l - z * .7)], "paint2")
    with k.at(T(0, -2.40, .530), Rx(90)): k.lathe([(.016, -.06), (.016, .01), (.010, .02), (.0001, .02)], (14, 7), ["paint2", "steel", "light"])


def wings(k, n):
    k.group("front" + n); A, L = FRONT, FRONT.len; S, U = A.S(True), A.S(False); A.body(k, "dark", n=(60, 22), m=(30, 12), off=0 if k.hi else .009)
    us = [.02, .10, .21, .32, .43, .54, .65, .76, .87, .985]; c = .52
    k_ = lambda i: "team" if i >= 3 else "paint"
    for i, (a, b) in enumerate(zip(us[:-1], us[1:])):
        panels(k, S, (a, b), (.0, .115), [k_(i)], .010, lu=L, lw=c); panels(k, U, (a, b), (.0, .115), [k_(i)], .010, lu=L, lw=c)
        panels(k, S, (a, b), (.125, .25), ["paint2"] if i in (0, 8) else ["team"] if i in (6, 7) else ["paint"], lu=L, lw=c)
        panels(k, S, (a, b), (.70, .80), ["paint2"], lu=L, lw=c)
        panels(k, U, (a, b), (.125, .42, .74), ["paint2", "paint2", "paint"], lu=L, lw=c)
    for u0, u1 in ((.155, .53), (.545, .93)): array(k, S, u0, u1, .262, .690, L, c, .050, 6)
    panels(k, S, (.02, .145), (.26, .48, .69), ["paint"], lu=L, lw=c); panels(k, S, (.94, .985), (.26, .69), ["paint2"], lu=L, lw=c)
    for i, (a, b) in enumerate(((.03, .20), (.21, .47), (.48, .74), (.75, .97))):                    # flaps, hinge line, actuator fairings
        for F in (S, U): panels(k, F, (a, b), (.815, .985), ["paint" if i != 3 else "team"], .009, lu=L, lw=c)
        with k.at(on(U, (a + b) / 2, .78, .0)): k.hull([(x * w, y, z) for y, w, z in ((.13, .3, 0), (.0, 1, .026), (-.10, .7, .022), (-.17, .2, .004)) for x in (-.017, .017)] + [(x, y, -.01) for x in (-.017, .017) for y in (.13, -.17)], "paint2", lv=1)
    for u in (.155, .375, .595, .815):                             # flush fasteners along the front spar
        for d in (-.03, 0, .03):
            with k.at(on(S, u + d, .235, .008)): k.lathe([(.0065, 0), (.0065, .0015), (.0001, .0012)], 10, "steel", lv=1)
    k.hull([(x, y, z) for x, z0, z1 in ((.15, -.055, .085), (.34, -.035, .055)) for y in ((1.06, .02) if x < .3 else (.80, .06)) for z in (z0, z1)], "paint2")        # root fillet
    # rear panel of the diamond
    k.group("rear" + n); A, L = REAR, REAR.len; S, U = A.S(True), A.S(False); A.body(k, "dark", n=(60, 20), m=(28, 11), off=0 if k.hi else .008); c = .48
    us = [.03, .14, .25, .36, .47, .58, .69, .80, .91, .985]
    for i, (a, b) in enumerate(zip(us[:-1], us[1:])):
        for F in (S, U): panels(k, F, (a, b), (.0, .13), ["paint2" if i in (0, 8) else "paint"], .010, lu=L, lw=c)
        panels(k, S, (a, b), (.14, .245), ["paint2"] if i in (0, 8) else ["paint"], lu=L, lw=c); panels(k, U, (a, b), (.14, .45, .76), ["paint2", "paint"], lu=L, lw=c)
    array(k, S, .15, .88, .258, .690, L, c, .048, 6)
    panels(k, S, (.03, .14), (.255, .69), ["paint"], lu=L, lw=c); panels(k, S, (.89, .985), (.255, .69), ["paint2"], lu=L, lw=c); panels(k, S, (.03, .28, .52, .76, .985), (.70, .79), ["paint2"], lu=L, lw=c)
    for i, (a, b) in enumerate(((.04, .33), (.34, .66), (.67, .97))):
        for F in (S, U): panels(k, F, (a, b), (.805, .985), ["team"], .009, lu=L, lw=c)
    # tip pods: receivers for the two directions
    k.group("pod" + n); S = SB(POD); tube(k, POD, "paint2", off=0 if k.hi else .006, n=(70, 22), m=(40, 14))
    panels(k, S, (4, 60, 120, 176), (.16, .30), ["team"], .008, lu=.001, lw=POD.len); panels(k, S, (4, 90, 176), (.70, .86), ["team"], .008, lu=.001, lw=POD.len)
    panels(k, S, (4, 90, 176), (.31, .50, .69), ["paint2"], .008, lu=.001, lw=POD.len); panels(k, S, (184, 270, 356), (.16, .42, .86), ["paint2", "paint"], .008, lu=.001, lw=POD.len)
    for t in (.12, .88):
        for i in range(8):
            with k.at(POD.on(t, 45 * i, .004)): k.box(.008, .06, .007, .002, mat="copper", lv=1)
    with k.at(T(2.06, -.12, .14), Rx(-90)): k.lathe([(.012, -.02), (.009, .06), (.0025, .30)], (12, 6), ["steel", "steel"])
    with k.at(POD.on(.52, 0, .006)): P.lamp(k, .013)
    for z in (.10, -.10): k.hull([(2.06 + x, y, .155 + z * t) for t, l, w in ((.3, .075, .006), (1.25, .03, .002)) for x in (-w, w) for y in (-1.36 - l - .08 * t, -1.36 + l - .10 * t)], "paint2")


def engine(k, n):
    k.group("eng" + n); S = SB(NAC); L = NAC.len
    tube(k, NAC, "dark", off=0 if k.hi else .009, n=(50, 14), m=(64, 24))
    ts = (.02, .24, .47, .72, .97)
    for i, (a, b) in enumerate(zip(ts[:-1], ts[1:])): panels(k, S, (-88, -46, -4, 40, 84, 128, 176, 224, 268), (a, b), ["paint", "paint2"] if i != 2 else ["paint", "paint", "team"], lu=.0025, lw=L)
    # intake: raked lip round a dark throat with vanes
    with k.at(T(.315, -.58, .015), Rx(-90)):
        k.lathe([(.108, -.03), (.112, .02), (.104, .045), (.092, .035), (.080, -.02), (.0001, -.02)], (48, 18), ["paint2", "steel", "steel", "dark", "black"], sweep=None)
        for i in range(7):
            with k.at(T(-.066 + .022 * i, 0, -.015)): k.box(.005, .15 - abs(i - 3) * .018, .035, .001, mat="nozzle", lv=1)
    with k.at(NAC.on(.40, 70, .010)): P.vent(k, .07, .14, .012, lv=1)
    k.pipe([NAC.p(.10 + .8 * i / 12, 108, .014) for i in range(13)], .0075, (8, 4), "copper", bend=0, lv=1)
    with k.at(T(.345, -1.60, 0)): P.thruster(k, .150, .46, 12)
    k.hull([(x, y, z) for x, y0, y1 in ((.18, -.85, -1.70), (.27, -.95, -1.62)) for y in (y0, y1) for z in (-.06, .08)], "paint2")


def build(k):
    hull(k); spine(k)
    for s, n in ((1, "R"), (-1, "L")):
        with k.at(Sc(s, 1, 1)): wings(k, n); engine(k, n)
    k.group("belly")
    K = Body([(0, .95, -.13, .02, .015), (0, .55, -.165, .085, .040), (0, -.45, -.175, .105, .048), (0, -1.25, -.13, .07, .035), (0, -1.55, -.10, .015, .012)]); tube(k, K, "paint2", off=0 if k.hi else .007, n=(60, 10), m=(40, 10))
    array(k, SB(K), 215, 325, .24, .74, .0018, K.len, .045, 6, lit=False)
    for y in (.75, -1.35):
        with k.at(T(0, y, -.15), Rx(180)): k.hull([(x, d, z) for z, l, w in ((-.02, .05, .007), (.10, .018, .002)) for x in (-w, w) for d in (-l + z * .5, l + z * .2)], "paint2")
    k.group("marks")
    for s in (1, -1):
        with k.at(Sc(s, 1, 1), on(FRONT.S(True), .112, .53, .009, (0, -1, 0))) if s > 0 else k.at(on(lambda u, w: (lambda q: (Vector((-q[0].x, q[0].y, q[0].z)), Vector((-q[1].x, q[1].y, q[1].z))))(FRONT.S(True)(u, w)), .112, .53, .009, (0, 1, 0))): P.text(k, "R-7", .062, "white")


EMPTIES = {"Engine_0": (-.345, -2.08, 0), "Engine_1": (.345, -2.08, 0), "Core": (0, -.50, .40)}


# last step before the export: faces without area go
_main = sys.modules.get("__main__")
if hasattr(_main, "export") and hasattr(_main, "far_lod"):
    import bmesh
    _exp = _main.export

    def _clean(name, objs, *a, **kw):
        for o in objs:
            bm = bmesh.new(); bm.from_mesh(o.data); dead = [f for f in bm.faces if f.calc_area() <= 2e-10]
            if dead: bmesh.ops.delete(bm, geom=dead, context="FACES"); bm.to_mesh(o.data); print("   %s: %d faces without area removed" % (o.name, len(dead)))
            bm.free()
        return _exp(name, objs, *a, **kw)
    _main.export = _clean
