"""Reads node transforms and geometry straight from a binary FBX (no Blender importer involved) and
reproduces what Unity's importer does: metres from UnitScaleFactor, local TRS as stored, X mirrored
(right-handed FBX to left-handed Unity)."""
import os, sys, math
import bpy
import numpy as np
from mathutils import Matrix, Vector, Euler
try:
    from bl_ext.blender_org.io_scene_fbx import parse_fbx            # if it ever becomes an extension
except Exception:
    from io_scene_fbx import parse_fbx


def _props(el):
    out = {}
    for c in el.elems:
        if c.id in (b"Properties70",):
            for p in c.elems:
                out[p.props[0].decode()] = p.props[4:]
    return out


def read(path):
    root, ver = parse_fbx.parse(path)
    top = {e.id: e for e in root.elems}
    gs = _props(top[b"GlobalSettings"])
    nodes, geos, links = {}, {}, []
    mats = {}
    for e in top[b"Objects"].elems:
        if e.id == b"Model":
            p = _props(e)
            nodes[e.props[0]] = dict(
                name=e.props[1].split(b"\x00")[0].decode(), kind=e.props[2].decode(),
                t=tuple(p.get("Lcl Translation", (0, 0, 0)))[:3], r=tuple(p.get("Lcl Rotation", (0, 0, 0)))[:3],
                s=tuple(p.get("Lcl Scaling", (1, 1, 1)))[:3], pre=tuple(p.get("PreRotation", (0, 0, 0)))[:3],
                geo=None, parent=None, mats=[], extra=[k for k in p if k.startswith("Geometric")])
        elif e.id == b"Geometry":
            geos[e.props[0]] = e
        elif e.id == b"Material":
            mats[e.props[0]] = e.props[1].split(b"\x00")[0].decode()
    for c in top[b"Connections"].elems:
        a, b = c.props[1], c.props[2]
        if a in nodes and b in nodes:
            nodes[a]["parent"] = b
        elif a in geos and b in nodes:
            nodes[b]["geo"] = geos[a]
        elif a in mats and b in nodes:
            nodes[b]["mats"].append(mats[a])

    def world(n):
        m = Matrix.Translation(n["t"]) @ Euler([math.radians(x) for x in n["r"]], "XYZ").to_matrix().to_4x4() @ Matrix.Diagonal((*n["s"], 1))
        return (world(nodes[n["parent"]]) if n["parent"] else Matrix()) @ m
    unit = gs["UnitScaleFactor"][0] / 100.0
    for n in nodes.values():
        w = world(n)
        n["world"] = w
        n["pos"] = (-w.translation.x * unit, w.translation.y * unit, w.translation.z * unit)
        n["parent_name"] = nodes[n["parent"]]["name"] if n["parent"] else None
        if n["geo"]:
            v = np.array(next(c for c in n["geo"].elems if c.id == b"Vertices").props[0], dtype=float).reshape(-1, 3)
            M = np.array(w)
            v = (v @ M[:3, :3].T + M[:3, 3]) * unit
            v[:, 0] *= -1
            n["unity_verts"] = v
            n["layers"] = [c.id.decode() for c in n["geo"].elems if c.id.startswith(b"LayerElement")]
    axes = {k: gs[k][0] for k in ("UpAxis", "UpAxisSign", "FrontAxis", "FrontAxisSign", "CoordAxis", "CoordAxisSign", "UnitScaleFactor")}
    return axes, list(nodes.values())


if __name__ == "__main__":
    for f in sys.argv[sys.argv.index("--") + 1:]:
        ax, ns = read(f)
        print(os.path.basename(f), ax)
        for n in ns:
            print("  %-22s <- %-14s %-5s T%s R%s S%s %s" % (n["name"], n["parent_name"], n["kind"], [round(x, 3) for x in n["t"]],
                  [round(x, 3) for x in n["r"]], [round(x, 3) for x in n["s"]], n["mats"]),
                  ("min %s max %s" % (n["unity_verts"].min(0).round(2), n["unity_verts"].max(0).round(2))) if n["geo"] else "pos %s" % ([round(x, 2) for x in n["pos"]],))
