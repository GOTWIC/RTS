"""Renders the models that are already in the game with the same studio, as the quality bar (read only)."""
import os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import studio as S

A = os.path.join(S.ROOT, "Assets", "MyAssets")


def _imp(f):
    b = set(bpy.data.objects)
    if f.endswith(".blend"):
        with bpy.data.libraries.load(f) as (src, dst):
            dst.objects = src.objects
        for o in dst.objects:
            if o and o.type == "MESH":
                bpy.context.scene.collection.objects.link(o)
    else:
        bpy.ops.wm.fbx_import(filepath=f)
    n = [o for o in bpy.data.objects if o not in b]
    for o in list(n):
        if o.type in ("CAMERA", "LIGHT"):
            n.remove(o); bpy.data.objects.remove(o)
    return n


def load(which):
    if which == "unitron":
        U = os.path.join(A, "ImportedAssets", "Spaceship Unitron"); T = os.path.join(U, "Texture")
        n = _imp(os.path.join(U, "Spaceship.fbx"))
        mm = {k: S.pbr(k, *[os.path.join(T, "%s_%s.jpg" % (k, s)) for s in ("Base_color", "Normal_OpenGL", "Roughness", "Metallic", "Emissive")])
              for k in ("Osn", "Turbine")}
        for o in n:
            for s in getattr(o, "material_slots", []):
                s.material = mm["Turbine" if s.material and "urb" in s.material.name else "Osn"]
    elif which == "hv":
        H = os.path.join(A, "ExtraModels", "helveta-space-battle-ship")
        n = _imp(os.path.join(H, "source", "HV.fbx"))
    elif which == "station":
        P = os.path.join(A, "ExtraModels", "space-station")
        n = _imp(os.path.join(P, "source", "p_887_spaceStation.fbx")); t = os.path.join(P, "textures", "MergedBake_Bake1_PBR_")
        m = S.pbr("st", *[t + s + ".png" for s in ("Diffuse", "Normal", "Roughness", "Metalness", "Emission")])
        for o in n:
            for s in getattr(o, "material_slots", []):
                s.material = m
    elif which == "turret1":
        n = _imp(os.path.join(A, "ImportedAssets", "Turret1", "3d-model.fbx"))
    elif which == "turret2":
        n = _imp(os.path.join(A, "ImportedAssets", "Turret2", "gun_TBS_001C.blend"))
    return n


if __name__ == "__main__":
    out = sys.argv[-1]
    for w in ("unitron", "hv", "station", "turret1", "turret2"):
        S.setup()
        n = load(w)
        print(w, "tris", sum(len(p.vertices) - 2 for o in n if o.type == "MESH" for p in o.data.polygons), "size", S.fit(n, 9))
        S.shoot(os.path.join(out, "bar_%s.jpg" % w), (0, 0, 0), 11, 35, 35, res=(1100, 750))
