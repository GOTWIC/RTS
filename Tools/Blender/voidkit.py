"""Shapes and materials of the void base: swept shells that are cut in floating segments, scales, spiral decks, glowing seams.
Nothing here is shared with the standard bases.  1 unit = 2.5 game units, compass angles clockwise from +Y."""
from structkit_a import *
import structkit_a as A
from station_ring import ang, circle, at, RR, TOP, place

VOID = {  # base colour, metallic, roughness, share of the panel sheet, wear
    "vshell": ((.050, .048, .056), .70, .30, .0, .25), "vshell2": ((.018, .017, .021), .60, .36, .0, .25), "vpurp": ((.080, .026, .165), .70, .30, .0, .25), "vdark": ((.024, .022, .034), .55, .42, .0, .0),
    "vtitan": ((.330, .315, .370), 1.0, .28, .0, .15), "vcyan": ((.02, .02, .02), 0.0, .4, .0, .0), "vviolet": ((.02, .02, .02), 0.0, .4, .0, .0), "vcore": ((.02, .02, .02), 0.0, .4, .0, .0)}
for _n, _s in VOID.items():
    if _n not in hs.MATS: hs.MATS.append(_n); hs.M[_n] = len(hs.MATS) - 1
    pbrmats.SPEC[_n] = _s
pbrmats.EMIT.update(vcyan=(.26, .07, .80), vviolet=(.27, .035, .80), vcore=(.34, .075, .95))
_amake = A.make


def vmake(mode="beauty", *a, **kw):
    """Black shells with a fine grain of flow lines; the few violet plates (vpurp) are even in colour."""
    _amake(mode, *a, **kw)
    if mode in ("beauty", "emit"):                         # the core is not evenly bright: slow swirls with hot threads
        nt = bpy.data.materials["hp_vcore"].node_tree; b = pbrmats.NB.__new__(pbrmats.NB); b.nt = nt; co = b.n("ShaderNodeTexCoord").outputs["Object"]
        w = b.n("ShaderNodeTexWave", wave_type="BANDS", bands_direction="Z"); b.l(co, w.inputs["Vector"]); w.inputs["Scale"].default_value = .55; w.inputs["Distortion"].default_value = 9.0; w.inputs["Detail"].default_value = 4.0; w.inputs["Detail Scale"].default_value = .9
        sock = [q for q in nt.nodes if q.type == ("BSDF_PRINCIPLED" if mode == "beauty" else "EMISSION")][0].inputs["Emission Color" if mode == "beauty" else 0]
        col = b.mix(b.ss(w.outputs[1], .25, .85), (.060, .008, .26), (.27, .050, .74)); col = b.mix(b.ss(w.outputs[1], .90, .99), col, (.40, .26, .85))
        for l in list(sock.links): nt.links.remove(l)
        b.l(col, sock)
    if mode not in ("beauty", "base", "normal"): return
    for name in ("vshell", "vshell2", "vpurp", "team"):
        nt = bpy.data.materials["hp_" + name].node_tree; b = pbrmats.NB.__new__(pbrmats.NB); b.nt = nt; co = b.n("ShaderNodeTexCoord").outputs["Object"]
        flow = b.noise(co, 2.2, 5, .55); lines = b.noise(co, 9.0, 3, .5, stretch=(1, 1, 7.0))
        if mode == "normal":
            bump = [q for q in nt.nodes if q.type == "BUMP"][0]; w = b.n("ShaderNodeTexWave", wave_type="BANDS", bands_direction="DIAGONAL"); b.l(co, w.inputs["Vector"])
            w.inputs["Scale"].default_value = 9.0; w.inputs["Distortion"].default_value = 14.0; w.inputs["Detail"].default_value = 3.0; w.inputs["Detail Scale"].default_value = .6
            old = bump.inputs["Height"].links[0].from_socket; b.l(b.add(old, b.mul(b.ss(w.outputs[1], .90, .99), -.07)), bump.inputs["Height"]); continue
        if name in ("team", "vpurp"): continue
        sock = [q for q in nt.nodes if q.type == ("BSDF_PRINCIPLED" if mode == "beauty" else "EMISSION")][0].inputs[0]; src = sock.links[0].from_socket
        tint = b.mix(b.ss(flow, .36, .64), (1.10, 1.10, 1.10), (.88, .88, .88)); tint = b.mix(b.mul(b.ss(lines, .55, .75), .25), tint, (1.5, 1.45, 1.6))
        q = b.n("ShaderNodeVectorMath", operation="MULTIPLY"); b.l(src, q.inputs[0]); b.l(tint, q.inputs[1]); b.l(q.outputs[0], sock)


MAKE = vmake                                              # taken by structkit_a (look, build)


def lerp(a, b, t): return a + (b - a) * t
def smooth(t): return t * t * (3 - 2 * t)


def curve(pts):
    """Catmull-Rom through points, t in 0..1."""
    q = [Vector(p) for p in pts]; q = [q[0] * 2 - q[1]] + q + [q[-1] * 2 - q[-2]]; n = len(q) - 3

    def P(t):
        s = min(max(t, 0), .99999) * n; i = int(s); s -= i; a, b, c, d = q[i:i + 4]
        return ((b * 2) + (c - a) * s + (a * 2 - b * 5 + c * 4 - d) * s * s + (b * 3 - a - c * 3 + d) * s ** 3) * .5
    return P


def prof(*v):
    """Smooth value along t from evenly spaced samples."""
    c = curve([(x, 0, 0) for x in v]); return lambda t: max(1e-3, c(t).x)


class Sweep:
    """Shell along a curve.  N(t): outward side, W half width, H thickness of the outer side; the inner side is flatter."""
    def __init__(s, P, N, W, H, inner=.5): s.P, s.N, s.W, s.H, s.inner = P, N, W, H, inner

    def axes(s, t):
        e = .004; d = (s.P(min(t + e, 1)) - s.P(max(t - e, 0))).normalized(); n = Vector(s.N(t)); n = (n - d * n.dot(d)).normalized(); return s.P(t), d.cross(n), n

    def p(s, f, t, k=1.0, grow=0.0):
        o, b, n = s.axes(t); c = math.cos(f); return o + b * (s.W(t) * k + grow) * math.sin(f) + n * ((s.H(t) * k + grow) * (c if c > 0 else c * s.inner))

    def S(s, f, t):
        e = .01; o = s.p(f, t); a = s.p(f + e, t) - s.p(f - e, t); b = s.p(f, min(t + e, 1)) - s.p(f, max(t - e, 0)); n = a.cross(b)
        if n.length < 1e-9: return o, s.axes(t)[2]
        n.normalize(); return o, (n if n.dot(o - s.P(t)) > 0 else -n)


def body(k, w, t0, t1, n=(16, 4), m=(32, 8), mat="vdark", e=.012, lv=0):
    q = n[0] if k.hi else n[1]; r = m[0] if k.hi else m[1]; ts = [t0 + (t1 - t0) * i / q for i in range(q + 1)]
    if getattr(k, "simple", False): r = 6
    fit = 1.0 if k.hi else 1 + .62 * (1 - math.cos(math.pi / r)); lift = 0 if k.hi else .012          # the game mesh runs through the middle of the plates
    ring = lambda t, s: [w.p(2 * math.pi * (i + (.5 if r > 4 else 0)) / r, t, s * fit, lift) for i in range(r)]
    secs = [ring(t, 1) for t in ts]
    if not getattr(k, "simple", False): secs = [ring(t0, .72)] + [ring(t0 + e, 1)] + secs[1:-1] + [ring(t1 - e, 1)] + [ring(t1, .72)]
    k.loft(secs, mat, lv)


def scales(k, w, t0, t1, f0, f1, rows, cols, mat, h=.022, gap=.010, stagger=True, sweep=.55):
    """Long plates over the outer side, swept back from the middle line like feathers; the middle one runs through."""
    if not k.hi: return
    fm = (f0 + f1) / 2; fw = (f1 - f0) / 2; dt = t1 - t0; mid = w.P((t0 + t1) / 2); L = max(.05, (w.P(t1) - w.P(t0)).length); W = w.W((t0 + t1) / 2); amp = min(.24, sweep * W * .5 / L)

    def S(f, x):                                           # x 0..1 along the piece; straight at both ends, swept between them
        x = min(max(x, 0), 1); q = abs(f - fm) / fw; e = 4 * x * (1 - x); y = x - amp * e * q ** 1.3
        return w.S(fm + (f - fm) * (1 - .20 * e * (1 - q)), t0 + dt * min(max(y, 0), 1))
    ed = [f0]                                              # wide in the middle, narrow at the rim
    ws = [1.0 + 1.1 * (1 - abs(2 * (i + .5) / rows - 1)) for i in range(rows)]
    for q in ws: ed.append(ed[-1] + (f1 - f0) * q / sum(ws))
    for i in range(rows):
        c = abs(2 * (i + .5) / rows - 1); n = 1 if c < .2 else max(1, round(cols * (.30 + .5 * c))); cut = [0.0]
        for j in range(1, n): cut.append((j + .34 * math.sin(2.3 * min(i, rows - 1 - i) + j * 1.9)) / n)
        cut.append(1.0); g = gap / L; gf = gap / max(.05, W) * .7
        for j in range(n):
            u, v = cut[j] + g, cut[j + 1] - g
            if v - u < .03: continue
            k.skin(S, ed[i] + gf, ed[i + 1] - gf, u, v, h * (1 + .30 * math.sin(i * 2.4 + j * 1.7)) + (.012 if c < .2 else 0), base=-.02, c=.007, nu=4, nv=8, mat=mat(i, j) if callable(mat) else mat, lv=1)
            if (i + 2 * j) % 4 == 1 and (v - u) * L > .5:   # a thin inlay of light or metal in some plates
                m = (ed[i] + ed[i + 1]) / 2; pts = []
                for q in range(9): p, nn = S(m, lerp(u, v, .22 + .56 * q / 8)); pts.append(p + nn * (h * 1.35))
                k.pipe(pts, .0075, (5, 3), "vtitan" if j % 2 else "vcyan", lv=1, bend=.0005)


def seam(k, w, t0, t1, f, r=.012, mat="vcyan", n=30, grow=.004, lv=1):
    if k.hi or lv < 1: m = n if k.hi else 4; k.pipe([w.p(f, lerp(t0, t1, i / m), 1, grow) for i in range(m + 1)], r, (6, 3), mat, lv=lv, bend=.0005)


def shell(k, w, segs, rows=5, cols=4, mat=None, spine="vviolet", seams=(-1.25, 1.25), sr=.05, inner=True, seam_mat="vcyan", mesh=(16, 4), circ=(32, 8)):
    """Whole blade: floating segments [(t0, t1)] on a glowing spine."""
    if getattr(k, "simple", False): body(k, w, segs[0][0], segs[-1][1], (3, 3)); return
    mat = mat or (lambda s, i, j: "team" if i == rows // 2 and s % 2 == 0 else "vshell2" if (i + j) % 5 == 0 else "vshell")
    if spine: m = 24 if k.hi else 6; k.pipe([w.P(lerp(segs[0][0] + .01, segs[-1][1] - .01, i / m)) for i in range(m + 1)], sr, (12, 4), spine, bend=.001)
    for s, (a, b) in enumerate(segs):
        body(k, w, a, b, mesh, circ); e = .02 * (b - a) + .006
        scales(k, w, a + e, b - e, -1.22, 1.22, rows, cols, (lambda i, j, s=s: mat(s, i, j)))
        for f in seams: seam(k, w, a + e, b - e, f, mat=seam_mat)
        if inner:                                          # ribs and light on the inner side
            seam(k, w, a + e, b - e, math.pi, .020, "vviolet")
            for q in (math.pi - .45, math.pi + .45): seam(k, w, a + e, b - e, q, .010, "vtitan")
            if k.hi:
                for q in (-1, 1): scales(k, w, a + e, b - e, math.pi + min(q * .50, q * 1.24), math.pi + max(q * .50, q * 1.24), 3, cols + 2, lambda i, j: "vshell2" if (i + j) % 3 == 0 else "vshell", h=.014, sweep=.3)
                n = max(3, int((w.P(b) - w.P(a)).length / .13))
                for i in range(n + 1):                     # ribs over the channel in the middle, small lights between them
                    t = lerp(a + e, b - e, i / n); k.pipe([w.p(math.pi + f, t, 1, .012) for f in (-.46, -.23, 0, .23, .46)], .012, (6, 3), "vtitan" if i % 4 == 0 else "vshell2", lv=1, bend=.001)
        for t in (a + .3 * e, b - .3 * e):                 # bright collars where the segments part
            if k.hi: k.pipe([w.p(2 * math.pi * i / 28, t, .93) for i in range(29)], .009, (5, 3), "vtitan", lv=1, bend=.0005)


def spiral(r0, r1, a0, a1, tw, m=10):
    """Outline between two radii whose sides wind by tw degrees."""
    f = lambda r: tw * ((r - r0) / max(1e-6, r1 - r0)); q = []
    for i in range(m + 1): r = lerp(r0, r1, i / m); q.append(ang(r, a0 + f(r)))
    for i in range(1, m + 1): q.append(ang(r1, lerp(a0, a1, i / m) + tw))
    for i in range(1, m + 1): r = lerp(r1, r0, i / m); q.append(ang(r, a1 + f(r)))
    for i in range(1, m): q.append(ang(r0, lerp(a1, a0, i / m)))
    return ccw(q)


def petals(k, r0, r1, n, tw, mat, z=TOP - .028, th=(.018, .026, .034), split=(1.0,), gap=.012, phase=0.0, fine=True):
    """Deck of winding plates; split: outer ends of the rows as a share of r0..r1."""
    if not k.hi: return
    rnd = k.rng
    for i in range(n):
        a0, a1 = 360 * i / n + phase, 360 * (i + 1) / n + phase; u0 = 0.0
        for j, u1 in enumerate(split):
            m = mat(i, j)
            if m is None: u0 = u1; continue
            ra, rb = lerp(r0, r1, u0), lerp(r0, r1, u1); o = tw * u0; h = rnd.choice(th)
            k.plate(inset(spiral(ra, rb, a0 + o, a1 + o, tw * (u1 - u0)), gap), z - .02, z + h, .007, mat=m, lv=1)
            if fine and rb - ra > .25 and m != "team":     # inlay: a second thin plate and cell field
                c = (ra + rb) / 2; f = lambda r: tw * ((r - r0) / (r1 - r0)); w = (a1 - a0)
                if (i + j) % 3 == 0:
                    k.plate(spiral(lerp(ra, rb, .22), lerp(ra, rb, .78), a0 + f(lerp(ra, rb, .22)) + w * .22, a1 + f(lerp(ra, rb, .22)) - w * .22, tw * (u1 - u0) * .56), z, z + h + .008, .004, mat="vdark", lv=1)
                    cellfield(k, c, (a0 + a1) / 2 + f(c), min((rb - ra) * .40, math.radians(w) * c * .40), z + h + .008)
                elif (i + j) % 3 == 1:
                    for q in (.34, .66): pts = [(*ang(lerp(ra, rb, x), a0 + w * q + f(lerp(ra, rb, x))), z + h) for x in (.12, .3, .5, .7, .88)]; k.pipe(pts, .007, (5, 3), "vtitan" if q < .5 else "vcyan", lv=1, bend=.001)
            u0 = u1


def cellfield(k, r, a, w, z, s=.040):
    """Patch of six-sided cells."""
    with at(k, r, a, z):
        n = max(1, int(w / s / 1.8))
        for i in range(-n, n + 1):
            for j in range(-n, n + 1):
                x, y = (i + .5 * (j % 2)) * s * 1.8, j * s * 1.56
                if math.hypot(x, y) > w * .92: continue
                with k.at(T(x, y, 0)): k.lathe([(s * .84, 0), (s * .84, .006), (s * .62, .014)], 6, "vviolet" if (i * 5 + j * 3) % 13 == 0 else "vtitan" if (i + j) % 4 == 0 else "vshell2", 1, phase=.5)


def circ_line(k, r, z=TOP + .004, w=.014, mat="vcyan", n=(96, 24), lv=1):
    k.lathe([(r + w, z - .012), (r + w * .6, z), (r - w * .6, z), (r - w, z - .012)], n, mat, lv, closed=True)


def node(k, r=.05, mat="vcyan"):
    k.lathe([(r * 1.7, -.01), (r * 1.5, r * .5), (r * 1.05, r * .6)], (24, 8), "vtitan", 1); k.lathe([(r, r * .3), (r * .92, r * .8), (r * .5, r * 1.15), (.001, r * 1.25)], (20, 8), mat, 1)


def bowl(k, R_, z0, zb, ring_at=(.42, .74), rows=3, n=14, tip=.18, team=1):
    """Curved under side of a pad: shell of scales with light between the rows."""
    f = lambda u: (R_ * math.cos(u) ** .62 if u < math.pi / 2 - 1e-4 else 0.0) * (1 - tip) + R_ * tip * (1 - u / 1.5708) ** .5 if u < 1.5707 else 0
    st = 14 if k.hi else 4
    pr = [(max(.02, f(1.50 * i / st)), lerp(z0, zb, math.sin(1.50 * i / st) ** 1.25)) for i in range(st + 1)]
    k.lathe(pr[::-1] + [(R_ * .96, z0 + .04)], (96, 28), "vdark")

    def S(a, v):
        g = lambda v: Vector((f(v) * math.cos(a), f(v) * math.sin(a), lerp(z0, zb, max(0, math.sin(v)) ** 1.25))); o = g(v); d = g(v + .01) - g(v - .01 if v > .01 else 0); t = Vector((-math.sin(a), math.cos(a), 0)); m = d.cross(t).normalized()
        return o, (m if m.dot(Vector((math.cos(a), math.sin(a), -.3))) > 0 else -m)
    if k.hi:
        vs = [.03] + [1.36 * (i + 1) / rows for i in range(rows)]
        for j in range(rows):
            m = max(6, int(n * (1 - .22 * j)))
            for i in range(m):
                u = 2 * math.pi * (i + .5 * (j % 2)) / m; k.skin(S, u + .012, u + 2 * math.pi / m - .012, vs[j] + .02, vs[j + 1] - .02, .026, c=.008, nu=5, nv=5, mat="team" if j == 0 and i % 4 == team else ("vshell", "vshell2", "vshell")[(i + j) % 3], lv=1)
        for v in vs[1:]: r, z = f(v), lerp(z0, zb, math.sin(v) ** 1.25); k.lathe([(r + .012, z - .012), (r + .024, z), (r + .012, z + .012), (r - .02, z)], 96, "vviolet", 1, closed=True)


def crescent(k, r, a0, a1, z0=.0, w=.22, h=.10, lift=.22, segs=2, rows=3, cols=3, mat=None):
    """Floating rim piece round a pad."""
    def P(t): s = math.sin(math.pi * t); return Vector((*ang(r + .06 * s, lerp(a0, a1, t)), z0 + lift * s))
    N = lambda t: Vector((*ang(.55, lerp(a0, a1, t)), 1.0)); g = .012; q = [(i / segs + g, (i + 1) / segs - g) for i in range(segs)]
    shell(k, Sweep(P, N, lambda t: w * (.12 + .88 * math.sin(math.pi * min(max(t, .02), .98)) ** .6), lambda t: h * (.3 + .7 * math.sin(math.pi * min(max(t, .02), .98)) ** .6)), q, rows, cols, mat, sr=.022, mesh=(12, 3), circ=(24, 6), inner=False)


def shard(k, L, r, mat="vshell", tip="vcyan"):
    """Hovering needle along +Z with a bright point."""
    k.lathe([(.001, 0), (r * .55, L * .06), (r, L * .24), (r * .82, L * .40)], (24, 6), mat); k.lathe([(r * .70, L * .43), (r * .74, L * .48), (r * .42, L * .80), (r * .20, L * .86)], (24, 6), "vshell2")
    k.lathe([(r * .5, L * .40), (r * .5, L * .44)], (20, 6), tip); k.lathe([(r * .16, L * .85), (r * .12, L * .93), (.001, L)], (16, 5), tip)
    for i in range(3 if k.hi else 0):
        with k.at(Rz(120 * i)): k.hull([(x, y, z) for y in (-r * .10, r * .10) for x, z in ((r * .8, L * .12), (r * 1.35, L * .26), (r * 1.2, L * .36), (r * .8, L * .38))], "vtitan", lv=1)
