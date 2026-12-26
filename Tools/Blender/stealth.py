"""Stealth ship: flat arrowhead of a few facets in absorbing panels with saw-toothed seams.  Everything is flush: weapon doors with recessed barrels,
shrouded intakes, slit exhausts between two canted fins.  Hardly any lights."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from hs import *
import parts as P
from asm import *
import pbrmats

NAME = "Ship_Stealth"; LEN = 8.5; FINE = .05; HEAT = (-3.2, -4.1); SOOT = (-2.6, -3.9); AO_DIST = .9; TEX = 2048
RULES = dict(lod0=(12000, 35000))
# absorbing coats instead of armour paint: near black, matt, two shades.  Only for this process.
pbrmats.SPEC = dict(pbrmats.SPEC)
for _n, _c, _r in (("paint", (.046, .051, .061), .46), ("paint2", (.024, .026, .032), .56)):
    pbrmats.SPEC[_n] = (_c, .25, _r, .10, .14)
pbrmats.SPEC["team"] = pbrmats.SPEC["team"][:3] + (.15, .25)

V = dict(N=(0, 4.35, .0), A=(.62, 2.95, -.02), B=(1.20, .95, -.03), C=(3.02, -2.15, -.05), D=(2.86, -2.95, -.05), E=(1.80, -2.55, -.01), F=(1.05, -3.75, .02), G=(0, -3.35, .05),
         R1=(0, 2.75, .40), R2=(0, 1.35, .74), R3=(0, -1.55, .70), R4=(0, -2.95, .36), S0=(.26, 2.62, .35), S1=(.44, 1.15, .58), S2=(.70, -1.45, .56), S3=(.62, -2.95, .32),
         K1=(0, 2.5, -.27), K2=(.52, .6, -.42), K2c=(0, .6, -.42), K3=(.74, -1.9, -.40), K4=(0, -1.9, -.40), K5=(.52, -3.15, -.24), K5c=(0, -3.15, -.24))
TOP = [("NAs", "N A S0"), ("nose", "N S0 R1"), ("cheek", "A S1 S0"), ("side0", "A B S1"), ("ridge0", "R1 S0 S1"), ("ridge1", "R1 S1 R2"), ("back0", "R2 S1 S2"), ("back1", "R2 S2 R3"), ("side1", "S1 B S2"),
       ("wing0", "B C S2"), ("wing1", "C E S2"), ("tip", "C D E"), ("rear0", "S2 E F"), ("rear1", "S2 F S3"), ("tail0", "R3 S2 S3"), ("tail1", "R3 S3 R4"), ("shelf0", "S3 F G"), ("shelf1", "R4 S3 G")]
BOT = ["N K1 A", "A K1 K2", "A K2 B", "K1 K2c K2", "B K2 K3", "B K3 C", "C K3 E", "C E D", "K2c K4 K3 K2", "K3 F E", "K3 K5 F", "K4 K5c K5 K3", "K5 G F", "K5 K5c G"]
P3 = lambda n: Vector(V[n])


def basis(names, up=1):
    """Frame of a facet: origin at its middle, y as far forward as the facet allows, z outwards."""
    p = [P3(n) for n in names.split()]; c = sum(p, Vector()) / len(p); n = (p[1] - p[0]).cross(p[2] - p[0]).normalized()
    if n.z * up < 0: n = -n
    y = (Vector((0, 1, 0)) - n * n.y).normalized(); x = y.cross(n); M = frame(c, x, n)
    return M, ccw([((q - c).dot(x), (q - c).dot(y)) for q in p])


def saw(p, q, n, d):
    """Saw-tooth line from p to q without the end points."""
    p, q = Vector(p), Vector(q); t = (q - p) / n; m = Vector((-t.y, t.x)).normalized() * d; r = []
    for i in range(n):
        r.append(tuple(p + t * (i + .5) + m * (1 if i % 2 == 0 else -1)))
    return r


def coat(k, names, target, mats=("paint", "paint", "paint2"), up=1, h=(.010, .016), angle=0.0, team=None, grid=True):
    """Absorbing panels on one facet: thin plates with fine gaps; on some a grid of sunk nodes."""
    M, q = basis(names, up); q = inset(q, .014)
    with k.at(M):
        for t in tile_poly(q, target, k.rng, angle=angle):
            t = inset(ccw(t), .0055)
            if len(t) < 3 or area(t) < .0015: continue
            m = "team" if team else k.rng.choice(mats); z = k.rng.uniform(*h); k.plate(t, -.012, z, .004, mat=m, side="dark", lv=0); a = area(t); c = centre(t); u = k.rng.random()
            if k.hi and a > .022 and u < .20 and grid:                     # hexagonal field of absorber nodes
                e = inset(t, .035); s = .034
                for i in range(-18, 19):
                    for j in range(-18, 19):
                        x, y = c[0] + s * (i + .5 * (j % 2)), c[1] + s * .866 * j
                        if inside(e, x, y):
                            with k.at(T(x, y, z)): k.cyl(.0085, .003, 6, "dark", c=.001, lv=1)
            elif k.hi and a > .045 and u < .40:
                with k.at(T(c[0], c[1], z - .002), Rz(angle)): k.plate(rrect(.17, .13, .03), 0, .006, .002, mat="paint2", lv=1); k.plate(rrect(.15, .11, .025), .004, .009, .002, mat=m, lv=1)
            if k.hi and a > .02:
                for x, y in inset(t, .022):
                    with k.at(T(x, y, z)): k.cyl(.0065, .003, 6, "dark", c=.001, lv=1)


def inside(q, x, y): return len(q) > 2 and all((b[0] - a[0]) * (y - a[1]) - (b[1] - a[1]) * (x - a[0]) > 0 for a, b in zip(q, q[1:] + q[:1]))


def door(k, w, l, n=5, d=.035, mat="paint", h=.022, base=True):
    """Flush door with saw-toothed short edges, length along y."""
    a = [(-w / 2, -l / 2)] + saw((-w / 2, -l / 2), (w / 2, -l / 2), n, d) + [(w / 2, -l / 2), (w / 2, l / 2)] + saw((w / 2, l / 2), (-w / 2, l / 2), n, d) + [(-w / 2, l / 2)]
    if base: k.plate(rrect(w + .05, l + d * 2 + .06, .03), -.02, h * .45, .004, mat="black", lv=0)
    k.raw([(x, y, h) for x, y in a] + [(x, y, -.01) for x, y in a], [list(range(len(a)))] + [[i, i + len(a), (i + 1) % len(a) + len(a), (i + 1) % len(a)] for i in range(len(a))], mat, 0)


def build(k):
    k.group("hull")
    names = list(V); idx = {n: i for i, n in enumerate(names)}
    for s in (1, -1):
        v = [(s * V[n][0], V[n][1], V[n][2]) for n in names]; f = []
        for g, up in [(t[1], 1) for t in TOP] + [(b, -1) for b in BOT]:
            q = [idx[n] for n in g.split()]; a, b, c = (Vector(v[i]) for i in q[:3]); f.append(q if (b - a).cross(c - a).z * up > 0 else q[::-1])
        k.raw(v, f, "dark", 0)
    T_ = {n: g for n, g in TOP}

    def half(sd):
        for n, tg, tm, an in (("NAs", .34, 0, 0), ("nose", .30, 0, 0), ("cheek", .42, 0, 12), ("side0", .5, 0, 16), ("ridge0", .4, 0, 0), ("ridge1", .4, 0, 0), ("back0", .5, 0, 0), ("back1", .5, 0, 0), ("side1", .55, 0, 0),
                              ("wing0", .62, 0, 30), ("wing1", .55, 0, 30), ("tip", .6, 1, 30), ("rear0", .42, 0, 30), ("rear1", .40, 0, 0), ("tail0", .4, 0, 0), ("tail1", .4, 0, 0), ("shelf0", .3, 0, 0), ("shelf1", .3, 0, 0)):
            coat(k, T_[n], tg * (1.2 if tm else .17), angle=an, team=tm, mats=("paint2", "paint2", "paint") if n in ("rear0", "rear1", "shelf0", "shelf1", "wing1") else ("paint", "paint", "paint2"))
        for b in BOT: coat(k, b, .16, ("paint2",), -1, grid=False)
        # leading edges: absorber strip in one piece per edge, a coloured band on the wing
        for a, b, m in (("N", "A", "paint2"), ("A", "B", "paint2"), ("B", "C", "team"), ("C", "D", "paint2"), ("D", "E", "paint2"), ("E", "F", "paint2")):
            p, q = P3(a), P3(b); e = (q - p).normalized(); o = Vector((e.y, -e.x, 0)).normalized(); o = o if o.x * 1 + (o.y if a in "DE" else 0) * 0 > 0 or a in "NABC" and o.x > 0 else -o
            if a in "DE": o = Vector((-e.y, e.x, 0)).normalized(); o = o if o.y < 0 else -o
            k.hull([tuple(p + e * u + o * x + Vector((0, 0, z))) for p, e, u in ((p, e, .03), (q, e, -.03)) for x, z in ((-.10 if m != "team" else -.17, .058 if m != "team" else .075), (-.10, -.055), (.045, .012), (.045, -.012))], m)
        # wing: coloured chevron next to the tip, control surfaces with saw-tooth hinge
        M, q = basis("B C S2")
        with k.at(M):
            for y0, y1 in ((-1.00, -.52),):
                t = min(cut_poly(inset(q, .05), (-9, y1), (9, y1)), key=lambda x: centre(x)[1]); t = max(cut_poly(t, (-9, y0), (9, y0)), key=lambda x: centre(x)[1])
                for x in (t,): k.plate(inset(ccw(x), .01), .0, .030, .006, mat="team", side="dark")
        M, q = basis("C E S2")
        with k.at(M):
            c = centre(q)
            with k.at(T(c[0] + .10, c[1] - .16, .012), Rz(-28)): door(k, .86, .22, 7, .022, "paint", .020)
        # shrouded intake on the shoulder
        M, q = basis("S1 B S2")
        with k.at(M, T(-.02, .22, .0), Rz(5)):
            k.hull([(x, y, z) for x, y, z in ((-.20, .55, 0), (.22, .42, 0), (-.20, -.62, 0), (.22, -.62, 0), (-.17, .30, .17), (.19, .20, .13), (-.16, -.58, .05), (.18, -.58, .04))], "paint")
            with k.at(frame((.005, .445, .078), (1, -.27, -.05), (.18, .84, .46))):
                k.plate([(-.17, -.07), (.17, -.07), (.15, .075), (-.15, .085)], -.02, .010, .003, mat="black")
                for i in range(9):
                    with k.at(T(-.14 + .035 * i, .0, .006), Rz(12)): k.box(.008, .14, .016, .002, mat="paint2", lv=1)
        # weapon port: open saw-tooth bay in the cheek with the barrel lying in it
        M, q = basis("A B S1")
        with k.at(M, T(.10, .28, .0), Rz(9)):
            door(k, .34, 1.02, 3, .035, "paint2", .022)
            k.plate([(-.075, -.34), (.075, -.34), (.075, .52), (0, .60), (-.075, .52)], .0, .026, .004, mat="black")
            with k.at(T(0, -.30, .030)):
                with k.at(Rx(-90), Sc(.72, .72, 1)): k.lathe([(.050, 0), (.050, .22), (.036, .25), (.036, .50), (.028, .52), (.028, .80), (.036, .81), (.036, .90), (.018, .90), (.017, .84)], (24, 9), ["paint2", "steel", "dark", "dark", "steel", "steel", "dark", "dark", "black", "black"])
                for y in (.08, .36, .62): 
                    with k.at(T(0, y, .0)): k.box(.13, .040, .050, .008, mat="paint2", lv=0 if y == .36 else 1)
        with k.at(M, T(-.12, -.62, .010), Rz(9)): door(k, .30, .48, 3, .030, "paint", .018)
        # few signs of life
        for n, u in (("B C S2", (.86, -.10)), ("N A S0", (.0, .0))):
            M, q = basis(n); c = centre(q)
            with k.at(M, T(c[0], c[1], .012)): k.box(.10, .022, .008, .002, mat="dark", lv=1); k.box(.070, .010, .011, .001, mat="light", lv=1)
    k.both(half)

    # ------------------------------------------------ cockpit: four dark panes in a saw-toothed frame
    k.group("cockpit")
    secs = [(2.72, .050, .400, .430), (2.38, .190, .450, .590), (1.92, .235, .560, .760), (1.46, .215, .680, .850), (1.02, .110, .720, .790)]
    canopy(k, secs, bars=(2.38, 1.90, 1.46), frame_mat="paint2")
    # ------------------------------------------------ back: long spine cover, coolant doors, antenna blades lying flush
    k.group("spine")
    M, q = basis("R2 S2 R3")
    for y, l in ((.58, .62), (-.22, .72), (-1.02, .62)):
        with k.at(T(0, y, .725 - (y < -.9) * .005)): door(k, .40, l, 3, .040, "paint" if y != -.22 else "team", .030)
        with k.at(T(0, y, .755)):
            if y == -.22: P.vent(k, .20, .30, .014, lv=1)
            else:
                for i in range(4):
                    with k.at(T(0, -.12 + .08 * i, 0)): k.box(.22, .018, .008, .002, mat="dark", lv=1)
    for sx in (-1, 1):
        for y in (.30, -.62):
            with k.at(T(sx * .47, y, .655 if y > 0 else .650), Ry(sx * 17)): door(k, .20, .60, 3, .022, "paint2", .018)
            with k.at(T(sx * .47, y, .672 if y > 0 else .667), Ry(sx * 17)): P.vent(k, .10, .36, .012, lv=1)
    # ------------------------------------------------ stern: slit exhausts sunk behind a lip, heat tiles
    k.group("stern")
    for sx in (-1, 1):
        with k.at(Sc(sx, 1, 1)):
            k.hull([(x, y, z) for x, y, z in ((.08, -2.72, .20), (.92, -2.72, .20), (.08, -2.72, .47), (.80, -2.72, .43), (.08, -3.30, .10), (.98, -3.42, .08), (.08, -3.30, .36), (.90, -3.42, .27))], "paint2")
            with k.at(frame((.51, -3.375, .215), (1, -.14, 0), (.14, -1, .10))):
                k.plate([(-.39, -.085), (.39, -.075), (.36, .065), (-.38, .095)], -.02, .020, .006, mat="nozzle"); k.plate([(-.35, -.050), (.35, -.045), (.33, .035), (-.34, .055)], .0, .024, .002, mat="glow")
                for i in range(12):
                    with k.at(T(-.32 + .058 * i, 0, .022)): k.box(.012, .115, .022, .003, mat="nozzle", lv=0 if i % 3 == 1 else 1)
            for i in range(6):                                   # heat tiles on the shelf behind the slits
                for j in range(2):
                    x = .12 + .145 * i
                    with k.at(T(x + .06, -3.46 - .10 * j - .02 * i * (j == 0), .078 - .022 * j)): k.box(.13, .088, .024, .004, mat="nozzle" if (i + j) % 3 else "paint2", lv=1)
            deck(k, [(.12, -2.76), (.78, -2.76), (.86, -3.34), (.12, -3.24)], .455, .22, "paint", "paint2", .4, detail=9, slope=(-.075, .22, .12, -2.76), th=(.010, .016))
    for sx, n in ((1, "finR"), (-1, "finL")):
        k.group(n)
        with k.at(Sc(sx, 1, 1), T(1.02, -2.35, .30), Ry(38)):
            p = lambda x, y, z, t: [(x * t, y, z), (-x * t, y, z)]
            k.hull(p(.055, .55, 0, .3) + p(.055, .1, 0, 1) + p(.055, -.75, 0, .3) + p(.03, -.10, .62, .4) + p(.03, -.42, .62, 1) + p(.03, -.86, .62, .3), "paint")
            k.hull(p(.032, -.12, .635, .4) + p(.032, -.42, .635, 1) + p(.032, -.88, .635, .3) + p(.02, -.44, .95, .5) + p(.02, -.66, .95, 1) + p(.02, -1.02, .95, .3), "team")
            for s in (-1, 1):
                with k.at(frame((s * .050, -.28, .28), (0, 1, 0), (s, 0, .06))): k.plate([(-.36, -.20), (.30, -.20), (.12, .24), (-.40, .24)], -.01, .010, .003, mat="paint2", side="dark", lv=1); k.box(.012, .40, .014, .002, mat="dark", lv=1)
            k.hull([(x, y, z) for x in (-.09, .09) for y, z in ((.45, -.12), (-.72, -.12), (.32, .05), (-.66, .05))], "paint2")
    k.group("hull")

    def deco(sd):
        M, q = basis("B C S2"); c = centre(q)
        with k.at(M, T(c[0] - .05, c[1] + .34, .018), Rz(0)): P.text(k, "X-17", .14, "steel")
    k.both(deco)


EMPTIES = {"Engine_0": (-.51, -3.55, .20), "Engine_1": (.51, -3.55, .20), "Muzzle_0": (-.86, 2.45, .24), "Muzzle_1": (.86, 2.45, .24)}


# reducing a mesh loses its hard edges; on flat facets that shows as blotches, so they are set again
_main = sys.modules.get("__main__")
if hasattr(_main, "decimated"):
    _dec = _main.decimated

    def _hard(me, want):
        r = _dec(me, want); r.shade_smooth(); r.set_sharp_from_angle(angle=math.radians(24)); return r
    _main.decimated = _hard
