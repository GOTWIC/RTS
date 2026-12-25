"""Artillery: a siege ship built around one enormous spinal gun.  Long, slender; the hull is only the cradle."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from hs import *
import parts as P, asm
from asm import *

NAME = "Ship_Artillery"
LEN = 10.4
HEAT = (-4.75, -5.45)
SOOT = (-2.8, -4.9)
GZ = .34                                            # gun axis height

# half profile: trench floor centre, trench foot, trench lip, deck edge, shoulder, side, bilge, keel
HULL = Shell([(y, [(0, z - .30), (t, z - .30), (t, z), (d, z), (s, sz), (s, lz), (b, kz), (0, kz)]) for y, t, d, z, s, sz, lz, b, kz in (
    (1.55, .44, .56, .20, .70, .02, -.16, .40, -.34),
    (.70, .44, .64, .30, .92, .06, -.24, .52, -.50),
    (-.80, .44, .70, .36, 1.06, .08, -.30, .62, -.60),
    (-2.50, .44, .70, .36, 1.06, .08, -.30, .62, -.60),
    (-3.60, .40, .62, .34, .96, .06, -.28, .56, -.54),
    (-4.40, .34, .50, .26, .76, .03, -.22, .44, -.42))])


def coil(k, y, r, w, i):
    """One accelerator stage: octagonal yoke, copper windings, clamps, feeder boxes."""
    with k.at(T(0, y, GZ), Rx(-90)):
        k.lathe([(r * .80, -w * .85), (r * .80, w * .85)], (48, 24), "copper")
        if k.hi:                                       # winding turns
            for j in range(6):
                with k.at(T(0, 0, -w * .80 + w * 1.60 * j / 5)): k.lathe([(r * .80, -.022), (r * .825, 0), (r * .80, .022)], 48, "copper", lv=1)
        k.lathe([(r * .86, -w * .5), (r, -w * .38), (r, w * .38), (r * .86, w * .5)], 8, "paint2", phase=.5)
        for s in (-1, 1):
            with k.at(T(0, 0, s * w * .9)): k.lathe([(r * .74, -.02), (r * .90, -.02), (r * .90, .02), (r * .74, .02)], (40, 20), "dark", closed=True)
        ap = r * math.cos(math.pi / 8)                  # flats of the octagon
        for j in range(8):
            with k.at(Rz(j * 45), T(ap - .002, 0, 0), Ry(90)):   # local z outwards, x along -gun axis
                if j in (0, 4): k.box(w * .62, r * .60, .045, .012, mat="paint", side="paint2"); P.vent(k, w * .34, r * .34, .06, lv=1)
                elif j == 6:                                      # top (gun -Y is up)
                    k.box(w * .66, r * .62, .05, .014, mat="team", side="paint2")
                    with k.at(T(0, 0, .05)): P.hatch(k, w * .4, r * .36, .02, "team")
                else:
                    k.box(w * .5, r * .5, .03, .010, mat="paint2")
                    with k.at(T(0, 0, .03)): P.bolts(k, [(sx * w * .19, sy * r * .19) for sx in (-1, 1) for sy in (-1, 1)], .012, .010)


def build(k):
    # ------------------------------------------------------------------ hull
    k.group("hull")
    HULL.body(k)
    y0, y1 = 1.52, -4.38

    def half(sd):
        HULL.strip(k, 2, y0, y1, .14, ["paint2"] * 3 + ["paint"], h=(.012, .03), skip=0)
        HULL.strip(k, 3, y0, y1, .34, ["paint"] * 5 + ["paint2"], h=(.016, .04), skip=0, skew=.25)
        HULL.strip(k, 4, y0, y1, .16, ["paint"] * 3 + ["paint2"] * 2, h=(.012, .03), skip=.10, lv=1)
        HULL.strip(k, 5, y0, y1, .28, ["paint2"] * 3 + ["paint"], h=(.012, .03), lv=1)
        HULL.strip(k, 6, y0, y1, .5, ["paint2"] * 3 + ["dark"], h=(.012, .03), lv=1)
        HULL.strip(k, 0, y0, y1, .12, ["dark"] * 3 + ["paint2"], h=(.008, .024), skip=.03, lv=1)
        vent = lambda q: P.vent(q, .30, .15, .028, lv=1)
        HULL.armour(k, 3, .08, .94, 1.40, .72, .08, "team", .25)
        HULL.armour(k, 3, .06, .90, .58, -.42, .09, "paint", .25, part=vent)
        HULL.armour(k, 3, .10, .94, -2.62, -3.30, .08, "paint", .25, part=vent)
        HULL.armour(k, 3, .12, .90, -3.42, -4.20, .07, "team", .25)
        for y, n in ((.95, 6), (-.55, 8), (-3.2, 8)):
            with k.at(HULL.on(4, .45, y, .022)): P.windows(k, n)
        for y in (1.30, -3.95):
            with k.at(HULL.on(4, .5, y, .025)): P.lamp(k, .018)
        for x, r, m in ((.475, .016, "copper"), (.515, .012, "dark"), (.545, .010, "red")):
            z = .035
            k.pipe([(x, 1.35, .225 + z), (x, .7, .30 + z), (x, -.80, .36 + z), (x, -1.0, .36 + z)], r, (10, 4), m, lv=1, collars=True)
    k.both(half)
    for y in (-3.55, 1.0, .25):                                        # machinery in the trench under the gun
        z = HULL.prof(y)[0][1]
        with k.at(T(0, y, z)): P.greebles(k, .80, .62, .12, .026, lo_min=.004)

    # ------------------------------------------------------------------ gun
    k.group("gun")
    with k.at(T(0, 0, GZ), Rx(-90)):
        tube = [(.30, -1.9), (.30, 2.9), (.265, 2.96), (.265, 4.45)]
        k.lathe(tube, (72, 28), ["paint2", "steel", "paint2"])
        for z in [(-1.0 + i * .19) for i in range(28)]:                # shrink bands
            r = .30 if z < 2.9 else .265
            with k.at(T(0, 0, z)): k.lathe([(r, -.022), (r * 1.035, -.016), (r * 1.035, .016), (r, .022)], 64, "steel" if int(z * 10) % 4 == 0 else "dark", lv=1)
    stages = [(-.28, .60, .40), (.52, .57, .36), (1.24, .54, .33), (1.90, .51, .30), (2.50, .48, .28), (3.05, .45, .26)]
    for i, (y, r, w) in enumerate(stages): coil(k, y, r, w, i)

    # two rails and a keel beam carry the coils ahead of the hull
    k.group("rails")

    def rail(sd):
        pts = [(-1.0, .62), (.7, .60), (2.2, .535), (3.6, .455)]
        k.loft([[(x - .06, y, GZ - .30), (x + .065, y, GZ - .28), (x + .065, y, GZ - .15), (x - .06, y, GZ - .13)] for y, x in pts], "paint")
        for a, b in zip(stages[:-1], stages[1:]):
            y = (a[0] + b[0]) / 2; x = .60 - (y + .3) * .043
            with k.at(frame((x + .068, y, GZ - .215), (0, 1, 0), (1, .04, 0))): P.windows(k, 3, lit=.4) if a is stages[2] else P.vent(k, .20, .085, .02, lv=1)
            k.pipe([(x * .95, a[0] + .2, GZ - .20), (x * .5, y, GZ - .42), (x * .95, b[0] - .16, GZ - .20)], .020, (10, 5), "steel")
        k.pipe([(.66, -.9, GZ - .02), (.655, 1.0, GZ - .04), (.56, 2.6, GZ - .06), (.50, 3.45, GZ - .06)], .024, (12, 5), "copper", collars=True)
        k.pipe([(.70, -.7, GZ - .08), (.69, 1.0, GZ - .10), (.60, 2.4, GZ - .11), (.50, 3.0, GZ - .16)], .017, (12, 5), "dark", collars=True)
    k.both(rail)
    k.loft([[(-w, y, zt), (w, y, zt), (w * .7, y, zb), (-w * .7, y, zb)] for y, w, zt, zb in ((1.3, .16, -.10, -.34), (2.4, .13, -.10, -.26), (3.55, .09, -.05, -.17))], "paint2")
    for y in (1.75, 2.3, 2.85):
        with k.at(T(0, y, -.24), Rx(180)): P.cuboid(k, .16, .30, .05, 1, mat="paint")

    # muzzle: slotted brake between two heavy armoured cheeks
    k.group("muzzle")
    with k.at(T(0, 0, GZ), Rx(-90)):
        k.lathe([(.30, 3.44), (.36, 3.50), (.36, 3.68), (.29, 3.74), (.29, 4.10), (.38, 4.16), (.38, 5.02), (.345, 5.08), (.20, 5.08), (.20, 4.2)], (64, 32),
                ["dark", "paint2", "dark", "dark", "dark", "dark", "steel", "steel", "black", "black"])
        for z in (4.30, 4.50, 4.70, 4.90):
            for a in range(0, 360, 45):
                with k.at(Rz(a + 22.5), T(.375, 0, z), Ry(90)): k.box(.09, .16, .012, .004, mat="black", lv=1)
        for z in (4.20, 4.40, 4.60, 4.80, 4.98):
            with k.at(T(0, 0, z)): k.lathe([(.375, -.022), (.395, -.018), (.395, .018), (.375, .022)], 64, "steel", lv=1, closed=True)

    def cheek(sd):
        s = [[(.36, 3.50, -.17), (.56, 3.50, -.13), (.60, 3.50, .02), (.55, 3.50, .17), (.36, 3.50, .22)],
             [(.40, 3.95, -.22), (.70, 3.95, -.16), (.76, 3.95, .02), (.68, 3.95, .21), (.40, 3.95, .28)],
             [(.40, 4.80, -.20), (.66, 4.80, -.14), (.71, 4.80, .02), (.64, 4.80, .19), (.40, 4.80, .26)],
             [(.41, 5.20, -.13), (.54, 5.16, -.09), (.57, 5.14, .02), (.53, 5.16, .12), (.41, 5.20, .17)]]
        k.loft([[(x, y, z + GZ) for x, y, z in q] for q in s], "paint2")
        top = lambda y0, y1, m: k.hull([(x, y, z + GZ + dz) for y in (y0, y1) for x, z in ((.42, .275 - abs(y - 4.1) * .035), (.66 - abs(y - 4.1) * .03, .205 - abs(y - 4.1) * .03)) for dz in (0, .05)], m)
        top(3.98, 4.36, "team"); top(4.40, 4.80, "team")
        k.hull([(.71, 4.02, GZ + .16), (.785, 4.02, GZ + .02), (.72, 4.02, GZ - .13), (.67, 4.74, GZ + .15), (.735, 4.74, GZ + .02), (.68, 4.74, GZ - .11),
                (.74, 4.06, GZ + .15), (.82, 4.06, GZ + .02), (.75, 4.06, GZ - .12), (.70, 4.70, GZ + .14), (.77, 4.70, GZ + .02), (.71, 4.70, GZ - .10)], "paint")
        with k.at(frame((.81, 4.38, GZ + .02), (0, 1, 0), (1, .07, 0))): P.windows(k, 4, lit=.5)
        with k.at(frame((.565, 4.17, GZ + .285), (0, 1, 0), (.28, 0, 1))): P.vent(k, .20, .12, .02, lv=1)
        with k.at(T(.48, 5.17, GZ + .02), Rx(-90)): P.lamp(k, .022)
        strut(k, (.56, 3.05, GZ + .02), (.53, 3.75, GZ + .03), .055)
    k.both(cheek)

    # ------------------------------------------------------------------ recoil cylinders beside the gun
    k.group("recoil")
    k.both(lambda s: strut(k, (.47, -1.15, GZ + .34), (.40, 1.20, GZ + .30), .085, "paint", split=.62))
    for y, m in ((-.85, "paint2"), (.18, "dark")):
        with k.at(T(0, y, GZ + .30)): k.box(1.12, .13, .16, .03, .02, mat=m)

    # ------------------------------------------------------------------ breech house
    k.group("breech")
    b = sym([(0, -.98), (.46, -.98), (.78, -1.34), (.80, -2.10), (.62, -2.50), (0, -2.50)])
    t = sym([(0, -1.14), (.38, -1.14), (.60, -1.44), (.62, -2.04), (.50, -2.36), (0, -2.36)])
    k.plate(b, .30, .44, .02, .04, mat="dark")
    k.loft([[(x, y, .40) for x, y in b], [(x, y, .54) for x, y in b], [(x, y, .92) for x, y in t]], "paint2")
    deck(k, inset(t, .02), .915, .22, "paint", "paint2", .1, detail=.5, th=(.03, .045))
    k.plate(sym([(0, -1.20), (.17, -1.20), (.17, -2.28), (0, -2.28)]), .92, .985, .014, mat="team", side="paint2")
    with k.at(T(0, -1.74, .985)): P.text(k, "12", .26, "white", (0, .22)); P.hatch(k, .22, .20, .02, "team")
    for sx in (-1, 1):
        k.hull([(sx * x, y, z) for x, y, z in ((.81, -1.40, .50), (.82, -2.06, .50), (.67, -1.48, .85), (.68, -2.02, .85), (.87, -1.42, .50), (.88, -2.04, .50), (.71, -1.50, .85), (.72, -2.0, .85))], "paint")
        k.hull([(sx * x, y, z) for x, y, z in ((.50, -.99, .50), (.78, -1.30, .50), (.42, -1.14, .85), (.60, -1.38, .85), (.55, -.96, .50), (.82, -1.27, .50), (.46, -1.11, .85), (.64, -1.35, .85))], "team")
        with k.at(frame((sx * .80, -1.74, .68), (0, 1, 0), (sx, 0, .45))): P.vent(k, .34, .16, .03, lv=1)
        with k.at(T(sx * .36, -2.20, .95)): P.mast(k, .34, .010, 1)
        with k.at(T(sx * .36, -1.36, .95)): P.dome(k, .055, "black")
    # breech block that sticks out at the back
    with k.at(T(0, 0, GZ + .06), Rx(-90)):
        k.lathe([(.36, -2.95), (.42, -2.90), (.42, -2.62), (.36, -2.58), (.36, -2.45)], (56, 32), ["steel", "steel", "dark", "dark", "dark"])
        k.lathe([(.16, -3.10), (.20, -3.06), (.20, -2.94), (.22, -2.93)], (32, 12), ["copper", "steel", "steel", "dark"])
        for a in range(0, 360, 30):
            with k.at(Rz(a), T(.33, 0, -2.955), Rx(180)): k.cyl(.024, .03, 6, "steel", c=.006, lv=1)
        for a in range(0, 360, 60):
            with k.at(Rz(a + 30), T(.43, 0, -2.76), Ry(90)): k.box(.16, .10, .03, .008, mat="paint")

    # ------------------------------------------------------------------ shell drums
    k.group("drums")

    def drum(sd):
        ax, az = 1.34, .16
        with k.at(T(ax, -1.72, az), Rx(-90)):
            k.cyl(.10, 1.24, (24, 8), "dark"); 
            for z in (-.02, 1.14):
                with k.at(T(0, 0, z)):
                    k.lathe([(.40, 0), (.43, .02), (.43, .08), (.40, .10)], (48, 24), "paint2"); k.cyl(.16, .135, (28, 12), "steel", c=.02)
                    with k.at(T(0, 0, -.03)): k.cyl(.16, .05, (28, 12), "steel")
                    P.bolt_ring(k, .34, 10, .014, z=.10)
            k.lathe([(.455, .50), (.47, .51), (.47, .69), (.455, .70)], (48, 24), "paint2")
            for a in range(0, 360, 45):
                with k.at(Rz(a + 22.5), T(.30, 0, .10)):
                    k.lathe([(.095, 0), (.102, .02), (.102, .62), (.085, .72), (.045, .92), (.012, 1.0)], (24, 10), ["copper", "steel", "steel", "paint2", "paint2", "red"])
                    with k.at(T(0, 0, .655)): k.lathe([(.098, 0), (.100, .01), (.094, .045), (.092, .045)], 24, "yellow", lv=1)
                    with k.at(T(0, 0, .16)): k.cyl(.105, .05, 24, "copper", c=.006, lv=1)
        # cradle, feed arm to the breech, outer armour
        k.plate([(1.0, -1.86), (1.46, -1.86), (1.52, -1.70), (1.52, -.50), (1.40, -.34), (1.0, -.34)], -.36, -.20, .03, .04, mat="paint2")
        for y in (-1.64, -.56):
            k.hull([(1.0, y - .06, -.24), (1.0, y + .06, -.24), (1.0, y - .06, .22), (1.0, y + .06, .22), (1.36, y - .05, -.24), (1.36, y + .05, -.24), (1.36, y - .05, .12), (1.36, y + .05, .12)], "dark")
        k.hull([(.76, -1.62, .42), (.76, -1.30, .42), (1.20, -1.58, .60), (1.20, -1.34, .60), (.76, -1.62, .64), (.76, -1.30, .64), (1.16, -1.58, .70), (1.16, -1.34, .70)], "paint")
        k.hull([(1.77, -1.62, -.12), (1.84, -1.60, .16), (1.72, -1.60, .40), (1.77, -.52, -.12), (1.84, -.54, .16), (1.72, -.54, .40),
                (1.84, -1.58, -.10), (1.90, -1.56, .16), (1.78, -1.56, .41), (1.84, -.58, -.10), (1.90, -.58, .16), (1.78, -.58, .41)], "paint")
        k.hull([(1.90, -1.54, .20), (1.785, -1.54, .42), (1.90, -.62, .20), (1.785, -.62, .42), (1.93, -1.50, .21), (1.815, -1.50, .43), (1.93, -.66, .21), (1.815, -.66, .43)], "team")
        with k.at(frame((1.905, -1.07, .16), (0, 1, 0), (1, 0, 0))): P.hazard(k, .7, .07)
        for y in (-1.5, -.66): k.hull([(1.44, y - .05, -.30), (1.44, y + .05, -.30), (1.82, y - .05, -.10), (1.82, y + .05, -.10), (1.48, y, -.20), (1.80, y, .0)], "steel")
    k.both(drum)

    # ------------------------------------------------------------------ radiator outriggers
    k.group("rads")

    def rads(sd):
        k.hull([(.90, -2.55, -.10), (.90, -2.55, .06), (.90, -4.05, -.10), (.90, -4.05, .06), (1.06, -2.65, -.09), (1.06, -2.65, .05), (1.06, -3.95, -.09), (1.06, -3.95, .05)], "dark")
        for i, (y, w) in enumerate(((-2.72, 1.05), (-3.26, 1.25), (-3.80, 1.05))):
            with k.at(T(1.0, y, 0), Rz(-17), Ry(9), T(w / 2, 0, 0)):
                radiator(k, w, .44)
            k.pipe([(.86, y + .02, .12), (1.02, y + .02, .10), (1.14, y - .03, .06)], .030, (12, 5), "copper", lv=0)
        # attitude pods on the longest vane
        with k.at(T(2.26, -3.66, -.20)):
            k.hull([(sx * x, y, z) for sx in (-1, 1) for x, y, z in ((.10, .48, -.03), (.10, .48, .05), (.17, .2, -.12), (.17, .2, .12), (.17, -.45, -.12), (.17, -.45, .12), (.12, -.62, -.08), (.12, -.62, .08))], "paint2")
            k.plate([(-.13, -.44), (.13, -.44), (.13, .18), (-.13, .18)], .10, .15, .014, mat="team", side="paint2")
            with k.at(T(0, -.60, 0), Rx(90)): k.lathe([(.09, 0), (.11, .16), (.09, .16), (.05, .04)], (24, 10), ["nozzle", "nozzle", "nozzle", "glow"])
            with k.at(T(.16, 0, 0), Ry(90)): P.lamp(k, .024)
    k.both(rads)

    # ------------------------------------------------------------------ bridge and stern
    k.group("bridge")
    base = sym([(0, -3.16), (.40, -3.16), (.52, -3.36), (.52, -4.02), (.40, -4.22), (0, -4.22)])
    k.plate(base, .26, .52, .04, .02, mat="paint2")
    zt = tower(k, sym([(0, -3.24), (.26, -3.26), (.40, -3.46), (.40, -3.90), (0, -3.94)]), .50, .40)
    k.plate(sym([(0, -3.34), (.13, -3.34), (.13, -3.86), (0, -3.86)]), zt - .01, zt + .025, .008, mat="team")
    with k.at(T(0, -3.70, zt + .02)): P.radar_bar(k, .34)
    with k.at(T(.26, -3.50, zt)): P.dome(k, .055)
    with k.at(T(-.27, -3.72, zt)): P.mast(k, .40, .010, 2)
    with k.at(T(0, -4.09, .52)): P.greebles(k, .78, .18, .10, .012, lo_min=.004)
    for sx in (-1, 1):
        with k.at(frame((sx * .525, -3.70, .40), (0, 1, 0), (sx, 0, 0))): P.windows(k, 8)
    k.group("stern")
    k.plate(sym([(0, -4.30), (.98, -4.30), (.90, -4.62), (0, -4.66)]), -.44, .26, .05, .05, mat="paint2")
    with k.at(T(0, -4.46, .26)): P.greebles(k, 1.3, .22, .09, .014, lo_min=.004)
    for sx in (-1, 1):
        with k.at(frame((sx * .95, -4.46, -.10), (0, 1, 0), (sx, -.2, 0))): P.vent(k, .22, .36, .03)
    for sx, n in ((1, "engR"), (-1, "engL")):
        k.group(n)
        with k.at(T(sx * .50, -4.60, -.09)): P.thruster(k, .42, .86)

    # ------------------------------------------------------------------ belly and lettering
    k.group("belly")
    k.plate(sym([(0, 1.0), (.30, .8), (.42, .2), (.42, -3.2), (.26, -3.9), (0, -3.95)]), -.78, -.52, .06, .08, mat="paint2")
    for y in (.1, -1.2, -2.5):
        with k.at(T(0, y, -.77), Rx(180)): P.cuboid(k, .5, .7, .07, 1, mat="paint")
    k.group("hull")
    def deco(sd):
        with k.at(HULL.on(3, .50, 1.05 - .125, .083, (0, -1, 0))): P.text(k, "A-12", .15, "white")
        with k.at(HULL.on(3, .55, -3.80 - .13, .073, (0, -1, 0))): P.text(k, "RECOIL", .085, "white")
        with k.at(HULL.on(3, .5, -.30, .093, (1, 0, 0))): P.hazard(k, .34, .05)
    k.both(deco)


EMPTIES = {"Engine_0": (-.50, -5.48, -.09), "Engine_1": (.50, -5.48, -.09), "Muzzle_0": (0, 5.2, GZ)}
