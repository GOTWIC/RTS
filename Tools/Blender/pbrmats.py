"""Cycles PBR materials for the high-poly meshes, and the tileable panel-line sheet they use.
make(mode): "beauty" = Principled preview, or a data pass written through Emission for baking:
"base" (RGB), "orm" (metallic, AO, team), "smooth" (smoothness, -, -), "emit" (RGB), "normal"."""
import bpy, os, math, glob, random
import numpy as np
import studio as S
from hs import MATS, tsplit

TEX = os.path.join(S.CACHE, "tex")
TEAM = {"blue": (.05, .24, .80), "red": (.72, .05, .035), "green": (.05, .45, .11), "none": (.8, .8, .8)}
# Hull.shader: albedo = lerp(base, team * saturate(luminance(base) * 1.6 + 0.08), mask)


# ------------------------------------------------------------------ panel sheet
def sheet(size=4096, units=4.0, seed=5):
    """R = height (0.5 = plate surface), G = plate tone, B = dark slots / vents."""
    path = os.path.join(S.CACHE, "panel_sheet_v2_%d.png" % seed)
    if os.path.exists(path):
        return path
    rng = random.Random(seed); px = size / units
    H = np.full((size, size), .5, np.float32); G = np.full_like(H, .5); B = np.zeros_like(H)
    yy, xx = np.mgrid[0:size, 0:size].astype(np.float32)

    def rect(A, x0, y0, x1, y1, v):
        A[max(0, int(y0)):max(0, int(y1)), max(0, int(x0)):max(0, int(x1))] = v

    def frame(A, x0, y0, x1, y1, w, v):
        rect(A, x0, y0, x1, y0 + w, v); rect(A, x0, y1 - w, x1, y1, v); rect(A, x0, y0, x0 + w, y1, v); rect(A, x1 - w, y0, x1, y1, v)

    def disc(A, cx, cy, r, v, ring=None):
        a, b, c, d = int(max(0, cy - r - 2)), int(cy + r + 3), int(max(0, cx - r - 2)), int(cx + r + 3)
        s = np.hypot(xx[a:b, c:d] - cx, yy[a:b, c:d] - cy)
        m = (s < r) if ring is None else ((s < r) & (s > r - ring))
        A[a:b, c:d][m] = v
    for x0, y0, x1, y1 in tsplit(size, size, size * size / 52, rng, 2.4):
        w, h = x1 - x0, y1 - y0
        t = rng.gauss(.5, .085)
        rect(G, x0, y0, x1, y1, t); rect(H, x0, y0, x1, y1, .5 + rng.uniform(-.05, .05))
        # second level
        subs = tsplit(w, h, w * h / rng.choice((1, 1, 1, 2, 2, 4)), rng, 2.6)
        for a0, b0, a1, b1 in subs:
            X0, Y0, X1, Y1 = x0 + a0, y0 + b0, x0 + a1, y0 + b1
            G[int(Y0):int(Y1), int(X0):int(X1)] += rng.gauss(0, .035)
            frame(H, X0, Y0, X1, Y1, .0045 * px, .33)
            W, HH = X1 - X0, Y1 - Y0
            k = rng.random(); m = .035 * px
            if k < .30:                                       # rivets
                s = .062 * px
                for i in range(max(2, int((W - 2 * m) / s) + 1)):
                    q = X0 + m + (W - 2 * m) * i / max(1, int((W - 2 * m) / s))
                    disc(H, q, Y0 + m, .0095 * px, .85); disc(H, q, Y1 - m, .0095 * px, .85)
                if rng.random() < .5:
                    for i in range(1, int((HH - 2 * m) / s)):
                        q = Y0 + m + (HH - 2 * m) * i / int((HH - 2 * m) / s)
                        disc(H, X0 + m, q, .0095 * px, .85); disc(H, X1 - m, q, .0095 * px, .85)
            elif k < .42 and min(W, HH) > .16 * px:            # inspection cover
                cw, ch = min(W, .30 * px) * rng.uniform(.4, .6), min(HH, .30 * px) * rng.uniform(.4, .6)
                cx, cy = X0 + W * rng.uniform(.4, .6), Y0 + HH * rng.uniform(.4, .6)
                frame(H, cx - cw / 2, cy - ch / 2, cx + cw / 2, cy + ch / 2, .007 * px, .1)
                G[int(cy - ch / 2):int(cy + ch / 2), int(cx - cw / 2):int(cx + cw / 2)] -= .10
                for sx in (-1, 1):
                    for sy in (-1, 1): disc(H, cx + sx * (cw / 2 - .02 * px), cy + sy * (ch / 2 - .02 * px), .008 * px, .15)
            elif k < .50 and W > .14 * px and HH > .14 * px:   # slots
                n = rng.choice((3, 4, 5)); sw = min(W * .5, .16 * px); sh = .011 * px
                cx, cy = X0 + W * .5, Y0 + HH * .5
                for i in range(n):
                    yq = cy + (i - (n - 1) / 2) * sh * 2.3
                    rect(H, cx - sw / 2, yq, cx + sw / 2, yq + sh, .0); rect(B, cx - sw / 2, yq, cx + sw / 2, yq + sh, 1)
            elif k < .56 and min(W, HH) > .14 * px:            # round port
                r = min(W, HH) * .22; r = min(r, .07 * px)
                disc(H, X0 + W / 2, Y0 + HH / 2, r, .1, .008 * px); disc(H, X0 + W / 2, Y0 + HH / 2, r * .35, .1)
        frame(H, x0, y0, x1, y1, .0065 * px, .18)
    # soften one pixel so that bump has a slope
    for _ in range(2):
        H = (H + np.roll(H, 1, 0) + np.roll(H, -1, 0) + np.roll(H, 1, 1) + np.roll(H, -1, 1)) / 5
    im = bpy.data.images.new("sheet", size, size, float_buffer=False); im.colorspace_settings.name = "Non-Color"
    a = np.ones((size, size, 4), np.float32); a[..., 0] = H; a[..., 1] = np.clip(G, 0, 1); a[..., 2] = B
    im.pixels.foreach_set(a.ravel()); im.filepath_raw = path; im.file_format = "PNG"; im.save()
    bpy.data.images.remove(im)
    return path


# ------------------------------------------------------------------ node helpers
class NB:
    def __init__(self, mat):
        self.nt = mat.node_tree; self.nt.nodes.clear()

    def n(self, t, **kw):
        q = self.nt.nodes.new(t)
        for a, v in kw.items(): setattr(q, a, v)
        return q

    def l(self, a, b): self.nt.links.new(a, b)

    def _set(self, sock, v):
        if hasattr(v, "is_output") or isinstance(v, bpy.types.NodeSocket): self.l(v, sock)
        elif isinstance(v, (tuple, list)) and len(v) == 3 and sock.type == "RGBA": sock.default_value = (*v, 1)
        else: sock.default_value = v

    def m(self, op, a, b=0.0, c=None, clamp=False):
        q = self.n("ShaderNodeMath", operation=op, use_clamp=clamp)
        self._set(q.inputs[0], a); self._set(q.inputs[1], b)
        if c is not None: self._set(q.inputs[2], c)
        return q.outputs[0]

    def mul(self, a, b): return self.m("MULTIPLY", a, b)
    def add(self, a, b): return self.m("ADD", a, b)

    def ss(self, x, a, b, lo=0.0, hi=1.0):
        q = self.n("ShaderNodeMapRange", interpolation_type="SMOOTHSTEP")
        self._set(q.inputs[0], x)
        for i, v in enumerate((a, b, lo, hi)): self._set(q.inputs[i + 1], v)
        return q.outputs[0]

    def mix(self, f, a, b):
        q = self.n("ShaderNodeMix", data_type="RGBA"); self._set(q.inputs[0], f); self._set(q.inputs[6], a); self._set(q.inputs[7], b)
        return q.outputs[2]

    def mixf(self, f, a, b):
        q = self.n("ShaderNodeMix", data_type="FLOAT"); self._set(q.inputs[0], f); self._set(q.inputs[2], a); self._set(q.inputs[3], b)
        return q.outputs[0]

    def scale(self, col, f):
        q = self.n("ShaderNodeVectorMath", operation="SCALE"); self._set(q.inputs[0], col); self._set(q.inputs[3], f)
        return q.outputs[0]

    def tex(self, path, scale, co, rot=(0, 0, 0), data=True, blend=.15, off=(0, 0, 0)):
        mp = self.n("ShaderNodeMapping"); self.l(co, mp.inputs[0])
        mp.inputs[1].default_value = off; mp.inputs[2].default_value = [math.radians(r) for r in rot]
        mp.inputs[3].default_value = scale if isinstance(scale, tuple) else (scale,) * 3
        q = self.n("ShaderNodeTexImage", projection="BOX", projection_blend=blend)
        im = bpy.data.images.load(path, check_existing=True)
        if data: im.colorspace_settings.name = "Non-Color"
        q.image = im; self.l(mp.outputs[0], q.inputs[0])
        return q.outputs[0]

    def sep(self, c):
        q = self.n("ShaderNodeSeparateColor"); self.l(c, q.inputs[0]); return q.outputs

    def noise(self, co, scale, detail=6, rough=.55, stretch=None):
        if stretch:
            mp = self.n("ShaderNodeMapping"); self.l(co, mp.inputs[0]); mp.inputs[3].default_value = stretch; co = mp.outputs[0]
        q = self.n("ShaderNodeTexNoise"); self.l(co, q.inputs["Vector"])
        q.inputs["Scale"].default_value = scale; q.inputs["Detail"].default_value = detail; q.inputs["Roughness"].default_value = rough
        return q.outputs[0]


def t(name, kind):
    return glob.glob(os.path.join(TEX, name, "*_%s.jpg" % kind))[0]


#             base colour             metal rough  sheet wear  kind
SPEC = {
    "paint":  ((.172, .183, .194), 0.0, .42, 1.0, 1.0),
    "paint2": ((.047, .051, .058), 0.0, .46, .6, .9),
    "team":   ((.240, .240, .240), 0.0, .40, 1.0, 1.0),
    "dark":   ((.030, .031, .034), .35, .58, .0, .7),
    "steel":  ((.330, .325, .315), 1.0, .36, .0, .0),
    "black":  ((.010, .010, .012), 0.0, .22, .0, .15),
    "nozzle": ((.230, .215, .200), 1.0, .40, .0, .0),
    "copper": ((.420, .210, .110), 1.0, .38, .0, .0),
    "red":    ((.300, .035, .020), 0.0, .48, .0, .9),
    "white":  ((.720, .720, .700), 0.0, .52, .0, 1.2),
    "yellow": ((.560, .330, .030), 0.0, .52, .0, 1.2),
    "glass":  ((.010, .017, .026), 0.0, .06, .0, .0),
    "window": ((.010, .012, .016), 0.0, .12, .0, .0),
    "light":  ((.020, .020, .020), 0.0, .30, .0, .0),
    "glow":   ((.020, .020, .020), 0.0, .60, .0, .0),
}
EMIT = {"window": (1.0, .80, .52), "light": (.55, .85, 1.0), "glow": (.28, .60, 1.0)}


def make(mode="beauty", team="blue", heat=None, ao_dist=1.0, wear=1.0, soot=None):
    sh = sheet()
    for name in MATS:
        base, metal, rough, sheet_amt, wearable = SPEC[name]
        mt = bpy.data.materials.get("hp_" + name) or bpy.data.materials.new("hp_" + name)
        mt.use_nodes = True
        b = NB(mt)
        co = b.n("ShaderNodeTexCoord").outputs["Object"]
        rnd = b.n("ShaderNodeAttribute", attribute_name="rnd").outputs["Fac"]
        bev = b.n("ShaderNodeBevel", samples=6); bev.inputs[0].default_value = .009
        ain = b.n("ShaderNodeAmbientOcclusion", samples=8, inside=True, only_local=True); ain.inputs["Distance"].default_value = .014
        edge = b.m("SUBTRACT", 1.0, ain.outputs["AO"], clamp=True)
        acv = b.n("ShaderNodeAmbientOcclusion", samples=10); acv.inputs["Distance"].default_value = .11
        cav = b.m("SUBTRACT", 1.0, acv.outputs["AO"], clamp=True)
        aof = b.n("ShaderNodeAmbientOcclusion", samples=16); aof.inputs["Distance"].default_value = ao_dist
        big = b.noise(co, 1.1, 4); mid = b.noise(co, 5.0, 8, .65); fine = b.noise(co, 26.0, 6, .7)
        # textures
        chips = b.sep(b.tex(t("PaintedMetal004", "Metalness"), .55, co))[0]
        scr = b.sep(b.tex(t("Scratches003", "Opacity"), .8, co))[0]
        smear = b.sep(b.tex(t("SurfaceImperfections003", "Opacity"), .5, co))[0]
        dust = b.sep(b.tex(t("SurfaceImperfections015", "Opacity"), .7, co))[0]
        blot = b.sep(b.tex(t("Metal062C", "Roughness"), .6, co))[0]
        sR, sG, sB = b.sep(b.tex(sh, .25, co, blend=.02))[:3]

        # ---- colour, layered: metal < primer < paint < grime
        tone = b.add(b.mul(b.m("SUBTRACT", rnd, .5), .42), b.mul(b.m("SUBTRACT", sG, .5), 1.5 * sheet_amt))
        tone = b.add(tone, b.mul(b.m("SUBTRACT", big, .5), .30))
        col = b.scale(base, b.m("MAXIMUM", b.add(1.0, tone), .25))
        # faded, slightly warm patches
        col = b.mix(b.mul(b.ss(mid, .50, .78), .22), col, tuple(min(1, c * 1.35 + .02) for c in base) if metal < .5 else tuple(c * .8 for c in base))
        met, rgh = metal, rough
        teamv = 1.0 if name == "team" else 0.0
        if wearable > 0:
            ps = b.n("ShaderNodeAttribute", attribute_name="psize").outputs["Fac"]
            w = b.mul(b.ss(ps, .04, .42, .15, 1.0), wear * wearable)          # tiny parts keep their paint
            e = b.mul(b.ss(edge, .10, .42), b.ss(mid, .30, .56)) if name not in ("white", "yellow") else 0.0   # decals are paper thin
            ch = b.mul(b.mul(chips, b.ss(big, .52, .68)), .62)
            wearm = b.m("MAXIMUM", b.mul(e, w), b.mul(ch, w))
            wearm = b.m("MAXIMUM", wearm, b.mul(b.ss(scr, .35, .8), b.mul(b.ss(mid, .5, .62), b.mul(w, .55))))
            primer = b.ss(b.add(wearm, b.mul(b.m("SUBTRACT", fine, .5), .5)), .22, .34)
            bare = b.ss(b.add(wearm, b.mul(b.m("SUBTRACT", fine, .5), .5)), .46, .60)
            col = b.mix(b.mul(primer, .85), col, (.105, .098, .090))
            col = b.mix(bare, col, (.30, .292, .28))
            met = b.mixf(bare, metal, 1.0)
            rgh = b.mixf(primer, rough, .62); rgh = b.mixf(bare, rgh, .34)
            teamv = b.mul(teamv, b.m("SUBTRACT", 1.0, primer, clamp=True)) if name == "team" else 0.0
        if sheet_amt > 0:
            seam = b.mul(b.ss(sR, .42, .12), b.mul(b.ss(mid, .25, .7, .35, 1.0), sheet_amt))
            col = b.mix(b.mul(seam, .72), col, (.016, .016, .017))
            col = b.mix(sB, col, (.006, .006, .007))
            if name == "team": teamv = b.mul(teamv, b.m("SUBTRACT", 1.0, b.mul(b.m("MAXIMUM", seam, sB), .7)))
        if name == "nozzle" and heat:
            y = b.n("ShaderNodeSeparateXYZ"); b.l(co, y.inputs[0])
            h = b.n("ShaderNodeMapRange"); b.l(y.outputs[1], h.inputs[0]); h.inputs[1].default_value, h.inputs[2].default_value = heat
            hv = b.add(h.outputs[0], b.mul(b.m("SUBTRACT", mid, .5), .5))
            r = b.n("ShaderNodeValToRGB"); b.l(hv, r.inputs[0]); cr = r.color_ramp
            cr.elements[0].position = 0; cr.elements[0].color = (.21, .20, .19, 1)
            for p, c in ((.30, (.30, .20, .10)), (.45, (.26, .10, .085)), (.58, (.12, .085, .20)), (.72, (.085, .13, .24)), (.86, (.10, .095, .09))):
                q = cr.elements.new(p); q.color = (*c, 1)
            cr.elements[-1].position = 1; cr.elements[-1].color = (.035, .032, .030, 1)
            col = b.mix(.85, col, r.outputs[0]); rgh = b.ss(hv, .3, 1.0, .30, .62)
        # grime: cavities, streaks running aft / down, dust
        if name not in ("window", "light", "glow", "glass"):
            gr = b.mul(b.ss(cav, .10, .62), b.add(.45, b.mul(blot, .7)))
            st = b.mul(b.mul(b.ss(smear, .08, .36), b.ss(big, .36, .60)), .72)
            du = b.mul(b.ss(dust, .3, .8), .16)
            if soot:                                    # exhaust soot towards the stern
                yy = b.n("ShaderNodeSeparateXYZ"); b.l(co, yy.inputs[0])
                du = b.add(du, b.mul(b.ss(b.add(yy.outputs[1], b.mul(b.m("SUBTRACT", mid, .5), 1.2)), soot[0], soot[1]), .42))
            grime = b.m("MINIMUM", b.add(b.add(gr, st), du), .92)
            k = .85 if metal < .5 else .7
            if name in ("white", "yellow"): k = .5
            col = b.mix(b.mul(grime, k), col, (.021, .018, .015))
            rgh = b.mixf(b.mul(grime, .8), rgh, .74)
            met = b.mul(met, b.m("SUBTRACT", 1.0, b.mul(grime, .65)))
            if name == "team": teamv = b.mul(teamv, b.m("SUBTRACT", 1.0, b.mul(grime, .45)))
            rgh = b.add(rgh, b.mul(b.m("SUBTRACT", blot, .55), .34)); rgh = b.add(rgh, b.mul(b.m("SUBTRACT", smear, .14), .22))
        rgh = b.m("MINIMUM", b.m("MAXIMUM", rgh, .08), .95)

        # ---- normal: bevelled edges + panel lines + chips + fine grain
        hgt = b.mul(b.m("SUBTRACT", sR, .5), sheet_amt)
        if wearable > 0: hgt = b.m("SUBTRACT", hgt, b.mul(primer, .16))
        hgt = b.add(hgt, b.mul(mid, .10)); hgt = b.add(hgt, b.mul(fine, .035))
        bp = b.n("ShaderNodeBump"); bp.inputs["Strength"].default_value = .9; bp.inputs["Distance"].default_value = .010
        b.l(hgt, bp.inputs["Height"]); b.l(bev.outputs[0], bp.inputs["Normal"])
        nrm = bp.outputs[0]

        # ---- emission
        em = (0, 0, 0)
        if name in EMIT:
            if name == "window": em = b.scale(EMIT[name], b.add(.25, b.mul(rnd, .75)))
            elif name == "glow": em = b.scale(EMIT[name], b.add(.7, b.mul(mid, .7)))
            else: em = EMIT[name]

        out = b.n("ShaderNodeOutputMaterial")
        if mode == "beauty":
            p = b.n("ShaderNodeBsdfPrincipled")
            tc = b.team_mix(col, teamv, team)
            b.l(tc, p.inputs["Base Color"])
            b._set(p.inputs["Metallic"], met); b._set(p.inputs["Roughness"], rgh); b.l(nrm, p.inputs["Normal"])
            if name in EMIT:
                b._set(p.inputs["Emission Color"], em); p.inputs["Emission Strength"].default_value = 6 if name == "glow" else 3
            b.l(p.outputs[0], out.inputs[0])
        elif mode == "normal":
            d = b.n("ShaderNodeBsdfDiffuse"); b.l(nrm, d.inputs["Normal"]); b.l(d.outputs[0], out.inputs[0])
        else:
            e = b.n("ShaderNodeEmission")
            if mode == "base": b._set(e.inputs[0], col)
            elif mode == "emit": b._set(e.inputs[0], em)
            else:
                c = b.n("ShaderNodeCombineColor")
                if mode == "orm": vals = (met, aof.outputs["AO"], teamv)
                else: vals = (b.m("SUBTRACT", 1.0, rgh), 0.0, 0.0)
                for i, v in enumerate(vals): b._set(c.inputs[i], v)
                b.l(c.outputs[0], e.inputs[0])
            b.l(e.outputs[0], out.inputs[0])


def _mul_rgb(self, a, c):
    q = self.n("ShaderNodeVectorMath", operation="MULTIPLY"); self._set(q.inputs[0], a); q.inputs[1].default_value = c
    return q.outputs[0]


def _team_mix(self, col, mask, team):
    q = self.n("ShaderNodeRGBToBW"); self.l(col, q.inputs[0])
    lum = self.m("ADD", self.mul(q.outputs[0], 1.6), .08, clamp=True)
    c = self.n("ShaderNodeRGB"); c.outputs[0].default_value = (*TEAM[team], 1)
    return self.mix(mask, col, self.scale(c.outputs[0], lum))


NB.mul_rgb = _mul_rgb
NB.team_mix = _team_mix
