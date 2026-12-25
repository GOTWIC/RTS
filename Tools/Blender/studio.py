"""Realistic look-dev studio (Cycles / OptiX): one hard sun, dim fill, Poly Haven HDRI for reflections."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, warnings
warnings.filterwarnings("ignore")
from mathutils import Vector, Matrix

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
CACHE = os.environ.get("RTS_ART_CACHE", os.path.join(os.environ.get("TEMP", "."), "rts_art_cache"))
PREVIEWS = os.path.join(ROOT, "docs", "art")


def gpu():
    p = bpy.context.preferences.addons["cycles"].preferences
    p.compute_device_type = "OPTIX"
    p.get_devices()
    for d in p.devices:
        d.use = d.type == "OPTIX"
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    sc.cycles.device = "GPU"


def setup(samples=96, bg=(.006, .008, .013), sun=5.0, fill=.45, hdri=.35, clear=True):
    if clear:
        bpy.ops.wm.read_factory_settings(use_empty=True)
    gpu()
    sc = bpy.context.scene
    sc.cycles.samples = samples
    sc.cycles.use_denoising = True
    sc.cycles.denoiser = "OPENIMAGEDENOISE"
    sc.view_settings.view_transform = "AgX"
    sc.view_settings.look = "AgX - Medium High Contrast"
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
    nt = w.node_tree; nt.nodes.clear()
    N, L = nt.nodes.new, nt.links.new
    env = N("ShaderNodeTexEnvironment"); env.image = bpy.data.images.load(os.path.join(CACHE, "hdri", "studio_small_09.hdr"))
    b1 = N("ShaderNodeBackground"); b1.inputs[1].default_value = hdri; L(env.outputs[0], b1.inputs[0])
    b2 = N("ShaderNodeBackground"); b2.inputs[0].default_value = (*bg, 1)
    lp, mx, out = N("ShaderNodeLightPath"), N("ShaderNodeMixShader"), N("ShaderNodeOutputWorld")
    L(lp.outputs[0], mx.inputs[0]); L(b1.outputs[0], mx.inputs[1]); L(b2.outputs[0], mx.inputs[2]); L(mx.outputs[0], out.inputs[0])
    for rot, e, col, ang in (((48, 0, 125), sun, (1, .96, .90), .009), ((65, 0, -50), fill, (.55, .7, 1), .2)):
        l = bpy.data.lights.new("sun", "SUN"); l.energy = e; l.color = col; l.angle = ang
        o = bpy.data.objects.new("sun", l); sc.collection.objects.link(o)
        o.rotation_euler = [math.radians(x) for x in rot]
    return sc


def shoot(path, center, width, pitch, heading=0, res=(1600, 900), fov=30):
    """Camera looks at center from `pitch` degrees above the horizon, from compass `heading` (0 = from -Y)."""
    sc = bpy.context.scene
    c = bpy.data.cameras.new("c"); o = bpy.data.objects.new("c", c); sc.collection.objects.link(o)
    c.angle = math.radians(fov)
    dist = width / 2 / math.tan(c.angle / 2)
    c.clip_start = dist * .01; c.clip_end = dist * 20
    p, h = math.radians(pitch), math.radians(heading)
    d = Vector((math.sin(h) * math.cos(p), -math.cos(h) * math.cos(p), math.sin(p)))
    o.location = Vector(center) + d * dist
    o.rotation_euler = (math.pi / 2 - p, 0, h)
    sc.camera = o
    sc.render.resolution_x, sc.render.resolution_y = res
    if path.lower().endswith(".jpg"):
        sc.render.image_settings.file_format = "JPEG"; sc.render.image_settings.quality = 90
    else:
        sc.render.image_settings.file_format = "PNG"; sc.render.image_settings.compression = 95
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(o)


def fit(objs, length, loc=(0, 0, 0), heading=0):
    """Scale root objects so the largest horizontal size = length, centre at loc."""
    bpy.context.view_layer.update()
    pts = [o.matrix_world @ Vector(c) for o in objs if o.type == "MESH" for c in o.bound_box]
    lo = Vector([min(p[i] for p in pts) for i in range(3)]); hi = Vector([max(p[i] for p in pts) for i in range(3)])
    s = length / max(hi.x - lo.x, hi.y - lo.y)
    M = Matrix.Translation(loc) @ Matrix.Rotation(math.radians(heading), 4, "Z") @ Matrix.Scale(s, 4) @ Matrix.Translation(-(lo + hi) / 2)
    for o in objs:
        if o.parent is None:
            o.matrix_world = M @ o.matrix_world
    bpy.context.view_layer.update()
    return hi - lo


def pbr(name, base=None, normal=None, rough=None, metal=None, emit=None, color=(.5, .5, .5)):
    """Plain metal/rough material from image paths (used for the reference models)."""
    m = bpy.data.materials.new(name); m.use_nodes = True
    nt = m.node_tree; b = nt.nodes["Principled BSDF"]

    def img(p, data):
        n = nt.nodes.new("ShaderNodeTexImage"); n.image = bpy.data.images.load(p, check_existing=True)
        if data:
            n.image.colorspace_settings.name = "Non-Color"
        return n
    b.inputs["Base Color"].default_value = (*color, 1); b.inputs["Roughness"].default_value = .5
    if base: nt.links.new(img(base, False).outputs[0], b.inputs["Base Color"])
    if rough: nt.links.new(img(rough, True).outputs[0], b.inputs["Roughness"])
    if metal: nt.links.new(img(metal, True).outputs[0], b.inputs["Metallic"])
    if emit:
        nt.links.new(img(emit, False).outputs[0], b.inputs["Emission Color"]); b.inputs["Emission Strength"].default_value = 2
    if normal:
        n = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(img(normal, True).outputs[0], n.inputs[1]); nt.links.new(n.outputs[0], b.inputs["Normal"])
    return m
