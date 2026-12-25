"""High -> low: build both meshes, cull hidden faces, unwrap, bake the PBR set, make LODs, export the FBX.
bake.py -- frigate [geometry]"""
import os, sys, math, importlib, time
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
import studio as S, pbrmats, hs

OUT = os.environ.get("RTS_ART_OUT") or os.path.join(S.ROOT, "Assets", "Game", "Art", "Models")       # RTS_ART_OUT: build elsewhere, then publish.sh


def log(*a): print("  ", *a, flush=True)


# ------------------------------------------------------------------ low mesh
def join_low(k, name):
    """All low groups in one triangulated mesh with a face attribute telling the group."""
    names, V, F, grp, ps = [], [], [], [], []
    for g, b in k.bufs.items():
        if not b.f: continue
        o = len(V); V += [tuple(p) for p in b.v]; F += [[o + i for i in f] for f in b.f]
        grp += [len(names)] * len(b.f); ps += b.s; names.append(g)
    me = bpy.data.meshes.new(name); me.from_pydata(V, [], F)
    for nm, tp, d in (("grp", "INT", grp), ("psize", "FLOAT", ps)):
        me.attributes.new(nm, tp, "FACE").data.foreach_set("value", d)
    bm = bmesh.new(); bm.from_mesh(me)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bmesh.ops.dissolve_degenerate(bm, edges=bm.edges[:], dist=1e-5)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    n0 = len(bm.faces); g = bm.faces.layers.int["grp"]
    whole = bpy.data.meshes.new(name + "_whole"); bm.to_mesh(whole)          # with the hidden faces, source of the far LODs
    head = {i for i, n in enumerate(names) if n.startswith("head")}
    if head:                                    # a head turns: it must not hide the base for good
        a, c = bm.copy(), bm
        ga = a.faces.layers.int["grp"]
        bmesh.ops.delete(a, geom=[f for f in a.faces if f[ga] not in head], context="FACES")
        bmesh.ops.delete(c, geom=[f for f in c.faces if f[g] in head], context="FACES")
        cull_hidden(a); cull_hidden(c)
        tmp = bpy.data.meshes.new("tmp"); a.to_mesh(tmp); a.free(); bm.from_mesh(tmp)
    else: cull_hidden(bm)
    log("low tris", n0, "-> culled", len(bm.faces))
    bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    return o, names, whole


def cull_hidden(bm):
    """Delete faces from which no ray reaches open space."""
    bm.faces.ensure_lookup_table(); bm.normal_update()
    bvh = BVHTree.FromBMesh(bm)
    dirs = []
    N = 40
    for i in range(N):
        z = 1 - (i + .5) / N; a = i * 2.399963; r = math.sqrt(1 - z * z)
        dirs.append((r * math.cos(a), r * math.sin(a), z))
    dead = []
    for f in bm.faces:
        n = f.normal
        if n.length < .5: dead.append(f); continue
        t = n.orthogonal().normalized(); b = n.cross(t)
        a, c, d = (v.co for v in f.verts)
        m = max(2, min(9, int(max((a - c).length, (c - d).length, (d - a).length) / .07) + 2))
        seen = False
        for i in range(m):
            for j in range(m - i):
                u, v = (i + .33) / m, (j + .33) / m
                p = a + (c - a) * u + (d - a) * v + n * .0008
                for x, y, z in dirs:
                    if bvh.ray_cast(p, t * x + b * y + n * z, 60)[0] is None:
                        seen = True; break
                if seen: break
            if seen: break
        if not seen: dead.append(f)
    bmesh.ops.delete(bm, geom=dead, context="FACES")


def unwrap(o, size, bottom_scale=.5):
    vl = bpy.context.view_layer; vl.update()
    for x in [q for q in vl.objects if q]: x.select_set(False)
    o.select_set(True); vl.objects.active = o
    me = o.data
    me.uv_layers.new(name="UVMap")
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(52), island_margin=0, area_weight=.3, correct_aspect=True, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    # islands, less texture for undersides
    bm = bmesh.new(); bm.from_mesh(me); uv = bm.loops.layers.uv.active; bm.faces.ensure_lookup_table()
    seen = [False] * len(bm.faces); isl = 0
    for f0 in bm.faces:
        if seen[f0.index]: continue
        st, comp = [f0], []; seen[f0.index] = True
        while st:
            f = st.pop(); comp.append(f)
            for l in f.loops:
                r = l.link_loop_radial_next
                g = r.face
                if g is not f and not seen[g.index] and (l[uv].uv - r.link_loop_next[uv].uv).length < 1e-6 and (l.link_loop_next[uv].uv - r[uv].uv).length < 1e-6:
                    seen[g.index] = True; st.append(g)
        isl += 1
        A = sum(f.calc_area() for f in comp); nz = sum(f.normal.z * f.calc_area() for f in comp) / max(A, 1e-9)
        s = bottom_scale if nz < -.5 else (.8 if nz < .2 else 1.0)
        if s != 1:
            c = sum((l[uv].uv for f in comp for l in f.loops), Vector((0, 0))) / sum(len(f.loops) for f in comp)
            for f in comp:
                for l in f.loops: l[uv].uv = c + (l[uv].uv - c) * s
    # hard edges exactly at UV seams that are also real edges; everything else smooth
    for e in bm.edges:
        sm = True
        if len(e.link_loops) == 2:
            a, r = e.link_loops
            seam = (a[uv].uv - r.link_loop_next[uv].uv).length > 1e-6 or (a.link_loop_next[uv].uv - r[uv].uv).length > 1e-6
            if seam and e.calc_face_angle(0) > math.radians(20): sm = False
        else: sm = False
        e.smooth = sm
    for f in bm.faces: f.smooth = True
    bm.to_mesh(me); bm.free()
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.select_all(action="SELECT")
    bpy.ops.uv.pack_islands(rotate=True, scale=True, margin_method="FRACTION", margin=6.0 / size, shape_method="CONCAVE")
    bpy.ops.object.mode_set(mode="OBJECT")
    a = np.empty(len(me.loops) * 2, np.float32); me.uv_layers[0].data.foreach_get("uv", a); a = a.reshape(-1, 3, 2)
    area = np.abs(np.cross(a[:, 1] - a[:, 0], a[:, 2] - a[:, 0])).sum() / 2 if False else (np.abs((a[:, 1, 0] - a[:, 0, 0]) * (a[:, 2, 1] - a[:, 0, 1]) - (a[:, 2, 0] - a[:, 0, 0]) * (a[:, 1, 1] - a[:, 0, 1])).sum() / 2)
    log("uv islands", isl, "coverage %.0f%%" % (area * 100))


def rebuild_whole(o, whole):
    """The uncut mesh with the UVs of the cut one.  Faces that were hidden borrow one texel of their nearest visible neighbour,
    so parts can be left out in far LODs without looking into open shells."""
    from mathutils.kdtree import KDTree
    me = o.data; uv = me.uv_layers[0].data
    key = lambda q, vs: tuple(sorted(tuple(round(c, 5) for c in vs[i].co) for i in q.vertices)) + (q.normal.x > 0,)
    known = {}
    kd = KDTree(len(me.polygons))
    for p in me.polygons:
        known[key(p, me.vertices)] = {tuple(round(c, 5) for c in me.vertices[v].co): uv[l].uv.copy() for v, l in zip(p.vertices, p.loop_indices)}
        kd.insert(p.center, p.index)
    kd.balance()
    whole.uv_layers.new(name="UVMap"); wu = whole.uv_layers[0].data
    for p in whole.polygons:
        k = known.get(key(p, whole.vertices))
        if k:
            for v, l in zip(p.vertices, p.loop_indices): wu[l].uv = k[tuple(round(c, 5) for c in whole.vertices[v].co)]
        else:
            best = min(kd.find_n(p.center, 12), key=lambda h: h[2] - .3 * me.polygons[h[1]].normal.dot(p.normal))
            q = me.polygons[best[1]]; m = sum((uv[l].uv for l in q.loop_indices), Vector((0, 0))) / 3
            for i, l in enumerate(p.loop_indices): wu[l].uv = m + Vector(((i == 1) * 1e-4, (i == 2) * 1e-4))
    whole.shade_smooth(); whole.set_sharp_from_angle(angle=math.radians(35))
    w = bpy.data.objects.new(o.name + "_w", whole); bpy.context.scene.collection.objects.link(w)
    return w


def split_groups(o, names):
    out = {}
    for i, n in enumerate(names):
        c = o.copy(); c.data = o.data.copy(); c.name = "lo_" + n
        bpy.context.scene.collection.objects.link(c)
        bm = bmesh.new(); bm.from_mesh(c.data); g = bm.faces.layers.int["grp"]
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f[g] != i], context="FACES")
        bm.to_mesh(c.data); bm.free()
        if c.data.polygons: out[n] = c
        else: bpy.data.objects.remove(c)
    return out


# ------------------------------------------------------------------ baking
def bake(hi, lo, mod, size, ss=2, samples=8, extrude=.07):
    sc = bpy.context.scene
    S.gpu(); sc.cycles.samples = samples; sc.cycles.use_denoising = False
    R = size * ss
    data = {}
    tgt = bpy.data.materials.new("bake_target"); tgt.use_nodes = True
    node = tgt.node_tree.nodes.new("ShaderNodeTexImage"); tgt.node_tree.nodes.active = node; node.select = True
    for o in lo.values():
        o.data.materials.clear(); o.data.materials.append(tgt); o.hide_render = True
        o.data.polygons.foreach_set("material_index", [0] * len(o.data.polygons))
    b = sc.render.bake
    b.use_selected_to_active = True; b.use_cage = True; b.cage_object = None; b.cage_extrusion = extrude; b.max_ray_distance = 0
    b.margin = 0; b.use_clear = False; b.normal_space = "TANGENT"
    b.normal_r, b.normal_g, b.normal_b = "POS_X", "POS_Y", "POS_Z"
    vl = bpy.context.view_layer
    for mode in ("base", "orm", "smooth", "emit", "normal"):
        t0 = time.time()
        im = bpy.data.images.new("bk_" + mode, R, R, alpha=True, float_buffer=True); im.colorspace_settings.name = "Non-Color"
        im.pixels.foreach_set(np.zeros(R * R * 4, np.float32))
        node.image = im
        pbrmats.make(mode, heat=getattr(mod, "HEAT", None), soot=getattr(mod, "SOOT", None), ao_dist=getattr(mod, "AO_DIST", 1.0))
        for n, o in lo.items():
            for x in [q for q in vl.objects if q]: x.select_set(False)
            o.hide_render = False
            hi[n].select_set(True); o.select_set(True); vl.objects.active = o
            bpy.ops.object.bake(type="NORMAL" if mode == "normal" else "EMIT")
            o.hide_render = True
        a = np.empty(R * R * 4, np.float32); im.pixels.foreach_get(a); a = a.reshape(R, R, 4)
        if mode == "base": data["cov"] = a[..., 3] > .5
        data[mode] = a[..., :3].astype(np.float16); del a
        bpy.data.images.remove(im)
        log("baked", mode, "%.0fs" % (time.time() - t0))
    return data


def fill(a, mask):
    """Fills the empty texels from ever coarser averages of the covered ones, so that no mip level picks up background."""
    lv = [(a * mask[..., None], mask.astype(np.float32))]
    while lv[-1][1].shape[0] > 1:
        c, m = lv[-1]; h = m.shape[0] // 2
        w = m.reshape(h, 2, h, 2).sum((1, 3)); s = (c * m[..., None]).reshape(h, 2, h, 2, -1).sum((1, 3))
        lv.append((s / np.maximum(w, 1e-6)[..., None], (w > 0).astype(np.float32)))
    up = lv[-1][0]
    for c, m in lv[-2::-1]:
        u = up.repeat(2, 0).repeat(2, 1); up = np.where(m[..., None] > 0, c, u)
    return up


def down(a, mask, ss):
    if ss == 1: return a, mask
    h = a.shape[0] // ss
    m = mask.astype(np.float32)
    s = (a * m[..., None]).reshape(h, ss, h, ss, -1).sum((1, 3)); w = m.reshape(h, ss, h, ss).sum((1, 3))
    return s / np.maximum(w, 1)[..., None], w > 0


def srgb(x):
    x = np.clip(x, 0, 1); return np.where(x <= .0031308, x * 12.92, 1.055 * x ** (1 / 2.4) - .055)


def save(path, rgb, alpha=None):
    h, w = rgb.shape[:2]
    im = bpy.data.images.new("out", w, h, alpha=alpha is not None, float_buffer=False); im.colorspace_settings.name = "Non-Color"
    im.alpha_mode = "CHANNEL_PACKED"
    a = np.ones((h, w, 4), np.float32); a[..., :3] = rgb
    if alpha is not None: a[..., 3] = alpha
    im.pixels.foreach_set(np.clip(a, 0, 1).ravel()); im.filepath_raw = path; im.file_format = "PNG"
    bpy.context.scene.render.image_settings.compression = 95
    im.save(); bpy.data.images.remove(im)


def write_textures(data, name, ss, final):
    cov = data.pop("cov")
    miss = cov & (data["base"].sum(-1) < 1e-5)
    log("coverage %.0f%%, missed rays %.2f%%" % (cov.mean() * 100, 100 * miss.sum() / max(1, cov.sum())))
    ok = cov & ~miss
    res = {}
    for m, a in data.items():
        a, k = down(a.astype(np.float32), ok, ss)
        if m == "normal":
            v = a * 2 - 1; v /= np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-5); a = v * .5 + .5
        a = fill(a, k)
        if m == "normal": a = a * 2 - 1; a = a / np.maximum(np.linalg.norm(a, axis=-1, keepdims=True), 1e-5) * .5 + .5
        res[m] = a
    if res["base"].shape[0] > final:
        f = res["base"].shape[0] // final
        res = {m: a.reshape(final, f, final, f, 3).mean((1, 3)) for m, a in res.items()}
        v = res["normal"] * 2 - 1; res["normal"] = v / np.maximum(np.linalg.norm(v, axis=-1, keepdims=True), 1e-5) * .5 + .5
    _write(os.path.join(OUT, name), res)
    t = data["orm"][..., 2][ok]
    log("team colour covers %.0f%% of the texture area in use" % (100 * (t > .3).mean()))


def _write(p, res):
    save(p + "_BaseColor.png", srgb(res["base"]))
    save(p + "_Normal.png", res["normal"])
    save(p + "_Emission.png", srgb(res["emit"]))
    save(p + "_Mask.png", res["orm"], res["smooth"][..., 0])        # last: the game takes the model as soon as this exists


# ------------------------------------------------------------------ LODs and export
def decimated(me, want):
    """New mesh with about `want` triangles."""
    c = bpy.data.objects.new("dec", me); bpy.context.scene.collection.objects.link(c)
    m = c.modifiers.new("d", "DECIMATE"); m.ratio = want / len(me.polygons); m.use_collapse_triangulate = True
    dg = bpy.context.evaluated_depsgraph_get()
    r = bpy.data.meshes.new_from_object(c.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
    bpy.data.objects.remove(c)
    return r


def lod(o, name, target=None, drop=0.0):
    """Near LOD: copy of o without parts smaller than drop, reduced to target triangles."""
    me = o.data.copy()
    if drop:
        bm = bmesh.new(); bm.from_mesh(me); s = bm.faces.layers.float["psize"]
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f[s] < drop], context="FACES")
        bm.to_mesh(me); bm.free()
    if target and target < len(me.polygons): me = decimated(me, target)
    me.name = name; c = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(c)
    return c


def islands(w):
    """Closed parts of the uncut mesh with the area that can be seen of each: [(area, bmesh)]."""
    bm = bmesh.new(); bm.from_mesh(w.data); lay = bm.faces.layers.int.new("isl"); n = 0
    for f in bm.faces: f[lay] = -1
    for f in bm.faces:
        if f[lay] >= 0: continue
        todo = [f]; f[lay] = n
        while todo:
            for v in todo.pop().verts:
                for g in v.link_faces:
                    if g[lay] < 0: g[lay] = n; todo.append(g)
        n += 1
    seen = bm.copy(); cull_hidden(seen); area = [0.0] * n
    for f in seen.faces: area[f[seen.faces.layers.int["isl"]]] += f.calc_area()
    seen.free()
    faces = [[] for _ in range(n)]
    for f in bm.faces: faces[f[lay]].append(f.index)
    bm.free()
    return area, faces


def far_lod(w, name, target, parts):
    """Far LOD: every closed part gets triangles by its visible area and is reduced on its own, so parts never tear; the smallest go."""
    area, faces = parts; big = .005 * sum(area); round_min = 44 if target > 800 else 26        # large round parts (engines) collapse to pyramids below this
    k = target / sum(a ** .6 for a in area); best = None; lo, hi = 0.0, None

    def make(k):
        out = bmesh.new()
        for a, fs in zip(area, faces):
            want = k * a ** .6
            if a > big and len(fs) > 120: want = max(want, round_min)
            if want < 6: continue
            bm = bmesh.new(); bm.from_mesh(w.data); bm.faces.ensure_lookup_table(); keep = set(fs)
            bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.index not in keep], context="FACES")
            me = bpy.data.meshes.new("p"); bm.to_mesh(me); bm.free()
            if len(me.polygons) > max(want, 12): r = decimated(me, max(want, 12)); bpy.data.meshes.remove(me); me = r
            out.from_mesh(me); bpy.data.meshes.remove(me)
        cull_hidden(out)
        return out
    for _ in range(7):
        bm = make(k); n = len(bm.faces)
        if n <= target:
            if best: best.free()
            best = bm; lo = k
            if n > .93 * target: break
        else: bm.free(); hi = k
        k = (lo + hi) / 2 if hi else k * min(2.0, target / max(n, 1) * 1.1)
    me = bpy.data.meshes.new(name); best.to_mesh(me); best.free()
    for m in w.data.materials: me.materials.append(m)
    me.shade_smooth(); me.set_sharp_from_angle(angle=math.radians(50))
    c = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(c)
    return c


def export(name, objs, empties, head=None):
    """Standard Y-up metre FBX, every node with zero rotation and unit scale (see fbxraw.py for the check).
    Authored (x, y, z) -> FBX (-x, z, y); Unity mirrors X on import -> (x, z, y)."""
    from io_scene_fbx import export_fbx_bin
    mat = bpy.data.materials.new(name)
    root = bpy.data.objects.new(name, None); bpy.context.scene.collection.objects.link(root)
    conv = lambda v: (-v[0], v[2], v[1])
    allobs = [root]
    if head is not None:
        hd = bpy.data.objects.new("Head", None); bpy.context.scene.collection.objects.link(hd)
        hd.parent = root; hd.location = conv(head); allobs.append(hd)
    for o in objs:
        me = o.data; me.materials.clear(); me.materials.append(mat)
        me.polygons.foreach_set("material_index", [0] * len(me.polygons))
        for at in ("grp", "psize"):
            if at in me.attributes: me.attributes.remove(me.attributes[at])
        for v in me.vertices: v.co = conv(v.co)
        me.update(); allobs.append(o)
        o.parent = root
        if head is not None and "_Head_" in o.name:
            for v in me.vertices: v.co -= Vector(conv(head))
            o.parent = hd
    for n, p in empties.items():
        e = bpy.data.objects.new(n, None); bpy.context.scene.collection.objects.link(e)
        e.location = conv(p); e.parent = root; allobs.append(e)
        if head is not None and n.startswith("Muzzle"): e.parent = hd; e.location = Vector(conv(p)) - Vector(conv(head))
    bpy.context.view_layer.update()

    class Rep:
        @staticmethod
        def report(*a): print(a)
    export_fbx_bin.save_single(Rep, bpy.context.scene, bpy.context.evaluated_depsgraph_get(), filepath=os.path.join(OUT, name + ".fbx"),
                               global_matrix=Matrix(), axis_up="Y", axis_forward="-Z", global_scale=1.0, apply_unit_scale=True,
                               apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=False, context_objects=allobs,
                               object_types={"MESH", "EMPTY"}, mesh_smooth_type="OFF", use_mesh_modifiers=False, colors_type="NONE",
                               use_mesh_edges=False, use_tspace=False, use_triangles=False, use_custom_props=False, bake_anim=False,
                               add_leaf_bones=False, path_mode="STRIP")


def centroid(me):
    tot, acc = 0.0, Vector()
    for p in me.polygons:
        a, b, c = (me.vertices[i].co for i in p.vertices); d = a.dot(b.cross(c)); tot += d; acc += (a + b + c) * d
    return acc / (4 * tot)


LODS = ((.35, None, .003), (.08, None, None), (None, 590, None))         # share or triangles, smallest part kept; None: far LOD from the uncut mesh


def only(o, name, gids, keep):
    """Copy of o with just (or without) the faces of the given groups."""
    c = o.copy(); c.data = o.data.copy(); c.name = name; bpy.context.scene.collection.objects.link(c)
    bm = bmesh.new(); bm.from_mesh(c.data); g = bm.faces.layers.int["grp"]
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if (f[g] in gids) != keep], context="FACES")
    bm.to_mesh(c.data); bm.free()
    return c


def same_uv(name, ls):
    """True if LOD0 has the same UVs as the exported file, so that the textures on disk still fit."""
    def uvs(o):
        a = np.empty(len(o.data.loops) * 2, np.float32); o.data.uv_layers[0].data.foreach_get("uv", a); return a
    mine = {o.name: uvs(o) for o in ls if o.name.endswith("_LOD0")}
    for o in ls: o.name += "_new"
    before = set(bpy.data.objects); mats = set(bpy.data.materials)
    bpy.ops.import_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"))
    new = [o for o in bpy.data.objects if o not in before]
    old = {o.name: uvs(o) for o in new if o.type == "MESH" and o.name in mine}
    for o in new: bpy.data.objects.remove(o)
    for m in set(bpy.data.materials) - mats: bpy.data.materials.remove(m)          # keeps the material name free for the export
    for o in ls: o.name = o.name[:-4]
    return all(n in old and len(old[n]) == len(a) and np.abs(old[n] - a).max() < 1e-4 for n, a in mine.items())


def run(modname, size=4096, final=None, ss=1, samples=20, dry=False, geometry_only=False):
    """The module gives NAME, build(kit), EMPTIES and optionally HEAT, SOOT, AO_DIST, LODS, ORIGIN, HEAD (pivot), TEX, BAKE."""
    mod = importlib.import_module(modname)
    size = getattr(mod, "BAKE", size); final = final or getattr(mod, "TEX", 2048)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    kh, kl = hs.Kit("hi", 3), hs.Kit("lo", 3, getattr(mod, "FINE", None))
    mod.build(kh); mod.build(kl)
    log(modname, "high tris", sum(len(p) - 2 for b in kh.bufs.values() for p in b.f))
    low, names, whole = join_low(kl, mod.NAME)
    unwrap(low, size, getattr(mod, "BOTTOM", .5))
    if dry: return low, whole
    data = None
    if not geometry_only:
        hi = kh.objects("hi_")
        parts = split_groups(low, names)
        low.hide_render = True
        data = bake(hi, parts, mod, size, ss, samples)
        for o in list(parts.values()) + list(hi.values()): bpy.data.objects.remove(o)
    pivot = getattr(mod, "HEAD", None)
    gids = {i for i, n in enumerate(names) if n.startswith("head")}
    w = rebuild_whole(low, whole)
    if pivot: src = [(only(low, "b", gids, False), only(w, "wb", gids, False), "_Base"), (only(low, "h", gids, True), only(w, "wh", gids, True), "_Head")]
    else: src = [(low, w, "")]
    ls = []
    n0 = len(low.data.polygons); size = max(low.dimensions)               # smallest parts are given relative to the length
    for o, far, tag in src:
        ls.append(lod(o, "%s%s_LOD0" % (mod.NAME, tag))); parts = None
        for i, (rt, t, d) in enumerate(getattr(mod, "LODS", LODS)):
            n = len(o.data.polygons)
            want = int(rt * n) if rt else int(t * n / n0); nm = "%s%s_LOD%d" % (mod.NAME, tag, i + 1)
            if d is None: parts = parts or islands(far); ls.append(far_lod(far, nm, want, parts))
            else: ls.append(lod(o, nm, want, d * size))
    for o in {q for s in src for q in s[:2]} | {low, w}: bpy.data.objects.remove(o)
    org = getattr(mod, "ORIGIN", None)
    c = Vector(org) if org else centroid(ls[0].data)
    c.x = 0
    for o in ls:
        for v in o.data.vertices: v.co -= c
    log("LOD tris", [sum(len(o.data.polygons) for o in ls if o.name.endswith("LOD%d" % i)) for i in range(4)], "origin", tuple(round(x, 3) for x in c))
    if geometry_only and not same_uv(mod.NAME, ls):
        log("UVs differ from the exported file: nothing written, do a full bake"); return
    export(mod.NAME, ls, {n: Vector(p) - c for n, p in mod.EMPTIES.items()}, Vector(pivot) - c if pivot else None)
    if data: write_textures(data, mod.NAME, ss, final)


if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]
    run(a[0], geometry_only="geometry" in a)          # "geometry": new LODs and FBX for textures that exist already
