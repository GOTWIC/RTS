"""Capital ships (XL): part library and build.  A ship is a set of PARTS, each modelled once round its own origin at frigate scale
(1 unit = 1.17 game units), and a LAYOUT that places copies of them; mirrored halves and repeated turrets share their texels, so a
44-unit ship keeps the texel density of the 11-unit frigate.  Every part is baked in the surroundings of its first copy.

A module gives NAME, PARTS {name: fn(kit)}, LAYOUT [(part, Matrix)], EMPTIES, and optionally FINE, FINES {part: fine}, LIT (parts that
receive baked light of their own lamps), DENSITY {part: texel scale}, BUDGET (LOD1..3), HEAT, SOOT, AO_DIST, RULES (limits for validate.py).

sh b.sh capitalkit.py count dreadnought                         triangles per part
sh b.sh capitalkit.py look  dreadnought out view [view ...]     high-poly preview; view = name:x,y,z:width:pitch:heading[:WxH]
sh b.sh capitalkit.py bake  dreadnought [geometry]              textures and FBX in RTS_ART_OUT
sh b.sh capitalkit.py check dreadnought                         validate.py
sh b.sh capitalkit.py show  dreadnought out view [view ...]     render of the finished files; lods = the four LODs at the sizes at which the game uses them"""
import os, sys, math, importlib, time, zlib, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
import numpy as np
from mathutils import Vector, Matrix
from mathutils.kdtree import KDTree
import studio as S, pbrmats, hs
from hs import *
import parts as P
from asm import *
from contextlib import contextmanager

for _n, _s, _e in (("warm", ((.02, .02, .02), 0.0, .3, .0, .0), (1.0, .66, .34)), ("amber", ((.02, .02, .02), 0.0, .3, .0, .0), (1.0, .36, .05)),
                   ("arc", ((.02, .02, .02), 0.0, .4, .0, .0), (.17, .42, .86)), ("pane", ((.030, .028, .026), 0.0, .16, .0, .0), (.42, .25, .11))):
    if _n not in hs.MATS: hs.MATS.append(_n); hs.M[_n] = len(hs.MATS) - 1
    pbrmats.SPEC[_n] = _s; pbrmats.EMIT[_n] = _e

if "deck" not in hs.MATS: hs.MATS.append("deck"); hs.M["deck"] = len(hs.MATS) - 1
pbrmats.SPEC["deck"] = ((.040, .043, .047), 0.0, .64, .55, .22)            # matt anti-slip coating of flight decks


class CKit(hs.Kit):
    """Kit whose layout decisions do not depend on how many solids were made: the detailed and the game mesh must agree on every block."""
    def __init__(self, *a, **kw): self.tint = random.Random(7); super().__init__(*a, **kw)

    def raw(self, v, f, mats, lv=0, rnd=None): super().raw(v, f, mats, lv, self.tint.random() if rnd is None else rnd)

    @contextmanager
    def own(self):
        """Private random numbers for a block that only one of the two meshes runs through."""
        keep = self.rng; self.rng = random.Random(keep.random()); yield self; self.rng = keep


def private(fn):
    def run(k, *a, **kw):
        if not isinstance(k, CKit): return fn(k, *a, **kw)
        with k.own(): return fn(k, *a, **kw)
    run.__name__ = fn.__name__; run.__doc__ = fn.__doc__
    return run


for _n in ("vent", "grille", "hatch", "round_hatch", "fan", "tank", "bundle", "cuboid", "greebles", "windows", "lamp", "dome", "mast", "dish", "radar_bar", "thruster", "gun", "turret_heavy", "turret_light", "text", "hazard", "bolts", "bolt_ring"):
    if not hasattr(getattr(P, _n), "_private"): _f = private(getattr(P, _n)); _f._private = 1; setattr(P, _n, _f)
rim, truss, strut, radiator, tower, canopy, wing = (private(f) for f in (rim, truss, strut, radiator, tower, canopy, wing))
_deck = private(deck)


@private
def deck(k, poly, z, target=.6, mat="paint", alt="paint2", alt_share=.15, angle=0.0, slope=None, th=(.020, .032), detail=1.0, margin=0.0, side="paint2"):
    """asm.deck; thin tiles are one plate in the game mesh, their joints come from the normal map."""
    if k.hi or max(th) > .06: _deck(k, poly, z, target, mat, alt, alt_share, angle, slope, th, detail, margin, side)
    else: k.plate(inset(ccw(poly), margin + .006), z - .02, z + sum(th) / len(th), 0, mat=mat, side=side, slope=slope)


def both(p, *ms):
    """A part and its mirror image."""
    m = Matrix()
    for x in ms: m = m @ x
    return [(p, m), (p, Sc(-1, 1, 1) @ m)]


def one(p, *ms):
    m = Matrix()
    for x in ms: m = m @ x
    return [(p, m)]


# ================================================================== hull
class Hull(Shell):
    """Right half of a hull, closed at x = 0; the left one is its mirror image."""
    def half(self, k, mat="dark", inf_lo=.004):
        if k.hi: k.loft([[(x, y, z) for x, z in self.prof(y)] for y, _ in self.st], mat); return
        ys = [y for y, _ in self.st]; fine = [ys[0]]                 # small faces: what the armour covers disappears from the game mesh
        for a, b in zip(ys[:-1], ys[1:]): n = max(1, round((a - b) / .8)); fine += [a + (b - a) * (i + 1) / n for i in range(n)]
        mid = self.prof(ys[len(ys) // 2]); cut = [max(1, round(math.dist(a, b) / .7)) for a, b in zip(mid[:-1], mid[1:])]

        def sec(y):
            p = self.prof(y, inf_lo); return [(a[0] + (b[0] - a[0]) * i / n, y, a[1] + (b[1] - a[1]) * i / n) for a, b, n in zip(p[:-1], p[1:], cut) for i in range(n)] + [(p[-1][0], y, p[-1][1])]
        k.loft([sec(y) for y in fine], mat)

    def width(self, seg, y):
        p = self.prof(y); return math.hypot(p[seg + 1][0] - p[seg][0], p[seg + 1][1] - p[seg][1])


def hull_of(rows):
    """Hull from rows (y, deck half width, deck z, shoulder x, shoulder z, chine z, keel half width, keel z)."""
    return Hull([(y, [(0, z), (d, z), (s, sz), (s, lz), (b, kz), (0, kz)]) for y, d, z, s, sz, lz, b, kz in rows])


def warp(H, seg, u0, u1, y0, y1, skew=0.0, taper=None):
    """Surface function of a swept or tapering slab in metres: a across, b along (aft)."""
    S0 = H.surf(seg); ta, tb = taper or (u0, u1); w = H.width(seg, (y0 + y1) / 2) * abs(u1 - u0 + tb - ta) / 2; L = y0 - y1

    def W(a, b):
        t, s = b / L, a / w
        u = u0 + (ta - u0) * t + s * ((u1 - u0) * (1 - t) + (tb - ta) * t)
        return S0(u, y0 - L * t - skew * u)
    return W, w, L


@private
def belt(k, H, seg, u0, u1, y0, y1, h=.20, mat="paint", skew=0.0, taper=None, tile=.55, alt=.14, parts=(), c=.045, side="paint2", bolts=True, lv=0, thin=(.010, .028)):
    """Armour slab that stands off the hull, clad with thin irregular plates; parts = [(across 0..1, along 0..1, fn, turn)]."""
    W, w, L = warp(H, seg, u0, u1, y0, y1, skew, taper); n = max(1, round(L / 1.5)); kink = any(y1 + .05 < y < y0 - .05 for y, _ in H.st) and L < 4
    if kink: n = max(n, math.ceil(L / .35))                    # follows a bend of the hull below it
    k.skin(W, 0, w, 0, L, h, base=-.06, c=c, nv=n, mat=mat, side=side, lv=lv)
    m = c + .025; other = "paint2" if mat != "paint2" else "paint"
    if k.hi and tile:
      with k.own():
        for a0, b0, a1, b1 in tsplit(w - 2 * m, L - 2 * m, tile, k.rng, 2.8):
            k.skin(W, m + a0 + .009, m + a1 - .009, m + b0 + .009, m + b1 - .009, h + k.rng.uniform(*thin), base=h - .045, c=.007, nv=max(1, math.ceil((b1 - b0) / .35) if kink else round((b1 - b0) / .9)), mat=other if k.rng.random() < alt else mat, lv=1)
    if k.hi and bolts:
        q = max(2, int(L / .42))
        for i in range(q + 1):
            for a in (m * .52, w - m * .52):
                p, nr = W(a, m * .6 + (L - 1.2 * m) * i / q)
                with k.at(frame(p + nr * (h - .012), (0, 1, 0), nr)): k.cyl(.017, .020, 8, "steel", c=.005, lv=1)
    for q in parts:
        p, nr = W(w * q[0], L * q[1])
        with k.at(frame(p + nr * (h + .018), (0, 1, 0), nr), Rz(q[3] if len(q) > 3 else 0)): q[2](k)


def on(H, seg, u, y, h=0.0, x_axis=(0, 1, 0)): return H.on(seg, u, y, h, x_axis)


def plating(k, H, seg, y0, y1, target=.35, mats=("paint2", "paint2", "paint2", "dark"), h=(.012, .035), skip=.03, u0=0.0, u1=1.0, lv=1):
    """Thin plates over the inner hull, normal map only."""
    H.strip(k, seg, y0, y1, target, list(mats), h=h, skip=skip, lv=lv, u0=u0, u1=u1)


@private
def trench(k, H, seg, u0, u1, y0, y1, h=.16, target=.045, step=2.2, lo=.05, pipes=3):
    """Machinery between armour slabs, with pipes running along it."""
    n = max(1, round((y0 - y1) / step)); d = (y0 - y1) / n
    for i in range(n):
        y = y0 - d * (i + .5); w = H.width(seg, y) * (u1 - u0)
        with k.at(on(H, seg, (u0 + u1) / 2, y)): P.greebles(k, d - .03, w - .02, h, target, lo_min=lo)
    S0 = H.surf(seg)
    for j in range(pipes):
        u = u0 + (u1 - u0) * (j + .7) / (pipes + .4); q = []
        for i in range(n + 1):
            p, nr = S0(u, y0 - .05 - (y0 - y1 - .1) * i / n); q.append(p + nr * h * (.85 + .25 * (j % 2)))
        k.pipe(q, (.026, .018, .032)[j % 3], (10, 4), ("copper", "red", "steel")[j % 3], lv=0 if j == 0 else 1, collars=True)


@private
def winrow(k, L, rows=1, lit=.62, w=.042, h=.024, gap=.032, pitch=.085):
    """Rows of cabin windows in a recessed strip, local X along the row, broken into groups as rooms would be."""
    if not k.hi: return
    k.box(L, pitch * rows + .03, .008, .003, mat="black", lv=1)
    for r in range(rows):
        x = -L / 2 + .06
        while x < L / 2 - .3:
            n = k.rng.choice((2, 3, 3, 4, 5, 7)); on_ = k.rng.random() < lit; y = (r - (rows - 1) / 2) * pitch
            for i in range(n):
                if x > L / 2 - .08: break
                with k.at(T(x + w / 2, y, .006)):
                    k.box(w + .012, h + .012, .004, .001, mat="steel", lv=1); k.box(w, h, .007, .001, mat="window" if on_ and k.rng.random() < .85 else "black", lv=1)
                x += w + gap
            x += k.rng.choice((.05, .09, .16, .30))


# ================================================================== faceted blocks
def ring3(p, z): return [(x, y, z) for x, y in ccw(p)]


@private
def facets(k, A, B, t=.045, gap=.022, seg=1.1, mat="paint", alt=.12, lv=0, want=None, c=.014, rows=1, detail=None):
    """Applique plates on every side of the block between the rings A (below) and B (above).  detail(k, w, h, i): something on the plates, or None."""
    cen = sum((Vector(p) for p in A + B), Vector()) / (2 * len(A))
    for i in range(len(A)):
        j = (i + 1) % len(A); a0, a1, b0, b1 = (Vector(q) for q in (A[i], A[j], B[i], B[j]))
        nr = (a1 - a0).cross(b0 - a0) + (b1 - b0).cross(b1 - a1)
        if nr.length < 1e-6: continue
        nr.normalize()
        if nr.dot((a0 + b1) / 2 - cen) < 0: nr = -nr
        if want and not want(nr, (a0 + a1 + b0 + b1) / 4): continue
        w = ((a1 - a0).length + (b1 - b0).length) / 2; h = ((b0 - a0).length + (b1 - a1).length) / 2; n = max(1, round(w / seg))
        if not k.hi:                                          # one plate per side, the joints come from the normal map
            if not k.on(lv): continue
            e, g, ec, gc = (.004 / w, .004 / h, c / w, c / h) if t < .1 else (gap / w, gap / h, c / w, c / h)
            sq = lambda o, x: [a0.lerp(a1, s).lerp(b0.lerp(b1, s), r) + nr * o for s, r in ((e + x * ec, g + x * gc), (1 - e - x * ec, g + x * gc), (1 - e - x * ec, 1 - g - x * gc), (e + x * ec, 1 - g - x * gc))]
            k.loft([sq(-.004, 0), sq(t, .5)] if t < .1 else [sq(-.004, 0), sq(t - c, 0), sq(t, 1)], mat); continue
        cuts = [0.0] + [(q + k.rng.uniform(-.16, .16)) / n for q in range(1, n)] + [1.0]
        f = lambda s, r: (a0.lerp(a1, s)).lerp(b0.lerp(b1, s), r)
        for r in range(rows):
            for q in range(n):
                e, g = gap / max(w, .01), gap / max(h, .01); s0, s1, r0, r1 = cuts[q] + e, cuts[q + 1] - e, r / rows + g, (r + 1) / rows - g
                d = k.rng.uniform(.8, 1.25) * t; m = ("paint2" if mat != "paint2" else "paint") if k.rng.random() < alt else mat; ec, gc = c / max(w, .01), c / max(h, .01)
                sq = lambda o, x: [f(s0 + x * ec, r0 + x * gc) + nr * o, f(s1 - x * ec, r0 + x * gc) + nr * o, f(s1 - x * ec, r1 - x * gc) + nr * o, f(s0 + x * ec, r1 - x * gc) + nr * o]
                k.loft([sq(-.02, 0), sq(d - c, 0), sq(d, 1)] if k.hi or c > .02 else [sq(-.004, 0), sq(d, .6)], m, lv=lv)
                pw, ph = (s1 - s0) * w, (r1 - r0) * h
                with k.at(frame(f((s0 + s1) / 2, (r0 + r1) / 2) + nr * d, a1 - a0, nr)):
                    if k.hi and pw > .2 and ph > .2:
                        for x in (-1, 1):
                            for y in (-1, 1):
                                with k.at(T(x * (pw / 2 - .05), y * (ph / 2 - .05), -.002)): k.cyl(.014, .012, 6, "steel", c=.003, lv=1)
                    if detail: detail(k, pw, ph, i)


@private
def block(k, A, B, mat="paint2", **kw):
    """Solid between two rings with applique plates."""
    k.loft([A, B], "dark" if k.hi else mat); facets(k, A, B, **kw)


@private
def plate_detail(k, w, h, i):
    """Something sensible on a side plate: vent, hatch, windows or nothing."""
    r = k.rng.random()
    if w < .3 or h < .16 or not k.hi: return
    if r < .22: P.vent(k, min(w * .6, .5), min(h * .55, .34), .026, lv=1)
    elif r < .40: P.hatch(k, min(w * .5, .26), min(h * .62, .30), .02)
    elif r < .62 and w > .4: winrow(k, w * .8)
    elif r < .72:
        for q in range(4):
            with k.at(T((q - 1.5) * .06, 0, 0)): k.box(.022, h * .4, .012, .003, mat="dark", lv=1)


def railing(k, pts, h=.12, step=.24, r=.008, lv=0):
    for z in (h, h * .55): k.pipe([(x, y, q + z) for x, y, q in pts], r, (6, 3), "steel", bend=.01, lv=lv)
    for a, b in zip(pts[:-1], pts[1:]):
        a, b = Vector(a), Vector(b); n = max(1, int((b - a).length / step))
        for i in range(n + 1):
            with k.at(T(*(a + (b - a) * i / n))): k.cyl(r * 1.1, h, (6, 3), "steel", lv=lv)


def ladder(k, h, w=.11):
    """Rungs on the plane z = 0, going up local Y."""
    if not k.hi: return
    for s in (-1, 1): k.pipe([(s * w / 2, 0, .035), (s * w / 2, h, .035)], .007, (6, 3), "steel", lv=1)
    for i in range(int(h / .055)): k.pipe([(-w / 2, .03 + i * .055, .035), (w / 2, .03 + i * .055, .035)], .005, (6, 3), "steel", lv=1)


@private
def cells(k, nx, ny, px=.34, py=.38, mat="paint", every=0, h=.09):
    """Block of vertical launch cells."""
    k.box(nx * px + .10, ny * py + .10, h, .02, mat="paint2", corner=.06)
    for i in range(nx):
        for j in range(ny):
            with k.at(T((i - (nx - 1) / 2) * px, (j - (ny - 1) / 2) * py, h - .002)):
                P.hatch(k, px * .86, py * .86, .034, "team" if every and (i + j * nx) % every == 0 else mat, lv=1)
                if k.hi:
                    with k.at(T(px * .3, py * .3, .03)): k.cyl(.012, .012, 8, "yellow", lv=1)


@private
def pods(k, n, p=.24):
    """Row of escape pods, local X along the row."""
    k.box(n * p + .08, .24, .03, .008, mat="paint2", lv=1)
    for i in range(n):
        with k.at(T((i - (n - 1) / 2) * p, 0, .02)):
            k.lathe([(.095, 0), (.095, .02), (.082, .03), (.078, .012), (.062, .012), (.05, .045), (.0, .055)], (24, 8), ["paint", "steel", "dark", "dark", "paint", "yellow" if i % 3 == 1 else "paint"], lv=1)


@private
def airlock(k, mat="yellow"):
    """Docking port on z = 0."""
    k.lathe([(.27, -.02), (.27, .05), (.235, .075), (.20, .075), (.18, .02), (.0, .02)], (40, 14), ["paint2", "steel", "paint2", "dark", "paint"], lv=0)
    if k.hi:
        P.bolt_ring(k, .218, 14, .012, z=.075)
        for a in range(0, 360, 60):
            with k.at(Rz(a), T(.10, 0, .02)): k.box(.12, .02, .012, .003, mat="steel", lv=1)
        for a in (45, 135, 225, 315):
            with k.at(Rz(a), T(.33, 0, 0)): k.box(.07, .05, .05, .008, mat=mat, lv=1)
        with k.at(T(0, .36, 0)): P.lamp(k, .018)


# ================================================================== weapons
def biggun(k, r, l, n=(32, 12)):
    """Heavy barrel along +Y from y = 0: recoil sleeve, cooling jacket, tube, slotted brake."""
    with k.at(Rx(-90)):
        k.lathe([(r * 2.0, 0), (r * 2.0, l * .10), (r * 1.62, l * .125), (r * 1.62, l * .27), (r * 1.36, l * .29), (r * 1.36, l * .50), (r * 1.10, l * .52), (r * .98, l * .86)], n,
                ["paint2", "paint2", "paint", "dark", "dark", "steel", "steel"])
        k.lathe([(r * .96, l * .855), (r * 1.52, l * .87), (r * 1.52, l * .975), (r * 1.36, l), (r * .62, l), (r * .60, l * .92)], n, ["dark", "dark", "dark", "steel", "black"])
        if not k.hi: return
        for i in range(12):
            with k.at(T(0, 0, l * (.305 + .0155 * i))): k.lathe([(r * 1.5, 0), (r * 1.5, l * .007), (r * 1.3, l * .007), (r * 1.3, 0)], 28, "steel", lv=1, closed=True)
        for z in (.02, .085, .15, .25, .60, .74):
            with k.at(T(0, 0, l * z)): k.lathe([(r * (2.1 if z < .1 else 1.72 if z < .3 else 1.2), 0), (r * (2.1 if z < .1 else 1.72 if z < .3 else 1.2), l * .010), (r, l * .012), (r, 0)], 28, "steel" if z > .3 else "dark", lv=1, closed=True)
        for i in range(4):
            for a in (0, 60, 120):
                with k.at(T(0, 0, l * (.882 + .022 * i)), Rz(a)): k.box(r * 3.2, r * .62, l * .011, .002, mat="black", lv=1)
        for a, m in ((60, "copper"), (120, "dark")):
            with k.at(Rz(a)): k.pipe([(r * 1.6, 0, 0), (r * 2.15, 0, l * .03), (r * 1.78, 0, l * .14), (r * 1.62, 0, l * .30), (r * 1.62, 0, l * .49), (r * 1.05, 0, l * .53)], r * .13, (8, 3), m, lv=1)


T0 = [(.70, -1.62), (1.14, -1.28), (1.34, -.58), (1.34, .52), (.98, 1.04)]
T1 = [(.58, -1.40), (.94, -1.12), (1.10, -.54), (1.10, .24), (.72, .60)]


@private
def turret_main(k, team="team", bars=3):
    """Triple turret of a battleship, 2.7 wide, guns along +Y to y = 4.2, stands on z = 0."""
    k.lathe([(1.46, -.12), (1.46, .12), (1.38, .18), (1.24, .18), (1.24, .32), (1.17, .36), (1.17, .44)], (80, 30), ["paint2", "paint2", "paint2", "dark", "steel", "dark"])
    if k.hi:
        for i in range(20):
            with k.at(Rz(18 * i), T(1.455, 0, -.06), Ry(90)): k.box(.17, .40, .028, .008, mat="paint" if i % 4 else "yellow", lv=1)
        for i in range(60):
            with k.at(Rz(6 * i), T(1.24, 0, .19)): k.box(.028, .055, .11, .005, mat="steel", lv=1)
        P.bolt_ring(k, 1.42, 40, .014, z=.15)
    a, b = sym(T0), sym(T1)
    with k.at(T(0, 0, .36)):
        A0, A1, B = ring3(inset(ccw(a), .10), 0), ring3(a, .20), ring3(b, .84)
        k.loft([A0, A1, B], "dark" if k.hi else "paint2")
        facets(k, A0, A1, .02, seg=.8, mat="paint2", lv=1)
        facets(k, A1, B, .055, .020, 1.0, "paint", alt=.16, want=lambda n, m: n.y < .78, c=.018, detail=lambda q, w, h, i: plate_detail(q, w, h, i) if w > .5 else None)
        # roof: coloured slab with a raised spine
        k.plate(inset(ccw(b), .03), .82, .90, .022, mat=team, side="paint2")
        if k.hi:
            for t in tile_poly(inset(ccw(b), .07), .32, random.Random(5)): k.plate(inset(ccw(t), .008), .86, .90 + k.tint.uniform(.008, .022), .006, mat=team, lv=1)
        k.plate(sym([(.14, -1.30), (.22, -1.15), (.22, .10), (.14, .30)]), .88, .985, .02, mat="paint2")
        with k.at(T(0, -.75, .985)): P.vent(k, .26, .46, .03)
        with k.at(T(0, -.22, .985)): P.round_hatch(k, .12)
        with k.at(T(0, .08, .985)): P.dome(k, .055, "black", lv=1)
        for s in (-1, 1):
            with k.at(T(s * .62, -.72, .915)): P.round_hatch(k, .16)
            with k.at(T(s * .66, -.20, .915)): P.vent(k, .36, .30, .035)
            with k.at(T(s * .50, .20, .915)): P.hatch(k, .24, .18, .022, "paint")
            with k.at(T(s * .60, -1.10, .915)): k.box(.26, .16, .07, .014, mat="paint2"); k.box(.18, .165, .04, .004, mat="black", lv=1)
            with k.at(T(s * .92, -.95, .915)): P.mast(k, .46 if s > 0 else .30, .010, 1)
            # range finder arms
            with k.at(T(s * 1.36, -.72, .42)):
                k.box(.34, .52, .32, .03, .03, mat="paint"); k.box(.36, .20, .22, .01, mat="paint2", lv=1)
                with k.at(T(s * .04, .26, .16), Rx(-90)): k.cyl(.105, .05, (28, 10), "dark", c=.01); k.cyl(.078, .062, 28, "glass", c=.006, lv=1)
                with k.at(T(0, -.12, .32)): P.hatch(k, .2, .2, .018)
            # cables at the rear
            for q, m in ((0, "copper"), (.05, "dark"), (.10, "red")): k.pipe([(s * (.30 + q), -1.36, .93), (s * (.30 + q), -1.60, .84), (s * (.34 + q), -1.70, .30), (s * (.34 + q), -1.45, .06)], .017, (8, 4), m, lv=1)
            with k.at(frame((s * 1.29, .30, .36), (0, -1, 0), (s, 0, .30))): ladder(k, .44)
        with k.at(T(0, -1.60, .48), Rx(76)): P.vent(k, .52, .36, .05)
        # gun shield, bags and barrels
        k.hull([(s * x, y, z) for s in (-1, 1) for x, y, z in ((.98, .90, .05), (.98, 1.12, .10), (.90, 1.16, .34), (.72, .62, .80), (.98, .60, .05), (.74, .50, .84))], "paint2")
        for i in range(bars):
            x = (i - (bars - 1) / 2) * .56
            k.hull([(x + s * .22, y, z) for s in (-1, 1) for y, z in ((1.0, .12), (1.24, .14), (1.24, .52), (.92, .62), (.80, .50))], "paint")
            with k.at(T(x, 1.10, .34), Rx(3)):
                for q in range(4):
                    with k.at(T(0, .10 + q * .055, 0), Rx(-90)): k.lathe([(.150, 0), (.185 - q * .012, .014), (.185 - q * .012, .034), (.150, .048)], (28, 10), "dark", lv=0 if q == 1 else 1)
                biggun(k, .082, 3.05)
        for x in (-.28, .28):
            with k.at(T(x, 1.17, .30), Rx(-90)): P.lamp(k, .022)


def turret_long(k, team="team"):
    """Twin secondary turret with longer guns."""
    P.turret_heavy(k, 1.30, team)


# ================================================================== flowing shapes: smooth bodies and thin swept wings
def _spline(rows, y):
    """Smooth monotone interpolation between rows (first value falling), no overshoot."""
    if y >= rows[0][0]: return rows[0][1:]
    if y <= rows[-1][0]: return rows[-1][1:]
    i = next(i for i in range(len(rows) - 1) if rows[i][0] >= y >= rows[i + 1][0]); a, b = rows[i], rows[i + 1]; h = b[0] - a[0]; t = (y - a[0]) / h; out = []

    def slope(j, q):
        if j == 0 or j == len(rows) - 1:
            u, v = (rows[0], rows[1]) if j == 0 else (rows[-2], rows[-1]); return (v[q] - u[q]) / (v[0] - u[0])
        d0 = (rows[j][q] - rows[j - 1][q]) / (rows[j][0] - rows[j - 1][0]); d1 = (rows[j + 1][q] - rows[j][q]) / (rows[j + 1][0] - rows[j][0])
        return 0.0 if d0 * d1 <= 0 else 2 * d0 * d1 / (d0 + d1)
    for q in range(1, len(a)):
        m0, m1 = slope(i, q) * h, slope(i + 1, q) * h; out.append((2 * t ** 3 - 3 * t * t + 1) * a[q] + (t ** 3 - 2 * t * t + t) * m0 + (3 * t * t - 2 * t ** 3) * b[q] + (t ** 3 - t * t) * m1)
    return tuple(out)


class Flow:
    """Smooth body along Y from rows (y, half width, top z, chine z, bottom z, roundness above, below): 2 = ellipse, less = sharp chine, more = boxy.
    Surface u: 0 top centre, .5 chine, 1 bottom centre (right side)."""
    def __init__(self, rows): self.rows = rows; self.y0, self.y1 = rows[0][0], rows[-1][0]

    def pt(self, u, y):
        w, zt, zc, zb, kt, kb = _spline(self.rows, y); a = math.pi * min(1, max(0, u)); s, c = math.sin(a), math.cos(a); e = 2 / (kt if c >= 0 else kb)
        return Vector((w * s ** e, y, zc + ((zt - zc) if c >= 0 else (zb - zc)) * abs(c) ** e))

    def S(self, u, y):
        e = .004; yy = min(self.y0 - .003, max(self.y1 + .003, y)); a = self.pt(max(0, u - e), yy); b = self.pt(min(1, u + e), yy); c = self.pt(u, min(self.y0, yy + .01)); d = self.pt(u, max(self.y1, yy - .01)); n = (b - a).cross(c - d)
        n = n.normalized() if n.length > 1e-12 else Vector((0, 0, 1 if u < .5 else -1)); q = self.pt(u, y); w, zt, zc, zb, *_ = _spline(self.rows, yy)
        if n.dot(Vector((q.x + 1e-4, 0, q.z - (zt + zb) / 2))) < 0: n = -n
        return q, n

    def on(self, u, y, h=0.0, x_axis=(0, 1, 0)): p, n = self.S(u, y); return frame(p + n * h, x_axis, n)

    def body(self, k, mat="dark", nu=(20, 9), ny=(.06, .25), grow=.006, lv=0):
        """Whole ring; the game mesh is `grow` larger so that it lies on the panels."""
        m = nu[0 if k.hi else 1]; L = self.y0 - self.y1; n = max(2, round(L / ny[0 if k.hi else 1])); g = 0 if k.hi else grow; S = []
        ys = sorted({round(self.y0 - L * i / n, 5) for i in range(n + 1)} | {r[0] for r in self.rows}, reverse=True); ys = [y for i, y in enumerate(ys) if i in (0, len(ys) - 1) or ys[i - 1] - y > L / n * .35]
        for y in ys:
            r = []
            for i in range(m + 1):
                q, nr = self.S(i / m, y); q = q + nr * g; r.append((0.0 if i in (0, m) else max(q.x, 0), y, q.z))
            S.append(r + [(-x, y, z) for x, y, z in r[-2:0:-1]])
        k.loft(S, mat, lv)


class Foil:
    """Thin wing across X from rows (x, leading y, trailing y, z, thickness), x falling or rising; surface v: 0 leading, 1 trailing edge."""
    def __init__(self, rows): self.rows = sorted(rows, reverse=True); self.x1, self.x0 = self.rows[0][0], self.rows[-1][0]

    def pt(self, x, c, side=1):
        l, t, z, th = _spline(self.rows, x); c = min(1, max(0, c)); return Vector((x, l + (t - l) * c, z + side * (th / 2 * (c ** .55 * (1 - c) ** .85 * 1.86) + .006 * min(1, c * 12))))

    def side(self, side):
        def S(x, c):
            e = .01; a, b = self.pt(x - e, c, side), self.pt(x + e, c, side); f, g = self.pt(x, max(.004, c - e), side), self.pt(x, min(1, c + e), side); n = (b - a).cross(g - f)
            n = n.normalized(); return self.pt(x, c, side), (n if n.z * side > 0 else -n)
        return S

    def on(self, x, c, h=0.0, side=1, x_axis=(0, 1, 0)): p, n = self.side(side)(x, c); return frame(p + n * h, x_axis, n)

    def body(self, k, mat="paint2", nc=(18, 6), nx=(.08, .3), grow=.005):
        m = nc[0 if k.hi else 1]; g = 0 if k.hi else grow; L = self.x1 - self.x0; n = max(1, round(L / nx[0 if k.hi else 1])); cs = [(i / m) ** 1.35 for i in range(m + 1)]
        xs = sorted({round(self.x0 + L * i / n, 5) for i in range(n + 1)} | {r[0] for r in self.rows}); xs = [x for i, x in enumerate(xs) if i in (0, len(xs) - 1) or x - xs[i - 1] > L / n * .35]
        up = lambda x, c, s: tuple(self.pt(x, c, s) + Vector((0, 0, s * g * (1 if 0 < c < 1 else .3))))
        k.loft([[up(x, c, 1) for c in cs] + [up(x, c, -1) for c in cs[-1:0:-1]] for x in xs], mat)


def sheet(k, S, u0, u1, v0, v1, target=.3, mats=("paint",), h=(.005, .010), gap=.005, aspect=3.2, lv=1, step=.05, skew=0.0, c=.003):
    """Flush panels on a surface S(u, v) between two pairs of parameters; hairline joints, curved with the surface."""
    if not k.hi and lv == 1: return
    p = lambda a, b: S(u0 + (u1 - u0) * a, v0 + (v1 - v0) * b)[0]; W = sum((p((i + 1) / 6, .5) - p(i / 6, .5)).length for i in range(6)); L = sum((p(.5, (i + 1) / 6) - p(.5, i / 6)).length for i in range(6))
    with k.own():
        for a0, b0, a1, b1 in tsplit(W, L, target, k.rng, aspect):
            U = lambda a: u0 + (u1 - u0) * a / W; Q = lambda b: v0 + (v1 - v0) * b / L
            k.skin(S, U(a0 + gap), U(a1 - gap), Q(b0 + gap), Q(b1 - gap), k.rng.uniform(*h), base=-.012, c=c, nu=max(1, round((a1 - a0) / step)), nv=max(1, round((b1 - b0) / step)), mat=k.rng.choice(mats), lv=lv, skew=skew)


@private
def slabs(k, A, B, n, t=.09, gap=.05, mats=("paint",), tile=.35, alt=.14, detail=None):
    """n thick armour plates side by side on the quad A[0] A[1] (bottom edge) B[0] B[1] (top edge), clad with thin ones."""
    a0, a1, b0, b1 = (Vector(q) for q in (*A, *B)); nr = (a1 - a0).cross(b0 - a0).normalized(); f = lambda s, r: a0.lerp(a1, s).lerp(b0.lerp(b1, s), r)
    w, h = (a1 - a0).length, (b0 - a0).length
    for i in range(n):
        s0, s1 = i / n + gap / 2 / w, (i + 1) / n - gap / 2 / w; m = mats[i % len(mats)]; c = min(.035, t * .4)
        sq = lambda o, x: [f(s0 + x / w, x / h) + nr * o, f(s1 - x / w, x / h) + nr * o, f(s1 - x / w, 1 - x / h) + nr * o, f(s0 + x / w, 1 - x / h) + nr * o]
        k.loft([sq(-.03, 0), sq(t - c, 0), sq(t, c)], m)
        if k.hi:
            pw = (s1 - s0) * w - 2 * c - .05; ph = h - 2 * c - .05
            for x0, y0, x1, y1 in tsplit(pw, ph, tile, random.Random(i * 13 + int(w * 100)), 2.6):
                g = .008; q = [(x0 + g, y0 + g), (x1 - g, y0 + g), (x1 - g, y1 - g), (x0 + g, y1 - g)]; z = t + k.tint.uniform(.006, .020); P3 = lambda x, y, o: f(s0 + (c + .025 + x) / w, (c + .025 + y) / h) + nr * o
                k.loft([[P3(x, y, t - .04) for x, y in q], [P3(x, y, z - .006) for x, y in q], [P3(x + (.006 if x < (x0 + x1) / 2 else -.006), y + (.006 if y < (y0 + y1) / 2 else -.006), z) for x, y in q]], ("paint2" if m != "paint2" else "paint") if k.tint.random() < alt else m, lv=1)
            for x in (s0 + (c + .01) / w, s1 - (c + .01) / w):
                for r in (.05, .35, .65, .95):
                    with k.at(frame(f(x, r) + nr * (t - .015), a1 - a0, nr)): k.cyl(.016, .024, 8, "steel", c=.005, lv=1)
        if detail:
            with k.at(frame(f((s0 + s1) / 2, .5) + nr * (t + .012), a1 - a0, nr)): detail(k, i)


# ================================================================== engines
@private
def engine(k, n=26):
    """Main engine, nominal radius 1: axis along -Y, mounting plane y = 0, lip at y = -1.9.  Place copies with a scale."""
    with k.at(Rx(90)):
        k.lathe([(1.20, -.10), (1.26, .02), (1.26, .16), (1.14, .20), (1.14, .62), (1.05, .74), (.97, .82), (.99, .96), (1.03, 1.30), (1.02, 1.82), (.99, 1.90),
                 (.93, 1.90), (.90, 1.70), (.80, 1.10), (.60, .62), (.56, .52), (.14, .52)], (88, 36),
                ["paint2", "paint2", "steel", "paint2", "dark", "dark", "dark", "nozzle", "nozzle", "nozzle", "nozzle", "nozzle", "nozzle", "glow", "glow", "glow"])
        k.lathe([(.27, .46), (.25, .80), (.16, 1.12), (.04, 1.36)], (40, 14), "nozzle")
        for i in range(n):                                     # outer petals with ribs
            a = 360 / n; w = 2 * math.pi * 1.03 / n
            with k.at(Rz(i * a), T(1.0, 0, .98), Ry(1.0)):
                k.box(.045, w * .84, .86, .010, mat="nozzle", lv=0 if i % 1 == 0 else 1)
                with k.at(T(.022, 0, .04)): k.box(.036, w * .24, .52, .006, mat="dark", lv=1)
                with k.at(T(.02, 0, .70)): k.box(.03, w * .6, .06, .005, mat="steel", lv=1)
        for i in range(12):                                    # casing armour
            with k.at(Rz(i * 30 + 15), T(1.125, 0, .24)): k.box(.075, 2 * math.pi * 1.13 / 12 * .86, .36, .016, mat="team" if i % 3 == 0 else "paint", lv=0)
        if not k.hi: return
        for i in range(12):
            with k.at(Rz(i * 30 + 15), T(1.20, 0, .42), Ry(90)):
                (P.vent(k, .20, .30, .02, lv=1) if i % 3 == 1 else P.hatch(k, .20, .26, .016, "team" if i % 3 == 0 else "paint"))
        for rr, z in ((.62, .70), (.72, .92), (.80, 1.16), (.87, 1.50)):
            k.lathe([(rr, z), (rr + .05, z), (rr + .05, z + .035), (rr, z + .035)], 72, "steel", lv=1, closed=True)
        for i in range(16):
            with k.at(Rz(i * 22.5), T(.43, 0, .56)): k.box(.30, .022, .16, .004, mat="dark", lv=1)
            with k.at(Rz(i * 22.5 + 11), T(.40, 0, .53)): k.cyl(.035, .05, 10, "steel", c=.008, lv=1)
        for i in range(44): 
            with k.at(Rz(i * 360 / 44), T(1.265, 0, .09), Ry(90)): k.cyl(.016, .016, 6, "dark", c=.003, lv=1)
        for z in (.66, .20): k.lathe([(1.18, z), (1.18, z + .04), (1.08, z + .05), (1.08, z)], 72, "steel", lv=1, closed=True)
        for a in range(0, 360, 30):                            # actuators and fuel lines
            with k.at(Rz(a)):
                k.pipe([(1.16, 0, .18), (1.24, 0, .26), (1.24, 0, .60), (1.09, 0, .80), (1.05, 0, 1.0)], .026, (10, 4), ("copper", "dark", "steel")[a // 30 % 3], lv=1, collars=True)
            with k.at(Rz(a + 9)): k.pipe([(1.12, 0, .64), (1.09, 0, .94), (1.075, 0, 1.24)], .018, (8, 4), "steel", lv=1)


# ================================================================== superstructure
@private
def tier(k, poly, z0, z1, target=.35, mat="paint", alt="paint2", rail=True, detail=.6, angle=0.0, side="paint", rows=1, dets=plate_detail, top=.0, th=(.02, .035)):
    """One storey of a citadel: clad walls that lean in by `top`, coaming, tiled deck with a railing."""
    p = ccw(poly); q = inset(p, top) if top else p; h = z1 - z0
    A, B = ring3(p, z0), ring3(q, z1 - .07)
    k.loft([A, B], "dark" if k.hi else "paint2")
    facets(k, A, B, .04, .018, .95, side, .22, rows=rows, detail=dets)
    k.plate(inset(q, -.05), z1 - .08, z1, .02, .02, mat="paint2")
    deck(k, inset(q, .02), z1, target, mat, alt, .25, detail=detail, th=th, angle=angle)
    if rail:
        r = inset(q, -.02); railing(k, [(x, y, z1) for x, y in r + r[:1]], .13)


@private
def bridge(k, poly, z0, h, team=True, top=.90, rows=2, win=.06):
    """Command bridge: sloped clad block, bands of large windows, overhanging roof with a coloured slab."""
    p = ccw(poly); c = centre(p); up = [(c[0] + (x - c[0]) * top, c[1] + (y - c[1]) * top) for x, y in p]; bh = win * 2.1 * rows; zb = z0 + h - .16 - bh
    A, B = ring3(p, z0), ring3(up, zb)
    k.loft([A, B], "dark" if k.hi else "paint2"); facets(k, A, B, .04, .016, .7, "paint", .15, detail=plate_detail)
    k.plate(inset(up, .03), zb - .02, zb + bh + .01, 0, mat="black", side="black")
    n = len(up)
    for i in range(n):
        a, b = Vector((*up[i - 1], zb)), Vector((*up[i], zb)); d = b - a
        nr = Vector((d.y, -d.x, 0)).normalized()
        with k.at(T(*(b - nr * .03 - d.normalized() * .02)), Rz(math.degrees(math.atan2(d.y, d.x)))): k.box(.05, .05, bh, .008, mat="paint2", lv=0)
        if d.length < .12: continue
        for r in range(rows):
            with k.at(frame((a + b) / 2 - nr * .032 + Vector((0, 0, bh * (r + .5) / rows)), d, nr)): P.windows(k, max(1, int((d.length - .06) / (win * 1.4))), win, win * 1.25, win * .4, .86, "black")
        if rows > 1:
            with k.at(frame((a + b) / 2 - nr * .03 + Vector((0, 0, bh * .5)), d, nr)): k.box(d.length, .02, .035, .004, mat="paint2", lv=1)
    zt = z0 + h
    k.plate(inset(up, -.07), zb + bh - .005, zt - .05, .03, .03, mat="paint2"); k.plate(inset(up, .02), zt - .06, zt, .025, mat="team" if team else "paint", side="paint2")
    if k.hi:
        for t in tile_poly(inset(ccw(up), .07), .16, random.Random(3)): k.plate(inset(ccw(t), .008), zt - .045, zt + k.tint.uniform(.006, .02), .005, mat="team" if team else "paint", lv=1)
    return zt


@private
def director(k, r=.30):
    """Fire control director: turning drum with a wide range finder and a small dish."""
    k.lathe([(r * 1.15, 0), (r * 1.15, .06), (r, .09), (r, .30), (r * .8, .38)], (40, 14), ["paint2", "steel", "paint", "paint"])
    with k.at(T(0, 0, .18)): k.box(r * 3.6, .16, .15, .025, .02, mat="paint")
    for s in (-1, 1):
        with k.at(T(s * r * 1.62, .08, .255), Rx(-90)): k.cyl(.055, .03, (20, 8), "dark"); k.cyl(.042, .036, 20, "glass", lv=1)
    with k.at(T(0, 0, .36)): P.dish(k, r * .75)
    if k.hi:
        P.bolt_ring(k, r * 1.08, 14, .012, z=.06)
        for a in range(0, 360, 45):
            with k.at(Rz(a + 22), T(r, 0, .19), Ry(90)): k.box(.12, .12, .014, .004, mat="paint2", lv=1)


def bigmast(k, h=1.6):
    """Lattice mast with yards, small radar and lamps."""
    truss(k, (0, 0, 0), (0, 0, h * .62), .17, .014, 5, "steel", "dark")
    with k.at(T(0, 0, h * .62)): k.box(.30, .30, .04, .01, mat="paint2"); k.cyl(.03, h * .38, (10, 5), "steel", r2=.012)
    for z, w in ((.30, .95), (.50, .70)):
        with k.at(T(0, 0, h * z)): k.box(w, .035, .035, .006, mat="steel", c_lo=False)
        for s in (-1, 1):
            with k.at(T(s * w * .48, 0, h * z)): k.cyl(.014, .20, 8, "dark", lv=1); k.cyl(.026, .03, 10, "red", lv=1)
            with k.at(T(s * w * .30, 0, h * z + .02)): P.dome(k, .045, "paint", lv=1)
    with k.at(T(0, .02, h * .66)): P.radar_bar(k, .52)
    with k.at(T(0, 0, h)): P.lamp(k, .02, "light")


@private
def stack(k, r=.30, h=.7, n=6):
    """Heat exhaust with louvred collar and glowing throat."""
    k.lathe([(r * 1.3, 0), (r * 1.3, h * .16), (r * 1.05, h * .26), (r * 1.05, h * .70), (r * 1.18, h * .80), (r * 1.18, h), (r * .98, h), (r * .90, h * .6), (r * .1, h * .6)], (44, 14),
            ["paint2", "paint2", "dark", "steel", "paint2", "steel", "black", "black"])
    if k.hi:
        for i in range(24):
            with k.at(Rz(15 * i), T(r * 1.05, 0, h * .30)): k.box(.03, .035, h * .38, .004, mat="steel" if i % 4 else "copper", lv=1)
        for i in range(5):
            with k.at(T(0, (i - 2) * r * .36, h * .82)): k.box(2 * math.sqrt(max(.01, (r * .96) ** 2 - ((i - 2) * r * .36) ** 2)), .025, .05, .004, mat="dark", lv=1)


# ================================================================== build: parts -> atlas -> ship
def kits(mod, mode, only_=None):
    k = CKit(mode, 1, .2 if mode == "lo" else None); k.rim_lo = .05; k.tile_bevel = False
    for name, fn in mod.PARTS.items():
        if only_ and name not in only_: continue
        k.group(name); k.rng = random.Random(zlib.crc32(name.encode()))
        if mode == "lo": k.fine = getattr(mod, "FINES", {}).get(name, getattr(mod, "FINE", .2))
        fn(k); assert len(k.stack) == 1, name
    return k


class Lo:
    """Triangulated game mesh of one part; half: only what lies right of x = 0, the mirrored copy gives the rest."""
    def __init__(self, b, half=False):
        me = bpy.data.meshes.new("p"); me.from_pydata([tuple(p) for p in b.v], [], b.f); me.polygons.foreach_set("material_index", b.m)
        bm = bmesh.new(); bm.from_mesh(me)
        bmesh.ops.triangulate(bm, faces=bm.faces[:]); bmesh.ops.dissolve_degenerate(bm, edges=bm.edges[:], dist=1e-5)
        if half: bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], dist=1e-5, plane_co=(0, 0, 0), plane_no=(1, 0, 0), clear_inner=True)
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
        bm.verts.index_update()
        self.v = np.array([q.co[:] for q in bm.verts], np.float64); self.f = np.array([[q.index for q in f.verts] for f in bm.faces], np.int64); self.team = np.array([f.material_index == hs.M["team"] for f in bm.faces], np.float64); self.pale = np.array([f.material_index == hs.M["paint"] for f in bm.faces], np.float64)
        bm.free(); bpy.data.meshes.remove(me)
        # closed pieces
        n = len(self.v); lab = np.arange(n)
        while True:
            m = lab[self.f].min(1); new = lab.copy(); np.minimum.at(new, self.f.ravel(), np.repeat(m, 3)); new = new[new]
            if (new == lab).all(): break
            lab = new
        self.piece = np.unique(lab[self.f[:, 0]], return_inverse=True)[1]


def cull_part(v, f, ids, minimum, most, share=False):
    from mathutils.bvhtree import BVHTree
    bvh = BVHTree.FromPolygons([tuple(p) for p in v], [tuple(int(i) for i in t) for t in f]); dirs = []
    for i in range(40):
        z = 1 - (i + .5) / 40; a = i * 2.399963; r = math.sqrt(1 - z * z); dirs.append((r * math.cos(a), r * math.sin(a), z))
    D = np.array(dirs); A, B, C = (v[f[:, i]] for i in range(3)); N = np.cross(B - A, C - A); ln = np.linalg.norm(N, axis=1); ok = np.zeros(len(ids), bool)
    N = N / np.maximum(ln, 1e-12)[:, None]; e = np.maximum(np.maximum(np.linalg.norm(A - B, axis=1), np.linalg.norm(B - C, axis=1)), np.linalg.norm(C - A, axis=1))
    order = {m: sorted(((i, j) for i in range(m) for j in range(m - i)), key=lambda q: (q[0] * 7 + q[1] * 13) % 11) for m in range(1, most + 1)}
    above = [np.array((math.cos(math.radians(e)) * math.cos(a), math.cos(math.radians(e)) * math.sin(a), math.sin(math.radians(e)))) for e, a in ((38, 0), (62, .5), (38, 1.05), (62, 1.6), (38, 2.1), (62, 2.6), (38, 3.15), (62, 3.7), (38, 4.2), (62, 4.7), (38, 5.25), (62, 5.8))]
    part = np.zeros(len(ids), np.float32)
    for x, i in enumerate(ids):
        if ln[i] < 1e-10: continue
        n = N[i]; t = np.cross(n, (1, 0, 0) if abs(n[0]) < .7 else (0, 1, 0)); t /= np.linalg.norm(t); b = np.cross(n, t); rays = [tuple(q) for q in D @ np.array((t, b, n))]
        m = max(minimum, min(most, int(e[i] / .09) + 2)); a, u, w = A[i] + n * .0008, B[i] - A[i], C[i] - A[i]
        for c, (p, q) in enumerate(order[m]):
            o = tuple(a + u * ((p + .33) / m) + w * ((q + .33) / m))
            if any(bvh.ray_cast(o, d, 90)[0] is None for d in (rays if c < 4 else rays[c % 3::3])): ok[x] = True; break
        if share and ok[x]:                                   # share of the face that a camera 38 to 62 degrees above the horizon gets to see
            ds = [tuple(d) for d in above if d @ n > .12]; m = max(1, min(6, int(e[i] / .15) + 1)); hit = 0
            for p, q in order[m]:
                o = tuple(a + u * ((p + .33) / m) + w * ((q + .33) / m)); hit += any(bvh.ray_cast(o, d, 90)[0] is None for d in ds)
            part[x] = hit / len(order[m])
    return (ok, part) if share else ok


def cull(v, f, minimum=2, most=26, jobs=6, share=False):
    """Boolean per triangle: seen from open space.  Large faces get many samples, of those often only a sliver is visible.  Shared between several Blenders."""
    import subprocess, tempfile
    d = tempfile.mkdtemp(); np.savez(os.path.join(d, "in.npz"), v=v, f=f, m=(minimum, most, jobs, share)); me = os.path.abspath(__file__)
    ps = [subprocess.Popen([bpy.app.binary_path, "--background", "--factory-startup", "--python-exit-code", "1", "--python", me, "--", "cull", d, str(i)], stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL) for i in range(jobs)]
    ok = np.zeros((2, len(f)), np.float32)
    for i, p in enumerate(ps): assert p.wait() == 0; ok[:, i::jobs] = np.load(os.path.join(d, "%d.npy" % i))
    for q in os.listdir(d): os.remove(os.path.join(d, q))
    os.rmdir(d)
    return (ok[0] > 0, ok[1]) if share else ok[0] > 0


class Ship:
    """All copies as arrays; key = index of the triangle in the list of all part triangles."""
    def __init__(self, lay, lo, base):
        V, F, K, X, I, o = [], [], [], [], [], 0; self.rot = []; self.lay = lay
        for i, (p, m) in enumerate(lay):
            q = lo[p]; a = np.array(m); flip = m.determinant() < 0
            V.append(q.v @ a[:3, :3].T + a[:3, 3]); F.append((q.f[:, ::-1] if flip else q.f) + o); o += len(q.v); K.append(base[p] + np.arange(len(q.f))); X.append(np.full(len(q.f), flip))
            I.append(np.full(len(q.f), i)); self.rot.append(a[:3, :3] / abs(np.linalg.det(a[:3, :3])) ** (1 / 3))
        self.v, self.f, self.key, self.flip, self.inst = (np.concatenate(x) for x in (V, F, K, X, I)); self.rot = np.array(self.rot)


def mesh_from(name, v, f, uv, nrm=None):
    """Mesh with UVs (n, 3, 2); edges that are UV seams and bent are hard, as in bake.unwrap."""
    ids, inv = np.unique(f, return_inverse=True); f = inv.reshape(-1, 3)
    me = bpy.data.meshes.new(name); me.from_pydata([tuple(p) for p in v[ids]], [], [tuple(int(i) for i in t) for t in f])
    me.uv_layers.new(name="UVMap").data.foreach_set("uv", np.asarray(uv, np.float32).ravel())
    bm = bmesh.new(); bm.from_mesh(me); u = bm.loops.layers.uv.active
    for e in bm.edges:
        sm = len(e.link_loops) == 2
        if sm:
            a, r = e.link_loops
            if ((a[u].uv - r.link_loop_next[u].uv).length > 1e-6 or (a.link_loop_next[u].uv - r[u].uv).length > 1e-6) and e.calc_face_angle(0) > math.radians(20): sm = False
        e.smooth = sm
    for q in bm.faces: q.smooth = True
    bm.to_mesh(me); bm.free()
    if nrm is not None: me.normals_split_custom_set([tuple(x) for x in np.asarray(nrm).reshape(-1, 3)])
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    return o


def unwrap(o, weight, margin):
    """bake.unwrap, but texels go where the camera of the game looks: islands are scaled by the weight of their faces."""
    vl = bpy.context.view_layer; vl.update()
    for x in [q for q in vl.objects if q]: x.select_set(False)
    o.select_set(True); vl.objects.active = o; me = o.data; me.uv_layers.new(name="UVMap")
    me.attributes.new("w", "FLOAT", "FACE").data.foreach_set("value", np.asarray(weight, np.float32))
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(52), island_margin=0, area_weight=.3, correct_aspect=True, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    bm = bmesh.new(); bm.from_mesh(me); uv = bm.loops.layers.uv.active; wl = bm.faces.layers.float["w"]; bm.faces.ensure_lookup_table(); seen = [False] * len(bm.faces); n = 0
    seam = lambda a, r: (a[uv].uv - r.link_loop_next[uv].uv).length > 1e-6 or (a.link_loop_next[uv].uv - r[uv].uv).length > 1e-6
    for f0 in bm.faces:
        if seen[f0.index]: continue
        st, comp = [f0], []; seen[f0.index] = True; n += 1
        while st:
            f = st.pop(); comp.append(f)
            for l in f.loops:
                r = l.link_loop_radial_next; g = r.face
                if g is not f and not seen[g.index] and not seam(l, r): seen[g.index] = True; st.append(g)
        A = [max(f.calc_area(), 1e-9) for f in comp]; s = sum(f[wl] * a for f, a in zip(comp, A)) / sum(A)
        c = sum((l[uv].uv for f in comp for l in f.loops), Vector((0, 0))) / sum(len(f.loops) for f in comp)
        for f in comp:
            for l in f.loops: l[uv].uv = c + (l[uv].uv - c) * s
    for e in bm.edges:                                        # hard edges exactly at seams that are real edges
        sm = len(e.link_loops) == 2
        if sm and seam(*e.link_loops) and e.calc_face_angle(0) > math.radians(20): sm = False
        e.smooth = sm
    for f in bm.faces: f.smooth = True
    bm.to_mesh(me); bm.free()
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=True, scale=True, margin_method="FRACTION", margin=margin, shape_method="CONCAVE")
    bpy.ops.object.mode_set(mode="OBJECT"); print("   uv islands", n, flush=True)


class Far:
    """Reduced meshes: every closed piece of every copy gets triangles by its visible area and is reduced on its own, once for all copies."""
    def __init__(self, ship, lo, base, AU, vis, teamw=1.0, palew=1.0):
        self.ship, self.lo, self.base, self.AU = ship, lo, base, AU; self.cache = {}; self.jobs = []
        a, b, c = (ship.v[ship.f[:, i]] for i in range(3)); area = np.linalg.norm(np.cross(b - a, c - a), axis=1) / 2 * vis; o = 0
        top = ship.v[:, 2].max()
        for i, (p, m) in enumerate(ship.lay):
            q = lo[p]; n = len(q.f); s = np.bincount(q.piece, area[o:o + n]); cnt = np.bincount(q.piece); tm = np.bincount(q.piece, q.team); pa = np.bincount(q.piece, q.pale); hi = np.full(len(s), -1e9); np.maximum.at(hi, q.piece, a[o:o + n, 2]); o += n
            for j in np.nonzero(s > 0)[0]: self.jobs.append((i, p, int(j), float(s[j]) * (1 + max(0, hi[j] / top)) * (teamw if tm[j] > .4 * cnt[j] else palew if pa[j] > .4 * cnt[j] else 1), int(cnt[j])))
        self.total = sum(q[3] for q in self.jobs); self.tmp = bpy.data.objects.new("tmp", bpy.data.meshes.new("t")); bpy.context.scene.collection.objects.link(self.tmp)
        self.md = self.tmp.modifiers.new("d", "DECIMATE"); self.md.use_collapse_triangulate = True

    def reduced(self, p, j, want):
        q = self.lo[p]
        if (p, j) not in self.cache:
            k = np.nonzero(q.piece == j)[0]; ids, inv = np.unique(q.f[k], return_inverse=True); self.cache[p, j] = (q.v[ids], inv.reshape(-1, 3), self.AU[self.base[p] + k])
        v, f, uv = self.cache[p, j]
        if len(f) <= want: return v, f, uv
        if (p, j, want) not in self.cache:
            me = bpy.data.meshes.new("p"); me.from_pydata([tuple(x) for x in v], [], [tuple(int(i) for i in t) for t in f]); me.uv_layers.new(name="UVMap").data.foreach_set("uv", np.asarray(uv, np.float32).ravel())
            self.tmp.data = me; self.md.ratio = want / len(f); dg = bpy.context.evaluated_depsgraph_get(); dg.update(); ev = self.tmp.evaluated_get(dg); r = ev.to_mesh()
            a = np.empty(len(r.vertices) * 3, np.float64); r.vertices.foreach_get("co", a); t = np.empty(len(r.polygons) * 3, np.int64); r.loops.foreach_get("vertex_index", t); u = np.empty(len(r.polygons) * 6, np.float32); r.uv_layers[0].data.foreach_get("uv", u)
            ev.to_mesh_clear(); self.cache[p, j, want] = (a.reshape(-1, 3), t.reshape(-1, 3), u.reshape(-1, 3, 2))
        return self.cache[p, j, want]

    def lod(self, name, target, sharp=50, floor=6, least=30):
        big = .004 * self.total; round_min = 44 if target > 4000 else least; k = target / sum(q[3] ** .6 for q in self.jobs) * 1.2; best = None; lo, hi = 0.0, None
        for _ in range(8):
            V, F, U, o = [], [], [], 0
            for i, p, j, a, n in self.jobs:
                want = k * a ** .6
                if a > big and n > 120: want = max(want, round_min)
                if want < floor: continue
                want = max(12, int(round(want / 2) * 2)); want = want if want < 60 else int(round(want / 10) * 10)
                v, f, u = self.reduced(p, j, want); m = np.array(self.ship.lay[i][1]); flip = np.linalg.det(m[:3, :3]) < 0
                V.append(v @ m[:3, :3].T + m[:3, 3]); F.append((f[:, ::-1] if flip else f) + o); U.append(u[:, ::-1] if flip else u); o += len(v)
            V, F, U = np.concatenate(V), np.concatenate(F), np.concatenate(U); s = cull(V, F, 2, 14); n = int(s.sum())
            if n <= target:
                best = (V, F[s], U[s]); lo = k
                if n > .94 * target: break
            else: hi = k
            k = (lo + hi) / 2 if hi else k * min(2.0, target / max(n, 1) * 1.08)
        assert best, "%s: no reduction fits %d" % (name, target)
        # faces that were merged across islands or over hidden parts would show streaks: they take the colour of one point
        V, F, U = best; U = U.copy(); wl = np.max([np.linalg.norm(V[F[:, i]] - V[F[:, i - 1]], axis=1) for i in range(3)], 0); ul = np.max([np.linalg.norm(U[:, i] - U[:, i - 1], axis=1) for i in range(3)], 0)
        q = ul / np.maximum(wl, 1e-6); bad = q > 4.0 * np.median(q); U[bad] = U[bad][:, :1] * .84 + U[bad][:, 1:2] * .08 + U[bad][:, 2:] * .08 + np.array(((0, 0), (1e-4, 0), (0, 1e-4)), np.float32); best = (V, F, U)
        o = mesh_from(name, *best); o.data.shade_smooth(); o.data.set_sharp_from_angle(angle=math.radians(sharp))
        return o


def lit_materials(white=0.0, glow=2.5):
    """Diffuse surfaces lit by the lamps, windows and tubes of the ship itself; result is added to the emission map."""
    pbrmats.make("base")
    for name in hs.MATS:
        nt = bpy.data.materials["hp_" + name].node_tree; e = [q for q in nt.nodes if q.type == "EMISSION"][0]; out = [q for q in nt.nodes if q.type == "OUTPUT_MATERIAL"][0]
        if name in pbrmats.EMIT:
            for l in list(e.inputs[0].links): nt.links.remove(l)
            c = pbrmats.EMIT[name]; g = max(c); e.inputs[0].default_value = (*(x + (g - x) * white for x in c), 1); e.inputs[1].default_value = {"window": 2.0, "glow": glow}.get(name, 9.0)
        else:
            d = nt.nodes.new("ShaderNodeBsdfDiffuse")
            if e.inputs[0].links: nt.links.new(e.inputs[0].links[0].from_socket, d.inputs[0])
            nt.links.new(d.outputs[0], out.inputs[0])


def bake_parts(mod, hi, lo, ref, size, samples, B, extrude):
    """Like bake.bake, but every part is seen among all the copies that surround it."""
    sc = bpy.context.scene; S.gpu(); sc.cycles.samples = samples; sc.cycles.use_denoising = False; sc.render.use_persistent_data = True
    tgt = bpy.data.materials.new("bake_target"); tgt.use_nodes = True
    node = tgt.node_tree.nodes.new("ShaderNodeTexImage"); tgt.node_tree.nodes.active = node; node.select = True
    for o in lo.values(): o.data.materials.clear(); o.data.materials.append(tgt); o.hide_render = True; o.data.polygons.foreach_set("material_index", [0] * len(o.data.polygons))
    stage = []
    for i, (p, m) in enumerate(mod.LAYOUT):
        if p in getattr(mod, "HALF", ()) and m.determinant() < 0: stage.append(None); continue          # the detailed mesh of a half part is whole
        c = bpy.data.objects.new("s%d" % i, hi[p].data); c.matrix_world = m; sc.collection.objects.link(c); stage.append(c)
    for o in hi.values(): bpy.data.objects.remove(o)
    b = sc.render.bake
    b.use_selected_to_active = True; b.use_cage = True; b.cage_object = None; b.cage_extrusion = extrude; b.max_ray_distance = 0
    b.margin = 0; b.use_clear = False; b.normal_space = "TANGENT"; b.normal_r, b.normal_g, b.normal_b = "POS_X", "POS_Y", "POS_Z"
    vl = bpy.context.view_layer; data = {}; LIT = getattr(mod, "LIT", ())
    for mode in ("base", "orm", "smooth", "emit", "normal") + (("lit",) if LIT else ()):
        t0 = time.time()
        im = bpy.data.images.new("bk_" + mode, size, size, alpha=True, float_buffer=True); im.colorspace_settings.name = "Non-Color"
        im.pixels.foreach_set(np.zeros(size * size * 4, np.float32)); node.image = im
        if mode == "lit": lit_materials(*getattr(mod, "LITW", (0.0, 2.5))); sc.cycles.samples = getattr(mod, "LITS", 160); sc.cycles.sample_clamp_indirect = 4
        else: pbrmats.make(mode, heat=getattr(mod, "HEAT", None), soot=getattr(mod, "SOOT", None), ao_dist=getattr(mod, "AO_DIST", 1.4), wear=getattr(mod, "WEAR", 1.0))
        for g, o in lo.items():
            names = g.split(",")
            if mode == "lit" and not set(names) & set(LIT): continue
            for x in [q for q in vl.objects if q]: x.select_set(False)
            for p in names: stage[ref[p]].select_set(True)
            o.hide_render = False; o.select_set(True); vl.objects.active = o
            if mode == "lit": bpy.ops.object.bake(type="DIFFUSE", pass_filter={"DIRECT", "INDIRECT", "COLOR"})
            else: bpy.ops.object.bake(type="NORMAL" if mode == "normal" else "EMIT")
            o.hide_render = True
        a = np.empty(size * size * 4, np.float32); im.pixels.foreach_get(a); a = a.reshape(size, size, 4)
        if mode == "base": data["cov"] = a[..., 3] > .5
        if mode == "lit" and hasattr(mod, "LITS"):                # evens out the grain inside the islands
            m = (a[..., 3] > .5).astype(np.float32)[..., None]; q = np.minimum(a[..., :3], 1.5) * m
            for _ in range(3):
                n, w = q.copy(), m.copy()
                for ax in (0, 1):
                    n = n * 2 + np.roll(n, 1, ax) + np.roll(n, -1, ax); w = w * 2 + np.roll(w, 1, ax) + np.roll(w, -1, ax)
                q = n / np.maximum(w, 1e-6) * m
            a[..., :3] = q
        if mode == "lit": data["emit"] = (data["emit"].astype(np.float32) + np.maximum(0, np.minimum(a[..., :3], 1.0) * getattr(mod, "LITK", .5) - .004)).astype(np.float16)
        else: data[mode] = a[..., :3].astype(np.float16)
        del a; bpy.data.images.remove(im)
        B.log("baked", mode, "%.0fs" % (time.time() - t0))
    return data


def apart(mod, lo, ref, names, gap=.24):
    """Groups of parts whose boxes keep a distance, so that none can catch the rays of another; fewer groups bake faster."""
    box = {}
    for p in names:
        a = np.array(mod.LAYOUT[ref[p]][1]); v = lo[p].v @ a[:3, :3].T + a[:3, 3]; box[p] = (v.min(0) - gap / 2, v.max(0) + gap / 2)
    sets = []
    for p in sorted(names, key=lambda p: -np.prod(box[p][1] - box[p][0])):
        for g in sets:
            if all((box[p][0] > box[q][1]).any() or (box[q][0] > box[p][1]).any() for q in g): g.append(p); break
        else: sets.append([p])
    return sets


def build(mod, geometry=False, size=4096, samples=20, stats=False):
    import bake as B, validate as V
    t0 = time.time(); bpy.ops.wm.read_factory_settings(use_empty=True)
    kl = kits(mod, "lo"); used = {p for p, _ in mod.LAYOUT}; names = [p for p in mod.PARTS if p in used]; assert not used - set(names), used - set(names)
    HALF = getattr(mod, "HALF", ()); lo = {p: Lo(kl.bufs[p], p in HALF) for p in names}; base, n = {}, 0
    for p in names: base[p] = n; n += len(lo[p].f)
    ref = {}
    for i, (p, _) in enumerate(mod.LAYOUT): ref.setdefault(p, i)
    ref.update(getattr(mod, "REF", {}))
    ship = Ship(mod.LAYOUT, lo, base); vis, part = cull(ship.v, ship.f, share=True); share = np.zeros(n, np.float32); np.maximum.at(share, ship.key, part); seen = np.zeros(n, bool); seen[ship.key[vis]] = True
    B.log(mod.NAME, "placed", len(ship.f), "-> visible", int(vis.sum()), "unique", int(seen.sum()), "of", n, "%.0fs" % (time.time() - t0)); npz = os.path.join(B.OUT, mod.NAME + "_uv.npz")
    if geometry:
        z = np.load(npz); assert z["uv"].shape[0] == n and np.abs(z["co"] - np.concatenate([lo[p].v[lo[p].f].mean(1) for p in names])).max() < 1e-3 and not (seen & ~z["seen"]).sum() > 40, "the model changed: do a full bake"
        AU, AN = z["uv"], z["nrm"]; seen = z["seen"]
    else:
        keys = np.nonzero(seen)[0]; W, F, G, o = [], [], [], 0; dens = getattr(mod, "DENSITY", {})
        for i, p in enumerate(names):
            a = np.array(mod.LAYOUT[ref[p]][1]); q = lo[p]; f = q.f[seen[base[p]:base[p] + len(q.f)]]
            if np.linalg.det(a[:3, :3]) < 0: f = f[:, ::-1]
            W.append(q.v @ a[:3, :3].T + a[:3, 3]); F.append(f + o); o += len(q.v); G += [i] * len(f)
        exact = np.concatenate(W); sc = [w / abs(np.linalg.det(np.array(mod.LAYOUT[ref[p]][1])[:3, :3])) ** (1 / 3) * dens.get(p, 1.0) for w, p in zip(W, names)]; V0, F = np.concatenate(sc), np.concatenate(F); G = np.array(G)
        me = bpy.data.meshes.new("atlas"); me.from_pydata([tuple(p) for p in V0], [], [tuple(int(i) for i in t) for t in F]); me.attributes.new("grp", "INT", "FACE").data.foreach_set("value", G)
        at = bpy.data.objects.new("atlas", me); bpy.context.scene.collection.objects.link(at)
        unwrap(at, .28 + .72 * np.minimum(1, share[keys] * 1.6), 3.0 / size); me = at.data; me.vertices.foreach_set("co", exact.astype(np.float32).ravel()); me.update()
        uv = np.empty(len(F) * 6, np.float32); me.uv_layers[0].data.foreach_get("uv", uv); uv = uv.reshape(-1, 3, 2)
        nr = np.empty(len(F) * 9, np.float32); me.corner_normals.foreach_get("vector", nr); nr = nr.reshape(-1, 3, 3)
        e1, e2 = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]; ua = np.abs(e1[:, 0] * e2[:, 1] - e1[:, 1] * e2[:, 0]) / 2; sa = np.empty(len(F)); me.polygons.foreach_get("area", sa); top = share[keys] > .6; tex = lambda m: math.sqrt(ua[m].sum() * size * size / sa[m].sum())
        B.log("atlas: surface %.0f, coverage %.0f%%, texels per unit: seen from above %.0f, all %.0f (frigate 145), overlap %.2f%%" % (sa.sum(), 100 * ua.sum(), tex(top), tex(top | True), 100 * V.overlap(me)[0]), "%.0fs" % (time.time() - t0))
        pa = np.empty(len(F)); me.polygons.foreach_get("area", pa); B.log("surface per part:", ", ".join("%s %.0f" % (names[i], pa[G == i].sum()) for i in sorted(range(len(names)), key=lambda i: -pa[G == i].sum())))
        if stats: return
        AU = np.zeros((n, 3, 2), np.float32); AN = np.zeros((n, 3, 3), np.float32); AC = np.zeros((n, 3))
        for i, p in enumerate(names):
            a = np.array(mod.LAYOUT[ref[p]][1].to_3x3()); j = G == i; k = keys[j]; u, w = uv[j], nr[j] @ (a / abs(np.linalg.det(a)) ** (1 / 3))
            if np.linalg.det(a) < 0: u, w = u[:, ::-1], w[:, ::-1]
            AU[k], AN[k] = u, w; q = lo[p]; AC[base[p]:base[p] + len(q.f)] = q.v[q.f].mean(1)
        for p in names:                                       # hidden triangles borrow a texel of the nearest visible one, only far LODs contain them
            r = np.arange(base[p], base[p] + len(lo[p].f)); s = seen[r]
            if s.all() or not s.any(): continue
            kd = KDTree(int(s.sum())); v = r[s]
            for i, c in enumerate(AC[v]): kd.insert(c, i)
            kd.balance()
            for i in r[~s]: AU[i] = AU[v[kd.find(AC[i])[1]]].mean(0); AU[i, 1, 0] += 1e-4; AU[i, 2, 1] += 1e-4
        kh = kits(mod, "hi"); B.log("high triangles", sum(len(f) - 2 for p in names for f in kh.bufs[p].f), "%.0fs" % (time.time() - t0))
        for p in list(kh.bufs):
            if p not in used: del kh.bufs[p]
        sets = apart(mod, lo, ref, names); idx = {p: i for i, g in enumerate(sets) for p in g}; hi = kh.objects("hi_"); del kh
        me.attributes["grp"].data.foreach_set("value", [idx[names[i]] for i in G]); piece = B.split_groups(at, [",".join(g) for g in sets]); at.hide_render = True
        B.log("bakes in %d groups for %d parts" % (len(sets), len(names)))
        data = bake_parts(mod, hi, piece, ref, size, samples, B, getattr(mod, "CAGE", .07))
        for q in list(bpy.data.objects): bpy.data.objects.remove(q)
        B.write_textures(data, mod.NAME, 1, getattr(mod, "TEX", size)); del data
        np.savez_compressed(npz, uv=AU, nrm=AN, seen=seen, co=np.concatenate([lo[p].v[lo[p].f].mean(1) for p in names]))
    vis &= seen[ship.key]; uv = AU[ship.key].copy(); nr = AN[ship.key].copy(); x = ship.flip; uv[x] = uv[x][:, ::-1]; nr[x] = nr[x][:, ::-1]
    nr = np.einsum("tij,tcj->tci", ship.rot[ship.inst], nr); nr /= np.maximum(np.linalg.norm(nr, axis=-1, keepdims=True), 1e-6)
    ls = [mesh_from(mod.NAME + "_LOD0", ship.v, ship.f[vis], uv[vis], nr[vis])]; far = Far(ship, lo, base, AU, vis, getattr(mod, "TEAMW", 1.0), getattr(mod, "PALEW", 1.0)); n0 = int(vis.sum())
    for i, t in enumerate(getattr(mod, "BUDGET", (int(.35 * n0), int(.08 * n0), getattr(mod, "LOD3", 1490)))): ls.append(far.lod("%s_LOD%d" % (mod.NAME, i + 1), t, (35, 45, 50)[i], (6, 6, 5)[i], getattr(mod, "ROUND3", 30) if i == 2 else 30)); B.log("LOD%d %d" % (i + 1, len(ls[-1].data.polygons)), "%.0fs" % (time.time() - t0))
    bpy.data.objects.remove(far.tmp)
    v = ship.v[ship.f[vis].ravel()]; B.log("LOD tris", [len(o.data.polygons) for o in ls], "min", v.min(0).round(2), "max", v.max(0).round(2), "size", np.ptp(v, axis=0).round(2))
    B.export(mod.NAME, ls, {n: Vector(p) for n, p in mod.EMPTIES.items()})
    B.log("written %.0fs" % (time.time() - t0))


# ================================================================== pictures
def aim(v):
    q = v.split(":"); return q[0], tuple(float(x) for x in q[1].split(",")), float(q[2]), float(q[3]), float(q[4]), tuple(int(x) for x in q[5].split("x")) if len(q) > 5 else (1600, 1000)


def look(mod, out, views, only_=None):
    S.setup(samples=40); need = {p for p, _ in mod.LAYOUT} if not only_ else set(only_); t0 = time.time()
    k = kits(mod, "hi", need); obs = k.objects("hi_"); pbrmats.make("beauty", "blue", heat=getattr(mod, "HEAT", None), soot=getattr(mod, "SOOT", None), ao_dist=1.2, wear=getattr(mod, "WEAR", 1.0)); coll = bpy.context.scene.collection
    print("  high tris", sum(len(f) - 2 for b in k.bufs.values() for f in b.f), "%.0fs" % (time.time() - t0))
    for o in obs.values(): coll.objects.unlink(o)
    x = 0
    for p, m in (mod.LAYOUT if not only_ else [(p, None) for p in only_]):
        if m is None:
            bb = [Vector(q) for q in obs[p].bound_box]; lo, hi = min(q.x for q in bb), max(q.x for q in bb); m = T(x - lo, 0, 0); x += hi - lo + .5
        if p in getattr(mod, "HALF", ()) and m.determinant() < 0: continue
        o = bpy.data.objects.new(p, obs[p].data); o.matrix_world = m; coll.objects.link(o)
    for v in views:
        n, c, w, pit, head, res = aim(v); S.shoot("%s_%s.jpg" % (out, n), c, w, pit, head, res)
    print("  pictures %.0fs" % (time.time() - t0))


def show(mod, out, views):
    import present as R
    for v in views:
        S.setup(samples=64)
        if v == "lods":                                       # each LOD as large as it gets in the game, at 1080 lines, then the same four enlarged
            L = getattr(mod, "LEN", 40); x = 0
            for i in range(4):
                S.setup(samples=64); R.load(mod.NAME, "blue", lod=i)
                S.shoot("%s_big%d.jpg" % (out, i), (0, 0, 0), L * 1.02, 52, 40, (900, 620))
                px = (900, 340, 130, 40)[i]
                if i: S.setup(samples=64); R.load(mod.NAME, "blue", lod=i); S.shoot("%s_real%d.png" % (out, i), (0, 0, 0), L * 1.1, 52, 40, (int(px * 1.1), int(px * .8)))
        else:
            R.load(mod.NAME, "blue"); n, c, w, pit, head, res = aim(v); S.shoot("%s_%s.jpg" % (out, n), c, w, pit, head, res)


def count(mod):
    kl = kits(mod, "lo"); c = {n: sum(len(p) - 2 for p in b.f) for n, b in kl.bufs.items() if b.f}; tot = {}
    for p, _ in mod.LAYOUT: tot[p] = tot.get(p, 0) + 1
    for p in sorted(c, key=lambda p: -c[p] * tot.get(p, 0)): print("  %-12s %6d x %2d = %7d" % (p, c[p], tot.get(p, 0), c[p] * tot.get(p, 0)))
    print("  placed", sum(c[p] * q for p, q in tot.items()), "unique", sum(c[p] for p in tot))


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]; sys.modules["capitalkit"] = sys.modules["__main__"]
    if a[0] == "cull":
        z = np.load(os.path.join(a[1], "in.npz")); i = int(a[2]); np.save(os.path.join(a[1], "%d.npy" % i), cull_part(z["v"], z["f"], np.arange(i, len(z["f"]), int(z["m"][2])), int(z["m"][0]), int(z["m"][1]), bool(z["m"][3]))); sys.exit(0)
    mod = importlib.import_module(a[1])
    if a[0] == "count": count(mod)
    elif a[0] == "look": look(mod, a[2], a[3:])
    elif a[0] == "part": look(mod, a[2], a[4:], a[3].split("+"))
    elif a[0] == "bake": build(mod, "geometry" in a)
    elif a[0] == "atlas": build(mod, stats=True)
    elif a[0] == "check": import validate; sys.exit(0 if validate.check(mod.NAME) else 1)
    elif a[0] == "show": show(mod, a[2], a[3:])
