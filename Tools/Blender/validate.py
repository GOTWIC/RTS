"""Checks finished assets from the exported FBX and PNG files.  validate.py -- [name ...]"""
import os, sys, math, glob, importlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh, numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
from mathutils.interpolate import poly_3d_calc
import fbxraw, studio as S

OUT = os.environ.get("RTS_ART_OUT") or os.path.join(S.ROOT, "Assets", "Game", "Art", "Models")       # RTS_ART_OUT: build elsewhere, then publish.sh
def rules(name):
    """Limits per family; empties come from the module that builds the asset."""
    mod = importlib.import_module(MODULES[name])
    base = dict(share=(.35, .08), lod3=620, tex=getattr(mod, "TEX", 2048), empties=list(mod.EMPTIES), head=getattr(mod, "HEAD", None) is not None, team=(.06, .30))
    if name.startswith("Turret"): base.update(lod0=(8000, 24000))
    elif name.startswith("Station"): base.update(lod0=(20000, 65000), share=(.35, .12), lod3=2700)
    else: base.update(lod0=(8000 if name[5:] in ("Support", "Fighter", "Scout", "Fighter_B", "Scout_B", "Support_B") else 12000, 40000))
    base.update(getattr(mod, "RULES", {}))                      # an asset may bring its own limits (class XL: capitalkit.py)
    return base


MODULES = {"Ship_Frigate": "frigate", "Ship_Artillery": "artillery", "Turret_Laser": "turret_laser", "Turret_Flak": "turret_flak", "Turret_Missile": "turret_missile",
           "Ship_Conqueror": "conqueror", "Ship_Support": "support", "Ship_Fighter": "fighter", "Ship_Scout": "scout",
           "Station_T1": "station_t1", "Station_T2": "station_t2", "Station_T3": "station_t3", "Ship_Fighter_B": "fighter_b", "Ship_Frigate_B": "frigate_b",
           "Ship_Artillery_B": "artillery_b", "Ship_Scout_B": "scout_b", "Ship_Support_B": "support_b", "Ship_Conqueror_B": "conqueror_b"}
MODULES.update({"Ship_Dreadnought": "dreadnought", "Ship_Carrier": "carrier", "Ship_HeavyFighter": "heavyfighter", "Ship_SuperDreadnought": "superdreadnought", "Ship_CarrierHeavy": "carrierheavy", "Ship_Interceptor": "interceptor"})
MODULES.update({"Ship_VoidFighter": "void_fighter", "Ship_VoidDestroyer": "void_destroyer", "Ship_VoidArtillery": "void_artillery", "Ship_Wormhole": "void_wormhole", "Ship_ShieldShip": "shieldship", "Ship_Stealth": "stealth", "Ship_RadarShip": "radarship", "Ship_Jammer": "jammer"})


def overlap(me, res=2048):
    """Share of used texels that are covered by more than one triangle (interior samples only)."""
    n = len(me.loops); uv = np.empty(n * 2, np.float32); me.uv_layers[0].data.foreach_get("uv", uv); uv = uv.reshape(-1, 3, 2) * res
    cnt = np.zeros((res, res), np.uint16)
    for t in uv:
        lo, hi = np.floor(t.min(0)).astype(int), np.ceil(t.max(0)).astype(int)
        lo = np.clip(lo, 0, res - 1); hi = np.clip(hi, lo + 1, res)
        ys, xs = np.mgrid[lo[1]:hi[1], lo[0]:hi[0]] + .5
        a, b, c = t; d = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
        if abs(d) < 1e-6: continue
        u = ((xs - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (ys - a[1])) / d
        v = ((b[0] - a[0]) * (ys - a[1]) - (xs - a[0]) * (b[1] - a[1])) / d
        cnt[lo[1]:hi[1], lo[0]:hi[0]] += ((u > 1e-4) & (v > 1e-4) & (u + v < 1 - 1e-4)).astype(np.uint16)
    return (cnt > 1).sum() / max(1, (cnt > 0).sum()), (cnt > 0).mean()


def backfaces(me):
    """Share of the surface that is seen from behind by 26 outside cameras (flipped or missing faces)."""
    v = [x.co.copy() for x in me.vertices]; bvh = BVHTree.FromPolygons(v, [tuple(p.vertices) for p in me.polygons])
    lo = Vector([min(p[i] for p in v) for i in range(3)]); hi = Vector([max(p[i] for p in v) for i in range(3)])
    c, r = (lo + hi) / 2, (hi - lo).length
    bad = tot = 0
    for x in (-1, 0, 1):
        for y in (-1, 0, 1):
            for z in (-1, 0, 1):
                d = Vector((x, y, z))
                if d.length == 0: continue
                d.normalize(); a = d.orthogonal().normalized(); b = d.cross(a)
                for i in range(48):
                    for j in range(48):
                        h = bvh.ray_cast(c + d * r + a * r * ((i + .5) / 48 - .5) + b * r * ((j + .5) / 48 - .5), -d)
                        if h[0] is not None:
                            tot += 1; bad += h[1].dot(d) < -1e-3
    return bad / max(1, tot)


def team_share(me, mask, n=220):
    """Share of the top view that carries team paint."""
    v = [x.co.copy() for x in me.vertices]; bvh = BVHTree.FromPolygons(v, [tuple(p.vertices) for p in me.polygons])
    lo = [min(p[i] for p in v) for i in range(3)]; hi = [max(p[i] for p in v) for i in range(3)]
    up = Vector((0, 1, 0)) if hi[1] - lo[1] < hi[2] - lo[2] else Vector((0, 0, 1))         # mesh data keeps the FBX axes
    a, b = (0, 2) if up.y else (0, 1); c = 1 if up.y else 2
    uv = me.uv_layers[0].data; hit = team = 0
    for i in range(n):
        for j in range(n):
            o = Vector((0, 0, 0)); o[a] = lo[a] + (hi[a] - lo[a]) * (i + .5) / n; o[b] = lo[b] + (hi[b] - lo[b]) * (j + .5) / n; o[c] = hi[c] + 1
            p, _, f, _ = bvh.ray_cast(o, -up)
            if p is None: continue
            pl = me.polygons[f]; w = poly_3d_calc([v[k] for k in pl.vertices], p)
            q = sum((uv[l].uv * x for l, x in zip(pl.loop_indices, w)), Vector((0, 0)))
            hit += 1; team += mask[min(mask.shape[0] - 1, int(q.y * mask.shape[0])), min(mask.shape[1] - 1, int(q.x * mask.shape[1]))] > .3
    return team / max(1, hit)


def png(path):
    im = bpy.data.images.load(path); im.colorspace_settings.name = "Non-Color"; im.alpha_mode = "CHANNEL_PACKED"
    w, h = im.size; a = np.empty(w * h * 4, np.float32); im.pixels.foreach_get(a); bpy.data.images.remove(im)
    return w, h, a.reshape(h, w, 4)


def check(name):
    R = rules(name); bad = []; f = os.path.join(OUT, name + ".fbx")

    def t(ok, msg):
        print("   %s %s" % ("ok  " if ok else "FAIL", msg)); bad.append(msg) if not ok else None
    print(name)
    ax, nodes = fbxraw.read(f)
    by = {n["name"]: n for n in nodes}
    t(ax["UpAxis"] == 1 and ax["FrontAxis"] == 2 and ax["CoordAxisSign"] == 1 and ax["UnitScaleFactor"] == 100, "FBX axes Y up, unit 1 m")
    t(all(max(map(abs, n["r"])) < 1e-4 and max(abs(s - 1) for s in n["s"]) < 1e-5 for n in nodes), "all %d nodes: rotation 0, scale 1" % len(nodes))
    tags = ["_Base", "_Head"] if R["head"] else [""]
    ls = [[by.get("%s%s_LOD%d" % (name, g, i)) for g in tags] for i in range(4)]
    t(all(all(q) for q in ls), "LOD0-3 present")
    t(all(n["mats"] == [name] for q in ls for n in q), "one material slot '%s' on every LOD" % name)
    if R["head"]: t(all(by[n]["parent_name"] == "Head" for n in by if n.startswith("Muzzle") or "_Head_" in n), "turning parts and muzzles are children of Head")
    v = np.concatenate([q["unity_verts"] for q in ls[0]]); lo, hi = v.min(0), v.max(0)
    print("        Unity bounds min %s max %s size %s" % (lo.round(2), hi.round(2), (hi - lo).round(2)))
    if R["head"] or name.startswith("Station"): t(abs(lo[1]) < .02 or name.startswith("Station"), "stands on the ground (lowest point %.3f)" % lo[1])
    if "Engine_0" in by and "Muzzle_0" in by: t(by["Engine_0"]["pos"][2] < 0 and by["Engine_0"]["pos"][2] < by["Muzzle_0"]["pos"][2], "bow is +Z (engines behind, guns ahead)")
    miss = [e for e in R["empties"] if e not in by]; t(not miss, "empties %s" % (miss or "complete"))
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f)
    me = []
    for i in range(4):                                  # join base and head for the counts
        obs = [bpy.data.objects["%s%s_LOD%d" % (name, g, i)] for g in tags]
        m = bpy.data.meshes.new("j%d" % i); bm = bmesh.new()
        for o in obs:
            q = o.data.copy(); q.transform(Matrix.Translation(o.matrix_world.inverted().to_3x3() @ o.matrix_world.translation) if R["head"] else Matrix()); bm.from_mesh(q)
        bm.to_mesh(m); bm.free(); me.append(m)
    n = [len(m.polygons) for m in me]
    t(all(len(p.vertices) == 3 for m in me for p in m.polygons), "all triangles")
    t(R["lod0"][0] <= n[0] <= R["lod0"][1], "LOD0 %d triangles" % n[0])
    for i in (1, 2): t(abs(n[i] / n[0] - R["share"][i - 1]) < .05, "LOD%d %d triangles (%.0f%%)" % (i, n[i], 100 * n[i] / n[0]))
    t(n[3] <= R["lod3"], "LOD3 %d triangles" % n[3])
    t(sum(p.area <= 1e-10 for p in me[0].polygons) == 0, "no zero-area faces in LOD0")
    uv = np.empty(len(me[0].loops) * 2, np.float32); me[0].uv_layers[0].data.foreach_get("uv", uv); t(uv.min() >= 0 and uv.max() <= 1, "UVs inside 0-1")
    o, c = overlap(me[0]); t(o < R.get("overlap", .004), "UV overlap %.2f%% of used texels, atlas use %.0f%%" % (o * 100, c * 100))
    for i in range(4):
        b = backfaces(me[i]); t(b < (.007, .010, .04, .10)[i], "LOD%d back faces visible from outside %.2f%%" % (i, b * 100))
    for s in ("BaseColor", "Normal", "Mask", "Emission"):
        p = os.path.join(OUT, "%s_%s.png" % (name, s))
        if not os.path.exists(p): t(False, s + " missing"); continue
        w, h, a = png(p); extra = ""
        if s == "Normal": l = np.linalg.norm(a[..., :3] * 2 - 1, axis=-1); extra = "length %.3f, mean Z %.2f" % (l.mean(), (a[..., 2] * 2 - 1).mean())
        if s == "Mask":
            tm = team_share(me[0], a[..., 2]); t(R["team"][0] <= tm <= R["team"][1], "team colour on %.0f%% of the surface seen from above" % (tm * 100))
        if s == "Mask": extra = "smoothness %.2f +/- %.2f" % (a[..., 3].mean(), a[..., 3].std())
        t(w == h == R["tex"], "%s %dx%d %.1f MB %s" % (s, w, h, os.path.getsize(p) / 1e6, extra))
    print("   =>", "PASS" if not bad else "%d PROBLEMS" % len(bad))
    return not bad


if __name__ == "__main__":
    names = sys.argv[sys.argv.index("--") + 1:] or [n for n in MODULES if os.path.exists(os.path.join(OUT, n + "_Mask.png"))]
    r = [check(n) for n in names]
    if not all(r): sys.exit(1)
