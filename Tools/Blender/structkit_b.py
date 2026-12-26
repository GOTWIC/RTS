"""City structures that grow through five levels: reactor, shipyard, shield generator (struct_*.py).

A structure is a set of PARTS, each modelled once round its own origin, and a layout(level) that places copies of them.
All parts of all levels share one atlas, so a coil that stands sixteen times in level 5 costs its texture once and is sharp.
Every part is baked in the surroundings of the first level that uses it (or REF[part]), so contact shadows are real.

A module gives: NAME, PARTS {name: fn(kit)}, layout(level) -> [(part, Matrix)], empties(level) -> {name: point},
and optionally REF, SPIN(level) -> axis point (parts named spin* then turn below an empty 'Spin'), GLOW (rgb of the glowing parts), TRIS {level: (lod1, lod2, lod3)}, AO_DIST, FINE.

sh b.sh structkit_b.py count struct_reactor                      triangles per part and level
sh b.sh structkit_b.py look  struct_reactor out.jpg 12345 line   high-poly preview (line, near, top, close)
sh b.sh structkit_b.py bake  struct_reactor [geometry]           textures and five FBX files in RTS_ART_OUT
sh b.sh structkit_b.py check struct_reactor                      validation of the files
sh b.sh structkit_b.py show  struct_reactor out.jpg view[,view]  render of the finished files (line, city, lods, L1..L5, station)

Authoring space as in hs.py (+Y away from the station, +Z up, z = 0 is the deck).  Game size = file size * SIZE.
"""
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
from stationkit import pt, ngon, facet

SIZE = 2.5                                                  # game units per authoring unit, for every structure in this family
RMAX, HMAX = 8.6 / SIZE, 13.4 / SIZE
LEVELS = (1, 2, 3, 4, 5)
TRIS = {1: (4000, 1000, 250), 2: (5400, 1400, 330), 3: (7200, 1900, 420), 4: (9200, 2400, 510), 5: (11000, 2800, 600)}


# ================================================================== modelling helpers
def tl(k, poly, z, target, mat="paint", alt=.2, angle=0.0, detail=1.0, gap=.030, th=(.022, .032, .042)):
    """Deck tiles on a flat polygon; colour tiles never mix with grey ones."""
    deck(k, inset(ccw(poly), gap), z, target, mat, "paint2", 0 if mat == "team" else alt, angle=angle, th=th, detail=detail)


def hoop(k, outer, inner, y0, y1, mat="steel", lv=0):
    """Closed frame in the XZ plane between two loops with the same number of points."""
    n = len(outer); v = [(x, y, z) for y in (y0, y1) for p in (outer, inner) for x, z in p]; f = []
    for i in range(n):
        j = (i + 1) % n; o0, i0, o1, i1 = 0, n, 2 * n, 3 * n
        f += [[o0 + i, o0 + j, i0 + j, i0 + i], [o1 + i, i1 + i, i1 + j, o1 + j], [o0 + i, o1 + i, o1 + j, o0 + j], [i0 + i, i0 + j, i1 + j, i1 + i]]
    a, b, c = (Vector(v[q]) for q in f[0][:3])
    if (b - a).cross(c - a).y * (y1 - y0) > 0: f = [q[::-1] for q in f]
    k.raw(v, f, mat, lv)


def wedge(k, prof, t0, t1=None, mat="paint", lv=0):
    """Plate standing in the XZ plane: polygon (x, z), half thickness t0; t1 = half thickness of the slightly smaller rim (chamfer)."""
    p = ccw(prof); c = .018 if t1 is None else t1
    s = lambda y, d: [(x, y, z) for x, z in (inset(p, d) if d else p)]
    k.loft([s(-t0, c), s(-t0 + c, 0), s(t0 - c, 0), s(t0, c)], mat, lv)


def tube_arc(k, R, z, a0, a1, prof, mat, n=(8, 2), lv=0):
    """Sweep of a closed profile [(dx, dz)] round the Z axis at radius R from angle a0 to a1."""
    m = n[0] if k.hi else n[1]; secs = []
    for i in range(m + 1):
        a = math.radians(a0 + (a1 - a0) * i / m)
        secs.append([((R + x) * math.cos(a), (R + x) * math.sin(a), z + q) for x, q in prof])
    k.loft(secs, mat, lv)


def arc_prof(r0, r1, a0, a1, n=(8, 3), hi=True):
    """Shell piece in cross section: between two radii, from angle a0 to a1 (degrees)."""
    m = n[0] if hi else n[1]; q = [math.radians(a0 + (a1 - a0) * i / m) for i in range(m + 1)]
    return [(r1 * math.cos(a), r1 * math.sin(a)) for a in q] + [(r0 * math.cos(a), r0 * math.sin(a)) for a in reversed(q)]


def insulator(k, r, h, discs=5, top="copper"):
    """Ribbed high-voltage bushing."""
    if k.hi:
        prof = [(r * .62, 0)]
        for i in range(discs):
            z = h * .82 * (i + .25) / discs; d = h * .82 / discs
            prof += [(r * .62, z), (r, z + d * .22), (r, z + d * .36), (r * .62, z + d * .58)]
        k.lathe(prof + [(r * .62, h * .84)], (20, 8), "paint", lv=1)
    else: k.lathe([(r * .92, 0), (r * .86, h * .82)], (0, 7), "paint", lv=-1)
    with k.at(T(0, 0, h * .82)): k.cyl(r * .42, h * .18, (14, 5), top, c=r * .1)


def louvre(k, w, l, h=.03): P.vent(k, w, l, h, lv=1)


def lamps(k, pts, r=.03):
    for p in pts:
        with k.at(T(*p)): P.lamp(k, r)


def rail_line(k, pts, h=.10, r=.007, step=.22):
    """Handrail, only in the texture and the high mesh."""
    for a, b in zip(pts[:-1], pts[1:]):
        a, b = Vector(a), Vector(b); n = max(1, round((b - a).length / step))
        for q in (h, h * .55): k.pipe([a + Vector((0, 0, q)), b + Vector((0, 0, q))], r, (6, 3), "steel", lv=1)
        for i in range(n + 1):
            p = a + (b - a) * i / n; k.pipe([p, p + Vector((0, 0, h))], r, (6, 3), "steel", lv=1)


def tank_up(k, r, h, mat="paint", bands=2):
    """Upright pressure vessel."""
    k.lathe([(r * .80, 0), (r, h * .10), (r, h * .80), (r * .74, h * .94), (r * .30, h)] if k.hi else [(r, 0), (r, h * .82), (r * .36, h)], (32, 12), mat)
    for i in range(bands):
        with k.at(T(0, 0, h * (.24 + .42 * i / max(1, bands - 1)))): k.cyl(r * 1.05, h * .05, (32, 10), "dark", c=.006, lv=1)
    with k.at(T(0, 0, h * .97)): k.cyl(r * .22, h * .10, (14, 6), "copper", c=.006)


def cable_tray(k, L=.8, n=5, r=.042):
    """Trough with thick power cables along Y, y from 0 to -L, on the deck."""
    w = n * r * 2.5 + .08
    k.plate([(-w / 2, -L), (w / 2, -L), (w / 2, 0), (-w / 2, 0)], 0, .05, .01, mat="dark")
    for i in range(n):
        x = (i - (n - 1) / 2) * r * 2.5
        k.pipe([(x, 0, .05 + r), (x, -L, .05 + r)], r, (14, 6), ("dark", "copper", "dark", "red", "dark", "copper")[i % 6])
    for s in (-1, 1):
        with k.at(T(s * w / 2, -L / 2, 0)): k.box(.05, L, .11, .010, mat="paint2")
    for i in range(2):
        with k.at(T(0, -L * (.25 + .5 * i), .04)): k.box(w + .07, .085, .125, .014, mat="yellow" if i % 2 else "paint2", side="paint2")


def cable_drop(k, z=.30, n=5, r=.042):
    """Where the cables leave the platform (height z, edge at y = 0) and dive into the deck of the city."""
    w = n * r * 2.5 + .08
    for i in range(n):
        x = (i - (n - 1) / 2) * r * 2.5
        k.pipe([(x, .02, z + .05 + r), (x, -.13, z + .05 + r), (x, -.17, .02)], r, (14, 6), ("dark", "copper", "dark", "red", "dark", "copper")[i % 6], bend=.10)
    k.plate([(-w / 2 - .07, -.32), (w / 2 + .07, -.32), (w / 2 + .07, .0), (-w / 2 - .07, .0)], 0, .09, .025, mat="paint2")
    for s in (-1, 1):
        k.hull([(s * (w / 2 + q), y, h) for q in (.0, .06) for y, h in ((.0, 0), (.0, z + .12), (-.15, z + .12), (-.27, z - .04), (-.29, .05))], "paint2")
        lamps(k, [(s * (w / 2 + .03), -.05, z + .115)], .018)
    with k.at(T(0, -.075, z + .075)): k.box(w + .10, .08, .10, .014, mat="yellow", side="paint2")


# ================================================================== parts and levels
def kits(mod, mode):
    k = hs.Kit(mode, 1, getattr(mod, "FINE", .16) if mode == "lo" else None)
    k.rim_lo = .02; k.tile_bevel = False
    for name, fn in mod.PARTS.items():
        k.group(name); k.rng = random.Random(zlib.crc32(name.encode())); fn(k)
        assert len(k.stack) == 1, name
    return k


def used(mod): return {p for L in LEVELS for p, _ in mod.layout(L)}


def reference_of(mod):
    """part -> (level, index in the layout) of the copy that is baked."""
    out = {}
    for L in LEVELS:
        for i, (p, m) in enumerate(mod.layout(L)):
            if p not in out and getattr(mod, "REF", {}).get(p, L) == L: out[p] = (L, i)
    miss = used(mod) - set(out); assert not miss, miss
    return out


class Lo:
    """Triangulated game mesh of one part."""
    def __init__(self, b):
        me = bpy.data.meshes.new("p"); me.from_pydata([tuple(p) for p in b.v], [], b.f)
        me.attributes.new("psize", "FLOAT", "FACE").data.foreach_set("value", b.s); me.attributes.new("mat", "INT", "FACE").data.foreach_set("value", b.m)
        bm = bmesh.new(); bm.from_mesh(me)
        bmesh.ops.triangulate(bm, faces=bm.faces[:]); bmesh.ops.dissolve_degenerate(bm, edges=bm.edges[:], dist=1e-5)
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
        bm.verts.index_update(); s = bm.faces.layers.float["psize"]; mt = bm.faces.layers.int["mat"]
        self.v = np.array([q.co[:] for q in bm.verts], np.float64)
        self.f = np.array([[q.index for q in f.verts] for f in bm.faces], np.int64)
        self.s = np.array([f[s] for f in bm.faces], np.float32); self.m = np.array([f[mt] for f in bm.faces], np.int64)
        bm.free(); bpy.data.meshes.remove(me)


class Level:
    """All copies of one level as arrays; .key = index of the triangle in the list of all part triangles."""
    def __init__(self, lay, lo, base):
        V, F, K, X, Sz, I, W, o = [], [], [], [], [], [], [], 0; self.rot = []; self.lay, self.lo, self.base = lay, lo, base
        for i, (p, m) in enumerate(lay):
            q = lo[p]; a = np.array(m); flip = m.determinant() < 0
            V.append(q.v @ a[:3, :3].T + a[:3, 3]); f = q.f[:, ::-1] if flip else q.f
            F.append(f + o); o += len(q.v); K.append(base[p] + np.arange(len(q.f))); X.append(np.full(len(q.f), flip)); Sz.append(q.s * m.median_scale)
            I.append(np.full(len(q.f), i)); W.append(np.full(len(q.f), p.startswith("spin"))); self.rot.append(a[:3, :3] / abs(np.linalg.det(a[:3, :3])) ** (1 / 3))
        self.v, self.f, self.key, self.flip, self.size, self.inst, self.turns = (np.concatenate(x) for x in (V, F, K, X, Sz, I, W)); self.rot = np.array(self.rot)

    def visible(self):
        """Boolean per triangle: can it be seen from anywhere above the deck.  A turning part never hides a fixed one for good."""
        ok = np.zeros(len(self.f), bool)
        for t in ({False, True} if self.turns.any() else {False}): ok |= self._visible(self.turns == t)
        return ok

    def _visible(self, sel):
        import bake as B
        n = len(self.v); ids = np.nonzero(sel)[0]
        me = bpy.data.meshes.new("v")
        g = [(-60, -60, -.002), (60, -60, -.002), (60, 60, -.002), (-60, 60, -.002)]
        me.from_pydata([tuple(p) for p in self.v] + g, [], [tuple(int(i) for i in t) for t in self.f[sel]] + [(n, n + 1, n + 2), (n, n + 2, n + 3)])
        me.attributes.new("id", "INT", "FACE").data.foreach_set("value", [int(i) for i in ids] + [len(self.f)] * 2)
        bm = bmesh.new(); bm.from_mesh(me); B.cull_hidden(bm)
        lay = bm.faces.layers.int["id"]; ok = np.zeros(len(self.f) + 1, bool); ok[[f[lay] for f in bm.faces]] = True
        bm.free(); bpy.data.meshes.remove(me)
        return ok[:-1]


def mesh_from(name, v, f, uv, nrm=None, size=None):
    """Mesh with UVs (n, 3, 2); edges that are UV seams and bent are hard, as in bake.unwrap."""
    ids, inv = np.unique(f, return_inverse=True); f = inv.reshape(-1, 3)
    me = bpy.data.meshes.new(name); me.from_pydata([tuple(p) for p in v[ids]], [], [tuple(int(i) for i in t) for t in f])
    me.uv_layers.new(name="UVMap").data.foreach_set("uv", np.asarray(uv, np.float32).ravel())
    if size is not None: me.attributes.new("psize", "FLOAT", "FACE").data.foreach_set("value", np.asarray(size, np.float32))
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


# ================================================================== far LODs: closed pieces reduced one by one (as bake.far_lod, but each piece is cut out only once)
class Pieces:
    def __init__(self, o):
        import bake as B
        area, faces = B.islands(o); self.a, self.me = [], []
        src = o.data; f = np.empty(len(src.polygons) * 3, np.int64); src.polygons.foreach_get("vertices", f); f = f.reshape(-1, 3)
        v = np.empty(len(src.vertices) * 3, np.float32); src.vertices.foreach_get("co", v); v = v.reshape(-1, 3); top = float(v[:, 2].max())
        uv = np.empty(len(f) * 6, np.float32); src.uv_layers[0].data.foreach_get("uv", uv); uv = uv.reshape(-1, 3, 2)
        for a, fs in zip(area, faces):
            if a <= 0: continue
            t = f[fs]; ids, inv = np.unique(t, return_inverse=True)
            me = bpy.data.meshes.new("piece"); me.from_pydata([tuple(p) for p in v[ids].astype(float)], [], [tuple(int(i) for i in q) for q in inv.reshape(-1, 3)])
            me.uv_layers.new(name="UVMap").data.foreach_set("uv", uv[fs].ravel())
            z = float(v[ids][:, 2].max()) / top; self.a.append(a * (1 + 2.5 * z * z)); self.me.append(me)          # high parts form the outline

    def lod(self, name, target, extra=None):
        """extra: mesh of stand-ins that are kept as they are (counted in the target)."""
        if extra: target -= len(extra.polygons)
        import bake as B
        big = .006 * sum(self.a); round_min = 36 if target > 800 else 20; k = target / sum(a ** .6 for a in self.a); best = over = None; lo, hi = 0.0, None

        def make(k):
            out = bmesh.new()
            for a, me in zip(self.a, self.me):
                want = k * a ** .6
                if a > big and len(me.polygons) > 120: want = max(want, round_min)
                if want < 6: continue
                if len(me.polygons) > max(want, 12): r = B.decimated(me, max(want, 12)); out.from_mesh(r); bpy.data.meshes.remove(r)
                else: out.from_mesh(me)
            low = [f for f in out.faces if f.normal.z < -.9 and max(v.co.z for v in f.verts) < .02]
            bmesh.ops.delete(out, geom=low, context="FACES"); B.cull_hidden(out)
            return out
        for _ in range(7):
            bm = make(k); n = len(bm.faces)
            if n <= target:
                if best: best.free()
                best = bm; lo = k
                if n > .93 * target: break
            else:
                hi = k
                if best is None and (over is None or n < len(over.faces)): over, bm = bm, over          # smallest one so far, in case the target cannot be met
                if bm: bm.free()
            k = (lo + hi) / 2 if hi else k * min(2.0, target / max(n, 1) * 1.1)
        best = best or over
        if extra: best.from_mesh(extra)
        me = bpy.data.meshes.new(name); best.to_mesh(me); best.free(); me.shade_smooth(); me.set_sharp_from_angle(angle=math.radians(50))
        o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
        return o


# ================================================================== baking
def bake_parts(mod, hi, lo, ref, size, samples, B):
    """Like bake.bake, but every part is seen among the copies that surround it in its reference level."""
    sc = bpy.context.scene; S.gpu(); sc.cycles.samples = samples; sc.cycles.use_denoising = False
    tgt = bpy.data.materials.new("bake_target"); tgt.use_nodes = True
    node = tgt.node_tree.nodes.new("ShaderNodeTexImage"); tgt.node_tree.nodes.active = node; node.select = True
    for o in lo.values(): o.data.materials.clear(); o.data.materials.append(tgt); o.hide_render = True; o.data.polygons.foreach_set("material_index", [0] * len(o.data.polygons))
    gm = bpy.data.meshes.new("ground"); gm.from_pydata([(-9, -9, -.004), (9, -9, -.004), (9, 9, -.004), (-9, 9, -.004)], [], [(0, 1, 2, 3)])
    go = bpy.data.objects.new("ground", gm); sc.collection.objects.link(go)
    stage = {}
    for L in sorted({r[0] for r in ref.values()}):
        stage[L] = []
        for i, (p, m) in enumerate(mod.layout(L)):
            c = bpy.data.objects.new("s%d_%d" % (L, i), hi[p].data); c.matrix_world = m; sc.collection.objects.link(c); c.hide_render = True; stage[L].append(c)
    for o in hi.values(): bpy.data.objects.remove(o)
    b = sc.render.bake
    b.use_selected_to_active = True; b.use_cage = True; b.cage_object = None; b.cage_extrusion = .05; b.max_ray_distance = 0
    b.margin = 0; b.use_clear = False; b.normal_space = "TANGENT"; b.normal_r, b.normal_g, b.normal_b = "POS_X", "POS_Y", "POS_Z"
    vl = bpy.context.view_layer; data = {}
    for mode in ("base", "orm", "smooth", "emit", "normal"):
        t0 = time.time()
        im = bpy.data.images.new("bk_" + mode, size, size, alpha=True, float_buffer=True); im.colorspace_settings.name = "Non-Color"
        im.pixels.foreach_set(np.zeros(size * size * 4, np.float32)); node.image = im
        pbrmats.make(mode, ao_dist=getattr(mod, "AO_DIST", .8))
        for L, obs in stage.items():
            for o in obs: o.hide_render = False
            for g, o in lo.items():
                if ref[g.split(",")[0]][0] != L: continue
                for x in [q for q in vl.objects if q]: x.select_set(False)
                for p in g.split(","): obs[ref[p][1]].select_set(True)
                o.hide_render = False; o.select_set(True); vl.objects.active = o
                bpy.ops.object.bake(type="NORMAL" if mode == "normal" else "EMIT"); o.hide_render = True
            for o in obs: o.hide_render = True
        a = np.empty(size * size * 4, np.float32); im.pixels.foreach_get(a); a = a.reshape(size, size, 4)
        if mode == "base": data["cov"] = a[..., 3] > .5
        data[mode] = a[..., :3].astype(np.float16); del a; bpy.data.images.remove(im)
        B.log("baked", mode, "%.0fs" % (time.time() - t0))
    return data


def apart(mod, kh, names, ref, gap=.14):
    """Groups of parts of one reference level whose boxes keep a distance, so that none can catch the rays of another."""
    box = {}
    for p in names:
        m = mod.layout(ref[p][0])[ref[p][1]][1]; v = np.array([m @ q for q in kh.bufs[p].v]); box[p] = (v.min(0) - gap / 2, v.max(0) + gap / 2)
    sets = []
    for p in sorted(names, key=lambda p: -np.prod(box[p][1] - box[p][0])):
        for g in sets:
            if ref[g[0]][0] == ref[p][0] and all((box[p][0] > box[q][1]).any() or (box[q][0] > box[p][1]).any() for q in g): g.append(p); break
        else: sets.append([p])
    return sets


def bake_all(mod, geometry=False, size=4096, samples=20):
    import bake as B
    t0 = time.time(); bpy.ops.wm.read_factory_settings(use_empty=True)
    if hasattr(mod, "GLOW"): pbrmats.EMIT["glow"] = mod.GLOW
    kl = kits(mod, "lo"); use = used(mod); names = [p for p in mod.PARTS if p in use]
    lo = {p: Lo(kl.bufs[p]) for p in names}; base, n = {}, 0
    for p in names: base[p] = n; n += len(lo[p].f)
    ref = reference_of(mod)
    # what can be seen in any level goes into the atlas
    lv = {}; seen = np.zeros(n, bool)
    for L in LEVELS:
        q = lv[L] = Level(mod.layout(L), lo, base); q.vis = q.visible(); seen[q.key[q.vis]] = True
        B.log("level", L, "triangles", len(q.f), "-> visible", int(q.vis.sum()), "%.0fs" % (time.time() - t0))
    if geometry:
        z = np.load(os.path.join(B.OUT, mod.NAME + "_uv.npz")); assert z["uv"].shape[0] == n and (z["seen"] == seen).all(), "the model changed: do a full bake"
        for q in list(bpy.data.objects): bpy.data.objects.remove(q)
        for L in LEVELS: export_level(mod, L, lv[L], z["uv"], z["nrm"] if "nrm" in z else None, B)
        return
    keys = np.nonzero(seen)[0]
    V, F, G, o = [], [], [], 0
    for i, p in enumerate(names):
        a = np.array(mod.layout(ref[p][0])[ref[p][1]][1]); q = lo[p]; f = q.f[seen[base[p]:base[p] + len(q.f)]]
        if np.linalg.det(a[:3, :3]) < 0: f = f[:, ::-1]
        V.append(q.v @ a[:3, :3].T + a[:3, 3]); F.append(f + o); o += len(q.v); G += [i] * len(f)
    V, F = np.concatenate(V), np.concatenate(F)
    me = bpy.data.meshes.new("atlas"); me.from_pydata([tuple(p) for p in V], [], [tuple(int(i) for i in t) for t in F]); me.attributes.new("grp", "INT", "FACE").data.foreach_set("value", G)
    at = bpy.data.objects.new("atlas", me); bpy.context.scene.collection.objects.link(at)
    B.unwrap(at, size, .45); me = at.data
    B.log("atlas triangles", len(F), "of", n, "surface %.0f" % sum(p.area for p in me.polygons))
    uv = np.empty(len(F) * 6, np.float32); me.uv_layers[0].data.foreach_get("uv", uv); uv = uv.reshape(-1, 3, 2)
    nr = np.empty(len(F) * 9, np.float32); me.corner_normals.foreach_get("vector", nr); nr = nr.reshape(-1, 3, 3)
    assert (np.array([p.vertices[0] for p in me.polygons]) == F[:, 0]).all()
    # undo the reference placement, so that UVs and normals belong to the part itself
    AU = np.zeros((n, 3, 2), np.float32); AN = np.zeros((n, 3, 3), np.float32); AC = np.zeros((n, 3))
    G = np.array(G)
    for i, p in enumerate(names):
        m = mod.layout(ref[p][0])[ref[p][1]][1].to_3x3(); a = np.array(m); j = G == i; k = keys[j]; s = abs(np.linalg.det(a)) ** (1 / 3)
        u, w = uv[j], nr[j] @ (a / s)
        if np.linalg.det(a) < 0: u, w = u[:, ::-1], w[:, ::-1]
        AU[k], AN[k] = u, w; q = lo[p]; AC[base[p]:base[p] + len(q.f)] = q.v[q.f].mean(1)
    # triangles hidden everywhere borrow one texel of the nearest visible one of the same part (only far LODs contain them)
    for p in names:
        r = np.arange(base[p], base[p] + len(lo[p].f)); s = seen[r]
        if s.all() or not s.any(): continue
        kd = KDTree(int(s.sum())); vis = r[s]
        for i, c in enumerate(AC[vis]): kd.insert(c, i)
        kd.balance()
        for i in r[~s]:
            c = AU[vis[kd.find(AC[i])[1]]].mean(0); AU[i] = c; AU[i, 1, 0] += 1e-4; AU[i, 2, 1] += 1e-4
    data = None
    if not geometry:
        kh = kits(mod, "hi"); B.log("high triangles", sum(len(f) - 2 for p in names for f in kh.bufs[p].f))
        for p in list(kh.bufs):
            if p not in use: del kh.bufs[p]
        hi = kh.objects("hi_"); sets = apart(mod, kh, names, ref); idx = {p: i for i, g in enumerate(sets) for p in g}
        me.attributes["grp"].data.foreach_set("value", [idx[names[i]] for i in G]); piece = B.split_groups(at, [",".join(g) for g in sets]); at.hide_render = True
        B.log("baked in %d groups instead of %d parts" % (len(sets), len(names)))
        data = bake_parts(mod, hi, piece, ref, size, samples, B)
    for q in list(bpy.data.objects): bpy.data.objects.remove(q)
    for L in LEVELS:
        export_level(mod, L, lv[L], AU, AN, B)
        B.log("level", L, "written, %.0fs" % (time.time() - t0))
    np.savez_compressed(os.path.join(B.OUT, mod.NAME + "_uv.npz"), uv=AU, nrm=AN, seen=seen)
    if data: B.write_textures(data, mod.NAME, 1, size)


def far_of(mod, L):
    """part -> builder of its stand-in; an entry may be (builder, first level that uses it)."""
    return {p: (f[0] if isinstance(f, tuple) else f) for p, f in getattr(mod, "FAR", {}).items() if not isinstance(f, tuple) or L >= f[1]}


def texels(mod, out):
    """Function: UV points -> (base colour, emission), read from the finished textures."""
    if not hasattr(mod, "_tex"):
        mod._tex = []
        for n in ("_BaseColor", "_Emission"):
            im = bpy.data.images.load(os.path.join(out, mod.NAME + n + ".png")); w, h = im.size; a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); mod._tex.append(a.reshape(h, w, 4)[..., :3].copy()); bpy.data.images.remove(im)
    return [t[np.clip((c[:, 1] * t.shape[0]).astype(int), 0, t.shape[0] - 1), np.clip((c[:, 0] * t.shape[1]).astype(int), 0, t.shape[1] - 1)] for t in mod._tex for c in (texels.at,)]


def stand_ins(mod, L, q, AU, tag, out):
    """Simple shapes (module.FAR: part -> builder) that replace small-pieced parts in the last LOD.  Every face takes one texel of the same material of the part."""
    far = far_of(mod, L); lay = [(p, m) for p, m in q.lay if p in far and (not tag or p.startswith("spin") == (tag == "_Spin"))]
    if not lay: return None
    k = hs.Kit("lo", 1, 99.0); k.rim_lo = .02; k.tile_bevel = False; tex = {}
    V, F, U, o = [], [], [], 0
    for p in {p for p, _ in lay}: k.group(p); far[p](k)
    st = {p: Lo(k.bufs[p]) for p in {p for p, _ in lay}}
    for p, s in st.items():
        u = AU[q.base[p]:q.base[p] + len(q.lo[p].f)]; a, b = u[:, 1] - u[:, 0], u[:, 2] - u[:, 0]; area = np.abs(a[:, 0] * b[:, 1] - a[:, 1] * b[:, 0])
        for m in set(s.m):
            c = np.nonzero((q.lo[p].m == m) & (area > 2e-6))[0]; assert len(c), "%s: no %s in the atlas" % (p, hs.MATS[m])
            texels.at = u[c].mean(1); base, em = texels(mod, out)                                # neighbours may cover a face: take the brightest light, or the typical colour
            tex[p, m] = texels.at[int(em.sum(1).argmax() if hs.MATS[m] == "glow" else np.abs(base - np.median(base, 0)).sum(1).argmin())]
    for p, m in lay:
        s, a = st[p], np.array(m); f = s.f[:, ::-1] if m.determinant() < 0 else s.f
        V.append(s.v @ a[:3, :3].T + a[:3, 3]); F.append(f + o); o += len(s.v); U.append(np.stack([np.stack([tex[p, i] + d for d in ((0, 0), (1e-4, 0), (0, 1e-4))]) for i in s.m]))
    ob = mesh_from("stand", np.concatenate(V), np.concatenate(F), np.concatenate(U)); me = ob.data; bpy.data.objects.remove(ob)
    return me


def tags(mod): return ("_Base", "_Spin") if hasattr(mod, "SPIN") else ("",)


def export_level(mod, L, q, AU, AN, B):
    name = "%s_L%d" % (mod.NAME, L); uv = AU[q.key].copy(); nr = AN[q.key].copy(); x = q.flip
    uv[x] = uv[x][:, ::-1]; nr[x] = nr[x][:, ::-1]
    nr = np.einsum("tij,tcj->tci", q.rot[q.inst], nr); nr /= np.maximum(np.linalg.norm(nr, axis=-1, keepdims=True), 1e-6)
    dia = float(np.ptp(q.v[:, :2], axis=0).max()); ls = []; tot = q.vis.sum()
    for tag in tags(mod):
        me = np.ones(len(q.f), bool) if not tag else q.turns == (tag == "_Spin"); v = q.vis & me
        t1, t2, t3 = (int(t * v.sum() / tot) for t in getattr(mod, "TRIS", TRIS)[L])
        ls.append(mesh_from(name + tag + "_LOD0", q.v, q.f[v], uv[v], nr[v]))
        near = mesh_from("near", q.v, q.f[v], uv[v], None, q.size[v]); ls.append(B.lod(near, name + tag + "_LOD1", t1, .003 * dia))
        whole = mesh_from("whole", q.v, q.f[me], uv[me]); pc = Pieces(whole)
        ls.append(pc.lod(name + tag + "_LOD2", t2)); st = stand_ins(mod, L, q, AU, tag, B.OUT)
        if tag == "_Base" and far_of(mod, L):                                                     # a turning part made of stand-ins only leaves the rest of the budget to the fixed one
            sp = stand_ins(mod, L, q, AU, "_Spin", B.OUT); t3 = getattr(mod, "TRIS", TRIS)[L][2] - len(sp.polygons) if sp else t3
        if st:
            rest = me & ~np.array([p in far_of(mod, L) for p, _ in q.lay])[q.inst]
            if not rest.any():                                                        # the stand-ins are the whole mesh
                st.name = name + tag + "_LOD3"; st.shade_smooth(); st.set_sharp_from_angle(angle=math.radians(50)); o = bpy.data.objects.new(st.name, st); bpy.context.scene.collection.objects.link(o); ls.append(o)
                for o in (near, whole): bpy.data.objects.remove(o)
                continue
            bpy.data.objects.remove(whole); whole = mesh_from("whole", q.v, q.f[rest], uv[rest]); pc = Pieces(whole)
        ls.append(pc.lod(name + tag + "_LOD3", t3, st))
        for o in (near, whole): bpy.data.objects.remove(o)
    r = float(np.hypot(q.v[:, 0], q.v[:, 1]).max()); h = float(q.v[:, 2].max())
    B.log(name, "tris", [sum(len(o.data.polygons) for o in ls if o.name.endswith("LOD%d" % i)) for i in range(4)], "radius %.2f height %.2f (game %.1f / %.1f)" % (r, h, r * SIZE, h * SIZE))
    keep = set(bpy.data.objects) - set(ls); export(name, ls, mod.empties(L), mod.SPIN(L) if hasattr(mod, "SPIN") else None, B.OUT)
    for o in set(bpy.data.objects) - keep: bpy.data.objects.remove(o)


def export(name, objs, empties, spin, out):
    """bake.export with a turning part: its meshes and points hang below an empty called Spin on the axis."""
    from io_scene_fbx import export_fbx_bin
    mat = bpy.data.materials.new(name); link = bpy.context.scene.collection.objects.link; conv = lambda v: Vector((-v[0], v[2], v[1]))
    root = bpy.data.objects.new(name, None); link(root); allobs = [root]; sp = None
    if spin is not None: sp = bpy.data.objects.new("Spin", None); link(sp); sp.parent = root; sp.location = conv(spin); allobs.append(sp)
    for o in objs:
        me = o.data; me.materials.clear(); me.materials.append(mat); me.polygons.foreach_set("material_index", [0] * len(me.polygons))
        for at in ("grp", "psize", "isl"):
            if at in me.attributes: me.attributes.remove(me.attributes[at])
        turn = "_Spin_" in o.name; d = conv(spin) if turn else Vector()
        for v in me.vertices: v.co = conv(v.co) - d
        me.update(); allobs.append(o); o.parent = sp if turn else root
    for n, p in empties.items():
        e = bpy.data.objects.new(n, None); link(e); e.location = conv(p); e.parent = root; allobs.append(e)
    bpy.context.view_layer.update()

    class Rep:
        @staticmethod
        def report(*a): print(a)
    export_fbx_bin.save_single(Rep, bpy.context.scene, bpy.context.evaluated_depsgraph_get(), filepath=os.path.join(out, name + ".fbx"),
                               global_matrix=Matrix(), axis_up="Y", axis_forward="-Z", global_scale=1.0, apply_unit_scale=True,
                               apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=False, context_objects=allobs,
                               object_types={"MESH", "EMPTY"}, mesh_smooth_type="OFF", use_mesh_modifiers=False, colors_type="NONE",
                               use_mesh_edges=False, use_tspace=False, use_triangles=False, use_custom_props=False, bake_anim=False,
                               add_leaf_bones=False, path_mode="STRIP")


# ================================================================== pictures
def place_hi(mod, L, hi, at=Matrix()):
    for p, m in mod.layout(L):
        c = bpy.data.objects.new("i", hi[p].data); c.matrix_world = at @ m; bpy.context.scene.collection.objects.link(c)


def line_x(mod):
    """Positions of the five levels side by side."""
    r = getattr(mod, "RADII", {1: 2.05, 2: 2.5, 3: 2.85, 4: 3.2, 5: 3.45}); x, out = 0.0, {}
    for L in LEVELS: x += r[L]; out[L] = x; x += r[L] + .35
    return {L: q - (x - .35) / 2 for L, q in out.items()}, x


def cameras(view, lv):
    """view -> (centre, width, pitch, heading, resolution) for one level at the origin."""
    f = {1: .62, 2: .74, 3: .84, 4: .93, 5: 1.0}[lv]
    return {"near": ((0, 0, 1.3 * f), 8.4 * f, 38, 150, (1500, 1200)), "back": ((0, 0, 1.3 * f), 8.4 * f, 38, 330, (1500, 1200)), "top": ((0, 0, 0), 8.2 * f, 89, 0, (1300, 1300)),
            "game": ((0, 0, .8 * f), 9 * f, 60, 160, (1300, 1300)), "close": ((0, .6 * f, 1.0 * f), 3.6 * f, 34, 160, (1500, 1100)), "side": ((0, 0, 1.6 * f), 8.4 * f, 12, 60, (1500, 1200))}[view]


def look(mod, out, levels, views):
    S.setup(samples=48)
    if hasattr(mod, "GLOW"): pbrmats.EMIT["glow"] = mod.GLOW
    k = kits(mod, "hi"); hi = k.objects("hi_"); pbrmats.make("beauty", "blue")
    for o in hi.values(): o.hide_render = True
    base = set(bpy.data.objects)
    for v in views:
        for o in set(bpy.data.objects) - base: bpy.data.objects.remove(o)
        if v in ("line", "low"):
            xs, w = line_x(mod)
            for L in levels: place_hi(mod, L, hi, T(xs[L], 0, 0) @ Rz(200))
            S.shoot(out.replace(".jpg", "_%s.jpg" % v), (0, .2, .8), w * 1.02, 60 if v == "line" else 25, 0, (2000, 620), fov=20)
        else:
            for L in levels:
                for o in set(bpy.data.objects) - base: bpy.data.objects.remove(o)
                place_hi(mod, L, hi); S.shoot(out.replace(".jpg", "_%s%d.jpg" % (v, L)), *cameras(v, L))


def load(name, tex, team="blue", at=Matrix(), lod=0):
    import present as R
    before = set(bpy.data.objects); bpy.ops.import_scene.fbx(filepath=os.path.join(R.OUT, name + ".fbx")); new = [o for o in bpy.data.objects if o not in before]
    mt = bpy.data.materials.get("gm_" + tex + team) or R.game_material(tex, team)
    for o in list(new):
        if "_LOD" in o.name and "_LOD%d" % lod not in o.name: new.remove(o); bpy.data.objects.remove(o)
        elif o.type == "MESH": o.data.materials.clear(); o.data.materials.append(mt)
    root = [o for o in new if o.parent is None][0]
    root.matrix_world = at @ Rz(180) @ root.matrix_world; bpy.context.view_layer.update()
    return root, new


def show(mod, out, views):
    import present as R
    for v in views:
        S.setup(samples=80); n = mod.NAME; f = out.replace(".jpg", "_%s.jpg" % v)
        if v in ("line", "low"):
            xs, w = line_x(mod)
            for L in LEVELS: load("%s_L%d" % (n, L), n, "blue", T(xs[L], 0, 0) @ Rz(200))
            S.shoot(f, (0, .2, .8), w * 1.02, 60 if v == "line" else 25, 0, (2000, 620), fov=20)
        elif v == "lods":
            for i in range(4): load("%s_L5" % n, n, "blue", T((i - 1.5) * 7.4, 3.6, 0) @ Rz(200), i); load("%s_L1" % n, n, "blue", T((i - 1.5) * 7.4, -3.4, 0) @ Rz(200), i)
            S.shoot(f, (0, 0, .6), 30, 58, 0, (1800, 900), fov=20)
        elif v == "station":                                       # beside the finished station, sizes as in the game (station radius 28)
            keep = R.OUT; R.OUT = R.TEXDIR = os.path.join(S.ROOT, "Assets", "Game", "Art", "Models")
            s = 28 / 8.0 / SIZE; R.load("Station_T1", "blue", (-9.5, 0, 1.15 * s), 20, 0, s); R.OUT = R.TEXDIR = keep
            for i, L in enumerate((1, 3, 5)): load("%s_L%d" % (n, L), n, "blue", T(4.5 + (i % 2) * 6.6, (5.2, 1.2, -4.2)[i], 0) @ Rz(200))
            S.shoot(f, (-1.0, 0, 0), 32, 55, 0, (1800, 1100), fov=20)
        else:
            L = int(v[-1]); load("%s_L%d" % (n, L), n); S.shoot(f, *cameras(v[:-1], L))


# ================================================================== validation
def check(mod):
    import validate as V, fbxraw
    bad = []; n = mod.NAME; tm = None; tg = tags(mod); rlim, hlim = getattr(mod, "LIMIT", (8.65, 13.6))

    def t(ok, msg): print("   %s %s" % ("ok  " if ok else "FAIL", msg)); bad.append(msg) if not ok else None
    for s in ("BaseColor", "Normal", "Mask", "Emission"):
        p = os.path.join(V.OUT, "%s_%s.png" % (n, s))
        if not os.path.exists(p): t(False, s + " missing"); continue
        w, h, a = V.png(p); extra = ""
        if s == "Normal": l = np.linalg.norm(a[..., :3] * 2 - 1, axis=-1); extra = "length %.3f, mean Z %.2f" % (l.mean(), (a[..., 2] * 2 - 1).mean())
        if s == "Mask": extra = "smoothness %.2f +/- %.2f" % (a[..., 3].mean(), a[..., 3].std()); tm = a[..., 2]
        if s == "Emission": extra = "lit texels %.1f%%" % (100 * (a[..., :3].max(-1) > .3).mean())
        t(w == h == 4096, "%s %dx%d %.1f MB %s" % (s, w, h, os.path.getsize(p) / 1e6, extra))
    last = (0, 0, 0)
    for L in LEVELS:
        name = "%s_L%d" % (n, L); f = os.path.join(V.OUT, name + ".fbx"); print(name)
        ax, nodes = fbxraw.read(f); by = {q["name"]: q for q in nodes}; mesh = lambda i: ["%s%s_LOD%d" % (name, g, i) for g in tg]
        t(ax["UpAxis"] == 1 and ax["FrontAxis"] == 2 and ax["CoordAxisSign"] == 1 and ax["UnitScaleFactor"] == 100, "FBX axes Y up, unit 1 m")
        t(all(max(map(abs, q["r"])) < 1e-4 and max(abs(s - 1) for s in q["s"]) < 1e-5 for q in nodes), "all %d nodes: rotation 0, scale 1" % len(nodes))
        t(all(m in by for i in range(4) for m in mesh(i)), "LOD0-3 present")
        t(all(by[m]["mats"] == [name] for i in range(4) for m in mesh(i)), "one material slot")
        want = mod.empties(L); t(all(e in by for e in want), "points: " + (", ".join("%s %s" % (e, [round(x * SIZE, 1) for x in by[e]["pos"]]) for e in want if e in by) or "none"))
        t(all(abs(by[e]["pos"][0] - p[0]) + abs(by[e]["pos"][1] - p[2]) + abs(by[e]["pos"][2] - p[1]) < 1e-3 for e, p in want.items() if e in by), "points in Unity axes where they were modelled")
        v = np.concatenate([by[m]["unity_verts"] for m in mesh(0)]); r = np.hypot(v[:, 0], v[:, 2]).max() * SIZE; h = v[:, 1].max() * SIZE; lo = v[:, 1].min() * SIZE
        if len(tg) > 1:
            t(all(by[m]["parent_name"] == ("Spin" if "_Spin_" in m else name) for i in range(4) for m in mesh(i)), "turning meshes below Spin, fixed ones outside")
            print("        Spin at %s" % [round(x * SIZE, 2) for x in by["Spin"]["pos"]]); c = clearance(by[mesh(0)[0]]["unity_verts"], by[mesh(0)[1]]["unity_verts"], by["Spin"]["pos"])
            t(c > .01, "turning part keeps %.2f game units from everything fixed through 360 degrees" % (c * SIZE))
        t(abs(lo) < .06, "stands on the deck (lowest point %.3f)" % lo); t(r <= rlim and h <= hlim, "game radius %.2f, height %.2f" % (r, h))
        bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f); me = []
        for i in range(4):
            bm = bmesh.new()
            for m in mesh(i): q = bpy.data.objects[m].data.copy(); q.transform(Matrix.Translation(bpy.data.objects[m].matrix_world.to_3x3().inverted() @ bpy.data.objects[m].matrix_world.translation)); bm.from_mesh(q)
            j = bpy.data.meshes.new("j"); bm.to_mesh(j); bm.free(); me.append(j)
        c = [len(m.polygons) for m in me]
        t(all(len(p.vertices) == 3 for m in me for p in m.polygons), "all triangles")
        hi = {1: 13500, 2: 20000, 3: 28000, 4: 35000, 5: 42000}[L]; tr = getattr(mod, "TRIS", TRIS)[L]
        t(c[0] <= hi and all(a <= b * 1.03 for a, b in zip(c[1:], tr)), "triangles %s" % c)
        t(r > last[0] and h > last[1] and c[0] > last[2], "bigger, taller and richer than the level before"); last = (r, h, c[0])
        t(sum(p.area <= 1e-10 for p in me[0].polygons) == 0, "no zero-area faces in LOD0")
        uv = np.empty(len(me[0].loops) * 2, np.float32); me[0].uv_layers[0].data.foreach_get("uv", uv); t(uv.min() >= 0 and uv.max() <= 1, "UVs inside 0-1")
        for i in range(4): b = above(me[i]); t(b < (.008, .012, .04, .10)[i], "LOD%d back faces seen from above the deck %.2f%%" % (i, b * 100))
        if tm is not None: q = V.team_share(me[0], tm); t(.055 <= q <= .32, "team colour on %.0f%% of the surface seen from above" % (q * 100))
    print("   =>", "PASS" if not bad else "%d PROBLEMS" % len(bad)); return not bad


def clearance(fixed, turn, axis):
    """Smallest distance in the (radius, height) half plane between the swept turning part above its bearing and the fixed part."""
    def rz(v): return np.stack([np.hypot(v[:, 0] - axis[0], v[:, 2] - axis[2]), v[:, 1]], 1)
    a, b = rz(np.asarray(fixed)), rz(np.asarray(turn)); a = a[a[:, 1] > axis[1] - 2]; b = b[b[:, 0] > .32]; a = a[a[:, 0] > .32]          # the bearing itself touches
    if not len(a) or not len(b): return 9.0
    return float(min(np.sqrt(((a - q) ** 2).sum(1)).min() for q in b))


def above(me):
    """Share of the surface seen from behind by cameras above the deck (nobody can look from below)."""
    from mathutils.bvhtree import BVHTree
    v = [x.co.copy() for x in me.vertices]; bvh = BVHTree.FromPolygons(v, [tuple(p.vertices) for p in me.polygons])
    lo = Vector([min(p[i] for p in v) for i in range(3)]); hi = Vector([max(p[i] for p in v) for i in range(3)]); c, r = (lo + hi) / 2, (hi - lo).length
    bad = tot = 0                                             # mesh data keeps the FBX axes: Y is up
    for h in range(8):
        for e in (.25, .8, 1.5):
            d = Vector((math.cos(h * .785) * math.cos(e), math.sin(e), math.sin(h * .785) * math.cos(e))); a = d.orthogonal().normalized(); b = d.cross(a)
            for i in range(60):
                for j in range(60):
                    q = bvh.ray_cast(c + d * r + a * r * ((i + .5) / 60 - .5) + b * r * ((j + .5) / 60 - .5), -d)
                    if q[0] is not None: tot += 1; bad += q[1].dot(d) < -1e-3
    return bad / max(1, tot)


def count(mod):
    k = kits(mod, "lo"); h = kits(mod, "hi"); tri = lambda b: sum(len(f) - 2 for f in b.f); n = {p: tri(b) for p, b in k.bufs.items()}
    print("part: game / source triangles", {p: (n[p], tri(h.bufs[p])) for p in mod.PARTS})
    for L in LEVELS:
        r = z = 0
        for p, m in mod.layout(L):
            for q in k.bufs[p].v: w = m @ q; r = max(r, math.hypot(w.x, w.y)); z = max(z, w.z)
        by = {}
        for p, _ in mod.layout(L): by[p] = by.get(p, 0) + n[p]
        print("L%d  %d parts, %d triangles before culling, game radius %.2f height %.2f" % (L, len(mod.layout(L)), sum(by.values()), r * SIZE, z * SIZE), dict(sorted(by.items(), key=lambda q: -q[1])[:8]))


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]
    sys.modules["structkit_b"] = sys.modules["__main__"]                       # the structure modules import this file by name
    mod = importlib.import_module(a[1])
    if a[0] == "count": count(mod)
    elif a[0] == "look": look(mod, a[2], [int(c) for c in a[3]], a[4].split(","))
    elif a[0] == "bake": bake_all(mod, "geometry" in a, samples=getattr(mod, "SAMPLES", 12))
    elif a[0] == "show": show(mod, a[2], a[3].split(","))
    elif a[0] == "check": sys.exit(0 if check(mod) else 1)
