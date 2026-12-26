"""Heavy fighter / bomber: twin boom, sleek.  A long slender fuselage flows through a blended centre wing into two slim engine booms;
thin outer wings swept back by fifty degrees, raked fins, a swept tailplane that closes the open frame behind the fuselage, slim
torpedoes close under the wings, cannons sunk into the fuselage and the wing roots."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from capitalkit import *
import parts as P

NAME = "Ship_HeavyFighter"; LEN = 6.9; TEX = 2048; HEAT = (-.24, -.66); SOOT = (-1.9, -3.0); AO_DIST = .7; FINE = .045; CAGE = .04; LOD3 = 590; ROUND3 = 14; WEAR = .17
RULES = dict(lod0=(12000, 35000), lod3=620, overlap=1.0, team=(.08, .26))
BX, BZ = 1.30, -.02                                          # boom axis
POD = Flow([(3.60, .012, -.055, -.07, -.085, 2, 2), (3.40, .062, .000, -.075, -.130, 2, 2), (3.00, .135, .070, -.080, -.190, 1.9, 2), (2.40, .210, .160, -.080, -.250, 1.9, 2.1), (1.60, .285, .250, -.070, -.300, 2, 2.2),
            (.70, .335, .305, -.050, -.325, 2.1, 2.3), (-.30, .335, .300, -.030, -.310, 2.1, 2.3), (-1.10, .270, .240, .000, -.230, 2, 2.1), (-1.70, .160, .160, .030, -.110, 2, 2), (-2.15, .035, .080, .045, .010, 2, 2)])
SPINE = Flow([(.98, .10, .30, .20, .10, 2.2, 2), (.60, .165, .455, .20, .10, 2.2, 2), (.10, .185, .470, .18, .08, 2.2, 2), (-.70, .165, .410, .14, .05, 2.1, 2), (-1.50, .105, .270, .10, .03, 2, 2), (-2.05, .030, .110, .07, .04, 2, 2)])
GLASS = Flow([(2.18, .02, .185, .15, .10, 2, 2), (1.95, .100, .285, .16, .08, 2, 2), (1.55, .165, .400, .18, .08, 2, 2), (1.10, .185, .465, .20, .08, 2.05, 2), (.70, .180, .470, .20, .08, 2.1, 2), (.42, .160, .435, .20, .08, 2.1, 2)])
BOOM = Flow([(1.40, .222, .192, .00, -.205, 2.7, 2.5), (.80, .278, .255, .00, -.262, 2.6, 2.4), (-.10, .312, .288, .00, -.288, 2.4, 2.3), (-1.10, .300, .280, .00, -.278, 2.2, 2.2), (-1.80, .276, .262, .00, -.260, 2.1, 2.1), (-2.30, .275, .262, .00, -.262, 2, 2), (-2.72, .272, .272, .00, -.272, 2, 2)])
ROOT = Foil([(.12, 1.95, -1.55, .015, .40), (.30, 1.72, -1.42, .015, .335), (.48, 1.42, -1.26, .010, .215), (.70, 1.12, -1.13, .005, .165), (.95, .93, -1.07, .0, .175), (1.18, .84, -1.06, -.01, .26), (1.30, .82, -1.06, -.02, .32)])
WING = Foil([(1.42, .98, -1.12, -.015, .30), (1.60, .74, -1.06, -.018, .190), (1.85, .42, -1.03, -.030, .125), (2.30, -.10, -1.13, -.055, .085), (2.80, -.70, -1.36, -.085, .052), (3.02, -1.02, -1.50, -.100, .034)])
STAB = Foil([(-1.24, -1.78, -2.36, .04, .085), (0, -2.36, -2.84, .07, .070), (1.24, -1.78, -2.36, .04, .085)])
FIN = Foil([(-.06, -1.42, -2.72, 0, .13), (.12, -1.66, -2.76, 0, .085), (.45, -2.16, -2.94, 0, .060), (.86, -2.80, -3.22, 0, .034), (.90, -2.88, -3.24, 0, .020)])


def pod(k):
    """Fuselage (whole; the game mesh keeps the right half)."""
    POD.body(k, "paint2", (28, 15), (.06, .17)); SPINE.body(k, "paint2", (22, 12), (.06, .18))
    GLASS.body(k, "glass", (24, 14), (.05, .12), .002)

    def side(sd):
        S = POD.S
        # nose: radome, then long flush panels
        sheet(k, S, .02, .98, 3.36, 3.30, .4, ("dark",), (.004, .005)); sheet(k, S, 0, .48, 3.28, 2.86, .30, ("paint",)); sheet(k, S, .52, 1, 3.28, 2.86, .30, ("paint2",))
        sheet(k, S, .13, .47, 2.84, 2.24, .34, ("team",), (.008, .009)); sheet(k, S, 0, .12, 2.84, 2.24, .30, ("paint",))
        sheet(k, S, .22, .47, 2.22, .86, .34, ("paint",) * 6 + ("paint2",)); sheet(k, S, .52, .98, 2.84, 1.0, .36, ("paint2",) * 4 + ("paint",)); sheet(k, S, .52, .98, .98, -1.6, .40, ("paint2",) * 5 + ("dark",))
        sheet(k, S, .20, .40, .84, -1.62, .34, ("paint",) * 6 + ("paint2",))
        # hard chine that runs from the nose into the wing
        k.skin(S, .485, .515, 3.2, 1.75, .014, base=-.01, c=.004, nu=1, nv=10, mat="steel" if k.hi else "paint2", lv=1)
        Q = SPINE.S
        sheet(k, Q, 0, .11, .30, -.62, .4, ("team",), (.008, .009)); sheet(k, Q, .12, .40, .38, -.62, .30, ("paint",) * 5 + ("paint2",)); sheet(k, Q, 0, .40, -.64, -1.94, .32, ("paint",) * 4 + ("paint2",))
        # canopy frame: sill, two hoops, flush with the glass
        G = GLASS.S; fr = lambda u0, u1, a, b, nu, nv: k.skin(G, u0, u1, a, b, .010, base=-.006, c=.003, nu=nu, nv=nv, mat="paint2", lv=0)
        fr(.40, .50, 2.12, .44, 1, 9); fr(0, .41, 1.60, 1.555, 5, 1); fr(0, .41, .98, .935, 5, 1); fr(0, .41, .50, .43, 5, 1)
        k.skin(G, 0, .012, 2.14, 1.57, .010, base=-.006, c=.002, nu=1, nv=4, mat="paint2", lv=1)
        # slot of the cannon in the cheek, sensor windows, thruster ports, lights
        with k.at(POD.on(.60, 2.36, .006)): k.box(.62, .075, .012, .003, mat="dark", lv=1)
        for y in (3.06, 2.98):
            with k.at(POD.on(.30, y, .010)): k.box(.05, .026, .003, .001, mat="black", lv=1)
        with k.at(POD.on(.36, 1.62, .009)): P.hatch(k, .20, .10, .007, "paint")
        with k.at(POD.on(.34, 1.18, .009)): P.vent(k, .22, .07, .010, lv=1)
        with k.at(SPINE.on(.24, -.30, .008)): P.vent(k, .34, .085, .014, lv=1)
        with k.at(SPINE.on(.22, -1.02, .008)): P.hatch(k, .20, .10, .007)
        for y in (2.12, .10):
            with k.at(POD.on(.50, y, .012)): P.lamp(k, .010)
        with k.at(POD.on(.46, -1.30, .008)): k.box(.26, .018, .006, .002, mat="light", lv=1)
        # bomb bay
        for i in range(2):
            with k.at(T(.115, .52 - i * .82, -.318), Rx(180)): k.box(.20, .78, .016, .004, mat="paint")
    k.both(side)
    # ventral sensor and air data probe
    with k.at(T(0, 2.55, -.225), Rx(180)): P.dome(k, .075, "glass")
    with k.at(T(0, -.95, .372), Rx(-9)): P.mast(k, .15, .006, 0)


def root(k):
    """Centre wing between fuselage and boom, right side; swells into both."""
    ROOT.body(k, "paint2", (20, 8), (.05, .13)); S = ROOT.side(1); B = ROOT.side(-1)
    sheet(k, S, .30, 1.06, .015, .115, .5, ("paint2",), (.006, .006))
    sheet(k, S, .30, 1.06, .13, .30, .30, ("team",), (.008, .009)); sheet(k, S, .30, 1.06, .31, .74, .30, ("paint",) * 6 + ("paint2",)); sheet(k, S, .30, 1.06, .75, .97, .34, ("paint2",))
    sheet(k, B, .30, 1.06, .02, .97, .40, ("paint2",) * 5 + ("paint",))
    for x, c, f in ((.70, .40, 0), (.70, .60, 1)):
        with k.at(ROOT.on(x, c, .008)): (P.vent(k, .30, .20, .014, lv=1) if f == 0 else P.hatch(k, .22, .20, .008))
    with k.at(ROOT.on(.68, .855, .008), Rz(90)): P.vent(k, .42, .10, .012, lv=1)


def boom(k):
    """Slim engine boom on the right."""
    with k.at(T(BX, 0, BZ)):
        BOOM.body(k, "paint2", (24, 15), (.07, .24)); S = BOOM.S
        for f in (1, -1):
            with k.at(Sc(f, 1, 1)):
                sheet(k, S, 0, .46, 1.37, 1.20, .30, ("paint",)); sheet(k, S, 0, .17, 1.18, -.38, .5, ("team",), (.008, .009)); sheet(k, S, .18, .46, 1.18, -1.60, .32, ("paint",) * 7 + ("paint2",))
                sheet(k, S, 0, .17, -.40, -1.60, .34, ("paint",)); sheet(k, S, .50, .98, 1.37, -1.60, .36, ("paint2",) * 5 + ("paint",)); sheet(k, S, 0, .98, -1.62, -2.18, .30, ("paint2",) * 3 + ("paint",)); sheet(k, S, 0, .98, -2.20, -2.66, .20, ("dark", "steel"), (.003, .008))
                with k.at(BOOM.on(.30, .72, .009)): P.vent(k, .36, .085, .014, lv=1)
                with k.at(BOOM.on(.30, -.72, .009)): P.hatch(k, .22, .12, .008)
                for y in (-1.80, -1.98):
                    with k.at(BOOM.on(.22, y, .009)): P.vent(k, .10, .16, .012, lv=1)
        with k.at(BOOM.on(0, -.62, .009)): P.hatch(k, .16, .12, .007)
        with k.at(BOOM.on(0, -.98, .009)): P.round_hatch(k, .065)
        with k.at(BOOM.on(.50, 1.22, .012)): P.lamp(k, .012)
        # intake: raked, the lower lip in front so that the mouth shows from above, deep duct with a splitter and a fan
        m = 28 if k.hi else 26; ring = lambda y, q, sh: [(x * q, y - (z + .02) * sh, z * q - .012 * (1 - q)) for x, z in ([(BOOM.pt(i * 2 / m, 1.40).x, BOOM.pt(i * 2 / m, 1.40).z) for i in range(m // 2 + 1)] + [(-BOOM.pt(i * 2 / m, 1.40).x, BOOM.pt(i * 2 / m, 1.40).z) for i in range(m // 2 - 1, 0, -1)])]
        g = 1.0 if k.hi else 1.02
        R = [ring(1.36, 1.0 * g, 0), ring(1.44, .995 * g, .3), ring(1.60, .965 * g, .9), ring(1.68, .94 * g, 1.1), ring(1.715, .915, 1.12), ring(1.725, .89, 1.12), ring(1.70, .86, 1.12), ring(1.60, .835, .9), ring(1.50, .82, .45), ring(1.42, .81, 0)]
        k.loft(R, [q for q in ("paint2", "paint2", "paint2", "steel", "steel", "steel", "dark", "dark", "black") for _ in range(m)] + ["dark", "black"])
        for q0, q1 in ((0, .17), (.18, .45), (.52, .98)):
            for f in (1, -1):
                with k.at(Sc(f, 1, 1)): sheet(k, lambda u, y: (lambda p, n: (Vector((p.x * (1 - .10 * (y - 1.40)), y - (p.z + .02) * .9 * min(1, max(0, (y - 1.40) / .22)), p.z * (1 - .10 * (y - 1.40)))), n))(BOOM.pt(u, 1.40), BOOM.S(u, 1.35)[1]), q0, q1, 1.60, 1.40, .3, ("paint",) if q1 < .5 else ("paint2",))
        with k.at(T(0, 1.425, -.01), Rx(-90)):
            k.lathe([(.062, .01), (.055, .05), (.02, .12), (.002, .13)], (24, 8), "steel")
            for a in range(0, 360, 20):
                with k.at(Rz(a), T(.115, 0, .03), Rx(28)): k.box(.115, .034, .006, .001, mat="steel", lv=1)
        k.hull([(x, y - (z + .02) * 1.0, z) for x in (-.005, .005) for y, z in ((1.64, -.15), (1.64, .14), (1.46, -.15), (1.46, .14))], "paint2")
        with k.at(BOOM.on(.50, -1.36, .010)): k.box(.30, .018, .006, .002, mat="light", lv=1)


def wing(k):
    """Outer wing: thin, swept, with a raked tip rail."""
    WING.body(k, "paint2", (20, 8), (.07, .26)); S = WING.side(1); B = WING.side(-1)
    if k.hi:                                                 # reads the same on the mirrored wing
        p, _ = S(2.36, .42)
        with k.at(T(p.x, p.y, p.z + .010), Ry(3.4)): P.text(k, "88", .17, "white")
    sheet(k, S, 1.58, 3.0, .012, .10, .8, ("paint2",), (.005, .005))
    sheet(k, S, 1.60, 2.10, .115, .70, .28, ("paint",) * 6 + ("paint2",)); sheet(k, S, 2.115, 2.62, .115, .70, .34, ("team",), (.008, .009)); sheet(k, S, 2.635, 2.76, .115, .70, .4, ("paint",)); sheet(k, S, 2.775, 3.00, .115, .96, .4, ("team",), (.008, .009))
    sheet(k, S, 1.60, 2.76, .73, .97, .55, ("paint2", "paint"), (.004, .006)); sheet(k, B, 1.60, 3.0, .02, .97, .38, ("paint2",) * 5 + ("paint",))
    for x in (1.78, 2.20, 2.62):                             # flap actuators, sunk into the wing
        with k.at(WING.on(x, .715, .002)): k.box(.26, .035, .020, .008, mat="paint2")
    with k.at(WING.on(1.80, .38, .008)): P.hatch(k, .24, .16, .008)
    with k.at(WING.on(1.92, .60, .008)): P.vent(k, .16, .12, .010, lv=1)
    # tip rail
    with k.at(T(3.03, 0, -.10)):
        F = Flow([(-.74, .006, .004, 0, -.004, 2, 2), (-.92, .030, .028, 0, -.028, 2, 2), (-1.10, .040, .038, 0, -.038, 2, 2), (-1.60, .036, .034, 0, -.034, 2, 2), (-1.80, .010, .010, 0, -.010, 2, 2)]); F.body(k, "paint2", (14, 5), (.05, .22))
        sheet(k, F.S, 0, .48, -1.05, -1.55, .5, ("team",), (.004, .005))
        with k.at(F.on(.5, -1.0, .002)): P.lamp(k, .012)
        k.pipe([(0, -.76, 0), (0, -.60, 0)], .004, (6, 3), "steel", lv=1)
    # pylons of the torpedoes
    for x, y in TX: z = WING.pt(x, .4, -1).z; k.loft([[(x + s * w, y + yy, zz) for s, zz in ((-1, z + .02), (1, z + .02), (1, TZ + .07), (-1, TZ + .07))] for yy, w in ((.42, .004), (.20, .026), (-.45, .026), (-.66, .004))], "paint2")


TX = ((1.88, -.10), (2.34, -.48)); TZ = -.235                 # torpedoes: x and y of the middle, height


def torp(k):
    """Slim torpedo, nose at y = 1.0."""
    with k.at(T(0, -.98, 0), Rx(-90)):
        k.lathe([(.050, 0), (.078, .02), (.080, .10), (.088, .13), (.088, 1.32), (.086, 1.36), (.086, 1.52), (.074, 1.70), (.044, 1.88), (.012, 1.98)], (36, 14), ["dark", "steel", "dark", "paint", "steel", "white", "red", "red", "dark"])
        for z, m in ((.34, "yellow"), (1.20, "red")):
            with k.at(T(0, 0, z)): k.cyl(.0890, .03, 36, m, lv=1)
        for a in (45, 135, 225, 315):
            with k.at(Rz(a), Rx(90)): k.plate([(.07, .03), (.165, .00), (.165, .10), (.08, .30)], -.006, .006, .003, .003, mat="paint2")


def stab(k):
    """Swept tailplane between the booms (whole width)."""
    STAB.body(k, "paint2", (18, 7), (.08, .15))

    def side(sd):
        S = STAB.side(1); sheet(k, S, .01, 1.03, .02, .12, .8, ("paint2",), (.004, .004)); sheet(k, S, .01, .40, .14, .66, .4, ("team",), (.007, .008)); sheet(k, S, .42, 1.03, .14, .66, .30, ("paint",)); sheet(k, S, .01, 1.03, .69, .96, .6, ("paint2", "paint"), (.004, .006)); sheet(k, STAB.side(-1), .01, 1.03, .03, .96, .4, ("paint2",))
    k.both(side)


def fin(k):
    """Raked fin; X is up here."""
    FIN.body(k, "paint2", (18, 7), (.06, .22))
    for s in (1, -1):
        S = FIN.side(s); sheet(k, S, .10, .86, .015, .11, .8, ("paint2",), (.004, .004)); sheet(k, S, .10, .30, .13, .68, .26, ("paint",)); sheet(k, S, .315, .72, .13, .68, .5, ("team",), (.007, .008)); sheet(k, S, .735, .86, .13, .95, .5, ("paint",)); sheet(k, S, .10, .72, .71, .96, .4, ("paint2", "paint"), (.004, .006))
    with k.at(T(.60, -3.03, 0), Rx(90)): P.lamp(k, .010, "red")


def cannon(k):
    """Slim barrel, muzzle at y = .78, sunk into a fairing."""
    F = Flow([(.30, .030, .030, 0, -.030, 2, 2), (.18, .052, .050, 0, -.050, 2, 2), (-.30, .070, .066, 0, -.066, 2, 2), (-1.0, .040, .030, 0, -.040, 2, 2), (-1.35, .004, .004, 0, -.004, 2, 2)]); F.body(k, "paint2", (16, 7), (.05, .24))
    for f in (1, -1):
        with k.at(Sc(f, 1, 1)): sheet(k, F.S, .0, .48, .14, -.80, .3, ("paint",), (.004, .005))
    with k.at(T(0, .26, 0), Rx(-90)):
        k.lathe([(.027, 0), (.027, .10), (.019, .12), (.018, .40), (.025, .405), (.025, .515), (.021, .52), (.011, .52), (.010, .46)], (24, 9), ["dark", "steel", "steel", "dark", "dark", "dark", "dark", "black"])
        for i in range(5):
            with k.at(T(0, 0, .13 + i * .022)): k.lathe([(.024, 0), (.024, .010), (.017, .010), (.017, 0)], 20, "steel", lv=1, closed=True)


def eng(k): P.thruster(k, .255, .72, 18)


HALF = ("pod", "stab")
PARTS = dict(pod=pod, root=root, boom=boom, wing=wing, fin=fin, stab=stab, torp=torp, cannon=cannon, engine=eng)
FINM = T(BX + .04, 0, BZ + .20) @ Ry(-68)
C0, C1 = T(.255, 2.30, -.150), T(.60, 1.22, -.025)
LAYOUT = (both("pod") + both("root") + both("boom") + both("wing") + both("fin", FINM) + both("stab") + both("cannon", C0) + both("cannon", C1) + both("engine", T(BX, -2.70, BZ))
          + [q for x, y in TX for q in both("torp", T(x, y, TZ))])
EMPTIES = {"Engine_0": (-BX, -3.44, BZ), "Engine_1": (BX, -3.44, BZ), "Muzzle_0": (-.255, 3.09, -.15), "Muzzle_1": (.255, 3.09, -.15), "Muzzle_2": (-.60, 2.0, -.025), "Muzzle_3": (.60, 2.0, -.025)}


def mini(k):
    """The same ship parked in a bigger model: full detail to bake from, a few hundred triangles in the game."""
    if k.hi:
        for name, m in LAYOUT:
            if name in HALF and m.determinant() < 0: continue
            with k.at(m): PARTS[name](k)
        return
    POD.body(k, "paint", (0, 5), (1, .75), .012); SPINE.body(k, "paint", (0, 4), (1, .8), .012); GLASS.body(k, "glass", (0, 4), (1, .5), .008); STAB.body(k, "paint", (0, 3), (1, .62), .010)

    def half(sd):
        ROOT.body(k, "paint", (0, 4), (1, .3), .010); WING.body(k, "paint", (0, 4), (1, .6), .010)
        with k.at(T(BX, 0, BZ)):
            BOOM.body(k, "paint", (0, 5), (1, .8), .012)
            k.loft([[(x * q, y - z * sh, z * q) for x, z in ((0, .2), (.2, .14), (.225, 0), (.2, -.14), (0, -.2), (-.2, -.14), (-.225, 0), (-.2, .14))] for y, q, sh in ((1.36, 1.02, 0), (1.70, .95, 1.1), (1.70, .84, 1.1), (1.45, .80, .3))], "dark")
        with k.at(T(BX, -2.70, BZ), Rx(90)): k.lathe([(.29, 0), (.29, .25), (.255, .33), (.255, .72), (.22, .72), (.13, .2)], (16, 12), ["paint2", "nozzle", "nozzle", "nozzle", "glow"])
        with k.at(FINM): FIN.body(k, "paint", (0, 3), (1, .5), .010)
        for x, y in TX: k.pipe([(x, y + .95, TZ), (x, y - .95, TZ)], .085, (8, 6), "white")
        for m in (C0, C1):
            with k.at(m): k.pipe([(0, .30, 0), (0, -.7, 0)], .06, (8, 5), "paint2"); k.pipe([(0, .77, 0), (0, .2, 0)], .022, (6, 4), "steel")
    k.both(half)
