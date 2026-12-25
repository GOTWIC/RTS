"""Renders the FINISHED game asset (exported FBX + baked textures only) in the studio.
present.py -- Ship_Frigate outprefix [views] [team]"""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from mathutils import Vector, Matrix
import studio as S, pbrmats, reference

OUT = os.environ.get("RTS_ART_OUT") or os.path.join(S.ROOT, "Assets", "Game", "Art", "Models")       # RTS_ART_OUT: build elsewhere, then publish.sh
TEXDIR = os.environ.get("RTS_TEXDIR", OUT)


def game_material(name, team="blue"):
    """Same maths as the Unity shader: see pbrmats.TEAM."""
    m = bpy.data.materials.new("gm_" + name + team); m.use_nodes = True
    b = pbrmats.NB(m)
    def img(s, data):
        q = b.n("ShaderNodeTexImage"); q.image = bpy.data.images.load(os.path.join(TEXDIR, "%s_%s.png" % (name, s)), check_existing=True)
        q.image.colorspace_settings.name = "Non-Color" if data else "sRGB"; q.image.alpha_mode = "CHANNEL_PACKED"
        return q
    base, nrm, msk, emi = img("BaseColor", 0), img("Normal", 1), img("Mask", 1), img("Emission", 0)
    r, g, bl = b.sep(msk.outputs[0])[:3]
    p = b.n("ShaderNodeBsdfPrincipled")
    col = b.team_mix(base.outputs[0], bl, team)
    ao = b.mixf(.35, 1.0, g)                      # Cycles has its own occlusion; keep only a little of the baked one
    b.l(b.scale(col, ao), p.inputs["Base Color"]); b.l(r, p.inputs["Metallic"])
    b.l(b.m("SUBTRACT", 1.0, msk.outputs[1]), p.inputs["Roughness"])
    n = b.n("ShaderNodeNormalMap"); b.l(nrm.outputs[0], n.inputs[1]); b.l(n.outputs[0], p.inputs["Normal"])
    b.l(emi.outputs[0], p.inputs["Emission Color"]); p.inputs["Emission Strength"].default_value = 4
    b.l(p.outputs[0], b.n("ShaderNodeOutputMaterial").inputs[0])
    return m


def load(name, team="blue", loc=(0, 0, 0), heading=0, lod=0, scale=1.0):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"))
    new = [o for o in bpy.data.objects if o not in before]
    mt = game_material(name, team)
    for o in list(new):
        if "_LOD" in o.name and not o.name.endswith("_LOD%d" % lod): new.remove(o); bpy.data.objects.remove(o); continue
        if o.type == "MESH":
            o.data.materials.clear(); o.data.materials.append(mt)
    root = [o for o in new if o.parent is None][0]
    root.matrix_world = Matrix.Translation(loc) @ Matrix.Rotation(math.radians(180 + heading), 4, "Z") @ Matrix.Scale(scale, 4) @ root.matrix_world
    bpy.context.view_layer.update()
    return root, new


VIEWS = {  # centre, width, pitch, heading, resolution (relative to a 9-unit ship)
    "close": ((.2, .1, .1), 9.5, 32, 40, (1600, 1000)), "front": ((0, .4, .1), 10, 30, 150, (1600, 1000)), "top": ((0, 0, 0), 10.5, 89, 0, (1100, 1100)),
    "detail": ((.3, -1.0, .6), 4.0, 35, 35, (1600, 1000)), "prow": ((.4, 2.9, .2), 4.0, 35, 145, (1600, 1000)), "stern": ((0, -3.2, .1), 5, 22, 20, (1600, 1000))}

if __name__ == "__main__":
    a = sys.argv[sys.argv.index("--") + 1:]
    name, out, views = a[0], a[1], a[2].split(",")
    team = a[3] if len(a) > 3 else "blue"
    for v in views:
        S.setup(samples=96)
        if v == "bar":                                       # next to the Unitron, same length, same light
            load(name, "red", (-4.6, 0, 0), heading=-0)
            n = reference.load("unitron"); S.fit(n, 9, (5.0, 0, 0))
            S.shoot(out + "_bar.jpg", (0, 0, 0), 20, 50, 0, (1800, 1000))
        elif v == "bar2":
            load(name, "red", (-4.6, 0, 0), heading=20)
            n = reference.load("unitron"); S.fit(n, 9, (5.0, 0, 0), heading=20)
            S.shoot(out + "_bar2.jpg", (0, -1, 0), 17, 28, 0, (1800, 900))
        elif v == "rts":                                     # gameplay distance: several ships small on screen
            for i, (x, y, h) in enumerate(((-9, 3, 20), (3, 7, -10), (12, -3, 60), (-3, -7, 0), (-18, -6, -30))):
                load(name, ("blue", "red", "green", "blue", "red")[i], (x, y, 0), heading=h)
            S.shoot(out + "_rts.jpg", (0, 0, 0), 52, 58, 0, (1600, 900))
        elif v == "lods":
            for i in range(4): load(name, team, ((i - 1.5) * 8, 0, 0), lod=i)
            S.shoot(out + "_lods.jpg", (0, 0, 0), 33, 60, 0, (1800, 700))
        else:
            load(name, team)
            c, w, p, h, res = VIEWS[v]
            pts = [o.matrix_world @ Vector(q) for o in bpy.data.objects if o.type == "MESH" for q in o.bound_box]
            lo, hi = (Vector([f(q[i] for q in pts) for i in range(3)]) for f in (min, max))
            mid = (lo + hi) / 2; f = max(hi.x - lo.x, hi.y - lo.y) / 9.2
            S.shoot("%s_%s.jpg" % (out, v), tuple(mid[i] + c[i] * f for i in range(3)), w * f, p, h, res)
