"""Hard-surface kit for the realistic asset set (Blender 5.2, headless).

The same builder function runs twice: mode "hi" makes the detailed source mesh, mode "lo" the game mesh.
Every primitive takes lv: 0 = in both, 1 = only high-poly (baked), -1 = only low-poly (bake proxy).
Parts live in named groups; each low group is baked only against its own high group ("match by name"),
while ambient occlusion sees everything.

Authoring space: +Y forward, +X right, +Z up, 1 unit = 1 Unity unit.
"""
import bpy, bmesh, math, os, random
from contextlib import contextmanager
from mathutils import Vector, Matrix

# material slots of the high-poly
MATS = ["paint", "paint2", "team", "dark", "steel", "black", "nozzle", "window", "light", "glow", "copper", "red", "white", "yellow", "glass"]
M = {n: i for i, n in enumerate(MATS)}


def T(x=0, y=0, z=0): return Matrix.Translation((x, y, z))
def Rx(d): return Matrix.Rotation(math.radians(d), 4, "X")
def Ry(d): return Matrix.Rotation(math.radians(d), 4, "Y")
def Rz(d): return Matrix.Rotation(math.radians(d), 4, "Z")
def Sc(x, y=None, z=None): return Matrix.Diagonal((x, x if y is None else y, x if z is None else z, 1))


def frame(origin, x_axis, normal):
    """Matrix whose local Z is `normal` and local X follows x_axis, at origin."""
    z = Vector(normal).normalized()
    x = Vector(x_axis); x = (x - z * x.dot(z)).normalized()
    y = z.cross(x)
    m = Matrix((x, y, z)).transposed().to_4x4()
    m.translation = Vector(origin)
    return m


# ---------------------------------------------------------------- 2D polygon helpers
def ccw(p):
    a = sum(p[i - 1][0] * p[i][1] - p[i][0] * p[i - 1][1] for i in range(len(p)))
    return list(p) if a > 0 else list(p)[::-1]


def area(p):
    return abs(sum(p[i - 1][0] * p[i][1] - p[i][0] * p[i - 1][1] for i in range(len(p)))) / 2


def inset(p, d):
    n = len(p); out = []
    for i in range(n):
        a, b, c = Vector(p[i - 1][:2]), Vector(p[i][:2]), Vector(p[(i + 1) % n][:2])
        e1, e2 = (b - a).normalized(), (c - b).normalized()
        n1, n2 = Vector((-e1.y, e1.x)), Vector((-e2.y, e2.x))
        m = (n1 + n2) / max(1 + n1.dot(n2), .35)
        out.append((b.x + m.x * d, b.y + m.y * d))
    return out


def clip(p, a, b):
    """Part of convex polygon p left of the line a->b."""
    a, b = Vector(a), Vector(b)
    nrm = Vector((-(b - a).y, (b - a).x))
    out = []
    for i in range(len(p)):
        u, v = Vector(p[i - 1]), Vector(p[i])
        du, dv = (u - a).dot(nrm), (v - a).dot(nrm)
        if (du > 0) != (dv > 0):
            t = du / (du - dv); q = u + (v - u) * t; out.append((q.x, q.y))
        if dv > 0:
            out.append((v.x, v.y))
    # drop near duplicates
    r = []
    for q in out:
        if not r or (Vector(q) - Vector(r[-1])).length > 1e-4:
            r.append(q)
    if len(r) > 1 and (Vector(r[0]) - Vector(r[-1])).length < 1e-4:
        r.pop()
    return r


def cut_poly(p, a, b):
    return [q for q in (clip(p, a, b), clip(p, b, a)) if len(q) >= 3 and area(q) > 1e-4]


def tile_poly(p, target, rng, angle=0.0, jitter=.18):
    """Split a convex polygon into irregular plates: always across the longer side, never through the middle."""
    todo, done = [ccw(p)], []
    ca, sa = math.cos(math.radians(angle)), math.sin(math.radians(angle))
    while todo:
        q = todo.pop()
        if area(q) < target * rng.uniform(.8, 1.7):
            done.append(q); continue
        us = [x * ca + y * sa for x, y in q]; vs = [-x * sa + y * ca for x, y in q]
        du, dv = max(us) - min(us), max(vs) - min(vs)
        t = rng.choice((.5 - jitter, .5 + jitter, .5 + jitter * .4)) if jitter else .5
        if du > dv:
            u = min(us) + du * t
            a, b = (u * ca, u * sa), (u * ca - sa, u * sa + ca)
        else:
            v = min(vs) + dv * t
            a, b = (-v * sa, v * ca), (-v * sa + ca, v * ca + sa)
        parts = cut_poly(q, a, b)
        if len(parts) < 2:
            done.append(q)
        else:
            todo += parts
    return done


def tsplit(w, h, target, rng, max_aspect=2.6):
    """Rect -> irregular sub-rects with T junctions (Kinnear & Kaplan 2010): [(x0,y0,x1,y1)]."""
    out, todo = [], [(0.0, 0.0, w, h)]
    while todo:
        x0, y0, x1, y1 = todo.pop()
        a, b = x1 - x0, y1 - y0
        if a * b < target * rng.uniform(.7, 1.8):
            out.append((x0, y0, x1, y1)); continue
        cx, cy = x0 + a * rng.uniform(.32, .68), y0 + b * rng.uniform(.32, .68)
        if a > max_aspect * b:
            todo += [(x0, y0, cx, y1), (cx, y0, x1, y1)]
        elif b > max_aspect * a:
            todo += [(x0, y0, x1, cy), (x0, cy, x1, y1)]
        else:
            k = rng.randrange(4)                       # which quarter pair is merged
            if k == 0: todo += [(x0, y0, x1, cy), (x0, cy, cx, y1), (cx, cy, x1, y1)]
            elif k == 1: todo += [(x0, cy, x1, y1), (x0, y0, cx, cy), (cx, y0, x1, cy)]
            elif k == 2: todo += [(x0, y0, cx, y1), (cx, y0, x1, cy), (cx, cy, x1, y1)]
            else: todo += [(cx, y0, x1, y1), (x0, y0, cx, cy), (x0, cy, cx, y1)]
    return out


def sym(half):
    return ccw(list(half) + [(-x, y) for x, y in reversed(half) if x > 1e-6])


def rrect(w, h, c):
    """Rectangle with cut corners, centred."""
    x, y = w / 2, h / 2
    c = min(c, x * .95, y * .95)
    return [(-x + c, -y), (x - c, -y), (x, -y + c), (x, y - c), (x - c, y), (-x + c, y), (-x, y - c), (-x, -y + c)]


# ---------------------------------------------------------------- builder
class Buf:
    def __init__(self):
        self.v, self.f, self.m, self.r, self.s = [], [], [], [], []


class Kit:
    def __init__(self, mode, seed=1, fine=None):
        self.fine = fine                    # game mesh also gets high-only parts bigger than this
        self.mode = mode                    # "hi" / "lo"
        self.hi = mode == "hi"
        self.bufs = {}
        self.cur = None
        self.stack = [Matrix()]
        self.rng = random.Random(seed)
        self.group("main")
        self.tone = None

    def group(self, name):
        self.cur = self.bufs.setdefault(name, Buf())
        return self

    @contextmanager
    def at(self, *ms):
        m = self.stack[-1]
        for x in ms:
            m = m @ x
        self.stack.append(m)
        yield self
        self.stack.pop()

    def both(self, fn):
        """Run fn for the right side and mirrored for the left side."""
        state = self.rng.getstate()
        fn(1)
        self.rng.setstate(state)
        with self.at(Sc(-1, 1, 1)):
            fn(-1)

    def on(self, lv):
        return lv == 0 or (lv == 1 and self.hi) or (lv == -1 and not self.hi)

    def raw(self, v, f, mats, lv=0, rnd=None):
        """Add one closed solid.  mats: one id/name or a list per face."""
        r = self.rng.random() if rnd is None else rnd
        if not self.on(lv) and not (self.fine and lv == 1):
            return
        m = self.stack[-1]
        b = self.cur; o = len(b.v)
        v = [m @ Vector(p) for p in v]
        b.v += v
        flip = m.determinant() < 0
        lo = [min(p[i] for p in v) for i in range(3)]; hi = [max(p[i] for p in v) for i in range(3)]
        size = sorted((hi[i] - lo[i] for i in range(3)))[1]
        if not self.on(lv) and size < self.fine:
            del b.v[o:]; return
        for i, face in enumerate(f):
            q = [o + k for k in face]
            b.f.append(q[::-1] if flip else q)
            mm = mats[i] if isinstance(mats, list) else mats
            b.m.append(M[mm] if isinstance(mm, str) else mm)
            b.r.append(r); b.s.append(size)

    # ---- extruded polygon with chamfered rims
    def plate(self, poly, z0, z1, c=.02, cb=0, mat="paint", side=None, lv=0, slope=None, rnd=None, c_lo=True):
        poly = ccw(poly); side = side or mat
        if not self.hi and not c_lo:
            c = cb = 0
        c = min(c, abs(z1 - z0) * .95)
        rings = []
        if cb > 0: rings += [(inset(poly, cb), z0), (poly, z0 + cb)]
        else: rings.append((poly, z0))
        if c > 0: rings += [(poly, z1 - c), (inset(poly, c), z1)]
        else: rings.append((poly, z1))
        n = len(poly); v, f, m = [], [], []
        for p, z in rings: v += [(x, y, z) for x, y in p]
        f.append(list(range(n))[::-1]); m.append(side)
        for r in range(len(rings) - 1):
            top = r == len(rings) - 2 and c > 0
            for i in range(n):
                j = (i + 1) % n
                f.append([r * n + i, r * n + j, (r + 1) * n + j, (r + 1) * n + i]); m.append(mat if top else side)
        f.append([(len(rings) - 1) * n + i for i in range(n)]); m.append(mat)
        if slope:
            dx, dy, ox, oy = slope
            v = [(x, y, z + dx * (x - ox) + dy * (y - oy)) for x, y, z in v]
        self.raw(v, f, m, lv, rnd)

    def box(self, w, l, h, c=.01, cb=0, mat="paint", side=None, lv=0, corner=0, c_lo=True, rnd=None):
        """Box standing on local z=0, centred in XY."""
        p = rrect(w, l, corner) if corner and (self.hi or corner > .03) else [(-w / 2, -l / 2), (w / 2, -l / 2), (w / 2, l / 2), (-w / 2, l / 2)]
        self.plate(p, 0, h, c, cb, mat, side, lv, c_lo=c_lo, rnd=rnd)

    # ---- convex hull
    def hull(self, pts, mat="paint", lv=0, rnd=None):
        bm = bmesh.new()
        for q in pts: bm.verts.new(q)
        r = bmesh.ops.convex_hull(bm, input=bm.verts[:])
        junk = [g for g in set(r["geom_interior"]) | set(r["geom_unused"]) if isinstance(g, bmesh.types.BMVert)]
        if junk: bmesh.ops.delete(bm, geom=junk, context="VERTS")
        bmesh.ops.dissolve_limit(bm, angle_limit=.01, verts=bm.verts[:], edges=bm.edges[:])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        bm.verts.index_update()
        self.raw([q.co.copy() for q in bm.verts], [[q.index for q in x.verts] for x in bm.faces], mat, lv, rnd)
        bm.free()

    # ---- revolve (r, z) profile about local Z
    def lathe(self, prof, n=(32, 16), mats="steel", lv=0, closed=False, phase=0.0, sweep=None, rnd=None):
        n = n if isinstance(n, int) else (n[0] if self.hi else n[1])
        k = len(prof); v, f, m = [], [], []
        for r, z in prof:
            for i in range(n):
                a = 2 * math.pi * (i + phase) / n
                v.append((r * math.cos(a), r * math.sin(a), z))
        last = k if closed else k - 1
        for s in range(last):
            a, b = s * n, ((s + 1) % k) * n
            for i in range(n):
                j = (i + 1) % n
                f.append([a + i, a + j, b + j, b + i]); m.append(mats[s] if isinstance(mats, list) else mats)
        if not closed:
            f.append(list(range(n))[::-1]); m.append(mats[0] if isinstance(mats, list) else mats)
            f.append([(k - 1) * n + i for i in range(n)]); m.append(mats[-1] if isinstance(mats, list) else mats)
        self.raw(v, f, m, lv, rnd)

    def cyl(self, r, h, n=(24, 12), mat="steel", cap=None, c=0.0, r2=None, lv=0, rnd=None):
        r2 = r if r2 is None else r2
        if c > 0: self.lathe([(r, 0), (r2, h - c), (r2 - c, h)], n, [mat, mat, cap or mat], lv, rnd=rnd)
        else: self.lathe([(r, 0), (r2, h)], n, [mat, cap or mat], lv, rnd=rnd)

    # ---- pipe along a polyline with rounded elbows
    def pipe(self, pts, r, n=(12, 6), mat="steel", bend=None, lv=0, collars=False, rnd=None):
        P = [Vector(p) for p in pts]
        bend = bend if bend is not None else r * 2.2
        path = [P[0]]
        steps = 5 if self.hi else 1
        for i in range(1, len(P) - 1):
            a, b = (P[i - 1] - P[i]), (P[i + 1] - P[i])
            d = min(bend, a.length * .45, b.length * .45)
            p0, p2 = P[i] + a.normalized() * d, P[i] + b.normalized() * d
            for s in range(steps + 1):
                t = s / steps
                path.append(p0 * (1 - t) ** 2 + P[i] * 2 * t * (1 - t) + p2 * t * t)
        path.append(P[-1])
        k = n[0] if self.hi else n[1]
        v, f = [], []
        up = None
        for i, p in enumerate(path):
            t = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
            if up is None:
                up = t.orthogonal().normalized()
            up = (up - t * up.dot(t)).normalized(); s = t.cross(up)
            for j in range(k):
                a = 2 * math.pi * j / k
                v.append(p + up * (r * math.cos(a)) + s * (r * math.sin(a)))
        for i in range(len(path) - 1):
            for j in range(k):
                q = (j + 1) % k
                f.append([i * k + j, i * k + q, (i + 1) * k + q, (i + 1) * k + j])
        f.append(list(range(k))[::-1]); f.append([(len(path) - 1) * k + j for j in range(k)])
        self.raw(v, f, mat, lv, rnd)
        if collars:
            for a, b in zip(P[:-1], P[1:]):
                if (b - a).length > r * 7:
                    m = frame((a + b) / 2, (b - a).orthogonal(), b - a)
                    with self.at(m, T(0, 0, -r * .8)):
                        self.cyl(r * 1.45, r * 1.6, (12, 6), "dark", c=r * .2, lv=1)

    # ---- loft through sections (lists of 3D points, same count, closed loops)
    def loft(self, secs, mat="dark", lv=0, rnd=None):
        n = len(secs[0]); v, f = [], []
        for s in secs: v += list(s)
        for k in range(len(secs) - 1):
            for i in range(n):
                j = (i + 1) % n
                f.append([k * n + i, k * n + j, (k + 1) * n + j, (k + 1) * n + i])
        f.append(list(range(n))[::-1]); f.append([(len(secs) - 1) * n + i for i in range(n)])
        # orient outwards
        c = sum((Vector(p) for p in v), Vector()) / len(v)
        vol = 0
        for q in f:
            a = Vector(v[q[0]]) - c
            for t in range(1, len(q) - 1):
                vol += a.dot((Vector(v[q[t]]) - c).cross(Vector(v[q[t + 1]]) - c))
        if vol < 0: f = [q[::-1] for q in f]
        self.raw(v, f, mat, lv, rnd)

    # ---- plate that follows a parametric surface S(u, v) -> (point, normal)
    def skin(self, S, u0, u1, v0, v1, h, base=-.03, c=.012, nu=1, nv=2, mat="paint", side=None, lv=1, rnd=None, skew=0.0, taper=None):
        side = side or mat
        v, f, m = [], [], []
        S0 = S
        if skew or taper:                       # swept or tapering plates in the surface's own coordinates
            ta, tb = taper or (u0, u1)

            def S(u, w):
                t = (w - v0) / (v1 - v0); s = (u - u0) / (u1 - u0)
                return S0(u0 + (ta - u0) * t + s * ((u1 - u0) * (1 - t) + (tb - ta) * t), w - skew * u)
        nu, nv = max(1, nu), max(1, nv)
        W = nu + 1

        def ring(e, z):
            p0 = S((u0 + u1) / 2, v0)[0]; p1 = S((u0 + u1) / 2, v1)[0]
            q0 = S(u0, (v0 + v1) / 2)[0]; q1 = S(u1, (v0 + v1) / 2)[0]
            ev = e / max((p1 - p0).length, 1e-5) * (v1 - v0); eu = e / max((q1 - q0).length, 1e-5) * (u1 - u0)
            for j in range(nv + 1):
                for i in range(nu + 1):
                    u = (u0 + eu) + (u1 - u0 - 2 * eu) * i / nu; w = (v0 + ev) + (v1 - v0 - 2 * ev) * j / nv
                    p, n = S(u, w)
                    yield p + n * z
        N = W * (nv + 1)
        if not self.hi and h < .06:                 # game mesh, thin plate: just the lid and one sloped skirt
            v += list(ring(0, -.004)); v += list(ring(c + h * .25, h))
            loop = [i for i in range(W)] + [W * j + nu for j in range(1, nv + 1)] + [W * nv + i for i in range(nu - 1, -1, -1)] + [W * j for j in range(nv - 1, 0, -1)]
            for j in range(nv):
                for i in range(nu):
                    a = W * j + i; f.append([N + a, N + a + 1, N + a + 1 + W, N + a + W]); m.append(mat)
            L = len(loop)
            for i in range(L):
                a, b = loop[i], loop[(i + 1) % L]; f.append([a, b, N + b, N + a]); m.append(mat)
            p, n = S((u0 + u1) / 2, (v0 + v1) / 2)
            a, b, d = (Vector(v[k]) for k in f[0][:3])
            if (b - a).cross(d - a).dot(n) < 0: f = [q[::-1] for q in f]
            self.raw(v, f, m, lv, rnd); return
        v += list(ring(0, base if self.hi else -.004)); v += list(ring(0, h - c)); v += list(ring(c, h))
        loop = [i for i in range(W)] + [W * j + nu for j in range(1, nv + 1)] + [W * nv + i for i in range(nu - 1, -1, -1)] + [W * j for j in range(nv - 1, 0, -1)]
        for j in range(nv):
            for i in range(nu):
                a = W * j + i
                f.append([2 * N + a, 2 * N + a + 1, 2 * N + a + 1 + W, 2 * N + a + W]); m.append(mat)
                f.append([a, a + W, a + W + 1, a + 1]); m.append(side)
        L = len(loop)
        for i in range(L):
            a, b = loop[i], loop[(i + 1) % L]
            f.append([a, b, N + b, N + a]); m.append(side)
            f.append([N + a, N + b, 2 * N + b, 2 * N + a]); m.append(mat)
        # surface orientation may be mirrored
        p, n = S((u0 + u1) / 2, (v0 + v1) / 2)
        a, b, d = (Vector(v[k]) for k in f[0][:3])
        if (b - a).cross(d - a).dot(n) < 0:
            f = [q[::-1] for q in f]
        self.raw(v, f, m, lv, rnd)

    # -------------------------------------------------------------- to Blender
    def objects(self, prefix, collection=None):
        coll = collection or bpy.context.scene.collection
        out = {}
        for name, b in self.bufs.items():
            if not b.f: continue
            me = bpy.data.meshes.new(prefix + name)
            me.from_pydata([tuple(p) for p in b.v], [], b.f)
            for mt in MATS:
                me.materials.append(bpy.data.materials.get("hp_" + mt) or bpy.data.materials.new("hp_" + mt))
            me.polygons.foreach_set("material_index", b.m)
            for nm, data in (("rnd", b.r), ("psize", b.s)):
                a = me.attributes.new(nm, "FLOAT", "FACE"); a.data.foreach_set("value", data)
            me.shade_smooth()
            me.set_sharp_from_angle(angle=math.radians(32))
            me.update()
            o = bpy.data.objects.new(prefix + name, me)
            coll.objects.link(o)
            out[name] = o
        return out
