"""Upgradeable structures (refinery, storage) and the ring deck: extra materials, helpers, and a build that bakes a library of
MODULES into one atlas and assembles the levels from placed copies of them.  Existing modules (hs, parts, bake) stay untouched.

A structure script gives NAME, MODULES {name: fn(kit)}, LEVELS {level: [(module, x, y, z, turn)]}, BUDGET {level: (LOD0..3)},
optional POINTS {module: {kind: [(x, y, z)]}}.  1 authoring unit = FACTOR game units.

structkit_a.py -- look  <script> <out prefix> <levels, or module names with +> <views>     high-poly preview
structkit_a.py -- count <script>                                                          triangles of the game meshes
structkit_a.py -- build <script> [geometry]                                               bake, LODs, FBX
structkit_a.py -- check <script>                                                          validate.py on the exported files
structkit_a.py -- show  <out.jpg> <what> [view] [zoom] [x,y,z]                            renders of the exported files"""
import os, sys, math, random, importlib, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
import numpy as np
from mathutils import Vector, Matrix, noise
import hs, pbrmats
from hs import *
import parts as P
from asm import *

FACTOR = 2.5
D = .26                                                   # height of the base deck, everything stands on it
CELL = 9.0                                                # modules are baked this far apart

# ------------------------------------------------------------------ extra materials (only added when this file is used)
EXTRA = {
    "rock":  ((.110, .082, .060), 0.0, .86, .0, .0), "ore": ((.215, .105, .052), .35, .66, .0, .0), "scorch": ((.120, .100, .085), 1.0, .46, .0, .0),
    "hot":   ((.030, .018, .012), 0.0, .80, .0, .0), "ember": ((.055, .040, .034), .5, .62, .0, .0), "warm": ((.02, .02, .02), 0.0, .3, .0, .0),
    "ingot": ((.420, .400, .360), 1.0, .33, .0, .0), "gold": ((.560, .330, .110), 1.0, .30, .0, .0),
}
for _n, _s in EXTRA.items():
    if _n not in hs.MATS: hs.MATS.append(_n); hs.M[_n] = len(hs.MATS) - 1
    pbrmats.SPEC[_n] = _s
_make = pbrmats.make


def make(mode="beauty", *a, **kw):
    """pbrmats.make plus molten metal: a bright melt under a broken dark crust."""
    _make(mode, *a, **kw)
    if mode in ("beauty", "normal"):
        for name in ("rock", "ore"):                       # coarse broken stone
            b = pbrmats.NB.__new__(pbrmats.NB); b.nt = bpy.data.materials["hp_" + name].node_tree; co = b.n("ShaderNodeTexCoord").outputs["Object"]
            bump = [q for q in b.nt.nodes if q.type == "BUMP"][0]; bump.inputs["Strength"].default_value = 1.0; bump.inputs["Distance"].default_value = .030
            b.l(b.add(b.noise(co, 16.0, 12, .68), b.mul(b.noise(co, 55.0, 6, .7), .35)), bump.inputs["Height"])
    if mode not in ("beauty", "emit"): return
    for name, lo, hi, amount in (("hot", (.62, .062, .004), (1.0, .30, .030), 1.0), ("ember", (.42, .030, .003), (.80, .10, .007), .55), ("warm", (1.0, .50, .16), (1.0, .62, .26), 1.0)):
        mt = bpy.data.materials["hp_" + name]; b = pbrmats.NB.__new__(pbrmats.NB); b.nt = mt.node_tree
        co = b.n("ShaderNodeTexCoord").outputs["Object"]
        a_, c_ = b.noise(co, 4.5, 6, .6), b.noise(co, 15.0, 5, .65)
        if name == "warm": em = b.mix(a_, lo, hi)
        else:
            crust = b.ss(b.add(a_, b.mul(b.m("SUBTRACT", c_, .5), .6)), .40, .56)
            em = b.scale(b.mix(b.ss(c_, .35, .65), lo, hi), b.mul(b.mixf(crust, 1.0, .16 if name == "hot" else .10), amount))
        if mode == "beauty":
            p = [q for q in b.nt.nodes if q.type == "BSDF_PRINCIPLED"][0]
            b.l(em, p.inputs["Emission Color"]); p.inputs["Emission Strength"].default_value = 4
        else:
            e = [q for q in b.nt.nodes if q.type == "EMISSION"][0]; b.l(em, e.inputs[0])


# ------------------------------------------------------------------ shape helpers
def pt(r, a): return (r * math.cos(math.radians(a)), r * math.sin(math.radians(a)))


def onc(r, a, z, lean=0.0):
    """Frame on a round wall at angle a: X along the wall, Y up, Z outwards."""
    c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
    return frame((r * c, r * s, z), (-s, c, 0), (c, s, lean))


def torus(k, R, r, z=0, n=(48, 20), m=(10, 5), mat="steel", lv=0):
    q = m[0] if k.hi else m[1]
    k.lathe([(R + r * math.cos(2 * math.pi * i / q), z + r * math.sin(2 * math.pi * i / q)) for i in range(q)], n, mat, lv, closed=True)


def band(k, r, z, h=.03, t=.02, mat="steel", n=(48, 16), lv=1):
    """Hoop round a cylinder."""
    k.lathe([(r - .01, z), (r + t, z + h * .15), (r + t, z + h * .85), (r - .01, z + h)], n, mat, lv, closed=True)


def wrap(k, r0, r1, z0, z1, n, mats, h=.024, gap=.012, nu=2, phase=0.0, skip=(), lv=0, c=.008):
    """Armour plates round a cone or cylinder."""
    da = 2 * math.pi / n; L = math.hypot(r1 - r0, z1 - z0); nz = (r0 - r1) / L; nr = (z1 - z0) / L

    def S(u, v):
        r = r0 + (r1 - r0) * (v - z0) / (z1 - z0)
        return Vector((r * math.cos(u), r * math.sin(u), v)), Vector((nr * math.cos(u), nr * math.sin(u), nz))
    g = gap / max(r0, r1); gz = gap * (z1 - z0) / L
    for i in range(n):
        if i in skip: continue
        u = math.radians(phase) + da * i
        k.skin(S, u + g, u + da - g, z0 + gz, z1 - gz, h, base=-.02, c=c, nu=nu if k.hi else max(1, nu - 1), nv=1, mat=mats[i % len(mats)] if isinstance(mats, (list, tuple)) else mats, lv=lv)


def railing(k, pts, h=.13, r=.0075, step=.22, lv=0):
    """Hand rail along a polyline."""
    p = [Vector(q) for q in pts]
    for a, b in zip(p[:-1], p[1:]):
        L = (b - a).length; n = max(1, round(L / step))
        for z, l in ((h, lv), (h * .55, 1)): k.pipe([a + Vector((0, 0, z)), b + Vector((0, 0, z))], r, (6, 3), "yellow" if z == h else "steel", lv=l)
        for i in range(n + 1): k.pipe([a + (b - a) * i / n, a + (b - a) * i / n + Vector((0, 0, h))], r * .9, (6, 3), "steel", lv=lv)


def ring_rail(k, R, z, h=.13, n=(40, 14), r=.009, posts=16):
    for q, l in ((h, 0), (h * .55, 1)): k.lathe([(R + r, z + q - r), (R + r, z + q + r), (R - r, z + q + r), (R - r, z + q - r)], n, "yellow" if q == h else "steel", l, closed=True)
    for i in range(posts):
        x, y = pt(R, 360 * i / posts); k.pipe([(x, y, z), (x, y, z + h)], r * .8, (6, 3), "steel")


def gallery(k, r0, r1, z, t=.035, n=(40, 14), mat="paint2", brackets=8, rail=True):
    """Round platform with brackets below and a rail."""
    k.lathe([(r1, z - t), (r1, z), (r0, z), (r0, z - t)], n, [mat, "dark", mat, mat], closed=True)
    for i in range(brackets):
        with k.at(Rz(360 * (i + .5) / brackets)):
            k.hull([(x, s * .014, q) for s in (-1, 1) for x, q in ((r0 - .02, z - t), (r1 - .03, z - t), (r0 - .02, z - t - (r1 - r0) * .9))], "dark", lv=1)
    if k.hi:
        for i in range(int((r1 - r0) / .035)):            # open grating
            rr = r0 + .02 + i * .035; k.lathe([(rr + .008, z), (rr + .008, z + .006), (rr, z + .006), (rr, z)], n, "steel", 1, closed=True)
    if rail: ring_rail(k, r1 - .015, z, posts=max(10, int(r1 * 26)))


def ladder(k, a, b, w=.07, out=(0, 1, 0)):
    a, b = Vector(a), Vector(b); s = (b - a).cross(Vector(out)).normalized() * w / 2; n = max(3, int((b - a).length / .045))
    for q in (-1, 1): k.pipe([a + s * q, b + s * q], .006, (6, 3), "steel", lv=1)
    for i in range(n):
        p = a + (b - a) * (i + .5) / n; k.pipe([p - s, p + s], .004, (5, 3), "steel", lv=1)


def beam(k, a, b, w=.05, h=.07, mat="paint2", lv=0, up=(0, 0, 1)):
    """I-beam between two points."""
    a, b = Vector(a), Vector(b); d = b - a; L = d.length
    u = Vector(up) if abs(d.normalized().dot(Vector(up))) < .95 else Vector((0, 1, 0))
    with k.at(frame(a, d.cross(u), d)):                    # local Z along the beam, X sideways, Y in the plane of up
        if not k.hi: k.box(w, h, L, 0, mat=mat, lv=lv); return
        k.box(w * .28, h * .8, L, 0, mat=mat, lv=lv)
        for s in (-1, 1):
            with k.at(T(0, s * h * .42, 0)): k.box(w, h * .16, L, .003, mat=mat, lv=lv)


def duct(k, pts, r, mat="paint2", hoops=.22, n=(20, 8), lv=0, bend=None, hoop="steel"):
    """Wide sheet-metal pipe with flanges at even distances."""
    k.pipe(pts, r, n, mat, bend=bend or r * 1.6, lv=lv)
    q = [Vector(p) for p in pts]
    for a, b in zip(q[:-1], q[1:]):
        L = (b - a).length; m = max(1, int(L / hoops))
        for i in range(m):
            with k.at(frame(a + (b - a) * (i + .5) / m, (b - a).orthogonal(), b - a)):
                k.lathe([(r * .96, -.012), (r + .018, -.012), (r + .018, .012), (r * .96, .012)], (n[0], 10), hoop, 1, closed=True)


def rock(k, r, seed, mat="rock", lv=0, squash=.8):
    """Broken lump of ore."""
    rnd = random.Random(seed); o = Vector((rnd.uniform(-90, 90), rnd.uniform(-90, 90), rnd.uniform(-90, 90)))
    st = Vector((rnd.uniform(.8, 1.25), rnd.uniform(.8, 1.2), squash)); cuts = [(Vector((rnd.gauss(0, 1), rnd.gauss(0, 1), rnd.gauss(0, 1))).normalized(), rnd.uniform(.52, .88)) for _ in range(11)]
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=4 if k.hi and r > .05 else 3 if k.hi else 1, radius=1)
    for v in bm.verts:
        p = v.co.normalized(); f = 1.0
        for n, d in cuts:                                  # flat broken faces
            c = p.dot(n)
            if c > .05: f = min(f, d / c)
        f += .085 * noise.fractal(p * 2.0 + o, .8, 2.2, 5) + .045 * noise.turbulence(p * 4.5 + o, 4, True) if k.hi else .02
        v.co = Vector((p.x * st.x, p.y * st.y, p.z * st.z)) * f * r
    bm.verts.index_update()
    k.raw([v.co.copy() for v in bm.verts], [[v.index for v in f.verts] for f in bm.faces], mat, lv); bm.free()


def heap(k, w, l, h, z=0.0, big=7, small=46, size=.10, seed=1, mats=("rock", "rock", "rock", "ore")):
    """Pile of ore in a w x l box: a bumpy mound with lumps on it."""
    f = lambda x, y: z + h * max(0.0, (1 - (2 * abs(x) / w) ** 2.2)) ** .6 * max(0.0, (1 - (2 * abs(y) / l) ** 2.2)) ** .6
    n = 24 if k.hi else 4; v = []; q = []
    for j in range(n + 1):
        for i in range(n + 1):
            x, y = -w / 2 + w * i / n, -l / 2 + l * j / n
            v.append((x, y, f(x * .96, y * .96) + (.35 * size * noise.fractal(Vector((x * 9 + seed, y * 9, seed)), .9, 2.1, 4) if k.hi else 0)))
    W = n + 1
    for j in range(n):
        for i in range(n): a = W * j + i; q.append([a, a + 1, a + 1 + W, a + W])
    o = len(v); loop = [i for i in range(W)] + [W * j + n for j in range(1, W)] + [W * n + i for i in range(n - 1, -1, -1)] + [W * j for j in range(n - 1, 0, -1)]
    v += [(v[i][0], v[i][1], z - .06) for i in loop]; L = len(loop)
    q += [[loop[i], o + i, o + (i + 1) % L, loop[(i + 1) % L]] for i in range(L)] + [[o + i for i in range(L)][::-1]]
    k.raw(v, q, "rock")
    rnd = random.Random(seed * 7 + 1)
    for i in range(big + small):
        b = i < big; r = size * (rnd.uniform(.85, 1.35) if b else rnd.uniform(.28, .62))
        x, y = rnd.uniform(-.42, .42) * w, rnd.uniform(-.42, .42) * l
        with k.at(T(x, y, f(x, y) + r * .15), Rz(rnd.uniform(0, 360)), Rx(rnd.uniform(-40, 40))): rock(k, r, seed * 100 + i, mats[i % len(mats)], 0 if b else 1)


def feet(k, x, y, a, w=.22):
    """Clamp that holds the edge of a base on the pad; local +Y points outwards."""
    with k.at(T(x, y, 0), Rz(a)):
        k.hull([(s * w / 2, yy, z) for s in (-1, 1) for yy, z in ((-.05, 0), (.13, 0), (.13, .05), (.03, .17), (-.05, .17))], "paint2")
        with k.at(T(0, .075, .0)): k.box(w * .5, .06, .11, .01, mat="yellow", lv=1)
        for s in (-1, 1):
            with k.at(T(s * w * .33, .09, .05)): k.cyl(.016, .03, 6, "steel", lv=1)


def base_plate(k, poly, tiles, edges=(), rim_ok=None, target=.24):
    """Machinery sandwich with a deck.  tiles: [(polygon, material, turn)], edges: outer edges (a, b), counter-clockwise, that get clamps, lamps and a warning strip."""
    slab(k, poly, 0, D - .035, core=.045, rimw=rim_ok or (lambda n, m: True), win=False)
    for p, m, a in tiles: deck(k, inset(ccw(p), .03), D - .035, target, m, "paint2", 0 if m == "team" else .22, angle=a, th=(.022, .032, .042), detail=.8)
    for a, b in edges:
        a, b = Vector((*a, 0)), Vector((*b, 0)); e = b - a; n = Vector((e.y, -e.x, 0)).normalized(); t = math.degrees(math.atan2(e.y, e.x))
        for q in (.24, .76): p = a + e * q; feet(k, p.x, p.y, math.degrees(math.atan2(n.y, n.x)) - 90)
        m = (a + b) / 2 - n * .055
        with k.at(T(m.x, m.y, D + .002), Rz(t)): k.box(e.length * .60, .055, .012, .003, mat="dark", lv=1)
        with k.at(T(m.x, m.y, D + .014), Rz(t)): P.hazard(k, e.length * .58, .045)
        for q in (.06, .94):
            p = a + e * q - n * .06
            with k.at(T(p.x, p.y, D)): P.lamp(k, .026)


def cabinet(k, w, l, h, mat="paint", face=True):
    """Machine housing with vents, hatches and a fan on top."""
    k.box(w, l, h, .022, .012, mat="paint2", corner=min(w, l) * .12)
    k.plate(rrect(w * .90, l * .90, min(w, l) * .12), h - .01, h + .028, .012, mat=mat, side="paint2", c_lo=False)
    with k.at(T(0, 0, h + .028)):
        if w > l:
            with k.at(T(-w * .22, 0, 0)): P.fan(k, min(w * .2, l * .34), .04)
            with k.at(T(w * .22, 0, 0)): P.vent(k, w * .34, l * .6, .03, lv=1)
        else:
            with k.at(T(0, -l * .22, 0)): P.fan(k, min(l * .2, w * .34), .04)
            with k.at(T(0, l * .22, 0)): P.vent(k, w * .6, l * .34, .03, lv=1)
    if face:
        for a, q, u in ((0, l, w), (90, w, l), (180, l, w), (270, w, l)):
            with k.at(Rz(a), T(0, -q / 2 - .002, h * .5), Rx(90)):
                if u > .25:
                    with k.at(T(-u * .20, 0, 0)): P.vent(k, u * .34, h * .5, .022, lv=1)
                    with k.at(T(u * .20, 0, 0)): P.hatch(k, min(u * .32, .22), h * .62, .018, mat)
                else: P.vent(k, u * .6, h * .5, .02, lv=1)


# ------------------------------------------------------------------ build: modules -> atlas -> levels
def log(*a): print("  ", *a, flush=True)


def cells(mod):
    c = getattr(mod, "CELL_", CELL); return {n: Vector(((i % 7) * c, (i // 7) * c, 0)) for i, n in enumerate(mod.MODULES)}


class KitA(hs.Kit):
    def lathe(self, prof, n=(32, 16), mats="steel", lv=0, closed=False, **kw):
        if closed and isinstance(mats, list): mats = mats + [mats[-1]] * (len(prof) - len(mats))          # the closing face takes the last material
        if not self.hi and isinstance(n, tuple) and n[1] >= 10: n = (n[0], round(n[1] * self.round))          # smoother outlines where the budget allows
        super().lathe(prof, n, mats, lv, closed, **kw)


def kit(mod, mode, only=None, at_origin=False):
    pbrmats.SPEC.update(getattr(mod, "SPEC", {}))          # other paint for this asset
    k = KitA(mode, 3, getattr(mod, "FINE", None)); k.rim_lo = .05; k.tile_bevel = False; k.round = getattr(mod, "ROUND", 1)
    for n, off in cells(mod).items():
        if only and n not in only: continue
        k.group(n); k.rng = random.Random(n)
        with k.at(Matrix() if at_origin else Matrix.Translation(off)): mod.MODULES[n](k)
        assert len(k.stack) == 1
    return k


def matrix(p):
    m, x, y, z, a = p[:5]; s = p[5] if len(p) > 5 else 1
    return T(x, y, z) @ Rz(a) @ Sc(s)


def points(mod, level):
    """Empties of one level: Smoke, Smoke.001, ..."""
    out = {}
    for p in mod.LEVELS[level]:
        for kind, ps in getattr(mod, "POINTS", {}).get(p[0], {}).items():
            for q in ps:
                i = sum(n.split(".")[0] == kind for n in out); out[kind if not i else "%s.%03d" % (kind, i)] = matrix(p) @ Vector(q)
    return out


def far_shape(*parts):
    """Simple shape for the distance.  parts: ("p", profile, sides[, x, y]) turned body, ("b", x0, x1, y0, y1, z0, z1) box, ("t", points, radius) three-sided pole."""
    def fn(k):
        for q in parts:
            if q[0] == "p":
                with k.at(T(*(q[3:5] or (0, 0)), 0)): k.lathe(q[1], (40, q[2]), "paint")
            elif q[0] == "b": k.plate([(q[1], q[3]), (q[2], q[3]), (q[2], q[4]), (q[1], q[4])], q[5], q[6], 0)
            else: k.pipe(q[1], q[2], (6, 3), "paint")
    return fn


def tri_arrays(me):
    n = len(me.polygons); co = np.empty(len(me.vertices) * 3); me.vertices.foreach_get("co", co)
    lv = np.empty(n * 3, np.int64); me.loops.foreach_get("vertex_index", lv); uv = np.empty(n * 6); me.uv_layers[0].data.foreach_get("uv", uv)
    return co.reshape(-1, 3), lv.reshape(-1, 3), uv.reshape(-1, 3, 2)


def mesh_from(name, co, tri, uv):
    used, inv = np.unique(tri, return_inverse=True)
    me = bpy.data.meshes.new(name); me.from_pydata(co[used].tolist(), [], inv.reshape(-1, 3).tolist()); me.uv_layers.new(name="UVMap").data.foreach_set("uv", uv.ravel())
    return me


def far_lods(jobs):
    """Like bake.far_lod, for scenes with very many parts: every part is cut out once and reduced on its own.
    jobs: [(name, target, object with the parts to reduce or None, mesh that stays as it is or None)]"""
    import bake as B
    tmp = bpy.data.objects.new("tmp", bpy.data.meshes.new("t")); bpy.context.scene.collection.objects.link(tmp); md = tmp.modifiers.new("d", "DECIMATE"); md.use_collapse_triangulate = True
    out = []; known = {}
    for name, target, whole, fixed in jobs:
        if whole and whole.name not in known:
            full = B.cull_hidden; B.cull_hidden = lambda bm: cull_hidden(bm, 5, 16); area, faces = B.islands(whole); B.cull_hidden = full; log("parts", len(area)); co, tri, uv = tri_arrays(whole.data)
            known[whole.name] = area, faces, [mesh_from("p", co, tri[f], uv[f]) if a > 0 else None for a, f in zip(area, faces)], {}, \
                [len(f) > 60 and a < .22 * float(((co[tri[f].ravel()].max(0) - co[tri[f].ravel()].min(0)) ** 2).sum()) for a, f in zip(area, faces)]
        area, faces, piece, cache, thin = known[whole.name] if whole else ([], [], [], {}, [])

        def reduced(i, want):
            n = len(piece[i].polygons); w = max(int(round(want / 2) * 2), 12)
            if n <= w: return piece[i]
            if (i, w) not in cache:
                tmp.data = piece[i]; md.ratio = w / n; dg = bpy.context.evaluated_depsgraph_get(); dg.update()
                cache[i, w] = bpy.data.meshes.new_from_object(tmp.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
            return cache[i, w]
        if whole and fixed:                                # simple shapes only, when they fill the budget by themselves
            bm = bmesh.new(); bm.from_mesh(fixed); B.cull_hidden(bm, 6, 24); print("  ", name, "simple shapes", len(bm.faces), "of", target, flush=True)
            if len(bm.faces) > .97 * target: whole, area = None, []
            bm.free()
        big = .005 * sum(area); round_min = 44 if target > 800 else 26; best = None; share = .8; lo, hi = 0.0, None; nfix = len(fixed.polygons) if fixed else 0

        def wanted(k):
            out = {}
            for i, a in enumerate(area):
                want = k * a ** .6
                if thin[i]:
                    if name[-1] != "1": continue
                    want = max(want, .5 * len(faces[i]))
                elif a > big and len(faces[i]) > 120: want = max(want, round_min)
                if want >= 6 and piece[i]: out[i] = want
            return out

        def solve(goal):                                   # factor at which about that many faces are put together, hidden ones included
            f = lambda k: nfix + sum(min(len(piece[i].polygons), max(12, w)) for i, w in wanted(k).items()); u, v = 0.0, 1.0
            while f(v) < goal and v < 1e7: v *= 2
            for _ in range(24): m = (u + v) / 2; u, v = (m, v) if f(m) < goal else (u, m)
            return u
        aim = .97 * target
        for attempt in range(9 if whole else 1):
            bm = bmesh.new()
            if fixed: bm.from_mesh(fixed)
            if whole:
                for i, w in wanted(solve(aim / share)).items(): bm.from_mesh(reduced(i, w))
            raw = len(bm.faces); B.cull_hidden(bm, 6, 24); n = len(bm.faces)
            if whole: print("  ", name, "attempt", attempt + 1, raw, "->", n, "of", target, flush=True)
            elif n > target: print("  ", name, "simple shapes alone need", n, "of", target)
            if n <= target or not whole:
                if not best or n > len(best.faces): best, bm = bm, best
                if bm: bm.free()
                if not whole or n > .92 * target or attempt >= 4: break
            else:
                bm.free()
                if attempt >= 1 and not best: round_min = max(12, round_min * .7)                  # the minimum per part alone may be over the budget
            share = max(.05, share * (n / max(1, aim)) ** .9 if raw > .9 * aim / share else n / raw)
        assert best, name + ": no reduction fits %d triangles" % target
        me = bpy.data.meshes.new(name); best.to_mesh(me); best.free(); me.shade_smooth(); me.set_sharp_from_angle(angle=math.radians(50))
        o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); out.append(o)
    bpy.data.objects.remove(tmp)
    return out


def strip_flat(me, z):
    """Copy of a module without the closed parts that stay below height z."""
    bm = bmesh.new(); bm.from_mesh(me); seen = set(); dead = []
    for f in bm.faces:
        if f in seen: continue
        todo = [f]; seen.add(f); part = []
        while todo:
            q = todo.pop(); part.append(q)
            for v in q.verts:
                for g in v.link_faces:
                    if g not in seen: seen.add(g); todo.append(g)
        if max(v.co.z for q in part for v in q.verts) <= z: dead += part
    bmesh.ops.delete(bm, geom=dead, context="FACES"); r = bpy.data.meshes.new(me.name + "_s"); bm.to_mesh(r); bm.free()
    return r


def assemble(parts, placed, off):
    """One mesh from placed copies of the modules."""
    bm = bmesh.new()
    for p in placed:
        me = parts[p[0]].copy(); me.transform(matrix(p) @ Matrix.Translation(-off[p[0]])); bm.from_mesh(me); bpy.data.meshes.remove(me)
    return bm


def per_module(o, names):
    """Mesh per module, from the face attribute grp."""
    out = {}
    for i, n in enumerate(names):
        bm = bmesh.new(); bm.from_mesh(o.data); g = bm.faces.layers.int["grp"]
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f[g] != i], context="FACES")
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")          # left over from dissolved slivers
        me = bpy.data.meshes.new("m_" + n); bm.to_mesh(me); bm.free(); out[n] = me
    return out


def drop_soles(low):
    """Undersides that stand on the deck or on the pad are never seen."""
    bm = bmesh.new(); bm.from_mesh(low.data); n = len(bm.faces); bm.normal_update()
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.normal.z < -.95 and max(v.co.z for v in f.verts) < .012], context="FACES")
    log("soles removed", n - len(bm.faces)); bm.to_mesh(low.data); bm.free()


def cull_hidden(bm, most=48, rays=40, keep=False):
    """bake.cull_hidden with more samples on large faces: of those often only a sliver is visible."""
    from mathutils.bvhtree import BVHTree
    bm.faces.ensure_lookup_table(); bm.normal_update(); bvh = BVHTree.FromBMesh(bm); dirs = []; dead = []
    for i in range(rays):
        z = 1 - (i + .5) / rays; a = i * 2.399963; r = math.sqrt(1 - z * z); dirs.append((r * math.cos(a), r * math.sin(a), z))

    def seen(f):
        n = f.normal; t = n.orthogonal().normalized(); b = n.cross(t); a, c, d = (v.co for v in f.verts)
        way = [t * x + b * y + n * z for x, y, z in dirs]; need = int(max((a - c).length, (c - d).length, (d - a).length) / .07) + 2; m = max(2, min(most, need))
        if keep and need > 1.6 * most: return True         # too large for a quick test: better one face too many than a hole
        for i in range(m):
            for j in range(m - i):
                p = a + (c - a) * ((i + .33) / m) + (d - a) * ((j + .33) / m) + n * .0008
                if any(bvh.ray_cast(p, q, 60)[0] is None for q in way): return True
        return False
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.normal.length < .5 or not seen(f)], context="FACES")


FAR_AT = Vector((0, 200, 0)); FAR_SCALE = .55             # proxies are baked beside the modules, with fewer texels


LAMP = {"window": 2.0, "glow": 5.0, "warm": 12.0, "hot": 4.0, "ember": 1.0, "vcore": 1.7, "vcyan": 4.0, "vviolet": 4.0}      # brightness in the light pass, others 9


def lit(hi, parts, mod, size, data):
    """Light of the lamps, tubes and windows on their surroundings, added to the emission map.  LIT: modules that get it, LITK strength,
    LITX {module: fn(kit)}: further light sources that stand near the module in the finished model."""
    import bake as B
    names = [n for n in parts if n.rstrip("~^") in getattr(mod, "LIT", ())]
    if not names: return
    pbrmats.make("base"); sc = bpy.context.scene; vl = bpy.context.view_layer; t0 = time.time(); em = {**pbrmats.EMIT, "warm": (1.0, .56, .21), "hot": (1.0, .2, .02), "ember": (.7, .07, .005), "vcore": (.62, .15, 1.0)}
    for name in hs.MATS:
        nt = bpy.data.materials["hp_" + name].node_tree; e = [q for q in nt.nodes if q.type == "EMISSION"][0]; out = [q for q in nt.nodes if q.type == "OUTPUT_MATERIAL"][0]
        if name in em:
            for l in list(e.inputs[0].links): nt.links.remove(l)
            e.inputs[0].default_value = (*em[name], 1); e.inputs[1].default_value = LAMP.get(name, 9.0)
        else:
            d = nt.nodes.new("ShaderNodeBsdfDiffuse")
            if e.inputs[0].links: nt.links.new(e.inputs[0].links[0].from_socket, d.inputs[0])
            else: d.inputs[0].default_value = e.inputs[0].default_value
            nt.links.new(d.outputs[0], out.inputs[0])
    more = []
    for n in names:
        fn = getattr(mod, "LITX", {}).get(n)
        if fn:
            k = KitA("hi", 3); k.group("x_" + n); fn(k); o = k.objects("lx_")["x_" + n]; o.location = hi[n].location if hi[n].location.length else cells(mod)[n]; more.append(o)
    im = bpy.data.images.new("bk_lit", size, size, alpha=True, float_buffer=True); im.colorspace_settings.name = "Non-Color"; im.pixels.foreach_set(np.zeros(size * size * 4, np.float32))
    tgt = parts[names[0]].data.materials[0].node_tree; [q for q in tgt.nodes if q.type == "TEX_IMAGE"][0].image = im; keep = sc.cycles.samples; sc.cycles.samples = 160; sc.cycles.sample_clamp_indirect = 4
    for n in names:
        o = parts[n]
        for x in [q for q in vl.objects if q]: x.select_set(False)
        o.hide_render = False; hi[n].select_set(True); o.select_set(True); vl.objects.active = o
        bpy.ops.object.bake(type="DIFFUSE", pass_filter={"DIRECT", "INDIRECT", "COLOR"}); o.hide_render = True
    a = np.empty(size * size * 4, np.float32); im.pixels.foreach_get(a); a = a.reshape(size, size, 4)[..., :3]
    data["emit"] = (data["emit"].astype(np.float32) + np.maximum(0, np.minimum(a, 1.0) * getattr(mod, "LITK", .5) - .004)).astype(np.float16)
    bpy.data.images.remove(im); sc.cycles.samples = keep
    for o in more: bpy.data.objects.remove(o)
    log("light pass %.0fs" % (time.time() - t0))


def build(modname, geometry_only=False, size=4096, samples=20):
    """FAR {module: fn}: simple shape that replaces everything of a module below height FLAT in far LODs; it gets its own bake of the whole detail.
    FAR3 {module: fn}: shape for the tall parts, used in LOD3 only.  EARLY: modules that use their FAR shape from LOD1 on.
    FAR2: modules that use their FAR3 shape from LOD2 on (lattice cranes)."""
    import bake as B, validate as V
    B.cull_hidden = cull_hidden; final = B.OUT; B.OUT = os.path.join(final, "..", "staging"); os.makedirs(B.OUT, exist_ok=True); lines = []
    mod = importlib.import_module(modname); pbrmats.make = getattr(mod, "MAKE", make); t0 = time.time(); soles = getattr(mod, "SOLES", True); D0 = getattr(mod, "FLAT", D + .03)
    FAR, FAR3, EARLY, FAR2 = getattr(mod, "FAR", {}), getattr(mod, "FAR3", {}), getattr(mod, "EARLY", ()), getattr(mod, "FAR2", ())
    bpy.ops.wm.read_factory_settings(use_empty=True)
    kh, kl = kit(mod, "hi"), kit(mod, "lo"); off = cells(mod)
    for tag, fns in (("~", FAR), ("^", FAR3)):
        for n, fn in fns.items():
            kl.group(n + tag); off[n + tag] = off[n] + FAR_AT * (1 if tag == "~" else 2)
            with kl.at(Matrix.Translation(off[n + tag])): fn(kl)
    log(modname, "high tris", sum(len(p) - 2 for b in kh.bufs.values() for p in b.f))
    low, names, whole = B.join_low(kl, mod.NAME)
    if soles: drop_soles(low)

    exact = np.empty(len(low.data.vertices) * 3, np.float32); low.data.vertices.foreach_get("co", exact)
    shrunk = exact.reshape(-1, 3).copy(); g = low.data.attributes["grp"].data
    for p in low.data.polygons:
        n = names[g[p.index].value]
        if n[-1] in "~^":
            for v in p.vertices: shrunk[v] = np.array(off[n]) + (exact.reshape(-1, 3)[v] - np.array(off[n])) * FAR_SCALE
    low.data.vertices.foreach_set("co", shrunk.ravel()); B.unwrap(low, size, getattr(mod, "BOTTOM", .5))
    low.data.vertices.foreach_set("co", exact); low.data.update()                              # bit for bit, rebuild_whole looks the faces up by position
    uv = np.empty(len(low.data.loops) * 2, np.float32); low.data.uv_layers[0].data.foreach_get("uv", uv); uvf = os.path.join(B.OUT, mod.NAME + "_uv.npy")
    if geometry_only:
        old = np.load(uvf); assert len(old) == len(uv) and np.abs(old - uv).max() < 1e-4, "the atlas changed: do a full bake"
    else: np.save(uvf, uv)
    log("unwrapped %.0fs" % (time.time() - t0), "UV overlap in the library %.2f%%, atlas use %.0f%%" % tuple(100 * q for q in V.overlap(low.data)))
    if not geometry_only:
        hi = kh.objects("hi_"); parts = B.split_groups(low, names); low.hide_render = True; extra = []
        if soles:
            for y in (0, 200, 400):
                fl = bpy.data.meshes.new("floor"); fl.from_pydata([(-9, y - 9, -.001), (99, y - 9, -.001), (99, y + 99, -.001), (-9, y + 99, -.001)], [], [(0, 1, 2, 3)])
                fo = bpy.data.objects.new("floor", fl); bpy.context.scene.collection.objects.link(fo); extra.append(fo)
        data = B.bake(hi, {n: o for n, o in parts.items() if n[-1] not in "~^"}, mod, size, 1, samples, getattr(mod, "CAGE", .05)); lit(hi, {n: o for n, o in parts.items() if n[-1] not in "~^"}, mod, size, data)
        if FAR or FAR3:
            hf = {}
            for n in list(FAR) + list(FAR3): 
                for t in "~^":
                    if n + t in parts:
                        c = bpy.data.objects.new("hf_" + n + t, hi[n].data); c.location = off[n + t] - off[n]; bpy.context.scene.collection.objects.link(c); hf[n + t] = c
            d2 = B.bake(hf, {n: o for n, o in parts.items() if n in hf}, mod, size, 1, samples, .30); lit(hf, {n: o for n, o in parts.items() if n in hf}, mod, size, d2); cov = d2.pop("cov")
            for m in d2: data[m][cov] = d2[m][cov]
            data["cov"] |= cov; extra += list(hf.values()); del d2
        for o in list(parts.values()) + list(hi.values()) + extra: bpy.data.objects.remove(o)
        B.write_textures(data, mod.NAME, 1, getattr(mod, "TEX", size)); del data
    w = B.rebuild_whole(low, whole)
    near, far = per_module(low, names), per_module(w, names)
    for o in (low, w): bpy.data.objects.remove(o)
    for n in FAR: far[n + "-"] = strip_flat(far[n], D0); off[n + "-"] = off[n]
    link = lambda name, bm: (lambda me: (bm.to_mesh(me), bm.free(), bpy.context.scene.collection.objects.link(bpy.data.objects.new(name, me)), bpy.data.objects[name])[-1])(bpy.data.meshes.new(name))
    pick = lambda placed, f: [(q, *p[1:]) for p in placed for q in f(p[0])]
    for lv, placed in mod.LEVELS.items():
        n = mod.NAME + ("_L%d" % lv if len(mod.LEVELS) > 1 else ""); t = mod.BUDGET[lv]
        bm = assemble(near, placed, off); B.cull_hidden(bm, 9, 24, True); a = len(bm.faces); log("LOD0", a); o = link(n + "_LOD0", bm); me = o.data; ls = [o]
        bpy.context.view_layer.update()
        sets = {1: (lambda m: [m + "-"] if m in EARLY else [m], lambda m: [m + "~"] if m in EARLY else []), 2: (lambda m: [] if m in FAR2 else [m + "-"] if m in FAR else [m], lambda m: [m + "~"] if m in FAR else [m + "^"] if m in FAR2 else []),
                3: (lambda m: [] if m in FAR or m in FAR3 else [m], lambda m: [m + q for q, d in (("~", FAR), ("^", FAR3)) if m in d])}
        jobs = []
        for i in (1, 2, 3):
            real, fixed = (pick(placed, f) for f in sets[i]); fx = None
            if fixed: b = assemble(far, fixed, off); fx = bpy.data.meshes.new("fx"); b.to_mesh(fx); b.free()
            jobs.append((n + "_LOD%d" % i, min(t[i], int(a * (1, .5, .2, 1)[i])) if soles else t[i], link("far%d" % i, assemble(far, real, off)) if real else None, fx))
        ls += far_lods(jobs)
        for j in jobs: 
            if j[2]: bpy.data.objects.remove(j[2])
        log(n, "joined", a, "LODs", [len(q.data.polygons) for q in ls], "radius %.2f top %.2f game units" % (max(v.co.xy.length for v in me.vertices) * FACTOR, max(v.co.z for v in me.vertices) * FACTOR), "%.0fs" % (time.time() - t0))
        B.export(n, ls, points(mod, lv))
        lines.append("DONE %s.fbx  maps %s_*.png  triangles %s" % (n, mod.NAME, "/".join(str(len(q.data.polygons)) for q in ls)))
        for q in list(bpy.data.objects): bpy.data.objects.remove(q)
        for m in list(bpy.data.materials): bpy.data.materials.remove(m)
    # hand over all files of the asset together; its DONE lines are gone while they change
    rd = os.path.join(final, "README.txt"); keep = [l for l in open(rd).read().splitlines() if not l.startswith("DONE " + mod.NAME)]
    open(rd, "w").write("\n".join(keep) + "\n")
    for f in os.listdir(B.OUT):
        if f.startswith(mod.NAME) and f[-4:] in (".fbx", ".png"): os.replace(os.path.join(B.OUT, f), os.path.join(final, f))
    open(rd, "w").write("\n".join(keep + lines) + "\n"); log("delivered")


def backfaces_above(me):
    """validate.backfaces without the cameras below the horizon."""
    from mathutils.bvhtree import BVHTree
    v = [x.co.copy() for x in me.vertices]; bvh = BVHTree.FromPolygons(v, [tuple(p.vertices) for p in me.polygons]); up = 1          # Y is up in the file
    lo, hi = Vector([min(p[i] for p in v) for i in range(3)]), Vector([max(p[i] for p in v) for i in range(3)]); c, r = (lo + hi) / 2, (hi - lo).length; bad = tot = 0
    for i in range(24):
        e = math.radians((8, 35, 65)[i % 3]); a = i * math.pi / 12; q = [math.cos(e) * math.cos(a), math.cos(e) * math.sin(a)]; q.insert(up, math.sin(e)); d = Vector(q); s = d.orthogonal().normalized(); t = d.cross(s)
        for x in range(48):
            for y in range(48):
                h = bvh.ray_cast(c + d * r + s * r * ((x + .5) / 48 - .5) + t * r * ((y + .5) / 48 - .5), -d)
                if h[0]: tot += 1; bad += h[1].dot(d) < 0
    return bad / max(1, tot)


def check(modname):
    """validate.py for every level.  Copies of one module share their texels on purpose, so overlap is tested on the library while building."""
    import validate as V, tempfile
    mod = importlib.import_module(modname); src = V.OUT; tmp = tempfile.mkdtemp(); V.OUT = tmp; ok = True; real = V.overlap
    V.overlap = lambda me: (0.0, real(me)[1])
    readme = open(os.path.join(src, "README.txt")).read(); low = .4
    if getattr(mod, "SOLES", True):                         # stands on a pad, open below: look from the horizon and from above only; share of LOD1, LOD2 as built
        low = .3; V.backfaces = backfaces_above
    for lv, placed in mod.LEVELS.items():
        n = mod.NAME + ("_L%d" % lv if len(mod.LEVELS) > 1 else ""); b = mod.BUDGET[lv]; e = list(points(mod, lv))
        if low == .3:
            n0 = int(readme.split("DONE %s.fbx" % n)[1].split("triangles ")[1].split("/")[0]); b = (b[0], min(b[1], .5 * n0) * b[0] / n0, min(b[2], .2 * n0) * b[0] / n0, b[3])
        os.link(os.path.join(src, n + ".fbx"), os.path.join(tmp, n + ".fbx"))
        for s in ("BaseColor", "Normal", "Mask", "Emission"): os.link(os.path.join(src, "%s_%s.png" % (mod.NAME, s)), os.path.join(tmp, "%s_%s.png" % (n, s)))
        V.rules = lambda name: dict(share=(b[1] / b[0], b[2] / b[0]), lod3=b[3] + 20, tex=getattr(mod, "TEX", 2048), empties=e, head=False, team=(.05, .30), lod0=(b[0] * low, b[0] * 1.1))
        ok &= V.check(n)
    print("ALL PASS" if ok else "SOME CHECKS FAILED")


# ------------------------------------------------------------------ previews
VIEWS = {"g": (58, 35, 1.0), "q": (30, 40, 1.0), "b": (32, 215, 1.0), "t": (89, 0, 1.0), "n": (34, 150, 1.0), "e": (12, 20, 1.0)}


def look(modname, out, what, views):
    import studio as S
    mod = importlib.import_module(modname); pbrmats.make = getattr(mod, "MAKE", make)
    S.setup(samples=48)
    single = "+" in what or what in mod.MODULES
    lvs = [] if single else [int(c) for c in what.split(",")]
    need = [q for q in what.split("+") if q] if single else {p[0] for l in lvs for p in mod.LEVELS[l]}
    k = kit(mod, "hi", need, True); obs = k.objects("hi_")
    kl = kit(mod, "lo", need, True); c = {n: sum(len(p) - 2 for p in b.f) for n, b in kl.bufs.items() if b.f}
    print("lo tris", c, "hi", sum(len(p) - 2 for b in k.bufs.values() for p in b.f))
    pbrmats.make("beauty", "blue", ao_dist=.9); coll = bpy.context.scene.collection
    for o in obs.values(): coll.objects.unlink(o)

    def put(n, m):
        o = bpy.data.objects.new(n, obs[n].data); o.matrix_world = m; coll.objects.link(o); return o
    placed = []
    if single:
        x = 0
        for n in need:
            bb = [Vector(q) for q in obs[n].bound_box]; w = max(q.x for q in bb) - min(q.x for q in bb); x += w / 2
            placed.append(put(n, T(x - (max(q.x for q in bb) + min(q.x for q in bb)) / 2, 0, 0))); x += w / 2 + .35
    else:
        for i, l in enumerate(lvs):
            print("level", l, "lo tris", sum(c[p[0]] for p in mod.LEVELS[l]))
            for p in mod.LEVELS[l]: placed.append(put(p[0], T((i - (len(lvs) - 1) / 2) * 7.6, 0, 0) @ matrix(p)))
    fl = bpy.data.meshes.new("pad"); s = 60; fl.from_pydata([(-s, -s, -.002), (s, -s, -.002), (s, s, -.002), (-s, s, -.002)], [], [(0, 1, 2, 3)]); fm = bpy.data.materials.new("pad"); fm.use_nodes = True
    q = fm.node_tree.nodes["Principled BSDF"].inputs; q["Base Color"].default_value = (.028, .030, .034, 1); q["Roughness"].default_value = .6; fl.materials.append(fm)
    if getattr(mod, "SOLES", True): coll.objects.link(bpy.data.objects.new("pad", fl))
    if os.environ.get("RTS_FIT"):                          # folder|fbx|maps|scale|height: a finished ship on the slip
        d_, n_, t_, q_, z_ = os.environ["RTS_FIT"].split("|"); finished(n_, t_, (0, 0, float(z_)), 330, float(q_), folder=d_)
    bpy.context.view_layer.update()
    pts = [o.matrix_world @ Vector(q) for o in placed for q in o.bound_box]; lo, hi = (Vector([f(p[i] for p in pts) for i in range(3)]) for f in (min, max)); mid = (lo + hi) / 2
    for v in views.split(","):
        z = float(v[1:] or 1) if len(v) > 1 else 1.0; pitch, head, f = VIEWS[v[0]]; wide = max(hi.x - lo.x, hi.y - lo.y, (hi.z - lo.z) * 1.2)
        res = (1900, 760) if len(lvs) > 2 else (1500, 1100)
        S.shoot("%s_%s.jpg" % (out, v), tuple(mid), wide * (1.05 if len(lvs) > 2 else 1.25) * f / z, pitch, 0 if len(lvs) > 2 else head, res)


def finished(fbx, tex, loc=(0, 0, 0), heading=0, scale=1.0, lod=0, folder=None, team="blue"):
    """Loads an exported model with its baked maps into the scene, axes as authored.  heading: degrees clockwise."""
    import present as R
    keep = R.OUT, R.TEXDIR
    if folder: R.OUT = R.TEXDIR = folder
    game = R.game_material; R.game_material = lambda name, t: bpy.data.materials.get("gm_" + tex + t) or game(tex, t)
    root, new = R.load(fbx, team, loc, -heading, lod, scale)
    R.game_material = game; R.OUT, R.TEXDIR = keep
    return new


def show(out, what, view="g", zoom="1", centre="0,0,0"):
    """Renders exported files.  what: Refinery | Storage (line-up of the levels), lods:<fbx>:<maps>, ring, city, or beside:<fbx>:<maps> (next to Station_T1)."""
    import studio as S
    S.setup(samples=64); f = FACTOR; models = os.path.join(S.ROOT, "Assets", "Game", "Art", "Models"); pitch, head, _ = VIEWS[view]; c = tuple(float(q) for q in centre.split(",")); res = (1900, 1000)
    if what in ("Refinery", "Storage"):
        for i in range(5): finished("Struct_%s_L%d" % (what, i + 1), "Struct_" + what, ((i - 2) * 18.5, 0, 0), 0, f)
        width = 94; res = (1900, 620); c = (0, 0, 3); head = 0
    elif what.startswith("lods:"):
        n, t = what.split(":")[1:]; w = 90 if n == "Station_Capital" else 240 if "Capital" in n else 130 if n.startswith("Station_") else 20
        for i in range(4): finished(n, t, ((i - 1.5) * w, 0, 0), 0, f, i)
        width = w * 4.1; res = (1900, 620); head = 0
    elif what.startswith("one:"):
        n, t = what.split(":")[1:]; finished(n, t, scale=f); width = 22 if n.startswith("Struct") else 100 if n == "Station_Capital" else 150
    elif what.startswith("capital"):                       # whole base; capital|<folder>|<fbx>|<maps>|<scale> puts a ship on the slip
        finished("Station_Capital", "Station_Capital", scale=f); finished("Station_CapitalRing", "Station_CapitalRing", scale=f); width = 260
        if "|" in what: d_, n, t, q = what.split("|")[1:]; finished(n, t, (0, 0, 5.0), 330, float(q), folder=d_)
    elif what.startswith("beside:"):
        n, t = what.split(":")[1:]; finished("Station_T1", "Station_T1", (-27, 0, 0), 0, 3.4, folder=models); finished(n, t, (14, 0, 0), 0, f); width = 78; c = (-10, 0, 2)
    else:
        finished("Station_Ring", "Station_Ring", scale=f); width = 150
        if what == "city":
            finished("Station_T1", "Station_T1", (0, 0, 0), 0, 3.4, folder=models)
            for a in range(0, 360, 60): finished(("Turret_Laser", "Turret_Flak", "Turret_Missile")[a // 60 % 3], ("Turret_Laser", "Turret_Flak", "Turret_Missile")[a // 60 % 3], (46 * math.sin(math.radians(a)), 46 * math.cos(math.radians(a)), 0), a, 1.6, folder=models)
            for a, n, l in ((30, "Refinery", 5), (150, "Storage", 5), (90, "Refinery", 2), (210, "Storage", 3), (270, "Refinery", 3)):
                if os.path.exists(os.path.join(os.environ["RTS_ART_OUT"], "Struct_%s_L%d.fbx" % (n, l))): finished("Struct_%s_L%d" % (n, l), "Struct_" + n, (46 * math.sin(math.radians(a)), 46 * math.cos(math.radians(a)), 0), a, f)
    S.shoot(out, c, width / float(zoom), pitch, head, res)


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]
    sys.modules["structkit_a"] = sys.modules["__main__"]     # the scripts import this very module
    if a[0] == "look": look(*a[1:])
    elif a[0] == "build": build(a[1], "geometry" in a)
    elif a[0] == "check": check(a[1])
    elif a[0] == "show": show(*a[1:])
    elif a[0] == "count":
        mod = importlib.import_module(a[1]); kl = kit(mod, "lo"); c = {n: sum(len(p) - 2 for p in b.f) for n, b in kl.bufs.items() if b.f}
        print(c); [print("level", l, sum(c[p[0]] for p in q)) for l, q in mod.LEVELS.items()]
