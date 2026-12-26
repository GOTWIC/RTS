"""Jammer: a light hull that carries a noise projector.  Drum of emitter horns with a glowing core amidships, eight antenna spikes round it,
four emitter pods on outriggers, whips and spikes everywhere."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from hs import *
import parts as P
from asm import *

NAME = "Ship_Jammer"; LEN = 4.6; FINE = .036; HEAT = (-1.62, -2.1); SOOT = (-.9, -1.8); AO_DIST = .7
RULES = dict(lod0=(8000, 25000))
HULL = Shell([(y, [(0, z), (d, z), (s, sz), (s, lz), (b, kz), (0, kz)]) for y, d, z, s, sz, lz, b, kz in (
    (1.70, .07, .06, .13, .01, -.06, .08, -.10),
    (1.20, .16, .17, .28, .05, -.11, .17, -.21),
    (.45, .26, .22, .46, .08, -.16, .29, -.31),
    (-.70, .28, .22, .50, .08, -.17, .31, -.33),
    (-1.36, .23, .18, .39, .04, -.14, .24, -.26))])
CY, CZ = -.12, .60


SPIKES = []                                                      # for the far LODs, see the end


def spike(k, l, r=.030, coils=5, tip="red"):
    """Antenna spike along +Z: insulated foot, loading coils, slim rod with discs."""
    if not k.hi and r >= .018: SPIKES.append((k.stack[-1].copy(), l, r))
    if not k.hi and r < .015:                                   # thin whips: just the rod
        k.lathe([(r * 1.4, 0), (r * 1.2, l * .42), (r * .45, l * .46), (r * .12, l)], (0, 5), ["paint2", "steel", "steel"]); return
    k.lathe([(r * 1.9, 0), (r * 1.9, r * .7), (r * 1.3, r * 1.3), (r * 1.3, r * 2.0)], (24, 7), ["paint2", "steel", "dark", "dark"])
    z0, z1 = r * 2.0, l * .42; k.lathe([(r * 1.05, z0), (r * .95, z1), (r * .55, z1 + r)], (20, 6), ["dark", "dark", "steel"])
    for i in range(coils):
        z = z0 + (z1 - z0) * (i + .5) / coils; k.lathe([(r * .95, z - r * .45), (r * 1.55, z - r * .28), (r * 1.55, z + r * .28), (r * .95, z + r * .45)], (24, 8), "copper" if i % 2 == 0 else "paint2", lv=0 if i == coils - 1 else 1)
    k.lathe([(r * .50, z1), (r * .34, l * .80), (r * .12, l)], (14, 5), "steel")
    for t in (.56, .68, .79):
        k.lathe([(r * .4, l * t - r * .12), (r * (2.1 - 1.6 * (t - .56) * 3), l * t), (r * .4, l * t + r * .12)], (24, 8), "steel", lv=0 if t == .56 else 1)
    with k.at(T(0, 0, l * .86)): k.lathe([(r * .3, -r * .5), (r * .62, 0), (r * .3, r * .5)], (14, 6), tip)


def horn(k, w, h, d):
    """Square emitter horn, mouth towards +Z at z = d."""
    a, b = .42, 1.0; q = lambda s, z: [(-w / 2 * s, -h / 2 * s, z), (w / 2 * s, -h / 2 * s, z), (w / 2 * s, h / 2 * s, z), (-w / 2 * s, h / 2 * s, z)]
    k.loft([q(a, 0), q(a, d * .3), q(b, d)], "paint2"); e = .10
    k.plate([(x, y) for x, y, _ in q(1.08, 0)], d - .012, d + .012, .004, mat="paint2"); k.plate([(x, y) for x, y, _ in q(.88, 0)], d, d + .015, 0, mat="black"); k.plate([(x, y) for x, y, _ in q(.52, 0)], d + .01, d + .021, 0, mat="glow")
    for i in range(4):
        with k.at(T(0, h * (-.33 + .22 * i), d + .014)): k.box(w * .9, .008, .014, .002, mat="steel", lv=1)
    for i in range(3):
        with k.at(T(w * (-.25 + .25 * i), 0, d + .014)): k.box(.008, h * .9, .014, .002, mat="steel", lv=1)


def pod(k):
    """Emitter pod along +Y, about 1.1 long, mounted at the origin."""
    with k.at(Rx(-90)):
        k.lathe([(.03, -.52), (.085, -.46), (.115, -.34), (.125, -.10), (.125, .24), (.105, .30), (.105, .36), (.125, .39), (.125, .46), (.095, .50), (.080, .50), (.070, .42), (.0001, .42)], (40, 12),
                ["dark", "paint2", "paint", "paint", "paint", "dark", "copper", "dark", "team", "team", "steel", "glow", "glow"])
        for z in (-.22, .10): k.lathe([(.127, z - .03), (.134, z - .025), (.134, z + .025), (.127, z + .03)], (40, 12), "team" if z > 0 else "paint2", closed=True)
        for i in range(8):
            with k.at(Rz(45 * i), T(.125, 0, .0)): k.box(.012, .030, .22, .004, mat="dark", lv=1)
        for i in range(3): k.lathe([(.105, .305 + .018 * i), (.116, .311 + .018 * i), (.105, .317 + .018 * i)], 36, "copper", lv=1)
        with k.at(T(0, 0, .42)): spike(k, .62, .020, 4)
        for i in range(3):
            with k.at(Rz(120 * i + 90), T(.085, 0, .47), Ry(16)): spike(k, .30, .010, 2)
    for y in (-.36,):
        with k.at(T(0, y, .11)): P.lamp(k, .012)


def projector(k):
    k.group("drum")
    with k.at(T(0, CY, 0)):
        k.plate([(math.cos(math.radians(22.5 + 45 * i)) * .50, math.sin(math.radians(22.5 + 45 * i)) * .52) for i in range(8)], .19, .29, .025, .02, mat="paint2")
        for i in range(8):
            with k.at(Rz(45 * i + 22.5), T(.43, 0, .29)): k.box(.10, .22, .022, .006, mat="team" if i % 2 else "paint", side="dark"); P.bolts(k, [(0, y) for y in (-.08, .08)], .008, .026)
        k.lathe([(.36, .28), (.36, .34), (.33, .37), (.30, .37), (.30, .80), (.33, .82), (.33, .87), (.29, .90), (.22, .90), (.20, .84), (.0001, .84)], (72, 24), ["paint2", "paint2", "steel", "dark", "dark", "paint2", "team", "team", "steel", "dark", "dark"])
        P.bolt_ring(k, .345, 24, .008, z=.355)
        for i in range(8):                                       # ring of horns
            with k.at(Rz(45 * i), T(.285, 0, .59), Ry(90)): horn(k, .36, .185, .135)
            with k.at(Rz(45 * i + 22.5), T(.325, 0, .37)): k.box(.05, .045, .44, .010, mat="paint")
        for i in range(24):
            with k.at(Rz(15 * i), T(.315, 0, .872)): k.box(.03, .035, .012, .003, mat="light" if i % 6 == 0 else "dark", lv=1)
    k.group("core")
    with k.at(T(0, CY, .98)):
        n = 14 if k.hi else 7; r = .155; k.lathe([(max(.002, r * math.sin(math.pi * i / n)), -r * math.cos(math.pi * i / n)) for i in range(n + 1)], (40, 14), "glow")
        for i in range(3):
            with k.at(Rz(60 * i), Rx(90)): k.lathe([(r * 1.0, -.010), (r * 1.10, -.008), (r * 1.10, .008), (r * 1.0, .010)], (48, 14), "steel", closed=True)
        k.lathe([(r * 1.02, -.014), (r * 1.15, -.012), (r * 1.15, .012), (r * 1.02, .014)], (56, 16), "copper", closed=True)
    k.group("crown")
    for i in range(8):                                           # crown of spikes leaning outwards
        with k.at(T(0, CY, .80), Rz(45 * i + 22.5), T(.33, 0, 0), Ry(56 if i % 2 else 34)): spike(k, 1.02 if i % 2 else .80, .026, 5)


def build(k):
    k.group("hull"); HULL.body(k); y0, y1 = 1.65, -1.34

    def half(sd):
        HULL.strip(k, 0, y0, y1, .12, ["paint2"] * 3 + ["paint"], h=(.010, .02), skip=0)
        HULL.strip(k, 1, y0, y1, .18, ["paint"] * 5 + ["paint2"], h=(.012, .026), skip=0, skew=.25)
        HULL.strip(k, 2, y0, y1, .08, ["paint"] * 2 + ["paint2"], h=(.010, .02), skip=.08, lv=1)
        HULL.strip(k, 3, y0, y1, .14, ["paint2"] * 3 + ["paint"], h=(.010, .02), lv=1)
        HULL.strip(k, 4, y0, y1, .25, ["paint2"] * 3 + ["dark"], h=(.010, .02), lv=1)
        HULL.armour(k, 1, .10, .92, 1.45, 1.00, .040, "team", .25, bolts=False)
        HULL.armour(k, 1, .08, .92, .90, .52, .045, "paint", .25, part=lambda q: P.vent(q, .18, .09, .018, lv=1))
        HULL.armour(k, 1, .10, .92, -.80, -1.24, .045, "team", .25)
        for y in (1.30, -.70):
            with k.at(HULL.on(2, .5, y, .014)): P.lamp(k, .013)
        for y in (.64, -.62):
            with k.at(HULL.on(2, .45, y, .016)): P.windows(k, 3, .032, .018, .024, 1.0)
    k.both(half)
    k.group("cockpit"); canopy(k, [(1.24, .06, .14, .18), (1.02, .12, .18, .29), (.76, .15, .21, .37), (.54, .14, .22, .37), (.42, .12, .22, .34)], bars=(.98, .74, .52))
    k.group("bow")
    with k.at(T(0, 1.68, -.02), Rx(-90)): k.lathe([(.10, -.08), (.10, .02), (.07, .05)], (28, 12), ["paint2", "steel", "dark"]); spike(k, .76, .030, 6)
    for sx in (-1, 1):
        for z in (-.08, .04):
            with k.at(T(sx * .13, 1.52, z), Rx(-90), Ry(sx * 13)): spike(k, .42, .014, 3)
    projector(k)
    # ------------------------------------------------ outriggers with pods
    for sx, n in ((1, "R"), (-1, "L")):
        for j, (y, x, z, an) in enumerate(((.34, .92, .02, -6), (-.86, 1.16, .10, 4))):
            k.group("pod%s%d" % (n, j))
            with k.at(Sc(sx, 1, 1)):
                w = .17 if j == 0 else .22
                k.hull([(a, y + b, c) for a, b, c in ((.36, w * 1.5, -.07), (.36, -w * 1.7, -.07), (.36, w * 1.3, .07), (.36, -w * 1.5, .07), (x - .08, w * .6 - .06, z - .045), (x - .08, -w * .8 - .06, z - .045), (x - .08, w * .5 - .06, z + .05), (x - .08, -w * .7 - .06, z + .05))], "paint2")
                m = (.44 + x) / 2; sl = math.degrees(math.atan2(z + .05 - .07, x - .44))
                with k.at(T(m - .02, y - .03, .077 + (z - .02) * .5), Ry(-sl)):
                    k.plate([(-.20, -w * 1.1), (.16, -w * .7), (.16, w * .45), (-.20, w * .95)] if j == 0 else [(-.30, -w * 1.2), (.22, -w * .75), (.22, w * .45), (-.30, w * 1.0)], -.01, .022, .006, mat="team", side="dark")
                    with k.at(T(-.04, -.02, .022)): P.vent(k, .10, .14, .012, lv=1)
                k.pipe([(.44, y + w * 1.2, .05), (m, y + w * 1.0, .07), (x - .10, y + w * .7, z + .02)], .012, (10, 4), "copper", collars=True)
                strut(k, (.42, y - .05, -.16), (x - .10, y - .06, z - .05), .018)
                with k.at(T(x, y - .02, z), Rz(an)):
                    k.box(.16, .34, .06, .012, mat="paint2", lv=0); pod(k)
                with k.at(T(x + .11, y - .16, z), Ry(72 if j else 80), Rz(0)): spike(k, .56 if j else .40, .018, 4)
    # ------------------------------------------------ stern: generator, engines, fins with whips
    k.group("rack")
    k.plate(sym([(0, -.68), (.26, -.70), (.27, -1.26), (0, -1.30)]), .20, .28, .02, .02, mat="paint2")
    with k.at(T(0, -.82, .28)): k.box(.40, .16, .13, .014, mat="paint", side="paint2")
    with k.at(T(0, -.82, .41)): P.vent(k, .28, .10, .012, lv=1)
    for x in (-.12, .12):
        with k.at(T(x, -1.08, .27)): P.tank(k, .070, .34, "team" if x > 0 else "paint")
    P.bundle(k, [(.20, -.60, .31), (.24, -.86, .32), (.22, -1.22, .31)], .010, 3, lv=0)
    k.group("stern")
    k.plate(sym([(0, -1.28), (.50, -1.28), (.58, -1.38), (.58, -1.50), (.48, -1.57), (0, -1.57)]), -.22, .16, .03, .03, mat="paint2")
    deck(k, sym([(0, -1.32), (.47, -1.32), (.54, -1.40), (.54, -1.49), (.45, -1.54), (0, -1.54)]), .16, .14, "paint", "paint2", .3, detail=.4, th=(.014, .022))
    for sx in (-1, 1):
        with k.at(Sc(sx, 1, 1), T(.49, -1.28, .13), Ry(26)):
            k.hull([(x, y, z) for x in (-.040, .040) for y, z in ((.14, 0), (-.36, 0), (-.27, .09), (.07, .09))], "paint2")
            k.hull([(x * t, y, z) for x in (-.040, .040) for y, z, t in ((.10, .02, 1), (-.34, .02, 1), (-.44, .34, .8), (-.20, .34, .8))], "team")
            with k.at(T(0, -.32, .33), Rx(18)): spike(k, .46, .012, 3)
    for i, x in enumerate((-.31, .31)):
        k.group("eng%d" % i)
        with k.at(T(x, -1.54, -.03)): P.thruster(k, .245, .54, 12)
    k.group("belly")
    k.plate(sym([(0, .7), (.14, .6), (.2, .3), (.2, -.9), (.13, -1.10), (0, -1.12)]), -.40, -.30, .03, .03, mat="paint2")
    with k.at(T(0, -.12, -.395), Rx(180)): k.lathe([(.18, 0), (.18, .04), (.14, .07), (.10, .07), (.09, .04), (.0001, .04)], (36, 12), ["paint2", "steel", "dark", "dark", "glow", "glow"])
    for y in (.35, -.60):
        with k.at(T(0, y, -.395), Rx(180)): spike(k, .34, .016, 3)
    k.group("hull")

    def deco(sd):
        with k.at(HULL.on(1, .52, -1.02 - .11, .047, (0, -1, 0))): P.text(k, "J-3", .12, "white")
    k.both(deco)


EMPTIES = {"Engine_0": (-.31, -2.10, -.03), "Engine_1": (.31, -2.10, -.03), "Core": (0, CY, .98)}


# The antennas are what this ship is known by, but reducing the mesh drops them: LOD2 and LOD3 get them back as thin three-sided spikes.
_main = sys.modules.get("__main__")
if hasattr(_main, "export") and hasattr(_main, "far_lod"):
    import bpy, bmesh
    from mathutils.kdtree import KDTree
    _exp = _main.export

    def _spiked(name, objs, empties, *a, **kw):
        c = Vector(EMPTIES["Core"]) - Vector(empties["Core"]); src = next(o for o in objs if o.name.endswith("LOD0")).data
        kd = KDTree(len(src.loops)); uv = src.uv_layers[0].data
        for l in src.loops: kd.insert(src.vertices[l.vertex_index].co, l.index)
        kd.balance(); at = lambda q: uv[kd.find(q)[1]].uv.copy()
        for o in objs:
            n = o.name[-1]
            if n not in "23": continue
            bm = bmesh.new(); bm.from_mesh(o.data); lay = bm.loops.layers.uv[0]; k0 = len(bm.faces)
            for M, l, r in SPIKES:
                if n == "3" and r < .026: continue
                R = lambda z, q: [M @ Vector((q * math.cos(math.tau * i / 3), q * math.sin(math.tau * i / 3), z)) - c for i in range(3)]
                rows = [R(0, r * 1.5), R(l * .44, r * .95)] if n == "2" else [R(0, r * 1.7)]; tip = bm.verts.new(M @ Vector((0, 0, l)) - c); vs = [[bm.verts.new(p) for p in q] for q in rows]; fs = []
                for x, y in zip(vs[:-1], vs[1:]):
                    for i in range(3): j = (i + 1) % 3; fs += [((x[i], x[j], y[j]), .2), ((x[i], y[j], y[i]), .2)]
                fs += [((vs[-1][i], vs[-1][(i + 1) % 3], tip), .66) for i in range(3)]
                for f, z in fs:
                    f = bm.faces.new(f if M.determinant() > 0 else f[::-1]); u = at(M @ Vector((r * .5, 0, l * z)) - c); f.smooth = True
                    for w, d in zip(f.loops, ((0, 0), (1e-4, 0), (0, 1e-4))): w[lay].uv = u + Vector(d)
            print("   %s: %d triangles of antennas" % (o.name, len(bm.faces) - k0)); bm.to_mesh(o.data); bm.free()
        return _exp(name, objs, empties, *a, **kw)
    _main.export = _spiked
