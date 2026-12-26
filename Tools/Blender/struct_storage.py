"""Storage for metal and energy, levels 1-5: container racks that grow storey by storey under a loading crane, tanks and gas spheres,
battery banks and capacitor towers.  Square core with lots on its sides, so its plan differs from the refinery.  Built by structkit_a.py."""
from structkit_a import *
import struct_refinery as F

NAME = "Struct_Storage"; AO_DIST = .9; TEX = 4096; ROUND = 1.45
BUDGET = F.BUDGET
Q = 1.50                                                  # half side of the core


# ------------------------------------------------------------------ ground
def core(k):
    c = rrect(2 * Q, 2 * Q, .40); q = .72
    tiles = [([(-Q + .02, -.62), (Q - .02, -.62), (Q - .02, .02), (-Q + .02, .02)], "paint2", 0), ([(-Q + .02, .02), (Q - .02, .02), (Q - .02, 1.08), (-Q + .02, 1.08)], "paint2", 0),
             ([(-1.08, -Q), (1.08, -Q), (Q, -1.08), (Q, -.62), (-Q, -.62), (-Q, -1.08)], "paint", 0), ([(-Q, 1.08), (Q, 1.08), (1.08, Q), (-1.08, Q)], "team", 0)]
    base_plate(k, c, tiles)
    for i in range(4):
        for s in (-1, 1):
            with k.at(Rz(90 * i), T(s * 1.02, 1.42, D)): P.lamp(k, .026)
        with k.at(Rz(90 * i + 45)): feet(k, 0, 1.838, 0, .30)


def lot(y1, w, team):
    def fn(k):
        y0 = Q + .02; m = (y0 + y1) / 2 + .12
        base_plate(k, [(-w, y0), (w, y0), (w, y1 - .22), (w - .22, y1), (-w + .22, y1), (-w, y1 - .22)],
                   [([(-w, y0), (w, y0), (w, m), (-w, m)], "paint", 0), ([(-w, m), (w, m), (w, y1 - .22), (w - .22, y1), (-w + .22, y1), (-w, y1 - .22)], "team" if team else "paint", 0)],
                   [((w - .22, y1), (-w + .22, y1))], rim_ok=lambda n, mid: n.y > -.5)
    return fn


def corner(k):
    """Lot that closes the corner between two side lots; outwards is (1, 1)."""
    p = [(1.58, 1.06), (2.98, 1.06), (2.98, 1.55), (1.55, 2.98), (1.06, 2.98), (1.06, 1.58)]
    base_plate(k, p, [([(1.58, 1.06), (2.98, 1.06), (2.98, 1.55), (2.42, 2.11), (1.32, 1.32)], "paint", 0), ([(1.32, 1.32), (2.42, 2.11 - .0), (1.55, 2.98), (1.06, 2.98), (1.06, 1.58)], "paint2", 0)],
               [((2.98, 1.55), (1.55, 2.98))], rim_ok=lambda n, mid: n.x + n.y > .2)


# ------------------------------------------------------------------ containers and racks
CW, CL, CH, LV = .70, .60, .315, .40                        # container, height of a storey


def box_(mat, label):
    def fn(k):
        k.box(CW, CL, CH, .014, .010, mat=mat, side=mat)
        for s in (-1, 1):
            for i in range(9):                             # corrugated walls
                with k.at(T(-CW * .40 + CW * .80 * i / 8, s * CL / 2, CH * .10)): k.box(.040, .018, CH * .78, .005, mat=mat, lv=1)
            for t in (-1, 1):
                with k.at(T(s * (CW / 2 - .025), t * (CL / 2 - .025), 0)): k.box(.062, .062, CH + .012, .006, mat="paint2", lv=1)
            with k.at(T(s * CW / 2, 0, CH * .5), Ry(90 * s), Rz(90 * s)):       # doors
                for t in (-1, 1):
                    with k.at(T(t * CL * .22, 0, 0)): k.plate(rrect(CL * .38, CH * .76, .02), -.01, .010, .004, mat=mat, lv=1); k.box(.012, CH * .70, .024, .003, mat="steel", lv=1)
        for i in range(6):
            with k.at(T(-CW * .36 + CW * .72 * i / 5, 0, CH)): k.box(.050, CL * .80, .010, .004, mat=mat, lv=1)
        with k.at(T(0, 0, CH + .010)): k.box(.22, .26, .012, .004, mat="paint2", lv=1)
        with k.at(T(0, 0, CH + .024), Rz(90)): P.text(k, label, .16, "white" if mat != "paint" else "yellow")
        with k.at(T(CW * .30, -CL / 2 - .010, CH * .82), Rx(90)): k.box(.05, .025, .010, .002, mat="light", lv=1)
    return fn


def ingots(mat, seed):
    """Open pallet with cast bars, crosswise in layers."""
    def fn(k):
        k.box(CW, CL, .045, .008, mat="dark"); rnd = random.Random(seed)
        for x in (-1, 1):
            for y in (-1, 1): 
                with k.at(T(x * (CW / 2 - .02), y * (CL / 2 - .02), .03)): k.box(.03, .03, .27, .004, mat="yellow", lv=1)
        for j in range(4):
            n = 5; z = .045 + j * .058
            if not k.hi: continue
            for i in range(n):
                for h in (-1, 1):
                    if j == 3 and rnd.random() < .22: continue
                    o = (i - 2) * (.120 if j % 2 else .108)
                    with (k.at(T(o * 1.05, h * .135, z)) if j % 2 else k.at(T(h * .16, o * .92, z), Rz(90))):
                        w, l = (.104, .25) if j % 2 else (.090, .30)
                        k.loft([[(x, y, 0) for x, y in rrect(w, l, .006)], [(x, y, .054) for x, y in rrect(w * .76, l * .92, .006)]], mat, lv=1)
        if not k.hi:
            with k.at(T(0, 0, .04)): k.box(CW * .90, CL * .88, .232, .006, mat=mat, lv=-1)
    return fn


def rack(k):
    """One storey, two bays along X."""
    w, d = 2 * CW + .22, CL + .08
    for i in (-1, 0, 1):
        for s in (-1, 1): beam(k, (i * w / 2, s * d / 2, -.03), (i * w / 2, s * d / 2, LV - .03), .055, .055, "team" if i else "paint2", up=(1, 0, 0))
        for z in (0,): beam(k, (i * w / 2, -d / 2, z), (i * w / 2, d / 2, z), .035, .045, "paint2")
        k.pipe([(i * w / 2, -d / 2, .02), (i * w / 2, d / 2, LV - .02)], .008, (8, 3), "steel", lv=1); k.pipe([(i * w / 2, d / 2, .02), (i * w / 2, -d / 2, LV - .02)], .008, (8, 3), "steel", lv=1)
    for s in (-1, 1):
        beam(k, (-w / 2, s * d / 2, 0), (w / 2, s * d / 2, 0), .030, .055, "yellow" if s < 0 else "paint2")
        for i in (-1, 1): k.pipe([(i * w / 4 - .30, s * d / 2, 0), (i * w / 4 - .30, s * d / 2, 0), (i * w / 4 + .3, s * d / 2, 0)], .012, (6, 3), "steel", lv=1)
        with k.at(T(-w / 2 + .10, s * (d / 2 + .018), .0), Rx(-90 * s)): k.box(.05, .03, .008, .002, mat="warm", lv=1)
    if k.hi:
        for i in range(12):
            with k.at(T(-w / 2 + w * (i + .5) / 12, 0, .0)): k.box(.03, d, .018, .004, mat="steel", lv=1)


def rack_top(k):
    w, d = 2 * CW + .22, CL + .08
    for s in (-1, 1): beam(k, (-w / 2, s * d / 2, 0), (w / 2, s * d / 2, 0), .05, .07, "paint2")
    for i in range(5): beam(k, (-w / 2 + w * i / 4, -d / 2, 0), (-w / 2 + w * i / 4, d / 2, 0), .035, .05, "team" if i in (0, 4) else "paint2")
    for x in (-1, 1):
        for y in (-1, 1):
            with k.at(T(x * w / 2, y * d / 2, .035)): P.lamp(k, .026)


def crane(H):
    """Loading crane on rails: spans both rack rows along Y, travels along X, spreader with a container."""
    def fn(k):
        W = .96
        for s in (-1, 1):
            with k.at(T(0, s * W, 0)):
                k.box(1.90, .12, .05, .01, mat="dark"); k.box(1.90, .03, .075, .004, mat="steel", lv=1)
                for x in (-.26, .26):
                    with k.at(T(x, 0, .05)): k.box(.24, .14, .11, .02, mat="paint2")
                    beam(k, (x, 0, .14), (x * .72, 0, H), .07, .07, "yellow", up=(0, 1, 0))
                n = max(3, round(H / .42))
                for i in range(n):
                    z0, z1 = .16 + (H - .2) * i / n, .16 + (H - .2) * (i + 1) / n; f = lambda z: .26 * (1 - .28 * z / H); q = 1 if i % 2 else -1
                    k.pipe([(q * f(z0), 0, z0), (-q * f(z1), 0, z1)], .014, (8, 4), "yellow"); k.pipe([(-f(z1), 0, z1), (f(z1), 0, z1)], .012, (8, 4), "yellow", lv=1)
                with k.at(T(0, 0, .16)): k.box(.26, .16, .20, .02, mat="paint2"); 
                with k.at(T(0, 0, H - .06)): k.box(.52, .16, .16, .02, mat="paint2")
        for x in (-.13, .13): truss(k, (x, -W - .12, H + .10), (x, W + .30, H + .10), .11, .013, n=12, mat="yellow", core=None)
        with k.at(T(0, .30, H + .16)):
            k.box(.48, .46, .16, .02, mat="paint2"); k.plate(rrect(.40, .38, .05), .15, .20, .015, mat="team", side="paint2")
            with k.at(T(-.08, 0, .20)): P.fan(k, .09, .03)
            with k.at(T(.10, 0, .20)): P.vent(k, .12, .26, .025, lv=1)
        with k.at(T(.30, .30, H - .22)): tower(k, rrect(.20, .26, .03), 0, .26, .95, .05, .02, "paint", "paint2", .05)
        for x in (-.14, .14):
            for y in (.18, .42): k.pipe([(x, y, H + .12), (x, y, H - .30)], .007, (6, 3), "steel")
        with k.at(T(0, .30, H - .34)): k.box(.50, .46, .05, .010, mat="yellow"); P.hazard(k, .3, .05)
        for s in (-1, 1):
            with k.at(T(0, s * (W + .08), H + .17)): P.lamp(k, .034, "warm")
    return fn


# ------------------------------------------------------------------ tanks
def dome_prof(r, z, h, st): return [(r * math.cos(t), z + h * math.sin(t)) for t in [math.pi / 2 * j / st * .97 for j in range(1, st + 1)]]


def tank(r, h, rows, team_row, rail):
    def fn(k):
        k.lathe([(r * 1.14, 0), (r * 1.14, .07), (r * 1.02, .09), (r, .10)], (64, 18), "paint2")
        d = dome_prof(r, h, r * .42, 8 if k.hi else 3)
        k.lathe([(r, .05), (r, h)] + d, (64, 18), ["paint2"] + ["paint"] * len(d))
        z0 = .13; dz = (h - z0) / rows; n = max(6, round(2 * math.pi * r / .42))
        for j in range(rows): wrap(k, r, r, z0 + dz * j, z0 + dz * (j + 1), n, "team" if j == team_row else ("paint", "paint", "paint2", "paint"), .018, .010, nu=3, lv=1, phase=180 / n * (j % 2))
        for j in range(rows + 1): band(k, r, z0 + dz * j - .014, .028, .034, "steel", (64, 18), lv=1)
        if k.hi:                                           # plates of the roof
            for i in range(n):
                k.skin(lambda u, v: (Vector((r * math.cos(v) * math.cos(u), r * math.cos(v) * math.sin(u), h + r * .42 * math.sin(v))), Vector((math.cos(v) * math.cos(u) * .42, math.cos(v) * math.sin(u) * .42, math.sin(v))).normalized()),
                       2 * math.pi * i / n + .02 / r, 2 * math.pi * (i + 1) / n - .02 / r, .10, 1.08, .014, c=.006, nu=3, nv=5, mat="paint" if i % 3 else "team", lv=1)
        with k.at(T(0, 0, h + r * .40)): k.cyl(r * .20, .07, (28, 10), "paint2", c=.012); P.bolt_ring(k, r * .16, 10, .010, z=.07); k.cyl(r * .08, .13, (16, 6), "copper", c=.01)
        ring_rail(k, r * .92, h + r * .12, .11, posts=max(10, int(24 * r)), n=(48, 16)) if rail else None
        with k.at(onc(r + .012, 270, .30)): P.round_hatch(k, min(.11, r * .28))
        for a in (232, 248): x, y = pt(r + .05, a); k.pipe([(x, y, .06), (x, y, h - .04), (*pt(r * .9, a), h + .10)], .024, (12, 5), "copper", lv=0 if a == 232 else 1)
        if h > 1.4:                                       # stair winding round the shell
            m = 26 if k.hi else 7; z1 = h + .02; R0, R1 = r + .02, r + .15; a0, a1 = 300, 300 + 250
            sec = []
            for i in range(m + 1):
                a = a0 + (a1 - a0) * i / m; z = .08 + (z1 - .08) * i / m; sec.append([(*pt(R0, a), z - .03), (*pt(R1, a), z - .03), (*pt(R1, a), z), (*pt(R0, a), z)])
            k.loft(sec, "paint2"); k.pipe([(*pt(R1, a0 + (a1 - a0) * i / m), .20 + (z1 - .08) * i / m) for i in range(m + 1)], .010, (6, 3), "yellow", bend=.002)
            if k.hi:
                for i in range(44):
                    t = i / 43; a = a0 + (a1 - a0) * t; z = .08 + (z1 - .08) * t; k.pipe([(*pt(R1, a), z), (*pt(R1, a), z + .12)], .006, (5, 3), "steel", lv=1)
                    with k.at(Rz(a), T((R0 + R1) / 2, 0, z)): k.box(.12, .035, .010, .002, mat="steel", lv=1)
        else: F.steps(k, r + .02, .05, h, 300)
        with k.at(onc(r + .022, 200, h * .55)): P.text(k, "%02d" % int(r * 50), r * .52, "white")
        with k.at(onc(r + .03, 100, h * .60)): k.box(.10, h * .5, .02, .006, mat="dark", lv=1); k.box(.045, h * .42, .026, .003, mat="glow", lv=1)          # level gauge
    return fn


def sphere(R, H):
    """Gas sphere on columns; H = height of the centre."""
    def fn(k):
        k.lathe([(R * .98, 0), (R * .98, .06), (R * .78, .06), (R * .78, 0)], (64, 18), "paint2", closed=True)
        st = 18 if k.hi else 7; n = (72, 18)
        k.lathe([(R * math.cos(t), H + R * math.sin(t)) for t in [-math.pi / 2 * .96 + math.pi * .96 * j / st for j in range(st + 1)]], n, "paint")
        S = lambda u, v: (Vector((R * math.cos(v) * math.cos(u), R * math.cos(v) * math.sin(u), H + R * math.sin(v))), Vector((math.cos(v) * math.cos(u), math.cos(v) * math.sin(u), math.sin(v))))
        if k.hi:
            for v0, v1, m, ms in ((-.95, -.45, 8, ("paint2",)), (-.44, -.02, 10, ("paint", "paint2", "paint")), (.02, .44, 10, ("team",)), (.45, .95, 8, ("paint", "paint", "paint2")), (.96, 1.35, 5, ("team", "paint"))):
                for i in range(m):
                    g = .010 / R; u0 = 2 * math.pi * (i + (.5 if v0 > .4 else 0)) / m; k.skin(S, u0 + g, u0 + 2 * math.pi / m - g, v0 + g, v1 - g, .016, c=.007, nu=5, nv=4, mat=ms[i % len(ms)], lv=1)
        for i in range(8):
            a = 45 * i + 22.5; p, q = pt(R * .90, a), pt(R * .90, a); z = H + .02
            k.pipe([(*p, .04), (*p, z)], .034, (14, 6), "paint2"); 
            p2 = pt(R * .90, a + 45); k.pipe([(*p, .14), (*p2, H - R * .30)], .010, (8, 3), "steel"); k.pipe([(*p2, .14), (*p, H - R * .30)], .010, (8, 3), "steel", lv=1)
            with k.at(onc(R * .985, a, H)): k.box(.11, .16, .03, .01, mat="paint2", lv=1)
        gallery(k, R * .98, R * 1.13, H + .02, brackets=8, n=(64, 16))
        with k.at(T(0, 0, H + R * .985)): k.cyl(R * .24, .06, (32, 10), "paint2", c=.012); P.bolt_ring(k, R * .20, 12, .010, z=.06); k.cyl(R * .09, .15, (18, 6), "copper", c=.012)
        ladder(k, (*pt(R * 1.15, 270), .02), (*pt(R * 1.15, 270), H + .12), .08, (*pt(1, 270), 0))
        k.pipe([(0, 0, H - R * .9), (0, 0, .16), (0, R * 1.02, .16)], .045, (16, 6), "copper", collars=True)
        for a in (0, 180):
            with k.at(onc(R * 1.13, a, H)): P.lamp(k, .024)
    return fn


# ------------------------------------------------------------------ energy
def battery(k):
    """Bank of six cells: glowing columns between clamps, open on top."""
    k.box(1.16, .64, .12, .02, .01, mat="paint2", corner=.06)
    for i in range(3):
        for s in (-1, 1):
            with k.at(T((i - 1) * .33, s * .145, .11)):
                k.lathe([(.125, 0), (.125, .05), (.105, .06)], (32, 12), ["steel", "paint2", "dark"])
                k.lathe([(.098, .05), (.098, .42)], (32, 12), "glow")
                for z in (.115, .20, .285, .37): k.lathe([(.098, z - .014), (.112, z - .010), (.112, z + .010), (.098, z + .014)], (32, 12), "steel" if z != .285 else "dark", 1, closed=True)
                for a in (0, 90, 180, 270):
                    with k.at(Rz(a + 45), T(.112, 0, .05)): k.box(.022, .030, .38, .004, mat="paint2", lv=1)
                k.lathe([(.128, .41), (.128, .47), (.100, .50), (.072, .50), (.068, .485)], (32, 12), ["team", "team", "paint2", "dark", "glow"])
                k.pipe([(.0, 0, .49), (0, 0, .55), (0, -s * .145, .55)], .018, (10, 4), "copper", lv=1)
    k.pipe([(-.50, 0, .55), (.50, 0, .55)], .028, (12, 5), "copper", collars=True)
    for s in (-1, 1):
        with k.at(T(s * .535, 0, .11)):
            k.box(.085, .60, .48, .015, mat="paint"); 
            with k.at(T(s * .043, 0, .24), Ry(90 * s), Rz(90 * s)): P.vent(k, .36, .22, .02, lv=1); 
            with k.at(T(0, 0, .48)): k.box(.10, .56, .03, .008, mat="team", side="paint2", lv=1)
        with k.at(T(0, s * .315, .05), Rx(-90 * s)):
            for i in range(3):
                with k.at(T((i - 1) * .33, 0, 0)): P.vent(k, .2, .06, .015, lv=1)


CAP = .30


def cap_base(k):
    k.plate(rrect(.96, .96, .22), 0, .09, .02, mat="paint2")
    k.lathe([(.40, .08), (.40, .22), (.34, .30), (CAP * .72, .36), (CAP * .72, .70)], (56, 18), ["paint2", "paint2", "steel", "dark"])
    wrap(k, .40, .40, .10, .21, 8, ("team", "paint"), .022, .02, nu=3, lv=1)
    for i in range(4):
        with k.at(Rz(90 * i + 45)):
            k.hull([(x, s * .045, z) for s in (-1, 1) for x, z in ((.30, .08), (.56, .08), (.56, .16), (.30, .58), (.22, .58))], "paint2"); k.hull([(x, s * .02, z) for s in (-1, 1) for x, z in ((.56, .11), (.585, .15), (.32, .62), (.30, .58))], "team", lv=1)
        with k.at(Rz(90 * i), T(.42, 0, .09)): P.cuboid(k, .10, .24, .16, i + 1, lv=1)
    k.lathe([(CAP * .74, .42), (CAP * .80, .43), (CAP * .80, .50), (CAP * .74, .51)], (56, 18), "glow", closed=True)
    for z in (.36, .55, .64): k.lathe([(CAP * .70, z), (CAP, z + .015), (CAP, z + .045), (CAP * .70, z + .06)], (56, 18), "steel" if z > .6 else "paint2", 0 if z > .5 else 1, closed=True)


def cap_seg(k):
    """.75 high: disc stack with a wide glowing gap."""
    k.lathe([(CAP * .66, -.03), (CAP * .66, .78)], (48, 14), "dark")
    k.lathe([(CAP * .68, .10), (CAP * .84, .12), (CAP * .84, .26), (CAP * .68, .28)], (56, 18), "glow", closed=True)
    for i in range(6):
        with k.at(Rz(60 * i), T(CAP * .88, 0, .05)): k.box(.035, .05, .30, .006, mat="paint2", lv=1)
    k.lathe([(CAP * .66, .02), (CAP * 1.10, .03), (CAP * 1.10, .085), (CAP * .66, .10)], (56, 18), "paint2", closed=True)
    k.lathe([(CAP * .66, .29), (CAP * 1.10, .30), (CAP * 1.10, .355), (CAP * .66, .37)], (56, 18), "team", closed=True)
    for j in range(5):
        z = .40 + j * .068; r = CAP * (1.0 if j % 2 else .92); k.lathe([(CAP * .64, z), (r, z + .012), (r, z + .034), (CAP * .64, z + .046)], (56, 18), "steel" if j % 2 else "paint", 0 if j % 2 == 0 else 1, closed=True)
    for a in (45, 225): x, y = pt(CAP * 1.02, a); k.pipe([(x, y, -.02), (x, y, .77)], .016, (10, 4), "copper", lv=0)


def cap_top(k):
    k.lathe([(CAP * .66, -.03), (CAP * .66, .16), (CAP * .40, .26), (CAP * .40, .40), (CAP * .30, .52)], (48, 14), ["dark", "paint2", "steel", "paint2", "steel"])
    k.lathe([(CAP * .68, .02), (CAP * .80, .03), (CAP * .80, .11), (CAP * .68, .12)], (56, 18), "glow", closed=True)
    torus(k, CAP * 1.18, .070, .34, (72, 22), (16, 7), "steel")
    for i in range(6):
        with k.at(Rz(60 * i)): beam(k, (CAP * .38, 0, .32), (CAP * 1.05, 0, .34), .04, .05, "paint2"); 
        with k.at(Rz(60 * i + 30), T(CAP * 1.18, 0, .34), Rx(90)): k.lathe([(.068, -.04), (.082, -.036), (.082, .036), (.068, .04)], (24, 8), "team", 1, closed=True)
    k.lathe([(.001, .48), (.07, .50), (.095, .57), (.07, .64), (.001, .66)], (28, 10), "glow")
    for a in (0, 120, 240): p = pt(.115, a); k.pipe([(*p, .44), (*p, .62), (0, 0, .72)], .012, (8, 3), "steel", lv=0)
    k.pipe([(0, 0, .68), (0, 0, .92)], .008, (6, 3), "steel")


def trafo(k):
    """Transformer with cooling ribs and bushings."""
    k.plate(rrect(.86, .60, .06), 0, .06, .012, mat="paint2"); 
    with k.at(T(0, 0, .05)): k.box(.50, .34, .38, .025, mat="paint"); k.box(.54, .38, .05, .01, mat="paint2", lv=1)
    with k.at(T(0, 0, .43)): k.box(.54, .38, .04, .012, mat="paint2")
    for s in (-1, 1):
        for i in range(9):
            with k.at(T(-.20 + .05 * i, s * .215, .10)): k.box(.014, .10, .28, .003, mat="paint2", lv=1)
        with k.at(T(0, s * .215, .10)): k.box(.44, .095, .27, .004, mat="paint2", lv=-1)
    for i in range(3):
        with k.at(T(-.16 + .16 * i, 0, .47)):
            k.lathe([(.035, 0), (.030, .20)], (16, 7), "red")
            for j in range(5): k.lathe([(.030, .02 + j * .034), (.052, .025 + j * .034), (.030, .042 + j * .034)], (20, 7), "red", 1, closed=True)
            k.cyl(.012, .26, (10, 5), "copper"); 
    k.pipe([(-.16, 0, .72), (.16, 0, .72)], .012, (8, 4), "copper"); k.pipe([(.16, 0, .72), (.36, 0, .66), (.36, 0, .05)], .02, (10, 4), "copper", collars=True)
    with k.at(T(-.33, 0, .06)): k.box(.12, .30, .30, .015, mat="team", side="paint2")
    with k.at(T(-.33, 0, .36)): k.box(.05, .2, .01, .003, mat="glow", lv=1)


def pumps(k):
    """Manifold with two pumps that ties the tanks together, along X."""
    k.plate(rrect(1.10, .46, .06), 0, .05, .010, mat="paint2")
    for i in range(2):
        with k.at(T(-.28 + .56 * i, -.08, .05)):
            k.box(.26, .16, .05, .008, mat="dark"); 
            with k.at(T(-.12, 0, .12), Ry(90)): k.lathe([(.06, 0), (.075, .03), (.075, .16), (.055, .18), (.095, .19), (.095, .25), (.05, .27)], (28, 10), ["team", "team", "team", "steel", "paint2", "paint2"])
            k.pipe([(.12, 0, .12), (.12, .0, .26), (.12, .22, .26)], .028, (12, 5), "copper", collars=False)
    k.pipe([(-.54, .14, .26), (.54, .14, .26)], .045, (16, 6), "steel", collars=True)
    k.pipe([(-.54, .14, .12), (.54, .14, .12)], .032, (14, 5), "copper", collars=True)
    for i in range(3):
        with k.at(T(-.40 + .40 * i, .14, .30)): k.cyl(.012, .07, 8, "steel", lv=1); 
        with k.at(T(-.40 + .40 * i, .14, .36)): torus(k, .04, .008, 0, (20, 8), (6, 4), "red", 1)
        with k.at(T(-.40 + .40 * i, .14, .05)): k.box(.05, .10, .26, .006, mat="paint2", lv=1)


MODULES = {"core": core, "lotA": lot(2.38, 1.0, True), "lotB": lot(2.72, 1.0, False), "lotC": lot(3.04, 1.0, True), "corner": corner,
           "boxT": box_("team", "M-1"), "boxG": box_("paint", "E-4"), "boxD": box_("paint2", "M-7"), "ingS": ingots("ingot", 1), "ingC": ingots("gold", 2),
           "rack": rack, "rackTop": rack_top, "crane3": crane(2.02), "crane4": crane(2.82), "crane5": crane(3.62), "tankS": tank(.36, .84, 2, 1, True), "tankL": tank(.64, 1.98, 5, 3, True),
           "sphS": sphere(.44, .66), "sphL": sphere(.72, 1.04), "battery": battery, "capBase": cap_base, "capSeg": cap_seg, "capTop": cap_top, "trafo": trafo, "pumps": pumps, "cabin": F.cabin}
def lot_far(y1): return lambda k: k.plate([(-1.0, Q + .02), (1.0, Q + .02), (1.0, y1 - .22), (.78, y1), (-.78, y1), (-1.0, y1 - .22)], 0, D - .002, 0)


FAR = {"core": lambda k: k.plate(rrect(2 * Q, 2 * Q, .40), 0, D - .002, 0), "lotA": lot_far(2.38), "lotB": lot_far(2.72), "lotC": lot_far(3.04),
       "corner": lambda k: k.plate([(1.58, 1.06), (2.98, 1.06), (2.98, 1.55), (1.55, 2.98), (1.06, 2.98), (1.06, 1.58)], 0, D - .002, 0)}
S_ = far_shape
_crane = lambda H: S_(*[("t", [(x, y, 0), (x * .72, y, H)], .06) for x in (-.26, .26) for y in (-.96, .96)], ("b", -.19, .19, -1.08, 1.26, H - .06, H + .16), ("b", -.24, .24, .07, .53, H + .16, H + .35))
FAR3 = {"tankS": S_(("p", [(.375, 0), (.375, .85), (.20, .98), (.001, .99)], 6)), "tankL": S_(("p", [(.66, 0), (.66, 1.99), (.36, 2.22), (.001, 2.24)], 7)),
        "sphS": S_(("p", [(.40, 0), (.20, .30), (.46, .66), (.30, 1.0), (.001, 1.12)], 6)), "sphL": S_(("p", [(.64, 0), (.36, .46), (.75, 1.04), (.50, 1.57), (.001, 1.77)], 7)),
        "battery": S_(("b", -.57, .57, -.30, .30, 0, .55)), "capBase": S_(("p", [(.46, 0), (.27, .34), (.27, .70)], 5)), "capSeg": S_(("p", [(.30, 0), (.30, .75)], 6)),
        "capTop": S_(("p", [(.22, 0), (.15, .30), (.10, .62), (.001, .66)], 4), ("p", [(.24, .30), (.42, .34), (.24, .38)], 6)), "cabin": F.FAR3["cabin"],
        "crane3": _crane(2.02), "crane4": _crane(2.82), "crane5": _crane(3.62), **{b: S_(("b", -.35, .35, -.30, .30, 0, .315)) for b in ("boxT", "boxG", "boxD")}, **{b: S_(("b", -.34, .34, -.29, .29, 0, .27)) for b in ("ingS", "ingC")}}
FAR2 = ("crane3", "crane4", "crane5", "capBase", "capSeg", "capTop", "sphS", "sphL", "battery")
G = F.G
KIND = ("boxT", "ingS", "boxG", "ingC", "boxT", "boxD", "ingS", "boxG", "ingC")


def racks(x, y, n, seed):
    """n storeys with goods; the top one is not quite full."""
    rnd = random.Random(seed); r = []
    for i in range(n):
        z = G + .03 + i * LV; r.append(("rack", x, y, z, 0))
        for s in (-1, 1):
            if i == n - 1 and n > 2 and s == (1 if seed % 2 else -1): continue
            r.append((KIND[rnd.randrange(len(KIND))], x + s * (CW / 2 + .055), y, z + .022, rnd.choice((0, 180))))
    return r + [("rackTop", x, y, G + .03 + n * LV - .01, 0)] if n < 2 else r


def cap(x, y, n): return [("capBase", x, y, G, 0)] + [("capSeg", x, y, G + .70 + .75 * i, 30 * i) for i in range(n)] + [("capTop", x, y, G + .70 + .75 * n, 0)]
def lots(m, *dirs): return [("lot" + m, 0, 0, 0, a - 90) for a in dirs]


LEVELS = {
    1: [("core", 0, 0, 0, 0)] + racks(0, .60, 2, 3) + [("tankS", -.92, -.80, G, 0), ("tankS", -.02, -.80, G, 40), ("battery", .98, -.62, G, 90, .92)],
    2: [("core", 0, 0, 0, 0)] + lots("A", 0, 180) + racks(0, .72, 3, 4) + [("tankS", -.98, -.92, G, 0), ("tankS", -.10, -.92, G, 40), ("tankS", .78, -.92, G, 80), ("pumps", -.30, -.28, G, 0), ("battery", 1.92, -.52, G, 90, .92), ("sphS", -1.86, .0, G, 0)] + cap(1.86, .48, 0),
    3: [("core", 0, 0, 0, 0)] + lots("A", 0, 180) + lots("B", 90) + racks(0, .84, 4, 6) + racks(0, .02, 3, 5) + [("crane3", 0, .43, G, 0), ("tankS", -.98, -1.02, G, 0), ("tankS", -.10, -1.02, G, 40), ("cabin", 1.02, -1.06, G, 0),
        ("sphS", -1.90, .40, G, 0), ("trafo", -1.90, -.56, G, 90), ("battery", 1.92, -.52, G, 90, .92), ("tankL", 0, 2.10, G, 20, .90)] + cap(1.86, .48, 1),
    4: [("core", 0, 0, 0, 0)] + lots("A", 0, 180) + lots("B", 90) + lots("C", 270) + racks(0, .84, 6, 6) + racks(0, .02, 5, 8) + [("crane4", 0, .43, G, 0), ("pumps", -.52, -1.14, G, 0), ("cabin", 1.02, -1.06, G, 0),
        ("sphS", -1.90, .40, G, 0), ("trafo", -1.90, -.56, G, 90), ("battery", 1.92, -.52, G, 90, .92), ("tankL", 0, 2.12, G, 20), ("sphL", 0, -2.24, G, 0)] + cap(1.86, .48, 3),
    5: [("core", 0, 0, 0, 0)] + lots("A", 0, 180) + lots("B", 90) + lots("C", 270) + [("corner", 0, 0, 0, 90 * i) for i in range(4)] + racks(0, .84, 8, 6) + racks(0, .02, 7, 8) + [("crane5", 0, .43, G, 0), ("pumps", -.52, -1.14, G, 0), ("cabin", 1.02, -1.06, G, 0),
        ("sphS", -1.90, .40, G, 0), ("trafo", -1.90, -.56, G, 90), ("battery", 1.92, -.52, G, 90, .92), ("tankL", 0, 2.02, G, 20), ("tankL", 1.85, 1.85, G, 80), ("tankL", -1.85, 1.85, G, -40), ("sphL", 0, -2.24, G, 0), ("sphL", -1.84, -1.84, G, 0),
        ("battery", 2.30, -1.50, G, 135, .9), ("battery", 1.50, -2.30, G, 135, .9)] + cap(1.86, .48, 3) + cap(1.72, -1.72, 4),
}
