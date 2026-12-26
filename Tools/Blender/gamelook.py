"""The light of the game, for judging colours: sun, nebula light, ambient colours and reflection panels of SpaceLighting.cs / SkyBuilder.cs,
team colour and outline of Hull.shader, ACES.
gamelook.py -- hi  module     out.jpg view,view blue,red      high-poly source with its bake materials
gamelook.py -- fin Ship_Name  out.jpg view,view blue,red      exported FBX + textures"""
import os, sys, math, importlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, numpy as np
from mathutils import Vector
import studio as S, pbrmats

lin = lambda h: tuple(((h >> s & 255) / 255) ** 2.2 for s in (16, 8, 0))
TEAMS = {"blue": lin(0x3D9BFF), "red": lin(0xFF4B3A), "green": lin(0x46D369), "gold": lin(0xFFC23D)}
pbrmats.TEAM.update(TEAMS)
to_b = lambda x, y, z: Vector((x, z, y))                     # Unity -> Blender


def env(size=256):
    """Reflection panels as an equirectangular picture."""
    h, w = size, size * 2; u = (np.arange(w) + .5) / w; v = (np.arange(h) + .5) / h
    ph = (u - .5) * 2 * np.pi; th = (v - .5) * np.pi; ph, th = np.meshgrid(ph, th)
    d = np.stack([np.cos(th) * np.sin(ph), np.cos(th) * -np.cos(ph) * -1, np.sin(th)], -1)      # Blender: the middle of the picture is +Y ... checked below
    # Blender maps u = atan2(y, -x) / 2pi + .5
    a = (u * 2 - 1) * np.pi; a = np.broadcast_to(a, (h, w)); d = np.stack([-np.cos(th) * np.cos(a), np.cos(th) * np.sin(a), np.sin(th)], -1)
    im = np.array([.035, .045, .065]) * (1.2 + d[..., 2:3])
    for c, e, p, wd in (((1, .93, .82), 2.6, (-.62, .62, -.48), .30), ((.35, .55, 1), .9, (.85, .25, .45), .45), ((.8, .85, 1), .55, (.1, .95, .3), .5), ((.9, .45, .35), .25, (-.3, -.3, .9), .5)):
        t = np.array(to_b(*p).normalized()); an = np.arccos(np.clip(d @ t, -1, 1))[..., None]; im = im + np.array(c) * e * np.exp(-an * an / (wd * wd))
    o = bpy.data.images.new("env", w, h, float_buffer=True); o.colorspace_settings.name = "Non-Color"
    o.pixels.foreach_set(np.concatenate([im, np.ones((h, w, 1))], -1).astype(np.float32).ravel()); o.update(); return o


def setup(samples=80):
    bpy.ops.wm.read_factory_settings(use_empty=True); S.gpu(); sc = bpy.context.scene
    sc.cycles.samples = samples; sc.cycles.use_denoising = True; sc.cycles.denoiser = "OPENIMAGEDENOISE"; sc.cycles.max_bounces = 3
    vt = [i.identifier for i in type(sc.view_settings).bl_rna.properties["view_transform"].enum_items]
    for t in ("ACES 1.3", "ACES 2.0", "AgX"):
        try: sc.view_settings.view_transform = t; break
        except TypeError: pass
    print("view transform", sc.view_settings.view_transform, vt); sc.view_settings.exposure = .35
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; b = pbrmats.NB.__new__(pbrmats.NB); nt = w.node_tree; nt.nodes.clear(); N, L = nt.nodes.new, nt.links.new
    e = N("ShaderNodeTexEnvironment"); e.image = env(); refl = N("ShaderNodeBackground"); L(e.outputs[0], refl.inputs[0])
    tc = N("ShaderNodeTexCoord"); sx = N("ShaderNodeSeparateXYZ"); L(tc.outputs["Generated"], sx.inputs[0]); mr = N("ShaderNodeMapRange"); mr.inputs[1].default_value = -1; L(sx.outputs[2], mr.inputs[0])
    r = N("ShaderNodeValToRGB"); L(mr.outputs[0], r.inputs[0]); g = lambda *c: tuple(x ** 2.2 for x in c) + (1,)
    r.color_ramp.elements[0].color = g(.12, .11, .12); r.color_ramp.elements[1].color = g(.34, .40, .50); r.color_ramp.elements.new(.5).color = g(.22, .25, .32)
    amb = N("ShaderNodeBackground"); L(r.outputs[0], amb.inputs[0]); bg = N("ShaderNodeBackground"); bg.inputs[0].default_value = (.0022, .0030, .0055, 1)
    lp = N("ShaderNodeLightPath"); m1, m2, out = N("ShaderNodeMixShader"), N("ShaderNodeMixShader"), N("ShaderNodeOutputWorld")
    L(lp.outputs["Is Glossy Ray"], m1.inputs[0]); L(amb.outputs[0], m1.inputs[1]); L(refl.outputs[0], m1.inputs[2])
    L(lp.outputs["Is Camera Ray"], m2.inputs[0]); L(m1.outputs[0], m2.inputs[1]); L(bg.outputs[0], m2.inputs[2]); L(m2.outputs[0], out.inputs[0])
    for d, en, col, sh in (((-.621, -.616, .485), 4.2, (1, .955 ** 2.2, .89 ** 2.2), True), ((.587, -.407, -.700), 1.1, (.45 ** 2.2, .62 ** 2.2, 1), False)):
        l = bpy.data.lights.new("l", "SUN"); l.energy = en * math.pi; l.color = col; l.angle = .009; l.use_shadow = sh
        o = bpy.data.objects.new("l", l); sc.collection.objects.link(o); o.rotation_euler = to_b(*d).to_track_quat("-Z", "Y").to_euler()


def outline(team):
    """Team-coloured edge of Hull.shader on every material."""
    for m in bpy.data.materials:
        if not m.use_nodes or m.get("rim"): continue
        nt = m.node_tree; out = next((n for n in nt.nodes if n.type == "OUTPUT_MATERIAL"), None)
        if not out or not out.inputs[0].links: continue
        m["rim"] = 1; src = out.inputs[0].links[0].from_socket; N, L = nt.nodes.new, nt.links.new
        lw = N("ShaderNodeLayerWeight"); lw.inputs[0].default_value = .5; p = N("ShaderNodeMath"); p.operation = "POWER"; p.inputs[1].default_value = 3; L(lw.outputs["Facing"], p.inputs[0])
        q = N("ShaderNodeMath"); q.operation = "MULTIPLY_ADD"; q.inputs[1].default_value = .32; q.inputs[2].default_value = .015; L(p.outputs[0], q.inputs[0])
        e = N("ShaderNodeEmission"); e.inputs[0].default_value = (*TEAMS[team], 1); L(q.outputs[0], e.inputs[1]); a = N("ShaderNodeAddShader"); L(src, a.inputs[0]); L(e.outputs[0], a.inputs[1]); L(a.outputs[0], out.inputs[0])


#        centre (x length)  width (x length)  pitch heading
VIEW = {"g": ((0, 0, 0), 1.45, 50, 28, (1500, 1000)), "b": ((0, 0, 0), 1.45, 50, 160, (1500, 1000)), "t": ((0, 0, 0), 1.25, 88, 0, (1000, 1000)), "c": ((.02, -.12, .02), .62, 36, 38, (1600, 1000)),
        "p": ((.03, .24, .02), .62, 36, 142, (1600, 1000)), "l": ((0, 0, 0), 1.45, 24, 65, (1500, 900)), "u": ((0, 0, 0), 1.45, -40, 28, (1500, 1000))}

if __name__ == "__main__":
    kind, name, out, views, teams = sys.argv[sys.argv.index("--") + 1:][:5]
    for ti, team in enumerate(teams.split(",")):
        if kind == "hi":
            mod = importlib.import_module(name); import hs
            setup(); k = hs.Kit("hi", 3); mod.build(k); k.objects("hi_"); pbrmats.make("beauty", team, heat=getattr(mod, "HEAT", None), soot=getattr(mod, "SOOT", None)); ln = mod.LEN; outline(team)
        else:
            import present
            _load = present.load

            def load(*a, **kw):                              # copies of one ship: Blender numbers equal names, so earlier ones are renamed
                for i, o in enumerate(bpy.data.objects): o.name = "old_%d" % i
                return _load(*a, **kw)
            present.load = load
            present.TEAM = TEAMS
        for v in views.split(","):
            p = out.replace(".jpg", "_%s_%s.jpg" % (team, v))
            if kind == "fin":
                setup()
                if v == "small":                             # as in a battle: several ships, 90 units of space across
                    for x, y, h in ((-16, 9, 20), (8, 12, -10), (24, -4, 60), (-6, -10, 0), (-28, -12, -30)): present.load(name, team if (x + y) % 2 else ("red" if team == "blue" else "blue"), (x, y, 0), heading=h)
                    for t in (team,): outline(team)
                    S.shoot(p, (0, 0, 0), 84, 52, 0, (1600, 900), 40); continue
                if v == "lods":
                    q = present.load(name, team)[1]; ln = max(max(o.dimensions) for o in q if o.type == "MESH"); setup()
                    for i in range(4): present.load(name, team, ((i - 1.5) * ln * .95, 0, 0), lod=i)
                    outline(team); S.shoot(p, (0, 0, 0), ln * 4.1, 60, 0, (1800, 640), 40); continue
                q = present.load(name, team)[1]; ln = max(max(o.dimensions) for o in q if o.type == "MESH"); outline(team)
            c, w, pt, hd, res = VIEW[v]; S.shoot(p, tuple(x * ln for x in c), w * ln, pt, hd, res, 40)
