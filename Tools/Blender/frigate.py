"""Frigate: broad armoured gunship.  Block-out silhouette from ships.py, rebuilt as a detailed asset."""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from hs import *
import parts as P

NAME = "Ship_Frigate"
HEAT = (-3.75, -4.55)
SOOT = (-1.6, -4.0)

# hull stations: y, trench half width, deck half width, deck z, shoulder half width, shoulder z, side z, bilge half width, keel z
ST = [(3.72, .20, .48, .15, .78, .00, -.16, .50, -.28),
      (3.10, .34, .64, .25, .94, .04, -.20, .70, -.38),
      (2.20, .40, .80, .36, 1.16, .08, -.25, .88, -.47),
      (1.10, .42, .94, .44, 1.46, .10, -.28, 1.04, -.54),
      (.10, .42, 1.02, .47, 1.72, .11, -.30, 1.16, -.58),
      (-1.60, .42, 1.06, .48, 1.78, .11, -.30, 1.20, -.58),
      (-2.60, .42, 1.06, .47, 1.66, .10, -.29, 1.16, -.56),
      (-3.40, .40, 1.00, .42, 1.42, .07, -.26, 1.02, -.50),
      (-3.80, .36, .90, .36, 1.20, .04, -.22, .86, -.42)]
TRENCH = .17


def profile(y, inflate=0.0):
    """Right half of the section at y as points from deck centre to keel centre."""
    for a, b in zip(ST[:-1], ST[1:]):
        if a[0] >= y >= b[0]:
            t = (a[0] - y) / (a[0] - b[0]); s = [p + (q - p) * t for p, q in zip(a, b)]; break
    else:
        s = ST[0] if y > ST[0][0] else ST[-1]
    _, tw, dw, dz, sw, sz, lz, bw, kz = s
    i = inflate
    return [(0, dz - TRENCH), (tw - i, dz - TRENCH), (tw - i * .6, dz + i), (dw + i * .3, dz + i), (sw + i, sz + i * .6), (sw + i, lz - i * .4), (bw + i * .3, kz - i), (0, kz - i)]


def section(y, inflate=0.0):
    r = [(x, y, z) for x, z in profile(y, inflate)]
    return r + [(-x, y, z) for x, _, z in reversed(r[1:-1])]


def surf(seg):
    """Parametric strip between profile points seg and seg+1 (u in 0..1, v = y)."""
    def S(u, y):
        p = profile(y); a, b = p[seg], p[seg + 1]
        q = Vector((a[0] + (b[0] - a[0]) * u, y, a[1] + (b[1] - a[1]) * u))
        p2 = profile(y - .02); a2, b2 = p2[seg], p2[seg + 1]
        r = Vector((a2[0] + (b2[0] - a2[0]) * u, y - .02, a2[1] + (b2[1] - a2[1]) * u))
        n = Vector((b[0] - a[0], 0, b[1] - a[1])).cross(r - q)
        n.normalize()
        out = Vector((0 if seg < 3 else .4, 0, 1 if seg < 4 else (0 if seg == 4 else -1)))
        if seg == 4: out = Vector((1, 0, 0))
        return q, (n if n.dot(out) > 0 else -n)
    return S


def skin_strip(k, seg, y0, y1, target, mats, h=(.016, .036), gap=.010, skip=.05, nv_len=.5, lv=1, skew=0.0):
    """Irregular hull plating on one strip."""
    S = surf(seg)
    p, q = profile((y0 + y1) / 2)[seg], profile((y0 + y1) / 2)[seg + 1]
    w = math.hypot(q[0] - p[0], q[1] - p[1])
    for a0, b0, a1, b1 in tsplit(w, y0 - y1, target, k.rng, 2.8):
        if k.rng.random() < skip: continue
        g = gap
        k.skin(S, (a0 + g) / w, (a1 - g) / w, y0 - b0 - g, y0 - b1 + g, k.rng.uniform(*h), c=.007, nv=max(1, round((b1 - b0) / nv_len)), nu=1, mat=k.rng.choice(mats), lv=lv, skew=skew)


def slab_in(k, fn, sd):
    with k.at(T(-.12, 0, 0)):
        fn(sd)


def build(k):
    k.group("hull")
    ys = [s[0] for s in ST]
    if k.hi: k.loft([section(y) for y in ys], "dark")
    else: k.loft([section(y, .004) for y in ys], "dark")

    def half_hull(sd):
        skin_strip(k, 2, 3.70, -3.78, .30, ["paint2"] * 4 + ["paint"], h=(.012, .03), skip=0, lv=0)  # deck beside the trench
        skin_strip(k, 3, 3.70, -3.46, .62, ["paint"] * 6 + ["paint2"], h=(.018, .045), skip=0, lv=0, skew=.30)   # sloped shoulder
        skin_strip(k, 4, 3.70, -3.78, .16, ["paint"] * 3 + ["paint2"] * 2, h=(.012, .03), skip=.12)
        skin_strip(k, 5, 3.70, -3.78, .30, ["paint2"] * 3 + ["paint"], h=(.012, .03))
        skin_strip(k, 6, 3.70, -3.78, .55, ["paint2"] * 3 + ["dark"], h=(.012, .03))
        # second armour layer on the shoulder: big real plates
        S = surf(3)
        for y0, y1, u0, u1, tp, m, sk in ((3.40, 2.42, .10, .96, (.10, .96), "team", .30), (2.30, .95, .05, .70, (.05, .48), "paint", .30),
                                          (.72, -.62, .30, .95, (.30, .95), "paint2", .30), (-.78, -2.10, .05, .62, (.05, .62), "paint", .30),
                                          (-.95, -2.0, .68, .97, (.68, .97), "team", .30), (-2.25, -3.42, .08, .95, (.20, .82), "paint", .30)):
            k.skin(S, u0, u1, y0, y1, .085, c=.028, nv=2, mat=m, side="paint2", lv=0, skew=sk, taper=tp)
            for t in (.10, .90):
                for s in (.10, .90):
                    lo, hi_ = u0 + (tp[0] - u0) * t, u1 + (tp[1] - u1) * t
                    u = lo + (hi_ - lo) * s; p, n = S(u, y0 + (y1 - y0) * t - sk * u)
                    with k.at(frame(p + n * .085, (0, 1, 0), n)): k.cyl(.018, .008, 14, "dark", c=.003, lv=1); k.cyl(.010, .012, 6, "steel", lv=1)
            um = (u0 + u1 + tp[0] + tp[1]) / 4
            p, n = S(um, (y0 + y1) / 2 - sk * um)
            if m == "paint":
                yv = y0 + (y1 - y0) * .27; uv = (u0 + u1) / 2 + ((tp[0] + tp[1]) - (u0 + u1)) / 2 * .27
                p, n = S(uv, yv - sk * uv)
                with k.at(frame(p + n * .083, (0, 1, 0), n)): P.vent(k, .28, .14, .026, lv=1)
                yt = y0 + (y1 - y0) * .66; ut = (u0 + u1) / 2 + ((tp[0] + tp[1]) - (u0 + u1)) / 2 * .66
                p, n = S(ut, yt - sk * ut)
                txt, sz, col = {2.30: ("07", .21, "white"), -.78: ("F-07", .17, "white")}.get(y0, ("THRUST", .095, "yellow"))
                with k.at(frame(p + n * .0855, (0, -1, 0), n)): P.text(k, txt, sz, col)
            elif m == "paint2":
                with k.at(frame(p + n * .083, (0, 1, 0), n)):
                    for i in range(4):
                        with k.at(T((i - 1.5) * .22, 0, 0)): P.hatch(k, .17, .24, .024, "paint2", lv=0)          # launch cells
        # window rows on the side wall and under the bridge
        W = surf(4)
        for y, n in ((1.9, 9), (.4, 7), (-2.75, 8)):
            p, nn = W(.42, y)
            with k.at(frame(p + nn * .022, (0, 1, 0), nn)): P.windows(k, n)
        for y in (2.9, -.2, -3.3):
            p, nn = W(.5, y)
            with k.at(frame(p + nn * .025, (0, 1, 0), nn)): P.lamp(k, .016)
        # pipes along the trench lip
        for x, r, m in ((.455, .013, "copper"), (.49, .010, "dark")):
            z = .025
            k.pipe([(x, 2.45, .385 + z), (x, 1.0, .44 + z), (x, .2, .455 + z), (x + .10, .1, .457 + z), (x + .10, -.95, .47 + z)], r, (10, 4), m, lv=1, collars=True)
    k.both(half_hull)

    # ---------------------------------------------------------- weapon trench
    k.group("trench")
    for sd in (-1, 1):                                      # plated floor so that no bare deck shows between the machines
        with k.at(Matrix.Scale(sd, 4, (1, 0, 0))): skin_strip(k, 0, 3.68, -1.42, .17, ["dark"] * 3 + ["paint2"] * 2, h=(.008, .026), skip=.04, gap=.007)
    for y in (3.62, 3.02, 2.02, 1.18, .22, -.72):            # frames across the trench
        x, z = profile(y)[1]
        with k.at(T(0, y, z)): k.box(2 * x + .01, .045, .075, .010, mat="paint2", lv=0)
    for y0, y1, x in ((3.55, 2.05, .13), (3.5, 2.1, .165), (1.1, .3, .20)):
        k.pipe([(x, y, profile(y)[0][1] + .035) for y in (y0, (y0 + y1) / 2, y1)], .013, (10, 5), "copper" if x < .15 else "dark", lv=0, collars=True)
    with k.at(T(0, 2.56, .165), Rx(5.2)): P.greebles(k, .74, .98, .13, .026, lo_min=.004)
    with k.at(T(0, .70, .275)): P.greebles(k, .80, .92, .14, .026, lo_min=.004)
    with k.at(T(0, -1.05, .30)): P.greebles(k, .80, .66, .15, .024, lo_min=.004)
    with k.at(T(0, 3.38, .055), Rx(9)): P.greebles(k, .46, .72, .11, .022, lo_min=.004)
    for y, sg in ((2.08, 1), (.24, -1), (1.16, 1), (-.70, -1)):          # hazard edge round the turret wells
        z = profile(y)[0][1] + .012
        with k.at(T(0, y, z)): P.hazard(k, .78, .05)

    # ---------------------------------------------------------- prow: twin prongs with a sensor / torpedo cluster between
    k.group("prow")

    def prong(sd):
        body = [[(.30, 3.35, .12), (.86, 3.35, .10), (.98, 3.35, -.05), (.92, 3.35, -.24), (.34, 3.35, -.26)],
                [(.34, 4.05, .10), (.78, 4.05, .06), (.90, 4.05, -.06), (.84, 4.05, -.21), (.38, 4.05, -.22)],
                [(.42, 4.52, .02), (.62, 4.52, .0), (.70, 4.40, -.06), (.66, 4.40, -.15), (.44, 4.48, -.14)]]
        k.loft(body, "paint2")
        # armour cap in two pieces with a dark gap
        k.hull([(.32, 3.42, .10), (.86, 3.42, .08), (.36, 4.02, .08), (.78, 4.02, .05), (.36, 3.45, .175), (.80, 3.45, .16), (.40, 3.98, .15), (.74, 3.98, .125)], "paint")
        k.hull([(.37, 4.08, .07), (.77, 4.08, .04), (.44, 4.56, .0), (.62, 4.55, -.02), (.40, 4.11, .14), (.73, 4.11, .11), (.47, 4.50, .055), (.60, 4.50, .04)], "team")
        k.hull([(.90, 3.42, .05), (1.02, 3.42, -.05), (.95, 3.42, -.20), (.81, 4.05, .03), (.935, 4.05, -.06), (.87, 4.05, -.18), (1.04, 3.5, -.04), (.95, 4.0, -.055)], "paint")
        with k.at(T(.58, 3.70, .16), Rx(-3)): P.hatch(k, .20, .28)
        with k.at(T(.58, 4.28, .105), Rx(-10)): P.vent(k, .16, .16, .018, lv=1)
        with k.at(frame((.99, 3.72, -.05), (0, 1, 0), (1, .15, 0))): P.windows(k, 5, lit=.5)
        with k.at(T(.60, 4.50, -.05), Rx(-90)): P.lamp(k, .016)
        for x, z in ((.44, -.05), (.44, -.14)):                 # torpedo tubes on the inner face
            with k.at(T(x + .06, 4.50, z), Rx(-90)): k.lathe([(.034, -.2), (.034, .02), (.026, .025), (.024, -.05)], (20, 6), ["dark", "steel", "steel", "black"], lv=1)
    k.both(prong)
    with k.at(T(0, 3.72, -.06), Rx(-90)):
        k.plate(rrect(.60, .34, .06), 0, .10, .02, mat="dark")
        for x in (-.18, 0, .18):
            with k.at(T(x, .03, .08)): k.lathe([(.075, 0), (.075, .16), (.060, .17), (.056, .05)], (28, 10), ["paint2", "steel", "steel", "black"])
            with k.at(T(x, .03, .10)): k.cyl(.045, .10, 20, "red" if x == 0 else "dark", r2=.012, lv=1)
        with k.at(T(0, -.115, .10)): P.greebles(k, .5, .08, .05, .006, lo_min=9)
    with k.at(T(0, 3.92, .07)): P.mast(k, .34, .010, 1)
    with k.at(T(.14, 3.80, .08)): P.dome(k, .055, "black", lv=1)

    # ---------------------------------------------------------- side armour: three stepped slabs a side
    slabs = [([(1.42, 3.05), (2.30, 2.12), (2.50, 1.60), (2.50, .92), (1.58, 1.50)], None, .00),
             ([(1.72, 1.15), (2.82, .32), (3.06, -.18), (3.06, -1.05), (1.84, -.42)], None, .02),
             ([(1.90, -.78), (3.14, -1.46), (3.42, -1.98), (3.42, -2.72), (1.92, -2.72)], [(2.52, -2.735), (3.42, -2.735), (3.42, -3.72), (3.06, -3.72)], .04)]
    for si, (main, ext, lift) in enumerate(slabs):
        k.group("slab%d" % si)

        def slab(sd):
            sl = (-.075, 0, 1.7, 0)                                       # droop outwards
            z0, z1 = -.20 + lift, .20 + lift
            polys = [main] + ([ext] if ext else [])
            for poly in polys:
                k.plate(inset(ccw(poly), .035), z0 + .05, z1 - .02, .02, .04, mat="dark", slope=sl)             # core
                k.plate(ccw(poly), z0, z0 + .13, .03, .05, mat="paint2", slope=sl)                              # lower armour
                k.plate(ccw(poly), z1 - .11, z1 - .005, .035, .02, mat="paint2", slope=sl)                       # upper frame
            # top plating: outer band in team colour, inner plates grey
            for pi, poly in enumerate(polys):
                inner = inset(ccw(poly), .060)
                a, b = ((2.12 + .34 * si, 9), (2.12 + .34 * si, -9))
                pieces = cut_poly(inner, a, b) if pi == 0 else [inner]
                for q in pieces:
                    cx = sum(x for x, _ in q) / len(q)
                    outer = cx > a[0]
                    big = tile_poly(q, .55 if outer else .85, k.rng, angle=-38 if si < 2 else -28)
                    for t in big:
                        t = inset(ccw(t), .011)
                        m = "team" if outer else ("paint" if k.rng.random() < .85 else "paint2")
                        th = k.rng.choice((.030, .042, .055))
                        k.plate(t, z1 - .02, z1 + th, .014, mat=m, side="paint2", slope=sl)
                        # tertiary: small applied plates, hatches, vents on some plates only (keep rest areas)
                        c = (sum(x for x, _ in t) / len(t), sum(y for _, y in t) / len(t))
                        zc = z1 + th - .075 * (c[0] - 1.7)
                        roll = k.rng.random()
                        with k.at(T(c[0], c[1], zc - .001), Ry(4.3)):
                            if area(t) > .10 and roll < .30: P.hatch(k, .17, .20, mat=m)
                            elif area(t) > .10 and roll < .48: P.vent(k, .20, .15, .022, lv=1)
                            elif area(t) > .06 and roll < .62:
                                for i in range(3):
                                    with k.at(T(0, (i - 1) * .07, 0)): k.box(.17, .026, .012, .004, mat="dark", lv=1)
                        if k.hi and area(t) > .05:
                            e = inset(t, .03)
                            for x, y in e:
                                with k.at(T(x, y, z1 + th - .075 * (x - 1.7))): k.cyl(.011, .006, 6, "steel", c=.002, lv=1)
            # overlay plate with the hull number, aligned to the leading edge
            ox0, oy0, ow, ol = ((1.88, 1.86, .40, .55), (2.22, -.62, .30, .28), (2.32, -2.28, .52, .52))[si]
            with k.at(T(ox0, oy0, z1 + .05 - .075 * (ox0 - 1.7)), Ry(4.3), Rz(0 if si != 0 else -8)):
                k.plate(rrect(ow, ol, .07), -.03, .034, .016, mat="paint", side="paint2")
                with k.at(T(0, 0, .034)):
                    P.bolts(k, [(sx * (ow / 2 - .035), sy * (ol / 2 - .08)) for sx in (-1, 1) for sy in (-1, 1)], .011, .007)
                    if si == 2:
                        P.text(k, "F-07", .21, "white", (0, .07))
                        P.text(k, "ARMOUR C", .062, "white", (0, -.085))
                        with k.at(T(0, -.18, 0)): P.hazard(k, .36, .045)
                    elif si == 0:
                        P.text(k, "07", .23, "white", (0, .03)); P.text(k, "NO STEP", .065, "yellow", (0, -.17))
            # mechanical root between slab and hull
            yy0, yy1 = max(y for _, y in main) - .55, min(y for _, y in main) + .25
            x_in = {0: (.98, 1.66), 1: (1.45, 1.92), 2: (1.55, 2.02)}[si]
            k.plate([(x_in[0], yy1 + .1), (x_in[1], yy1), (x_in[1], yy0 - (.35 if si == 0 else .0)), (x_in[0] + .1, yy0)], -.17, -.02 + lift, .02, .03, mat="dark")
            with k.at(T((x_in[0] + x_in[1]) / 2 + .10, (yy0 + yy1) / 2 - (.12 if si == 0 else 0), -.02 + lift)):
                P.greebles(k, .34, abs(yy0 - yy1) * .86, .09, .018, lo_min=.004)
            # rim machinery between lower and upper armour (visible from the side)
            q = ccw(main)
            for i in range(len(q)):
                a, b = Vector((*q[i - 1], 0)), Vector((*q[i], 0)); d = b - a
                nrm = Vector((d.y, -d.x, 0)).normalized()
                mid = (a + b) / 2
                if nrm.x < -.6 or d.length < .4: continue
                m = frame((mid.x, mid.y, (z0 + z1) / 2 + .005 - .075 * (mid.x - 1.7)) , d, nrm)
                with k.at(m, T(0, 0, -.045)):
                    P.greebles(k, d.length * .88, .09, .055, .010, lo_min=.0025, pipes=False)
                    if i % 2 == 0:
                        with k.at(T(0, 0, .03)): P.windows(k, 6)
            # running light on the outer corner
            ox = max(x for x, _ in main); oy = min(y for x, y in main if x > ox - .01)
            with k.at(T(ox - .10, oy + .16, z1 + .03 - .075 * (ox - 1.8))): P.lamp(k, .022)
            # trusses and hydraulics to the hull
            ym = sum(y for _, y in main) / len(main)
            for dy in (-.32, .32):
                k.loft([[(1.25, ym + dy + a, b - .06) for a, b in ((-.07, -.06), (.07, -.06), (.07, .06), (-.07, .06))],
                        [(2.0, ym + dy * .8 + a, b - .02) for a, b in ((-.05, -.05), (.05, -.05), (.05, .05), (-.05, .05))]], "steel")
            for dy, r, m in ((-.10, .030, "dark"), (.02, .020, "copper"), (.10, .016, "red")):
                k.pipe([(1.35, ym + dy, .03), (1.62, ym + dy, .06), (1.80, ym + dy + .1, .03), (2.0, ym + dy + .1, .02)], r, (12, 4), m, lv=0 if r > .025 else 1)
        with k.at():
            k.both(lambda sd: slab_in(k, slab, sd))

    # ---------------------------------------------------------- superstructure
    k.group("bridge")
    base = sym([(0, -1.42), (.62, -1.42), (.98, -1.86), (1.02, -2.9), (.84, -3.46), (0, -3.5)])
    k.plate(base, .36, .62, .05, mat="paint2")
    k.plate(inset(base, .05), .60, .70, .03, mat="paint")
    # roof plates of the deckhouse
    for q in tile_poly(clip(inset(base, .085), (0, 0), (0, -1)), .13, k.rng) + tile_poly(clip(inset(base, .085), (0, -1), (0, 0)), .13, k.rng):
        k.plate(inset(ccw(q), .008), .69, .70 + k.rng.choice((.012, .022, .03)), .006, mat=k.rng.choice(("paint", "paint", "paint", "paint2")), lv=1)
    # tower: sloped lower block, window band, overhanging roof
    lo = sym([(0, -1.70), (.40, -1.72), (.60, -2.02), (.60, -2.72), (0, -2.76)])
    up = sym([(0, -1.80), (.36, -1.82), (.52, -2.06), (.52, -2.66), (0, -2.70)])
    k.loft([[(x, y, .68) for x, y in lo], [(x, y, .98) for x, y in up]], "paint")
    k.plate(inset(up, .015), .97, 1.075, 0, mat="black")
    roof = sym([(0, -1.70), (.38, -1.73), (.58, -2.03), (.57, -2.70), (0, -2.76)])
    k.plate(roof, 1.065, 1.15, .035, .02, mat="paint")
    k.plate(sym([(0, -1.80), (.17, -1.80), (.17, -2.62), (0, -2.62)]), 1.14, 1.172, .010, mat="team")
    # lit bridge windows, front and sides
    u = ccw(up)
    for i in range(len(u)):
        a, b = Vector((*u[i - 1], 1.022)), Vector((*u[i], 1.022)); d = b - a
        if d.length < .1: continue
        nrm = Vector((d.y, -d.x, 0)).normalized()
        with k.at(frame((a + b) / 2 - nrm * .016, d, nrm)):
            P.windows(k, max(2, int(d.length / .062)), .042, .042, .016, .85, "black")
    for sx in (-1, 1):                                                     # lower window rows and side boxes
        with k.at(frame((sx * .575, -2.35, .80), (0, 1, 0), (sx, 0, .27))): P.windows(k, 8)
        with k.at(T(sx * .80, -2.35, .70)): P.cuboid(k, .22, .62, .13, 4, mat="paint2")
        with k.at(T(sx * .78, -2.95, .70)): P.tank(k, .06, .42, "paint")
        with k.at(T(sx * .64, -1.80, .70), Rz(sx * -38)): P.hatch(k, .20, .16, lv=0)
        with k.at(T(sx * .40, -2.52, 1.15)): P.mast(k, .42 if sx > 0 else .30, .011, 2)
        with k.at(T(sx * .38, -2.05, 1.15)): P.hatch(k, .14, .16)
        k.pipe([(sx * .66, -1.95, .74), (sx * .66, -2.8, .74), (sx * .55, -3.1, .74), (sx * .3, -3.2, .74)], .016, (10, 4), "copper", lv=1, collars=True)
    with k.at(T(0, -2.44, 1.17)): P.radar_bar(k, .40)
    with k.at(T(0, -2.02, 1.17)): P.dome(k, .075, "paint")
    with k.at(T(0, -3.10, .70)): P.greebles(k, .92, .52, .15, .024, lo_min=.004)
    with k.at(T(-.30, -2.90, .70)): P.dish(k, .13)

    # ---------------------------------------------------------- turrets
    for nm, x, y, z, s, yaw in (("gunA", 0, 1.62, .275, .98, 0), ("gunB", 0, -.22, .30, .98, 0)):
        k.group(nm)
        with k.at(T(x, y, z), Rz(yaw)): P.turret_heavy(k, s, "team" if nm == "gunB" else "paint")
    for sx, nm in ((1, "pdR"), (-1, "pdL")):
        k.group(nm)
        with k.at(T(sx * 2.24, -.18, .235 - .075 * .66), Ry(sx * 4.3), Rz(-sx * 14)): P.turret_light(k, .92)

    # ---------------------------------------------------------- engines
    k.group("stern")
    k.plate(sym([(0, -3.50), (1.50, -3.50), (1.42, -3.84), (0, -3.90)]), -.38, .30, .06, .06, mat="paint2")
    for sx in (-1, 1):
        with k.at(frame((sx * 1.475, -3.67, -.05), (0, 1, 0), (sx, -.23, 0))): P.vent(k, .22, .40, .03)
    with k.at(T(0, -3.70, .30)): P.greebles(k, .92, .32, .12, .016, lo_min=.004)
    for x, w in ((0, .42), (.54, .34)):
        for sx in ((1,) if x == 0 else (-1, 1)):
            with k.at(T(sx * x, -3.88, .22), Rx(90), T(0, 0, -.02)): P.greebles(k, w, .16, .06, .012, lo_min=9)
    for sx, nm in ((0, "engC"), (1, "engR"), (-1, "engL")):
        k.group(nm)
        with k.at(T(sx * 1.04, -3.78 - (.06 if sx == 0 else 0), -.04)): P.thruster(k, .40 if sx else .33, .80)
    k.group("stern")
    k.both(lambda s: k.hull([(.50, -3.60, .37), (1.50, -3.60, .25), (.54, -4.10, .37), (1.42, -4.05, .24), (.52, -3.62, .44), (1.46, -3.62, .33), (.58, -4.06, .42), (1.36, -4.02, .30)], "paint"))
    k.both(lambda s: k.hull([(.62, -3.70, .43), (1.02, -3.70, .385), (.64, -3.98, .42), (1.0, -3.97, .37), (.64, -3.72, .455), (1.0, -3.72, .41), (.66, -3.96, .445), (.98, -3.95, .395)], "team", lv=1))

    # ---------------------------------------------------------- belly
    k.group("belly")
    k.plate(sym([(0, 2.6), (.42, 2.4), (.62, 1.2), (.62, -2.2), (.40, -3.0), (0, -3.1)]), -.80, -.50, .06, .08, mat="paint2")
    for y in (1.6, .2, -1.4):
        with k.at(T(0, y, -.79), Rx(180)): P.cuboid(k, .6, .7, .08, 1, mat="paint")

    # ---------------------------------------------------------- decals (thin floaters)
    decals(k)


def decals(k):
    S = surf(3)
    k.group("hull")

    def side(sd):
        for y, u, txt, sz, col in ((2.62, .5, "RCS", .10, "white"),):
            p, n = S(u, y)
            with k.at(frame(p + n * .0855, (0, -1, 0), n)): P.text(k, txt, sz, col)
        p, n = S(.5, -3.40)
        with k.at(frame(p + n * .0855, (1, 0, 0), n)): P.hazard(k, .46, .05)
    k.both(side)


EMPTIES = {"Engine_0": (-1.02, -4.6, -.04), "Engine_1": (1.02, -4.6, -.04), "Engine_2": (0, -4.65, -.04),
           "Muzzle_0": (0, 2.72, .62), "Muzzle_1": (0, .88, .64), "Muzzle_2": (-2.24, .52, .45), "Muzzle_3": (2.24, .52, .45)}
