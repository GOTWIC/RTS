"""Bigger assemblies on top of hs.py / parts.py: plated hull shells, armoured slabs, decks, rims, radiators, small towers."""
import math
from hs import *
import parts as P


class Shell:
    """Hull from stations [(y, [(x, z), ...])], y falling, right half profile from deck centre to keel centre."""
    def __init__(self, st): self.st = st

    def prof(self, y, inf=0.0):
        st = self.st
        if y >= st[0][0]: p = st[0][1]
        elif y <= st[-1][0]: p = st[-1][1]
        else:
            for a, b in zip(st[:-1], st[1:]):
                if a[0] >= y >= b[0]:
                    t = (a[0] - y) / (a[0] - b[0]); p = [(u[0] + (v[0] - u[0]) * t, u[1] + (v[1] - u[1]) * t) for u, v in zip(a[1], b[1])]; break
        if not inf: return p
        n = [Vector((-(b[1] - a[1]), b[0] - a[0])).normalized() if (abs(b[0] - a[0]) + abs(b[1] - a[1])) > 1e-6 else Vector((0, 0)) for a, b in zip(p[:-1], p[1:])]
        out = []
        for i, q in enumerate(p):
            m = n[0] if i == 0 else n[-1] if i == len(p) - 1 else (n[i - 1] + n[i]) / max(1 + n[i - 1].dot(n[i]), .35)
            x = q[0] + m.x * inf
            out.append((0 if q[0] == 0 else x, q[1] + m.y * inf))
        return out

    def section(self, y, inf=0.0):
        r = [(x, y, z) for x, z in self.prof(y, inf)]
        return r + [(-x, y, z) for x, _, z in reversed(r) if x > 1e-6]

    def body(self, k, mat="dark", inf_lo=.004):
        k.loft([self.section(y, 0 if k.hi else inf_lo) for y, _ in self.st], mat)

    def surf(self, seg):
        def S(u, y):
            def pt(yy):
                p = self.prof(yy); a, b = p[seg], p[seg + 1]
                return Vector((a[0] + (b[0] - a[0]) * u, yy, a[1] + (b[1] - a[1]) * u)), a, b
            q, a, b = pt(y); e = .02
            f = pt(y + e)[0] - pt(y - e)[0]
            if f.length < 1e-6: f = Vector((0, 1, 0))
            n = Vector((b[0] - a[0], 0, b[1] - a[1])).cross(f)
            if n.length < 1e-7: n = Vector((0, 0, 1))
            n.normalize()
            out = Vector((-(b[1] - a[1]), 0, b[0] - a[0]))
            return q, (n if n.dot(out) > 0 else -n)
        return S

    def on(self, seg, u, y, h=0.0, x_axis=(0, 1, 0)):
        p, n = self.surf(seg)(u, y)
        return frame(p + n * h, x_axis, n)

    def strip(self, k, seg, y0, y1, target, mats, h=(.014, .034), gap=.010, skip=.04, nv_len=.5, lv=0, skew=0.0, aspect=2.8, u0=0.0, u1=1.0):
        """Irregular plating over one strip of the shell."""
        S = self.surf(seg); y0 = min(y0, self.st[0][0] - .02); y1 = max(y1, self.st[-1][0] + .02)
        p = self.prof((y0 + y1) / 2); w = math.hypot(p[seg + 1][0] - p[seg][0], p[seg + 1][1] - p[seg][1]) * (u1 - u0)
        f = lambda a: u0 + (u1 - u0) * a / w
        for a0, b0, a1, b1 in tsplit(w, y0 - y1, target, k.rng, aspect):
            if k.rng.random() < skip: continue
            k.skin(S, f(a0 + gap), f(a1 - gap), y0 - b0 - gap, y0 - b1 + gap, k.rng.uniform(*h), c=.007, nv=max(1, round((b1 - b0) / nv_len)), nu=1,
                   mat=k.rng.choice(mats), lv=lv, skew=skew)

    def armour(self, k, seg, u0, u1, y0, y1, h=.08, mat="paint", skew=0.0, taper=None, part=None, bolts=True):
        """One thick applique plate with corner bolts; part(k) is built on its middle."""
        S = self.surf(seg); tp = taper or (u0, u1)
        k.skin(S, u0, u1, y0, y1, h, c=min(.028, h * .4), nv=2, mat=mat, side="paint2", lv=0, skew=skew, taper=taper)
        for t in ((.10, .90) if bolts else ()):
            for s in (.10, .90):
                lo, hi = u0 + (tp[0] - u0) * t, u1 + (tp[1] - u1) * t
                u = lo + (hi - lo) * s
                with k.at(self.on(seg, u, y0 + (y1 - y0) * t - skew * u, h)):
                    k.cyl(.018, .008, 14, "dark", c=.003, lv=1); k.cyl(.010, .012, 6, "steel", lv=1)
        if part:
            um = (u0 + u1 + tp[0] + tp[1]) / 4
            with k.at(self.on(seg, um, (y0 + y1) / 2 - skew * um, h - .002)): part(k)


def centre(p): return sum(x for x, _ in p) / len(p), sum(y for _, y in p) / len(p)


def deck(k, poly, z, target=.6, mat="paint", alt="paint2", alt_share=.15, angle=0.0, slope=None, th=(.030, .042, .055), detail=1.0, margin=0.0, side="paint2"):
    """Irregular armour tiles on a flat (or sloped) polygon, with hatches, vents and slats on some of them."""
    q = inset(ccw(poly), margin) if margin else ccw(poly)
    dx, dy, ox, oy = slope or (0, 0, 0, 0)
    for t in tile_poly(q, target, k.rng, angle=angle):
        t = inset(ccw(t), .011)
        if len(t) < 3 or area(t) < .002: continue
        m = alt if k.rng.random() < alt_share else mat
        h = k.rng.choice(th)
        k.plate(t, z - .02, z + h, min(.014, h * .5), mat=m, side=side, slope=slope, c_lo=getattr(k, "tile_bevel", True))
        c = centre(t); a = area(t); roll = k.rng.random() / max(detail, .01)
        up = lambda x, y: z + h + dx * (x - ox) + dy * (y - oy)
        with k.at(T(c[0], c[1], up(*c) - .001), Ry(-math.degrees(math.atan(dx))), Rx(math.degrees(math.atan(dy))), Rz(angle)):
            if a > .10 and roll < .30: P.hatch(k, .17, .20, mat=m)
            elif a > .10 and roll < .48: P.vent(k, .20, .15, .022, lv=1)
            elif a > .06 and roll < .62:
                for i in range(3):
                    with k.at(T(0, (i - 1) * .07, 0)): k.box(.17, .026, .012, .004, mat="dark", lv=1)
        if k.hi and a > .05:
            for x, y in inset(t, .03):
                with k.at(T(x, y, up(x, y))): k.cyl(.011, .006, 6, "steel", c=.002, lv=1)


def rim(k, poly, z, h=.09, d=.055, slope=None, want=lambda n, mid: True, win=True, min_len=.35):
    """Machinery and windows in the groove round a slab."""
    dx, dy, ox, oy = slope or (0, 0, 0, 0); q = ccw(poly)
    for i in range(len(q)):
        a, b = Vector((*q[i - 1], 0)), Vector((*q[i], 0)); e = b - a
        nrm = Vector((e.y, -e.x, 0)).normalized(); mid = (a + b) / 2
        if e.length < min_len or not want(nrm, mid): continue
        with k.at(frame((mid.x, mid.y, z + dx * (mid.x - ox) + dy * (mid.y - oy)), e, nrm), T(0, 0, -.045)):
            P.greebles(k, e.length * .88, h, d, .010, lo_min=getattr(k, "rim_lo", .0025), pipes=False)
            if win and i % 2 == 0:
                with k.at(T(0, 0, .03)): P.windows(k, max(3, int(e.length / .2)))


def slab(k, poly, z0, z1, slope=None, core=.035, rimw=None, frame_mat="paint2", win=True):
    """Armour sandwich: lower plate, dark core with machinery, upper frame.  Put a deck on top at z1."""
    h = z1 - z0
    k.plate(inset(ccw(poly), core), z0 + h * .12, z1 - .02, .02, .04, mat="dark", slope=slope)
    k.plate(ccw(poly), z0, z0 + h * .33, min(.03, h * .1), min(.05, h * .15), mat=frame_mat, slope=slope)
    k.plate(ccw(poly), z1 - h * .28, z1 - .005, min(.035, h * .1), .015, mat=frame_mat, slope=slope)
    if rimw is not False:
        rim(k, poly, (z0 + z1) / 2 + h * .02, h * .22, .05, slope, rimw or (lambda n, m: True), win)


def tower(k, poly, z0, h, top=.88, roof=.09, over=.03, mat="paint", roof_mat="paint", win=.042, band=None):
    """Small bridge: sloped block, lit window band all round, overhanging roof.  Returns the roof height."""
    band = band or win * 2
    c = centre(ccw(poly)); up = [(c[0] + (x - c[0]) * top, c[1] + (y - c[1]) * top) for x, y in ccw(poly)]
    zb = z0 + h - roof - band
    k.loft([[(x, y, z0) for x, y in ccw(poly)], [(x, y, zb) for x, y in up]], mat)
    k.plate(inset(up, .015), zb - .01, zb + band + .005, 0, mat="black")
    k.plate(inset(up, -over), zb + band - .005, z0 + h, .03, .02, mat=roof_mat, side="paint2")
    u = ccw(up)
    for i in range(len(u)):
        a, b = Vector((*u[i - 1], zb + band / 2)), Vector((*u[i], zb + band / 2)); d = b - a
        if d.length < .1: continue
        nrm = Vector((d.y, -d.x, 0)).normalized()
        with k.at(frame((a + b) / 2 - nrm * .016, d, nrm)): P.windows(k, max(2, int(d.length / (win * 1.48))), win, win, win * .38, .85, "black")
    return z0 + h


def radiator(k, w, l, h=.05, fins=None, edge="team", mat="dark", lv=0):
    """Finned heat radiator on z = 0: dark core, thin fins across Y, header pipes, frame with a coloured outer edge at +X."""
    k.box(w, l, h * .5, .006, mat=mat, lv=lv)
    n = fins or max(5, int(l / .055))
    if k.hi:
        for i in range(n):
            with k.at(T(-w * .02, -l / 2 + l * (i + .5) / n, h * .4)): k.box(w * .86, l / n * .30, h * .75, .002, mat="steel" if i % 6 == 3 else "paint2", lv=1)
    else:
        with k.at(T(-w * .02, 0, h * .4)): k.box(w * .86, l * .98, h * .72, 0, mat="paint2", lv=-1)
    for s in (-1, 1):
        with k.at(T(0, s * l / 2, 0)): k.box(w, .045, h * 1.5, .010, mat="paint2", lv=lv)
        k.pipe([(-w * .5, s * (l / 2 - .06), h * 1.35), (w * .42, s * (l / 2 - .06), h * 1.35)], .013, (10, 4), "copper", lv=1, collars=True)
    with k.at(T(w / 2, 0, 0)): k.box(.09, l * 1.02, h * 1.9, .014, mat=edge, side="paint2", lv=lv)
    with k.at(T(-w / 2, 0, 0)): k.box(.07, l, h * 1.8, .012, mat="paint2", lv=lv)


def truss(k, a, b, w, r=.02, n=None, mat="steel", core="dark", lv=0):
    """Square lattice girder between two points."""
    a, b = Vector(a), Vector(b); L = (b - a).length; n = n or max(2, round(L / w))
    x = Vector((0, 0, 1)) if abs((b - a).normalized().z) < .8 else Vector((0, 1, 0))
    with k.at(frame(a, x, b - a)):
        c = [(-w / 2, -w / 2), (w / 2, -w / 2), (w / 2, w / 2), (-w / 2, w / 2)]
        for x, y in c: k.pipe([(x, y, 0), (x, y, L)], r, (10, 5), mat, lv=lv)
        for i in range(n):
            z0, z1 = L * i / n, L * (i + 1) / n
            for j in range(4):
                p, q = c[j], c[(j + 1) % 4]
                if i % 2: p, q = q, p
                k.pipe([(p[0], p[1], z0), (q[0], q[1], z1)], r * .62, (8, 4), mat, lv=lv)
                k.pipe([(p[0], p[1], z0), (q[0], q[1], z0)], r * .55, (8, 4), mat, lv=1)
        if core: k.pipe([(0, 0, 0), (0, 0, L)], w * .22, (12, 5), core, lv=lv)


def strut(k, a, b, r, mat="paint2", rod="steel", split=.55, lv=0):
    """Hydraulic cylinder from a to b with eyes at the ends."""
    a, b = Vector(a), Vector(b); L = (b - a).length
    with k.at(frame(a, (b - a).orthogonal(), b - a)):
        k.lathe([(r * .8, 0), (r, r * .3), (r, L * split - r * .3), (r * .85, L * split)], (24, 10), mat, lv=lv)
        k.cyl(r * .55, L, (18, 8), rod, lv=lv)
        for z in (r * .6, L * split - r * .8):
            with k.at(T(0, 0, z)): k.cyl(r * 1.14, r * .35, 24, "dark", c=r * .06, lv=1)
        k.pipe([(r * 1.2, 0, r), (r * 1.2, 0, L * split * .9), (r * .9, 0, L * split * .95)], r * .14, (8, 3), "copper", lv=1)
    for p in (a, b):
        with k.at(T(*p), Ry(90), T(0, 0, -r * .9)): k.cyl(r * 1.05, r * 1.8, (20, 8), "dark", c=r * .15, lv=lv)


def canopy(k, secs, bars=(), frame_mat="paint2"):
    """Cockpit glass from sections [(y, half width, base z, top z)], with frame bars across and along."""
    def ring(y, w, z0, z1, g=0.0):
        h = z1 - z0
        return [(-w - g, y, z0), (-w * .92 - g, y, z0 + h * .45), (-w * .52 - g * .6, y, z1 - h * .08 + g), (0, y, z1 + g), (w * .52 + g * .6, y, z1 - h * .08 + g), (w * .92 + g, y, z0 + h * .45), (w + g, y, z0)]
    k.loft([ring(*s) for s in secs], "glass")

    def at(y):
        for a, b in zip(secs[:-1], secs[1:]):
            if a[0] >= y >= b[0]:
                t = (a[0] - y) / (a[0] - b[0]); return tuple(p + (q - p) * t for p, q in zip(a, b))
        return secs[-1]
    for y in bars:
        a, b = at(y + .022), at(y - .022)
        k.loft([ring(*a, .010), ring(*b, .010)], frame_mat, lv=0)
    for s in (-1, 1):                                     # sill
        k.loft([[(s * (w + dx), y, z + dz) for dx, dz in ((-.01, -.03), (.045, -.03), (.035, .035), (-.01, .035))] for y, w, z, _ in secs], frame_mat)


def wing(k, poly, z0, z1, slope, team, split=None, angle=0.0, target=.28, alt=.2):
    """Thin plated wing: frame, tiles on top, plain plates below.  team(centre) decides the colour of a tile group."""
    k.plate(ccw(poly), z0, z1, min(.03, (z1 - z0) * .3), min(.03, (z1 - z0) * .3), mat="paint2", slope=slope)
    q = inset(ccw(poly), .035)
    for t in (cut_poly(q, *split) if split else [q]):
        m = "team" if team(centre(t)) else "paint"
        deck(k, t, z1, target, m, "paint2", 0 if m == "team" else alt, angle=angle, slope=slope, th=(.014, .020, .026), detail=.8)
