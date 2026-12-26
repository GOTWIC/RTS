"""Design language of the void fleet: smooth bodies along curved spines, segmented shells that float over a glowing inner layer,
rings and claws instead of nozzles, prongs instead of barrels.  Used by the void ships (void_*.py) on top of hs.py; the void station has its own kit (voidkit.py).
Importing this module replaces pbrmats.make by its own materials: bake void ships in a process of their own."""
import math, bisect, os, sys
from hs import *
import parts as P
import bpy, bmesh
import pbrmats
from pbrmats import NB, MATS

TAU = 2 * math.pi
FINER = [1.0]                                                # factor on the shells' segments in the game mesh (small ships are seen from closer)
SEG = [.28]                                                  # length of one mesh segment of a shell; bigger ships set more


# ================================================================== materials
#             base colour             metal rough  irid  engraving
VIOLET = "yellow"                                            # hp_yellow is not used by the void fleet: here it is the violet of the few accent plates
SPEC = {                                                     # clean black and graphite, violet only as an accent
    "paint":  ((.0415, .0392, .0412), .16, .44, 1.0, .0),    # satin shell: every plate is either near-black or dark graphite
    "paint2": ((.0098, .0091, .0098), .14, .46, .0, .0),     # black ceramic
    "team":   ((.300, .300, .300), 0.0, .50, 0.0, .0),       # lacquer in the team colour, only narrow bands and tips
    "dark":   ((.0065, .0060, .0068), .25, .50, .0, .0),     # inner structure
    "steel":  ((.440, .420, .445), 1.0, .28, .0, .0),        # bright neutral metal
    "black":  ((.004, .004, .0045), 0.0, .20, .0, .0),
    "nozzle": ((.165, .155, .170), 1.0, .33, .0, .0),
    "copper": ((.270, .235, .300), 1.0, .30, .0, .0),        # energy lines: dull silver
    "red":    ((.200, .030, .120), .2, .35, .0, .0),
    "white":  ((.600, .590, .610), 0.0, .40, .0, .0),
    "yellow": ((.0400, .0080, .0900), .35, .36, .0, .0),     # VIOLET
    "glass":  ((.006, .005, .008), 0.0, .07, .0, .0),
    "window": ((.012, .012, .013), 0.0, .12, .0, .0),
    "light":  ((.016, .014, .018), 0.0, .30, .0, .0),
    "glow":   ((.014, .008, .020), 0.0, .50, .0, .0),
}
EMIT = {"window": (1.0, .82, .74), "light": (.66, .50, 1.0), "glow": (.130, .012, .80)}


def make(mode="beauty", team="blue", heat=None, ao_dist=1.0, wear=1.0, soot=None):
    for name in MATS:
        base, metal, rough, irid, engr = SPEC[name]
        mt = bpy.data.materials.get("hp_" + name) or bpy.data.materials.new("hp_" + name)
        mt.use_nodes = True; b = NB(mt)
        tc = b.n("ShaderNodeTexCoord"); co = tc.outputs["Object"]
        rnd = b.n("ShaderNodeAttribute", attribute_name="rnd").outputs["Fac"]
        bev = b.n("ShaderNodeBevel", samples=6); bev.inputs[0].default_value = .010
        ain = b.n("ShaderNodeAmbientOcclusion", samples=8, inside=True, only_local=True); ain.inputs["Distance"].default_value = .016
        edge = b.m("SUBTRACT", 1.0, ain.outputs["AO"], clamp=True)
        acv = b.n("ShaderNodeAmbientOcclusion", samples=10); acv.inputs["Distance"].default_value = .12
        cav = b.m("SUBTRACT", 1.0, acv.outputs["AO"], clamp=True)
        aof = b.n("ShaderNodeAmbientOcclusion", samples=16); aof.inputs["Distance"].default_value = ao_dist
        big = b.noise(co, .9, 3); mid = b.noise(co, 5.0, 6, .6); fine = b.noise(co, 60.0, 4, .7)
        flow = b.noise(co, 1.6, 5, .6, stretch=(5.0, .7, 5.0))                                   # streaks along the hull

        if name == "paint":                                     # the plate decides: near-black or graphite, nothing changes inside it
            col = b.scale(base, b.add(b.mul(b.ss(rnd, .40, .60), .74), b.add(.24, b.mul(rnd, .10))))
        else: col = b.scale(base, b.add(.92, b.mul(rnd, .16)))
        met, rgh = metal, b.add(rough, b.mul(b.m("SUBTRACT", mid, .5), .05))
        teamv = 1.0 if name == "team" else 0.0
        hgt = b.mul(fine, .012)
        if engr:                                                # nacre: fine flowing lines along the hull, broken up in fields
            wv = b.n("ShaderNodeTexWave", wave_type="BANDS", bands_direction="X", wave_profile="SIN"); b.l(co, wv.inputs["Vector"])
            for i_, v_ in (("Scale", 5.5), ("Distortion", 7.0), ("Detail", 2.0), ("Detail Scale", .55), ("Detail Roughness", .4)): wv.inputs[i_].default_value = v_
            ln = b.mul(b.ss(wv.outputs["Fac"], .90, .985), b.mul(b.ss(b.noise(co, 1.7, 3), .47, .60), engr))
            col = b.mix(b.mul(ln, .55), col, (.010, .008, .018) if name != "team" else (.10, .10, .10)); hgt = b.m("SUBTRACT", hgt, b.mul(ln, .35))
            rgh = b.add(rgh, b.mul(b.ss(b.noise(co, 2.6, 4), .40, .62), .10))
        if name in ("paint", "paint2", "team", "nozzle", "dark", VIOLET):                               # edges are polished, not chipped
            ps = b.n("ShaderNodeAttribute", attribute_name="psize").outputs["Fac"]
            e = b.mul(b.mul(b.ss(edge, .14, .46), b.ss(ps, .03, .25, .1, 1.0)), {"dark": .25, "team": .12, VIOLET: .60}.get(name, .85))
            col = b.mix(e, col, (.46, .44, .47) if name != "team" else (.34, .33, .34)); met = b.mixf(e, metal, 1.0); rgh = b.mixf(e, rgh, .24)
            if name == "team": teamv = b.mul(teamv, b.m("SUBTRACT", 1.0, e, clamp=True))
        if name not in ("window", "light", "glow", "glass"):    # only depth, hardly any dirt
            gr = b.mul(b.ss(cav, .12, .70), .80)
            col = b.mix(gr, col, (.006, .005, .010)); rgh = b.mixf(b.mul(gr, .6), rgh, .60)
            if name == "team": teamv = b.mul(teamv, b.m("SUBTRACT", 1.0, b.mul(gr, .35)))
        rgh = b.m("MINIMUM", b.m("MAXIMUM", rgh, .06), .95)
        bp = b.n("ShaderNodeBump"); bp.inputs["Strength"].default_value = .9; bp.inputs["Distance"].default_value = .010
        b.l(hgt, bp.inputs["Height"]); b.l(bev.outputs[0], bp.inputs["Normal"]); nrm = bp.outputs[0]

        em = (0, 0, 0)
        if name in EMIT:
            pulse = b.noise(co, 3.2, 3, .6)
            em = b.scale(EMIT[name], b.add(.35, b.mul(b.ss(pulse, .30, .72), 1.0)) if name == "glow" else b.add(.65, b.mul(rnd, .4)))
        out = b.n("ShaderNodeOutputMaterial")
        if mode == "beauty":
            p = b.n("ShaderNodeBsdfPrincipled"); b.l(b.team_mix(col, teamv, team), p.inputs["Base Color"])
            b._set(p.inputs["Metallic"], met); b._set(p.inputs["Roughness"], rgh); b.l(nrm, p.inputs["Normal"])
            if name in EMIT: b._set(p.inputs["Emission Color"], em); p.inputs["Emission Strength"].default_value = 2.6 if name == "glow" else 4
            b.l(p.outputs[0], out.inputs[0])
        elif mode == "normal":
            d = b.n("ShaderNodeBsdfDiffuse"); b.l(nrm, d.inputs["Normal"]); b.l(d.outputs[0], out.inputs[0])
        else:
            e = b.n("ShaderNodeEmission")
            if mode == "base": b._set(e.inputs[0], col)
            elif mode == "emit": b._set(e.inputs[0], em)
            else:
                c = b.n("ShaderNodeCombineColor")
                for i, v in enumerate((met, aof.outputs["AO"], teamv) if mode == "orm" else (b.m("SUBTRACT", 1.0, rgh), 0.0, 0.0)): b._set(c.inputs[i], v)
                b.l(c.outputs[0], e.inputs[0])
            b.l(e.outputs[0], out.inputs[0])


pbrmats.make = make


# ================================================================== smooth bodies
class Body:
    """Closed smooth body along a curved spine.  Stations (x, y, z, half width, half height[, roll]); t = 0..1 by length; angle 0 = side (right of
    the travel from bow to stern), 90 = top.  e: 1 ellipse, less = boxier, more = sharper sides."""
    def __init__(s, st, e=1.0, up=(0, 0, 1), flat=1.0):
        q = [tuple(p) + (0,) * (6 - len(p)) for p in st]; s.e, s.up, s.flat = e, Vector(up), flat; N = 60; s.v = []
        for i in range(len(q) - 1):
            a, b, c, d = q[max(0, i - 1)], q[i], q[i + 1], q[min(len(q) - 1, i + 2)]
            h = [(Vector(u[:3]) - Vector(w[:3])).length + 1e-6 for u, w in ((b, a), (c, b), (d, c))]
            for j in range(N + (i == len(q) - 2)):
                t = j / N; r = []
                for k in range(6):                                              # Hermite with tangents limited by the step lengths
                    m0 = (c[k] - a[k]) / (h[0] + h[1]) * h[1] if i else c[k] - b[k]; m1 = (d[k] - b[k]) / (h[1] + h[2]) * h[1] if i < len(q) - 2 else c[k] - b[k]
                    t2, t3 = t * t, t * t * t; r.append((2 * t3 - 3 * t2 + 1) * b[k] + (t3 - 2 * t2 + t) * m0 + (3 * t2 - 2 * t3) * c[k] + (t3 - t2) * m1)
                r[3], r[4] = max(r[3], .004), max(r[4], .004); s.v.append(r)
        s.l = [0.0]
        for a, b in zip(s.v[:-1], s.v[1:]): s.l.append(s.l[-1] + (Vector(a[:3]) - Vector(b[:3])).length)
        s.len = s.l[-1]

    def at(s, t):
        """centre, tangent, side, up, half width, half height"""
        w = min(max(t, 0), 1) * s.len; i = min(max(bisect.bisect_right(s.l, w) - 1, 0), len(s.v) - 2); f = (w - s.l[i]) / max(s.l[i + 1] - s.l[i], 1e-9)
        r = [a + (b - a) * f for a, b in zip(s.v[i], s.v[i + 1])]
        a, b = s.v[max(0, i - 5)], s.v[min(len(s.v) - 1, i + 6)]; T_ = (Vector(b[:3]) - Vector(a[:3])).normalized()
        S_ = s.up.cross(T_).normalized(); U = T_.cross(S_)
        if r[5]: c, n = math.cos(math.radians(r[5])), math.sin(math.radians(r[5])); S_, U = S_ * c + U * n, U * c - S_ * n
        return Vector(r[:3]), T_, S_, U, r[3], r[4]

    def p(s, t, a, off=0.0):
        C, _, S_, U, w, h = s.at(t); a = math.radians(a); c, n = math.cos(a), math.sin(a)
        x = w * math.copysign(abs(c) ** s.e, c); y = h * math.copysign(abs(n) ** s.e, n) * (s.flat if n < 0 else 1)
        q = C + S_ * x + U * y
        return q + s.n(t, a * 180 / math.pi) * off if off else q

    def n(s, t, a):
        d, g = .006, 2.0; t = min(max(t, d), 1 - d)
        u = s.p(t, a + g) - s.p(t, a - g); v = s.p(t + d, a) - s.p(t - d, a); m = u.cross(v)
        C, _, S_, U, w, h = s.at(t); o = s.p(t, a) - C
        if m.length < 1e-10: return o.normalized()
        m.normalize(); return m if m.dot(o) >= 0 else -m

    def on(s, t, a, off=0.0):
        """Frame on the surface: z outwards, y forward (towards t = 0)."""
        n = s.n(t, a); T_ = s.at(t)[1]; y = -(T_ - n * T_.dot(n)); return frame(s.p(t, a, off), y.cross(n), n)


def tube(k, B, mat="paint2", off=0.0, t0=0.0, t1=1.0, n=(48, 12), m=(40, 12), lv=0, far=True):
    """The body itself (or a layer of it).  mat: name or function (t, a) -> name."""
    if far: note(k, "body", B, t0, t1, getattr(mat, "seam", None))
    nu, nv = (m[0], n[0]) if k.hi else (m[1], n[1]); v, f, mt = [], [], []
    if not k.hi and SINK[0] and off == 0 and far and max(max(q[3:5]) for q in B.v) > .26: off = -SINK[0]
    for j in range(nv + 1):
        t = t0 + (t1 - t0) * j / nv
        for i in range(nu): v.append(B.p(t, 360 * i / nu, off(t) if callable(off) else off))
    for j in range(nv):
        for i in range(nu):
            q = (i + 1) % nu; f.append([j * nu + i, (j + 1) * nu + i, (j + 1) * nu + q, j * nu + q])
            mt.append(mat if isinstance(mat, str) else mat(t0 + (t1 - t0) * (j + .5) / nv, 360 * (i + .5) / nu))
    f.append(list(range(nu))); f.append([nv * nu + i for i in range(nu)][::-1]); mt += [mt[0], mt[-1]]
    c = sum(v, Vector()) / len(v); vol = sum((Vector(v[q[0]]) - c).dot((v[q[1]] - c).cross(v[q[2]] - c)) for q in f)
    if vol < 0: f = [q[::-1] for q in f]
    k.raw(v, f, mt, lv)


FARS = []
A_KEEP = [0]                                                 # 1: far mesh with fewer, rounder main bodies
SINK = [0.0]                                                 # game mesh: big bodies lie this much deeper under their shells, so that reduced meshes stay clean


def note(k, kind, *a):
    """Remember a big shape for the far LOD."""
    if not k.hi: FARS.append((kind, k.stack[-1].copy()) + a)


OUT = {"rect": lambda s: (0, 1), "leaf": lambda s: ((1 - math.sin(math.pi * (.12 + .76 * s)) ** .8) / 2, 1 - (1 - math.sin(math.pi * (.12 + .76 * s)) ** .8) / 2),
       "nose": lambda s: (.5 - .5 * (.16 + .84 * math.sin(math.pi / 2 * min(1, s * 1.25)) ** .75), .5 + .5 * (.16 + .84 * math.sin(math.pi / 2 * min(1, s * 1.25)) ** .75)),
       "tail": lambda s: (.5 - .5 * (.16 + .84 * math.sin(math.pi / 2 * min(1, (1 - s) * 1.25)) ** .75), .5 + .5 * (.16 + .84 * math.sin(math.pi / 2 * min(1, (1 - s) * 1.25)) ** .75))}


def leafed(S, w0, w1):
    """Leaf-shaped cut-out of a surface."""
    def F(u, w):
        s = min(1, max(0, (w - w0) / (w1 - w0))); g = .5 - .34 * math.sin(math.pi * (.10 + .80 * s)) ** .7; return S(g + (1 - 2 * g) * u, w)
    return F


def seam(w=6, at=90, both_=True, cross=()):
    """Material of the layer under the shells: a narrow glowing line at angle `at` (and its mirror), dark elsewhere; cross: t of glowing cross gaps."""
    def f(t, a):
        d = min(abs((a - at + 180) % 360 - 180), abs((a - (180 - at) + 180) % 360 - 180) if both_ else 999)
        return "glow" if (d < w and .07 < t < .93) or any(abs(t - c) < .008 for c in cross) else "dark"
    f.seam = (at, 180 - at) if both_ and at != 90 else (at,)
    return f


def cap(k, B, t0, t1, off=.03, mat="steel", n=(14, 4)):
    """Metal tip over the end of a body, running out in a point.  The end of the body is t0 = 0 or t1 = 1."""
    f = (lambda t: off * min(1, max(0, (t - t0) / (t1 - t0) * 2.2))) if t0 == 0 else (lambda t: off * min(1, max(0, (t1 - t) / (t1 - t0) * 2.2)))
    tube(k, B, mat, f, t0, t1, n=n, m=(32, 8), far=False)


def shell(k, B, t0, t1, a0, a1, h=.06, mat="paint", out="rect", lift=0.0, skew=0.0, c=.012, base=None, n=None, inlay=None, slits=0, dots=0, lv=0, wave=0.0, trace=0):
    """Curved plate over the body from t0 to t1 and angle a0 to a1, outer face at height h (+ lift towards its rear end).  skew: length by which the
    plate is swept back per unit of width.  inlay: colour of a second, smaller skin."""
    fn = OUT[out]
    if a0 > a1: a0, a1 = a1, a0

    def surf(g=0.0, dz=0.0):
        def S(u, w):
            s = (w - t0) / (t1 - t0); lo, hi_ = fn(min(1, max(0, s))); lo, hi_ = lo + g * (hi_ - lo), hi_ - g * (hi_ - lo)
            q = lo + (hi_ - lo) * u; a = a0 + (a1 - a0) * q; t = min(.999, max(.001, w + skew * (q if skew > 0 else q - 1) + wave * math.sin(math.pi * q)))
            nn = B.n(t, a); return B.p(t, a) + nn * (lift * s + dz), nn
        return S
    wide = abs(a1 - a0); L = (t1 - t0) * B.len
    nu, nv = n or (max(2, round(wide / 34)), max(1, round(L / SEG[0])))
    if k.hi: nu, nv = max(10, nu * 5), max(12, nv * 6)
    else: nu, nv = round(nu * FINER[0]), round(nv * FINER[0])
    mark = len(k.cur.s); FARS.append(("shell", k.stack[-1].copy(), surf(), h, t0, t1, wide, L)) if not k.hi else None
    k.skin(surf(), 0, 1, t0, t1, h, base=base if base is not None else -.02, c=c, nu=nu, nv=nv, mat=mat, side="paint2" if mat != "dark" else "dark", lv=lv)
    if not k.hi: k.cur.s[mark:] = [q + 1000 for q in k.cur.s[mark:]]            # tells mid_void which parts are shells
    if inlay and k.hi:                                                       # gills: a leaf-shaped field of fine louvres
        d = (t1 - t0) * .15; w0, w1 = t0 + d, t1 - d; F = leafed(surf(0, h), w0, w1); m = max(8, int((w1 - w0) * B.len / .036))
        k.skin(F, 0, 1, w0, w1, .004, base=-.004, c=.002, nu=nu, nv=nv, mat="black", side="black", lv=1)
        for i in range(m):
            w = w0 + (w1 - w0) * (i + .5) / m; k.pipe([F(.03 + .94 * j / 12, w + d * .35 * math.sin(math.pi * j / 12))[0] for j in range(13)], .0105, (6, 3), inlay if i % 4 else "nozzle", bend=0, lv=1)
        for e in (0, 1): k.pipe([F(e, w0 + (w1 - w0) * j / 20)[0] for j in range(21)], .010, (8, 3), "steel", bend=0, lv=1)
    if k.hi:
        S = surf(0, h)
        for i in range(trace):                                               # inlaid lines that flow together towards the bow
            q = (i - (trace - 1) / 2) / (trace - 1) if trace > 1 else 0; e0, e1 = .13 + .10 * abs(q), .87 - .22 * abs(q)
            pt = lambda s_, q=q: S(.5 + q * (.16 + .62 * s_ ** 1.4), t0 + (t1 - t0) * s_)
            k.pipe([pt(e0 + (e1 - e0) * j / 14)[0] for j in range(15)], .0060, (6, 3), "copper" if trace > 2 and i == trace // 2 else "black", bend=0, lv=1)
            c_, n_ = pt(e1)
            with k.at(frame(c_, (0, 1, .01), n_)): k.lathe([(.015, -.004), (.015, .005), (.009, .007), (.008, .002)], 14, ["steel", "steel", "light", "light"], lv=1)
        for i in range(slits):                                               # row of slits near the rear end
            w = t0 + (t1 - t0) * (.86 - .055 * i); k.pipe([S(.26 + .48 * j / 8, w)[0] for j in range(9)], .0062, (6, 3), "black", bend=0, lv=1)
        for i in range(dots):                                                # inlaid lenses along one edge
            w = t0 + (t1 - t0) * (.18 + .64 * i / max(1, dots - 1)); p, nn = S(.90, w)
            with k.at(frame(p, (0, 1, .01), nn)): k.lathe([(.017, -.004), (.017, .004), (.011, .006), (.010, .001)], 16, ["steel", "steel", "light", "light"], lv=1)


def band(k, B, t, w, a0=6, a1=174, h=.09, second=.36, n=7):
    """Narrow clamp ring over the shells in the team colour, with a finer one behind it: the marking of the void fleet.  w: width in units."""
    if (a0 < 0 or a1 > 180) and a1 - a0 > 110:                                       # a plate that reaches below the horizon on one side would be built inside out
        m = (a0 + a1) / 2; band(k, B, t, w, a0, m, h, second, max(2, n // 2)); band(k, B, t, w, m, a1, h, second, max(2, n // 2)); return
    d = w / B.len
    for i, (a, b) in enumerate([(t, t + d)] + ([(t + d * 1.55, t + d * (1.55 + second))] if second else [])):
        mark = len(FARS); shell(k, B, a, b, a0, a1, h, "team", "rect", c=min(.012, w * .1), n=(n, 1))
        if not k.hi: FARS[mark] = FARS[mark] + ("team",); note(k, "band", B, a, b, a0, a1) if i == 0 else None


def tip(k, B, t0, t1, a0, a1, h, out="tail", n=(3, 3)):
    """End of a fin in the team colour."""
    mark = len(FARS); shell(k, B, t0, t1, a0, a1, h, "team", out, n=n, lift=.004)
    if not k.hi: FARS[mark] = FARS[mark] + ("team",); note(k, "band", B, t0, min(.97, t1), a0, a1)


def vein(k, B, pts, r=.012, mat="glow", off=.0, lv=0, n=24, side=(10, 4)):
    """Line on the body through (t, angle) points."""
    if lv == 1 and not k.hi: return
    q = []; m = n if k.hi else max(2, n // 5)
    for i in range(m + 1):
        s = i / m * (len(pts) - 1); j = min(int(s), len(pts) - 2); f = s - j; q.append(B.p(pts[j][0] + (pts[j + 1][0] - pts[j][0]) * f, pts[j][1] + (pts[j + 1][1] - pts[j][1]) * f, off))
    k.pipe(q, r, side, mat, bend=0, lv=lv)


def ribs(k, B, t0, t1, n, a0=0, a1=360, r=.014, off=.012, mat="paint2", lv=1, alt=None):
    """Hoops round the body."""
    if lv == 1 and not k.hi: return
    for i in range(n):
        t = t0 + (t1 - t0) * (i / max(1, n - 1)); m = 30 if k.hi else 8
        k.pipe([B.p(t, a0 + (a1 - a0) * j / m, off) for j in range(m + 1)], r, (8, 4), alt if alt and i % 2 else mat, bend=0, lv=lv)


def scales(k, B, t0, t1, a0, a1, nt, na, h=.02, mats=("paint2", "paint2", "nozzle"), lv=1):
    """Staggered small scales; for calm areas between shells."""
    dt, da = (t1 - t0) / nt, (a1 - a0) / na
    for i in range(nt):
        for j in range(na):
            a = a0 + da * (j + (.5 if i % 2 else 0)); b = min(a1, a + da * .90)
            if b - a < da * .4: continue
            S = lambda u, w, a=a, b=b, t=t0 + dt * i: (B.p(w, a + (b - a) * u, .012 * (w - t) / dt), B.n(w, (a + b) / 2))
            k.skin(S, 0, 1, t0 + dt * i, t0 + dt * (i + .92), h, base=-.01, c=.005, nu=2, nv=2, mat=k.rng.choice(mats), side="dark", lv=lv)


def ring(k, R, w, h, mats=("paint", "paint2", "dark"), n=(96, 24), gap=None, seg=0, team=(), lv=0):
    """Floating ring round local z: rounded section w (radial) x h, optional segments with gaps."""
    note(k, "ring", R, w, h)
    pr = [(R + w * .5 * math.cos(a) * (1 if math.cos(a) > 0 else 1), h * .5 * math.copysign(abs(math.sin(a)) ** .8, math.sin(a))) for a in [TAU * i / (16 if k.hi else 6) for i in range(16 if k.hi else 6)]]
    if not seg: k.lathe(pr, n, mats[0], closed=True, lv=lv); return
    for s in range(seg):
        a0, a1 = 360 / seg * s + (gap or 4) / 2, 360 / seg * (s + 1) - (gap or 4) / 2; m = max(2, (n[0] if k.hi else n[1]) // seg)
        k.loft([[(r * math.cos(b), r * math.sin(b), z) for r, z in pr] for b in [math.radians(a0 + (a1 - a0) * i / m) for i in range(m + 1)]], "team" if s in team else mats[s % 2], lv=lv)


def claw(k, r0, r1, l, w, th, mat="paint", n=(16, 4), tip=.25, bulge=.35):
    """Curved petal in the plane y = 0 of a rotated frame: starts at radius r0, z = 0, ends at r1, z = l."""
    m = n[0] if k.hi else n[1]; secs = []
    for i in range(m + 1):
        t = i / m; r = r0 + (r1 - r0) * t + bulge * r0 * math.sin(math.pi * t); a = math.atan2((r1 - r0) + bulge * r0 * math.pi * math.cos(math.pi * t), l); ww = w * (1 - (1 - tip) * t ** 1.6); q = th * (1 - .5 * t)
        c, s = math.cos(a), math.sin(a); e = [(-q, -ww * .55), (q * .35, -ww), (q, -ww * .45), (q * 1.15, 0), (q, ww * .45), (q * .35, ww), (-q, ww * .55), (-q * .8, 0)]
        secs.append([(r + u * c, v, l * t - u * s) for u, v in e])
    k.loft(secs, mat)


def void_engine(k, r, l, claws=6, team=(0,), ring_=True):
    """Drive: a glowing throat held by curved claws, a floating ring round the mouth.  Axis along -Y, mounting plane y = 0."""
    note(k, "body", Body([(0, .04, 0, r * .8, r * .8), (0, -l * .3, 0, r * 1.02, r * 1.02), (0, -l, 0, r * .62, r * .62)]), 0, 1, None)
    with k.at(Rx(90)):
        k.lathe([(r * .60, -.06), (r * .92, .0), (r * 1.0, l * .10), (r * .95, l * .24), (r * .80, l * .30), (r * .70, l * .26), (r * .60, l * .16), (.0001, l * .14)], (64, 20), ["paint2", "paint2", "paint2", "steel", "dark", "dark", "glow", "glow"])
        for i in range(3): k.lathe([(r * (.22 + .17 * i), l * .135), (r * (.26 + .17 * i), l * .135), (r * (.26 + .17 * i), l * .175), (r * (.22 + .17 * i), l * .175)], 48, "dark" if i % 2 else "nozzle", closed=True, lv=1)
        k.lathe([(r * .15, l * .10), (r * .17, l * .25), (r * .11, l * .50), (.004, l * .86)], (32, 8), ["nozzle", "light", "light", "light"])
        for i in range(claws):
            with k.at(Rz(360 / claws * (i + .5))):
                claw(k, r * .90, r * .66, l, r * .30 * 6 / claws, r * .075, "team" if i in team else "paint")
                k.pipe([(r * .80, 0, l * .22), (r * .98, 0, l * .45), (r * .84, 0, l * .74)], r * .022, (8, 4), "glow", lv=1)
                with k.at(T(r * 1.03, 0, l * .16), Ry(80)): k.lathe([(r * .07, 0), (r * .07, r * .03), (r * .045, r * .045), (r * .04, r * .01)], 18, ["steel", "steel", "light", "light"], lv=1)
        if ring_:
            with k.at(T(0, 0, l * .60)): ring(k, r * 1.22, r * .10, r * .15, ("paint2", "paint"), (72, 24), seg=3, gap=16)
            for i in range(3):
                with k.at(Rz(120 * i), T(r * 1.22, 0, l * .60)): k.lathe([(r * .035, -r * .16), (r * .05, 0), (r * .035, r * .16)], (14, 6), "light", lv=0)
        for i in range(24):
            with k.at(Rz(15 * i), T(r * .985, 0, l * .06), Ry(90)): k.box(l * .10, r * .10, .010, .003, mat="dark" if i % 2 else "nozzle", lv=1)


def lance(k, l, r, rings=3, prongs=3):
    """Void projector along +Y from y = 0: slim body that opens into prongs round a filament, floating focus rings."""
    note(k, "body", Body([(0, l, 0, r * .30, r * .30), (0, l * .45, 0, r * .62, r * .62)]), 0, 1, None)
    B = Body([(0, l * .55, 0, r * .30, r * .30), (0, l * .46, 0, r * .62, r * .62), (0, l * .30, 0, r * .95, r * .95), (0, l * .10, 0, r, r), (0, -l * .08, 0, r * .72, r * .72), (0, -l * .16, 0, r * .2, r * .2)])
    tube(k, B, "paint2", n=(30, 7), m=(28, 8))
    for a in (35, 145, 270): shell(k, B, .30, .86, a - 44, a + 44, r * .16, "paint", "leaf", n=(2, 2))
    with k.at(Rx(-90)):
        k.lathe([(r * .14, l * .38), (r * .14, l * .82), (.002, l * .97)], (14, 5), "glow")
        for i in range(prongs):
            with k.at(Rz(360 / prongs * i + 90), T(0, 0, l * .40)): claw(k, r * .55, r * .30, l * .60, r * .32, r * .13, "steel" if i % 2 else "nozzle", tip=.30, bulge=.55)
        for i in range(rings):
            with k.at(T(0, 0, l * (.52 + .14 * i))): k.lathe([(r * (1.05 - .14 * i), -r * .09), (r * (1.22 - .14 * i), 0), (r * (1.05 - .14 * i), r * .09), (r * (.95 - .14 * i), 0)], (48, 14), ["paint2", "steel", "dark", "light"], closed=True)


def core(k, r, bands=3, mat="glow"):
    """Ball of void energy with a cage of meridians."""
    note(k, "ball", r)
    n = 16 if k.hi else 7; k.lathe([(max(.002, r * math.sin(math.pi * i / n)), -r * math.cos(math.pi * i / n)) for i in range(n + 1)], (48, 14), mat)
    for i in range(bands):
        with k.at(Rz(180 / bands * i), Rx(90)): k.lathe([(r * .99, -r * .05), (r * 1.06, -r * .035), (r * 1.06, r * .035), (r * .99, r * .05)], (64, 16), "paint2", closed=True)
    for q in (-40, 0, 40):
        c, z = r * math.cos(math.radians(q)), r * math.sin(math.radians(q)); k.lathe([(c, z - r * .022), (c + r * .03, z - r * .022), (c + r * .03, z + r * .022), (c, z + r * .022)], 56, "steel", closed=True, lv=1)


def cockpit(k, y0, y1, z, w, h, bars=(.30, .52, .72)):
    """Smooth canopy from y0 (front) to y1 with thin hoops and a sill of light."""
    L = y0 - y1; B = Body([(0, y0, z - h * .30, .02, .02), (0, y0 - L * .22, z + h * .05, w * .72, h * .62), (0, y0 - L * .50, z + h * .16, w, h * .86), (0, y0 - L * .80, z + h * .18, w * .72, h * .66), (0, y1, z + h * .05, .03, .03)])
    tube(k, B, "glass", n=(40, 9), m=(40, 12))
    for t in bars: ribs(k, B, t, t, 1, -8, 188, .011, .003, "paint2", lv=0)
    for a in (-6, 186): vein(k, B, [(.10, a), (.90, a)], .014, "paint2", .006)
    vein(k, B, [(.08, 90), (.92, 90)], .009, "paint2", .003, lv=1)
    return B


# ================================================================== fittings for the bigger ships
def rows(t0, t1, n, grow=0.0, gap=.0):
    """n rows of plates between t0 and t1; grow: rows get longer towards the stern."""
    w = [1 + grow * i / max(1, n - 1) for i in range(n)]; q, r = t0, []
    for x in w: d = (t1 - t0) * x / sum(w); r.append((q, q + d - gap)); q += d
    return r


def plating(k, B, rws, bands, mats=("paint", "paint", "paint2"), team=(), skip=(), h=.045, lift=.03, seed=1, gills=.18, traces=.45, split=.25, first=None, last=None, nose=None, tail=None):
    """Rows of overlapping shells: rws = [(t0, t1)], bands = [(angle, angle)].  team: plates in violet, skip: left out; sets of (row, band).  Fields are varied: tracery, gills,
    slits, or split in two."""
    import random; g = random.Random(seed); gp = .035 / B.len
    for i, (a, b) in enumerate(rws):
        for j, (a0, a1) in enumerate(bands):
            u, v, w, x = g.random(), g.random(), g.random(), g.random()
            if (i, j) in skip: continue
            tm = (i, j) in team; m = VIOLET if tm else mats[int(x * len(mats)) % len(mats)]; o = "nose" if i == nose else "tail" if i == tail else "rect"; f = {}
            if tm: f = dict(slits=3) if u < .5 else dict(trace=2)
            elif u < gills: f = dict(inlay="paint2")
            elif u < gills + traces: f = dict(trace=2 + int(v * 4))
            elif u < gills + traces + .15: f = dict(dots=4)
            if w < split and o == "rect" and not tm and (b - a) * B.len > .5:
                c = a + (b - a) * (.38 + .24 * v); shell(k, B, a, c - gp, a0, a1, h, m, o, lift * .7, **f); shell(k, B, c, b - gp, a0, a1, h * .75, "paint2" if m == "paint" else "paint", o, lift, trace=int(x * 4))
            else: shell(k, B, a, b - gp, a0, a1, h, m, o, lift, **f)


def windows(k, B, t0, t1, a, n, off=.05, w=.040, l=.062, skip=.15, seed=3):
    """Row of small windows of the human crew, set in a dark strip."""
    import random; g = random.Random(seed)
    vein(k, B, [(t0, a), (t1, a)], .030, "dark", off - .018, n=30)
    for i in range(n):
        lit = g.random() > skip
        with k.at(B.on(t0 + (t1 - t0) * (i + .5) / n, a, off)): k.box(w, l, .022, .006, mat="window" if lit else "black", lv=1)


def iris(k, r, mat="paint2", lit="light"):
    """Round port with curved blades, axis z."""
    k.lathe([(r, -.02), (r, .022), (r * .90, .036), (r * .80, .030), (r * .78, .008), (.0001, .008)], (36, 10), ["steel", mat, mat, "dark", "dark", "dark"])
    for i in range(7):
        with k.at(Rz(360 / 7 * i)): k.pipe([(r * .76, 0, .012), (r * .50, r * .16, .016), (r * .18, r * .10, .014)], r * .055, (6, 3), "nozzle", lv=1)
    k.lathe([(r * .16, .004), (r * .16, .020), (r * .09, .026)], 16, [lit, lit, lit], lv=1)


def projector(k, r, l, prongs=2):
    """Turret-like void projector, axis of the mount z, prongs towards +Y."""
    k.lathe([(r * 1.35, -.03), (r * 1.35, r * .16), (r * 1.15, r * .30), (r * 1.02, r * .30), (r * .98, r * .55), (r * .62, r * .92), (.0001, r * 1.02)], (48, 14), ["paint2", "paint2", "steel", "dark", "paint", "paint", "paint"])
    k.lathe([(r * 1.03, r * .33), (r * 1.07, r * .36), (r * 1.07, r * .42), (r * 1.03, r * .45)], 48, "glow", closed=True, lv=1)
    for i in range(10):
        with k.at(Rz(36 * i), T(r * 1.24, 0, r * .22), Ry(30)): k.lathe([(r * .07, 0), (r * .07, r * .05), (r * .04, r * .07)], 12, ["steel", "steel", "light"], lv=1)
    with k.at(T(0, r * .35, r * .58)): lance(k, l, r * .34, 2, 3)


def orb(k, r, claws=6, tilt=0, team=()):
    """Core sunk in the hull, held by claws; axis z."""
    k.lathe([(r * 1.50, -r * .30), (r * 1.46, r * .06), (r * 1.26, r * .16), (r * 1.12, r * .04), (r * 1.10, -r * .30)], (64, 18), ["paint2", "paint2", "steel", "dark", "dark"])
    core(k, r)
    for i in range(claws):
        with k.at(Rz(360 / claws * (i + .5)), T(0, 0, -r * .05)): claw(k, r * 1.34, r * .78, r * 1.02, r * .20 * 6 / claws, r * .065, "team" if i in team else "paint", tip=.3, bulge=.22)
    for i in range(24):
        with k.at(Rz(15 * i + 4), T(r * 1.37, 0, r * .12), Ry(24)): k.box(r * .10, r * .16, .016, .004, mat="nozzle" if i % 3 else "light", lv=1)


def arm(k, B, glow=(.50, .78), n=12, plates=((.02, .24), (.26, .48))):
    """Holding arm: shells, then an open stretch where the energy shows between fine hoops."""
    lo, hi_ = glow
    tube(k, B, lambda t, a: "glow" if lo < t < hi_ and a % 60 > 24 else "dark", n=(48, 5), m=(48, 8))
    for t0, t1 in plates + ((hi_ + .03, .985),):
        for a0, a1 in ((10, 170), (190, 350)): shell(k, B, t0, t1, a0, a1, .030, "paint" if a0 < 90 else "paint2", "rect", lift=.014, n=(2, 1), trace=2 if a0 < 90 else 0)
    ribs(k, B, lo, hi_, n, 0, 360, .013, .012, "nozzle", lv=1)
    for a in (0, 180): vein(k, B, [(.05, a), (.95, a)], .014, "copper", .034, lv=0)


# ================================================================== far LOD
def far_void(w, name, target, under=False):
    """Far mesh of a void ship: one simple closed skin per body at the height of its shells, every face takes the texel that comes closest to what the
    textures show there.  Glowing seams become thin strips.  Needs finished textures (bake.py -- module geometry).
    under: only the dark bodies below the shells, sunk a little, with their seams (for the middle LOD)."""
    import numpy as np
    from mathutils.bvhtree import BVHTree
    from mathutils.interpolate import poly_3d_calc
    main = sys.modules["__main__"]; base = os.path.join(main.OUT, name.rsplit("_LOD", 1)[0]); tex = {}
    for n in ("BaseColor", "Mask", "Emission", "Normal"):
        im = bpy.data.images.load(base + "_" + n + ".png"); im.colorspace_settings.name = "Non-Color"; im.alpha_mode = "CHANNEL_PACKED"; W = im.size[0]
        a = np.empty(W * W * 4, np.float32); im.pixels.foreach_get(a); tex[n] = (a.reshape(W, W, 4)[..., :3] * 255).astype(np.uint8); bpy.data.images.remove(im)
    me = w.data; vs = [v.co.copy() for v in me.vertices]; pol = [tuple(p.vertices) for p in me.polygons]; bvh = BVHTree.FromPolygons(vs, pol); uv = me.uv_layers[0].data
    los = [tuple(p.loop_indices) for p in me.polygons]

    def texel(p, n, reach):
        h = bvh.ray_cast(p + n * reach, -n, reach * 2.2)
        if h[0] is None: h = bvh.find_nearest(p)
        q = poly_3d_calc([vs[i] for i in pol[h[2]]], h[0]); u = sum((uv[l].uv * x for l, x in zip(los[h[2]], q)), Vector((0, 0)))
        x, y = min(W - 1, max(0, int(u.x * W))), min(W - 1, max(0, int(u.y * W)))
        return u, tex["BaseColor"][y, x].astype(float), tex["Emission"][y, x].astype(float), tex["Mask"][y, x, 2] > 77, tex["Normal"][y, x, 2] / 127.5 - 1

    def paint(q, glow=False):
        """UV for a face with corners q (outside counter-clockwise)."""
        n = (q[1] - q[0]).cross(q[2] - q[0]); n = n.normalized() if n.length > 1e-9 else Vector((0, 0, 1)); S_ = []
        for i in range(5):
            for j in range(5):
                a, b = (i + .5) / 5, (j + .5) / 5
                p = q[0] * (1 - a) * (1 - b) + q[1] * a * (1 - b) + q[2] * a * b + q[3] * (1 - a) * b if len(q) == 4 else q[0] + (q[1] - q[0]) * a * (1 - b) + (q[2] - q[0]) * b
                S_.append(texel(p, n, .16))
        if glow == "team":
            tm = [s for s in S_ if s[3]] or TM; return max(tm, key=lambda s: s[1].sum())[0]
        if glow: return max(S_, key=lambda s: s[2].sum())[0]
        if under and dark[0]: return min(S_, key=lambda s: s[1].sum() + s[2].sum())[0]
        tm = [s for s in S_ if s[3]]; S_ = tm if len(tm) > .62 * len(S_) else [s for s in S_ if not s[3]] or S_
        S_ = [s for s in S_ if s[2].sum() < 150] or S_                          # lights have their own strips
        S_ = sorted(S_, key=lambda s: -s[1].sum() - .4 * s[2].sum())[:max(3, len(S_) * 6 // 10)]          # without the gaps and grooves
        m = sum(s[1] for s in S_) / len(S_); e = sum(s[2] for s in S_) / len(S_)
        return min(S_, key=lambda s: abs(s[1] - m).sum() + .5 * abs(s[2] - e).sum() + 160 * max(0, .97 - s[4]))[0]

    TM = []                                                                    # any texel with team paint, if a band is missed
    for f in FARS:
        if f[0] == "band" and len(TM) < 40:
            for i in range(12): q, n_ = f[1] @ f[2].p((f[3] + f[4]) / 2, f[5] + (f[6] - f[5]) * (i + .5) / 12), (f[1].to_3x3().inverted().transposed() @ f[2].n((f[3] + f[4]) / 2, f[5] + (f[6] - f[5]) * (i + .5) / 12)).normalized(); s_ = texel(q, n_, .16); TM += [s_] if s_[3] else []
    LV = [(4, 1), (4, 2), (6, 3), (6, 4), (6, 6), (8, 6), (8, 8)]
    items = []
    for kind, M, *a in FARS:
        if kind in ("shell", "band"): continue
        sc = abs(M.determinant()) ** (1 / 3)
        if kind == "body":
            B, t0, t1, sm = a; A = sum(B.at(t0 + (t1 - t0) * (i + .5) / 12)[4] + B.at(t0 + (t1 - t0) * (i + .5) / 12)[5] for i in range(12)) / 12 * 3.2 * B.len * (t1 - t0)
            e = sum(max(B.at(t)[4:]) < .09 for t in (t0, t1)); st = len(sm) if sm and (under or A > 2.2) else 0
            bd = [f for f in FARS if f[0] == "band" and f[2] is B and (f[1].translation - M.translation).length < 1e-6 and f[1].determinant() * M.determinant() > 0 and all(abs(f[1][i][0] - M[i][0]) < 1e-6 for i in range(3))]
            if under: bd = []
            a = a + [bd]; cost = lambda l, e=e, st=st, bd=len(bd): bd * LV[l][0] + 2 * LV[l][0] * LV[l][1] - e * LV[l][0] + (2 - e) * (LV[l][0] - 2) + st * 2 * max(2, LV[l][1])
        elif kind == "ball": A = 16 * a[0] ** 2; cost = lambda l: 2 * LV[l][0] * LV[l][1] - 2 * LV[l][0] if l else 8
        else: A = 13 * a[0] * (a[1] + a[2]); cost = lambda l: 6 * (6 + 2 * l)
        if under and not (kind == "body" and sm or kind == "ring" and A * sc * sc > 2.5): continue
        items.append([A * sc * sc, 5 if under and kind == "ring" else 1 if kind == "body" and e == 2 else 0, cost, kind, M, a])
    items.sort(key=lambda q: -q[0])
    items = [q for q in items if under or q[0] > .045 * items[0][0] or q[3] == "ball"]
    for q in [] if under else items[:5]:                                          # the main bodies carry the colours
        if q[3] == "body": q[1] = 5 if q is items[0] else 4 if len(items) < 20 or A_KEEP[0] else 3
    items.sort(key=lambda q: -q[0] * (8 if q[3] == "ball" else 1))
    while sum(q[2](q[1]) for q in items) > target: items.pop()
    while True:
        tot = sum(q[2](q[1]) for q in items); c = [q for q in items if q[1] < 6 and tot - q[2](q[1]) + q[2](q[1] + 1) <= target]
        if not c: break
        max(c, key=lambda q: q[0] / q[2](q[1] + 1) ** 1.15)[1] += 1
    V_, F, U = [], [], []; dark = [True]

    def face(ids, glow=False):
        F.append(ids); u = paint([V_[i] for i in ids], glow); U.append(u)

    def quad(a, b, c, d, flip, glow=False): face([a, d, c, b] if flip else [a, b, c, d], glow)
    for A, l, _, kind, M, a in items:
        fl = M.determinant() < 0; o = len(V_); dark[0] = kind == "body"
        if kind == "body":
            B, t0, t1, sm, bd = a; nu, nv = LV[l]; rows_ = []
            for j in range(nv + 1):
                t = t0 + (t1 - t0) * j / nv
                if j in (0, nv) and max(B.at(t)[4:]) < .09: V_.append(M @ B.at(t)[0]); rows_.append([len(V_) - 1]); continue
                rows_.append([len(V_) + i for i in range(nu)]); V_.extend(M @ B.p(t, 360 * i / nu, -.030 if under else .040) for i in range(nu))
            r = [V_[i] for i in rows_[nv // 2 if len(rows_[nv // 2]) > 1 else 1]]; c = sum(r, Vector()) / len(r); ax = V_[rows_[-1][0]] - V_[rows_[0][0]]      # orientation from the mesh itself
            fl = (r[1] - r[0]).cross(ax).dot(r[0] + r[1] - c * 2) < 0
            for x, y in zip(rows_[:-1], rows_[1:]):
                for i in range(nu):
                    q = (i + 1) % nu
                    if len(x) == 1: f = [x[0], y[q], y[i]]
                    elif len(y) == 1: f = [x[i], x[q], y[0]]
                    else: f = [x[i], x[q], y[q], y[i]]
                    face(f[::-1] if fl else f)
            for r_, s_ in ((rows_[0], 1), (rows_[-1], 0)):
                if len(r_) > 1: face(r_[::-1] if bool(s_) != fl else r_)
            if sm and (under or A > 2.2):
                m = max(2, nv)
                for an in sm:
                    i0 = len(V_); da = math.degrees(.030 / max(.1, B.at(.5)[4]))
                    for j in range(m + 1):
                        t = .08 + .84 * j / m; V_.extend(M @ B.p(t, an + d, .030 if under else .058) for d in (-da, da))
                    for j in range(m): quad(i0 + 2 * j, i0 + 2 * j + 1, i0 + 2 * j + 3, i0 + 2 * j + 2, fl, True)
            for _, _, _, b0, b1, c0, c1 in bd:                                  # team bands, at the corners of this skin
                e_ = (b1 - b0) * .12; an = [360 / nu * i for i in range(-nu, 2 * nu) if c0 - 24 <= 360 / nu * i <= c1 + 24]; i0 = len(V_)
                for x in an: V_.extend(M @ B.p(t, x, .058) for t in (b0 - e_ if b0 > e_ else b0, min(.985, b1 + e_)))
                for i in range(len(an) - 1): quad(i0 + 2 * i, i0 + 2 * i + 2, i0 + 2 * i + 3, i0 + 2 * i + 1, fl, "team")
        elif kind == "ball":
            r = a[0]; nu, nv = LV[l] if l else (4, 2); rr = []
            for j in range(nv + 1):
                b = math.pi * j / nv
                if j in (0, nv): V_.append(M @ Vector((0, 0, r * math.cos(b)))); rr.append([len(V_) - 1]); continue
                rr.append([len(V_) + i for i in range(nu)]); V_.extend(M @ Vector((r * math.sin(b) * math.cos(TAU * i / nu), r * math.sin(b) * math.sin(TAU * i / nu), r * math.cos(b))) for i in range(nu))
            for x, y in zip(rr[:-1], rr[1:]):
                for i in range(nu):
                    q = (i + 1) % nu; f = [x[0], y[i], y[q]] if len(x) == 1 else [x[i], y[0], x[q]] if len(y) == 1 else [x[i], y[i], y[q], x[q]]
                    face(f[::-1] if fl else f, True)
        else:
            R_, w_, h_ = a; N = 6 + 2 * l
            for i in range(N):
                c, s_ = math.cos(TAU * i / N), math.sin(TAU * i / N); V_.extend(M @ Vector((r * c, r * s_, z)) for r, z in ((R_ + w_ * .5, 0), (R_ - w_ * .4, h_ * .5), (R_ - w_ * .4, -h_ * .5)))
            for i in range(N):
                for j in range(3): p, q = o + 3 * i, o + 3 * ((i + 1) % N); quad(p + j, q + j, q + (j + 1) % 3, p + (j + 1) % 3, fl, j == 1)
    out = bpy.data.meshes.new(name); out.from_pydata([tuple(v) for v in V_], [], F); lay = out.uv_layers.new(name="UVMap").data
    for p, u in zip(out.polygons, U):
        for i, l in enumerate(p.loop_indices): lay[l].uv = u + Vector(((i % 4 in (1, 2)) * 1e-4, (i % 4 in (2, 3)) * 1e-4))
    bm = bmesh.new(); bm.from_mesh(out); bmesh.ops.triangulate(bm, faces=bm.faces[:]); bm.to_mesh(out); bm.free()
    for m in w.data.materials: out.materials.append(m)
    for at in ("grp",): out.attributes.new(at, "INT", "FACE")
    out.attributes.new("psize", "FLOAT", "FACE")
    out.shade_smooth(); out.set_sharp_from_angle(angle=math.radians(62)); c = bpy.data.objects.new(name, out); bpy.context.scene.collection.objects.link(c)
    print("   far mesh: %d of %d shapes, %d triangles" % (len(items), len(FARS), len(out.polygons)), [(q[3], round(q[0], 1), q[1]) for q in items]); return c


def patches(w, target):
    """Every shell as a patch of a few quads with its own texture."""
    from mathutils.bvhtree import BVHTree
    from mathutils.interpolate import poly_3d_calc
    me = w.data; ps = me.attributes["psize"].data; uv = me.uv_layers[0].data; P_ = [p for p in me.polygons if ps[p.index].value > 900]
    vs = [v.co.copy() for v in me.vertices]; bvh = BVHTree.FromPolygons(vs, [tuple(p.vertices) for p in P_]); dn = []
    for p in P_[::7]:
        a, b, c = (uv[l].uv for l in p.loop_indices[:3]); t = abs((b - a).cross(c - a)) / 2
        if t > 1e-7: dn.append(math.sqrt(t / max(p.area, 1e-9)))
    dn = sorted(dn)[len(dn) // 2]

    def at(q, n):
        h = bvh.ray_cast(q + n * .05, -n, .12)
        if h[0] is None: h = bvh.find_nearest(q)
        p = P_[h[2]]; x = poly_3d_calc([vs[i] for i in p.vertices], h[0]); return h[0], sum((uv[l].uv * y for l, y in zip(p.loop_indices, x)), Vector((0, 0)))
    L_ = sorted((f for f in FARS if f[0] == "shell"), key=lambda f: -f[6] * f[7] * (1e3 if f[-1] == "team" else 1)); size = lambda f, m: (2 if f[6] > 58 else 1, max(1, min(4, round(f[7] / m))))
    m = .45
    while sum(2 * a * b for a, b in (size(f, m) for f in L_)) > target and m < 4: m *= 1.15
    while sum(2 * a * b for a, b in (size(f, m) for f in L_)) > target: L_.pop()
    V_, F, U = [], [], []; bad = 0
    for f in L_:
        _, M, S, h, t0, t1, wide, L = f[:8]; nu, nv = size(f, m) if f[-1] != "team" else (4, 1); lift_ = .8 if f[-1] == "team" else .05; N = M.to_3x3().inverted().transposed()

        def pt(u, w): p, n = S(u, w); return M @ (p + n * h * lift_), (N @ n).normalized()
        for i in range(nu):
            for j in range(nv):
                c = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]; q = [pt(a / nu, t0 + (t1 - t0) * b / nv) for a, b in c]
                o = len(V_)
                for z, x_, y_ in [(z, *e) for z in (.86, .62, .42, .28, .16) for e in ((.5, .5), (.29, .29), (.71, .71), (.29, .71)) if z < .5 or e[0] == .5]:      # biggest square that lies in one texture field
                    g = [pt((i + x_ + (a - i - .5) * z) / nu, t0 + (t1 - t0) * (j + y_ + (b - j - .5) * z) / nv) for a, b in c]; r = [at(*x) for x in g]
                    ok = all(abs((r[a][1] - r[b][1]).length / max(1e-6, (r[a][0] - r[b][0]).length * dn) - 1) < .4 for a, b in ((0, 1), (1, 2), (2, 3), (3, 0), (0, 2)))
                    if ok: break
                if not ok: bad += 1; z = at(*pt((i + .5) / nu, t0 + (t1 - t0) * (j + .5) / nv))[1]; r = [(0, z + Vector(d) * 1e-4) for d in ((0, 0), (1, 0), (1, 1), (0, 1))]
                V_.extend(tuple(x[0]) for x in q); n = (q[1][0] - q[0][0]).cross(q[3][0] - q[0][0]); d = [0, 1, 2, 3] if n.dot(q[0][1]) > 0 else [3, 2, 1, 0]
                F.append([o + x for x in d]); U.append([r[x][1] for x in d])
    out = bpy.data.meshes.new("patches"); out.from_pydata(V_, [], F); lay = out.uv_layers.new(name="UVMap").data
    for p, u in zip(out.polygons, U):
        for l, x in zip(p.loop_indices, u): lay[l].uv = x
    bm = bmesh.new(); bm.from_mesh(out); bmesh.ops.triangulate(bm, faces=bm.faces[:]); bm.to_mesh(out); bm.free(); out.shade_smooth()
    print("   shells: %d patches of %d, %d without a common texture field, %d triangles" % (len(L_), sum(f[0] == "shell" for f in FARS), bad, len(out.polygons))); return out


def reduced(c, name, target):
    """Every closed part reduced on its own, triangles by visible area; the smallest parts go."""
    main = sys.modules["__main__"]; area, faces = main.islands(c); lo, hi = 0.0, None; k = target / sum(a ** .6 for a in area); best = None
    for _ in range(9):
        out = bmesh.new()
        for a, fs in zip(area, faces):
            want = k * a ** .6
            if want < 5: continue
            bm = bmesh.new(); bm.from_mesh(c.data); bm.faces.ensure_lookup_table(); keep = set(fs); bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.index not in keep], context="FACES")
            me = bpy.data.meshes.new("p"); bm.to_mesh(me); bm.free(); want = max(want, 10)
            full = sum(p.area for p in me.polygons); ok = True
            for more in (1, 2, 4):                                             # thin curved strips turn into sheets when they get too few triangles
                if len(me.polygons) <= want * more: break
                r = main.decimated(me, want * more); ok = sum(p.area for p in r.polygons) < 1.12 * full
                if ok: bpy.data.meshes.remove(me); me = r; break
                bpy.data.meshes.remove(r)
            if ok: out.from_mesh(me)
            bpy.data.meshes.remove(me)
        n = len(out.faces)
        if n <= target:
            if best: best.free()
            best = out; lo = k
            if n > .93 * target: break
        else: out.free(); hi = k
        k = (lo + hi) / 2 if hi else k * 1.5
    me = bpy.data.meshes.new(name)
    if best: main.cull_hidden(best); best.to_mesh(me); best.free()
    for m in c.data.materials: me.materials.append(m)
    me.shade_smooth(); o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o); return o


def mid_void(w, name, target, old):
    """Middle LOD: the shells and fittings as usual, but the bodies below them replaced by clean sunk ones; reduced bodies would cut through the shells."""
    from mathutils.kdtree import KDTree
    main = sys.modules["__main__"]; bm = bmesh.new(); bm.from_mesh(w.data); bm.verts.ensure_lookup_table(); kd = KDTree(len(bm.verts))
    for v in bm.verts: kd.insert(v.co, v.index)
    kd.balance(); dead = set(); n = 0
    rings = 0
    for kind, M, *a in FARS:                                                   # big rings: replaced as well, reduced ones break up
        if kind != "ring" or 13 * a[0] * (a[1] + a[2]) * abs(M.determinant()) ** (2 / 3) <= 2.5: continue
        I = M.inverted(); rings += 1; inside = {v for v in bm.verts for q in [I @ v.co] if abs(math.hypot(q.x, q.y) - a[0]) < a[1] * .8 + .03 and abs(q.z) < a[2] * .8 + .03}
        done = set()
        for v in list(inside):
            if v in done: continue
            part = {v}; todo = [v]
            while todo:
                for e in todo.pop().link_edges:
                    for x in e.verts:
                        if x not in part: part.add(x); todo.append(x)
            done |= part
            if part <= inside: dead |= {f for x in part for f in x.link_faces}
    for kind, M, *a in FARS:
        if kind != "body" or not a[3]: continue
        B, t0, t1, _ = a; hit = None
        for t in (t0, t1):
            for off in (0.0, -SINK[0]):
                co, i, d = kd.find(M @ B.p(t, 0, off))
                if d < 2e-4: hit = i; break
            if hit is not None: break
        if hit is None: continue
        n += 1; todo = [bm.verts[hit]]; seen = {hit}
        while todo:
            for f in todo.pop().link_faces:
                dead.add(f)
                for v in f.verts:
                    if v.index not in seen: seen.add(v.index); todo.append(v)
    ps = bm.faces.layers.float["psize"]; dead |= {f for f in bm.faces if f[ps] > 900}
    bmesh.ops.delete(bm, geom=list(dead), context="FACES"); me = w.data.copy(); bm.to_mesh(me); bm.free()
    c = bpy.data.objects.new("mid", me); bpy.context.scene.collection.objects.link(c)
    target = int(target * 1.36); u = far_void(w, name + "_u", int(target * .22) + 96 * rings, True); sh = patches(w, int(target * .36)); o = reduced(c, name, target + 96 * rings - len(u.data.polygons) - len(sh.polygons))
    bm = bmesh.new(); bm.from_mesh(o.data); bm.from_mesh(u.data); bm.from_mesh(sh); bm.to_mesh(o.data); bm.free(); o.data.set_sharp_from_angle(angle=math.radians(50))
    print("   middle LOD: %d bodies replaced, %d triangles" % (n, len(o.data.polygons)))
    for x in (c, u): bpy.data.objects.remove(x)
    return o


_main = sys.modules.get("__main__")
if hasattr(_main, "far_lod") and "geometry" in sys.argv:
    _old = _main.far_lod
    _main.far_lod = lambda w, name, target, parts: far_void(w, name, target) if name.endswith("LOD3") else mid_void(w, name, target, _old) if name.endswith("LOD2") else _old(w, name, target, parts)
