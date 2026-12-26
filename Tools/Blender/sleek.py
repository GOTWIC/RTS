"""Smooth airframes for the normal fleet: bodies along curved spines and thin aerofoil wings, plated with fitted panels.  Used by radarship.py."""
import math, bisect
from hs import *


class Body:
    """Closed smooth body along a curved spine.  Stations (x, y, z, half width, half height[, roll]); t = 0..1 by length; angle 0 = side (right of
    the travel from bow to stern), 90 = top.  e: 1 ellipse, less = boxier, more = sharper sides."""
    def __init__(s, st, e=1.0, up=(0, 0, 1), flat=1.0):
        q = [tuple(p) + (0,) * (6 - len(p)) for p in st]; s.e, s.up, s.flat = e, Vector(up), flat; N = 60; s.v = []
        for i in range(len(q) - 1):
            a, b, c, d = q[max(0, i - 1)], q[i], q[i + 1], q[min(len(q) - 1, i + 2)]
            h = [(Vector(u[:3]) - Vector(w[:3])).length + 1e-6 for u, w in ((b, a), (c, b), (d, c))]
            for j in range(N + (i == len(q) - 2)):
                t = j / N; r = []
                for k in range(6):                                              # Hermite with tangents limited by the step lengths
                    m0 = (c[k] - a[k]) / (h[0] + h[1]) * h[1] if i else c[k] - b[k]; m1 = (d[k] - b[k]) / (h[1] + h[2]) * h[1] if i < len(q) - 2 else c[k] - b[k]
                    t2, t3 = t * t, t * t * t; r.append((2 * t3 - 3 * t2 + 1) * b[k] + (t3 - 2 * t2 + t) * m0 + (3 * t2 - 2 * t3) * c[k] + (t3 - t2) * m1)
                r[3], r[4] = max(r[3], .004), max(r[4], .004); s.v.append(r)
        s.l = [0.0]
        for a, b in zip(s.v[:-1], s.v[1:]): s.l.append(s.l[-1] + (Vector(a[:3]) - Vector(b[:3])).length)
        s.len = s.l[-1]

    def at(s, t):
        """centre, tangent, side, up, half width, half height"""
        w = min(max(t, 0), 1) * s.len; i = min(max(bisect.bisect_right(s.l, w) - 1, 0), len(s.v) - 2); f = (w - s.l[i]) / max(s.l[i + 1] - s.l[i], 1e-9)
        r = [a + (b - a) * f for a, b in zip(s.v[i], s.v[i + 1])]
        a, b = s.v[max(0, i - 5)], s.v[min(len(s.v) - 1, i + 6)]; T_ = (Vector(b[:3]) - Vector(a[:3])).normalized()
        S_ = s.up.cross(T_).normalized(); U = T_.cross(S_)
        if r[5]: c, n = math.cos(math.radians(r[5])), math.sin(math.radians(r[5])); S_, U = S_ * c + U * n, U * c - S_ * n
        return Vector(r[:3]), T_, S_, U, r[3], r[4]

    def p(s, t, a, off=0.0):
        C, _, S_, U, w, h = s.at(t); a = math.radians(a); c, n = math.cos(a), math.sin(a)
        x = w * math.copysign(abs(c) ** s.e, c); y = h * math.copysign(abs(n) ** s.e, n) * (s.flat if n < 0 else 1)
        q = C + S_ * x + U * y
        return q + s.n(t, a * 180 / math.pi) * off if off else q

    def n(s, t, a):
        d, g = .006, 2.0; t = min(max(t, d), 1 - d)
        u = s.p(t, a + g) - s.p(t, a - g); v = s.p(t + d, a) - s.p(t - d, a); m = u.cross(v)
        C, _, S_, U, w, h = s.at(t); o = s.p(t, a) - C
        if m.length < 1e-10: return o.normalized()
        m.normalize(); return m if m.dot(o) >= 0 else -m

    def on(s, t, a, off=0.0):
        """Frame on the surface: z outwards, y forward (towards t = 0)."""
        n = s.n(t, a); T_ = s.at(t)[1]; y = -(T_ - n * T_.dot(n)); return frame(s.p(t, a, off), y.cross(n), n)


def tube(k, B, mat="paint2", off=0.0, t0=0.0, t1=1.0, n=(48, 12), m=(40, 12), lv=0):
    """The body itself (or a layer of it).  mat: name or function (t, a) -> name."""
    nu, nv = (m[0], n[0]) if k.hi else (m[1], n[1]); v, f, mt = [], [], []
    for j in range(nv + 1):
        t = t0 + (t1 - t0) * j / nv
        for i in range(nu): v.append(B.p(t, 360 * i / nu, off))
    for j in range(nv):
        for i in range(nu):
            q = (i + 1) % nu; f.append([j * nu + i, (j + 1) * nu + i, (j + 1) * nu + q, j * nu + q])
            mt.append(mat if isinstance(mat, str) else mat(t0 + (t1 - t0) * (j + .5) / nv, 360 * (i + .5) / nu))
    f.append(list(range(nu))); f.append([nv * nu + i for i in range(nu)][::-1]); mt += [mt[0], mt[-1]]
    c = sum(v, Vector()) / len(v); vol = sum((Vector(v[q[0]]) - c).dot((v[q[1]] - c).cross(v[q[2]] - c)) for q in f)
    if vol < 0: f = [q[::-1] for q in f]
    k.raw(v, f, mt, lv)


class Foil:
    """Thin wing through stations (x, leading y, trailing y, z, half thickness); u = 0..1 along the span, w = 0..1 from the leading to the trailing edge."""
    def __init__(s, st, under=.7):
        s.st, s.under = st, under; s.l = [0.0]
        for a, b in zip(st[:-1], st[1:]): s.l.append(s.l[-1] + math.dist((a[0], a[1], a[3]), (b[0], b[1], b[3])))
        s.len = s.l[-1]

    def at(s, u):
        d = min(max(u, 0), 1) * s.len; i = min(max(bisect.bisect_right(s.l, d) - 1, 0), len(s.st) - 2); f = (d - s.l[i]) / (s.l[i + 1] - s.l[i])
        return [a + (b - a) * f for a, b in zip(s.st[i], s.st[i + 1])]

    def p(s, u, w, top=True):
        x, y0, y1, z, th = s.at(u); w = min(1, max(0, w)); h = th * max(math.sqrt(w) * (1 - w) / .385, .10 * min(1, w * 20))
        return Vector((x, y0 + (y1 - y0) * w, z + (h if top else -h * s.under)))

    def S(s, top=True):
        def f(u, w):
            a, b = min(.99, max(.01, u)), min(.985, max(.02, w)); n = (s.p(a + .008, b, top) - s.p(a - .008, b, top)).cross(s.p(a, b + .012, top) - s.p(a, b - .012, top)).normalized()
            return s.p(u, w, top), n if (n.z > 0) == top else -n
        return f

    def body(s, k, mat="paint2", n=(40, 12), m=(24, 8), off=0.0):
        nu, nw = (n[0], m[0]) if k.hi else (n[1], m[1]); secs = []; T_, B_ = s.S(True), s.S(False)
        for i in range(nu + 1):
            u = i / nu; r = []
            for j in range(nw + 1): w = (j / nw) ** 1.6; p, q = T_(u, w); r.append(tuple(p + q * off * (0 < j < nw)))
            for j in range(nw - 1, 0, -1): w = (j / nw) ** 1.6; p, q = B_(u, w); r.append(tuple(p + q * off))
            secs.append(r)
        k.loft(secs, mat)


def on(S, u, w, h=0.0, ax=(0, 1, 0)):
    """Frame on a surface: z outwards."""
    p, n = S(u, w); return frame(p + n * h, ax, n)


def panels(k, S, us, ws, mats, h=.008, gap=.0032, lu=1.0, lw=1.0, nu=6, nw=6, skip=0.0, lv=1):
    """Fitted panels between the lines us and ws; lu, lw: size of the surface along u and w, so that all gaps are equally wide.  High-poly source only."""
    if not k.hi: return
    for a, b in zip(us[:-1], us[1:]):
        for c, d in zip(ws[:-1], ws[1:]):
            if k.rng.random() < skip: continue
            k.skin(S, a + gap / lu, b - gap / lu, c + gap / lw, d - gap / lw, h * k.rng.uniform(.8, 1.15), base=-.012, c=.0022, nu=nu, nv=nw, mat=k.rng.choice(mats), side="dark", lv=lv)


def array(k, S, u0, u1, w0, w1, lu, lw, cell=.062, group=6, h=.011, lit=True):
    """Conformal phased array: bronze ground plane, black radiating elements in groups, thin frame, a fine line of light along both long sides.
    High-poly source only."""
    if not k.hi: return
    k.skin(S, u0, u1, w0, w1, h, base=-.012, c=.003, nu=24, nv=6, mat="paint2", side="dark", lv=1); e, g = .016 / lu, .016 / lw
    k.skin(S, u0 + e, u1 - e, w0 + g, w1 - g, h + .0015, base=0, c=.001, nu=24, nv=6, mat="copper", side="dark", lv=1)
    nu, nw = max(2, round((u1 - u0) * lu / cell)), max(2, round((w1 - w0 - 2 * g) * lw / cell)); du, dw = (u1 - u0 - 2 * e) / nu, (w1 - w0 - 2 * g) / nw
    for i in range(nu):
        for j in range(nw):
            a, b = u0 + e + du * i, w0 + g + dw * j; x, y = du * .055, dw * .055; last = (i + 1) % group == 0
            k.skin(S, a + x, a + du - x * (3.2 if last else 1), b + y, b + dw - y, h + .0055, base=0, c=.002, nu=1, nv=1, mat="black", side="dark", lv=1)
            with k.at(on(S, a + du / 2, b + dw / 2, h + .0055)): k.lathe([(.0085, 0), (.0085, .0016), (.0001, .0016)], 8, "nozzle", lv=1)
    if lit:
        for w in (w1 - g * .5,): k.pipe([S(u0 + (u1 - u0) * (.02 + .96 * i / 30), w)[0] + S(u0 + (u1 - u0) * (.02 + .96 * i / 30), w)[1] * (h + .002) for i in range(31)], .0022, (6, 3), "light", bend=0, lv=1)
